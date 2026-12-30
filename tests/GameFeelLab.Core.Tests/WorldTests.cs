using GameFeelLab.Core;

namespace GameFeelLab.Core.Tests;

public class WorldTests
{
    private static readonly Level Flat = new LevelBuilder().Ground(2000f).Finish(1900f);

    private static List<SimEvent> Run(World world, int ticks, Func<World, InputFrame> play)
    {
        var events = new List<SimEvent>();
        for (var i = 0; i < ticks; i++) { world.Step(play(world)); events.AddRange(world.Events); }
        return events;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4095)]
    public void Full_level_can_be_finished(int bits)
    {
        var world = new World(LevelBuilder.Build(new TechniqueSet(bits)), new TechniqueSet(bits));
        var bot = new Bot();
        var events = Run(world, 60 * 240, bot.Decide);
        Assert.Contains(events, e => e.Kind == SimEventKind.Win);
    }

    [Fact]
    public void Level_techniques_keep_the_same_enemies()
    {
        var off = LevelBuilder.Build(TechniqueSet.None);
        var on = LevelBuilder.Build(TechniqueSet.All);
        Assert.Equal(8, off.Enemies.Count);
        Assert.Equal(off.Enemies.Select(e => e.Kind).Order(), on.Enemies.Select(e => e.Kind).Order());
        Assert.Equal(off.GoalX, on.GoalX);
    }

    [Fact]
    public void One_press_never_gives_two_jumps()
    {
        var world = new World(Flat, TechniqueSet.All);
        var events = Run(world, 120, w => new InputFrame(0f, w.Tick < 30, w.Tick == 5));
        Assert.Single(events, e => e.Kind == SimEventKind.Jump);
    }

    [Fact]
    public void Old_press_is_forgotten()
    {
        // Pressed right after take-off, long before landing.
        var world = new World(Flat, TechniqueSet.Only(Technique.InputBuffering));
        var events = Run(world, 120, w => new InputFrame(0f, true, w.Tick is 5 or 12));
        Assert.Single(events, e => e.Kind == SimEventKind.Jump);
    }

    [Fact]
    public void Press_during_hit_stop_is_kept()
    {
        var level = new LevelBuilder().Enemy(80f, EnemyKind.Brute, 80f, 80f).Ground(500f).Finish(480f);
        var world = new World(level, TechniqueSet.Only(Technique.HitStop));
        var pressed = false;
        var events = Run(world, 40, w =>
        {
            var press = w.FreezeLeft > 0 && !pressed;
            pressed |= press;
            return new InputFrame(0f, press, press, w.Tick == 0);
        });
        Assert.True(pressed);
        Assert.Contains(events, e => e.Kind == SimEventKind.Jump);
    }

    [Fact]
    public void Repeating_one_move_does_not_sustain_the_combo()
    {
        var level = new LevelBuilder().Enemy(80f, EnemyKind.Brute, 80f, 80f).Ground(500f).Finish(480f);
        var tuning = new Tuning { MaxHealth = 99, ComboTicks = 60, WindupTicks = 9999 };
        var world = new World(level, new TechniqueSet(0).Toggle(Technique.ComboMeter).Toggle(Technique.Telegraph), tuning);
        var best = 1;
        var events = Run(world, 90, w => { best = Math.Max(best, w.Multiplier); return new InputFrame(AttackPressed: w.Tick % 20 == 0); });
        Assert.Equal(3, best);
        Assert.Contains(events, e => e.Kind == SimEventKind.ComboLost);
    }

    [Fact]
    public void Direct_hit_still_counts_with_the_forgiving_hurtbox()
    {
        var level = new LevelBuilder().Blade(200f, 16f).Ground(600f).Finish(580f);
        var world = new World(level, TechniqueSet.All);
        Assert.Contains(Run(world, 90, _ => new InputFrame(1f)), e => e.Kind == SimEventKind.Hurt);
    }

    [Fact]
    public void Retry_restores_the_challenge_but_keeps_what_was_earned_before_the_checkpoint()
    {
        var level = new LevelBuilder().Coins(80f, 16f, 1).Ground(200f).Checkpoint().Coins(60f, 16f, 1).Ground(160f)
            .SpikedGap().Ground(200f).Finish(600f);
        var world = new World(level, TechniqueSet.Only(Technique.InstantRetry));
        Run(world, 400, w => w.State == WorldState.Dead ? new InputFrame(JumpPressed: true) : new InputFrame(w.Attempts == 1 ? 1f : 0f));
        Assert.Equal(2, world.Attempts);
        Assert.Equal(1, world.CoinCount);
        Assert.Equal(10, world.Score);
        Assert.Equal(220f, world.Player.Position.X);
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void Coyote_time_lasts_as_long_as_the_tuning_says(int ticksInTheAir, bool jumps)
    {
        var level = new LevelBuilder().Ground(200f).SpikedGap(width: 300f).Ground(100f).Finish(580f);
        var world = new World(level, TechniqueSet.Only(Technique.CoyoteTime));
        var air = 0;
        var events = Run(world, 90, w =>
        {
            // The tick about to run is one more tick without a floor.
            air = w.Player.Grounded ? 0 : air + 1;
            return new InputFrame(1f, true, air == ticksInTheAir);
        });
        Assert.Equal(jumps, events.Any(e => e.Kind == SimEventKind.Jump));
    }

    /// <summary>One weak enemy that is killed before the checkpoint although it was born after it.</summary>
    [Fact]
    public void Kill_and_coin_saved_at_the_checkpoint_do_not_come_back()
    {
        var level = new LevelBuilder().Enemy(95f, EnemyKind.Grunt, 20f, 120f).Coins(40f, 16f, 1).Checkpoint(90f)
            .Ground(260f).SpikedGap().Ground(200f).Finish(500f);
        var world = new World(level, TechniqueSet.Only(Technique.InstantRetry), new Tuning { MaxHealth = 9 });
        Run(world, 600, w => w.Attempts > 1 ? default
            : w.State == WorldState.Dead ? new InputFrame(JumpPressed: true)
            : w.Enemies[0].Alive ? new InputFrame(0f, AttackPressed: w.Tick % 20 == 0) : new InputFrame(1f));
        Assert.Equal(2, world.Attempts);
        Assert.False(world.Enemies[0].Alive);
        Assert.Equal(60, world.Score);
        Assert.Equal(1, world.CoinCount);
    }

    [Fact]
    public void Checkpoints_are_never_next_to_an_enemy()
    {
        foreach (var bits in new[] { 0, TechniqueSet.All.Bits })
        {
            var level = LevelBuilder.Build(new TechniqueSet(bits));
            foreach (var checkpoint in level.Checkpoints)
                Assert.All(level.Enemies, e => Assert.True(Math.Abs(e.X - checkpoint) >= 75f, $"{checkpoint} and {e.X}"));
        }
    }

    [Fact]
    public void New_run_after_a_win_starts_without_the_old_combo()
    {
        var level = new LevelBuilder().Enemy(80f, EnemyKind.Brute, 80f, 80f).Ground(300f).Finish(130f);
        var world = new World(level, TechniqueSet.All.Toggle(Technique.HitStop), new Tuning { ComboTicks = 600, MaxHealth = 9 });
        Run(world, 400, w => w.Attempts > 1 ? default
            : w.State == WorldState.Won ? new InputFrame(JumpPressed: true)
            : w.Multiplier == 1 ? new InputFrame(AttackPressed: true) : new InputFrame(1f));
        Assert.Equal(2, world.Attempts);
        Assert.Equal(1, world.Multiplier);
    }

    [Fact]
    public void Swing_that_hits_two_enemies_is_one_move()
    {
        var level = new LevelBuilder().Enemy(75f, EnemyKind.Brute, 75f, 75f).Enemy(80f, EnemyKind.Brute, 80f, 80f).Ground(500f).Finish(480f);
        var world = new World(level, TechniqueSet.Only(Technique.ComboMeter));
        Run(world, 8, w => new InputFrame(AttackPressed: w.Tick == 0));
        Assert.All(world.Enemies, e => Assert.Equal(4, e.Health));
        Assert.Equal(2, world.Multiplier);
    }

    [Fact]
    public void Blades_stop_during_hit_stop()
    {
        var level = new LevelBuilder().Enemy(80f, EnemyKind.Brute, 80f, 80f).Ground(500f).Finish(480f);
        var world = new World(level, TechniqueSet.Only(Technique.HitStop));
        Run(world, 10 + world.Tuning.HitStopTicks, w => new InputFrame(AttackPressed: w.Tick == 0)); // the whole freeze fits
        Assert.Equal(world.Tuning.HitStopTicks, world.Tick - world.Clock);
    }

    [Fact]
    public void Hit_on_the_player_takes_the_coyote_jump_away()
    {
        var level = new LevelBuilder().Blade(70f, 16f).Ground(500f).Finish(480f);
        var world = new World(level, TechniqueSet.Only(Technique.CoyoteTime));
        var hurt = false;
        var events = Run(world, 40, w =>
        {
            var press = !hurt && w.Events.Any(e => e.Kind == SimEventKind.Hurt);
            hurt |= press;
            return new InputFrame(1f, true, press);
        });
        Assert.True(hurt);
        Assert.DoesNotContain(events, e => e.Kind == SimEventKind.Jump);
    }
}
