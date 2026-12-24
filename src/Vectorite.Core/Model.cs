using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vectorite.Core;

public enum ShapeKind { Rectangle, Ellipse, Line, Triangle, Polygon, Star, Heart, Path, Text, Image, Svg }

/// <summary>One object on the canvas. X/Y/Width/Height is the unrotated box; rotation is about its centre.</summary>
public sealed class Shape
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ShapeKind Kind { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; }
    public float Height { get; set; }
    public float Rotation { get; set; }
    public bool FlipX { get; set; }
    public bool FlipY { get; set; }

    /// <summary>"#RRGGBB" or "#RRGGBBAA"; null means no fill.</summary>
    public string? Fill { get; set; } = "#2563EB";
    public string? Fill2 { get; set; }          // set => linear gradient Fill -> Fill2
    public float GradientAngle { get; set; } = 90;
    public string? Stroke { get; set; }
    public float StrokeWidth { get; set; } = 4;
    public float Opacity { get; set; } = 1;

    public float CornerRadius { get; set; }
    public int Sides { get; set; } = 6;         // polygon sides / star points
    public float InnerRatio { get; set; } = 0.5f;

    public string Text { get; set; } = "";
    public string FontFamily { get; set; } = "Segoe UI";
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public float LetterSpacing { get; set; }    // percent of font size
    public bool SingleColor { get; set; }       // draw emoji as one-colour silhouettes

    public string PathData { get; set; } = "";  // SVG path data in its own units
    public float PathWidth { get; set; }        // size of those units
    public float PathHeight { get; set; }
    public bool EvenOdd { get; set; }

    public string? Payload { get; set; }        // base64 PNG (Image) or SVG source (Svg)
    public string? GroupId { get; set; }

    [JsonIgnore] public float CenterX => X + Width / 2;
    [JsonIgnore] public float CenterY => Y + Height / 2;

    public Shape Clone() => (Shape)MemberwiseClone();

    [JsonIgnore]
    public string DisplayName => Kind switch
    {
        ShapeKind.Text => "Text: " + (Text.Length > 18 ? Text[..Cut(Text, 18)] + "…" : Text).Replace('\n', ' '),
        ShapeKind.Svg => "SVG graphic",
        _ => Kind.ToString()
    };

    private static int Cut(string s, int n) => char.IsHighSurrogate(s[n - 1]) ? n - 1 : n;
}

public sealed class Document
{
    public float Width { get; set; } = 512;
    public float Height { get; set; } = 512;
    public string? Background { get; set; }     // null = transparent
    public List<Shape> Shapes { get; set; } = new();

    /// <summary>Set by the SVG import when gradients were replaced by a single colour.</summary>
    [JsonIgnore] public bool GradientsFlattened { get; set; }

    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

    public Document Clone() => new()
    {
        Width = Width, Height = Height, Background = Background,
        Shapes = Shapes.Select(s => s.Clone()).ToList()
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static Document FromJson(string json)
    {
        var d = JsonSerializer.Deserialize<Document>(json, Options) ?? throw new InvalidDataException("Empty document.");
        d.Width = Math.Clamp(d.Width, 1, 16384);
        d.Height = Math.Clamp(d.Height, 1, 16384);
        return d;
    }
}
