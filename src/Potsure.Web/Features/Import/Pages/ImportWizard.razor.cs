using BlazorBlueprint.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Potsure.Infrastructure.Features.Import;
using Potsure.Statements;
using Potsure.Web.Security;

namespace Potsure.Web.Features.Import.Pages;

public partial class ImportWizard
{
    [Inject]
    private StatementImportService ImportService { get; set; } = null!;

    private bool _isBusy;
    private bool _awaitingMappingConfirmation;
    private bool _mappingConfirmed;
    private string? _errorMessage;
    private StatementImportSessionResult? _sessionResult;
    private StatementImportBatchPreview? _batchPreview;
    private Dictionary<string, string> _columnMapping = new(StringComparer.Ordinal);
    private IReadOnlyList<FileUploadItem> _uploadFiles = Array.Empty<FileUploadItem>();
    private IReadOnlyList<PendingImportFile> _pendingFiles = Array.Empty<PendingImportFile>();

    private IReadOnlyList<string> MappingRequiredHeaders =>
        _batchPreview?.LayoutPreview.ColumnMapping.RequiredHeaders ?? Array.Empty<string>();

    private async Task OnUploadFilesChangedAsync(IReadOnlyList<FileUploadItem> files)
    {
        _uploadFiles = files;
        _errorMessage = null;
        _sessionResult = null;
        _batchPreview = null;
        _awaitingMappingConfirmation = false;
        _mappingConfirmed = false;
        _pendingFiles = Array.Empty<PendingImportFile>();

        if (files.Count == 0)
        {
            return;
        }

        List<PendingImportFile> loaded = new(files.Count);
        foreach (FileUploadItem item in files)
        {
            IBrowserFile file = item.File;
            await using Stream stream = file.OpenReadStream(maxAllowedSize: MonzoImportLimits.MaxUploadBytes);
            using MemoryStream buffer = new();
            await stream.CopyToAsync(buffer);
            UserInputSanitizer.EnsureUploadSize(buffer.Length);
            loaded.Add(new PendingImportFile(file.Name, buffer.ToArray()));
        }

        _pendingFiles = loaded;
        await LoadPreviewAsync();
    }

    private async Task LoadPreviewAsync()
    {
        if (_pendingFiles.Count == 0)
        {
            return;
        }

        _errorMessage = null;
        try
        {
            List<(string FileName, Stream Content)> previewInputs = new(_pendingFiles.Count);
            foreach (PendingImportFile file in _pendingFiles)
            {
                previewInputs.Add((file.FileName, new MemoryStream(file.Content)));
            }

            try
            {
                _batchPreview = await ImportService.PreviewBatchAsync(
                    previewInputs,
                    userConfirmedAccount: false);
            }
            finally
            {
                foreach ((_, Stream stream) in previewInputs)
                {
                    await stream.DisposeAsync();
                }
            }

            StatementImportPreview layoutPreview = _batchPreview.LayoutPreview;
            if (!_batchPreview.HasLayoutSupportedFile)
            {
                _errorMessage = MonzoLayoutMessages.UnsupportedLayoutMessage(
                    layoutPreview.ColumnMapping.MissingRequiredHeaders);
                _awaitingMappingConfirmation = false;
                return;
            }

            _awaitingMappingConfirmation = true;
            _columnMapping = BuildDefaultColumnMapping(layoutPreview);

            RememberedMonzoColumnMapping? remembered =
                await ImportService.GetRememberedColumnMappingAsync();
            if (remembered is not null && remembered.MatchesLayout(layoutPreview.ColumnMapping.FileHeaders))
            {
                _columnMapping = remembered.ColumnMap.ToDictionary(
                    static pair => pair.Key,
                    static pair => pair.Value,
                    StringComparer.Ordinal);
            }
        }
        catch (Exception)
        {
            _errorMessage = "We could not read that file. Check the format and try again.";
        }
    }

    private Task ConfirmMappingAsync()
    {
        _mappingConfirmed = true;
        return RunImportAsync();
    }

    private Task ImportWithoutConfirmationAsync() => RunImportAsync();

    private async Task RunImportAsync()
    {
        if (_pendingFiles.Count == 0)
        {
            return;
        }

        if (_awaitingMappingConfirmation && !_mappingConfirmed)
        {
            return;
        }

        _isBusy = true;
        _errorMessage = null;
        try
        {
            List<ImportSessionFileRequest> requests = new(_pendingFiles.Count);
            foreach (PendingImportFile file in _pendingFiles)
            {
                requests.Add(new ImportSessionFileRequest(file.FileName, new MemoryStream(file.Content)));
            }

            try
            {
                _sessionResult = await ImportService.ImportSessionAsync(requests, _columnMapping);
            }
            finally
            {
                foreach (ImportSessionFileRequest request in requests)
                {
                    await request.Content.DisposeAsync();
                }
            }

            _awaitingMappingConfirmation = false;
        }
        catch (Exception)
        {
            _errorMessage =
                "Import failed before completing. Try again; if it keeps failing, check the Aspire dashboard logs for the web resource.";
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void ResetWizard()
    {
        _sessionResult = null;
        _batchPreview = null;
        _pendingFiles = Array.Empty<PendingImportFile>();
        _uploadFiles = Array.Empty<FileUploadItem>();
        _awaitingMappingConfirmation = false;
        _mappingConfirmed = false;
        _errorMessage = null;
    }

    private static Dictionary<string, string> BuildDefaultColumnMapping(StatementImportPreview preview)
    {
        Dictionary<string, string> mapping = new(StringComparer.Ordinal);
        foreach (string required in preview.ColumnMapping.RequiredHeaders)
        {
            string match = required;
            foreach (string fileHeader in preview.ColumnMapping.FileHeaders)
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

    private sealed record PendingImportFile(string FileName, byte[] Content);
}
