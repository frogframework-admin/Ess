using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Controls;

namespace EssApp.ViewModels;

public sealed record RequestMenuItem(string Title, string Icon, string Keywords, Func<Task> Action);

public partial class RequestViewModel : ObservableObject
{
    private readonly List<RequestMenuItem> _allItems;

    [ObservableProperty]
    private string searchQuery = string.Empty;

    public ObservableCollection<RequestMenuItem> FilteredItems { get; } = new();

    public RequestViewModel()
    {
        _allItems =
        [
            new("Request Leave", Icons.BeachAccess, "leave cuti annual sick permission", RequestLeaveAsync),
            new("Expense Claim", Icons.ReceiptLong, "expense claim reimbursement receipt", ExpenseClaimAsync),
            new("Overtime", Icons.MoreTime, "overtime lembur hours", OvertimeAsync),
            new("Attendance Corrections", Icons.EditCalendar, "attendance correction koreksi absen", AttendanceCorrectionsAsync),
            new("Shift Swap", Icons.SwapHoriz, "shift swap tukar jadwal", ShiftSwapAsync),
            new("Face Registration", Icons.PhotoCamera, "face registration wajah biometrik", FaceRegistrationAsync),
        ];
        ApplyFilter();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var query = SearchQuery?.Trim() ?? string.Empty;
        FilteredItems.Clear();
        foreach (var item in _allItems)
        {
            if (string.IsNullOrEmpty(query) ||
                item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Keywords.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredItems.Add(item);
            }
        }
    }

    [RelayCommand]
    private static Task OpenItemAsync(RequestMenuItem? item) =>
        item is null ? Task.CompletedTask : item.Action();

    [RelayCommand]
    private async Task RequestLeaveAsync()
    {
        await Shell.Current.GoToAsync(AppShell.Routes.Leave);
        await Shell.Current.GoToAsync(AppShell.Routes.NewLeave);
    }

    [RelayCommand]
    private Task ExpenseClaimAsync() => Shell.Current.GoToAsync(AppShell.Routes.Claims);

    [RelayCommand]
    private Task OvertimeAsync() => Shell.Current.GoToAsync(AppShell.Routes.Overtime);

    [RelayCommand]
    private Task AttendanceCorrectionsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Corrections);

    [RelayCommand]
    private Task ShiftSwapAsync() => Shell.Current.GoToAsync(AppShell.Routes.ShiftSwaps);

    [RelayCommand]
    private Task FaceRegistrationAsync() => Shell.Current.GoToAsync(AppShell.Routes.FaceRegistration);
}
