using GameFeelLab.Core;

namespace GameFeelLab.Core.Tests;

/// <summary>Each match-3 demo must show its own technique, and nothing else may differ between the boards.</summary>
public class MatchDemoTests
{
    private static MatchDemo Play(Technique technique, Action<MatchDemo> watch)
    {
        var demo = MatchDemos.Create(technique);
        while (!demo.Finished) { demo.Step(); watch(demo); }
        return demo;
    }

    [Fact]
    public void Every_technique_of_the_room_has_a_demo_and_the_others_have_none()
    {
        foreach (var technique in Enum.GetValues<Technique>())
        {
            if (!MatchBoard.Uses(technique)) { Assert.Throws<ArgumentOutOfRangeException>(() => MatchDemos.Create(technique)); continue; }
            var demo = MatchDemos.Create(technique);
            Assert.Equal(TechniqueSet.None, demo.Off.Techniques);
            Assert.Equal(TechniqueSet.Only(technique), demo.On.Techniques);
        }
    }

    [Fact]
    public void Move_touched_during_the_fall_is_played_only_with_buffering()
    {
        int ignored = 0, saved = 0;
        var demo = Play(Technique.InputBuffering, d =>
        {
            ignored += d.Off.Events.Count(e => e.Kind == MatchEventKind.Ignored);
            if (d.On.HasBufferedMove) saved++;
        });
        Assert.Equal(2, ignored);
        Assert.True(saved > 10, $"the saved move was visible for {saved} ticks");
        Assert.Equal(MatchBoard.MoveCount - 1, demo.Off.MovesLeft);
        Assert.Equal(MatchBoard.MoveCount - 2, demo.On.MovesLeft);
    }

    [Fact]
    public void Matches_freeze_only_with_hit_stop()
    {
        int off = 0, on = 0;
        Play(Technique.HitStop, d => { off += d.Off.FreezeLeft; on += d.On.FreezeLeft; });
        Assert.Equal(0, off);
        Assert.True(on > 0);
    }

    [Fact]
    public void Same_chain_pays_more_with_the_combo_meter()
    {
        int offBest = 1, onBest = 1;
        var demo = Play(Technique.ComboMeter, d => (offBest, onBest) = (Math.Max(offBest, d.Off.Multiplier), Math.Max(onBest, d.On.Multiplier)));
        Assert.Equal(1, offBest);
        Assert.True(onBest >= 4, $"best was x{onBest}");
        Assert.True(demo.On.Score >= demo.Off.Score * 2, $"{demo.On.Score} against {demo.Off.Score}");
    }

    [Fact]
    public void Low_moves_are_announced_only_with_the_warning()
    {
        int off = 0, on = 0;
        Play(Technique.Telegraph, d => { if (d.Off.WarnsLowMoves) off++; if (d.On.WarnsLowMoves) on++; });
        Assert.Equal(0, off);
        Assert.True(on > 60);
    }

    [Theory]
    [InlineData(Technique.SoClose)]
    [InlineData(Technique.InstantRetry)]
    public void Defeat_demos_lose_by_two_pieces(Technique technique)
    {
        var missing = new List<int>();
        Play(technique, d => missing.AddRange(d.On.Events.Concat(d.Off.Events).Where(e => e.Kind == MatchEventKind.Lose).Select(e => e.Value)));
        Assert.True(missing.Count >= 2);
        Assert.All(missing, value => Assert.Equal(2, value));
    }

    [Fact]
    public void Instant_retry_gets_more_tries_in_the_same_time()
    {
        var demo = Play(Technique.InstantRetry, _ => { });
        Assert.True(demo.On.Attempts > demo.Off.Attempts, $"{demo.On.Attempts} against {demo.Off.Attempts}");
        Assert.True(demo.Off.Attempts > 1, "the slow side must come back too");
    }
}
