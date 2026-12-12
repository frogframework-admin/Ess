using Android.App;
using Android.Content;
using Android.Provider;
using AndroidX.Core.Content;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

namespace EssApp.Services;

internal static class PunchPhotoCapture
{
    private const int RequestCode = 8246;
    private static TaskCompletionSource<byte[]?>? _completion;
    private static string? _capturePath;

    public static bool IsSupported
    {
        get
        {
            var activity = Platform.CurrentActivity;
            var packageManager = activity?.PackageManager;
            return packageManager is not null &&
                   new Intent(MediaStore.ActionImageCapture).ResolveActivity(packageManager) is not null;
        }
    }

    public static async Task<byte[]?> CaptureAsync()
    {
        var completion = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await MainThread.InvokeOnMainThreadAsync(() => StartCapture(completion));
        return await completion.Task;
    }

    public static void HandleActivityResult(int requestCode, Result resultCode)
    {
        if (requestCode != RequestCode) return;

        var completion = _completion;
        var path = _capturePath;
        _completion = null;
        _capturePath = null;

        if (completion is null || path is null) return;
        if (resultCode != Result.Ok)
        {
            DeleteCapture(path);
            completion.TrySetResult(null);
            return;
        }

        _ = ReadCaptureAsync(path, completion);
    }

    private static void StartCapture(TaskCompletionSource<byte[]?> completion)
    {
        if (_completion is not null)
            throw new InvalidOperationException("An attendance photo capture is already in progress.");

        var activity = Platform.CurrentActivity
                       ?? throw new FeatureNotSupportedException("The camera is unavailable.");
        var directory = Path.Combine(FileSystem.CacheDirectory, "punch-photos");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"absen-{Guid.NewGuid():N}.jpg");
        var file = new Java.IO.File(path);
        var uri = AndroidX.Core.Content.FileProvider.GetUriForFile(activity, $"{activity.PackageName}.fileprovider", file);
        var intent = new Intent(MediaStore.ActionImageCapture);
        intent.PutExtra(MediaStore.ExtraOutput, uri);
        intent.PutExtra("android.intent.extras.CAMERA_FACING", 1);
        intent.PutExtra("android.intent.extras.USE_FRONT_CAMERA", true);
        intent.PutExtra("android.intent.extra.USE_FRONT_CAMERA", true);
        intent.ClipData = ClipData.NewUri(activity.ContentResolver, "Attendance photo", uri);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);

        _completion = completion;
        _capturePath = path;
        try
        {
            activity.StartActivityForResult(intent, RequestCode);
        }
        catch (Exception ex)
        {
            _completion = null;
            _capturePath = null;
            DeleteCapture(path);
            completion.TrySetException(ex);
        }
    }

    private static async Task ReadCaptureAsync(string path, TaskCompletionSource<byte[]?> completion)
    {
        try
        {
            if (!File.Exists(path))
                throw new InvalidOperationException("The camera did not save the attendance photo.");

            completion.TrySetResult(await File.ReadAllBytesAsync(path));
        }
        catch (Exception ex)
        {
            completion.TrySetException(ex);
        }
        finally
        {
            DeleteCapture(path);
        }
    }

    private static void DeleteCapture(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
        }
    }
}
