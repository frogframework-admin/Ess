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

    [ObservableProperty]
    private Employee? employee;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsViewing))]
    private bool isEditing;

    [ObservableProperty] private string editPhone = string.Empty;
    [ObservableProperty] private string editAddress = string.Empty;

    public bool IsViewing => !IsEditing;
    public string AppVersion => $"ESS Mobile versi {AppInfo.Current.VersionString}";

    public ProfileViewModel(IEssApiService api, IAuthService auth, IDialogService dialog) : base(dialog)
    {
        _api = api;
        _auth = auth;
        Employee = auth.CurrentEmployee;
    }

    public Task LoadAsync() => RunAsync(async () =>
    {
        Employee = await _api.GetProfileAsync();
    });

    [RelayCommand]
    private Task OpenApprovalsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Approvals);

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
            await Dialog.AlertAsync("Validasi", "Nomor telepon tidak valid.");
            return;
        }

        await RunAsync(async () =>
        {
            Employee = await _api.UpdateProfileAsync(new UpdateProfileRequest(phone, EditAddress.Trim()));
            _auth.UpdateCachedEmployee(Employee);
            IsEditing = false;
            await Dialog.AlertAsync("Tersimpan", "Data kontak berhasil diperbarui.");
        });
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (!await Dialog.ConfirmAsync("Keluar", "Yakin ingin keluar dari aplikasi?", "Keluar", "Batal"))
            return;

        await _auth.LogoutAsync();
        await Shell.Current.GoToAsync(AppShell.Routes.Login);
    }
}
