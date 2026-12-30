using GameFeelLab.Core;
using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>
/// Draws the explorer and the enemies out of simple shapes. The tuft of hair goes up to the top edge of the
/// body box on purpose: it is what a blade grazes when Forgiving Hurtbox saves the player.
/// </summary>
public sealed class CharacterArt
{
    private const int ScarfPoints = 7;
    private const float ScarfStep = 4.2f; // distance between scarf points

    private readonly Vector2[] _scarf = new Vector2[ScarfPoints];
    private float _run;    // phase of the legs
    private float _squash; // 1 right after landing, back to 0
    private bool _placed;

    public void Step(World world)
    {
        var p = world.Player;
        _run += Math.Abs(p.Velocity.X) * World.TickSeconds * 0.13f;
        _squash *= 0.82f;
        if (world.Events.Any(e => e.Kind == SimEventKind.Land)) _squash = 1f;

        // Each point follows the one before it, so the scarf trails behind any movement.
        var neck = new Vector2(p.Position.X - p.Facing * 3f, p.Position.Y - 16f);
        if (!_placed || world.Events.Any(e => e.Kind == SimEventKind.Respawn)) Array.Fill(_scarf, neck);
        _placed = true;
        _scarf[0] = neck;
        for (var i = 1; i < ScarfPoints; i++)
        {
            var target = _scarf[i] + new Vector2(-p.Facing * 0.5f, MathF.Sin(world.Tick * 0.22f + i) * 0.35f + 0.25f);
            var offset = target - _scarf[i - 1];
            var length = offset.Length();
            _scarf[i] = length > ScarfStep ? _scarf[i - 1] + offset * (ScarfStep / length) : target;
        }
    }

    public void DrawPlayer(Canvas canvas, World world, Palette c)
    {
        var p = world.Player;
        if (p.Invulnerable > 0 && p.Invulnerable / 4 % 2 == 0) return; // blinks after being hurt

        float x = p.Position.X, y = p.Position.Y + _squash * 1.5f, f = p.Facing;
        if (p.SwingTick is >= 1 and <= 7) x += f * 3f; // puts the body into the blow
        for (var i = 1; i < ScarfPoints; i++) canvas.Line(_scarf[i - 1], _scarf[i], 5.5f - i * 0.4f, c.Scarf);

        // Legs: walking on the floor, tucked in the air.
        var stride = !p.Grounded ? 3f : Math.Abs(p.Velocity.X) > 8f ? MathF.Sin(_run * MathF.Tau) * 5f : 0f;
        var lift = p.Grounded ? 0f : 2.5f;
        canvas.Oval(x - 4f - stride * 0.6f, y - 3f - lift, 9f, 7f, c.Boots);
        canvas.Oval(x + 4f + stride * 0.6f, y - 3f, 9f, 7f, c.Boots);

        canvas.Round(new Area(x - 7f - _squash, y - 17f, 14f + _squash * 2f, 13f), 5f, c.Coat);
        canvas.Fill(x - 7f, y - 8f, 14f, 2.5f, c.CoatDark);

        // Head, hair with its tuft, eye.
        var head = y - 21f + _squash * 1.5f;
        canvas.Disc(x, head, 8.6f, c.Hair);
        canvas.Draw(Shape.Triangle, new Vector2(x - f * 2f, head - 9.5f), 9f, c.Hair, -f * 0.35f);
        canvas.Oval(x + f * 1.8f, head + 1.4f, 13.5f, 12.5f, c.Skin);
        canvas.Oval(x + f * 4.4f, head + 1f, 2.6f, 4f, c.Ink);
        canvas.Round(new Area(x - 7.5f, y - 17.5f, 15f, 4.5f), 2.2f, c.Scarf);

        DrawSwing(canvas, p, x, y, f, c);
    }

    // Angle of the stick on each tick of the swing. It is level on tick 2, the first one that can hit, so a freeze
    // on contact shows the stick inside the enemy and not still in the air.
    private static readonly float[] SwingAngles = [-2.3f, -1.4f, -0.1f, 0.25f, 0.5f, 0.6f, 0.65f];
    private const float StickLength = 38f;
    private const int TrailTicks = 9;  // the trail is gone after this tick
    private const int TrailSteps = 14;

    /// <summary>A stick that sweeps from behind the head to the floor in front, with a wide trail.</summary>
    private static void DrawSwing(Canvas canvas, Player p, float x, float y, float f, Palette c)
    {
        var hand = new Vector2(x + f * 6f, y - 13f);
        if (p.SwingTick < 0) { canvas.Line(hand, hand + new Vector2(-f * 5f, 11f), 3.5f, c.Steel); return; }

        Vector2 Tip(float angle) => hand + new Vector2(MathF.Cos(angle) * f, MathF.Sin(angle)) * StickLength;
        var now = SwingAngles[Math.Min(p.SwingTick, SwingAngles.Length - 1)];
        var strength = 1f - p.SwingTick / (float)TrailTicks;
        for (var i = 0; i < TrailSteps && strength > 0f; i++)
        {
            var part = i / (float)TrailSteps; // 0 is where the swing began
            var tip = Tip(MathHelper.Lerp(SwingAngles[0], now, part));
            canvas.Line(hand + (tip - hand) * (0.75f - part * 0.35f), tip, 7f, c.Warning * (part * 0.55f * strength));
        }
        canvas.Line(hand, Tip(now), 5f, c.Steel);
        canvas.Disc(Tip(now).X, Tip(now).Y, 3.6f, c.White);
    }

    // Reaction of an enemy to a hit. All of it is the same with every technique on or off, except for the shiver,
    // which only exists during the freeze of Hit Stop. In ticks and pixels.
    private const int FlashTicks = 4, SquashTicks = 8, FallTicks = 50;
    private const float BruteLean = 9f, Shiver = 2.4f;

    public void DrawEnemy(Canvas canvas, World world, Enemy enemy, Palette c)
    {
        // Counted on the clock that stops, so the blow is held in full for as long as the freeze lasts.
        var sinceHit = enemy.HitClock < 0 ? int.MaxValue : world.Clock - enemy.HitClock;
        if (!enemy.Alive && sinceHit > FallTicks) return;

        float w = enemy.Width, h = enemy.Height, x = enemy.Position.X, y = enemy.Position.Y, f = enemy.Facing;
        var body = enemy.Kind == EnemyKind.Brute ? c.Brute : c.Grunt;
        if (!enemy.Alive && sinceHit > 0) { DrawFall(canvas, enemy, sinceHit, sinceHit < FlashTicks ? c.White : body, c); return; }

        if (enemy.ShowsCue)
        {
            // Telegraph: the area about to be hit, a flashing body and a mark over the head.
            var zone = enemy.StrikeBox;
            canvas.Fill(zone.X, zone.Y, zone.W, zone.H, c.Warning * 0.28f);
            canvas.Fill(zone.X, -2f, zone.W, 3f, c.Warning);
            canvas.Text("!", x, y - h - 25f, 22f, c.Bad, heavy: true, align: 0.5f);
            x -= f * 4f; // leans back before the blow
            if (enemy.StateTick / 5 % 2 == 0) body = c.Warning;
        }

        if (sinceHit < SquashTicks)
        {
            var push = 1f - sinceHit / (float)SquashTicks;
            // Flattened against the stick: thinner and taller, leaning away. The brute holds its ground, so it leans more.
            w *= 1f - 0.3f * push;
            h *= 1f + 0.16f * push;
            x += enemy.HitDirection * push * (enemy.Kind == EnemyKind.Brute ? BruteLean : 4f);
            if (world.FreezeLeft > 0 && sinceHit == 0) x += world.Tick % 2 == 0 ? Shiver : -Shiver;
            if (sinceHit < FlashTicks) body = c.White;
        }

        canvas.Round(new Area(x - w / 2f, y - h, w, h), w * 0.42f, body);
        if (sinceHit < SquashTicks)
        {
            // Eyes shut tight.
            Cross(canvas, new Vector2(x + f * w * 0.1f, y - h * 0.62f), 3.2f, 0f, c.Ink);
            Cross(canvas, new Vector2(x + f * w * 0.4f, y - h * 0.62f), 3.2f, 0f, c.Ink);
        }
        else
        {
            canvas.Oval(x + f * w * 0.12f, y - h * 0.62f, 6.5f, 8.5f, c.White);
            canvas.Oval(x + f * w * 0.38f, y - h * 0.62f, 6.5f, 8.5f, c.White);
            canvas.Oval(x + f * w * 0.16f, y - h * 0.6f, 3f, 4.5f, c.Ink);
            canvas.Oval(x + f * w * 0.42f, y - h * 0.6f, 3f, 4.5f, c.Ink);
        }

        // Club: raised only when the warning is on, down on the floor during the blow.
        var hand = new Vector2(x + f * w * 0.35f, y - h * 0.32f);
        var angle = enemy.ShowsCue ? -2.2f : enemy.State == EnemyState.Strike ? 0.35f : -0.75f;
        var tip = hand + new Vector2(MathF.Cos(angle) * f, MathF.Sin(angle)) * (enemy.Reach * 0.85f);
        canvas.Line(hand, tip, 5f, c.Boots);
        canvas.Disc(tip.X, tip.Y, 5f, c.Boots);
    }

    /// <summary>A defeated enemy is thrown away spinning. It is only a drawing: for the rules it is already gone.</summary>
    private static void DrawFall(Canvas canvas, Enemy enemy, int age, Color body, Palette c)
    {
        var heavy = enemy.Kind == EnemyKind.Brute ? 0.7f : 1f; // the big one flies less
        var turn = enemy.HitDirection * age * 0.2f * heavy;
        var centre = new Vector2(
            enemy.Position.X + enemy.HitDirection * 3.4f * heavy * age,
            enemy.Position.Y - enemy.Height / 2f - 4.6f * heavy * age + 0.17f * age * age);
        canvas.Oval(centre.X, centre.Y, enemy.Width * 1.08f, enemy.Height * 1.08f, body, turn);
        var up = new Vector2(MathF.Sin(turn), -MathF.Cos(turn));
        var side = new Vector2(MathF.Cos(turn), MathF.Sin(turn));
        foreach (var eye in new[] { -0.2f, 0.2f })
            Cross(canvas, centre + up * enemy.Height * 0.14f + side * enemy.Width * eye, 3.4f, turn, c.Ink);
    }

    private static void Cross(Canvas canvas, Vector2 at, float size, float turn, Color color)
    {
        foreach (var angle in new[] { turn + MathHelper.PiOver4, turn - MathHelper.PiOver4 })
        {
            var arm = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * size;
            canvas.Line(at - arm, at + arm, 1.8f, color);
        }
    }
}
