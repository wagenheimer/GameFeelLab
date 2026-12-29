namespace GameFeelLab.Core;

/// <summary>
/// A short scene that shows one technique: the same situation without it and with it. Demos feed the
/// split screen, the video captures and the tests, so what is recorded is also what is verified.
/// </summary>
public sealed class Demo
{
    private readonly Func<World, InputFrame> _playOff;
    private readonly Func<World, InputFrame> _playOn;

    internal Demo(Technique technique, Level off, Level on, int ticks, bool sameInput,
        Func<World, InputFrame> playOff, Func<World, InputFrame> playOn, TechniqueSet both = default)
    {
        Technique = technique;
        Ticks = ticks;
        SameInput = sameInput;
        Off = new World(off, both);
        On = new World(on, both.Toggle(technique));
        _playOff = playOff;
        _playOn = playOn;
    }

    public Technique Technique { get; }
    public World Off { get; }
    public World On { get; }
    public int Ticks { get; }
    public int Tick { get; private set; }
    public bool Finished => Tick >= Ticks;

    /// <summary>True when both sides receive exactly the same presses on the same ticks.</summary>
    public bool SameInput { get; }

    public void Step()
    {
        Tick++;
        Off.Step(_playOff(Off));
        On.Step(_playOn(On));
    }
}

public static class Demos
{
    public static Demo Create(Technique technique) => technique switch
    {
        Technique.CoyoteTime => Coyote(),
        Technique.InputBuffering => Buffer(),
        Technique.ForgivingHurtbox => Hurtbox(),
        Technique.HitStop => Fight(technique, 1, 150),
        Technique.LayeredSound => Fight(technique, 3, 300),
        Technique.ComboMeter => Fight(technique, 5, 480),
        Technique.Telegraph => Telegraph(),
        Technique.SoClose => SoClose(),
        Technique.InstantRetry => Retry(),
        Technique.RiskReward => LevelDemo(technique, 480),
        Technique.TeachTestTwist => LevelDemo(technique, 900),
        Technique.TensionRelease => Pacing(),
        _ => throw new ArgumentOutOfRangeException(nameof(technique), technique, null),
    };

    /// <summary>Jump pressed three ticks (50 ms) after running off the ledge.</summary>
    private static Demo Coyote()
    {
        var level = new LevelBuilder().Ground(240f).SpikedGap().Ground(420f).Finish(700f);
        var left = FirstTick(level, _ => Right(), world => !world.Player.Grounded);
        return Scripted(Technique.CoyoteTime, level, 210, left + 3);
    }

    /// <summary>Second jump pressed four ticks (67 ms) before landing on a small island.</summary>
    private static Demo Buffer()
    {
        var level = new LevelBuilder().Ground(240f).SpikedGap().Ground(40f).SpikedGap().Ground(420f).Finish(820f);
        var first = FirstTick(level, _ => Right(), world => world.Player.Position.X >= 243f);
        var landed = FirstTick(level, world => JumpAt(world, first), world => world.Tick > first + 5 && world.Player.Grounded);
        return Scripted(Technique.InputBuffering, level, 240, first, landed - 4);
    }

    /// <summary>A blade whose edge crosses the hair of the drawing, not the head.</summary>
    private static Demo Hurtbox()
    {
        var level = new LevelBuilder().Blade(300f, 42f).Ground(700f).Finish(660f);
        return Scripted(Technique.ForgivingHurtbox, level, 210);
    }

    private static Demo Fight(Technique technique, int enemies, int ticks)
    {
        var builder = new LevelBuilder();
        for (var i = 0; i < enemies; i++) builder.Enemy(220f + i * 95f, EnemyKind.Grunt, 20f, 1100f);
        var level = builder.Ground(1200f).Finish(1150f);
        return Played(technique, level, level, ticks, new Bot(), new Bot());
    }

    private static Demo Telegraph()
    {
        var level = new LevelBuilder().Enemy(260f, EnemyKind.Grunt, 20f, 700f).Ground(760f).Finish(720f);
        return Played(Technique.Telegraph, level, level, 270, new Bot(FightStyle.Patient), new Bot(FightStyle.Patient));
    }

    /// <summary>Loses close to the end, so there is something worth showing.</summary>
    private static Demo SoClose()
    {
        var level = new LevelBuilder().Ground(560f).SpikedGap().Ground(120f).Finish(690f);
        return Scripted(Technique.SoClose, level, 390);
    }

    /// <summary>Falls once, then jumps properly. The difference is how long the second try takes to begin.</summary>
    private static Demo Retry()
    {
        var level = new LevelBuilder().Ground(300f).Checkpoint().Ground(160f).SpikedGap().Ground(300f).Finish(720f);
        return new Demo(Technique.InstantRetry, level, level, 540, false, FallOnce(), FallOnce());
    }

    private static Func<World, InputFrame> FallOnce()
    {
        var bot = new Bot();
        return world => world.Attempts == 1 && world.State == WorldState.Playing ? Right() : bot.Decide(world);
    }

    private static Demo LevelDemo(Technique technique, int ticks) => Played(
        technique, LevelBuilder.BuildOnly(technique, false), LevelBuilder.BuildOnly(technique, true), ticks,
        new Bot(), new Bot(takesRisks: technique == Technique.RiskReward));

    /// <summary>
    /// This one compares pacing, not difficulty, so both sides get the help that makes the fights fair.
    /// </summary>
    private static Demo Pacing()
    {
        var both = TechniqueSet.Only(Technique.Telegraph).Toggle(Technique.InstantRetry).Toggle(Technique.ForgivingHurtbox);
        return new Demo(Technique.TensionRelease, LevelBuilder.BuildOnly(Technique.TensionRelease, false),
            LevelBuilder.BuildOnly(Technique.TensionRelease, true), 1500, false, new Bot().Decide, new Bot().Decide, both);
    }

    private static Demo Played(Technique technique, Level off, Level on, int ticks, Bot offBot, Bot onBot) =>
        new(technique, off, on, ticks, false, offBot.Decide, onBot.Decide);

    /// <summary>Runs right the whole time and presses jump on the given ticks, on both sides.</summary>
    private static Demo Scripted(Technique technique, Level level, int ticks, params int[] jumps)
    {
        InputFrame Play(World world) => world.State == WorldState.Playing ? JumpAt(world, jumps) : default;
        return new Demo(technique, level, level, ticks, true, Play, Play);
    }

    private static InputFrame Right() => new(1f);

    /// <summary>The input for the tick about to run (world.Tick counts the ones already done).</summary>
    private static InputFrame JumpAt(World world, params int[] jumps)
    {
        var tick = world.Tick + 1;
        var held = jumps.Any(jump => tick >= jump && tick < jump + 24);
        return new InputFrame(1f, held, jumps.Contains(tick));
    }

    /// <summary>Plays with every technique off and returns the first tick where something is true.</summary>
    private static int FirstTick(Level level, Func<World, InputFrame> play, Func<World, bool> happened)
    {
        var world = new World(level, TechniqueSet.None);
        while (world.Tick < 600)
        {
            world.Step(play(world));
            if (happened(world)) return world.Tick;
        }
        throw new InvalidOperationException("The demo never reached the moment it needs.");
    }
}
