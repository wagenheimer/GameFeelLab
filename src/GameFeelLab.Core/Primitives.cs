using System.Numerics;

namespace GameFeelLab.Core;

/// <summary>Axis-aligned box. Y grows downwards, as on screen, and the main floor is at Y = 0.</summary>
public readonly record struct Box(float X, float Y, float W, float H)
{
    public float Right => X + W;
    public float Bottom => Y + H;

    public bool Overlaps(Box other) =>
        X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;

    public bool OverlapsCircle(Vector2 centre, float radius)
    {
        var nearest = new Vector2(Math.Clamp(centre.X, X, Right), Math.Clamp(centre.Y, Y, Bottom));
        return Vector2.DistanceSquared(nearest, centre) < radius * radius;
    }
}

/// <summary>What the player asked for during one tick. "Pressed" is true only on the first tick.</summary>
public readonly record struct InputFrame(
    float Move = 0f, bool JumpHeld = false, bool JumpPressed = false, bool AttackPressed = false)
{
    public bool AnyPressed => JumpPressed || AttackPressed;
}

public enum SimEventKind
{
    Jump, Land, Swing, Hit, Kill, Hurt, Death, Coin, Checkpoint, Windup, EnemyStrike, Respawn, Win, ComboUp, ComboLost,
}

/// <summary>Something that happened this tick. Drawing and audio react to these; the simulation never does.</summary>
public readonly record struct SimEvent(SimEventKind Kind, Vector2 Position, int Value = 0);
