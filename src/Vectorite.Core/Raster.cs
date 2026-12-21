using SkiaSharp;

namespace Vectorite.Core;

/// <summary>PNG and ICO output, and image import.</summary>
public static class Raster
{
    public static readonly int[] IconSizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    /// <summary>Renders the document into width×height pixels, centred and keeping its aspect ratio.</summary>
    public static byte[] Png(Document doc, int width, int height, bool background = true)
    {
        if (width < 1 || height < 1 || width > 16384 || height > 16384 || (long)width * height > 100_000_000)
            throw new ArgumentOutOfRangeException(nameof(width), "Choose a size between 1 and 10 000 pixels per side.");
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul))
            ?? throw new InvalidOperationException("Not enough memory for that size.");
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        float k = Math.Min(width / doc.Width, height / doc.Height);
        canvas.Translate((width - doc.Width * k) / 2, (height - doc.Height * k) / 2);
        canvas.Scale(k);
        canvas.ClipRect(SKRect.Create(doc.Width, doc.Height));
        Renderer.Draw(canvas, doc, background);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>A multi-resolution .ico with PNG entries (supported by Windows Vista and later).</summary>
    public static byte[] Ico(Document doc, IEnumerable<int> sizes)
    {
        var list = sizes.Where(s => s is > 0 and <= 256).Distinct().Order().ToList();
        if (list.Count == 0) throw new ArgumentException("Choose at least one icon size.");
        var images = list.Select(s => Png(doc, s, s)).ToList();
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)list.Count);
        int offset = 6 + 16 * list.Count;
        for (int i = 0; i < list.Count; i++)
        {
            w.Write((byte)(list[i] % 256)); w.Write((byte)(list[i] % 256));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((ushort)1); w.Write((ushort)32);
            w.Write(images[i].Length); w.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) w.Write(image);
        return ms.ToArray();
    }

    /// <summary>Loads png/jpg/bmp/gif/webp/ico as an image shape. For icons the largest frame is used.</summary>
    public static Shape ImportImage(byte[] bytes)
    {
        using var bitmap = DecodeLargest(bytes) ?? throw new InvalidDataException("Unsupported or damaged image.");
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return new Shape
        {
            Kind = ShapeKind.Image, Fill = null, Payload = Convert.ToBase64String(png.ToArray()),
            Width = bitmap.Width, Height = bitmap.Height
        };
    }

    private static SKBitmap? DecodeLargest(byte[] b)
    {
        if (b.Length > 22 && b[0] == 0 && b[1] == 0 && b[2] == 1 && b[3] == 0)
        {
            int count = BitConverter.ToUInt16(b, 4), best = -1;
            long bestScore = -1;
            for (int i = 0; i < count && 6 + i * 16 + 16 <= b.Length; i++)
            {
                int o = 6 + i * 16;
                long size = b[o] == 0 ? 256 : b[o];
                long score = size * 100 + BitConverter.ToUInt16(b, o + 6); // size, then colour depth
                if (score > bestScore) { best = o; bestScore = score; }
            }
            if (best >= 0)
            {
                int length = BitConverter.ToInt32(b, best + 8), offset = BitConverter.ToInt32(b, best + 12);
                if (offset > 0 && length > 8 && offset + (long)length <= b.Length)
                {
                    if (b[offset] == 0x89 && b[offset + 1] == 'P') return SKBitmap.Decode(b.AsSpan(offset, length).ToArray());
                    // BMP entry: wrap it as a one-image icon so the codec reads exactly that frame.
                    var one = new byte[22 + length];
                    one[2] = 1; one[4] = 1;
                    Array.Copy(b, best, one, 6, 16);
                    BitConverter.GetBytes(22).CopyTo(one, 18);
                    Array.Copy(b, offset, one, 22, length);
                    return SKBitmap.Decode(one);
                }
            }
        }
        return SKBitmap.Decode(b);
    }
}
