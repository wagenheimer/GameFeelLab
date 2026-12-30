using System.Numerics;

namespace GameFeelLab.Core;

/// <summary>Running, jumping and collision. Input Buffering and Coyote Time live here.</summary>
public sealed partial class World
{
    private const float Skin = 0.01f;

    /// <summary>A lost press is only called "early" when the landing comes this soon after it (250 ms).</summary>
    private const int EarlyPressTicks = 15;

    private int _pressClock; // Clock of the tick that used the last jump press

    private void StepPlayer(InputFrame input)
    {
        var p = Player;
        if (p.Invulnerable > 0) p.Invulnerable--;
        if (p.Cooldown > 0) p.Cooldown--;

        // Coyote Time: remember the floor for a moment after leaving it.
        // The extra one is the tick of the fall itself, which is counted down before the jump is checked.
        p.CoyoteLeft = p.Grounded ? Tuning.CoyoteTicks + 1 : Math.Max(0, p.CoyoteLeft - 1);

        // Input Buffering: remember a press for a moment. Without it a press only counts on its own tick.
        var memory = Has(Technique.InputBuffering) ? Tuning.BufferTicks : 0;
        p.JumpBuffer = input.JumpPressed ? memory + 1 : Math.Max(0, p.JumpBuffer - 1);
        p.AttackBuffer = input.AttackPressed ? memory + 1 : Math.Max(0, p.AttackBuffer - 1);

        if (p.ControlLock > 0) p.ControlLock--;
        else Run(p, input.Move);

        var canJump = p.Grounded || (Has(Technique.CoyoteTime) && p.CoyoteLeft > 0);
        if (input.JumpPressed)
        {
            _pressClock = Clock;
            // The memory of the floor runs with the technique off too; it just is not used.
            var late = !p.Grounded && p.CoyoteLeft > 0 ? Tuning.CoyoteTicks + 1 - p.CoyoteLeft : 0;
            if (LastJump is { } press) LastJump = press with { Offset = late };
        }
        if (p.JumpBuffer > 0 && canJump)
        {
            if (Clock > _pressClock) SettleJump(JumpOutcome.Saved, EarlyBy(Clock - _pressClock - 1));
            else SettleJump(p.Grounded ? JumpOutcome.Jumped : JumpOutcome.Late);
            Jump(p);
        }
        else if (p.JumpBuffer <= 1 && LastJump is { Outcome: JumpOutcome.Waiting })
        {
            SettleJump(JumpOutcome.Missed); // the memory runs out on this tick
        }

        // Letting go early shortens the jump, but only while still rising.
        if (p.Jumping && !input.JumpHeld && p.Velocity.Y < 0f)
        {
            p.Velocity.Y *= Tuning.JumpCutScale;
            p.Jumping = false;
        }

        var gravity = p.Velocity.Y < 0f ? Tuning.Gravity : Tuning.Gravity * Tuning.FallGravityScale;
        p.Velocity.Y += gravity * TickSeconds;

        MoveX(p);
        MoveY(p);
    }

    private void SettleJump(JumpOutcome outcome, int? offset = null)
    {
        if (LastJump is { } press) LastJump = press with { Outcome = outcome, Offset = offset ?? press.Offset };
    }

    /// <summary>Ticks between a press and the landing. Never zero, which would read as "on time".</summary>
    private static int EarlyBy(int ticks) => -Math.Max(1, ticks);

    private void Run(Player p, float move)
    {
        var target = Math.Clamp(move, -1f, 1f) * Tuning.RunSpeed;
        var change = Tuning.RunAcceleration * TickSeconds;
        p.Velocity.X += Math.Clamp(target - p.Velocity.X, -change, change);
        if (Math.Abs(move) > 0.1f && p.SwingTick < 0) p.Facing = Math.Sign(move);
    }

    private void Jump(Player p)
    {
        p.Velocity.Y = -Tuning.JumpSpeed;
        p.Grounded = false;
        p.Jumping = true;
        // Both memories are spent at once, otherwise a second jump could come out in mid-air.
        p.JumpBuffer = 0;
        p.CoyoteLeft = 0;
        Emit(SimEventKind.Jump, p.Position);
    }

    private void MoveX(Player p)
    {
        p.Position.X = Math.Max(Player.Width / 2f, p.Position.X + p.Velocity.X * TickSeconds);
        foreach (var solid in Level.Solids)
        {
            if (solid.OneWay || !p.Body.Overlaps(solid.Box)) continue;
            var fromLeft = p.Position.X < solid.Box.X + solid.Box.W / 2f;
            p.Position.X = fromLeft ? solid.Box.X - Player.Width / 2f - Skin : solid.Box.Right + Player.Width / 2f + Skin;
            p.Velocity.X = 0f;
        }
    }

    private void MoveY(Player p)
    {
        var wasGrounded = p.Grounded;
        var previousFeet = p.Position.Y;
        p.Position.Y += p.Velocity.Y * TickSeconds;
        p.Grounded = false;

        foreach (var solid in Level.Solids)
        {
            var body = p.Body;
            var landing = p.Velocity.Y >= 0f && previousFeet <= solid.Box.Y + Skin && p.Position.Y >= solid.Box.Y;
            if (body.X >= solid.Box.Right || body.Right <= solid.Box.X || !landing) continue;
            var impact = (int)p.Velocity.Y;
            p.Position.Y = solid.Box.Y;
            p.Velocity.Y = 0f;
            p.Grounded = true;
            p.Jumping = false;
            if (wasGrounded) continue;
            Emit(SimEventKind.Land, p.Position, impact);
            // Only now is it known how early a lost press was.
            var ago = Clock - _pressClock;
            if (LastJump is { Outcome: JumpOutcome.Missed, Offset: 0 } && ago <= EarlyPressTicks) SettleJump(JumpOutcome.Missed, EarlyBy(ago));
        }
    }
}
