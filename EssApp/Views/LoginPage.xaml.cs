using EssApp.ViewModels;

namespace EssApp.Views;

public partial class LoginPage : ContentPage
{
    private readonly LoginViewModel _vm;

    private static readonly Color FocusStrokeLight = Color.FromArgb("#1D4ED8");
    private static readonly Color FocusStrokeDark = Color.FromArgb("#93C5FD");
    private static readonly Color DefaultStrokeLight = Color.FromArgb("#E2E8F0");
    private static readonly Color DefaultStrokeDark = Color.FromArgb("#334155");
    private static readonly Color FocusBgLight = Color.FromArgb("#FFFFFF");
    private static readonly Color FocusBgDark = Color.FromArgb("#1E293B");
    private static readonly Color DefaultBgLight = Color.FromArgb("#F8FAFC");
    private static readonly Color DefaultBgDark = Color.FromArgb("#0F172A");

    public LoginPage(LoginViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        VersionLabel.Text = $"ESS Mobile • v{AppInfo.Current.VersionString}";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.CheckSessionAsync();
    }

    private void OnUsernameFocused(object? sender, FocusEventArgs e)
        => SetFieldFocus(UsernameBorder, true);

    private void OnUsernameUnfocused(object? sender, FocusEventArgs e)
        => SetFieldFocus(UsernameBorder, false);

    private void OnPasswordFocused(object? sender, FocusEventArgs e)
        => SetFieldFocus(PasswordBorder, true);

    private void OnPasswordUnfocused(object? sender, FocusEventArgs e)
        => SetFieldFocus(PasswordBorder, false);

    private void OnUsernameCompleted(object? sender, EventArgs e)
        => PasswordEntry.Focus();

    private async void OnForgotPasswordTapped(object? sender, TappedEventArgs e)
    {
        await DisplayAlert(
            "Reset Password",
            "Please contact your HR or IT administrator to reset your ESS password.",
            "OK");
    }

    private static void SetFieldFocus(Border border, bool focused)
    {
        var isDark = Application.Current?.RequestedTheme == AppTheme.Dark;
        border.Stroke = focused
            ? (isDark ? FocusStrokeDark : FocusStrokeLight)
            : (isDark ? DefaultStrokeDark : DefaultStrokeLight);
        border.StrokeThickness = focused ? 1.5 : 1;
        border.BackgroundColor = focused
            ? (isDark ? FocusBgDark : FocusBgLight)
            : (isDark ? DefaultBgDark : DefaultBgLight);
    }
}
