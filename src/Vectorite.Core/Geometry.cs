using SkiaSharp;

namespace Vectorite.Core;

public static class Geometry
{
    /// <summary>Outline of a shape in local coordinates (0,0)-(Width,Height).</summary>
    public static SKPath Outline(Shape s)
    {
        float w = s.Width, h = s.Height;
        var p = new SKPath();
        switch (s.Kind)
        {
            case ShapeKind.Rectangle:
                float r = Math.Clamp(s.CornerRadius, 0, Math.Min(w, h) / 2);
                if (r > 0) p.AddRoundRect(SKRect.Create(w, h), r, r); else p.AddRect(SKRect.Create(w, h));
                break;
            case ShapeKind.Ellipse: p.AddOval(SKRect.Create(w, h)); break;
            case ShapeKind.Line: p.MoveTo(0, 0); p.LineTo(w, h); break;
            case ShapeKind.Triangle: p.AddPoly(new[] { new SKPoint(w / 2, 0), new SKPoint(w, h), new SKPoint(0, h) }); break;
            case ShapeKind.Polygon:
            case ShapeKind.Star:
                p.AddPoly(Radial(w, h, Math.Clamp(s.Sides, 3, 60), s.Kind == ShapeKind.Star ? s.InnerRatio : null));
                break;
            case ShapeKind.Heart:
                p.MoveTo(w * .5f, h);
                p.CubicTo(w * .1f, h * .72f, 0, h * .5f, 0, h * .28f);
                p.CubicTo(0, h * .1f, w * .13f, 0, w * .27f, 0);
                p.CubicTo(w * .38f, 0, w * .46f, h * .07f, w * .5f, h * .18f);
                p.CubicTo(w * .54f, h * .07f, w * .62f, 0, w * .73f, 0);
                p.CubicTo(w * .87f, 0, w, h * .1f, w, h * .28f);
                p.CubicTo(w, h * .5f, w * .9f, h * .72f, w * .5f, h);
                p.Close();
                break;
            case ShapeKind.Path:
                p.Dispose();
                p = SKPath.ParseSvgPathData(s.PathData) ?? new SKPath();
                p.Transform(SKMatrix.CreateScale(s.PathWidth > 0 ? w / s.PathWidth : 1, s.PathHeight > 0 ? h / s.PathHeight : 1));
                p.FillType = s.EvenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
                break;
            default: p.AddRect(SKRect.Create(w, h)); break;
        }
        return p;
    }

    private static SKPoint[] Radial(float w, float h, int n, float? inner)
    {
        int count = inner is null ? n : n * 2;
        var pts = Enumerable.Range(0, count).Select(i =>
        {
            double a = -Math.PI / 2 + i * 2 * Math.PI / count;
            double r = inner is { } k && i % 2 == 1 ? Math.Clamp(k, .05f, 1) : 1;
            return new SKPoint((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r));
        }).ToArray();
        // Stretch so the figure exactly fills its box.
        float l = pts.Min(p => p.X), t = pts.Min(p => p.Y), rw = pts.Max(p => p.X) - l, rh = pts.Max(p => p.Y) - t;
        return pts.Select(p => new SKPoint((p.X - l) / rw * w, (p.Y - t) / rh * h)).ToArray();
    }

    /// <summary>The filled areas of a shape (one for plain shapes, one per glyph layer for text).</summary>
    public static List<Piece> Pieces(Shape s)
    {
        if (s.Kind != ShapeKind.Text)
        {
            var o = Outline(s);
            return new() { new Piece(o, null, null, o.Bounds) };
        }
        var layout = TextLayout.Layout(s);
        var m = SKMatrix.CreateScale(s.Width / layout.Width, s.Height / layout.Height);
        return layout.Pieces.Select(p =>
        {
            SKPath? path = null;
            if (p.Path != null) { path = new SKPath(); p.Path.Transform(m, path); }
            return p with { Path = path, Rect = m.MapRect(p.Rect) };
        }).ToList();
    }

    /// <summary>Local coordinates to document coordinates.</summary>
    public static SKMatrix Transform(Shape s)
    {
        var m = SKMatrix.CreateTranslation(-s.Width / 2, -s.Height / 2);
        m = m.PostConcat(SKMatrix.CreateScale(s.FlipX ? -1 : 1, s.FlipY ? -1 : 1));
        m = m.PostConcat(SKMatrix.CreateRotationDegrees(s.Rotation));
        return m.PostConcat(SKMatrix.CreateTranslation(s.CenterX, s.CenterY));
    }

    /// <summary>Axis-aligned bounds in document coordinates.</summary>
    public static SKRect Bounds(Shape s) => Transform(s).MapRect(SKRect.Create(s.Width, s.Height));

    public static bool HitTest(Shape s, SKPoint doc, float tolerance)
    {
        if (!Transform(s).TryInvert(out var inv)) return false;
        var p = inv.MapPoint(doc);
        var box = SKRect.Create(s.Width, s.Height);
        float reach = Math.Max(tolerance, s.Stroke != null ? s.StrokeWidth / 2 : 0);
        box.Inflate(reach, reach);
        if (!box.Contains(p)) return false;
        if (s.Kind is ShapeKind.Text or ShapeKind.Image or ShapeKind.Svg) return true;
        using var path = Outline(s);
        if (s.Kind != ShapeKind.Line && s.Fill != null && path.Contains(p.X, p.Y)) return true;
        using var paint = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(s.Stroke != null ? s.StrokeWidth : 0, tolerance * 2) };
        using var wide = new SKPath();
        paint.GetFillPath(path, wide);
        return wide.Contains(p.X, p.Y);
    }

    /// <summary>Creates a Path shape from a path in document coordinates, styled like <paramref name="style"/>.</summary>
    public static Shape FromPath(SKPath path, Shape style)
    {
        var b = path.TightBounds;
        using var local = new SKPath();
        path.Transform(SKMatrix.CreateTranslation(-b.Left, -b.Top), local);
        var s = style.Clone();
        s.Id = Guid.NewGuid().ToString("N");
        s.Kind = ShapeKind.Path;
        s.X = b.Left; s.Y = b.Top; s.Width = b.Width; s.Height = b.Height;
        s.PathWidth = b.Width; s.PathHeight = b.Height;
        s.PathData = local.ToSvgPathData();
        s.EvenOdd = path.FillType == SKPathFillType.EvenOdd;
        s.Rotation = 0; s.FlipX = s.FlipY = false; s.Payload = null; s.Text = "";
        return s;
    }

    /// <summary>A shape's filled area in document coordinates (text becomes its glyph outlines).</summary>
    public static SKPath DocumentPath(Shape s)
    {
        var result = new SKPath();
        var m = Transform(s);
        var pieces = Pieces(s).Where(p => p.Path != null).ToList();
        foreach (var piece in pieces)
        {
            using var moved = new SKPath();
            piece.Path!.Transform(m, moved);
            result.AddPath(moved);
        }
        result.FillType = s.EvenOdd && s.Kind == ShapeKind.Path ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
        return result;
    }

    /// <summary>Union / subtract / intersect / exclude. The first (lowest) shape provides the style.</summary>
    public static Shape? Combine(IReadOnlyList<Shape> shapes, SKPathOp op)
    {
        var usable = shapes.Where(s => s.Kind is not (ShapeKind.Image or ShapeKind.Svg or ShapeKind.Line)).ToList();
        if (usable.Count < 2) return null;
        var acc = DocumentPath(usable[0]);
        foreach (var s in usable.Skip(1))
        {
            using var next = DocumentPath(s);
            var result = acc.Op(next, op);
            acc.Dispose();
            if (result == null) return null;
            acc = result;
        }
        using (acc) return acc.IsEmpty ? null : FromPath(acc, usable[0]);
    }
}
