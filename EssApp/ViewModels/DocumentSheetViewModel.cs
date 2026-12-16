using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

/// <summary>
/// Full paper-style read-only document sheet for Android ESS Inbox & Approvals: displays all visible form sections,
/// empty optional fields ("—"), child tables, inline file/receipt previews, document attachments, workflow progress,
/// approval/comment history, and workflow decision buttons.
/// </summary>
public partial class DocumentSheetViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;
    private string _docType = string.Empty;
    private string _docName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSheet), nameof(PageTitle))]
    private DocumentSheet? sheet;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotificationContext))]
    private string? notificationTitle;

    [ObservableProperty]
    private string? notificationBody;

    [ObservableProperty]
    private string note = string.Empty;

    public bool HasSheet => Sheet is not null;
    public bool HasNotificationContext => !string.IsNullOrWhiteSpace(NotificationTitle);
    public string PageTitle => Sheet is { } s ? $"{s.DocTypeTitle}" : "Document Details";

    public DocumentSheetViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("DocType", out var dt) && dt is string docType)
            _docType = docType;
        if (query.TryGetValue("DocName", out var dn) && dn is string docName)
            _docName = docName;
        NotificationTitle = query.TryGetValue("NotificationTitle", out var nt) ? nt as string : null;
        NotificationBody = query.TryGetValue("NotificationBody", out var nb) ? nb as string : null;

        if (!string.IsNullOrWhiteSpace(_docType) && !string.IsNullOrWhiteSpace(_docName))
            _ = LoadAsync();
    }

    public Task LoadAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(_docType) || string.IsNullOrWhiteSpace(_docName)) return;
        Sheet = await _api.GetDocumentSheetAsync(_docType, _docName);
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private Task OpenFieldFileAsync(DocumentSheetField? field) =>
        field?.FileUrl is { Length: > 0 } url
            ? OpenFileUrlAsync(url, field.FileName ?? field.Label)
            : Task.CompletedTask;

    [RelayCommand]
    private Task OpenCellFileAsync(DocumentSheetCell? cell) =>
        cell?.FileUrl is { Length: > 0 } url
            ? OpenFileUrlAsync(url, cell.FileName ?? cell.Label)
            : Task.CompletedTask;

    [RelayCommand]
    private Task OpenAttachmentAsync(DocumentSheetAttachment? attachment) =>
        attachment?.Url is { Length: > 0 } url
            ? OpenFileUrlAsync(url, attachment.FileName)
            : Task.CompletedTask;

    private Task OpenFileUrlAsync(string relativeUrl, string fileName) => RunAsync(async () =>
    {
        var path = await _api.DownloadFileToCacheAsync(relativeUrl, fileName);
        await Launcher.Default.OpenAsync(new OpenFileRequest(fileName, new ReadOnlyFile(path)));
    });

    [RelayCommand]
    private async Task ExecuteActionAsync(DocumentSheetAction? action)
    {
        if (action is null || Sheet is null) return;

        var trimmedNote = Note?.Trim();
        if (action.RequireComment && string.IsNullOrWhiteSpace(trimmedNote))
        {
            await Dialog.AlertAsync("Note required", $"Please enter a note before choosing '{action.Action}'.");
            return;
        }

        var confirm = await Dialog.ConfirmAsync(
            action.Action,
            $"Confirm '{action.Action}' on {Sheet.DocTypeTitle} {Sheet.Name}?",
            action.Action,
            "Cancel");
        if (!confirm) return;

        await RunAsync(async () =>
        {
            Sheet = await _api.RunDocumentActionAsync(Sheet.DocType, Sheet.Name, action.Action,
                string.IsNullOrWhiteSpace(trimmedNote) ? null : trimmedNote);
            Note = string.Empty;
            await Dialog.AlertAsync(action.Action, $"{Sheet.Name} is now {Sheet.State}.");
        });
    }
}
