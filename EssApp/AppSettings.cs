namespace EssApp;

/// <summary>
/// Konfigurasi aplikasi. Ubah UseMockApi menjadi false dan isi ApiBaseUrl
/// untuk terhubung ke backend ESS yang sebenarnya.
/// </summary>
public static class AppSettings
{
    /// <summary>true = pakai data contoh di memori (tanpa server).</summary>
    public static bool UseMockApi => false;

    /// <summary>Base URL REST API ESS (harus diakhiri "/").</summary>
    public static string ApiBaseUrl => "http://192.168.18.7:5080/";

    /// <summary>Jam masuk kerja; clock-in setelah jam ini dihitung terlambat.</summary>
    public static TimeSpan WorkStartTime => new(8, 0, 0);
}
