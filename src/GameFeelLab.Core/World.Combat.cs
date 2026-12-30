using System.Numerics;

namespace GameFeelLab.Core;

/// <summary>Attacks, enemies and damage. Hit Stop, Telegraph and Forgiving Hurtbox live here.</summary>
public sealed partial class World
{
    // The swing deals damage from tick 2 to tick 6 and is over at tick 12.
    private const int SwingFirstTick = 2;
    private const int SwingLastTick = 6;
    private const int SwingEndTick = 12;

    private const float SightRange = 170f;
    private const int StunTicks = 16;

    private int _swingId;
    private int _comboSwing = -1; // last swing counted by the combo
    private int _hitCount;

    /// <summary>
    /// The area that can be hurt. Off: exactly the drawing. On: slightly inside it, so a graze is a dodge.
    /// </summary>
    public Box Hurtbox
    {
        get
        {
            var body = Player.Body;
            if (!Has(Technique.ForgivingHurtbox)) return body;
            return new Box(body.X + Tuning.HurtboxSideInset, body.Y + Tuning.HurtboxTopInset,
                body.W - Tuning.HurtboxSideInset * 2f, body.H - Tuning.HurtboxTopInset);
        }
    }

    private void StepSwing()
    {
        var p = Player;
        if (p.SwingTick >= 0 && ++p.SwingTick > SwingEndTick) p.SwingTick = -1;

        if (p.AttackBuffer > 0 && p.Cooldown == 0)
        {
            p.AttackBuffer = 0;
            p.Cooldown = Tuning.AttackCooldownTicks;
            p.SwingTick = 0;
            p.Move = p.Grounded ? AttackMove.Ground : AttackMove.Air;
            _swingId++;
            Emit(SimEventKind.Swing, p.Position);
        }

        if (p.SwingTick is < SwingFirstTick or > SwingLastTick) return;
        foreach (var enemy in Enemies)
        {
            // Each swing can hit each enemy only once.
            if (!enemy.Alive || enemy.LastSwingHit == _swingId || !p.SwingBox.Overlaps(enemy.Body)) continue;
            enemy.LastSwingHit = _swingId;
            HitEnemy(enemy, p);
        }
    }

    private void HitEnemy(Enemy enemy, Player p)
    {
        enemy.Health--;
        (enemy.HitTick, enemy.HitClock, enemy.HitDirection) = (Tick, Clock, p.Facing);
        var killed = enemy.Health <= 0;
        // Hitting two enemies with one swing is still one move.
        if (_comboSwing != _swingId) RegisterComboHit(p.Move);
        _comboSwing = _swingId;

        // The event goes out on the contact tick, before the freeze, so sound and image land together.
        Emit(killed ? SimEventKind.Kill : SimEventKind.Hit, enemy.Position - new Vector2(0f, enemy.Height / 2f), ++_hitCount);
        if (Has(Technique.HitStop))
            FreezeLeft = Math.Max(FreezeLeft, killed ? Tuning.HeavyHitStopTicks : Tuning.HitStopTicks);

        if (killed)
        {
            Score += 50 * Multiplier;
            SetState(enemy, EnemyState.Dead);
            return;
        }

        // A brute shrugs off hits; a grunt is pushed back and loses its attack.
        if (enemy.Kind == EnemyKind.Brute) return;
        enemy.Slide = p.Facing * Tuning.KnockbackDistance;
        SetState(enemy, EnemyState.Stunned);
    }

    /// <summary>
    /// Slides a little less each tick instead of jumping to the end, so the eye can follow the push. It starts on
    /// the tick after the contact, which with Hit Stop is the moment the game moves again.
    /// </summary>
    private void SlideBack(Enemy enemy)
    {
        if (enemy.Slide == 0f || enemy.HitClock == Clock) return;
        var step = Math.Abs(enemy.Slide) < 0.5f ? enemy.Slide : enemy.Slide * Tuning.KnockbackShare;
        enemy.Slide -= step;
        enemy.Position.X = Math.Clamp(enemy.Position.X + step, enemy.Spawn.MinX, enemy.Spawn.MaxX);
    }

    private static void SetState(Enemy enemy, EnemyState state)
    {
        enemy.State = state;
        enemy.StateTick = 0;
        enemy.ShowsCue = false;
    }

    private void StepEnemies()
    {
        foreach (var enemy in Enemies)
        {
            enemy.StateTick++;
            SlideBack(enemy);
            StepEnemy(enemy);
            if (State != WorldState.Playing) return;
        }
    }

    private void StepEnemy(Enemy enemy)
    {
        var toPlayer = Player.Position.X - enemy.Position.X;
        var distance = Math.Abs(toPlayer);

        switch (enemy.State)
        {
            case EnemyState.Idle when distance < SightRange:
                SetState(enemy, EnemyState.Approach);
                break;
            case EnemyState.Approach:
                enemy.Facing = toPlayer < 0f ? -1 : 1;
                if (distance < enemy.Width / 2f + enemy.Reach) StartWindup(enemy);
                else Approach(enemy);
                break;
            case EnemyState.Windup when enemy.StateTick >= (enemy.ShowsCue ? Tuning.WindupTicks : Tuning.SilentWindupTicks):
                SetState(enemy, EnemyState.Strike);
                Emit(SimEventKind.EnemyStrike, enemy.Position);
                break;
            case EnemyState.Strike:
                if (enemy.StrikeBox.Overlaps(Hurtbox)) Hurt(enemy.Position.X);
                if (enemy.StateTick >= Tuning.StrikeTicks) SetState(enemy, EnemyState.Recover);
                break;
            case EnemyState.Recover when enemy.StateTick >= Tuning.RecoverTicks:
            case EnemyState.Stunned when enemy.StateTick >= StunTicks:
                SetState(enemy, EnemyState.Approach);
                break;
        }
    }

    /// <summary>The direction is locked here and never corrected, so the warning always tells the truth.</summary>
    private void StartWindup(Enemy enemy)
    {
        SetState(enemy, EnemyState.Windup);
        enemy.ShowsCue = Has(Technique.Telegraph);
        if (enemy.ShowsCue) Emit(SimEventKind.Windup, enemy.Position);
    }

    private static void Approach(Enemy enemy)
    {
        var speed = enemy.Kind == EnemyKind.Brute ? 38f : 58f; // px/s, always slower than the player
        enemy.Position.X = Math.Clamp(
            enemy.Position.X + enemy.Facing * speed * TickSeconds, enemy.Spawn.MinX, enemy.Spawn.MaxX);
    }

    private void StepHazards()
    {
        if (State != WorldState.Playing) return;
        var hurtbox = Hurtbox;
        foreach (var saw in Level.Saws)
            if (hurtbox.OverlapsCircle(saw.At(Clock), saw.Radius)) Hurt(saw.Centre.X);

        if (State != WorldState.Playing) return;
        foreach (var spikes in Level.Spikes)
            if (hurtbox.Overlaps(spikes)) { Die(); return; }
        if (Player.Position.Y > KillDepth) Die();
    }

    private void Hurt(float fromX)
    {
        var p = Player;
        if (p.Invulnerable > 0 || State != WorldState.Playing) return;
        p.Health--;
        p.Invulnerable = Tuning.InvulnerableTicks;
        p.ControlLock = 10;
        p.Velocity = new Vector2(p.Position.X < fromX ? -150f : 150f, -180f);
        p.Grounded = false;
        p.Jumping = false;
        p.CoyoteLeft = 0; // being knocked off the floor is not running off a ledge
        EndCombo();
        Emit(SimEventKind.Hurt, p.Position);
        if (p.Health <= 0) Die();
    }
}
