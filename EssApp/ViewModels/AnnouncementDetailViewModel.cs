using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public sealed record AnnouncementImagePreview(AnnouncementMedia Media, ImageSource Source);

public partial class AnnouncementDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(CanAcknowledge),
        nameof(IsAcknowledged),
        nameof(HasAudience),
        nameof(HasOwner),
        nameof(HasDocuments))]
    private Announcement? announcement;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBannerImage))]
    private ImageSource? bannerImageSource;

    public ObservableCollection<AnnouncementImagePreview> ExtraImages { get; } = new();
    public bool HasExtraImages => ExtraImages.Count > 0;

    public bool CanAcknowledge => Announcement?.CanAcknowledge ?? false;
    public bool IsAcknowledged => Announcement is { RequireAcknowledgment: true, Acknowledged: true };
    public bool HasBannerImage => BannerImageSource is not null;
    public bool HasAudience => Announcement?.HasAudience ?? false;
    public bool HasOwner => Announcement?.HasOwner ?? false;
    public bool HasDocuments => Announcement?.HasDocuments ?? false;

    public AnnouncementDetailViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
        ExtraImages.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasExtraImages));
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Announcement", out var value) && value is Announcement item)
        {
            Announcement = item;
            _ = LoadDetailAsync(item);
        }
    }

    private Task LoadDetailAsync(Announcement summary) => RunAsync(async () =>
    {
        var detail = await _api.GetAnnouncementDetailAsync(summary.Id);
        Announcement = detail;
        await LoadMediaPreviewsAsync(detail);
    });

    private async Task LoadMediaPreviewsAsync(Announcement detail)
    {
        BannerImageSource = null;
        ExtraImages.Clear();

        if (!string.IsNullOrWhiteSpace(detail.BannerImageUrl))
        {
            var bannerBytes = await _api.GetEmployeePhotoAsync(detail.BannerImageUrl);
            if (bannerBytes is { Length: > 0 })
                BannerImageSource = ImageSource.FromStream(() => new MemoryStream(bannerBytes));
        }

        var bannerId = detail.BannerImage?.Id;
        foreach (var img in detail.Images)
        {
            if (!string.IsNullOrEmpty(bannerId) && string.Equals(img.Id, bannerId, StringComparison.Ordinal))
                continue;

            var url = string.IsNullOrWhiteSpace(img.Url) ? img.DownloadUrl : img.Url;
            if (string.IsNullOrWhiteSpace(url)) continue;

            var bytes = await _api.GetEmployeePhotoAsync(url);
            if (bytes is { Length: > 0 })
                ExtraImages.Add(new AnnouncementImagePreview(img, ImageSource.FromStream(() => new MemoryStream(bytes))));
        }
    }

    [RelayCommand]
    private Task OpenBannerAsync() =>
        Announcement?.BannerImage is { } banner
            ? OpenMediaAsync(banner)
            : Task.CompletedTask;

    [RelayCommand]
    private Task OpenImagePreviewAsync(AnnouncementImagePreview? preview) =>
        preview is null ? Task.CompletedTask : OpenMediaAsync(preview.Media);

    [RelayCommand]
    private Task OpenMediaAsync(AnnouncementMedia? media)
    {
        if (media is null) return Task.CompletedTask;
        var url = string.IsNullOrWhiteSpace(media.DownloadUrl) ? media.Url : media.DownloadUrl;
        if (string.IsNullOrWhiteSpace(url)) return Task.CompletedTask;

        return RunAsync(async () =>
        {
            var path = await _api.DownloadFileToCacheAsync(url, media.FileName);
            await Launcher.Default.OpenAsync(new OpenFileRequest(media.FileName, new ReadOnlyFile(path)));
        });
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
