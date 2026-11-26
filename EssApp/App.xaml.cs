using EssApp.Services.Push;

namespace EssApp;

public partial class App : Application
{
    private readonly AppShell _shell;

    // NotificationRouter di-inject di sini supaya langsung berlangganan event push
    // (termasuk notifikasi yang diketuk saat aplikasi dibuka dari kondisi mati).
    public App(AppShell shell, NotificationRouter notificationRouter)
    {
        InitializeComponent();
        UserAppTheme = AppTheme.Light;
        _shell = shell;
        _ = notificationRouter;
    }

    protected override Window CreateWindow(IActivationState? activationState)
        => new(_shell) { Title = "ESS Mobile" };
}
