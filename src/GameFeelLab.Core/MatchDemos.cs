namespace GameFeelLab.Core;

/// <summary>
/// One technique in the match-3, on two equal boards that differ only in it. Like the action demos, these feed the
/// split screen, the captures and the tests.
/// </summary>
public sealed class MatchDemo
{
    private readonly Func<MatchBoard, Cell?> _play;

    internal MatchDemo(Technique technique, MatchPosition position, int ticks, Func<MatchBoard, Cell?> play)
    {
        Technique = technique;
        Ticks = ticks;
        Off = position.Create(TechniqueSet.None);
        On = position.Create(TechniqueSet.Only(technique));
        _play = play;
    }

    public Technique Technique { get; }
    public MatchBoard Off { get; }
    public MatchBoard On { get; }
    public int Ticks { get; }
    public int Tick { get; private set; }
    public bool Finished => Tick >= Ticks;

    public void Step()
    {
        Tick++;
        Off.Step(_play(Off));
        On.Step(_play(On));
    }
}

/// <summary>A board to start from. The same values always give the same game.</summary>
internal readonly record struct MatchPosition(int Seed, int Moves = MatchBoard.MoveCount, int Goal = MatchBoard.GoalCount)
{
    public MatchBoard Create(TechniqueSet techniques) => new(techniques, Seed, moves: Moves, goal: Goal);
}

public static class MatchDemos
{
    // A hand that can be followed: it waits, touches the first piece and then the second. In ticks.
    private const int FirstTouch = 24, SecondTouch = 40;

    private const int LongChain = 4;     // waves in the combo demo
    private const int MissingPieces = 2; // left to collect when the defeat demos end
    private const int SeedsToSearch = 2000;

    public static MatchDemo Create(Technique technique) => technique switch
    {
        Technique.InputBuffering => Buffer(),
        Technique.HitStop => new MatchDemo(technique, new MatchPosition(5), 300, PlayBest),
        Technique.LayeredSound => new MatchDemo(technique, new MatchPosition(5), 300, PlayBest),
        Technique.ComboMeter => Combo(),
        // One move before the warning, so it is seen turning on.
        Technique.Telegraph => new MatchDemo(technique, new MatchPosition(5, Moves: 4), 420, PlayBest),
        Technique.SoClose => Defeat(technique, 330),
        Technique.InstantRetry => Defeat(technique, 480),
        _ => throw new ArgumentOutOfRangeException(nameof(technique), technique, "This technique is not used in the match-3."),
    };

    /// <summary>The second move is touched while the pieces of the first one are still falling.</summary>
    private static MatchDemo Buffer()
    {
        var position = new MatchPosition(5);
        var board = position.Create(TechniqueSet.None);
        var first = Best(board);
        var falling = 0;
        while (board.State != MatchState.Idle || board.MovesLeft == MatchBoard.MoveCount)
        {
            board.Step(PlayBest(board));
            if (falling == 0 && board.State == MatchState.Falling) falling = board.Tick;
        }
        var second = Best(board); // a good move on the settled board, so the only question is whether it was heard

        return new MatchDemo(Technique.InputBuffering, position, 300, b =>
            b.Tick + 1 == FirstTouch ? first.From
            : b.Tick + 1 == SecondTouch ? first.To
            : b.Tick + 1 == falling + 1 ? second.From
            : b.Tick + 1 == falling + 9 ? second.To
            : null);
    }

    /// <summary>A single move that starts a long chain reaction.</summary>
    private static MatchDemo Combo()
    {
        foreach (var (position, move) in Openings())
        {
            var waves = 0;
            RunMove(position, move, board => waves = Math.Max(waves, board.Cascade));
            if (waves >= LongChain) return new MatchDemo(Technique.ComboMeter, position, 480, board => PlayOnce(board, move));
        }
        throw new InvalidOperationException("No chain reaction found for the combo demo.");
    }

    /// <summary>One last move that is not enough, by very little. The rest is what the game does about it.</summary>
    private static MatchDemo Defeat(Technique technique, int ticks)
    {
        foreach (var (position, move) in Openings())
        {
            var before = MatchBoard.GoalCount;
            var collected = before - RunMove(position, move, _ => { }).GoalLeft;
            if (collected < 3) continue; // the last move should help, so the loss is a real near miss
            var last = position with { Moves = 1, Goal = collected + MissingPieces };
            return new MatchDemo(technique, last, ticks, board =>
                board.State == MatchState.Lost ? Impatient(board) : PlayWhenReady(board, move));
        }
        throw new InvalidOperationException("No near miss found for the defeat demos.");
    }

    /// <summary>The best first move of many boards, always in the same order.</summary>
    private static IEnumerable<(MatchPosition Position, (Cell From, Cell To) Move)> Openings()
    {
        for (var seed = 0; seed < SeedsToSearch; seed++)
        {
            var position = new MatchPosition(seed);
            yield return (position, Best(position.Create(TechniqueSet.None)));
        }
    }

    private static MatchBoard RunMove(MatchPosition position, (Cell From, Cell To) move, Action<MatchBoard> watch)
    {
        var board = position.Create(TechniqueSet.None);
        do
        {
            board.Step(PlayWhenReady(board, move));
            watch(board);
        }
        while (board.State != MatchState.Idle || board.MovesLeft == position.Moves);
        return board;
    }

    /// <summary>Goal pieces first. The order of the moves is fixed, so the choice is always the same.</summary>
    private static (Cell From, Cell To) Best(MatchBoard board) => board.LegalMoves()
        .OrderByDescending(m => board.KindAt(m.From) == MatchBoard.GoalKind || board.KindAt(m.To) == MatchBoard.GoalKind).First();

    private static Cell? PlayBest(MatchBoard board) => board.State == MatchState.Idle ? PlayWhenReady(board, Best(board)) : null;

    private static Cell? PlayOnce(MatchBoard board, (Cell From, Cell To) move) =>
        board.MovesLeft == MatchBoard.MoveCount ? PlayWhenReady(board, move) : null;

    private static Cell? PlayWhenReady(MatchBoard board, (Cell From, Cell To) move)
    {
        if (board.State != MatchState.Idle) return null;
        if (board.StateTick == FirstTouch) return move.From;
        return board.StateTick == SecondTouch ? move.To : null;
    }

    /// <summary>Taps about six times a second until the game comes back.</summary>
    private static Cell? Impatient(MatchBoard board) => board.Tick % 10 == 0 ? new Cell(0, 0) : null;
}
