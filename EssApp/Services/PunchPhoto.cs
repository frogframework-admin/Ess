using EssApp.Models;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;

namespace EssApp.Services;

/// <summary>Mengambil foto bukti absen dengan kamera depan/belakang bawaan dan memampatkannya agar muat batas 1 MB server.</summary>
public static class PunchPhoto
{
    private const int MaxBytes = 900 * 1024; // batas server 1 MB, sisakan ruang
    private static readonly (float Size, float Quality)[] Attempts =
        [(1280, 0.8f), (1024, 0.7f), (800, 0.6f), (640, 0.5f)];

    public static bool IsSupported => MediaPicker.Default.IsCaptureSupported;

    /// <summary>Null bila pengguna membatalkan. Melempar bila kamera/izin bermasalah.</summary>
    public static async Task<ReceiptFile?> CaptureAsync()
    {
        var shot = await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions { Title = "Foto bukti absen" });
        if (shot is null) return null;

        await using var stream = await shot.OpenReadAsync();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);

        byte[]? best = null;
        foreach (var (size, quality) in Attempts)
        {
            buffer.Position = 0;
            using var image = PlatformImage.FromStream(buffer);
            using var small = image.Downsize(size, disposeOriginal: false);
            best = small.AsBytes(ImageFormat.Jpeg, quality);
            if (best.Length <= MaxBytes) break;
        }

        if (best is null || best.Length > 1024 * 1024)
            throw new InvalidOperationException("Foto terlalu besar. Coba ambil ulang dengan cahaya yang cukup.");

        return new ReceiptFile($"absen-{DateTime.Now:yyyyMMdd-HHmmss}.jpg", "image/jpeg", best);
    }
}
