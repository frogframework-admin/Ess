using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Services;
using EssApp.Services.Push;

namespace EssApp.ViewModels;

public partial class LoginViewModel : BaseViewModel
{
    private readonly IAuthService _auth;
    private readonly NotificationRouter _router;
    private bool _sessionChecked;

    [ObservableProperty]
    private string username = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    private bool _isPasswordHidden = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? errorMessage;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool IsPasswordHidden
    {
        get => _isPasswordHidden;
        private set
        {
            if (SetProperty(ref _isPasswordHidden, value))
            {
                OnPropertyChanged(nameof(PasswordVisibilityIcon));
                OnPropertyChanged(nameof(PasswordVisibilityLabel));
            }
        }
    }
    public string PasswordVisibilityIcon => IsPasswordHidden ? "eye.svg" : "eye_off.svg";
    public string PasswordVisibilityLabel => IsPasswordHidden ? "Show password" : "Hide password";
    public bool IsDemoMode => AppSettings.UseMockApi;

    public LoginViewModel(IAuthService auth, NotificationRouter router, IDialogService dialog) : base(dialog)
    {
        _auth = auth;
        _router = router;
    }

    [RelayCommand]
    private void TogglePasswordVisibility() => IsPasswordHidden = !IsPasswordHidden;

    /// <summary>Auto-login jika masih ada sesi tersimpan (hanya saat pertama kali dibuka).</summary>
    public async Task CheckSessionAsync()
    {
        if (_sessionChecked) return;
        _sessionChecked = true;

        if (await _auth.TryRestoreSessionAsync())
        {
            await Shell.Current.GoToAsync(AppShell.Routes.Dashboard);
            await _router.ProcessPendingAsync(); // aplikasi dibuka dari notifikasi
        }
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        ErrorMessage = null;

        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Username and password are required.";
            return;
        }

        await RunAsync(async () =>
        {
            if (await _auth.LoginAsync(Username.Trim(), Password))
            {
                Password = string.Empty;
                await Shell.Current.GoToAsync(AppShell.Routes.Dashboard);
                await _router.ProcessPendingAsync();
            }
            else
            {
                ErrorMessage = "Invalid username or password.";
            }
        });
    }
}
