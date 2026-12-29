using GameFeelLab.Core;

namespace GameFeelLab.Core.Tests;

public class MatchBoardTests
{
    private const int Seed = 7;

    private static void Tap(MatchBoard board, (Cell From, Cell To) move) { board.Step(move.From); board.Step(move.To); }

    private static void Settle(MatchBoard board)
    {
        for (var i = 0; i < 2000 && board.State is not (MatchState.Idle or MatchState.Won or MatchState.Lost); i++) board.Step(null);
    }

    private static MatchBoard PlayToTheEnd(TechniqueSet techniques, int seed)
    {
        var board = new MatchBoard(techniques, seed);
        while (board.State is not (MatchState.Won or MatchState.Lost)) { Tap(board, board.LegalMoves().First()); Settle(board); }
        return board;
    }

    [Fact]
    public void Every_piece_that_matches_leaves_together()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var board = new MatchBoard(TechniqueSet.None, seed);
            for (var move = 0; move < 5 && board.State == MatchState.Idle; move++)
            {
                Tap(board, board.LegalMoves().First());
                while (board.State is not (MatchState.Idle or MatchState.Won or MatchState.Lost))
                {
                    board.Step(null);
                    if (board.State == MatchState.Popping && board.StateTick == 0) AssertNoPieceLeftOut(board);
                }
            }
        }
    }

    /// <summary>A line of three or more equal pieces must be popping as a whole, all of them landed.</summary>
    private static void AssertNoPieceLeftOut(MatchBoard board)
    {
        for (var y = 0; y < MatchBoard.Height; y++)
            for (var x = 0; x < MatchBoard.Width - 2; x++)
            {
                Cell[] line = [new(x, y), new(x + 1, y), new(x + 2, y)];
                if (line.Any(c => board.KindAt(c) != board.KindAt(line[0]))) continue;
                Assert.All(line, c => { Assert.True(board.IsPopping(c)); Assert.Equal(0f, board.HeightAt(c)); });
            }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Move_made_while_pieces_fall_is_kept_only_with_buffering(bool on)
    {
        var board = new MatchBoard(on ? TechniqueSet.Only(Technique.InputBuffering) : TechniqueSet.None, Seed);
        Tap(board, board.LegalMoves().First());
        while (board.State != MatchState.Falling) board.Step(null);
        Tap(board, (new Cell(0, 0), new Cell(1, 0)));
        Assert.Equal(on, board.HasBufferedMove);
        Settle(board);
        board.Step(null);
        Assert.Equal(on, board.State == MatchState.Swapping);
    }

    [Fact]
    public void Useless_swap_goes_back_and_costs_nothing()
    {
        var board = new MatchBoard(TechniqueSet.None, Seed);
        var legal = board.LegalMoves().ToHashSet();
        var useless = Enumerable.Range(0, 6).Select(x => (From: new Cell(x, 0), To: new Cell(x + 1, 0))).First(m => !legal.Contains(m));
        var before = board.KindAt(useless.From);
        Tap(board, useless);
        Settle(board);
        Assert.Equal(MatchBoard.MoveCount, board.MovesLeft);
        Assert.Equal(before, board.KindAt(useless.From));
    }

    [Fact]
    public void Chain_reactions_pay_more_with_the_combo_meter()
    {
        int Total(TechniqueSet set) => Enumerable.Range(0, 20).Sum(seed => PlayToTheEnd(set, seed).Score);
        Assert.True(Total(TechniqueSet.Only(Technique.ComboMeter)) > Total(TechniqueSet.None));
    }

    [Theory]
    [InlineData(true, 30)]
    [InlineData(false, 152)]
    public void Retry_brings_back_the_same_board(bool instant, int atMostTicks)
    {
        var set = instant ? TechniqueSet.Only(Technique.InstantRetry) : TechniqueSet.None;
        var seed = Enumerable.Range(0, 200).First(s => PlayToTheEnd(set, s).State == MatchState.Lost);
        var fresh = new MatchBoard(set, seed);
        var board = PlayToTheEnd(set, seed);
        Assert.True(board.GoalLeft > 0);
        var ticks = 0;
        while (board.State == MatchState.Lost) { board.Step(null, restart: true); ticks++; }
        Assert.InRange(ticks, 1, atMostTicks);
        for (var x = 0; x < MatchBoard.Width; x++) Assert.Equal(fresh.KindAt(new Cell(x, 3)), board.KindAt(new Cell(x, 3)));
        Assert.Equal(MatchBoard.MoveCount, board.MovesLeft);
    }

    [Fact]
    public void Both_results_happen()
    {
        var results = Enumerable.Range(0, 60).Select(seed => PlayToTheEnd(TechniqueSet.None, seed).State).ToHashSet();
        Assert.Contains(MatchState.Won, results);
        Assert.Contains(MatchState.Lost, results);
    }

    [Fact]
    public void Bot_makes_more_moves_when_the_board_listens()
    {
        int Moves(TechniqueSet set)
        {
            var board = new MatchBoard(set, Seed);
            var bot = new MatchBot();
            for (var i = 0; i < 480; i++) board.Step(bot.Decide(board));
            return MatchBoard.MoveCount - board.MovesLeft;
        }
        Assert.True(Moves(TechniqueSet.None) > 0);
        Assert.True(Moves(TechniqueSet.Only(Technique.InputBuffering)) >= Moves(TechniqueSet.None));
    }
}
