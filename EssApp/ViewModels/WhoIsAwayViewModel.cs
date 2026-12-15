using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class WhoIsAwayViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private CancellationTokenSource? _searchCts;
    private int _pageSize = 5;

    public ObservableCollection<WhoIsAwayItem> Items { get; } = new();

    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedScope = "today";
    [ObservableProperty] private bool isLoadingMore;
    [ObservableProperty] private bool hasMore;
    [ObservableProperty] private int totalCount;
    [ObservableProperty] private bool isEmpty;

    public bool IsTodaySelected => SelectedScope == "today";
    public bool IsUpcomingSelected => SelectedScope == "upcoming";

    public string SummaryText => TotalCount == 0
        ? (IsTodaySelected ? "No one away today" : "No upcoming time off")
        : $"Showing {Items.Count} of {TotalCount}";

    public WhoIsAwayViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    partial void OnSearchTextChanged(string value)
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = _searchCts = new CancellationTokenSource();
        _ = DebounceSearchAsync(cts.Token);
    }

    partial void OnSelectedScopeChanged(string value)
    {
        OnPropertyChanged(nameof(IsTodaySelected));
        OnPropertyChanged(nameof(IsUpcomingSelected));
        OnPropertyChanged(nameof(SummaryText));
    }

    private async Task DebounceSearchAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(350, ct);
            if (!ct.IsCancellationRequested)
                await LoadAsync();
        }
        catch (TaskCanceledException)
        {
            // Superseded by newer search input.
        }
    }

    public Task LoadAsync() => RunAsync(LoadFirstPageAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadFirstPageAsync);

    [RelayCommand]
    private Task SearchAsync()
    {
        _searchCts?.Cancel();
        return RunAsync(LoadFirstPageAsync);
    }

    [RelayCommand]
    private async Task SelectScopeAsync(string scope)
    {
        var normalized = string.Equals(scope, "upcoming", StringComparison.OrdinalIgnoreCase) ? "upcoming" : "today";
        if (SelectedScope == normalized) return;
        SelectedScope = normalized;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (IsBusy || IsLoadingMore || !HasMore) return;

        try
        {
            IsLoadingMore = true;
            var page = await _api.GetWhoIsAwayAsync(SelectedScope, SearchText, skip: Items.Count, take: _pageSize);
            foreach (var item in page.Items)
                Items.Add(item);

            TotalCount = page.Total;
            HasMore = page.HasMore && page.Items.Count > 0;
            OnPropertyChanged(nameof(SummaryText));
        }
        catch (Exception ex)
        {
            await Dialog.AlertAsync("Error", ex.Message);
        }
        finally
        {
            IsLoadingMore = false;
        }
    }

    private async Task LoadFirstPageAsync()
    {
        // First page omits take so the server applies UiOptions.WhoIsAwayPageSize.
        var page = await _api.GetWhoIsAwayAsync(SelectedScope, SearchText, skip: 0, take: null);
        if (page.Take > 0) _pageSize = page.Take;
        Items.Clear();
        foreach (var item in page.Items)
            Items.Add(item);

        TotalCount = page.Total;
        HasMore = page.HasMore && page.Items.Count > 0;
        IsEmpty = Items.Count == 0;
        OnPropertyChanged(nameof(SummaryText));
    }
}
