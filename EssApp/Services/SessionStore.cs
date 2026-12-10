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
    private const string RefreshTokenKey = "ess_refresh_token";

    public string? Token { get; private set; }
    public string? RefreshToken { get; private set; }
    public Employee? Employee { get; private set; }
    public DateTime? ExpiresAt { get; private set; }

    public bool CanRefresh => !string.IsNullOrEmpty(RefreshToken);

    /// <summary>True bila access token masih berlaku, atau sudah kedaluwarsa tetapi bisa diperbarui lewat refresh token.</summary>
    public bool IsAuthenticated =>
        !string.IsNullOrEmpty(Token) && (ExpiresAt is null || ExpiresAt > DateTime.UtcNow || CanRefresh);

    /// <summary>True bila access token sudah/hampir kedaluwarsa (sisa umur kurang dari <paramref name="margin"/>).</summary>
    public bool IsAccessTokenExpiring(TimeSpan margin) =>
        ExpiresAt is { } exp && exp - DateTime.UtcNow < margin;

    public async Task SaveAsync(AuthResult result)
    {
        Employee = result.Employee;
        Preferences.Default.Set(EmployeeKey, JsonSerializer.Serialize(result.Employee));
        await UpdateTokensAsync(result.Token, result.RefreshToken, result.ExpiresAt);
    }

    /// <summary>
    /// Menyimpan pasangan token baru (login atau hasil refresh). Refresh token lama tidak boleh dipakai lagi
    /// karena server merotasinya; bila <paramref name="refreshToken"/> null, refresh token yang tersimpan dihapus.
    /// </summary>
    public async Task UpdateTokensAsync(string token, string? refreshToken, DateTime expiresAt)
    {
        Token = token;
        RefreshToken = string.IsNullOrEmpty(refreshToken) ? null : refreshToken;
        ExpiresAt = expiresAt;

        await SecureStorage.Default.SetAsync(TokenKey, token);
        if (RefreshToken is null) SecureStorage.Default.Remove(RefreshTokenKey);
        else await SecureStorage.Default.SetAsync(RefreshTokenKey, RefreshToken);
        Preferences.Default.Set(ExpiresKey, expiresAt.ToString("o", CultureInfo.InvariantCulture));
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
            RefreshToken = await SecureStorage.Default.GetAsync(RefreshTokenKey);
        }
        catch
        {
            // SecureStorage bisa gagal (mis. keystore berubah) – anggap belum login
            Token = null;
            RefreshToken = null;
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
        RefreshToken = null;
        Employee = null;
        ExpiresAt = null;
        SecureStorage.Default.Remove(TokenKey);
        SecureStorage.Default.Remove(RefreshTokenKey);
        Preferences.Default.Remove(EmployeeKey);
        Preferences.Default.Remove(ExpiresKey);
    }
}
