using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>Every colour of the game, for both themes. Drawing code uses these names, never a raw colour.</summary>
public sealed record Palette
{
    public required Color Sky { get; init; }
    public required Color HillFar { get; init; }
    public required Color HillNear { get; init; }
    public required Color Ground { get; init; }
    public required Color GroundTop { get; init; }
    public required Color Surface { get; init; }
    public required Color SurfaceRaised { get; init; }
    public required Color Border { get; init; }
    public required Color Text { get; init; }
    public required Color TextMuted { get; init; }
    public required Color Accent { get; init; }
    public required Color OnAccent { get; init; }
    public required Color Highlight { get; init; }
    public required Color Good { get; init; }
    public required Color Bad { get; init; }
    public required Color Steel { get; init; }

    // Characters keep the same colours in both themes, so they are recognised in any capture.
    public Color Skin { get; } = Hex(0xF2C39A);
    public Color Hair { get; } = Hex(0x6B3F2A);
    public Color Coat { get; } = Hex(0x2F7DF6);
    public Color CoatDark { get; } = Hex(0x1D4FB0);
    public Color Scarf { get; } = Hex(0xFFC629);
    public Color Boots { get; } = Hex(0x5A3A2B);
    public Color Ink { get; } = Hex(0x14192B);
    public Color White { get; } = Color.White;
    public Color Grunt { get; } = Hex(0xE4572E);
    public Color Brute { get; } = Hex(0xA8327E);
    public Color Warning { get; } = Hex(0xFFE14D);
    public Color Coin { get; } = Hex(0xF5B50A);

    /// <summary>Match-3 pieces. Each one also has its own shape, so colour is never the only difference.</summary>
    public IReadOnlyList<Color> Pieces { get; } =
        [Hex(0xF5B50A), Hex(0x2F7DF6), Hex(0xE4572E), Hex(0x1FA97A), Hex(0xA05BE0)];

    public static Palette For(ThemeName theme) => theme == ThemeName.Dark ? Dark : Light;

    private static readonly Palette Dark = new()
    {
        Sky = Hex(0x0A1020), HillFar = Hex(0x111A33), HillNear = Hex(0x172344),
        Ground = Hex(0x22315C), GroundTop = Hex(0x4C6BC4),
        Surface = Hex(0x0E1528), SurfaceRaised = Hex(0x1A2543), Border = Hex(0x2D3C68),
        Text = Hex(0xF3F6FF), TextMuted = Hex(0xA9B6D9),
        Accent = Hex(0x5AA2FF), OnAccent = Hex(0x07101F), Highlight = Hex(0xFFD23F),
        Good = Hex(0x4FD69C), Bad = Hex(0xFF8A70), Steel = Hex(0xB9C4DE),
    };

    private static readonly Palette Light = new()
    {
        Sky = Hex(0xE6F0FF), HillFar = Hex(0xD3E3FC), HillNear = Hex(0xBDD4F7),
        Ground = Hex(0x7F9BD1), GroundTop = Hex(0x3E5FA8),
        Surface = Hex(0xFFFFFF), SurfaceRaised = Hex(0xEDF2FB), Border = Hex(0xB9C6E0),
        Text = Hex(0x121A30), TextMuted = Hex(0x4A5878),
        Accent = Hex(0x1257C4), OnAccent = Hex(0xFFFFFF), Highlight = Hex(0x8A5400),
        Good = Hex(0x0B6B47), Bad = Hex(0xB3301A), Steel = Hex(0x5D6A88),
    };

    private static Color Hex(int rgb) => new((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
}
