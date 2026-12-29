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

    /// <summary>A stick that sweeps from behind the head to the floor in front.</summary>
    private static void DrawSwing(Canvas canvas, Player p, float x, float y, float f, Palette c)
    {
        var hand = new Vector2(x + f * 5f, y - 12f);
        if (p.SwingTick < 0) { canvas.Line(hand, hand + new Vector2(-f * 5f, 11f), 3f, c.Steel); return; }

        var sweep = Math.Clamp(p.SwingTick / 6f, 0f, 1f);
        for (var i = 5; i >= 0; i--) // older positions first, fading
        {
            var part = Math.Max(0f, sweep - i * 0.09f);
            var angle = MathHelper.Lerp(-2.1f, 0.6f, part);
            var tip = hand + new Vector2(MathF.Cos(angle) * f, MathF.Sin(angle)) * 33f;
            if (i == 0) canvas.Line(hand, tip, 4f, c.Steel);
            else if (p.SwingTick <= 8) canvas.Line(hand + (tip - hand) * 0.45f, tip, 5f, c.Warning * (0.5f - i * 0.08f));
        }
    }

    public void DrawEnemy(Canvas canvas, Enemy enemy, Palette c)
    {
        if (!enemy.Alive) return;
        float w = enemy.Width, h = enemy.Height, x = enemy.Position.X, y = enemy.Position.Y, f = enemy.Facing;
        var body = enemy.Kind == EnemyKind.Brute ? c.Brute : c.Grunt;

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
        if (enemy.State == EnemyState.Stunned && enemy.StateTick < 6) body = c.White;

        canvas.Round(new Area(x - w / 2f, y - h, w, h), w * 0.42f, body);
        canvas.Oval(x + f * w * 0.12f, y - h * 0.62f, 6.5f, 8.5f, c.White);
        canvas.Oval(x + f * w * 0.38f, y - h * 0.62f, 6.5f, 8.5f, c.White);
        canvas.Oval(x + f * w * 0.16f, y - h * 0.6f, 3f, 4.5f, c.Ink);
        canvas.Oval(x + f * w * 0.42f, y - h * 0.6f, 3f, 4.5f, c.Ink);

        // Club: raised only when the warning is on, down on the floor during the blow.
        var hand = new Vector2(x + f * w * 0.35f, y - h * 0.32f);
        var angle = enemy.ShowsCue ? -2.2f : enemy.State == EnemyState.Strike ? 0.35f : -0.75f;
        var tip = hand + new Vector2(MathF.Cos(angle) * f, MathF.Sin(angle)) * (enemy.Reach * 0.85f);
        canvas.Line(hand, tip, 5f, c.Boots);
        canvas.Disc(tip.X, tip.Y, 5f, c.Boots);
    }
}
