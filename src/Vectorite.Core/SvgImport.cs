using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SkiaSharp;

namespace Vectorite.Core;

/// <summary>
/// Imports other people's SVGs. Simple drawings become editable shapes, with gradients replaced by a single
/// colour; anything using features we don't model (clipping, CSS, text, ...) is kept whole as one scalable graphic.
/// </summary>
public static class SvgImport
{
    private sealed class Unsupported : Exception { }

    private sealed record Style(string Fill, string Stroke, float StrokeWidth, float FillOpacity, float StrokeOpacity, float Opacity, bool EvenOdd);

    /// <summary>The file's gradients by id, and whether any shape used one.</summary>
    private sealed class Gradients
    {
        public Dictionary<string, XElement> ById { get; } = new();
        public bool Used { get; set; }
    }

    public static Document Import(string svg)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(svg), settings);
        var root = XDocument.Load(reader).Root;
        if (root == null || root.Name.LocalName != "svg") throw new InvalidDataException("This is not an SVG file.");

        var view = Numbers((string?)root.Attribute("viewBox"));
        float w = Length(root.Attribute("width")) ?? (view.Length == 4 ? view[2] : 512);
        float h = Length(root.Attribute("height")) ?? (view.Length == 4 ? view[3] : 512);
        if (w <= 0 || h <= 0) { w = 512; h = 512; }
        var doc = new Document { Width = Math.Min(w, 16384), Height = Math.Min(h, 16384) };

        try
        {
            var m = SKMatrix.Identity;
            if (view.Length == 4 && view[2] > 0 && view[3] > 0)
            {
                float k = Math.Min(w / view[2], h / view[3]);
                m = SKMatrix.CreateTranslation(-view[0], -view[1])
                    .PostConcat(SKMatrix.CreateScale(k, k))
                    .PostConcat(SKMatrix.CreateTranslation((w - view[2] * k) / 2, (h - view[3] * k) / 2));
            }
            var style = Inherit(new Style("#000000", "none", 1, 1, 1, 1, false), root);
            var gradients = new Gradients();
            foreach (var g in root.Descendants().Where(IsGradient))
                if ((string?)g.Attribute("id") is { } id) gradients.ById.TryAdd(id, g);
            foreach (var child in root.Elements()) Walk(child, m, style, null, doc, gradients);
            doc.GradientsFlattened = gradients.Used;
        }
        catch (Exception e) when (e is Unsupported or FormatException)
        {
            doc.Shapes.Clear();
            doc.Shapes.Add(AsGraphic(svg, doc.Width, doc.Height));
        }
        return doc;
    }

    /// <summary>The whole SVG as a single movable, scalable object.</summary>
    public static Shape AsGraphic(string svg, float width, float height)
    {
        var picture = Renderer.LoadSvg(svg)?.Picture ?? throw new InvalidDataException("The SVG could not be rendered.");
        var c = picture.CullRect;
        return new Shape
        {
            Kind = ShapeKind.Svg, Payload = svg, Fill = null,
            Width = c.Width > 0 ? c.Width : width, Height = c.Height > 0 ? c.Height : height
        };
    }

    private static void Walk(XElement e, SKMatrix parent, Style inherited, string? group, Document doc, Gradients gradients)
    {
        var name = e.Name.LocalName;
        if (name is "title" or "desc" or "metadata" or "namedview") return;
        if (IsGradient(e)) return;
        if (name == "defs") { if (!e.Elements().All(IsGradient)) throw new Unsupported(); return; }
        if (e.Attribute("clip-path") != null || e.Attribute("mask") != null || e.Attribute("filter") != null || e.Attribute("class") != null)
            throw new Unsupported();

        var style = Inherit(inherited, e);
        var m = Transform((string?)e.Attribute("transform")).PostConcat(parent);

        if (name == "g")
        {
            group ??= Guid.NewGuid().ToString("N");
            foreach (var child in e.Elements()) Walk(child, m, style, group, doc, gradients);
            return;
        }

        float A(string a) => Length(e.Attribute(a)) ?? 0;
        var path = new SKPath();
        switch (name)
        {
            case "rect":
                var r = SKRect.Create(A("x"), A("y"), A("width"), A("height"));
                float rx = Length(e.Attribute("rx")) ?? A("ry"), ry = Length(e.Attribute("ry")) ?? rx;
                if (rx > 0) path.AddRoundRect(r, rx, ry); else path.AddRect(r);
                break;
            case "circle": path.AddCircle(A("cx"), A("cy"), A("r")); break;
            case "ellipse": path.AddOval(new SKRect(A("cx") - A("rx"), A("cy") - A("ry"), A("cx") + A("rx"), A("cy") + A("ry"))); break;
            case "line": path.MoveTo(A("x1"), A("y1")); path.LineTo(A("x2"), A("y2")); break;
            case "polyline":
            case "polygon":
                var n = Numbers((string?)e.Attribute("points"));
                var pts = Enumerable.Range(0, n.Length / 2).Select(i => new SKPoint(n[i * 2], n[i * 2 + 1])).ToArray();
                path.AddPoly(pts, name == "polygon");
                break;
            case "path":
                path = SKPath.ParseSvgPathData((string?)e.Attribute("d") ?? "") ?? throw new Unsupported();
                break;
            default: throw new Unsupported();
        }
        if (path.IsEmpty) return;
        path.FillType = style.EvenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
        using var moved = new SKPath { FillType = path.FillType };
        path.Transform(m, moved);
        moved.FillType = path.FillType;

        var shape = Geometry.FromPath(moved, new Shape
        {
            Fill = name == "line" ? null : Color(style.Fill, style.FillOpacity, gradients),
            Stroke = Color(style.Stroke, style.StrokeOpacity, gradients),
            StrokeWidth = style.StrokeWidth * (float)Math.Sqrt(Math.Abs(m.ScaleX * m.ScaleY - m.SkewX * m.SkewY)),
            Opacity = style.Opacity, GroupId = group
        });
        doc.Shapes.Add(shape);
    }

    private static bool IsGradient(XElement e) => e.Name.LocalName is "linearGradient" or "radialGradient";

    /// <summary>An element's attributes, with its style="..." declarations on top.</summary>
    private static Dictionary<string, string> Props(XElement e)
    {
        var props = e.Attributes().Where(a => a.Name.Namespace == XNamespace.None).ToDictionary(a => a.Name.LocalName, a => a.Value);
        if (props.TryGetValue("style", out var css))
            foreach (var part in css.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':', 2);
                if (kv.Length == 2) props[kv[0].Trim()] = kv[1].Trim();
            }
        return props;
    }

    private static Style Inherit(Style s, XElement e)
    {
        var props = Props(e);
        string Get(string k, string fallback) => props.TryGetValue(k, out var v) && v != "inherit" ? v : fallback;
        float Num(string k, float fallback) => props.TryGetValue(k, out var v) ? Length(v) ?? fallback : fallback;
        return new Style(
            Get("fill", s.Fill), Get("stroke", s.Stroke), Num("stroke-width", s.StrokeWidth),
            Num("fill-opacity", s.FillOpacity), Num("stroke-opacity", s.StrokeOpacity),
            s.Opacity * Num("opacity", 1), Get("fill-rule", s.EvenOdd ? "evenodd" : "nonzero") == "evenodd");
    }

    /// <summary>The colour standing in for a gradient: its first stop, or the first of the least transparent ones.</summary>
    private static string? Flatten(string url, float opacity, Gradients gradients)
    {
        int hash = url.IndexOf('#'), end = url.IndexOf(')');
        if (hash < 0 || end < hash) throw new Unsupported();
        var id = url[(hash + 1)..end].Trim(' ', '"', '\'');
        if (!gradients.ById.TryGetValue(id, out var gradient)) throw new Unsupported(); // a pattern, or missing

        // A gradient without stops borrows them from the one it links to.
        var seen = new HashSet<XElement>();
        while (!gradient.Elements().Any(x => x.Name.LocalName == "stop"))
        {
            var link = gradient.Attributes().FirstOrDefault(a => a.Name.LocalName == "href")?.Value.Trim().TrimStart('#');
            if (!seen.Add(gradient) || link == null || !gradients.ById.TryGetValue(link, out gradient)) throw new Unsupported();
        }

        var stops = gradient.Elements().Where(x => x.Name.LocalName == "stop").Select(x =>
        {
            if (x.Attribute("class") != null) throw new Unsupported();
            var props = Props(x);
            return (Color: props.GetValueOrDefault("stop-color", "#000000"),
                    Opacity: props.TryGetValue("stop-opacity", out var o) ? Length(o) ?? 1 : 1);
        });
        var stop = stops.MaxBy(x => x.Opacity); // the first one, on a tie
        gradients.Used = true;
        return Color(stop.Color, stop.Opacity * opacity, gradients);
    }

    private static string? Color(string value, float opacity, Gradients gradients)
    {
        value = value.Trim();
        if (value.StartsWith("url(")) return Flatten(value, opacity, gradients);
        if (value is "none" or "transparent") return null;
        SKColor c;
        if (value.StartsWith('#')) { if (!Colors.TryParse(value, out c)) throw new Unsupported(); }
        else if (value.StartsWith("rgb(") && !value.Contains('%'))
        {
            var n = Numbers(value[4..].TrimEnd(')'));
            if (n.Length != 3) throw new Unsupported();
            c = new SKColor((byte)n[0], (byte)n[1], (byte)n[2]);
        }
        else
        {
            c = value.ToLowerInvariant() switch
            {
                "black" or "currentcolor" => SKColors.Black, "white" => SKColors.White, "red" => new(255, 0, 0),
                "green" => new(0, 128, 0), "blue" => new(0, 0, 255), "yellow" => new(255, 255, 0),
                "orange" => new(255, 165, 0), "gray" or "grey" => new(128, 128, 128), "purple" => new(128, 0, 128),
                _ => throw new Unsupported()
            };
        }
        return Colors.Format(c.WithAlpha((byte)Math.Clamp(c.Alpha * opacity, 0, 255)));
    }

    private static SKMatrix Transform(string? text)
    {
        var result = SKMatrix.Identity;
        if (string.IsNullOrWhiteSpace(text)) return result;
        // SVG applies the right-most function first.
        foreach (var part in text.Split(')', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Reverse())
        {
            var bits = part.Split('(', 2);
            if (bits.Length != 2) throw new Unsupported();
            var v = Numbers(bits[1]);
            if (v.Length == 0) throw new Unsupported();
            var m = bits[0].Trim(' ', ',') switch
            {
                "translate" => SKMatrix.CreateTranslation(v[0], v.Length > 1 ? v[1] : 0),
                "scale" => SKMatrix.CreateScale(v[0], v.Length > 1 ? v[1] : v[0]),
                "rotate" => v.Length > 2 ? SKMatrix.CreateRotationDegrees(v[0], v[1], v[2]) : SKMatrix.CreateRotationDegrees(v[0]),
                "matrix" when v.Length == 6 => new SKMatrix(v[0], v[2], v[4], v[1], v[3], v[5], 0, 0, 1),
                _ => throw new Unsupported()
            };
            result = result.PostConcat(m);
        }
        return result;
    }

    private static float[] Numbers(string? s) => s == null ? Array.Empty<float>() :
        s.Split(new[] { ' ', ',', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
         .Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();

    private static float? Length(XAttribute? a) => a == null ? null : Length(a.Value);

    private static float? Length(string s)
    {
        s = s.Trim();
        if (s.EndsWith("px")) s = s[..^2];
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && float.IsFinite(v) ? v : null;
    }
}
