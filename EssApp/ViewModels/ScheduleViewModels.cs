using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class ScheduleViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthText))]
    private DateTime selectedMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    public string MonthText => SelectedMonth.ToString("MMMM yyyy");

    public ObservableCollection<ScheduleDay> Days { get; } = new();

    public ScheduleViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetScheduleAsync(SelectedMonth);
        Days.Clear();
        foreach (var d in items) Days.Add(d);
    }

    [RelayCommand]
    private Task PreviousMonthAsync()
    {
        SelectedMonth = SelectedMonth.AddMonths(-1);
        return RunAsync(LoadCoreAsync);
    }

    [RelayCommand]
    private Task NextMonthAsync()
    {
        SelectedMonth = SelectedMonth.AddMonths(1);
        return RunAsync(LoadCoreAsync);
    }

    [RelayCommand]
    private Task OpenPreferencesAsync() => Shell.Current.GoToAsync(AppShell.Routes.ShiftPreferences);
}

public partial class ShiftPreferenceListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<ShiftPreference> Items { get; } = new();

    public ShiftPreferenceListViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetShiftPreferencesAsync();
        Items.Clear();
        foreach (var p in items) Items.Add(p);
    }

    [RelayCommand]
    private Task NewAsync() => Shell.Current.GoToAsync(AppShell.Routes.NewShiftPreference);
}

public partial class NewShiftPreferenceViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public DateTime MinDate => DateTime.Today;

    public IReadOnlyList<PreferenceKindOption> Kinds { get; } =
        Enum.GetValues<PreferenceKind>().Select(k => new PreferenceKindOption(k, k.ToDisplayName())).ToList();

    public IReadOnlyList<int> Weights { get; } = [1, 2, 3, 4, 5];

    [ObservableProperty] private PreferenceKindOption? selectedKind;
    [ObservableProperty] private DateTime? fromDate = DateTime.Today.AddDays(1);
    [ObservableProperty] private DateTime? toDate = DateTime.Today.AddDays(30);
    [ObservableProperty] private int selectedWeight = 3;
    [ObservableProperty] private string reason = string.Empty;

    [ObservableProperty] private bool monday;
    [ObservableProperty] private bool tuesday;
    [ObservableProperty] private bool wednesday;
    [ObservableProperty] private bool thursday;
    [ObservableProperty] private bool friday;
    [ObservableProperty] private bool saturday;
    [ObservableProperty] private bool sunday;

    public NewShiftPreferenceViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
        selectedKind = Kinds[1]; // Avoid
    }

    partial void OnFromDateChanged(DateTime? value)
    {
        if (value is { } f && (ToDate is null || ToDate < f)) ToDate = f;
    }

    private List<DayOfWeek> PickedDays()
    {
        var days = new List<DayOfWeek>();
        if (Monday) days.Add(DayOfWeek.Monday);
        if (Tuesday) days.Add(DayOfWeek.Tuesday);
        if (Wednesday) days.Add(DayOfWeek.Wednesday);
        if (Thursday) days.Add(DayOfWeek.Thursday);
        if (Friday) days.Add(DayOfWeek.Friday);
        if (Saturday) days.Add(DayOfWeek.Saturday);
        if (Sunday) days.Add(DayOfWeek.Sunday);
        return days;
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (SelectedKind is null)
        {
            await Dialog.AlertAsync("Validasi", "Pilih jenis preferensi.");
            return;
        }
        if (FromDate is not { } from || ToDate is not { } to || to < from)
        {
            await Dialog.AlertAsync("Validasi", "Tanggal akhir harus sama dengan atau setelah tanggal mulai.");
            return;
        }

        var days = PickedDays();
        if (SelectedKind.Kind == PreferenceKind.Unavailable && Reason.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Validasi", "Alasan wajib diisi (minimal 5 karakter) untuk hari yang tidak bisa bekerja.");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SubmitShiftPreferenceAsync(new NewShiftPreferenceRequest(
                SelectedKind.Kind, from.Date, to.Date, days, SelectedWeight,
                string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim()));
            await Dialog.AlertAsync("Tersimpan", "Preferensi Anda dipertimbangkan saat jadwal berikutnya disusun. Jadwal yang sudah terbit tidak berubah.");
            await Shell.Current.GoToAsync("..");
        });
    }
}
