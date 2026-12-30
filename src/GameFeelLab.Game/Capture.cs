using Microsoft.Xna.Framework.Graphics;

namespace GameFeelLab.Game;

/// <summary>
/// Renders a demo to files, frame by frame. Nothing depends on the speed of the computer, so the images are
/// always 60 ticks per second and the sound matches them exactly.
/// </summary>
public static class Capture
{
    private const float HeaderHeight = 64f;

    public static void Run(GraphicsDevice device, Canvas canvas, Stage stage, Look look, Options options, string folder)
    {
        Directory.CreateDirectory(folder);
        using var target = new RenderTarget2D(device, options.Width, options.Height);
        Recorder with = new(), without = new();

        for (var tick = 0; !stage.Finished; tick++)
        {
            stage.Step(default, look.Colors);
            // The layered sound demo says on screen which side is being heard, so both files follow it.
            stage.PlaySounds(with, stage.SideHeard ?? true);
            stage.PlaySounds(without, stage.SideHeard ?? false);
            with.Advance();
            without.Advance();
            if (tick % options.Every != 0) continue;

            device.SetRenderTarget(target);
            device.Clear(look.Colors.Surface);
            canvas.Resize(options.Width, options.Height);
            DrawFrame(canvas, stage, look);
            device.SetRenderTarget(null);
            using var file = File.Create(Path.Combine(folder, $"frame_{tick / options.Every:00000}.png"));
            target.SaveAsPng(file, options.Width, options.Height);
        }

        with.Save(Path.Combine(folder, "with.wav"));
        without.Save(Path.Combine(folder, "without.wav"));
    }

    private static void DrawFrame(Canvas canvas, Stage stage, Look look)
    {
        var c = look.Colors;
        stage.Draw(canvas, new Area(0f, HeaderHeight, Canvas.Width, Canvas.Height - HeaderHeight), look, null);
        canvas.Begin();
        if (stage.Title is { } title)
            canvas.Text(title == "match.title" ? Texts.Get(title, look.Language) : title, 24f, 12f, 32f, c.Highlight, heavy: true);
        if (stage.Note is { } note)
            canvas.Text(Texts.Get(note, look.Language), Canvas.Width - 24f, 21f, 18f, c.TextMuted, align: 1f);
        canvas.End();
    }
}
