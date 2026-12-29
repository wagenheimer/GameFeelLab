using System.Numerics;

namespace GameFeelLab.Core;

public enum EnemyKind { Grunt, Brute }

/// <param name="OneWay">Can be jumped through from below.</param>
public readonly record struct Solid(Box Box, bool OneWay = false);

/// <summary>Blade that moves up and down around <paramref name="Centre"/>.</summary>
public readonly record struct Saw(Vector2 Centre, float Travel, float PeriodTicks, float Radius = 12f)
{
    public Vector2 At(int tick) =>
        Travel <= 0f ? Centre : Centre + new Vector2(0f, Travel * MathF.Sin(tick * MathF.Tau / PeriodTicks));
}

public readonly record struct EnemySpawn(float X, EnemyKind Kind, float MinX, float MaxX);

/// <summary>Label drawn in the world. The key is translated by the game.</summary>
public readonly record struct Sign(float X, string Key);

/// <summary>Static description of a level. Everything that moves lives in <see cref="World"/>.</summary>
public sealed record Level(
    float StartX,
    float GoalX,
    IReadOnlyList<Solid> Solids,
    IReadOnlyList<Box> Spikes,
    IReadOnlyList<Saw> Saws,
    IReadOnlyList<Vector2> Coins,
    IReadOnlyList<EnemySpawn> Enemies,
    IReadOnlyList<float> Checkpoints,
    IReadOnlyList<Sign> Signs);
