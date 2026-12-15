using SkiaSharp;

namespace EssApp.Services;

internal static class AttendancePhotoCrop
{
    private const int MaxDimension = 1280;

    public static byte[] Apply(byte[] imageBytes)
    {
        using var source = SKBitmap.Decode(imageBytes)
            ?? throw new InvalidOperationException("The camera returned an invalid image.");

        var sourceSize = (float)Math.Min(source.Width, source.Height);
        var sourceX = (source.Width - sourceSize) / 2f;
        var sourceY = (source.Height - sourceSize) / 2f;
        var outputSize = (int)Math.Min(sourceSize, MaxDimension);

        using var output = new SKBitmap(new SKImageInfo(outputSize, outputSize, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(output);
        using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High };

        canvas.Clear(SKColors.White);
        canvas.DrawBitmap(
            source,
            new SKRect(sourceX, sourceY, sourceX + sourceSize, sourceY + sourceSize),
            new SKRect(0, 0, outputSize, outputSize),
            paint);

        using var image = SKImage.FromBitmap(output);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90)
            ?? throw new InvalidOperationException("The attendance photo could not be encoded.");
        return encoded.ToArray();
    }
}
