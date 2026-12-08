using Microsoft.EntityFrameworkCore;
using Motobuddy.Services.Database;
using SkiaSharp;

namespace Motobuddy.Services.Services;

public sealed class ImageService(MotobuddyDbContext db)
{
    public const int FileLimit = 4 * 1024 * 1024;
    private const int PixelLimit = 12_000_000;
    private static readonly Lazy<byte[]> defaultArtwork = new(() => Artwork(800, 420, 0));

    public async Task SaveRiderPhotoAsync(int rider, Stream file, string contentType, CancellationToken ct)
    {
        var bytes = await NormalizeAsync(file, contentType, 320, ct);
        var existing = await db.RiderPhotos.FindAsync([rider], ct);
        if (existing is null)
            db.RiderPhotos.Add(new RiderPhoto { RiderId = rider, Jpeg = bytes });
        else
            existing.Jpeg = bytes;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw ServiceException.Conflict("The photo changed. Choose it again to retry.");
        }
    }

    public Task RemoveRiderPhotoAsync(int riderId, CancellationToken ct) =>
        db.RiderPhotos.Where(x => x.RiderId == riderId).ExecuteDeleteAsync(ct);

    public async Task<byte[]> RiderPhotoAsync(int id, int viewerId, bool administrator, CancellationToken ct) =>
        await db.RiderPhotos.AsNoTracking()
            .Where(x => x.RiderId == id && (administrator || x.Rider.IsActive && !db.BlockedPeers(viewerId).Contains(id)))
            .Select(x => x.Jpeg).SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Missing("Photo not available.");

    internal static byte[] DefaultArtwork => defaultArtwork.Value;

    public static async Task<byte[]> NormalizeAsync(Stream file, string contentType, int maxEdge, CancellationToken ct)
    {
        if (!file.CanSeek || file.Length is < 1 or > FileLimit)
            throw ServiceException.Invalid("Choose a JPEG or PNG image no larger than 4 MB.");

        using var data = new MemoryStream();
        await file.CopyToAsync(data, ct);
        using var compressed = SKData.CreateCopy(data.ToArray());
        using var codec = SKCodec.Create(compressed);
        if (codec == null || !((codec.EncodedFormat == SKEncodedImageFormat.Jpeg && contentType == "image/jpeg")
            || (codec.EncodedFormat == SKEncodedImageFormat.Png && contentType == "image/png")))
            throw ServiceException.Invalid("The file contents and media type must match a JPEG or PNG image.");

        var info = codec.Info;
        if (info.Width < 1 || info.Height < 1 || (long)info.Width * info.Height > PixelLimit)
            throw ServiceException.Invalid("Choose an image with at most 12 million pixels.");
        using var bitmap = new SKBitmap(new SKImageInfo(info.Width, info.Height));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            throw ServiceException.Invalid("The file is not a complete JPEG or PNG image.");

        var factor = Math.Min(1d, (double)maxEdge / Math.Max(info.Width, info.Height));
        if (factor == 1) return Encode(bitmap);
        using var thumbnail = bitmap.Resize(new SKImageInfo(
            Math.Max(1, (int)(info.Width * factor)), Math.Max(1, (int)(info.Height * factor))),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return Encode(thumbnail ?? throw ServiceException.Invalid("Could not resize the image."));
    }

    internal static byte[] Artwork(int width, int height, int variant)
    {
        using var image = new SKBitmap(width, height);
        using var canvas = new SKCanvas(image);
        using var background = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(width, height),
            [new SKColor((byte)(39 + variant * 17), 72, 79), new SKColor(35, 112, 113)], SKShaderTileMode.Clamp);
        using var fill = new SKPaint { Shader = background };
        canvas.DrawRect(new SKRect(0, 0, width, height), fill);
        using var route = new SKPath();
        route.MoveTo(-5, height * 0.62f);
        route.CubicTo(width * 0.25f, height * 0.15f, width * 0.6f, height * 0.95f, width + 5, height * 0.37f);
        using var line = new SKPaint
        {
            Color = new SKColor(227, 183, 120), IsAntialias = true, Style = SKPaintStyle.Stroke,
            StrokeWidth = height * 0.055f
        };
        canvas.DrawPath(route, line);
        return Encode(image);
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using var result = bitmap.Encode(SKEncodedImageFormat.Jpeg, 85);
        return result?.ToArray() ?? throw ServiceException.Invalid("Could not encode the image.");
    }
}
