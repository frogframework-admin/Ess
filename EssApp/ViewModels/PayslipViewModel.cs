using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class PayslipViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public List<int> Years { get; } =
        Enumerable.Range(0, 5).Select(i => DateTime.Today.Year - i).ToList();

    [ObservableProperty]
    private int selectedYear = DateTime.Today.Year;

    public ObservableCollection<Payslip> Payslips { get; } = new();

    public PayslipViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    partial void OnSelectedYearChanged(int value) => _ = LoadAsync();

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetPayslipsAsync(SelectedYear);
        Payslips.Clear();
        foreach (var p in items) Payslips.Add(p);
    }

    [RelayCommand]
    private Task OpenDetailAsync(Payslip? payslip) =>
        payslip is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.PayslipDetail,
                new Dictionary<string, object> { ["Payslip"] = payslip });
}

public partial class PayslipDetailViewModel : BaseViewModel, IQueryAttributable
{
    [ObservableProperty]
    private Payslip? payslip;

    /// <summary>Nominal disembunyikan secara default; pengguna bisa menampilkannya sementara.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleAmountsText))]
    private bool showAmounts;

    public string ToggleAmountsText => ShowAmounts ? "Hide" : "Show";

    [RelayCommand]
    private void ToggleAmounts() => ShowAmounts = !ShowAmounts;

    private readonly IEssApiService _api;

    public PayslipDetailViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Payslip", out var value) && value is Payslip p)
        {
            ShowAmounts = false;
            Payslip = p;
            _ = LoadDetailAsync(p);
        }
    }

    /// <summary>Memuat rincian lengkap; bila gagal, ringkasan dari daftar tetap tampil.</summary>
    private Task LoadDetailAsync(Payslip summary) => RunAsync(async () =>
    {
        var detail = await _api.GetPayslipDetailAsync(summary);
        if (ReferenceEquals(Payslip, summary)) Payslip = detail;
    });

    [RelayCommand]
    private Task OpenPdfAsync() => RunAsync(async () =>
    {
        if (Payslip is not { } payslip) return;
        var cachePath = await _api.DownloadPayslipPdfAsync(payslip);
        var fileName = Path.GetFileName(cachePath);
        var savedLocation = await SavePdfToDownloadsAsync(cachePath, fileName);
        await Dialog.AlertAsync("Downloaded", $"Payslip PDF saved to {savedLocation}.");
    });

    private static async Task<string> SavePdfToDownloadsAsync(string sourcePath, string fileName)
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            var resolver = Android.App.Application.Context.ContentResolver!;
            var values = new Android.Content.ContentValues();
            values.Put(Android.Provider.MediaStore.IMediaColumns.DisplayName, fileName);
            values.Put(Android.Provider.MediaStore.IMediaColumns.MimeType, "application/pdf");
            values.Put(Android.Provider.MediaStore.IMediaColumns.RelativePath, Android.OS.Environment.DirectoryDownloads);

            var uri = resolver.Insert(Android.Provider.MediaStore.Downloads.ExternalContentUri, values)
                ?? throw new InvalidOperationException("Unable to create file in Downloads.");
            using var dest = resolver.OpenOutputStream(uri)
                ?? throw new InvalidOperationException("Unable to open Downloads output stream.");
            using var src = File.OpenRead(sourcePath);
            await src.CopyToAsync(dest);
            return $"Downloads/{fileName}";
        }
        else
        {
            var downloads = Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDownloads)?.AbsolutePath
                ?? FileSystem.AppDataDirectory;
            Directory.CreateDirectory(downloads);
            var destPath = Path.Combine(downloads, fileName);
            File.Copy(sourcePath, destPath, overwrite: true);
            return $"Downloads/{fileName}";
        }
#elif WINDOWS
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        Directory.CreateDirectory(downloads);
        var destPath = Path.Combine(downloads, fileName);
        File.Copy(sourcePath, destPath, overwrite: true);
        return destPath;
#else
        var destPath = Path.Combine(FileSystem.AppDataDirectory, fileName);
        File.Copy(sourcePath, destPath, overwrite: true);
        return destPath;
#endif
    }
}
