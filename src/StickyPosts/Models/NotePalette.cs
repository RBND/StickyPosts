using System.Windows.Media;

namespace StickyPosts.Models;

public sealed record PaperColor(
    string Key,
    string DisplayName,
    Color Body,
    Color Strip,
    Color FoldHighlight,
    Color FoldShadow);

public static class NotePalette
{
    public static readonly Color InkColor = Color.FromRgb(0x24, 0x24, 0x24);

    public static IReadOnlyList<PaperColor> All { get; } =
    [
        Create("yellow", "Yellow",     0xFF, 0xF6, 0xA1, 0xEF, 0xE3, 0x7D),
        Create("mint",   "Mint",       0xD5, 0xF5, 0xD8, 0xBC, 0xE6, 0xBF),
        Create("blue",   "Sky Blue",   0xD1, 0xEC, 0xFF, 0xB5, 0xD9, 0xF5),
        Create("pink",   "Blush Pink", 0xFF, 0xD9, 0xE6, 0xF2, 0xBF, 0xCE),
        Create("peach",  "Warm Peach", 0xFF, 0xE4, 0xC4, 0xF2, 0xCE, 0xAA),
    ];

    private static readonly Dictionary<string, PaperColor> ByKey =
        All.ToDictionary(c => c.Key, StringComparer.OrdinalIgnoreCase);

    public static PaperColor Default => All[0];

    public static PaperColor Get(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return Default;
        }

        return ByKey.TryGetValue(key.Trim(), out var color) ? color : Default;
    }

    private static PaperColor Create(
        string key,
        string displayName,
        byte br, byte bg, byte bb,
        byte sr, byte sg, byte sb)
    {
        var body = Color.FromRgb(br, bg, bb);
        var strip = Color.FromRgb(sr, sg, sb);
        var foldHighlight = Lighten(body, 0.08);
        var foldShadow = Darken(strip, 0.10);
        return new PaperColor(key, displayName, body, strip, foldHighlight, foldShadow);
    }

    private static Color Lighten(Color color, double amount) => Color.FromRgb(
        (byte)Math.Clamp(Math.Round(color.R + (255 - color.R) * amount), 0, 255),
        (byte)Math.Clamp(Math.Round(color.G + (255 - color.G) * amount), 0, 255),
        (byte)Math.Clamp(Math.Round(color.B + (255 - color.B) * amount), 0, 255));

    private static Color Darken(Color color, double amount) => Color.FromRgb(
        (byte)Math.Clamp(Math.Round(color.R * (1.0 - amount)), 0, 255),
        (byte)Math.Clamp(Math.Round(color.G * (1.0 - amount)), 0, 255),
        (byte)Math.Clamp(Math.Round(color.B * (1.0 - amount)), 0, 255));
}
