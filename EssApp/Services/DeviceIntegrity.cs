namespace EssApp.Services;

/// <summary>
/// Tebakan sederhana apakah ponsel di-root (Android) atau jailbreak (iOS), dari tanda-tanda umum.
/// Hasilnya hanya sinyal untuk server: pengguna yang mahir bisa menyembunyikannya, jadi ini bukan bukti.
/// Server memutuskan apakah absen ditandai atau ditolak (kebijakan <c>ess_reject_compromised_device</c>).
/// </summary>
public static class DeviceIntegrity
{
    public static bool LooksCompromised()
    {
        try
        {
#if ANDROID
            var tags = Android.OS.Build.Tags;
            if (tags is not null && tags.Contains("test-keys", StringComparison.OrdinalIgnoreCase)) return true;
            string[] paths =
            [
                "/system/bin/su", "/system/xbin/su", "/sbin/su", "/system/sd/xbin/su", "/system/bin/failsafe/su",
                "/data/local/xbin/su", "/data/local/bin/su", "/data/local/su", "/su/bin/su",
                "/system/app/Superuser.apk", "/system/app/SuperSU.apk", "/data/adb/magisk"
            ];
            return paths.Any(File.Exists) || Directory.Exists("/data/adb/magisk");
#elif IOS || MACCATALYST
            string[] paths =
            [
                "/Applications/Cydia.app", "/Library/MobileSubstrate/MobileSubstrate.dylib", "/bin/bash",
                "/usr/sbin/sshd", "/etc/apt", "/private/var/lib/apt/", "/var/jb"
            ];
            if (paths.Any(p => File.Exists(p) || Directory.Exists(p))) return true;
            // Aplikasi tidak boleh menulis di luar sandbox pada ponsel normal.
            var probe = "/private/essapp_probe.txt";
            try { File.WriteAllText(probe, "x"); File.Delete(probe); return true; }
            catch { return false; }
#else
            return false;
#endif
        }
        catch
        {
            return false;
        }
    }
}
