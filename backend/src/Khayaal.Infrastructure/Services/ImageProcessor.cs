using Khayaal.Application;
using SkiaSharp;

namespace Khayaal.Infrastructure.Services;

public sealed class ImageProcessor : IImageProcessor
{
    private const int MaxSide = 640;
    private const long MaxPixels = 40_000_000;

    public (byte[] Data, string ContentType)? Process(byte[] upload)
    {
        using var data = SKData.CreateCopy(upload);
        using var codec = SKCodec.Create(data);
        // Reads only the header first, so a tiny file claiming a huge size is refused before any memory is used.
        if (codec is null || (long)codec.Info.Width * codec.Info.Height > MaxPixels
            || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)) return null;
        using var original = SKBitmap.Decode(codec);
        if (original is null) return null;
        using var upright = Upright(original, codec.EncodedOrigin);
        var scale = Math.Min(1f, MaxSide / (float)Math.Max(upright.Width, upright.Height));
        using var small = upright.Resize(new SKImageInfo(Math.Max(1, (int)(upright.Width * scale)), Math.Max(1, (int)(upright.Height * scale))),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var image = SKImage.FromBitmap(small);
        using var webp = image.Encode(SKEncodedImageFormat.Webp, 82);
        return (webp.ToArray(), "image/webp");
    }

    // Phone photos are often stored sideways with a rotation note, which re-encoding would lose.
    private static SKBitmap Upright(SKBitmap source, SKEncodedOrigin origin)
    {
        var degrees = origin switch { SKEncodedOrigin.RightTop => 90, SKEncodedOrigin.BottomRight => 180, SKEncodedOrigin.LeftBottom => 270, _ => 0 };
        if (degrees == 0) return source.Copy();
        var swap = degrees != 180;
        var target = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height);
        using var canvas = new SKCanvas(target);
        canvas.Translate(target.Width / 2f, target.Height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0, SKSamplingOptions.Default);
        return target;
    }
}
