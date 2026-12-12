using Foundation;
using Microsoft.Maui.ApplicationModel;
using UIKit;

namespace EssApp.Services;

internal static class PunchPhotoCapture
{
    private static TaskCompletionSource<byte[]?>? _completion;
    private static FrontCameraPickerDelegate? _pickerDelegate;

    public static bool IsSupported =>
        UIImagePickerController.IsSourceTypeAvailable(UIImagePickerControllerSourceType.Camera) &&
        UIImagePickerController.IsCameraDeviceAvailable(UIImagePickerControllerCameraDevice.Front);

    public static async Task<byte[]?> CaptureAsync()
    {
        var completion = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var presenter = Platform.GetCurrentUIViewController()
                            ?? throw new FeatureNotSupportedException("The camera is unavailable.");
            var picker = new UIImagePickerController
            {
                SourceType = UIImagePickerControllerSourceType.Camera,
                CameraDevice = UIImagePickerControllerCameraDevice.Front,
                MediaTypes = ["public.image"]
            };

            _completion = completion;
            _pickerDelegate = new FrontCameraPickerDelegate();
            picker.Delegate = _pickerDelegate;

            try
            {
                await presenter.PresentViewControllerAsync(picker, true);
            }
            catch
            {
                _completion = null;
                _pickerDelegate = null;
                throw;
            }
        });

        return await completion.Task;
    }

    private static async Task FinishAsync(UIImagePickerController picker, byte[]? image, Exception? error)
    {
        var completion = _completion;
        try
        {
            await picker.DismissViewControllerAsync(true);
            if (error is not null)
                completion?.TrySetException(error);
            else
                completion?.TrySetResult(image);
        }
        catch (Exception ex)
        {
            completion?.TrySetException(ex);
        }
        finally
        {
            _completion = null;
            _pickerDelegate = null;
        }
    }

    private sealed class FrontCameraPickerDelegate : UIImagePickerControllerDelegate
    {
        public override void FinishedPickingMedia(UIImagePickerController picker, NSDictionary info)
        {
            try
            {
                using var originalImageKey = new NSString("UIImagePickerControllerOriginalImage");
                var image = info[originalImageKey] as UIImage;
                var bytes = image?.AsJPEG(0.85f)?.ToArray();
                if (bytes is null)
                    _ = FinishAsync(picker, null, new InvalidOperationException("The camera returned no image."));
                else
                    _ = FinishAsync(picker, bytes, null);
            }
            catch (Exception ex)
            {
                _ = FinishAsync(picker, null, ex);
            }
        }

        public override void Canceled(UIImagePickerController picker) =>
            _ = FinishAsync(picker, null, null);
    }
}
