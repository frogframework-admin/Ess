using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class GoalListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<Goal> Goals { get; } = new();

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsMine), nameof(IsTeam), nameof(IsCompany))]
    private GoalScope scope = GoalScope.Mine;

    [ObservableProperty] private bool isEmpty;

    public bool IsMine => Scope == GoalScope.Mine;
    public bool IsTeam => Scope == GoalScope.Team;
    public bool IsCompany => Scope == GoalScope.Company;

    public GoalListViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetGoalsAsync(Scope);
        Goals.Clear();
        foreach (var g in items) Goals.Add(g);
        IsEmpty = Goals.Count == 0;
    }

    [RelayCommand]
    private Task ShowAsync(string? scope)
    {
        Scope = scope switch { "team" => GoalScope.Team, "company" => GoalScope.Company, _ => GoalScope.Mine };
        return RunAsync(LoadCoreAsync);
    }

    [RelayCommand]
    private Task OpenAsync(Goal? goal) =>
        goal is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.GoalDetail, new Dictionary<string, object> { ["Goal"] = goal });
}

public partial class GoalDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;

    [ObservableProperty] private Goal? goal;

    public GoalDetailViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Updated", out var u) && u is Goal updated)
        {
            Goal = updated;
            return;
        }
        if (query.TryGetValue("Goal", out var v) && v is Goal g)
        {
            Goal = g;
            _ = LoadAsync(g);
        }
    }

    /// <summary>Muat ulang detail (deskripsi, sasaran induk); ringkasan dari daftar tetap tampil bila gagal.</summary>
    private Task LoadAsync(Goal summary) => RunAsync(async () =>
    {
        var detail = await _api.GetGoalAsync(summary.Name);
        detail.IsMine = summary.IsMine;
        Goal = detail;
    });

    [RelayCommand]
    private Task CheckInAsync(GoalKeyResult? keyResult)
    {
        if (Goal is null || keyResult is null || !Goal.CanCheckIn) return Task.CompletedTask;
        return Shell.Current.GoToAsync(AppShell.Routes.GoalCheckIn, new Dictionary<string, object>
        {
            ["Goal"] = Goal,
            ["Index"] = keyResult.Index
        });
    }
}

public partial class GoalCheckInViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;
    private Goal? _goal;

    public IReadOnlyList<ConfidenceOption> Confidences { get; } =
    [
        new("On track", "Sesuai rencana"),
        new("At risk", "Berisiko"),
        new("Off track", "Menyimpang")
    ];

    [ObservableProperty] private GoalKeyResult? keyResult;
    [ObservableProperty] private string valueText = string.Empty;
    [ObservableProperty] private bool isDone;
    [ObservableProperty] private ConfidenceOption? selectedConfidence;
    [ObservableProperty] private string latestUpdate = string.Empty;

    public bool IsNumeric => KeyResult is { IsMilestone: false };
    public bool IsMilestone => KeyResult is { IsMilestone: true };

    public GoalCheckInViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("Goal", out var g) || g is not Goal goal || !query.TryGetValue("Index", out var i) || i is not int index) return;
        var kr = goal.KeyResults.FirstOrDefault(k => k.Index == index);
        if (kr is null) return;

        _goal = goal;
        KeyResult = kr;
        ValueText = kr.CurrentValue.ToString("0.##", CultureInfo.CurrentCulture);
        IsDone = kr.IsDone;
        SelectedConfidence = Confidences.FirstOrDefault(c => c.Value == kr.Confidence) ?? Confidences[0];
        LatestUpdate = kr.LatestUpdate;
        OnPropertyChanged(nameof(IsNumeric));
        OnPropertyChanged(nameof(IsMilestone));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_goal is null || KeyResult is null) return;

        decimal? value = null;
        if (KeyResult.IsMilestone)
        {
            if (IsDone == KeyResult.IsDone && NoOtherChange())
            {
                await Dialog.AlertAsync("Belum ada perubahan", "Ubah status, keyakinan, atau catatan terlebih dulu.");
                return;
            }
        }
        else
        {
            if (!decimal.TryParse(ValueText.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var parsed) &&
                !decimal.TryParse(ValueText.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsed))
            {
                await Dialog.AlertAsync("Nilai tidak valid", "Masukkan angka untuk nilai saat ini.");
                return;
            }
            value = parsed;
        }

        var checkIn = new GoalCheckIn(
            value,
            KeyResult.IsMilestone ? IsDone : null,
            SelectedConfidence?.Value,
            string.IsNullOrWhiteSpace(LatestUpdate) ? null : LatestUpdate.Trim());

        var goalName = _goal.Name;
        var index = KeyResult.Index;
        await RunAsync(async () =>
        {
            var updated = await _api.CheckInGoalAsync(goalName, index, checkIn);
            await Dialog.AlertAsync("Tersimpan", $"Progres sasaran sekarang {updated.ProgressText}.");
            await Shell.Current.GoToAsync("..", new Dictionary<string, object> { ["Updated"] = updated });
        });
    }

    private bool NoOtherChange() =>
        SelectedConfidence?.Value == KeyResult?.Confidence &&
        (LatestUpdate ?? string.Empty).Trim() == (KeyResult?.LatestUpdate ?? string.Empty).Trim();
}

public record ConfidenceOption(string Value, string Name)
{
    public override string ToString() => Name;
}
