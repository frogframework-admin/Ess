using System.Globalization;
using System.Text.Json;
using EssApp.Models;

namespace EssApp.Services;

/// <summary>
/// Menyimpan token (SecureStorage) dan data karyawan (Preferences) agar sesi bertahan setelah aplikasi ditutup.
/// </summary>
public class SessionStore
{
    private const string TokenKey = "ess_token";
    private const string EmployeeKey = "ess_employee";
    private const string ExpiresKey = "ess_expires";

    public string? Token { get; private set; }
    public Employee? Employee { get; private set; }
    public DateTime? ExpiresAt { get; private set; }

    public bool IsAuthenticated =>
        !string.IsNullOrEmpty(Token) && (ExpiresAt is null || ExpiresAt > DateTime.UtcNow);

    public async Task SaveAsync(AuthResult result)
    {
        Token = result.Token;
        Employee = result.Employee;
        ExpiresAt = result.ExpiresAt;

        await SecureStorage.Default.SetAsync(TokenKey, result.Token);
        Preferences.Default.Set(EmployeeKey, JsonSerializer.Serialize(result.Employee));
        Preferences.Default.Set(ExpiresKey, result.ExpiresAt.ToString("o", CultureInfo.InvariantCulture));
    }

    public void UpdateEmployee(Employee employee)
    {
        Employee = employee;
        Preferences.Default.Set(EmployeeKey, JsonSerializer.Serialize(employee));
    }

    public async Task<bool> LoadAsync()
    {
        try
        {
            Token = await SecureStorage.Default.GetAsync(TokenKey);
        }
        catch
        {
            // SecureStorage bisa gagal (mis. keystore berubah) – anggap belum login
            Token = null;
        }

        var json = Preferences.Default.Get<string?>(EmployeeKey, null);
        Employee = string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<Employee>(json);

        var expires = Preferences.Default.Get<string?>(ExpiresKey, null);
        ExpiresAt = DateTime.TryParse(expires, CultureInfo.InvariantCulture,
                                      DateTimeStyles.RoundtripKind, out var dt) ? dt : null;

        return IsAuthenticated && Employee is not null;
    }

    public void Clear()
    {
        Token = null;
        Employee = null;
        ExpiresAt = null;
        SecureStorage.Default.Remove(TokenKey);
        Preferences.Default.Remove(EmployeeKey);
        Preferences.Default.Remove(ExpiresKey);
    }
}
