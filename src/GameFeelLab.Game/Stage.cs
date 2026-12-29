using GameFeelLab.Core;

namespace GameFeelLab.Game;

/// <summary>What the player asked for since the last simulation tick.</summary>
public readonly record struct StageInput(InputFrame Action, Cell? Pick, bool Restart);

/// <summary>What is being played: one or two rooms advancing together.</summary>
public abstract class Stage
{
    /// <summary>True when there is a side without the techniques to compare with.</summary>
    public abstract bool IsSplit { get; }
    public virtual string? Title => null;
    public virtual string? Note => null;
    public virtual bool Finished => false;

    public abstract void Step(StageInput input, Palette colors);
    public abstract void Draw(Canvas canvas, Area area, Look look, Cell? cursor);
    public abstract void PlaySounds(ISoundOutput output, bool sideWithTechniques);
    public virtual void SetTechniques(TechniqueSet techniques) { }
    public virtual Cell? CellAt(Microsoft.Xna.Framework.Vector2 point) => null;

    protected const float Gap = 6f;

    protected static void DrawLabel(Canvas canvas, Area area, Look look, bool with, bool atTop = false)
    {
        var c = look.Colors;
        var text = Texts.Get(with ? "with" : "without", look.Language);
        var width = canvas.Measure(text, 18f, heavy: true).X + 28f;
        var tag = new Area(area.X + 14f, atTop ? area.Y + 22f : area.Bottom - 46f, width, 32f);
        canvas.Round(tag, 8f, with ? c.Accent : c.Surface);
        canvas.Text(text, tag.Centre.X, tag.Y + 5f, 18f, with ? c.OnAccent : c.Text, heavy: true, align: 0.5f);
    }
}

/// <summary>Action room. Split screen stacks the sides, because the level is wide.</summary>
public class ActionStage : Stage
{
    private readonly ActionView _withView = new(), _withoutView = new();

    protected ActionStage(World with, World? without) => (With, Without) = (with, without);

    public static ActionStage Create(TechniqueSet techniques, bool split) => new(
        new World(LevelBuilder.Build(techniques), techniques),
        split ? new World(LevelBuilder.Build(TechniqueSet.None), TechniqueSet.None) : null);

    protected World With { get; }
    protected World? Without { get; }
    public override bool IsSplit => Without is not null;

    protected virtual void Advance(StageInput input)
    {
        With.Step(input.Action);
        Without?.Step(input.Action);
    }

    public override void Step(StageInput input, Palette colors)
    {
        Advance(input);
        _withView.Observe(With, colors);
        if (Without is not null) _withoutView.Observe(Without, colors);
    }

    public override void SetTechniques(TechniqueSet techniques) => With.SetTechniques(techniques);

    public override void Draw(Canvas canvas, Area area, Look look, Cell? cursor)
    {
        if (Without is null) { _withView.Draw(canvas, area, With, look); return; }
        var half = (area.H - Gap) / 2f;
        Area top = area with { H = half }, bottom = new(area.X, area.Y + half + Gap, area.W, half);
        _withoutView.Draw(canvas, top, Without, look);
        _withView.Draw(canvas, bottom, With, look);
        canvas.Begin();
        canvas.Fill(area.X, top.Bottom, area.W, Gap, look.Colors.Surface);
        DrawLabel(canvas, top, look, false);
        DrawLabel(canvas, bottom, look, true);
        canvas.End();
    }

    public override void PlaySounds(ISoundOutput output, bool sideWithTechniques) =>
        SoundCues.Play(sideWithTechniques || Without is null ? With : Without, output);
}

/// <summary>Plays one of the prepared demos, which bring their own input.</summary>
public sealed class DemoStage(Demo demo) : ActionStage(demo.On, demo.Off)
{
    public override string Title => Texts.Name(demo.Technique);
    public override string Note => demo.SameInput ? "same.input" : "same.situation";
    public override bool Finished => demo.Finished;
    protected override void Advance(StageInput input) => demo.Step();
}

/// <summary>Match-3 room. Split screen puts the boards side by side.</summary>
public sealed class MatchStage : Stage
{
    private const int DemoTicks = 720; // 12 seconds

    private readonly MatchView _withView = new(), _withoutView = new();
    private readonly MatchBoard _with;
    private readonly MatchBoard? _without;
    private readonly MatchBot? _withBot, _withoutBot;
    private int _tick;

    public MatchStage(TechniqueSet techniques, bool split, int seed, bool demo = false)
    {
        _with = new MatchBoard(techniques, seed);
        if (split || demo) _without = new MatchBoard(TechniqueSet.None, seed);
        if (demo) (_withBot, _withoutBot) = (new MatchBot(), new MatchBot());
    }

    public override bool IsSplit => _without is not null;
    public override string? Title => _withBot is null ? null : "match.title";
    public override string? Note => _withBot is null ? null : "same.situation";
    public override bool Finished => _withBot is not null && _tick >= DemoTicks;

    public override void Step(StageInput input, Palette colors)
    {
        _tick++;
        _with.Step(_withBot is null ? input.Pick : _withBot.Decide(_with), input.Restart);
        _withView.Observe(_with, colors);
        if (_without is null) return;
        _without.Step(_withoutBot is null ? input.Pick : _withoutBot.Decide(_without), input.Restart);
        _withoutView.Observe(_without, colors);
    }

    public override void SetTechniques(TechniqueSet techniques) => _with.Techniques = techniques;

    public override Cell? CellAt(Microsoft.Xna.Framework.Vector2 point) =>
        _withView.CellAt(point) ?? (_without is null ? null : _withoutView.CellAt(point));

    public override void Draw(Canvas canvas, Area area, Look look, Cell? cursor)
    {
        if (_without is null)
        {
            _withView.Draw(canvas, area, _with, look, cursor);
            DrawQueued(canvas, area, look);
            return;
        }
        var half = (area.W - Gap) / 2f;
        Area left = area with { W = half }, right = new(area.X + half + Gap, area.Y, half, area.H);
        _withoutView.Draw(canvas, left, _without, look, cursor);
        _withView.Draw(canvas, right, _with, look, cursor);
        DrawQueued(canvas, right, look);
        canvas.Begin();
        canvas.Fill(left.Right, area.Y, Gap, area.H, look.Colors.Surface);
        DrawLabel(canvas, left, look, false, atTop: true);
        DrawLabel(canvas, right, look, true, atTop: true);
        canvas.End();
    }

    private void DrawQueued(Canvas canvas, Area area, Look look)
    {
        if (!_with.HasBufferedMove) return;
        canvas.Begin();
        canvas.Text(Texts.Get("queued", look.Language), area.Centre.X, area.Bottom - 20f, 14f, look.Colors.Accent, align: 0.5f);
        canvas.End();
    }

    public override void PlaySounds(ISoundOutput output, bool sideWithTechniques) =>
        SoundCues.Play(sideWithTechniques || _without is null ? _with : _without, output);
}
