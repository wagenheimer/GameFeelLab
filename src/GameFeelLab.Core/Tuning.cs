namespace GameFeelLab.Core;

/// <summary>
/// Every number that changes how the game feels, in one place. Times are in ticks (60 per second),
/// distances in world pixels. They are starting points: change them, play, and trust your hands.
/// </summary>
public sealed record Tuning
{
    // Movement. The same with every technique on or off.
    public float RunSpeed { get; init; } = 170f;          // px/s
    public float RunAcceleration { get; init; } = 1500f;  // px/s²
    public float Gravity { get; init; } = 1500f;          // px/s² while rising
    public float FallGravityScale { get; init; } = 1.4f;  // falls faster than it rises
    public float JumpSpeed { get; init; } = 460f;         // px/s, about 70 px high
    public float JumpCutScale { get; init; } = 0.45f;     // rise speed kept when jump is released early

    // Input Buffering and Coyote Time.
    public int BufferTicks { get; init; } = 6;            // 100 ms
    public int CoyoteTicks { get; init; } = 6;            // 100 ms

    // Forgiving Hurtbox: how much smaller than the drawing the damage area is.
    public float HurtboxSideInset { get; init; } = 5f;
    public float HurtboxTopInset { get; init; } = 7f;

    // Hit Stop.
    public int HitStopTicks { get; init; } = 8;           // 133 ms on a normal hit
    public int HeavyHitStopTicks { get; init; } = 16;     // 267 ms on a finishing blow

    // Knockback. The same with every technique on or off: Hit Stop is only the freeze.
    public float KnockbackDistance { get; init; } = 24f;  // px in total, one body width of the small enemy
    public float KnockbackShare { get; init; } = 0.22f;   // part of what is left covered each tick: fast, then slow

    // Combo Meter.
    public int ComboTicks { get; init; } = 120;           // 2 s to land the next hit
    public int MaxMultiplier { get; init; } = 8;
    public int SameMoveLimit { get; init; } = 2;          // the third identical move in a row stops counting

    // Telegraph. Without it the enemy still needs a few ticks to swing, but shows nothing.
    public int WindupTicks { get; init; } = 36;           // 600 ms, with pose, colour and sound
    public int SilentWindupTicks { get; init; } = 8;
    public int StrikeTicks { get; init; } = 6;
    public int RecoverTicks { get; init; } = 48;          // 800 ms, the player's turn

    // Defeat. The classic flow is what replaces Instant Retry when it is off.
    public int InstantRetryDelayTicks { get; init; } = 12; // enough to see what happened
    public int ClassicDeathTicks { get; init; } = 90;      // animation that cannot be skipped
    public int ClassicLoadTicks { get; init; } = 60;       // fade back to the start of the level

    // Player.
    public int MaxHealth { get; init; } = 3;
    public int InvulnerableTicks { get; init; } = 60;
    public int AttackCooldownTicks { get; init; } = 18;
}
