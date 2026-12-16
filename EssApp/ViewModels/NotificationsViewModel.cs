using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;
using EssApp.Services.Push;

namespace EssApp.ViewModels;

public partial class NotificationsViewModel : BaseViewModel
{
    private static readonly Color[] AvatarPalette =
    [
        Color.FromArgb("#0078D4"),
        Color.FromArgb("#038387"),
        Color.FromArgb("#8764B8"),
        Color.FromArgb("#CA5010"),
        Color.FromArgb("#498205"),
        Color.FromArgb("#C239B3"),
        Color.FromArgb("#2563EB"),
        Color.FromArgb("#0F766E")
    ];

    private readonly IEssApiService _api;
    private readonly NotificationRouter _router;
    private readonly IPushNotificationService _push;
    private readonly Dictionary<string, byte[]?> _photoCache = new(StringComparer.Ordinal);
    private IReadOnlyList<InboxItem> _allItems = [];
    private int _loadGeneration;

    public const string ActionRequiredTab = "Action required";
    public const string NotificationTab = "Notification";
    public const string ArchiveTab = "Archive";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    private int unreadCount;

    public bool HasUnread => UnreadCount > 0;
    public int ActionRequiredCount => _allItems.Count(item => item.IsActionRequired && !item.IsArchived);
    public int NotificationCount => _allItems.Count(item => !item.IsActionRequired && !item.IsArchived);
    public int ArchiveCount => _allItems.Count(item => item.IsArchived);

    private string _selectedTab = ActionRequiredTab;
    public string SelectedTab
    {
        get => _selectedTab;
        private set => SetProperty(ref _selectedTab, value);
    }

    public ObservableCollection<InboxItem> Items { get; } = new();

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
        var gen = ++_loadGeneration;
        var notifications = await _api.GetNotificationsAsync(includeArchived: true);

        _allItems = notifications.Select(notification =>
        {
            var senderName = !string.IsNullOrWhiteSpace(notification.SenderName)
                ? notification.SenderName
                : "FrogFrame System";
            var initials = !string.IsNullOrWhiteSpace(notification.SenderInitials)
                ? notification.SenderInitials
                : BuildInitials(senderName);

            ImageSource? cachedSource = null;
            if (!string.IsNullOrWhiteSpace(notification.SenderPhotoUrl)
                && _photoCache.TryGetValue(notification.SenderPhotoUrl, out var cachedBytes)
                && cachedBytes is { Length: > 0 })
            {
                cachedSource = ImageSource.FromStream(() => new MemoryStream(cachedBytes));
            }

            return new InboxItem
            {
                Notification = notification,
                SenderName = senderName,
                SenderInitials = initials,
                SenderPhotoUrl = notification.SenderPhotoUrl,
                AvatarColor = PickAvatarColor(senderName),
                AvatarSource = cachedSource,
                IsArchived = notification.IsArchived
            };
        }).ToList();

        RefreshCounts();
        ApplyFilter();
        _push.ClearBadge();

        _ = LoadMissingAvatarsAsync(_allItems, gen);
    }

    private async Task LoadMissingAvatarsAsync(IReadOnlyList<InboxItem> items, int generation)
    {
        var urlsToFetch = items
            .Where(i => i.AvatarSource is null && !string.IsNullOrWhiteSpace(i.SenderPhotoUrl))
            .Select(i => i.SenderPhotoUrl!)
            .Where(url => !_photoCache.ContainsKey(url))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (urlsToFetch.Count == 0) return;

        foreach (var url in urlsToFetch)
        {
            if (generation != _loadGeneration) return;
            try
            {
                var data = await _api.GetEmployeePhotoAsync(url);
                _photoCache[url] = data;
            }
            catch
            {
                _photoCache[url] = null;
            }
        }

        if (generation != _loadGeneration) return;

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            if (generation != _loadGeneration) return;
            foreach (var item in items)
            {
                if (item.AvatarSource is not null || string.IsNullOrWhiteSpace(item.SenderPhotoUrl))
                    continue;
                if (_photoCache.TryGetValue(item.SenderPhotoUrl, out var data) && data is { Length: > 0 })
                    item.AvatarSource = ImageSource.FromStream(() => new MemoryStream(data));
            }
        });
    }

    [RelayCommand]
    private void ShowActionRequired() => SelectTab(ActionRequiredTab);

    [RelayCommand]
    private void ShowNotifications() => SelectTab(NotificationTab);

    [RelayCommand]
    private void ShowArchive() => SelectTab(ArchiveTab);

    private void SelectTab(string tab)
    {
        SelectedTab = tab;
        ApplyFilter();
    }

    private void RefreshCounts()
    {
        UnreadCount = _allItems.Count(item => !item.IsArchived && !item.Notification.IsRead);
        OnPropertyChanged(nameof(ActionRequiredCount));
        OnPropertyChanged(nameof(NotificationCount));
        OnPropertyChanged(nameof(ArchiveCount));
    }

    private void ApplyFilter()
    {
        var filtered = SelectedTab switch
        {
            ActionRequiredTab => _allItems.Where(item => item.IsActionRequired && !item.IsArchived),
            NotificationTab => _allItems.Where(item => !item.IsActionRequired && !item.IsArchived),
            _ => _allItems.Where(item => item.IsArchived)
        };

        Items.Clear();
        foreach (var item in filtered) Items.Add(item);
    }

    [RelayCommand]
    private async Task ToggleArchiveAsync(InboxItem? item)
    {
        if (item is null) return;

        var targetArchived = !item.IsArchived;
        var prevRead = item.Notification.IsRead;
        item.IsArchived = targetArchived;
        item.Notification.IsArchived = targetArchived;
        if (targetArchived)
        {
            item.Notification.IsRead = true;
            item.NotifyReadChanged();
        }

        RefreshCounts();
        ApplyFilter();

        try
        {
            if (targetArchived)
                await _api.ArchiveNotificationAsync(item.Notification.Id);
            else
                await _api.UnarchiveNotificationAsync(item.Notification.Id);
            _router.RaiseChanged();
        }
        catch (Exception ex)
        {
            // Revert optimistic state if the server call failed.
            item.IsArchived = !targetArchived;
            item.Notification.IsArchived = !targetArchived;
            item.Notification.IsRead = prevRead;
            item.NotifyReadChanged();
            RefreshCounts();
            ApplyFilter();
            await Dialog.AlertAsync("Archive failed", ex.Message);
        }
    }

    [RelayCommand]
    private async Task OpenAsync(InboxItem? item)
    {
        if (item is null) return;
        var notification = item.Notification;

        if (!notification.IsRead)
        {
            try
            {
                await _api.MarkNotificationReadAsync(notification.Id);
                notification.IsRead = true;
                item.NotifyReadChanged();
                RefreshCounts();
                _router.RaiseChanged();
            }
            catch
            {
                // Ignore read-marking errors and continue navigating
            }
        }

        if (!string.IsNullOrWhiteSpace(notification.DocType) && !string.IsNullOrWhiteSpace(notification.DocName))
        {
            await Shell.Current.GoToAsync(AppShell.Routes.DocumentSheet, new Dictionary<string, object>
            {
                ["DocType"] = notification.DocType,
                ["DocName"] = notification.DocName,
                ["NotificationTitle"] = notification.Title,
                ["NotificationBody"] = notification.Body,
            });
            return;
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

    private static string BuildInitials(string name)
    {
        var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "?";
        if (parts.Length == 1)
            return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0][..1].ToUpperInvariant();
        return string.Concat(char.ToUpperInvariant(parts[0][0]), char.ToUpperInvariant(parts[^1][0]));
    }

    private static Color PickAvatarColor(string name)
    {
        var hash = StringComparer.OrdinalIgnoreCase.GetHashCode(name.Trim()) & 0x7FFFFFFF;
        return AvatarPalette[hash % AvatarPalette.Length];
    }
}
