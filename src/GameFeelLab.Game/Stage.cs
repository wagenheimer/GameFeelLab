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

    /// <summary>When a stage chooses by itself which side is heard, this says which one.</summary>
    public virtual bool? SideHeard => null;

    /// <summary>The last hit on one side, for the display of the sound layers.</summary>
    public abstract ImpactClock LastImpact(bool sideWithTechniques);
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

    /// <param name="notesFreeze">Writes over each hit how long the game froze.</param>
    protected ActionStage(World with, World? without, bool notesFreeze = false)
    {
        (With, Without) = (with, without);
        _withView.NotesFreeze = _withoutView.NotesFreeze = notesFreeze;
    }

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

    public override ImpactClock LastImpact(bool sideWithTechniques) =>
        (sideWithTechniques || Without is null ? _withView : _withoutView).LastImpact;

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
public sealed class DemoStage(Demo demo) : ActionStage(demo.On, demo.Off, demo.Technique == Technique.HitStop)
{
    public override string Title => Texts.Name(demo.Technique);
    public override string Note => demo.SameInput ? "same.input" : "same.situation";
    public override bool Finished => demo.Finished;
    protected override void Advance(StageInput input) => demo.Step();
}

/// <summary>Match-3 room. Split screen puts the boards side by side.</summary>
public sealed class MatchStage : Stage
{
    private const int OverviewTicks = 720; // 12 seconds

    private readonly MatchView _withView, _withoutView;
    private readonly MatchBoard _with;
    private readonly MatchBoard? _without;
    private readonly MatchDemo? _demo;             // one technique
    private readonly MatchBot? _withBot, _withoutBot; // all of them together
    private int _tick;

    private MatchStage(MatchBoard with, MatchBoard? without)
    {
        (_with, _without) = (with, without);
        (_withView, _withoutView) = (new MatchView { ShowsWait = IsSplit }, new MatchView { ShowsWait = IsSplit });
    }

    public MatchStage(TechniqueSet techniques, bool split, int seed)
        : this(new MatchBoard(techniques, seed), split ? new MatchBoard(TechniqueSet.None, seed) : null) { }

    /// <summary>Everything on against everything off, each board played by the same impatient bot.</summary>
    public MatchStage(int overviewSeed) : this(MatchBoard.Used, true, overviewSeed) => (_withBot, _withoutBot) = (new MatchBot(), new MatchBot());

    public MatchStage(MatchDemo demo) : this(demo.On, demo.Off) => _demo = demo;

    public override bool IsSplit => _without is not null;
    public override string? Title => _demo is not null ? Texts.Name(_demo.Technique) : _withBot is not null ? "match.title" : null;
    public override string? Note => _demo is not null || _withBot is not null ? "same.situation" : null;
    public override bool Finished => _demo?.Finished ?? (_withBot is not null && _tick >= OverviewTicks);

    public override void Step(StageInput input, Palette colors)
    {
        _tick++;
        if (_demo is not null) _demo.Step();
        else
        {
            _with.Step(_withBot is null ? input.Pick : _withBot.Decide(_with), input.Restart);
            _without?.Step(_withoutBot is null ? input.Pick : _withoutBot.Decide(_without), input.Restart);
        }
        _withView.Observe(_with, colors);
        if (_without is not null) _withoutView.Observe(_without, colors);
    }

    public override void SetTechniques(TechniqueSet techniques) => _with.Techniques = techniques;

    public override ImpactClock LastImpact(bool sideWithTechniques) =>
        (sideWithTechniques || _without is null ? _withView : _withoutView).LastImpact;

    public override Cell? CellAt(Microsoft.Xna.Framework.Vector2 point) =>
        _withView.CellAt(point) ?? (_without is null ? null : _withoutView.CellAt(point));

    public override void Draw(Canvas canvas, Area area, Look look, Cell? cursor)
    {
        if (_without is null) { _withView.Draw(canvas, area, _with, look, cursor); return; }
        var half = (area.W - Gap) / 2f;
        Area left = area with { W = half }, right = new(area.X + half + Gap, area.Y, half, area.H);
        _withoutView.Draw(canvas, left, _without, look, cursor);
        _withView.Draw(canvas, right, _with, look, cursor);
        canvas.Begin();
        canvas.Fill(left.Right, area.Y, Gap, area.H, look.Colors.Surface);
        DrawLabel(canvas, left, look, false, atTop: true);
        DrawLabel(canvas, right, look, true, atTop: true);
        canvas.End();
    }

    public override void PlaySounds(ISoundOutput output, bool sideWithTechniques) =>
        SoundCues.Play(sideWithTechniques || _without is null ? _with : _without, output);
}

/// <summary>
/// Demo of Layered Impact Sound, for either room. Two sounds cannot be compared at the same time, so it goes in turns:
/// first each layer alone and then together, then the scene heard without the technique, then the same scene with it.
/// </summary>
/// <param name="create">Makes a fresh copy of the scene.</param>
public sealed class LayeredSoundStage(Func<Stage> create) : Stage
{
    private const int LightTicks = 26; // how long a light stays on in the sound test

    private Stage _scene = create();
    private int _tick;
    private bool _secondTurn;

    private bool InAudition => _tick < Audition.End;

    public override bool IsSplit => true;
    public override string? Title => _scene.Title;
    public override string? Note => _scene.Note;
    public override bool Finished => _secondTurn && _scene.Finished;
    public override bool? SideHeard => InAudition || _secondTurn;
    public override ImpactClock LastImpact(bool sideWithTechniques) => _scene.LastImpact(sideWithTechniques);

    public override void Step(StageInput input, Palette colors)
    {
        _tick++;
        if (InAudition) return;
        if (_scene.Finished && !_secondTurn) (_scene, _secondTurn) = (create(), true);
        _scene.Step(input, colors);
    }

    public override void PlaySounds(ISoundOutput output, bool sideWithTechniques)
    {
        if (InAudition) SoundCues.PlayAudition(_tick, output);
        else _scene.PlaySounds(output, sideWithTechniques);
    }

    public override void Draw(Canvas canvas, Area area, Look look, Cell? cursor)
    {
        _scene.Draw(canvas, area, look, null);
        canvas.Begin();
        if (InAudition) DrawAudition(canvas, area, look); else DrawTurn(canvas, area, look);
        canvas.End();
    }

    private void DrawAudition(Canvas canvas, Area area, Look look)
    {
        const float scale = 2f;
        var c = look.Colors;
        var card = new Area(area.Centre.X - 380f, area.Centre.Y - 85f, 760f, 170f);
        canvas.Fill(area, c.Surface * 0.6f); // the scene waits behind
        canvas.Panel(card, 18f, c.Surface, c.Border);
        canvas.Text(Texts.Get("audition", look.Language), card.Centre.X, card.Y + 20f, 24f, c.Text, heavy: true, align: 0.5f);

        bool On(int start) => _tick >= start && _tick < start + LightTicks;
        var all = On(Audition.Together) || On(Audition.Again);
        LayerMeter.Draw(canvas, card.Centre.X - LayerMeter.Width, card.Y + 80f, scale, look,
            [all || On(Audition.Click), all || On(Audition.Thump), all || On(Audition.Debris)]);
    }

    private void DrawTurn(Canvas canvas, Area area, Look look)
    {
        var c = look.Colors;
        var text = $"{Texts.Get("listening", look.Language)} {Texts.Get(_secondTurn ? "with" : "without", look.Language)}";
        var words = canvas.Measure(text, 22f, heavy: true).X;
        var bar = new Area(area.Centre.X - (words + LayerMeter.Width + 56f) / 2f, area.Bottom - 43f, words + LayerMeter.Width + 56f, 40f);
        canvas.Panel(bar, 14f, c.Surface, _secondTurn ? c.Accent : c.TextMuted);
        canvas.Text(text, bar.X + 18f, bar.Y + 6f, 22f, _secondTurn ? c.Accent : c.Text, heavy: true);
        LayerMeter.Draw(canvas, bar.Right - LayerMeter.Width - 12f, bar.Y + 6f, 1f, look, _scene.LastImpact(_secondTurn), _secondTurn);
    }
}
