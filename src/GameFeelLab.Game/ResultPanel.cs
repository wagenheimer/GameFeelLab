using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>End-of-run message, used by both rooms.</summary>
public static class ResultPanel
{
    public static void Draw(Canvas canvas, Area area, Look look, string title, Color titleColor,
        string? detail = null, float? progress = null, float previousBest = 0f, string? hint = null)
    {
        var c = look.Colors;
        var height = 74f + (detail is null ? 0f : 28f) + (progress is null ? 0f : 34f) + (hint is null ? 0f : 28f);
        var panel = new Area(area.Centre.X - 190f, area.Centre.Y - height / 2f, 380f, height);
        canvas.Panel(panel, 14f, c.Surface, c.Border);

        var y = panel.Y + 16f;
        canvas.Text(title, panel.Centre.X, y, 30f, titleColor, heavy: true, align: 0.5f);
        y += 44f;
        if (detail is not null)
        {
            canvas.Text(detail, panel.Centre.X, y, 18f, c.Text, align: 0.5f);
            y += 30f;
        }
        if (progress is { } value)
        {
            var bar = new Area(panel.X + 30f, y, panel.W - 60f, 14f);
            canvas.Round(bar, 7f, c.Border);
            canvas.Round(bar with { W = Math.Max(14f, bar.W * value) }, 7f, c.Highlight);
            if (previousBest > 0f) // the line to beat
                canvas.Fill(bar.X + bar.W * previousBest - 1.5f, bar.Y - 5f, 3f, 24f, c.Text);
            y += 30f;
        }
        if (hint is not null) canvas.Text(hint, panel.Centre.X, y, 15f, c.TextMuted, align: 0.5f);
    }

    /// <param name="amount">0 is clear, 1 is fully covered.</param>
    public static void DrawLoading(Canvas canvas, Area area, Look look, float amount)
    {
        canvas.Fill(area, look.Colors.Surface * Math.Clamp(amount, 0f, 1f));
        if (amount >= 1f)
            canvas.Text(Texts.Get("loading", look.Language), area.Centre.X, area.Centre.Y - 12f, 20f, look.Colors.TextMuted, align: 0.5f);
    }
}
