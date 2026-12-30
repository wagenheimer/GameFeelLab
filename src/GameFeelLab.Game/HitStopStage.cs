using GameFeelLab.Core;

namespace GameFeelLab.Game;

/// <summary>
/// Demo of Hit Stop, for either room. A freeze is over in a quarter of a second, so the scene plays twice: first at normal
/// speed, to be felt, then in slow motion around each hit, to be seen.
/// </summary>
/// <param name="create">Makes a fresh copy of the scene.</param>
public sealed class HitStopStage(Func<Stage> create) : Stage
{
    private const int SlowFactor = 4;       // one step every four ticks, a quarter of the speed
    private const int SlowAfterHit = 34;    // steps after a hit that stay slow: the longest freeze and the push that follows

    private Stage _scene = create();
    private int _tick;
    private bool _replay;  // the second time, in slow motion
    private bool _stepped; // false on the ticks that slow motion skips, so their sounds are not repeated

    public override bool IsSplit => true;
    public override string? Title => _scene.Title;
    public override string? Note => _scene.Note;
    public override bool Finished => _replay && _scene.Finished;
    public override ImpactClock LastImpact(bool sideWithTechniques) => _scene.LastImpact(sideWithTechniques);

    private bool InSlowMotion => _replay && Math.Min(_scene.LastImpact(true).Age, _scene.LastImpact(false).Age) < SlowAfterHit;

    public override void Step(StageInput input, Palette colors)
    {
        _tick++;
        _stepped = !InSlowMotion || _tick % SlowFactor == 0;
        if (!_stepped) return;
        if (_scene.Finished && !_replay) (_scene, _replay) = (create(), true);
        _scene.Step(input, colors);
    }

    public override void PlaySounds(ISoundOutput output, bool sideWithTechniques)
    {
        if (_stepped) _scene.PlaySounds(output, sideWithTechniques);
    }

    public override void Draw(Canvas canvas, Area area, Look look, Cell? cursor)
    {
        _scene.Draw(canvas, area, look, null);
        var c = look.Colors;
        var text = Texts.Get(_replay ? "slow" : "speed.normal", look.Language);
        canvas.Begin();
        var width = canvas.Measure(text, 20f, heavy: true).X + 36f;
        var pill = new Area(area.Centre.X - width / 2f, area.Bottom - 42f, width, 36f);
        canvas.Panel(pill, 12f, c.Surface, _replay ? c.Accent : c.Border);
        canvas.Text(text, pill.Centre.X, pill.Y + 5f, 20f, _replay ? c.Accent : c.Text, heavy: true, align: 0.5f);
        canvas.End();
    }
}
