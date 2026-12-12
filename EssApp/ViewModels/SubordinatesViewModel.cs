using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class SubordinatesViewModel : BaseViewModel
{
    public const int PageSize = 10;

    private readonly IEssApiService _api;
    private CancellationTokenSource? _searchCts;
    private bool _suppressSearchChanged;

    public ObservableCollection<Subordinate> Subordinates { get; } = new();

    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private bool isLoadingMore;
    [ObservableProperty] private bool hasMore;
    [ObservableProperty] private int totalCount;
    [ObservableProperty] private bool isEmpty;

    public string SummaryText => TotalCount == 0
        ? "0 direct reports"
        : $"Showing {Subordinates.Count} of {TotalCount} direct reports";

    public SubordinatesViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    partial void OnSearchTextChanged(string value)
    {
        if (_suppressSearchChanged) return;
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = _searchCts = new CancellationTokenSource();
        _ = DebounceSearchAsync(cts.Token);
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
    private async Task LoadMoreAsync()
    {
        if (IsBusy || IsLoadingMore || !HasMore) return;

        try
        {
            IsLoadingMore = true;
            var page = await _api.GetSubordinatesAsync(SearchText, skip: Subordinates.Count, take: PageSize);
            foreach (var item in page.Items)
                Subordinates.Add(item);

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

    public void ResetSearchSilently()
    {
        _suppressSearchChanged = true;
        SearchText = string.Empty;
        _suppressSearchChanged = false;
    }

    private async Task LoadFirstPageAsync()
    {
        var page = await _api.GetSubordinatesAsync(SearchText, skip: 0, take: PageSize);
        Subordinates.Clear();
        foreach (var item in page.Items)
            Subordinates.Add(item);

        TotalCount = page.Total;
        HasMore = page.HasMore && page.Items.Count > 0;
        IsEmpty = Subordinates.Count == 0;
        OnPropertyChanged(nameof(SummaryText));
    }
}
