using CommunityToolkit.Mvvm.ComponentModel;

namespace EssApp.Models;

public partial class InboxItem : ObservableObject
{
    public AppNotification Notification { get; init; } = new();
    public string SenderName { get; init; } = string.Empty;
    public string SenderInitials { get; init; } = string.Empty;
    public string? SenderPhotoUrl { get; init; }
    public Color AvatarColor { get; init; } = Color.FromArgb("#0078D4");
    public string Summary => Notification.Body;
    public string TimeAgoText => Notification.TimeAgoText;
    public bool IsActionRequired => !IsArchived && (Notification.ActionRequired
        || Notification.Type is NotificationTypes.LeaveToApprove or NotificationTypes.ClaimToApprove);
    public bool IsUnread => !Notification.IsRead;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAvatarPhoto))]
    [NotifyPropertyChangedFor(nameof(HasNoAvatarPhoto))]
    private ImageSource? avatarSource;

    public bool HasAvatarPhoto => AvatarSource is not null;
    public bool HasNoAvatarPhoto => AvatarSource is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActionRequired))]
    private bool isArchived;

    public void NotifyReadChanged() => OnPropertyChanged(nameof(IsUnread));
}
