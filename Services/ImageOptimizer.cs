using SkiaSharp;

namespace CovenantMedia.Services;

/// <summary>
/// Turns an uploaded photo into a WebP no wider than the given limit. Most of the church audience is on a
/// phone, so a 6 MB camera photo should not be what a visitor downloads to see a gallery thumbnail.
/// A file that cannot be decoded is left alone: the caller keeps its original bytes.
/// </summary>
public sealed class ImageOptimizer(ILogger<ImageOptimizer> logger)
{
    public byte[]? ToWebp(Stream source, int maxWidth, int quality = 78)
    {
        try
        {
            using var original = SKBitmap.Decode(source);
            if (original is null || original.Width <= 0 || original.Height <= 0) return null;
            var width = maxWidth > 0 ? Math.Min(maxWidth, original.Width) : original.Width;
            var height = Math.Max(1, (int)Math.Round(original.Height * (width / (double)original.Width)));

            using var resized = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(resized))
            {
                canvas.Clear(SKColors.Transparent);
                using var image = SKImage.FromBitmap(original);
                canvas.DrawImage(image, SKRect.Create(width, height),
                    new SKSamplingOptions(SKCubicResampler.Mitchell), null);
                canvas.Flush();
            }

            using var output = SKImage.FromBitmap(resized);
            using var encoded = output.Encode(SKEncodedImageFormat.Webp, Math.Clamp(quality, 1, 100));
            return encoded?.ToArray();
        }
        catch (Exception error)
        {
            // A native imaging failure must never break an admin upload; the original is stored instead.
            logger.LogInformation("Image was kept in its original format: {Reason}", error.GetType().Name);
            return null;
        }
    }
}
