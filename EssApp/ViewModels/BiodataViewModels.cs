using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class BiodataListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<BiodataChangeRequest> Items { get; } = new();

    public BiodataListViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetBiodataChangeRequestsAsync();
        Items.Clear();
        foreach (var i in items) Items.Add(i);
    }

    [RelayCommand]
    private Task NewAsync() => Shell.Current.GoToAsync(AppShell.Routes.NewBiodata);

    [RelayCommand]
    private async Task WithdrawAsync(BiodataChangeRequest? request)
    {
        if (request is null) return;
        var ok = await Dialog.ConfirmAsync("Withdraw request", "Withdraw this personal data change request?", "Withdraw", "Cancel");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.WithdrawBiodataChangeAsync(request.Name);
            await LoadCoreAsync();
        });
    }
}

public partial class NewBiodataViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private IReadOnlyList<BiodataCategory> _categories = [];

    public ObservableCollection<BiodataCategory> Categories { get; } = new();
    public ObservableCollection<BiodataField> Fields { get; } = new();

    [ObservableProperty] private BiodataCategory? selectedCategory;
    [ObservableProperty] private string reason = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowAttachment))] private bool attachmentRequired;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAttachment), nameof(HasNoAttachment), nameof(AttachmentText))]
    private ReceiptFile? attachment;

    public bool ShowAttachment => AttachmentRequired;
    public bool HasAttachment => Attachment is not null;
    public bool HasNoAttachment => Attachment is null;
    public string AttachmentText => Attachment is { } a ? $"{a.FileName} ({a.SizeText})" : string.Empty;

    public NewBiodataViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(async () =>
    {
        if (Categories.Count > 0) return;
        _categories = await _api.GetBiodataAsync();
        // Kategori tanpa kolom yang bisa diedit (mis. rekening bank) tetap tampil agar alasannya jelas.
        foreach (var c in _categories) Categories.Add(c);
        SelectedCategory = Categories.FirstOrDefault();
    });

    partial void OnSelectedCategoryChanged(BiodataCategory? value)
    {
        Fields.Clear();
        Attachment = null;
        AttachmentRequired = value?.AttachmentRequired ?? false;
        if (value is null) return;
        foreach (var f in value.Fields) Fields.Add(f);
    }

    [RelayCommand]
    private async Task PickPhotoAsync() => Attachment = await AttachmentPicker.PickPhotoAsync(Dialog) ?? Attachment;

    [RelayCommand]
    private async Task PickPdfAsync() => Attachment = await AttachmentPicker.PickPdfAsync(Dialog) ?? Attachment;

    [RelayCommand]
    private void RemoveAttachment() => Attachment = null;

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (SelectedCategory is null) return;

        if (!SelectedCategory.HasEditableFields)
        {
            await Dialog.AlertAsync("Not supported yet",
                "This category is a list (e.g. bank account) and cannot yet be requested in the app. Contact HR or use the web portal.");
            return;
        }

        var changed = Fields.Where(f => f.IsChanged).ToList();
        if (changed.Count == 0)
        {
            await Dialog.AlertAsync("No changes yet", "Enter at least one value different from the current data.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Reason))
        {
            await Dialog.AlertAsync("Reason required", "Enter the reason for the change.");
            return;
        }
        if (AttachmentRequired && Attachment is null)
        {
            await Dialog.AlertAsync("Attachment required", "This category requires supporting documents (family card, marriage book, tax card, etc.).");
            return;
        }

        var request = new NewBiodataChangeRequest(
            SelectedCategory.Name,
            changed.ToDictionary(f => f.Field, f => f.NewValue.Trim()),
            Reason.Trim(),
            Attachment);

        await RunAsync(async () =>
        {
            await _api.SubmitBiodataChangeAsync(request);
            await Dialog.AlertAsync("Submitted", "The personal data change request was sent for HR approval. The new data takes effect after approval.");
            await Shell.Current.GoToAsync("..");
        });
    }
}
