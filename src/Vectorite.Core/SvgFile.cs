using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SkiaSharp;

namespace Vectorite.Core;

/// <summary>
/// Writes standard SVG with all text and emoji converted to outlines. The editable document is stored in
/// &lt;metadata&gt; together with a hash of the drawing, so files changed by other tools are re-imported
/// from what they actually show.
/// </summary>
public static partial class SvgFile
{
    private const string Marker = "vectorite-model";

    private static string N(float v) => Math.Round(v, 3).ToString(CultureInfo.InvariantCulture);

    public static string Write(Document doc)
    {
        var defs = new StringBuilder();
        var body = new StringBuilder();
        if (Colors.TryParse(doc.Background, out var bg))
            body.Append($"<rect width=\"{N(doc.Width)}\" height=\"{N(doc.Height)}\" {Paint("fill", bg)}/>\n");
        int index = 0;
        foreach (var s in doc.Shapes) WriteShape(body, defs, s, index++);

        var drawing = (defs.Length > 0 ? $"<defs>\n{defs}</defs>\n" : "") + body;
        var model = Convert.ToBase64String(Encoding.UTF8.GetBytes(doc.ToJson()));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
               $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{N(doc.Width)}\" height=\"{N(doc.Height)}\" " +
               $"viewBox=\"0 0 {N(doc.Width)} {N(doc.Height)}\">\n" +
               $"<metadata id=\"{Marker}\" data-hash=\"{Hash(drawing)}\">{model}</metadata>\n" +
               drawing + "</svg>\n";
    }

    private static string Hash(string drawing) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(drawing.Replace("\r", "").Trim())));

    private static string Paint(string attr, SKColor c) =>
        $"{attr}=\"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}\"" + (c.Alpha < 255 ? $" {attr}-opacity=\"{N(c.Alpha / 255f)}\"" : "");

    private static void WriteShape(StringBuilder body, StringBuilder defs, Shape s, int index)
    {
        if (s.Opacity <= 0) return;
        var m = Geometry.Transform(s);
        body.Append($"<g transform=\"matrix({N6(m.ScaleX)} {N6(m.SkewY)} {N6(m.SkewX)} {N6(m.ScaleY)} {N(m.TransX)} {N(m.TransY)})\"");
        if (s.Opacity < 1) body.Append($" opacity=\"{N(s.Opacity)}\"");
        body.Append(">\n");

        if (s.Kind == ShapeKind.Image)
            body.Append($"<image width=\"{N(s.Width)}\" height=\"{N(s.Height)}\" preserveAspectRatio=\"none\" href=\"data:image/png;base64,{s.Payload}\"/>\n");
        else if (s.Kind == ShapeKind.Svg)
            body.Append($"<image width=\"{N(s.Width)}\" height=\"{N(s.Height)}\" preserveAspectRatio=\"none\" href=\"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(s.Payload ?? ""))}\"/>\n");
        else WriteVector(body, defs, s, index);
        body.Append("</g>\n");
    }

    private static string N6(float v) => Math.Round(v, 6).ToString(CultureInfo.InvariantCulture);

    private static void WriteVector(StringBuilder body, StringBuilder defs, Shape s, int index)
    {
        var pieces = Geometry.Pieces(s);
        string fill = "fill=\"none\"";
        if (s.Kind != ShapeKind.Line && Colors.TryParse(s.Fill, out var c1))
        {
            fill = Paint("fill", c1);
            if (Colors.TryParse(s.Fill2, out var c2))
            {
                var (a, b) = Renderer.GradientLine(s);
                defs.Append($"<linearGradient id=\"g{index}\" gradientUnits=\"userSpaceOnUse\" x1=\"{N(a.X)}\" y1=\"{N(a.Y)}\" x2=\"{N(b.X)}\" y2=\"{N(b.Y)}\">")
                    .Append($"<stop offset=\"0\" {Stop(c1)}/><stop offset=\"1\" {Stop(c2)}/></linearGradient>\n");
                fill = $"fill=\"url(#g{index})\"";
            }
        }
        string? stroke = null;
        if (s.StrokeWidth > 0 && Colors.TryParse(s.Stroke, out var sc))
            stroke = $"{Paint("stroke", sc)} stroke-width=\"{N(s.StrokeWidth)}\" stroke-linejoin=\"round\" stroke-linecap=\"round\"";

        bool strokeFirst = s.Kind == ShapeKind.Text;
        if (stroke != null && strokeFirst)
            foreach (var p in pieces.Where(p => p.Path != null))
                body.Append($"<path d=\"{p.Path!.ToSvgPathData()}\" fill=\"none\" {stroke}/>\n");

        foreach (var p in pieces)
        {
            if (p.Image != null)
            {
                using var data = p.Image.Encode(SKEncodedImageFormat.Png, 100);
                body.Append($"<image x=\"{N(p.Rect.Left)}\" y=\"{N(p.Rect.Top)}\" width=\"{N(p.Rect.Width)}\" height=\"{N(p.Rect.Height)}\" preserveAspectRatio=\"none\" href=\"data:image/png;base64,{Convert.ToBase64String(data.ToArray())}\"/>\n");
                continue;
            }
            var paint = p.Color is { } color ? Paint("fill", color) : fill;
            var rule = p.Path!.FillType == SKPathFillType.EvenOdd ? " fill-rule=\"evenodd\"" : "";
            var outline = stroke != null && !strokeFirst ? " " + stroke : "";
            if (paint == "fill=\"none\"" && outline == "") continue;
            body.Append($"<path d=\"{p.Path.ToSvgPathData()}\" {paint}{rule}{outline}/>\n");
        }
    }

    private static string Stop(SKColor c) =>
        $"stop-color=\"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}\"" + (c.Alpha < 255 ? $" stop-opacity=\"{N(c.Alpha / 255f)}\"" : "");

    // Files saved under the earlier name, Logo Studio, carry "logostudio-model"; they still open.
    [GeneratedRegex("<metadata id=\"(?:vectorite|logostudio)-model\" data-hash=\"([0-9A-F]+)\">([A-Za-z0-9+/=]*)</metadata>")]
    private static partial Regex ModelRegex();

    /// <summary>Opens our own files losslessly; other SVGs are imported.</summary>
    public static Document Read(string svg)
    {
        var m = ModelRegex().Match(svg);
        if (m.Success)
        {
            var drawing = svg[(m.Index + m.Length)..];
            int end = drawing.LastIndexOf("</svg>", StringComparison.Ordinal);
            if (end >= 0 && Hash(drawing[..end]) == m.Groups[1].Value)
                return Document.FromJson(Encoding.UTF8.GetString(Convert.FromBase64String(m.Groups[2].Value)));
        }
        return SvgImport.Import(svg);
    }
}
