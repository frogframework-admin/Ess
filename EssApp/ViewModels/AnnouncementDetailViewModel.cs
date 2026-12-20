using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class AnnouncementDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAcknowledge), nameof(IsAcknowledged))]
    private Announcement? announcement;

    public bool CanAcknowledge => Announcement?.CanAcknowledge ?? false;
    public bool IsAcknowledged => Announcement is { RequireAcknowledgment: true, Acknowledged: true };

    public AnnouncementDetailViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Announcement", out var value) && value is Announcement item)
            Announcement = item;
    }

    [RelayCommand]
    private async Task AcknowledgeAsync()
    {
        if (Announcement is null || !Announcement.CanAcknowledge) return;

        await RunAsync(async () =>
        {
            await _api.AcknowledgeAnnouncementAsync(Announcement.Id);
            Announcement.Acknowledged = true;
            OnPropertyChanged(nameof(Announcement));
            OnPropertyChanged(nameof(CanAcknowledge));
            OnPropertyChanged(nameof(IsAcknowledged));
        });
    }
}
