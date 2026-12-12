using SkiaSharp;

namespace EssApp.Services;

internal static class AttendancePhotoCrop
{
    private const int MaxDimension = 1280;

    public static byte[] Apply(byte[] imageBytes, float faceGuideAspectRatio)
    {
        if (faceGuideAspectRatio is <= 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(faceGuideAspectRatio));

        using var source = SKBitmap.Decode(imageBytes)
            ?? throw new InvalidOperationException("The camera returned an invalid image.");

        var sourceAspectRatio = source.Width / (float)source.Height;
        var sourceWidth = (float)source.Width;
        var sourceHeight = (float)source.Height;
        var sourceX = 0f;
        var sourceY = 0f;
        if (sourceAspectRatio > faceGuideAspectRatio)
        {
            sourceWidth = source.Height * faceGuideAspectRatio;
            sourceX = (source.Width - sourceWidth) / 2f;
        }
        else
        {
            sourceHeight = source.Width / faceGuideAspectRatio;
            sourceY = (source.Height - sourceHeight) / 2f;
        }

        var outputHeight = (int)Math.Min(sourceHeight, MaxDimension);
        var outputWidth = (int)(outputHeight * faceGuideAspectRatio);

        using var output = new SKBitmap(new SKImageInfo(outputWidth, outputHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(output);
        using var path = new SKPath();
        using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High };

        canvas.Clear(SKColors.White);
        path.AddOval(new SKRect(0, 0, outputWidth, outputHeight));
        canvas.ClipPath(path);
        canvas.DrawBitmap(
            source,
            new SKRect(sourceX, sourceY, sourceX + sourceWidth, sourceY + sourceHeight),
            new SKRect(0, 0, outputWidth, outputHeight),
            paint);

        using var image = SKImage.FromBitmap(output);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90)
            ?? throw new InvalidOperationException("The attendance photo could not be encoded.");
        return encoded.ToArray();
    }
}
