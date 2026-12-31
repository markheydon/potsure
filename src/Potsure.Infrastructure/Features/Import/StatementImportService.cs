using System.Text.Json;
using Microsoft.Extensions.Logging;
using Potsure.Budgeting;
using Potsure.Data.Entities;
using Potsure.Data.Persistence;
using Potsure.Data.Tenancy;
using Potsure.Infrastructure.Features.Recurrence;
using Potsure.Infrastructure.Features.Reports;
using Potsure.Infrastructure.Persistence;
using Potsure.Infrastructure.Persistence.Repositories;
using Potsure.Statements;
using Potsure.Statements.Deduplication;

namespace Potsure.Infrastructure.Features.Import;

#pragma warning disable CA1848, CA1873 // Structured import logging uses standard ILogger extensions

public sealed record StatementImportSummary(
    Guid UploadId,
    int ImportedCount,
    int SkippedCount,
    int DedupedCount,
    int TransferExcludedCount,
    IReadOnlyList<string> SkippedReasons,
    bool RequiresAccountConfirmation,
    string? PostImportWarning);

public sealed record StatementImportPreview(
    MonzoColumnMappingPreview ColumnMapping,
    int TotalDataRowCount,
    int ParseErrorCount,
    bool RequiresAccountConfirmation,
    IReadOnlyList<string> PreviewErrors);

public sealed record StatementImportBatchPreview(
    StatementImportPreview LayoutPreview,
    bool HasLayoutSupportedFile,
    int TotalDataRowCount,
    int ParseErrorCount,
    IReadOnlyList<string> PreviewErrors);

public sealed class StatementImportService(
    PotsureUserStateContext dbContext,
    StatementUploadRepository uploadRepository,
    ICurrentOwnerAccessor ownerAccessor,
    TransactionAttributionService attributionService,
    ExpensePatternService expensePatternService,
    BudgetProfileSeeder profileSeeder,
    ILogger<StatementImportService> logger)
{
    public async Task<RememberedMonzoColumnMapping?> GetRememberedColumnMappingAsync(
        CancellationToken cancellationToken = default)
    {
        string? json = await uploadRepository.GetRememberedColumnMappingJsonAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<RememberedMonzoColumnMapping>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<StatementImportPreview> PreviewAsync(
        Stream csvStream,
        string _,
        bool userConfirmedAccount,
        IReadOnlyDictionary<string, string>? columnMap = null,
        CancellationToken cancellationToken = default)
    {
        string? tempPath = null;
        try
        {
            tempPath = Path.GetTempFileName();
            await using (FileStream tempStream = File.Create(tempPath))
            {
                await csvStream.CopyToAsync(tempStream, cancellationToken);
            }

            await using FileStream readStream = File.OpenRead(tempPath);
            MonzoColumnMappingPreview mapping = await MonzoCsvParser.PreviewColumnMappingAsync(
                readStream,
                cancellationToken);

            readStream.Seek(0, SeekOrigin.Begin);
            MonzoParseResult parseResult = await MonzoCsvParser.ParseAsync(readStream, columnMap, cancellationToken);

            List<string> previewErrors = parseResult.Errors
                .Select(e => $"Row {e.RowNumber}: {e.Reason}")
                .ToList();

            MonzoAccountAssociationEntity? association = await dbContext.MonzoAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);

            string? fileDerivedFingerprint = ExtractFileDerivedAccountFingerprint(parseResult);
            MonzoAccountValidationResult accountResult = MonzoAccountValidator.ValidateAssociation(
                fileDerivedFingerprint,
                association?.AccountFingerprint,
                userConfirmedAccount,
                association is not null);

            bool requiresConfirmation =
                accountResult.Outcome == MonzoAccountValidationOutcome.ConfirmationRequired;

            return new StatementImportPreview(
                mapping,
                parseResult.TotalDataLineCount,
                parseResult.Errors.Count,
                requiresConfirmation,
                previewErrors);
        }
        finally
        {
            if (tempPath is not null && File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    public async Task<StatementImportBatchPreview> PreviewBatchAsync(
        IReadOnlyList<(string FileName, Stream Content)> files,
        bool userConfirmedAccount,
        IReadOnlyDictionary<string, string>? columnMap = null,
        CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            throw new ArgumentException("At least one file is required.", nameof(files));
        }

        StatementImportPreview? mappingPreview = null;
        StatementImportPreview? firstPreview = null;
        bool hasLayoutSupportedFile = false;
        int totalDataRows = 0;
        int totalParseErrors = 0;
        List<string> allPreviewErrors = [];

        foreach ((string fileName, Stream content) in files)
        {
            StatementImportPreview filePreview = await PreviewAsync(
                content,
                fileName,
                userConfirmedAccount,
                columnMap,
                cancellationToken);
            firstPreview ??= filePreview;
            if (filePreview.ColumnMapping.LayoutSupported)
            {
                hasLayoutSupportedFile = true;
                mappingPreview ??= filePreview;
            }

            totalDataRows += filePreview.TotalDataRowCount;
            totalParseErrors += filePreview.ParseErrorCount;
            foreach (string error in filePreview.PreviewErrors)
            {
                allPreviewErrors.Add($"{fileName}: {error}");
            }
        }

        return new StatementImportBatchPreview(
            mappingPreview ?? firstPreview!,
            hasLayoutSupportedFile,
            totalDataRows,
            totalParseErrors,
            allPreviewErrors);
    }

    public async Task<StatementImportSessionResult> ImportSessionAsync(
        IReadOnlyList<ImportSessionFileRequest> files,
        IReadOnlyDictionary<string, string>? columnMap = null,
        CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            throw new ArgumentException("At least one file is required.", nameof(files));
        }

        await dbContext.EnsureLoadedAsync(cancellationToken);
        Guid sessionCorrelationId = Guid.NewGuid();

        HashSet<TransactionDedupeKey> sessionKeys = await LoadExistingDedupeKeysAsync(cancellationToken);
        Dictionary<TransactionDedupeKey, string> sessionKeySourceFiles = new();
        List<FileImportResult> fileResults = [];
        List<string> sessionMessages = [];

        foreach (ImportSessionFileRequest fileRequest in files)
        {
            MonzoAccountAssociationEntity? association = await dbContext.MonzoAccounts
                .SingleOrDefaultAsync(cancellationToken);
            FileImportResult fileResult = await ProcessFileInSessionAsync(
                fileRequest,
                columnMap,
                sessionKeys,
                sessionKeySourceFiles,
                association,
                cancellationToken);
            fileResults.Add(fileResult);
        }

        int rowsProcessed = fileResults.Sum(f => f.RowsProcessed);
        int netNewStored = fileResults.Sum(f => f.NetNewStoredCount);
        int duplicate = fileResults.Sum(f => f.DuplicateCount);
        int failedRows = fileResults.Sum(f => f.FailedRowCount);
        int ambiguity = fileResults.Sum(f => f.AmbiguityWarningCount);

        if (netNewStored > 0)
        {
            try
            {
                await attributionService.AttributeAllConfirmedExpensesAsync(cancellationToken);
                await attributionService.AttributeAllConfirmedIncomeAsync(cancellationToken);
                await expensePatternService.RefreshNonOverriddenPaymentAnchorsAfterImportAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Import run {SessionId} post-import attribution failed for owner {OwnerKey}",
                    sessionCorrelationId,
                    ownerAccessor.OwnerKey);
                string postImportWarning =
                    "Import completed but automatic attribution could not run. You can assign transactions manually.";
                sessionMessages.Add(postImportWarning);
            }
        }

        return new StatementImportSessionResult(
            sessionCorrelationId,
            rowsProcessed,
            netNewStored,
            duplicate,
            failedRows,
            ambiguity,
            fileResults,
            sessionMessages);
    }

    public async Task<StatementImportSummary> ImportAsync(
        Stream csvStream,
        string fileName,
        bool userConfirmedAccount,
        IReadOnlyDictionary<string, string>? columnMap = null,
        CancellationToken cancellationToken = default)
    {
        _ = userConfirmedAccount;
        StatementImportSessionResult sessionResult = await ImportSessionAsync(
            [new ImportSessionFileRequest(fileName, csvStream)],
            columnMap,
            cancellationToken);

        FileImportResult file = sessionResult.Files.Single();
        List<string> skippedReasons = file.RowMessages
            .Where(m => m.Kind is RowImportKind.Failed or RowImportKind.Duplicate)
            .Select(m => m.RowNumber > 0 ? $"Row {m.RowNumber}: {m.Reason}" : m.Reason)
            .ToList();

        foreach (string message in sessionResult.Messages)
        {
            if (!skippedReasons.Contains(message))
            {
                skippedReasons.Add(message);
            }
        }

        foreach (string message in file.FileMessages)
        {
            if (!skippedReasons.Contains(message))
            {
                skippedReasons.Add(message);
            }
        }

        return new StatementImportSummary(
            file.UploadId,
            file.NetNewStoredCount,
            file.FailedRowCount,
            file.DuplicateCount,
            file.TransferExcludedCount,
            skippedReasons,
            RequiresAccountConfirmation: false,
            PostImportWarning: sessionResult.Messages.FirstOrDefault(m =>
                m.Contains("attribution", StringComparison.OrdinalIgnoreCase)));
    }

    private async Task<HashSet<TransactionDedupeKey>> LoadExistingDedupeKeysAsync(CancellationToken cancellationToken)
    {
        List<TransactionDedupeKey> existingKeys = await dbContext.Transactions
            .AsNoTracking()
            .Select(t => new TransactionDedupeKey(t.DedupeKey, t.MonzoTransactionId != null))
            .ToListAsync(cancellationToken);
        return new HashSet<TransactionDedupeKey>(existingKeys);
    }

    private async Task<FileImportResult> ProcessFileInSessionAsync(
        ImportSessionFileRequest fileRequest,
        IReadOnlyDictionary<string, string>? columnMap,
        HashSet<TransactionDedupeKey> sessionKeys,
        Dictionary<TransactionDedupeKey, string> sessionKeySourceFiles,
        MonzoAccountAssociationEntity? association,
        CancellationToken cancellationToken)
    {
        string? tempPath = null;
        Guid fileCorrelationId = Guid.NewGuid();
        bool committed = false;
        bool importBatchMutated = false;
        int rowsProcessed = 0;
        List<Guid> transactionIdsThisFile = [];
        List<RowMessage> rowMessages = [];
        try
        {
            tempPath = Path.GetTempFileName();
            await using (FileStream tempStream = File.Create(tempPath))
            {
                await fileRequest.Content.CopyToAsync(tempStream, cancellationToken);
            }

            await using FileStream readStream = File.OpenRead(tempPath);
            MonzoColumnMappingPreview layout = await MonzoCsvParser.PreviewColumnMappingAsync(
                readStream,
                cancellationToken);

            if (!MonzoAccountValidator.IsMonzoLayout(layout.FileHeaders))
            {
                string layoutReason = MonzoLayoutMessages.UnsupportedLayoutMessage(layout.MissingRequiredHeaders);
                rowMessages.Add(StatementImportOutcomeBuilder.FileLevelMessage(layoutReason));
                return RejectedFile(fileCorrelationId, fileRequest.FileName, FileImportStatus.RejectedLayout, rowMessages);
            }

            readStream.Seek(0, SeekOrigin.Begin);
            MonzoParseResult parseResult = await MonzoCsvParser.ParseAsync(readStream, columnMap, cancellationToken);

            if (parseResult.Rows.Count == 0 && parseResult.Errors.Count > 0
                && parseResult.Errors.Any(e => string.Equals(e.Reason, "Empty file", StringComparison.Ordinal)))
            {
                rowMessages.Add(StatementImportOutcomeBuilder.FileLevelMessage("The file is empty."));
                return RejectedFile(fileCorrelationId, fileRequest.FileName, FileImportStatus.Failed, rowMessages);
            }

            string? limitMessage = MonzoImportValidator.ValidateDataRowCount(parseResult.TotalDataLineCount);
            if (limitMessage is not null)
            {
                rowMessages.Add(StatementImportOutcomeBuilder.FileLevelMessage(limitMessage));
                return RejectedFile(
                    fileCorrelationId,
                    fileRequest.FileName,
                    FileImportStatus.RejectedLimits,
                    rowMessages,
                    rowsProcessed: parseResult.TotalDataLineCount);
            }

            foreach (MonzoParseError error in parseResult.Errors)
            {
                rowMessages.Add(StatementImportOutcomeBuilder.RowFromParseError(error));
            }

            string? fileDerivedFingerprint = ExtractFileDerivedAccountFingerprint(parseResult);
            MonzoAccountValidationResult accountResult = MonzoAccountValidator.ValidateAssociation(
                fileDerivedFingerprint,
                association?.AccountFingerprint,
                userConfirmedAccount: true,
                association is not null);

            if (accountResult.Outcome == MonzoAccountValidationOutcome.DifferentAccountRejected)
            {
                string reason = accountResult.Detail ?? "Different Monzo account.";
                rowMessages.Add(StatementImportOutcomeBuilder.FileLevelMessage(reason));
                return RejectedFile(
                    fileCorrelationId,
                    fileRequest.FileName,
                    FileImportStatus.RejectedAccount,
                    rowMessages,
                    rowsProcessed: parseResult.TotalDataLineCount);
            }

            rowsProcessed = parseResult.TotalDataLineCount;

            if (parseResult.Rows.Count == 0)
            {
                if (parseResult.TotalDataLineCount == 0 || parseResult.Errors.Count == 0)
                {
                    rowMessages.Add(StatementImportOutcomeBuilder.FileLevelMessage(
                        MonzoImportUserMessages.NoTransactionRowsInFile));
                }

                return StatementImportOutcomeBuilder.BuildFileResult(
                    fileCorrelationId,
                    fileRequest.FileName,
                    FileImportStatus.Completed,
                    rowsProcessed,
                    netNewStored: 0,
                    duplicateCount: 0,
                    failedRowCount: parseResult.Errors.Count,
                    ambiguityWarningCount: 0,
                    transferExcludedCount: 0,
                    rowMessages);
            }

            TransactionWithinFileDeduplicationResult withinFile =
                TransactionDeduplicator.DeduplicateWithinFile(parseResult.Rows);
            int inFileDuplicateCount = withinFile.SkippedDuplicates.Count;
            foreach (WithinFileDuplicateSkip skip in withinFile.SkippedDuplicates)
            {
                rowMessages.Add(StatementImportOutcomeBuilder.RowFromCsv(
                    skip.Row,
                    RowImportKind.Duplicate,
                    skip.Reason));
            }

            List<TransactionEntity> entities = [];
            HashSet<TransactionDedupeKey> pendingSessionKeys = [];
            int crossFileDuplicateCount = 0;
            int ambiguityCount = 0;
            int transferExcluded = 0;

            foreach (MonzoCsvRow row in withinFile.UniqueRows)
            {
                TransactionDedupeKey key = TransactionDeduplicator.CreateKey(row);
                if (sessionKeys.Contains(key))
                {
                    crossFileDuplicateCount++;
                    string duplicateReason = sessionKeySourceFiles.TryGetValue(key, out string? earlierFile)
                        ? $"Already imported from {earlierFile} in this session."
                        : "Already imported from a previous upload.";
                    rowMessages.Add(StatementImportOutcomeBuilder.RowFromCsv(
                        row,
                        RowImportKind.Duplicate,
                        duplicateReason));
                    continue;
                }

                if (!pendingSessionKeys.Add(key))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(row.MonzoTransactionId))
                {
                    string normalizedName = DescriptionNormalizer.Normalize(row.Name);
                    int candidates = await CountFallbackCandidatesAsync(
                        row.TransactionDate,
                        row.Amount,
                        normalizedName,
                        cancellationToken);
                    if (candidates > 1)
                    {
                        ambiguityCount++;
                        const string ambiguityReason =
                            "Multiple existing transactions match this date, amount, and payee. Imported as a new transaction.";
                        rowMessages.Add(StatementImportOutcomeBuilder.RowFromCsv(
                            row,
                            RowImportKind.AcceptedWithAmbiguity,
                            ambiguityReason));
                    }
                }

                TransactionKind kind = TransactionClassifier.Classify(row);
                if (kind is TransactionKind.InternalTransfer or TransactionKind.PotMovement)
                {
                    transferExcluded++;
                }

                Guid transactionId = Guid.NewGuid();
                transactionIdsThisFile.Add(transactionId);
                entities.Add(new TransactionEntity
                {
                    Id = transactionId,
                    OwnerKey = ownerAccessor.OwnerKey,
                    MonzoTransactionId = row.MonzoTransactionId,
                    TransactionDate = row.TransactionDate,
                    TransactionTime = row.TransactionTime,
                    Amount = row.Amount,
                    Currency = row.Currency,
                    Type = row.Type,
                    Name = row.Name,
                    Description = row.Description,
                    Kind = kind,
                    UploadBatchId = Guid.Empty,
                    DedupeKey = key.Value,
                });
            }

            int duplicateTotal = inFileDuplicateCount + crossFileDuplicateCount;

            await UserStateExecutionStrategy.ExecuteAsync(async () =>
            {
                importBatchMutated = true;
                dbContext.Transactions.AddRange(entities);
                await dbContext.SaveChangesAsync(cancellationToken);
                ThrowIfSimulatedMidFileFailure(fileRequest.FileName);
            });

            await UserStateExecutionStrategy.ExecuteAsync(async () =>
            {
                EnsureMonzoAssociation(fileDerivedFingerprint, association);
                await profileSeeder.EnsureProfileAsync(persistChanges: false, cancellationToken);

                Dictionary<string, string> mapToRemember = columnMap is { Count: > 0 }
                    ? columnMap.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal)
                    : BuildDefaultColumnMap(layout);
                RememberedMonzoColumnMapping remembered = new(layout.FileHeaders, mapToRemember);
                await uploadRepository.SaveRememberedColumnMappingJsonAsync(
                    JsonSerializer.Serialize(remembered),
                    persistChanges: false,
                    cancellationToken);

                ThrowIfSimulatedSideEffectFailure(fileRequest.FileName);
                await dbContext.SaveChangesAsync(cancellationToken);
                committed = true;
            });

            foreach (TransactionDedupeKey pendingKey in pendingSessionKeys)
            {
                sessionKeys.Add(pendingKey);
                sessionKeySourceFiles[pendingKey] = fileRequest.FileName;
            }

            logger.LogInformation(
                "Statement import {UploadId} completed for owner {OwnerKey}: imported {ImportedCount}, deduped {DedupedCount}, skipped {SkippedCount}",
                fileCorrelationId,
                ownerAccessor.OwnerKey,
                entities.Count,
                duplicateTotal,
                parseResult.Errors.Count);

            return StatementImportOutcomeBuilder.BuildFileResult(
                fileCorrelationId,
                fileRequest.FileName,
                FileImportStatus.Completed,
                rowsProcessed,
                entities.Count,
                duplicateTotal,
                parseResult.Errors.Count,
                ambiguityCount,
                transferExcluded,
                rowMessages);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Statement import {UploadId} failed for owner {OwnerKey}",
                fileCorrelationId,
                ownerAccessor.OwnerKey);

            if (!committed)
            {
                if (importBatchMutated)
                {
                    await dbContext.ReloadFromStoreAsync(cancellationToken);
                }

                rowMessages.Add(StatementImportOutcomeBuilder.FileLevelMessage(
                    "Import failed before completing. No transactions were kept from this file."));
                await RollBackFailedFileAsync(transactionIdsThisFile, cancellationToken);
                return StatementImportOutcomeBuilder.BuildFileResult(
                    fileCorrelationId,
                    fileRequest.FileName,
                    FileImportStatus.RolledBack,
                    rowsProcessed,
                    netNewStored: 0,
                    duplicateCount: 0,
                    failedRowCount: 0,
                    ambiguityWarningCount: 0,
                    transferExcludedCount: 0,
                    rowMessages);
            }

            throw;
        }
        finally
        {
            if (tempPath is not null && File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private async Task RollBackFailedFileAsync(
        List<Guid> transactionIds,
        CancellationToken cancellationToken)
    {
        if (transactionIds.Count == 0)
        {
            return;
        }

        List<TransactionEntity> batchTransactions = await dbContext.Transactions
            .Where(t => transactionIds.Contains(t.Id))
            .ToListAsync(cancellationToken);
        foreach (TransactionEntity transaction in batchTransactions)
        {
            dbContext.Transactions.Remove(transaction);
        }

        if (batchTransactions.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<int> CountFallbackCandidatesAsync(
        DateOnly date,
        decimal amount,
        string normalizedName,
        CancellationToken cancellationToken)
    {
        List<TransactionEntity> sameDateAmount = await dbContext.Transactions
            .AsNoTracking()
            .Where(t => t.TransactionDate == date && t.Amount == amount && t.MonzoTransactionId == null)
            .ToListAsync(cancellationToken);

        return sameDateAmount.Count(t => DescriptionNormalizer.Normalize(t.Name) == normalizedName);
    }

    private static FileImportResult RejectedFile(
        Guid uploadId,
        string fileName,
        FileImportStatus status,
        List<RowMessage> rowMessages,
        int rowsProcessed = 0) =>
        StatementImportOutcomeBuilder.BuildFileResult(
            uploadId,
            fileName,
            status,
            rowsProcessed,
            netNewStored: 0,
            duplicateCount: 0,
            failedRowCount: rowMessages.Count(m => m.RowNumber > 0 && m.Kind == RowImportKind.Failed),
            ambiguityWarningCount: 0,
            transferExcludedCount: 0,
            rowMessages);

    private void EnsureMonzoAssociation(
        string? fileDerivedFingerprint,
        MonzoAccountAssociationEntity? association)
    {
        if (association is null)
        {
            dbContext.MonzoAccounts.Add(new MonzoAccountAssociationEntity
            {
                Id = Guid.NewGuid(),
                OwnerKey = ownerAccessor.OwnerKey,
                AccountFingerprint = fileDerivedFingerprint,
                EstablishedAt = DateTimeOffset.UtcNow,
                ConfirmedByUser = true,
            });
            return;
        }

        association.ConfirmedByUser = true;
        association.EstablishedAt ??= DateTimeOffset.UtcNow;
        if (fileDerivedFingerprint is not null && string.IsNullOrWhiteSpace(association.AccountFingerprint))
        {
            association.AccountFingerprint = fileDerivedFingerprint;
        }
    }

    /// <summary>
    /// v1 Monzo CSV exports do not include a dedicated account identifier column; extend when metadata is available.
    /// </summary>
    private static string? ExtractFileDerivedAccountFingerprint(MonzoParseResult parseResult)
    {
        _ = parseResult;
        return null;
    }

    /// <summary>
    /// Test-only fault injection when <c>POTSURE_SIMULATE_IMPORT_FAILURE</c> matches the file name.
    /// </summary>
    private static void ThrowIfSimulatedMidFileFailure(string fileName)
    {
        string? simulatedFile = Environment.GetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE");
        if (simulatedFile is not null
            && string.Equals(fileName, simulatedFile, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Simulated mid-file import failure for automated tests.");
        }
    }

    /// <summary>
    /// Test-only fault injection when <c>POTSURE_SIMULATE_IMPORT_SIDE_EFFECT_FAILURE</c> matches the file name.
    /// </summary>
    private static void ThrowIfSimulatedSideEffectFailure(string fileName)
    {
        string? simulatedFile = Environment.GetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_SIDE_EFFECT_FAILURE");
        if (simulatedFile is not null
            && string.Equals(fileName, simulatedFile, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Simulated import side-effect failure for automated tests.");
        }
    }

    private static Dictionary<string, string> BuildDefaultColumnMap(MonzoColumnMappingPreview layout)
    {
        Dictionary<string, string> mapping = new(StringComparer.Ordinal);
        foreach (string required in layout.RequiredHeaders)
        {
            string match = required;
            foreach (string fileHeader in layout.FileHeaders)
            {
                if (string.Equals(fileHeader, required, StringComparison.OrdinalIgnoreCase))
                {
                    match = fileHeader;
                    break;
                }
            }

            mapping[required] = match;
        }

        return mapping;
    }
}

#pragma warning restore CA1848, CA1873
