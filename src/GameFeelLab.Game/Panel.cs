using GameFeelLab.Core;
using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

public enum CommandKind
{
    None, Toggle, Demo, StopDemo, Room, Split, Slow, Boxes, Mute, Hear, Theme, Language, AllOnOff, Restart,
}

public readonly record struct Command(CommandKind Kind, Technique Technique = default);

/// <summary>Everything the panel needs to show. It changes nothing itself: it only returns the command clicked.</summary>
public sealed record PanelState(
    TechniqueSet Techniques, Room Room, bool Split, bool Slow, bool Boxes, bool Muted, bool HearsWith, bool PicksSide, bool InDemo,
    ThemeName Theme, Technique Focus, Tuning Tuning)
{
    /// <summary>The techniques that exist in a room. The panel, the keys and "Turn all on" use only these.</summary>
    public static TechniqueSet Available(Room room) => room == Room.Match ? MatchBoard.Used : TechniqueSet.All;
}

/// <summary>Top bar, list of techniques on the left and explanation at the bottom.</summary>
public sealed class Panel
{
    private const float BarHeight = 50f, ListWidth = 300f, NoteHeight = 76f;
    private const float RowHeight = 38f, GroupHeight = 25f;
    private const int TechniquesPerGroup = 3;

    /// <summary>What is left for the game itself.</summary>
    public static readonly Area Stage = new(ListWidth, BarHeight, Canvas.Width - ListWidth, Canvas.Height - BarHeight - NoteHeight);

    private readonly List<(Area Area, Command Command)> _buttons = [];

    public Command CommandAt(Vector2 point)
    {
        // Later buttons are drawn on top, so they win.
        for (var i = _buttons.Count - 1; i >= 0; i--)
            if (_buttons[i].Area.Contains(point)) return _buttons[i].Command;
        return default;
    }

    public void Draw(Canvas canvas, Look look, PanelState state, Vector2 mouse)
    {
        _buttons.Clear();
        canvas.Begin();
        DrawBar(canvas, look, state, mouse);
        DrawList(canvas, look, state, mouse);
        DrawNote(canvas, look, state);
        canvas.End();
    }

    private void DrawBar(Canvas canvas, Look look, PanelState state, Vector2 mouse)
    {
        var c = look.Colors;
        canvas.Fill(0f, 0f, Canvas.Width, BarHeight, c.Surface);
        canvas.Text("Game Feel Lab", 16f, 11f, 22f, c.Text, heavy: true);

        var x = Canvas.Width - 10f;
        void Button(string key, CommandKind kind, bool on = false)
        {
            var text = Texts.Get(key, look.Language);
            var width = canvas.Measure(text, 13.5f).X + 20f;
            x -= width;
            DrawButton(canvas, new Area(x, 10f, width, 30f), text, c, new Command(kind), on, mouse);
            x -= 6f;
        }

        // From right to left.
        Button("language", CommandKind.Language);
        Button($"theme.{state.Theme}", CommandKind.Theme);
        Button(state.Muted ? "sound.off" : "sound.on", CommandKind.Mute);
        if (state.PicksSide) Button(state.HearsWith ? "hear.on" : "hear.off", CommandKind.Hear);
        if (state.Room == Room.Action) Button("boxes", CommandKind.Boxes, state.Boxes);
        Button("slow", CommandKind.Slow, state.Slow);
        if (!state.InDemo) Button("split", CommandKind.Split, state.Split);
        Button($"room.{state.Room}", CommandKind.Room);
    }

    private void DrawButton(Canvas canvas, Area area, string text, Palette c, Command command, bool on, Vector2 mouse)
    {
        var over = area.Contains(mouse);
        canvas.Panel(area, 8f, on ? c.Accent : over ? c.Border : c.SurfaceRaised, on ? c.Accent : over ? c.Accent : c.Border);
        canvas.Text(text, area.Centre.X, area.Centre.Y - 9f, 13.5f, on ? c.OnAccent : c.Text, align: 0.5f);
        _buttons.Add((area, command));
    }

    private void DrawList(Canvas canvas, Look look, PanelState state, Vector2 mouse)
    {
        var c = look.Colors;
        canvas.Fill(0f, BarHeight, ListWidth, Canvas.Height - BarHeight, c.Surface);
        var y = BarHeight + 2f;
        var available = PanelState.Available(state.Room);
        var group = -1; // a title is only written before the first row of its group, so an empty group has none
        foreach (var technique in Enum.GetValues<Technique>())
        {
            if (!available.Has(technique)) continue;
            if ((int)technique / TechniquesPerGroup != group)
            {
                group = (int)technique / TechniquesPerGroup;
                canvas.Text(Texts.Get($"group.{group}", look.Language), 14f, y + 5f, 13f, c.TextMuted);
                y += GroupHeight;
            }
            DrawRow(canvas, look, state, technique, new Area(8f, y, ListWidth - 16f, RowHeight - 3f), mouse);
            y += RowHeight;
        }

        y += 8f;
        var allOn = state.Techniques.HasAll(available);
        DrawButton(canvas, new Area(14f, y, 130f, 34f), Texts.Get(allOn ? "all.off" : "all.on", look.Language), c,
            new Command(CommandKind.AllOnOff), false, mouse);
        if (state.InDemo)
            DrawButton(canvas, new Area(152f, y, 134f, 34f), Texts.Get("demo.stop", look.Language), c,
                new Command(CommandKind.StopDemo), true, mouse);
    }

    private void DrawRow(Canvas canvas, Look look, PanelState state, Technique technique, Area row, Vector2 mouse)
    {
        var c = look.Colors;
        var on = state.Techniques.Has(technique);
        if (row.Contains(mouse) || state.Focus == technique) canvas.Round(row, 8f, c.SurfaceRaised);

        var pill = new Area(row.X + 8f, row.Centre.Y - 9f, 32f, 18f);
        canvas.Round(pill, 9f, on ? c.Accent : c.Border);
        canvas.Disc(on ? pill.Right - 9f : pill.X + 9f, pill.Centre.Y, 6.5f, on ? c.OnAccent : c.TextMuted);

        canvas.Text(Texts.Name(technique), row.X + 48f, row.Centre.Y - 10f, 15f, c.Text);
        canvas.Text($"F{(int)technique + 1}", row.Right - 66f, row.Centre.Y - 8f, 12f, c.TextMuted, align: 0.5f);
        _buttons.Add((row, new Command(CommandKind.Toggle, technique)));
        DrawButton(canvas, new Area(row.Right - 50f, row.Y + 5f, 46f, row.H - 10f), Texts.Get("demo", look.Language), c,
            new Command(CommandKind.Demo, technique), false, mouse);
    }

    private static void DrawNote(Canvas canvas, Look look, PanelState state)
    {
        var c = look.Colors;
        var area = new Area(ListWidth, Canvas.Height - NoteHeight, Canvas.Width - ListWidth, NoteHeight);
        canvas.Fill(area, c.Surface);
        var name = Texts.Name(state.Focus);
        var value = Texts.Value(state.Focus, state.Room, state.Tuning);
        canvas.Text(name, area.X + 16f, area.Y + 8f, 17f, c.Highlight, heavy: true);
        if (value.Length > 0) canvas.Text(value, area.X + 28f + canvas.Measure(name, 17f, heavy: true).X, area.Y + 9f, 15f, c.TextMuted);

        canvas.Text(Texts.Explain(state.Focus, state.Room, look.Language), area.X + 16f, area.Y + 30f, 15f, c.Text);
        canvas.Text(Texts.Get($"controls.{state.Room}", look.Language), area.X + 16f, area.Y + 52f, 13f, c.TextMuted);
    }
}
