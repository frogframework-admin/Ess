using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;
using EssApp.Services.Push;

namespace EssApp.ViewModels;

public partial class NotificationsViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private readonly NotificationRouter _router;
    private readonly IPushNotificationService _push;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    private int unreadCount;

    public bool HasUnread => UnreadCount > 0;

    public ObservableCollection<AppNotification> Items { get; } = new();

    public NotificationsViewModel(IEssApiService api, NotificationRouter router, IPushNotificationService push,
                                  IDialogService dialog) : base(dialog)
    {
        _api = api;
        _router = router;
        _push = push;
    }

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetNotificationsAsync();
        Items.Clear();
        foreach (var n in items) Items.Add(n);
        UnreadCount = items.Count(n => !n.IsRead);
        _push.ClearBadge();
    }

    [RelayCommand]
    private async Task OpenAsync(AppNotification? notification)
    {
        if (notification is null) return;

        if (!notification.IsRead)
        {
            try
            {
                await _api.MarkNotificationReadAsync(notification.Id);
                notification.IsRead = true;
                _router.RaiseChanged();
            }
            catch
            {
                // Abaikan – tetap navigasi
            }
        }

        await NotificationRouter.NavigateAsync(notification.Type, notification.RefId);
    }

    [RelayCommand]
    private Task MarkAllReadAsync() => RunAsync(async () =>
    {
        await _api.MarkAllNotificationsReadAsync();
        await LoadCoreAsync();
        _router.RaiseChanged();
    });
}
