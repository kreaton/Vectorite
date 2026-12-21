using System.Globalization;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace Vectorite.Core;

/// <summary>A filled area in a shape's local coordinates. Color null means "use the shape's fill".</summary>
public sealed record Piece(SKPath? Path, SKColor? Color, SKImage? Image, SKRect Rect);

/// <summary>Turns text (including emoji) into outlines at a reference size of 100 units.</summary>
public static class TextLayout
{
    public const float ReferenceSize = 100;

    public sealed record Result(float Width, float Height, List<Piece> Pieces);

    private static readonly Dictionary<string, Result> Cache = new();

    public static Result Layout(Shape s)
    {
        var key = string.Join('\u0001', s.Text, s.FontFamily, s.Bold, s.Italic, s.LetterSpacing, s.SingleColor);
        if (Cache.TryGetValue(key, out var r)) return r;
        if (Cache.Count > 300) Cache.Clear();
        return Cache[key] = Build(s);
    }

    private static Result Build(Shape s)
    {
        var style = new SKFontStyle(s.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal,
            s.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
        var primary = SKTypeface.FromFamilyName(s.FontFamily, style) ?? SKTypeface.Default;

        using var metricsFont = new SKFont(primary, ReferenceSize);
        var m = metricsFont.Metrics;
        float lineHeight = m.Descent - m.Ascent;

        var pieces = new List<Piece>();
        float width = 0;
        var lines = s.Text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            float baseline = -m.Ascent + i * lineHeight, x = 0;
            foreach (var (face, run) in Runs(lines[i], primary, style))
                x = Shape(s, face, run, x, baseline, pieces);
            width = Math.Max(width, x);
        }
        return new Result(Math.Max(width, 1), Math.Max(lineHeight * lines.Length, 1), pieces);
    }

    // Split a line into runs that share a typeface, falling back per grapheme (emoji, CJK, symbols).
    private static IEnumerable<(SKTypeface, string)> Runs(string line, SKTypeface primary, SKFontStyle style)
    {
        SKTypeface? current = null;
        var run = "";
        var e = StringInfo.GetTextElementEnumerator(line);
        while (e.MoveNext())
        {
            var element = e.GetTextElement();
            var face = Pick(element, primary, style);
            if (current != null && face.FamilyName != current.FamilyName)
            {
                yield return (current, run);
                run = "";
            }
            current = face;
            run += element;
        }
        if (current != null) yield return (current, run);
    }

    private static SKTypeface Pick(string element, SKTypeface primary, SKFontStyle style)
    {
        int cp = char.ConvertToUtf32(element, 0);
        bool emoji = cp >= 0x1F000 || element.Contains('\uFE0F') || element.Contains('\u20E3') || cp is >= 0x2600 and <= 0x27BF;
        if (primary.GetGlyph(cp) != 0 && (!emoji || ColorFont.For(primary).IsColorFont)) return primary;
        if (emoji)
        {
            var segoe = SKTypeface.FromFamilyName("Segoe UI Emoji");
            if (segoe != null && segoe.FamilyName == "Segoe UI Emoji" && segoe.GetGlyph(cp) != 0) return segoe;
        }
        return SKFontManager.Default.MatchCharacter(null, style, null, cp) ?? primary;
    }

    private static float Shape(Shape s, SKTypeface face, string text, float x, float baseline, List<Piece> pieces)
    {
        using var font = new SKFont(face, ReferenceSize)
        {
            Subpixel = true, LinearMetrics = true, Hinting = SKFontHinting.None, Edging = SKFontEdging.Antialias
        };
        using var shaper = new SKShaper(face);
        var shaped = shaper.Shape(text, font);
        var colr = ColorFont.For(face);
        float spacing = s.LetterSpacing / 100 * ReferenceSize;

        for (int i = 0; i < shaped.Codepoints.Length; i++)
        {
            ushort glyph = (ushort)shaped.Codepoints[i];
            float gx = x + shaped.Points[i].X + i * spacing, gy = baseline + shaped.Points[i].Y;
            var layers = colr.Layers(glyph);
            if (layers != null)
            {
                foreach (var (g, color) in layers)
                    Add(font, g, gx, gy, s.SingleColor ? null : color, pieces);
                continue;
            }
            using var outline = font.GetGlyphPath(glyph);
            bool hasOutline = outline != null && !outline.IsEmpty;
            // Colour glyphs without v0 layers (COLRv1 gradients, bitmap fonts) are rendered to a picture.
            bool colorOnly = IsColorGlyph(font, glyph, colr, hasOutline);
            if (colorOnly && !(s.SingleColor && hasOutline)) AddImage(font, glyph, gx, gy, pieces);
            else if (hasOutline) Add(font, glyph, gx, gy, null, pieces);
        }
        return x + shaped.Width + Math.Max(0, shaped.Codepoints.Length) * spacing;
    }

    private static bool IsColorGlyph(SKFont font, ushort glyph, ColorFont colr, bool hasOutline)
    {
        var widths = new float[1];
        var bounds = new SKRect[1];
        font.GetGlyphWidths(new[] { glyph }, widths, bounds);
        if (bounds[0].IsEmpty) return false;          // space
        if (!hasOutline) return true;                 // bitmap glyph
        if (!colr.HasColrTable) return false;
        // In a COLR font, see whether drawing the glyph produces anything other than the paint colour.
        using var probe = new SKBitmap(64, 64);
        using var canvas = new SKCanvas(probe);
        canvas.Clear(SKColors.Transparent);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var small = new SKFont(font.Typeface, 44);
        using var blob = OneGlyph(small, glyph);
        canvas.DrawText(blob, 6, 50, paint);
        return probe.Pixels.Any(p => p.Alpha > 200 && (p.Red > 40 || p.Green > 40 || p.Blue > 40));
    }

    private static SKTextBlob OneGlyph(SKFont font, ushort glyph)
    {
        using var builder = new SKTextBlobBuilder();
        var run = builder.AllocateRun(font, 1, 0, 0);
        run.SetGlyphs(new[] { glyph });
        return builder.Build()!;
    }

    private static void Add(SKFont font, ushort glyph, float x, float y, SKColor? color, List<Piece> pieces)
    {
        using var path = font.GetGlyphPath(glyph);
        if (path == null || path.IsEmpty) return;
        var moved = new SKPath();
        path.Transform(SKMatrix.CreateTranslation(x, y), moved);
        pieces.Add(new Piece(moved, color, null, moved.Bounds));
    }

    private static void AddImage(SKFont font, ushort glyph, float x, float y, List<Piece> pieces)
    {
        const float scale = 5; // 500 px per em keeps large exports sharp
        var widths = new float[1];
        var bounds = new SKRect[1];
        font.GetGlyphWidths(new[] { glyph }, widths, bounds);
        var b = bounds[0];
        int w = (int)Math.Ceiling(b.Width * scale) + 4, h = (int)Math.Ceiling(b.Height * scale) + 4;
        using var surface = SKSurface.Create(new SKImageInfo(w, h));
        surface.Canvas.Clear(SKColors.Transparent);
        using var big = new SKFont(font.Typeface, ReferenceSize * scale);
        using var blob = OneGlyph(big, glyph);
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black };
        surface.Canvas.DrawText(blob, -b.Left * scale + 2, -b.Top * scale + 2, paint);
        var rect = SKRect.Create(x + b.Left - 2 / scale, y + b.Top - 2 / scale, w / scale, h / scale);
        pieces.Add(new Piece(null, null, surface.Snapshot(), rect));
    }
}
