using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>How long ago the last hit was and whether it was a big one.</summary>
public readonly record struct ImpactClock(int Age, bool Heavy)
{
    public static readonly ImpactClock Never = new(int.MaxValue / 2, false);
    public ImpactClock Next() => this with { Age = Age + 1 };
}

/// <summary>A key that goes down when it is pressed.</summary>
public static class KeyCap
{
    private const float Travel = 3f; // how deep the key goes

    public static void Draw(Canvas canvas, Area area, string text, bool down, Palette c)
    {
        canvas.Round(area with { Y = area.Y + Travel }, 7f, down ? c.Accent : c.Border);
        var top = down ? area with { Y = area.Y + Travel } : area;
        canvas.Panel(top, 7f, down ? c.Accent : c.SurfaceRaised, down ? c.Accent : c.Border);
        canvas.Text(text, top.Centre.X, top.Centre.Y - 10f, 15f, down ? c.OnAccent : c.TextMuted, heavy: true, align: 0.5f);
    }
}

/// <summary>Three lights, one per layer of the impact sound, lit while that layer is heard.</summary>
public static class LayerMeter
{
    /// <summary>When each layer starts and stops being heard after a hit, in ticks. Measured on the clips.</summary>
    private static readonly (string Key, int From, int To)[] Layers =
        [("layer.click", 0, 7), ("layer.thump", 1, 18), ("layer.debris", 4, 36)];

    public const float Width = 330f;

    /// <param name="layered">Without the technique only the click exists.</param>
    public static void Draw(Canvas canvas, float x, float y, float scale, Look look, ImpactClock hit, bool layered)
    {
        Span<bool> lit = stackalloc bool[Layers.Length];
        for (var i = 0; i < Layers.Length; i++)
        {
            var exists = i == 0 || layered && (i == 1 || hit.Heavy);
            lit[i] = exists && hit.Age >= Layers[i].From && hit.Age <= Layers[i].To;
        }
        Draw(canvas, x, y, scale, look, lit);
    }

    public static void Draw(Canvas canvas, float x, float y, float scale, Look look, ReadOnlySpan<bool> lit)
    {
        var c = look.Colors;
        var width = Width / Layers.Length * scale;
        for (var i = 0; i < Layers.Length; i++)
        {
            var light = new Area(x + i * width, y, width - 6f * scale, 28f * scale);
            canvas.Panel(light, 7f * scale, lit[i] ? c.Highlight : c.SurfaceRaised, lit[i] ? c.Highlight : c.Border);
            canvas.Text(Texts.Get(Layers[i].Key, look.Language), light.Centre.X, light.Centre.Y - 10f * scale, 15f * scale,
                lit[i] ? c.Surface : c.TextMuted, heavy: true, align: 0.5f);
        }
    }
}
