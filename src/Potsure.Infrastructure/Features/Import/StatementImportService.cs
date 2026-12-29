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
    int ParsedRowCount,
    int ParseErrorCount,
    bool RequiresAccountConfirmation,
    IReadOnlyList<string> PreviewErrors);

public sealed class StatementImportService(
    PotsureUserStateContext dbContext,
    StatementUploadRepository uploadRepository,
    StatementImportSessionRepository sessionRepository,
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
                parseResult.Rows.Count,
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
        StatementImportSessionEntity session = await sessionRepository.CreateAsync(cancellationToken);

        HashSet<TransactionDedupeKey> sessionKeys = await LoadExistingDedupeKeysAsync(cancellationToken);
        List<FileImportResult> fileResults = [];
        List<string> sessionMessages = [];
        string? postImportWarning = null;

        foreach (ImportSessionFileRequest fileRequest in files)
        {
            MonzoAccountAssociationEntity? association = await dbContext.MonzoAccounts
                .SingleOrDefaultAsync(cancellationToken);
            FileImportResult fileResult = await ProcessFileInSessionAsync(
                session.Id,
                fileRequest,
                columnMap,
                sessionKeys,
                association,
                cancellationToken);
            fileResults.Add(fileResult);
            if (fileResult.Status is FileImportStatus.RejectedAccount)
            {
                string accountMessage = fileResult.RowMessages.Count > 0
                    ? fileResult.RowMessages[0].Reason
                    : "This file appears to be from a different Monzo account.";
                sessionMessages.Add(accountMessage);
            }
        }

        int accepted = fileResults.Sum(f => f.AcceptedCount);
        int duplicate = fileResults.Sum(f => f.DuplicateCount);
        int failedRows = fileResults.Sum(f => f.FailedRowCount);
        int ambiguity = fileResults.Sum(f => f.AmbiguityWarningCount);

        string summaryJson = JsonSerializer.Serialize(sessionMessages);
        await sessionRepository.CompleteAsync(
            session.Id,
            accepted,
            duplicate,
            failedRows,
            ambiguity,
            summaryJson,
            persistChanges: true,
            cancellationToken);

        if (accepted > 0)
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
                    "Import session {SessionId} post-import attribution failed for owner {OwnerKey}",
                    session.Id,
                    ownerAccessor.OwnerKey);
                postImportWarning =
                    "Import completed but automatic attribution could not run. You can assign transactions manually.";
                sessionMessages.Add(postImportWarning);
            }
        }

        return new StatementImportSessionResult(
            session.Id,
            accepted,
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

        int transferExcluded = 0;
        if (file.Status == FileImportStatus.Completed && file.UploadId != Guid.Empty)
        {
            StatementUploadEntity? upload = await dbContext.StatementUploads
                .AsNoTracking()
                .SingleOrDefaultAsync(u => u.Id == file.UploadId, cancellationToken);
            transferExcluded = upload?.TransferExcludedCount ?? 0;
        }

        return new StatementImportSummary(
            file.UploadId,
            file.AcceptedCount,
            file.FailedRowCount,
            file.DuplicateCount,
            transferExcluded,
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
        Guid sessionId,
        ImportSessionFileRequest fileRequest,
        IReadOnlyDictionary<string, string>? columnMap,
        HashSet<TransactionDedupeKey> sessionKeys,
        MonzoAccountAssociationEntity? association,
        CancellationToken cancellationToken)
    {
        string? tempPath = null;
        StatementUploadEntity? upload = null;
        bool committed = false;
        bool importBatchMutated = false;
        List<RowMessage> rowMessages = [];
        try
        {
            tempPath = Path.GetTempFileName();
            await using (FileStream tempStream = File.Create(tempPath))
            {
                await fileRequest.Content.CopyToAsync(tempStream, cancellationToken);
            }

            upload = await uploadRepository.CreatePendingAsync(
                fileRequest.FileName,
                sessionId,
                persistChanges: false,
                cancellationToken);

            await using FileStream readStream = File.OpenRead(tempPath);
            MonzoColumnMappingPreview layout = await MonzoCsvParser.PreviewColumnMappingAsync(
                readStream,
                cancellationToken);

            if (!MonzoAccountValidator.IsMonzoLayout(layout.FileHeaders))
            {
                await uploadRepository.FailAsync(upload.Id, cancellationToken);
                rowMessages.Add(new RowMessage(0, RowImportKind.Failed, "This file does not match a supported Monzo export layout."));
                return RejectedFile(upload, FileImportStatus.RejectedLayout, rowMessages);
            }

            readStream.Seek(0, SeekOrigin.Begin);
            MonzoParseResult parseResult = await MonzoCsvParser.ParseAsync(readStream, columnMap, cancellationToken);

            if (parseResult.Rows.Count == 0 && parseResult.Errors.Count > 0
                && parseResult.Errors.Any(e => string.Equals(e.Reason, "Empty file", StringComparison.Ordinal)))
            {
                await uploadRepository.FailAsync(upload.Id, cancellationToken);
                rowMessages.Add(new RowMessage(0, RowImportKind.Failed, "The file is empty."));
                return RejectedFile(upload, FileImportStatus.Failed, rowMessages);
            }

            string? limitMessage = MonzoImportValidator.ValidateDataRowCount(parseResult.TotalDataLineCount);
            if (limitMessage is not null)
            {
                await uploadRepository.FailAsync(upload.Id, cancellationToken);
                rowMessages.Add(new RowMessage(0, RowImportKind.Failed, limitMessage));
                return RejectedFile(upload, FileImportStatus.RejectedLimits, rowMessages);
            }

            List<string> skippedReasons = parseResult.Errors
                .Select(e => $"Row {e.RowNumber}: {e.Reason}")
                .ToList();
            foreach (MonzoParseError error in parseResult.Errors)
            {
                rowMessages.Add(new RowMessage(error.RowNumber, RowImportKind.Failed, error.Reason));
            }

            string? fileDerivedFingerprint = ExtractFileDerivedAccountFingerprint(parseResult);
            MonzoAccountValidationResult accountResult = MonzoAccountValidator.ValidateAssociation(
                fileDerivedFingerprint,
                association?.AccountFingerprint,
                userConfirmedAccount: true,
                association is not null);

            if (accountResult.Outcome == MonzoAccountValidationOutcome.DifferentAccountRejected)
            {
                await uploadRepository.FailAsync(upload.Id, cancellationToken);
                string reason = accountResult.Detail ?? "Different Monzo account.";
                rowMessages.Add(new RowMessage(0, RowImportKind.Failed, reason));
                skippedReasons.Add(reason);
                return RejectedFile(upload, FileImportStatus.RejectedAccount, rowMessages);
            }

            if (parseResult.Rows.Count == 0)
            {
                await uploadRepository.CompleteAsync(
                    upload.Id,
                    new ImportStatistics(0, parseResult.Errors.Count, 0, 0),
                    skippedReasons,
                    persistChanges: true,
                    cancellationToken);
                rowMessages.Add(new RowMessage(0, RowImportKind.Failed, "No transaction rows were found in this file."));
                return new FileImportResult(
                    upload.Id,
                    upload.FileName,
                    FileImportStatus.Completed,
                    0,
                    0,
                    parseResult.Errors.Count,
                    0,
                    rowMessages);
            }

            TransactionWithinFileDeduplicationResult withinFile =
                TransactionDeduplicator.DeduplicateWithinFile(parseResult.Rows);
            int inFileDuplicateCount = withinFile.SkippedDuplicates.Count;
            foreach (WithinFileDuplicateSkip skip in withinFile.SkippedDuplicates)
            {
                rowMessages.Add(new RowMessage(skip.Row.SourceRowNumber, RowImportKind.Duplicate, skip.Reason));
                skippedReasons.Add(skip.Reason);
            }

            List<TransactionEntity> entities = [];
            int crossFileDuplicateCount = 0;
            int ambiguityCount = 0;
            int transferExcluded = 0;

            foreach (MonzoCsvRow row in withinFile.UniqueRows)
            {
                TransactionDedupeKey key = TransactionDeduplicator.CreateKey(row);
                if (!sessionKeys.Add(key))
                {
                    crossFileDuplicateCount++;
                    rowMessages.Add(new RowMessage(
                        row.SourceRowNumber,
                        RowImportKind.Duplicate,
                        "Already imported from an earlier file or upload."));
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
                        rowMessages.Add(new RowMessage(
                            row.SourceRowNumber,
                            RowImportKind.AcceptedWithAmbiguity,
                            "Multiple existing transactions match this date, amount, and payee. Imported as a new transaction."));
                    }
                }

                TransactionKind kind = TransactionClassifier.Classify(row);
                if (kind is TransactionKind.InternalTransfer or TransactionKind.PotMovement)
                {
                    transferExcluded++;
                }

                entities.Add(new TransactionEntity
                {
                    Id = Guid.NewGuid(),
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
                    UploadBatchId = upload.Id,
                    DedupeKey = key.Value,
                });
            }

            int duplicateTotal = inFileDuplicateCount + crossFileDuplicateCount;
            ImportStatistics statistics = new(
                entities.Count,
                parseResult.Errors.Count,
                duplicateTotal,
                transferExcluded);

            await UserStateExecutionStrategy.ExecuteAsync(async () =>
            {
                importBatchMutated = true;
                dbContext.Transactions.AddRange(entities);
                EnsureMonzoAssociation(fileDerivedFingerprint, association);
                await uploadRepository.CompleteAsync(
                    upload.Id,
                    statistics,
                    skippedReasons,
                    ambiguityCount,
                    persistChanges: false,
                    cancellationToken);
                await profileSeeder.EnsureProfileAsync(persistChanges: false, cancellationToken);

                Dictionary<string, string> mapToRemember = columnMap is { Count: > 0 }
                    ? columnMap.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal)
                    : BuildDefaultColumnMap(layout);
                RememberedMonzoColumnMapping remembered = new(layout.FileHeaders, mapToRemember);
                await uploadRepository.SaveRememberedColumnMappingJsonAsync(
                    JsonSerializer.Serialize(remembered),
                    persistChanges: false,
                    cancellationToken);

                await dbContext.SaveChangesAsync(cancellationToken);
                ThrowIfSimulatedMidFileFailure(fileRequest.FileName);
                committed = true;
            });

            logger.LogInformation(
                "Statement import {UploadId} completed for owner {OwnerKey}: imported {ImportedCount}, deduped {DedupedCount}, skipped {SkippedCount}",
                upload.Id,
                ownerAccessor.OwnerKey,
                entities.Count,
                duplicateTotal,
                statistics.SkippedCount);

            return new FileImportResult(
                upload.Id,
                upload.FileName,
                FileImportStatus.Completed,
                entities.Count,
                duplicateTotal,
                parseResult.Errors.Count,
                ambiguityCount,
                rowMessages);
        }
        catch (Exception ex)
        {
            if (upload is not null)
            {
                logger.LogError(
                    ex,
                    "Statement import {UploadId} failed for owner {OwnerKey}",
                    upload.Id,
                    ownerAccessor.OwnerKey);
            }

            if (upload is not null && !committed)
            {
                if (importBatchMutated)
                {
                    await dbContext.ReloadFromStoreAsync(cancellationToken);
                }

                await RollBackFailedFileAsync(upload, cancellationToken);
                rowMessages.Add(new RowMessage(0, RowImportKind.Failed, "Import failed before completing. No transactions were kept from this file."));
                return new FileImportResult(
                    upload.Id,
                    upload.FileName,
                    FileImportStatus.RolledBack,
                    0,
                    0,
                    0,
                    0,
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

    private async Task RollBackFailedFileAsync(StatementUploadEntity upload, CancellationToken cancellationToken)
    {
        List<TransactionEntity> batchTransactions = await dbContext.Transactions
            .Where(t => t.UploadBatchId == upload.Id)
            .ToListAsync(cancellationToken);
        foreach (TransactionEntity transaction in batchTransactions)
        {
            dbContext.Transactions.Remove(transaction);
        }

        await uploadRepository.FailAsync(
            upload.Id,
            cancellationToken,
            StatementUploadStatus.RolledBack);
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
        StatementUploadEntity upload,
        FileImportStatus status,
        List<RowMessage> rowMessages) =>
        new(
            upload.Id,
            upload.FileName,
            status,
            0,
            0,
            rowMessages.Count(m => m.Kind == RowImportKind.Failed),
            0,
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
