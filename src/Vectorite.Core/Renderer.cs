using System.Text;
using SkiaSharp;
using Svg.Skia;

namespace Vectorite.Core;

public static class Renderer
{
    private static readonly Dictionary<string, object> Payloads = new();
    public static readonly SKSamplingOptions Sampling = new(SKCubicResampler.Mitchell);

    public static void Draw(SKCanvas canvas, Document doc, bool background = true)
    {
        if (background && Colors.TryParse(doc.Background, out var bg))
        {
            using var paint = new SKPaint { Color = bg };
            canvas.DrawRect(SKRect.Create(doc.Width, doc.Height), paint);
        }
        foreach (var s in doc.Shapes) Draw(canvas, s);
    }

    public static SKImage? DecodeImage(string payload)
    {
        if (!Payloads.TryGetValue(payload, out var o))
        {
            var image = SKImage.FromEncodedData(Convert.FromBase64String(payload));
            if (image == null) return null;
            Payloads[payload] = o = image;
        }
        return o as SKImage;
    }

    public static SKSvg? LoadSvg(string source)
    {
        if (!Payloads.TryGetValue(source, out var o))
        {
            var svg = new SKSvg();
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));
            if (svg.Load(stream) == null) return null;
            Payloads[source] = o = svg;
        }
        return o as SKSvg;
    }

    /// <summary>Gradient end points across the shape's box.</summary>
    public static (SKPoint, SKPoint) GradientLine(Shape s)
    {
        double a = s.GradientAngle * Math.PI / 180;
        float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
        float half = (Math.Abs(dx) * s.Width + Math.Abs(dy) * s.Height) / 2;
        var c = new SKPoint(s.Width / 2, s.Height / 2);
        return (new SKPoint(c.X - dx * half, c.Y - dy * half), new SKPoint(c.X + dx * half, c.Y + dy * half));
    }

    public static void Draw(SKCanvas canvas, Shape s)
    {
        if (s.Opacity <= 0) return;
        int save = canvas.Save();
        var m = Geometry.Transform(s);
        canvas.Concat(in m);
        if (s.Opacity < 1)
        {
            using var layer = new SKPaint { Color = SKColors.Black.WithAlpha((byte)(s.Opacity * 255)) };
            canvas.SaveLayer(layer);
        }

        if (s.Kind == ShapeKind.Image)
        {
            if (s.Payload != null && DecodeImage(s.Payload) is { } image)
            {
                using var p = new SKPaint { IsAntialias = true };
                canvas.DrawImage(image, SKRect.Create(s.Width, s.Height), Sampling, p);
            }
        }
        else if (s.Kind == ShapeKind.Svg)
        {
            if (s.Payload != null && LoadSvg(s.Payload)?.Picture is { } picture)
            {
                var c = picture.CullRect;
                if (c.Width > 0 && c.Height > 0)
                {
                    canvas.Scale(s.Width / c.Width, s.Height / c.Height);
                    canvas.Translate(-c.Left, -c.Top);
                    canvas.DrawPicture(picture);
                }
            }
        }
        else DrawVector(canvas, s);
        canvas.RestoreToCount(save);
    }

    private static void DrawVector(SKCanvas canvas, Shape s)
    {
        var pieces = Geometry.Pieces(s);
        using var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
        bool hasFill = s.Kind != ShapeKind.Line && Colors.TryParse(s.Fill, out var fc);
        fill.Color = Colors.Parse(s.Fill);
        if (hasFill && Colors.TryParse(s.Fill2, out var second))
        {
            var (a, b) = GradientLine(s);
            fill.Color = SKColors.Black;
            fill.Shader = SKShader.CreateLinearGradient(a, b, new[] { Colors.Parse(s.Fill), second }, null, SKShaderTileMode.Clamp);
        }

        using var stroke = new SKPaint
        {
            IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = s.StrokeWidth,
            Color = Colors.Parse(s.Stroke), StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round
        };
        bool hasStroke = s.Stroke != null && s.StrokeWidth > 0;

        // Text outlines are drawn behind the letters so thick outlines don't eat into them.
        bool strokeFirst = s.Kind == ShapeKind.Text;
        if (hasStroke && strokeFirst)
            foreach (var p in pieces.Where(p => p.Path != null)) canvas.DrawPath(p.Path, stroke);

        foreach (var p in pieces)
        {
            if (p.Image != null)
            {
                using var ip = new SKPaint { IsAntialias = true };
                canvas.DrawImage(p.Image, p.Rect, Sampling, ip);
            }
            else if (p.Color is { } color)
            {
                using var layer = new SKPaint { IsAntialias = true, Color = color };
                canvas.DrawPath(p.Path, layer);
            }
            else if (hasFill) canvas.DrawPath(p.Path, fill);
        }

        if (hasStroke && !strokeFirst)
            foreach (var p in pieces) canvas.DrawPath(p.Path, stroke);
    }
}
