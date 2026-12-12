using SkiaSharp;

namespace EssApp.Services;

internal static class CircularFaceCrop
{
    private const int MaxDimension = 1280;

    public static byte[] Apply(byte[] imageBytes, float faceGuideDiameterRatio)
    {
        if (faceGuideDiameterRatio is <= 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(faceGuideDiameterRatio));

        using var source = SKBitmap.Decode(imageBytes)
            ?? throw new InvalidOperationException("The camera returned an invalid image.");

        var sourceSide = Math.Min(source.Width, source.Height) * faceGuideDiameterRatio;
        var sourceX = (source.Width - sourceSide) / 2f;
        var sourceY = (source.Height - sourceSide) / 2f;
        var outputSide = Math.Min((int)sourceSide, MaxDimension);

        using var output = new SKBitmap(new SKImageInfo(outputSide, outputSide, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(output);
        using var path = new SKPath();
        using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High };

        canvas.Clear(SKColors.White);
        path.AddCircle(outputSide / 2f, outputSide / 2f, outputSide / 2f);
        canvas.ClipPath(path);
        canvas.DrawBitmap(
            source,
            new SKRect(sourceX, sourceY, sourceX + sourceSide, sourceY + sourceSide),
            new SKRect(0, 0, outputSide, outputSide),
            paint);

        using var image = SKImage.FromBitmap(output);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90)
            ?? throw new InvalidOperationException("The attendance photo could not be encoded.");
        return encoded.ToArray();
    }
}
