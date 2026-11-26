using EssApp.Models;
using EssApp.Services.Push;

namespace EssApp.Services;

public interface IAuthService
{
    Employee? CurrentEmployee { get; }
    Task<bool> LoginAsync(string username, string password);
    Task<bool> TryRestoreSessionAsync();
    Task LogoutAsync();
    void UpdateCachedEmployee(Employee employee);
}

public class AuthService : IAuthService
{
    private readonly IEssApiService _api;
    private readonly SessionStore _session;
    private readonly PushRegistrationService _pushRegistration;

    public AuthService(IEssApiService api, SessionStore session, PushRegistrationService pushRegistration)
    {
        _api = api;
        _session = session;
        _pushRegistration = pushRegistration;
    }

    public Employee? CurrentEmployee => _session.Employee;

    public async Task<bool> LoginAsync(string username, string password)
    {
        try
        {
            var result = await _api.LoginAsync(username, password);
            await _session.SaveAsync(result);
            _ = _pushRegistration.RegisterAsync(); // minta izin & kirim token ke server (tidak memblokir login)
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public async Task<bool> TryRestoreSessionAsync()
    {
        var ok = await _session.LoadAsync();
        if (ok) _ = _pushRegistration.RegisterAsync(); // token bisa berubah sejak sesi terakhir
        return ok;
    }

    public async Task LogoutAsync()
    {
        // Cabut token dulu (selagi token sesi masih valid) agar perangkat tidak menerima push akun ini lagi
        await _pushRegistration.UnregisterAsync();
        _session.Clear();
    }

    public void UpdateCachedEmployee(Employee employee) => _session.UpdateEmployee(employee);
}
