using GameFeelLab.Core;

namespace GameFeelLab.Core.Tests;

/// <summary>Each demo must really show its technique: something goes differently on the side that has it.</summary>
public class DemoTests
{
    /// <summary>Plays a demo to the end and records what happened on each side.</summary>
    private sealed class Recording
    {
        public readonly List<(int Tick, SimEvent Event)> Off = [], On = [];
        public int OffFrozen, OnFrozen, OffBestCombo = 1, OnBestCombo = 1;
        public readonly Demo Demo;

        public Recording(Technique technique)
        {
            Demo = Demos.Create(technique);
            while (!Demo.Finished)
            {
                Demo.Step();
                Off.AddRange(Demo.Off.Events.Select(e => (Demo.Tick, e)));
                On.AddRange(Demo.On.Events.Select(e => (Demo.Tick, e)));
                if (Demo.Off.FreezeLeft > 0) OffFrozen++;
                if (Demo.On.FreezeLeft > 0) OnFrozen++;
                OffBestCombo = Math.Max(OffBestCombo, Demo.Off.Multiplier);
                OnBestCombo = Math.Max(OnBestCombo, Demo.On.Multiplier);
            }
        }

        public static int Count(List<(int Tick, SimEvent Event)> side, SimEventKind kind) => side.Count(e => e.Event.Kind == kind);
        public static int First(List<(int Tick, SimEvent Event)> side, SimEventKind kind) => side.First(e => e.Event.Kind == kind).Tick;
    }

    [Theory]
    [InlineData(Technique.CoyoteTime)]
    [InlineData(Technique.InputBuffering)]
    public void Forgiven_jump_survives_only_with_the_technique(Technique technique)
    {
        var run = new Recording(technique);
        Assert.True(run.Demo.SameInput);
        Assert.Equal(1, Recording.Count(run.Off, SimEventKind.Death));
        Assert.Equal(0, Recording.Count(run.On, SimEventKind.Death));
    }

    [Fact]
    public void Graze_hurts_only_without_the_forgiving_hurtbox()
    {
        var run = new Recording(Technique.ForgivingHurtbox);
        Assert.Equal(1, Recording.Count(run.Off, SimEventKind.Hurt));
        Assert.Equal(0, Recording.Count(run.On, SimEventKind.Hurt));
    }

    [Fact]
    public void Hit_stop_freezes_only_after_contact()
    {
        var run = new Recording(Technique.HitStop);
        Assert.Equal(0, run.OffFrozen);
        Assert.True(run.OnFrozen > 0);
        Assert.Equal(1, Recording.Count(run.On, SimEventKind.Kill));
    }

    [Fact]
    public void Layered_sound_demo_has_hits_to_listen_to()
    {
        var run = new Recording(Technique.LayeredSound);
        Assert.Equal(3, Recording.Count(run.On, SimEventKind.Kill));
        Assert.Equal(3, Recording.Count(run.Off, SimEventKind.Kill));
    }

    [Fact]
    public void Combo_climbs_and_pays_more()
    {
        var run = new Recording(Technique.ComboMeter);
        Assert.Equal(1, run.OffBestCombo);
        Assert.True(run.OnBestCombo >= 4, $"best combo was {run.OnBestCombo}");
        Assert.True(run.Demo.On.Score > run.Demo.Off.Score);
    }

    [Fact]
    public void Visible_attack_can_be_dodged()
    {
        var run = new Recording(Technique.Telegraph);
        Assert.True(Recording.Count(run.Off, SimEventKind.Hurt) > 0);
        Assert.Equal(0, Recording.Count(run.On, SimEventKind.Hurt));
        Assert.Equal(1, Recording.Count(run.On, SimEventKind.Kill));
    }

    [Fact]
    public void So_close_reports_the_real_progress()
    {
        var world = new Recording(Technique.SoClose).Demo.On;
        var expected = (world.Player.Position.X - world.Level.StartX) / (world.Level.GoalX - world.Level.StartX);
        Assert.Equal(WorldState.Dead, world.State);
        Assert.Equal(expected, world.LastProgress, 3);
        Assert.InRange(world.LastProgress, 0.75f, 0.95f);
    }

    [Fact]
    public void Instant_retry_is_back_in_under_a_second()
    {
        var run = new Recording(Technique.InstantRetry);
        int Wait(List<(int, SimEvent)> side) => Recording.First(side, SimEventKind.Respawn) - Recording.First(side, SimEventKind.Death);
        Assert.InRange(Wait(run.On), 1, 59);
        Assert.True(Wait(run.Off) >= 150);
        Assert.Equal(WorldState.Won, run.Demo.On.State);
    }

    [Fact]
    public void Risky_route_pays_three_times_more()
    {
        var run = new Recording(Technique.RiskReward);
        Assert.Equal(3, run.Demo.Off.CoinCount);
        Assert.True(run.Demo.On.CoinCount >= 9, $"coins {run.Demo.On.CoinCount}");
    }

    [Theory]
    [InlineData(Technique.TeachTestTwist)]
    [InlineData(Technique.TensionRelease)]
    public void Level_demo_can_be_finished_with_the_technique(Technique technique) =>
        Assert.True(Recording.Count(new Recording(technique).On, SimEventKind.Win) > 0);

    [Fact]
    public void Demos_always_play_out_the_same_way()
    {
        foreach (var technique in Enum.GetValues<Technique>())
        {
            Recording first = new(technique), second = new(technique);
            Assert.Equal(first.Off, second.Off);
            Assert.Equal(first.On, second.On);
        }
    }
}
