using System.Diagnostics;
using EssApp.Models;

namespace EssApp.Services.Push;

/// <summary>
/// Mendaftarkan / mencabut token push perangkat di server ESS
/// (dipanggil saat login, restore sesi, token berubah, dan logout).
/// </summary>
public class PushRegistrationService
{
    private const string TokenKey = "ess_push_token";

    private readonly IPushNotificationService _push;
    private readonly IEssApiService _api;
    private readonly SessionStore _session;

    public PushRegistrationService(IPushNotificationService push, IEssApiService api, SessionStore session)
    {
        _push = push;
        _api = api;
        _session = session;

        // FCM bisa merotasi token kapan saja → daftarkan ulang bila sedang login
        PushNotificationHub.TokenRefreshed += async token =>
        {
            if (_session.IsAuthenticated && token != RegisteredToken)
                await TryRegisterAsync(token);
        };
    }

    private static string? RegisteredToken
    {
        get => Preferences.Default.Get<string?>(TokenKey, null);
        set
        {
            if (value is null) Preferences.Default.Remove(TokenKey);
            else Preferences.Default.Set(TokenKey, value);
        }
    }

    public async Task RegisterAsync()
    {
        if (!_push.IsSupported) return;

        try
        {
            var token = await _push.GetTokenAsync();
            if (!string.IsNullOrEmpty(token))
                await TryRegisterAsync(token);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Push] RegisterAsync gagal: {ex.Message}");
        }
    }

    public async Task UnregisterAsync()
    {
        var token = RegisteredToken;
        if (token is null) return;

        try
        {
            await _api.UnregisterDeviceAsync(token);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Push] Unregister gagal (diabaikan): {ex.Message}");
        }
        finally
        {
            RegisteredToken = null;
            _push.ClearBadge();
        }
    }

    private async Task TryRegisterAsync(string token)
    {
        try
        {
            await _api.RegisterDeviceAsync(new DeviceRegistration(
                token,
                _push.PlatformName,
                AppInfo.Current.VersionString,
                $"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}"));
            RegisteredToken = token;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Push] Gagal mendaftarkan token ke server: {ex.Message}");
        }
    }
}
