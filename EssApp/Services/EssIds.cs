namespace EssApp.Services;

/// <summary>
/// Pengenal numerik untuk dokumen server yang bernama teks (mis. "LV-2026-0001"). Aplikasi memakai Id int di seluruh
/// model dan navigasi; Id diturunkan dari nama dokumen sehingga sama di setiap perangkat dan sesi.
/// </summary>
public static class EssIds
{
    public static int Stable(string key)
    {
        unchecked
        {
            var hash = 23;
            foreach (var c in key)
                hash = hash * 31 + c;
            return Math.Abs(hash == int.MinValue ? 1 : hash);
        }
    }

    /// <summary>
    /// Id dari nilai <c>refId</c> pada notifikasi: angka dipakai apa adanya (mode mock), nama dokumen
    /// (mis. "EXP-2026-000012" dari server FrogFrame) diubah dengan <see cref="Stable"/>. 0 bila kosong.
    /// </summary>
    public static int FromRef(string? refId) =>
        string.IsNullOrWhiteSpace(refId) ? 0 : int.TryParse(refId, out var id) ? id : Stable(refId.Trim());
}
