using System.Numerics;

namespace GameFeelLab.Core;

public enum FightStyle
{
    /// <summary>Attacks as soon as an enemy is in range.</summary>
    Eager,

    /// <summary>Waits for the enemy to miss. Only possible when the attack can be seen coming.</summary>
    Patient,
}

/// <summary>
/// Plays the game for demos, captures and tests. It only uses what a person could see, with a human
/// reaction time, so it does worse when a technique that informs the player is off.
/// </summary>
public sealed class Bot(FightStyle style = FightStyle.Eager, bool takesRisks = false)
{
    private const int ReactionTicks = 12;       // 200 ms
    private const float LedgeMargin = 14f;      // jumps when the floor ends this close ahead
    private const float BladeClearance = 3f;    // extra room kept around a blade, in pixels

    private int _attacks;
    private int _jumpHold;

    public InputFrame Decide(World world)
    {
        // Stays on the victory screen, so a demo ends on its result instead of starting over.
        if (world.State == WorldState.Won) return default;
        if (world.State == WorldState.Dead) return Press(world.Tick % 10 == 0);

        var player = world.Player;
        var held = _jumpHold > 0;
        if (held) _jumpHold--;

        var enemy = Nearest(world);
        if (enemy is not null) return Fight(world, player, enemy, held);

        if (!player.Grounded) return new InputFrame(1f, held);

        if (takesRisks && PlatformAhead(world, player)) return Jump();
        if (!FloorAhead(world, player))
            return BladeAllowsJump(world, player) ? Jump() : new InputFrame();
        return new InputFrame(1f, held);
    }

    private static InputFrame Press(bool now) => new(0f, now, now);

    private InputFrame Jump()
    {
        _jumpHold = 24;
        return new InputFrame(1f, true, true);
    }

    private InputFrame Fight(World world, Player player, Enemy enemy, bool held)
    {
        var offset = enemy.Position.X - player.Position.X;
        var distance = Math.Abs(offset);
        var toward = offset < 0f ? -1f : 1f;

        var seesDanger = enemy.ShowsCue && enemy.StateTick >= ReactionTicks || enemy.State == EnemyState.Strike;
        var danger = enemy.Width / 2f + enemy.Reach + 16f;
        if (seesDanger && distance < danger) return new InputFrame(-toward, held);

        var open = style == FightStyle.Eager || enemy.State is EnemyState.Recover or EnemyState.Stunned;
        var facing = Math.Sign(offset) == player.Facing;
        var range = enemy.Width / 2f + 34f;
        if (distance > range || !facing)
            return new InputFrame(seesDanger ? 0f : toward, held);
        if (!open || player.SwingTick >= 0) return new InputFrame(0f, held);

        // Every third attack comes from the air, which keeps the combo from going stale.
        if (_attacks % 3 == 2 && player.Grounded) { _jumpHold = 6; return new InputFrame(0f, true, true); }
        _attacks++;
        return new InputFrame(0f, held, false, true);
    }

    private static Enemy? Nearest(World world)
    {
        Enemy? best = null;
        var bestDistance = 110f;
        foreach (var enemy in world.Enemies)
        {
            var distance = Math.Abs(enemy.Position.X - world.Player.Position.X);
            if (!enemy.Alive || distance >= bestDistance) continue;
            best = enemy;
            bestDistance = distance;
        }
        return best;
    }

    private static bool FloorAhead(World world, Player player)
    {
        var x = player.Position.X + LedgeMargin;
        foreach (var solid in world.Level.Solids)
            if (x >= solid.Box.X && x <= solid.Box.Right && Math.Abs(solid.Box.Y - player.Position.Y) < 2f) return true;
        return false;
    }

    private static bool PlatformAhead(World world, Player player)
    {
        foreach (var solid in world.Level.Solids)
        {
            var gap = solid.Box.X - player.Position.X;
            if (solid.OneWay && solid.Box.Y < player.Position.Y - 20f && gap is > 20f and < 44f) return true;
        }
        return false;
    }

    /// <summary>Follows the jump it is about to make, tick by tick, and checks that no blade is in the way.</summary>
    private static bool BladeAllowsJump(World world, Player player)
    {
        const int jumpTicks = 34; // a full jump lands before this
        var tuning = world.Tuning;
        foreach (var saw in world.Level.Saws)
        {
            for (var t = 1; t <= jumpTicks; t++)
            {
                var seconds = t * World.TickSeconds;
                var feet = player.Position + new Vector2(
                    tuning.RunSpeed * seconds,
                    -tuning.JumpSpeed * seconds + tuning.Gravity * seconds * seconds / 2f);
                var body = new Box(feet.X - Player.Width / 2f, feet.Y - Player.Height, Player.Width, Player.Height);
                if (body.OverlapsCircle(saw.At(world.Clock + t), saw.Radius + BladeClearance)) return false;
            }
        }
        return true;
    }
}
