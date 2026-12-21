using System.Globalization;
using SkiaSharp;

namespace Vectorite.Core;

public static class Colors
{
    public static bool TryParse(string? s, out SKColor color)
    {
        color = SKColors.Transparent;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim().TrimStart('#');
        if (s.Length is 3 or 4) s = string.Concat(s.Select(c => new string(c, 2)));
        if (s.Length is not (6 or 8) || !uint.TryParse(s, NumberStyles.HexNumber, null, out var v)) return false;
        if (s.Length == 6) v = (v << 8) | 0xFF;
        color = new SKColor((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static SKColor Parse(string? s) => TryParse(s, out var c) ? c : SKColors.Transparent;

    public static string Format(SKColor c) =>
        c.Alpha == 255 ? $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}" : $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}{c.Alpha:X2}";
}
