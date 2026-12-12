using Camera.MAUI;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Graphics;

namespace EssApp.Views;

public partial class PunchPhotoCameraPage : ContentPage
{
    private readonly TaskCompletionSource<PunchPhotoCaptureResult?> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _cameraReady;
    private bool _isFinishing;
    private const float FaceGuideAspectRatio = 0.78f;

    public PunchPhotoCameraPage()
    {
        InitializeComponent();
        FaceGuide.Drawable = new FaceGuideDrawable();
        CameraPreview.CamerasLoaded += OnCamerasLoaded;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0) return;

        var guideWidth = Math.Min(width * 0.76, height * 0.42 * FaceGuideAspectRatio);
        FaceGuide.WidthRequest = guideWidth;
        FaceGuide.HeightRequest = guideWidth / FaceGuideAspectRatio;
    }

    protected override bool OnBackButtonPressed()
    {
        _ = FinishAsync(null, null);
        return true;
    }

    internal static async Task<PunchPhotoCaptureResult?> CaptureAsync(string action)
    {
        var page = new PunchPhotoCameraPage();
        page.ActionLabel.Text = action;
        page.DateLabel.Text = DateTime.Now.ToString("ddd, dd MMM yyyy - HH:mm");
        page.CaptureButton.Text = $"{action} Now";
        await MainThread.InvokeOnMainThreadAsync(() =>
            Shell.Current.Navigation.PushModalAsync(page));
        return await page._completion.Task;
    }

    private async void OnCamerasLoaded(object? sender, EventArgs e)
    {
        var frontCamera = CameraPreview.Cameras.FirstOrDefault(camera => camera.Position == CameraPosition.Front);
        if (frontCamera is null)
        {
            await FinishAsync(null, new FeatureNotSupportedException("A front-facing camera is not available."));
            return;
        }

        CameraPreview.Camera = frontCamera;
        CameraPreview.MirroredImage = false;

        try
        {
            var result = await CameraPreview.StartCameraAsync();
            if (result != CameraResult.Success)
                throw new InvalidOperationException("The camera preview could not be started.");

            _cameraReady = true;
            CaptureButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            await FinishAsync(null, ex);
        }
    }

    private async void OnCaptureClicked(object? sender, EventArgs e)
    {
        if (!_cameraReady || _isFinishing) return;

        CaptureButton.IsEnabled = false;
        try
        {
            await using var photo = await CameraPreview.TakePhotoAsync();
            if (photo is null)
                throw new InvalidOperationException("The camera did not return a photo.");

            using var buffer = new MemoryStream();
            await photo.CopyToAsync(buffer);
            await FinishAsync(new PunchPhotoCaptureResult(buffer.ToArray(), FaceGuideAspectRatio), null);
        }
        catch (Exception ex)
        {
            CaptureButton.IsEnabled = true;
            await FinishAsync(null, ex);
        }
    }

    private async void OnCancelClicked(object? sender, EventArgs e) =>
        await FinishAsync(null, null);

    private async Task FinishAsync(PunchPhotoCaptureResult? capture, Exception? error)
    {
        if (_isFinishing) return;
        _isFinishing = true;

        try
        {
            if (_cameraReady)
                await CameraPreview.StopCameraAsync();
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            error ??= ex;
        }

        if (error is not null)
            _completion.TrySetException(error);
        else
            _completion.TrySetResult(capture);
    }
}

internal sealed record PunchPhotoCaptureResult(byte[] ImageBytes, float FaceGuideAspectRatio);

internal sealed class FaceGuideDrawable : IDrawable
{
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        const float strokeSize = 4;
        canvas.StrokeSize = strokeSize;
        var inset = strokeSize / 2;
        var oval = new RectF(
            dirtyRect.Left + inset,
            dirtyRect.Top + inset,
            dirtyRect.Width - strokeSize,
            dirtyRect.Height - strokeSize);
        canvas.FillColor = Color.FromArgb("#18000000");
        canvas.FillEllipse(oval);
        canvas.StrokeColor = Color.FromArgb("#57E389");
        canvas.DrawEllipse(oval);
    }
}
