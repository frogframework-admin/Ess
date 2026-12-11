using EssApp.Models;

namespace EssApp.Services;

/// <summary>Memilih foto atau PDF lampiran (maks. 5 MB) dan membungkusnya sebagai <see cref="ReceiptFile"/>.</summary>
public static class AttachmentPicker
{
    public const int MaxBytes = 5 * 1024 * 1024;

    public static Task<ReceiptFile?> PickPhotoAsync(IDialogService dialog) =>
        PickAsync(dialog, () => MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions { Title = "Choose attachment photo" }));

    public static Task<ReceiptFile?> PickPdfAsync(IDialogService dialog) =>
        PickAsync(dialog, () => FilePicker.Default.PickAsync(
            new PickOptions { PickerTitle = "Choose attachment (PDF)", FileTypes = FilePickerFileType.Pdf }));

    private static async Task<ReceiptFile?> PickAsync(IDialogService dialog, Func<Task<FileResult?>> picker)
    {
        try
        {
            var file = await picker();
            if (file is null) return null;

            await using var stream = await file.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            if (ms.Length > MaxBytes)
            {
                await dialog.AlertAsync("File too large", "Attachments can be at most 5 MB.");
                return null;
            }

            var contentType = !string.IsNullOrWhiteSpace(file.ContentType)
                ? file.ContentType
                : Path.GetExtension(file.FileName).ToLowerInvariant() switch
                {
                    ".pdf" => "application/pdf",
                    ".png" => "image/png",
                    _ => "image/jpeg"
                };
            return new ReceiptFile(file.FileName, contentType, ms.ToArray());
        }
        catch (FeatureNotSupportedException)
        {
            await dialog.AlertAsync("Not supported", "This feature isn't available on your device.");
        }
        catch (PermissionException)
        {
            await dialog.AlertAsync("Permission denied", "The app doesn't have permission to access files.");
        }
        catch (Exception ex)
        {
            await dialog.AlertAsync("Couldn't select file", ex.Message);
        }
        return null;
    }
}
