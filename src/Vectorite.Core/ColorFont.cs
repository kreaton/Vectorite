using System.Buffers.Binary;
using SkiaSharp;

namespace Vectorite.Core;

/// <summary>Reads the COLR (version 0 layers) and CPAL tables so colour emoji can be drawn as real vectors.</summary>
internal sealed class ColorFont
{
    private readonly Dictionary<ushort, (ushort Glyph, ushort Palette)[]> _layers = new();
    private SKColor[] _palette = Array.Empty<SKColor>();
    public bool HasColrTable { get; private set; }
    public bool IsColorFont { get; private set; }

    private static readonly Dictionary<string, ColorFont> Cache = new();

    public static ColorFont For(SKTypeface face)
    {
        var key = $"{face.FamilyName}|{face.FontWeight}|{face.FontSlant}|{face.GlyphCount}";
        lock (Cache)
        {
            if (!Cache.TryGetValue(key, out var f)) Cache[key] = f = Load(face);
            return f;
        }
    }

    public (ushort Glyph, SKColor? Color)[]? Layers(ushort glyph) =>
        _layers.TryGetValue(glyph, out var l)
            ? l.Select(x => (x.Glyph, x.Palette < _palette.Length ? _palette[x.Palette] : (SKColor?)null)).ToArray()
            : null;

    private static uint Tag(string t) => (uint)(t[0] << 24 | t[1] << 16 | t[2] << 8 | t[3]);

    private static ColorFont Load(SKTypeface face)
    {
        var font = new ColorFont();
        try
        {
            font.IsColorFont = face.TryGetTableData(Tag("CBDT"), out _) || face.TryGetTableData(Tag("sbix"), out _);
            if (!face.TryGetTableData(Tag("COLR"), out var colr)) return font;
            font.IsColorFont = true;
            font.HasColrTable = true;
            if (!face.TryGetTableData(Tag("CPAL"), out var cpal)) return font;
            ushort U16(byte[] b, int o) => BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(o));
            int U32(byte[] b, int o) => (int)BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(o));

            int entries = U16(cpal, 2), records = U32(cpal, 8), first = U16(cpal, 12);
            font._palette = Enumerable.Range(0, entries).Select(i =>
            {
                int o = records + (first + i) * 4;
                return new SKColor(cpal[o + 2], cpal[o + 1], cpal[o], cpal[o + 3]); // stored BGRA
            }).ToArray();

            int count = U16(colr, 2), baseOffset = U32(colr, 4), layerOffset = U32(colr, 8);
            for (int i = 0; i < count; i++)
            {
                int o = baseOffset + i * 6;
                var glyph = U16(colr, o);
                int start = U16(colr, o + 2), n = U16(colr, o + 4);
                font._layers[glyph] = Enumerable.Range(start, n)
                    .Select(k => (U16(colr, layerOffset + k * 4), U16(colr, layerOffset + k * 4 + 2))).ToArray();
            }
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            font._layers.Clear(); // damaged table: fall back to rasterised glyphs
        }
        return font;
    }
}
