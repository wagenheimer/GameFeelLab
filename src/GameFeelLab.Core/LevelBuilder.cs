using System.Numerics;

namespace GameFeelLab.Core;

/// <summary>
/// Lays the level out from left to right. Three techniques are about the level rather than the controls
/// (Teach Test Twist, Risk and Reward, Tension and Release), so they change what is built here.
/// </summary>
public sealed class LevelBuilder
{
    /// <summary>A comfortable jump: a full one covers about 96 px.</summary>
    public const float GapWidth = 78f;

    private const float GroundDepth = 220f;
    private const float SpikeDepth = 44f;

    private readonly List<Solid> _solids = [];
    private readonly List<Box> _spikes = [];
    private readonly List<Saw> _saws = [];
    private readonly List<Vector2> _coins = [];
    private readonly List<EnemySpawn> _enemies = [];
    private readonly List<float> _checkpoints = [];
    private readonly List<Sign> _signs = [];

    /// <summary>Where the next piece starts.</summary>
    public float X { get; private set; }

    public LevelBuilder Ground(float width)
    {
        _solids.Add(new Solid(new Box(X, 0f, width, GroundDepth)));
        X += width;
        return this;
    }

    /// <summary>Hole with spikes at the bottom, optionally guarded by a blade that moves up and down.</summary>
    public LevelBuilder SpikedGap(bool withSaw = false, float width = GapWidth)
    {
        _solids.Add(new Solid(new Box(X, SpikeDepth, width, GroundDepth - SpikeDepth)));
        _spikes.Add(new Box(X + 2f, SpikeDepth - 10f, width - 4f, 10f));
        if (withSaw) _saws.Add(new Saw(new Vector2(X + width / 2f, -65f), 45f, 132f));
        X += width;
        return this;
    }

    /// <summary>Shallow and harmless: miss the jump and simply climb out.</summary>
    public LevelBuilder SafeGap(float width = GapWidth)
    {
        const float depth = 26f;
        _solids.Add(new Solid(new Box(X, depth, width, GroundDepth - depth)));
        X += width;
        return this;
    }

    public LevelBuilder Platform(float offset, float height, float width)
    {
        _solids.Add(new Solid(new Box(X + offset, -height, width, 10f), OneWay: true));
        return this;
    }

    public LevelBuilder Blade(float offset, float height, float travel = 0f, float periodTicks = 120f)
    {
        _saws.Add(new Saw(new Vector2(X + offset, -height), travel, periodTicks));
        return this;
    }

    public LevelBuilder Coins(float offset, float height, int count, float spacing = 18f)
    {
        for (var i = 0; i < count; i++) _coins.Add(new Vector2(X + offset + i * spacing, -height));
        return this;
    }

    public LevelBuilder Enemy(float offset, EnemyKind kind, float minX, float maxX)
    {
        _enemies.Add(new EnemySpawn(X + offset, kind, minX, maxX));
        return this;
    }

    public LevelBuilder Checkpoint(float offset = 20f)
    {
        _checkpoints.Add(X + offset);
        return this;
    }

    public LevelBuilder Label(string key, float offset = 10f)
    {
        _signs.Add(new Sign(X + offset, key));
        return this;
    }

    public Level Finish(float goalX, float startX = 40f) =>
        new(startX, goalX, [.. _solids], [.. _spikes], [.. _saws], [.. _coins], [.. _enemies], [.. _checkpoints], [.. _signs]);

    /// <summary>The full level for a given set of techniques.</summary>
    public static Level Build(TechniqueSet on)
    {
        var level = new LevelBuilder();
        level.Ground(260f).Coins(20f, 62f, 3).SpikedGap().Ground(46f).Coins(20f, 62f, 3).SpikedGap();
        AddLessons(level, on.Has(Technique.TeachTestTwist));
        AddRoutes(level, on.Has(Technique.RiskReward));
        AddFights(level, on.Has(Technique.TensionRelease));
        return level.Finish(level.X - 60f);
    }

    /// <summary>Short level with only the part that a level technique changes. Used by the demos.</summary>
    public static Level BuildOnly(Technique technique, bool on)
    {
        var level = new LevelBuilder();
        level.Ground(120f);
        switch (technique)
        {
            case Technique.TeachTestTwist: AddLessons(level, on); break;
            case Technique.RiskReward: AddRoutes(level, on); break;
            case Technique.TensionRelease: AddFights(level, on); break;
            default: throw new ArgumentOutOfRangeException(nameof(technique), technique, "Not a level technique.");
        }
        level.Ground(200f);
        return level.Finish(level.X - 60f);
    }

    /// <summary>On: safe jump, dangerous jump, dangerous jump with timing. Off: straight to the hard version.</summary>
    private static void AddLessons(LevelBuilder level, bool taught)
    {
        level.Checkpoint();
        if (taught) level.Label("sign.teach", 60f);
        level.Ground(190f);
        if (taught) level.SafeGap(); else level.SpikedGap(withSaw: true);
        if (taught) level.Label("sign.test", 40f);
        level.Ground(150f).SpikedGap(withSaw: !taught);
        if (taught) level.Label("sign.twist", 40f);
        level.Ground(150f).SpikedGap(withSaw: true);
    }

    /// <summary>On: a safe floor with three coins and a guarded upper path with nine. Off: only the floor.</summary>
    private static void AddRoutes(LevelBuilder level, bool withRisk)
    {
        level.Checkpoint();
        level.Coins(120f, 16f, 3, 110f);
        if (withRisk)
        {
            level.Label("sign.risk", 70f);
            for (var i = 0; i < 3; i++) level.Platform(110f + i * 120f, 54f, 66f).Coins(125f + i * 120f, 74f, 3);
            level.Blade(203f, 100f, 42f, 126f).Blade(323f, 100f, 42f, 110f);
        }
        level.Ground(480f);
    }

    /// <summary>The same eight enemies either way. On: three growing peaks with rest between. Off: an even drip.</summary>
    private static void AddFights(LevelBuilder level, bool paced)
    {
        const float length = 1560f;
        float min = level.X + 60f, max = level.X + length - 140f;
        level.Checkpoint();
        if (paced)
        {
            level.Label("sign.peak", 170f).Enemy(210f, EnemyKind.Grunt, min, max).Enemy(270f, EnemyKind.Grunt, min, max);
            level.Label("sign.rest", 420f).Coins(430f, 16f, 5).Checkpoint(480f);
            level.Label("sign.peak", 650f).Enemy(690f, EnemyKind.Grunt, min, max).Enemy(750f, EnemyKind.Grunt, min, max)
                .Enemy(810f, EnemyKind.Grunt, min, max);
            level.Label("sign.rest", 950f).Coins(960f, 16f, 5).Checkpoint(1010f);
            level.Label("sign.peak", 1170f).Enemy(1210f, EnemyKind.Grunt, min, max).Enemy(1270f, EnemyKind.Brute, min, max)
                .Enemy(1330f, EnemyKind.Grunt, min, max);
        }
        else
        {
            for (var i = 0; i < 8; i++)
                level.Enemy(180f + i * 160f, i == 7 ? EnemyKind.Brute : EnemyKind.Grunt, min, max);
            level.Coins(430f, 16f, 5).Checkpoint(420f).Coins(960f, 16f, 5).Checkpoint(1060f); // halfway between two enemies
        }
        level.Ground(length);
    }
}
