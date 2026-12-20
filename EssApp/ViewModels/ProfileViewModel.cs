using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class ProfileViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private readonly IAuthService _auth;
    private string? _loadedPhotoUrl;

    [ObservableProperty]
    private Employee? employee;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEmployeePhoto), nameof(HasNoEmployeePhoto))]
    private ImageSource? employeePhoto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsViewing))]
    private bool isEditing;

    [ObservableProperty] private string editPhone = string.Empty;
    [ObservableProperty] private string editAddress = string.Empty;

    public bool IsViewing => !IsEditing;
    public bool HasEmployeePhoto => EmployeePhoto is not null;
    public bool HasNoEmployeePhoto => EmployeePhoto is null;
    public string AppVersion => $"ESS Mobile version {AppInfo.Current.VersionString}";

    public ProfileViewModel(IEssApiService api, IAuthService auth, IDialogService dialog) : base(dialog)
    {
        _api = api;
        _auth = auth;
        Employee = auth.CurrentEmployee;
    }

    public Task LoadAsync() => RunAsync(async () =>
    {
        Employee = await _api.GetProfileAsync();
        if (string.Equals(_loadedPhotoUrl, Employee.PhotoUrl, StringComparison.Ordinal) && EmployeePhoto is not null)
            return;

        var data = await _api.GetEmployeePhotoAsync(Employee.PhotoUrl);
        _loadedPhotoUrl = Employee.PhotoUrl;
        EmployeePhoto = data is { Length: > 0 }
            ? ImageSource.FromStream(() => new MemoryStream(data))
            : null;
    });

    [RelayCommand]
    private Task OpenApprovalsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Approvals);

    [RelayCommand]
    private Task OpenSubordinatesAsync() => Shell.Current.GoToAsync(AppShell.Routes.Subordinates);

    [RelayCommand]
    private Task OpenWhoIsAwayAsync() => Shell.Current.GoToAsync(AppShell.Routes.WhoIsAway);

    [RelayCommand]
    private Task OpenFaceRegistrationAsync() => Shell.Current.GoToAsync(AppShell.Routes.FaceRegistration);

    [RelayCommand]
    private Task OpenBiodataAsync() => Shell.Current.GoToAsync(AppShell.Routes.Biodata);

    [RelayCommand]
    private Task OpenClaimsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Claims);

    [RelayCommand]
    private void OpenNotificationSettings() => AppInfo.Current.ShowSettingsUI();

    [RelayCommand]
    private void StartEdit()
    {
        EditPhone = Employee?.Phone ?? string.Empty;
        EditAddress = Employee?.Address ?? string.Empty;
        IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    [RelayCommand]
    private async Task SaveAsync()
    {
        var phone = EditPhone.Trim();
        if (!Regex.IsMatch(phone, @"^[0-9+\-\s]{8,20}$"))
        {
            await Dialog.AlertAsync("Validation", "The phone number is invalid.");
            return;
        }

        await RunAsync(async () =>
        {
            Employee = await _api.UpdateProfileAsync(new UpdateProfileRequest(phone, EditAddress.Trim()));
            _auth.UpdateCachedEmployee(Employee);
            IsEditing = false;
            await Dialog.AlertAsync("Saved", "Contact information updated successfully.");
        });
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (!await Dialog.ConfirmAsync("Log Out", "Are you sure you want to log out?", "Log Out", "Cancel"))
            return;

        await _auth.LogoutAsync();
        await Shell.Current.GoToAsync(AppShell.Routes.Login);
    }
}
