using System.Numerics;

namespace GameFeelLab.Core;

public enum AttackMove { None, Ground, Air }

/// <summary>Player state. Mutable on purpose: it changes 60 times a second and is owned by one world.</summary>
public sealed class Player
{
    public const float Width = 22f;
    public const float Height = 34f;

    /// <summary>Middle of the feet.</summary>
    public Vector2 Position;
    public Vector2 Velocity;
    public int Facing = 1;
    public bool Grounded;
    public int Health;
    public int Invulnerable;

    /// <summary>Ticks since the current swing began, or -1 when not attacking.</summary>
    public int SwingTick = -1;
    public AttackMove Move;

    internal int CoyoteLeft, JumpBuffer, AttackBuffer, Cooldown, ControlLock;
    internal bool Jumping;

    /// <summary>The area covered by the drawing.</summary>
    public Box Body => new(Position.X - Width / 2f, Position.Y - Height, Width, Height);

    public Box SwingBox => new(Facing > 0 ? Position.X : Position.X - 42f, Position.Y - 34f, 42f, 34f);
}

public enum EnemyState { Idle, Approach, Windup, Strike, Recover, Stunned, Dead }

public sealed class Enemy(EnemySpawn spawn)
{
    public EnemySpawn Spawn { get; } = spawn;
    public EnemyKind Kind => Spawn.Kind;
    public Vector2 Position = new(spawn.X, 0f);
    public int Facing = -1;
    public int Health = spawn.Kind == EnemyKind.Brute ? 5 : 2;
    public EnemyState State;
    public int StateTick;

    /// <summary>True while a warning is on screen. Without the technique it never is.</summary>
    public bool ShowsCue;

    /// <summary>World.Tick and World.Clock of the last hit taken, for the drawing. -1 when never hit.</summary>
    public int HitTick = -1, HitClock = -1;

    /// <summary>Where the last hit pushed it: 1 is right, -1 is left.</summary>
    public int HitDirection = 1;

    internal int LastSwingHit = -1;
    internal float Slide; // knockback still to be covered, in pixels

    public bool Alive => State != EnemyState.Dead;
    public float Width => Kind == EnemyKind.Brute ? 34f : 24f;
    public float Height => Kind == EnemyKind.Brute ? 46f : 30f;
    public Box Body => new(Position.X - Width / 2f, Position.Y - Height, Width, Height);

    /// <summary>How far in front of the body the weapon reaches.</summary>
    public float Reach => Kind == EnemyKind.Brute ? 34f : 26f;

    public Box StrikeBox => new(
        Facing > 0 ? Position.X : Position.X - Width / 2f - Reach, Position.Y - 26f, Width / 2f + Reach, 26f);
}
