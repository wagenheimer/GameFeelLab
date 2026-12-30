using GameFeelLab.Core;
using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>Look settings shared by both rooms.</summary>
public readonly record struct Look(Palette Colors, Language Language, bool Boxes);

/// <summary>Draws one action world: camera, scenery, hazards and score. Characters are in CharacterArt.cs.</summary>
public sealed class ActionView
{
    private const float FloorMargin = 48f;    // world pixels shown below the floor
    private const float JumpRoom = 116f;      // shown above the floor: a full jump plus the player
    private const float PastTheEnd = 900f;    // the last floor is drawn this much longer, to fill the screen
    private const float CameraLead = 0.38f;   // the player stays this far from the left edge

    private readonly Particles _particles = new();
    private readonly CharacterArt _art = new();
    private float _cameraX = float.NaN; // unset until the first drawing says how wide the view is
    private float _width;
    private (Vector2 At, string Text, int Age)? _popup;
    private readonly List<(Vector2 At, int Clock, bool Heavy)> _impacts = [];
    private float _shake; // how far the camera is thrown, in world pixels

    // Camera shake after a hit, a finishing blow and being hurt, in world pixels. Each tick keeps this much of it.
    private const float HitShake = 2.4f, KillShake = 5f, HurtShake = 4f, ShakeKept = 0.84f;
    // Hit Stop: while the game is frozen the camera closes in on the contact and the scenery fades, then both let go.
    private const float HitZoom = 0.10f, KillZoom = 0.20f; // how much closer, as a share of the normal size
    private const float FreezeVeil = 0.34f;  // how much of the scenery is covered
    private const float HoldKept = 0.62f;    // share of the effect left on each tick after the freeze
    private const int FreezeNoteTicks = 55;  // how long the note over a hit stays
    private float _hold;                     // 1 while frozen, then falls to 0
    private (Vector2 At, bool Heavy, int Frozen, int Age)? _held; // the last hit and how many ticks it froze

    private const int ImpactTicks = 8;       // life of the star at the point of contact
    private const int PressMarkTicks = 85;   // how long the result of a jump press stays on screen

    /// <summary>The last hit, for the display of the sound layers.</summary>
    public ImpactClock LastImpact { get; private set; } = ImpactClock.Never;

    /// <summary>Writes over each hit how long the game froze. For the demo of Hit Stop.</summary>
    public bool NotesFreeze { get; set; }

    /// <summary>Call after each simulation tick.</summary>
    public void Observe(World world, Palette colors)
    {
        // A freeze stops the drawing too: the camera waits, and the shake is kept for the moment the game lets go.
        var frozen = world.FreezeLeft > 0;
        if (!frozen) { _particles.Step(); _art.Step(world); _shake *= ShakeKept; }
        _hold = frozen ? 1f : _hold * HoldKept;
        if (_held is { } held) _held = held with { Age = held.Age + 1 };
        LastImpact = LastImpact.Next();
        _impacts.RemoveAll(i => world.Clock - i.Clock > ImpactTicks);
        if (!frozen) MoveCamera(world); // per tick, not per drawing, so slow motion and skipped frames look the same
        if (_popup is { } popup) _popup = popup.Age > 40 ? null : popup with { Age = popup.Age + 1 };

        foreach (var e in world.Events)
        {
            var at = ToXna(e.Position);
            switch (e.Kind)
            {
                case SimEventKind.Hit:
                    Impact(world, at, false);
                    _particles.Burst(at, colors.Warning, 9, 5f, 2.6f, 18, streak: true);
                    break;
                case SimEventKind.Kill:
                    Impact(world, at, true);
                    _particles.Burst(at, colors.Warning, 16, 7.5f, 3.4f, 24, streak: true);
                    _particles.Burst(at, colors.Grunt, 14, 3.8f, 3.4f, 34);
                    break;
                case SimEventKind.Coin: _particles.Burst(at, colors.Coin, 6, 1.6f, 1.7f, 20); break;
                case SimEventKind.Land when e.Value > 200: _particles.Burst(at, colors.GroundTop, 5, 1.2f, 2f, 16); break;
                case SimEventKind.Hurt or SimEventKind.Death: _particles.Burst(at - new Vector2(0f, 16f), colors.Scarf, 12, 2.8f, 2.4f); _shake = HurtShake; break;
                case SimEventKind.ComboUp: _popup = (at - new Vector2(0f, 64f), $"x{e.Value}", 0); break;
                case SimEventKind.Respawn: _particles.Clear(); _impacts.Clear(); _held = null; _cameraX = float.NaN; break;
            }
        }
    }

    private void Impact(World world, Vector2 at, bool heavy)
    {
        _impacts.Add((at, world.Clock, heavy));
        _shake = Math.Max(_shake, heavy ? KillShake : HitShake);
        LastImpact = new ImpactClock(0, heavy);
        _held = (at, heavy, world.FreezeLeft, 0);
        if (world.FreezeLeft > 0) _hold = 1f;
    }

    public void Draw(Canvas canvas, Area area, World world, Look look)
    {
        var c = look.Colors;
        var top = VisibleTop(world.Level);
        var zoom = area.H / (top + FloorMargin);
        var width = area.W / zoom;
        _width = width;
        if (float.IsNaN(_cameraX)) _cameraX = CameraTarget(world);
        // The direction comes from the tick, so the same run always shakes the same way. The score does not move.
        var shake = new Vector2(MathF.Cos(world.Tick * 2.4f), MathF.Sin(world.Tick * 3.1f)) * (world.FreezeLeft > 0 ? 0f : _shake);
        var camera = new Vector2(_cameraX, -top) + shake;
        if (_held is { } hit && _hold > 0.01f)
        {
            // Closes in on the point of contact, which stays where it is on the screen.
            var closer = 1f + (hit.Heavy ? KillZoom : HitZoom) * _hold;
            zoom *= closer;
            camera = hit.At - (hit.At - camera) / closer;
        }

        canvas.BeginWorld(area, zoom, camera);
        DrawBackground(canvas, camera, width, top + FloorMargin, c);
        DrawLevel(canvas, world, look, top);
        if (_hold > 0.01f) canvas.Fill(camera.X, camera.Y, width, top + FloorMargin, c.Text * (FreezeVeil * _hold));
        DrawImpacts(canvas, world, c); // behind the enemy, so its white flash is what stands out
        foreach (var enemy in world.Enemies) _art.DrawEnemy(canvas, world, enemy, c);
        if (world.State != WorldState.Dead || world.StateTick < 3) _art.DrawPlayer(canvas, world, c);
        _particles.Draw(canvas);
        DrawJumpPress(canvas, world, look);
        DrawFreezeNote(canvas, look);
        if (_popup is { } popup)
            canvas.Text(popup.Text, popup.At.X, popup.At.Y - popup.Age * 0.4f, 15f, c.Highlight, heavy: true, align: 0.5f);
        if (look.Boxes) DrawBoxes(canvas, world, c);
        canvas.End();

        canvas.Begin();
        DrawScore(canvas, area, world, look);
        if (world.State != WorldState.Playing) DrawResult(canvas, area, world, look);
        canvas.End();
    }

    /// <summary>A star at the point of contact, full size at once: that first image is the one a freeze holds.</summary>
    private void DrawImpacts(Canvas canvas, World world, Palette c)
    {
        foreach (var (at, clock, heavy) in _impacts)
        {
            var age = (world.Clock - clock) / (float)ImpactTicks;
            var size = (heavy ? 96f : 66f) * (1f - age);
            canvas.Draw(Shape.Ring, at, (heavy ? 96f : 60f) * (0.5f + age), c.Warning * (0.8f * (1f - age)));
            canvas.Draw(Shape.Star, at, size, c.Warning, clock);
            canvas.Draw(Shape.Star, at, size * 0.6f, c.Coin, clock + 0.6f);
        }
    }

    private void DrawFreezeNote(Canvas canvas, Look look)
    {
        if (!NotesFreeze || _held is not { Age: < FreezeNoteTicks } hit) return;
        var c = look.Colors;
        var froze = hit.Frozen > 0;
        var text = string.Format(Texts.Get(froze ? "freeze.on" : "freeze.off", look.Language), Texts.Milliseconds(hit.Frozen));
        var width = canvas.Measure(text, 11f, heavy: true).X + 14f;
        var plate = new Area(hit.At.X - width / 2f, 9f, width, 18f); // inside the floor, clear of the fighters and of the score
        canvas.Round(plate, 5f, froze ? c.Accent : c.TextMuted);
        canvas.Text(text, plate.Centre.X, plate.Y + 2.2f, 11f, froze ? c.OnAccent : c.Surface, heavy: true, align: 0.5f);
    }

    /// <summary>
    /// Marks where the feet were when the jump button went down and says what the game did with it. A press at the right
    /// time only gets a ring; the words are for the ones that came early or late.
    /// </summary>
    private static void DrawJumpPress(Canvas canvas, World world, Look look)
    {
        if (world.LastJump is not { } press) return;
        var age = world.Tick - press.Tick;
        // A defeat holds the mark that was on screen when it happened, but does not bring back an older one.
        var shownAge = world.State == WorldState.Dead ? age - world.StateTick : age;
        if (shownAge > PressMarkTicks) return;

        var c = look.Colors;
        var at = ToXna(press.Position);
        var color = press.Outcome switch { JumpOutcome.Missed => c.Bad, JumpOutcome.Waiting => c.Accent, _ => c.Good };
        if (age < 14) canvas.Draw(Shape.Ring, at, 14f + age * 3f, color * (1f - age / 14f));
        if (press.Outcome == JumpOutcome.Jumped) return;

        canvas.Draw(Shape.Triangle, at + new Vector2(0f, -5f), 11f, color, MathF.PI); // points at the spot
        var text = PressText(press, look.Language);
        var width = canvas.Measure(text, 10f, heavy: true).X + 12f;
        var plate = new Area(at.X - width / 2f, at.Y - 62f, width, 16f);
        canvas.Fill(at.X - 0.6f, plate.Bottom, 1.2f, at.Y - 10f - plate.Bottom, color);
        canvas.Round(plate, 5f, color);
        canvas.Text(text, plate.Centre.X, plate.Y + 1.8f, 10f, c.Surface, heavy: true, align: 0.5f);
    }

    private static string PressText(JumpPress press, Language language)
    {
        if (press.Outcome == JumpOutcome.Waiting) return Texts.Get("press.waiting", language);
        if (press.Offset == 0) return Texts.Get("press.lost", language);
        var when = press.Offset < 0 ? "early" : "late";
        var result = press.Outcome == JumpOutcome.Missed ? "lost" : "saved";
        return string.Format(Texts.Get($"press.{when}.{result}", language), Texts.Milliseconds(Math.Abs(press.Offset)));
    }

    /// <summary>Shows only the height this level uses, so the characters are as big as they can be.</summary>
    private static float VisibleTop(Level level)
    {
        var top = JumpRoom;
        foreach (var solid in level.Solids) top = Math.Max(top, JumpRoom * 0.95f - solid.Box.Y);
        foreach (var saw in level.Saws) top = Math.Max(top, saw.Travel + saw.Radius + 6f - saw.Centre.Y);
        return top;
    }

    private void MoveCamera(World world)
    {
        if (!float.IsNaN(_cameraX)) _cameraX += (CameraTarget(world) - _cameraX) * 0.14f;
    }

    private float CameraTarget(World world)
    {
        var last = world.Level.Solids[^1].Box.Right;
        return Math.Clamp(world.Player.Position.X - _width * CameraLead, 0f, Math.Max(0f, last - _width));
    }

    private static void DrawBackground(Canvas canvas, Vector2 camera, float width, float height, Palette c)
    {
        canvas.Fill(camera.X, camera.Y, width, height, c.Sky);
        Hills(canvas, camera.X, width, 0.75f, 210f, 118f, c.HillFar);
        Hills(canvas, camera.X, width, 0.5f, 150f, 74f, c.HillNear);
    }

    /// <param name="follow">1 stays fixed on the screen, 0 moves with the floor.</param>
    private static void Hills(Canvas canvas, float cameraX, float width, float follow, float spacing, float height, Color color)
    {
        var shift = cameraX * follow;
        for (var i = (int)MathF.Floor((cameraX - shift) / spacing) - 1; i * spacing + shift < cameraX + width + spacing; i++)
        {
            var size = height * (i % 2 == 0 ? 1f : 0.72f);
            canvas.Oval(i * spacing + shift, 6f, spacing * 1.5f, size * 2f, color);
        }
    }

    private static void DrawLevel(Canvas canvas, World world, Look look, float top)
    {
        var c = look.Colors;
        var level = world.Level;
        foreach (var sign in level.Signs)
            canvas.Text(Texts.Get(sign.Key, look.Language), sign.X, 24f - top, 11f, c.TextMuted);

        foreach (var spikes in level.Spikes)
        {
            var count = Math.Max(1, (int)(spikes.W / 11f));
            for (var i = 0; i < count; i++)
                canvas.Draw(Shape.Triangle, new Vector2(spikes.X + (i + 0.5f) * spikes.W / count, spikes.Y + 5f), 14f, c.Steel);
        }

        foreach (var solid in level.Solids)
        {
            var b = solid.Box;
            var width = solid == level.Solids[^1] ? b.W + PastTheEnd : b.W;
            canvas.Fill(b.X, b.Y, width, b.H, c.Ground);
            canvas.Fill(b.X, b.Y, width, 4f, c.GroundTop);
        }

        if (world.Has(Technique.InstantRetry))
            foreach (var x in level.Checkpoints) Flag(canvas, x, 30f, world.Player.Position.X >= x ? c.Good : c.TextMuted, c);
        Flag(canvas, level.GoalX, 62f, c.Highlight, c);

        for (var i = 0; i < level.Coins.Count; i++)
        {
            if (world.IsCoinTaken(i)) continue;
            var turn = Math.Abs(MathF.Cos((world.Clock + i * 6) * 0.07f)); // seen from the side as it spins
            var at = level.Coins[i];
            canvas.Oval(at.X, at.Y, 3f + 9f * turn, 12f, c.Coin);
            canvas.Oval(at.X, at.Y, 6f * turn, 7f, c.Warning);
        }

        foreach (var saw in level.Saws)
        {
            var at = ToXna(saw.At(world.Clock));
            for (var i = 0; i < 3; i++) canvas.Draw(Shape.Square, at, saw.Radius * 1.95f, c.Steel, world.Clock * 0.16f + i * MathF.PI / 6f);
            canvas.Disc(at.X, at.Y, saw.Radius * 0.42f, c.Ink);
        }
    }

    private static void Flag(Canvas canvas, float x, float height, Color color, Palette c)
    {
        canvas.Fill(x, -height, 2.5f, height, c.Steel);
        canvas.Fill(x + 2.5f, -height, height * 0.42f, height * 0.3f, color);
    }

    /// <summary>Outline: the drawing. Filled: the part that can be hurt, that hits, or that is about to be hit.</summary>
    private static void DrawBoxes(Canvas canvas, World world, Palette c)
    {
        canvas.Outline(ToArea(world.Player.Body), c.Text, 0.8f);
        canvas.Fill(ToArea(world.Hurtbox), c.Good * 0.45f);
        if (world.Player.SwingTick is >= 2 and <= 6) canvas.Fill(ToArea(world.Player.SwingBox), c.Accent * 0.4f);
        foreach (var enemy in world.Enemies)
        {
            if (!enemy.Alive) continue;
            canvas.Outline(ToArea(enemy.Body), c.Text, 0.8f);
            if (enemy.State == EnemyState.Strike) canvas.Fill(ToArea(enemy.StrikeBox), c.Bad * 0.5f);
        }
        foreach (var saw in world.Level.Saws) canvas.Draw(Shape.Ring, ToXna(saw.At(world.Clock)), saw.Radius * 2f, c.Bad);
        foreach (var spikes in world.Level.Spikes) canvas.Outline(ToArea(spikes), c.Bad, 1f);
    }

    private static void DrawScore(Canvas canvas, Area area, World world, Look look)
    {
        var c = look.Colors;
        for (var i = 0; i < world.Tuning.MaxHealth; i++)
            canvas.Disc(area.X + 24f + i * 22f, area.Y + 26f, 8f, i < world.Player.Health ? c.Bad : c.Border);
        canvas.Text($"{Texts.Get("score", look.Language)} {world.Score}", area.X + 100f, area.Y + 15f, 18f, c.Text);
        canvas.Text(string.Format(Texts.Get("attempt", look.Language), world.Attempts), area.X + 250f, area.Y + 15f, 18f, c.TextMuted);

        // The button itself, so every press can be seen, even one the game ignores.
        var down = world.JumpHeld || world.LastJump is { } press && world.Tick - press.Tick < 8;
        KeyCap.Draw(canvas, new Area(area.X + 372f, area.Y + 11f, 96f, 28f), Texts.Get("key.jump", look.Language), down, c);

        if (!world.Has(Technique.ComboMeter) || world.Multiplier < 2) return;
        var x = area.Right - 130f;
        canvas.Text($"x{world.Multiplier}", x + 110f, area.Y + 6f, 36f, c.Highlight, heavy: true, align: 1f);
        canvas.Fill(x, area.Y + 50f, 110f, 6f, c.Border);
        canvas.Fill(x, area.Y + 50f, 110f * world.ComboLeft / world.Tuning.ComboTicks, 6f, c.Highlight);
    }

    private static void DrawResult(Canvas canvas, Area area, World world, Look look)
    {
        var c = look.Colors;
        if (world.State == WorldState.Won) { ResultPanel.Draw(canvas, area, look, Texts.Get("won", look.Language), c.Good); return; }
        if (world.Defeat == DefeatPhase.Loading)
        {
            ResultPanel.DrawLoading(canvas, area, look, world.StateTick / 20f);
            return;
        }
        if (world.StateTick < 10) return; // first let the player see what happened

        // So Close only changes what is said. The numbers come from the run itself.
        var progress = world.Has(Technique.SoClose) ? world.LastProgress : (float?)null;
        ResultPanel.Draw(canvas, area, look, Texts.Get("lost", look.Language), c.Bad,
            progress is { } p ? string.Format(Texts.Get("done", look.Language), (int)(p * 100f)) : null,
            progress, world.PreviousBest, world.Defeat == DefeatPhase.Ready ? Texts.Get("again", look.Language) : null);
    }

    public static Vector2 ToXna(System.Numerics.Vector2 v) => new(v.X, v.Y);

    private static Area ToArea(Box b) => new(b.X, b.Y, b.W, b.H);
}
