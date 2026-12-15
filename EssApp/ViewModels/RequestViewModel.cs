using CommunityToolkit.Mvvm.Input;

namespace EssApp.ViewModels;

public partial class RequestViewModel
{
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
