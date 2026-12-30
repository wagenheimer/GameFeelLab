namespace GameFeelLab.Core;

public readonly record struct Cell(int X, int Y)
{
    public bool IsNextTo(Cell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y) == 1;
}

public enum MatchState { Idle, Swapping, SwappingBack, Popping, Falling, Won, Lost }

public enum MatchEventKind { Select, Swap, Refuse, Pop, Settle, LowMoves, Win, Lose, Restart, Shuffle, Ignored }

public readonly record struct MatchEvent(MatchEventKind Kind, Cell Cell = default, int Value = 0);

/// <summary>
/// Small match-3 that reuses the ideas of the action room. A match is only searched for once every piece
/// has landed, so an equal piece that is still falling can never be left out of its own group.
/// </summary>
public sealed class MatchBoard
{
    public const int Width = 7;
    public const int Height = 7;
    public const int Kinds = 5;

    /// <summary>The piece the player has to collect.</summary>
    public const int GoalKind = 0;
    public const int GoalCount = 18;
    public const int MoveCount = 12;

    public const int SwapTicks = 10;
    public const int PopTicks = 14;
    private const int LowMoves = 3;
    private const float FallAcceleration = 0.022f; // cells per tick²
    private const int Empty = -1;

    private readonly int[,] _kinds = new int[Width, Height];
    private readonly float[,] _heights = new float[Width, Height];
    private readonly bool[,] _popping = new bool[Width, Height];
    private readonly List<MatchEvent> _events = [];
    private readonly int _seed, _startMoves, _startGoal;
    private Random _random;
    private float _fallSpeed;
    private (Cell From, Cell To)? _buffered;
    private bool _retryRequested;

    /// <param name="moves">Moves at the start. Demos begin near the end, where some techniques show.</param>
    /// <param name="goal">Goal pieces still missing at the start.</param>
    public MatchBoard(TechniqueSet techniques, int seed, Tuning? tuning = null, int moves = MoveCount, int goal = GoalCount)
    {
        (MovesLeft, GoalLeft) = (_startMoves, _startGoal) = (moves, goal);
        Techniques = techniques;
        Tuning = tuning ?? new Tuning();
        _seed = seed;
        _random = new Random(seed);
        Fill();
    }

    /// <summary>The techniques that make sense in this room. The others need a character or a level.</summary>
    public static readonly TechniqueSet Used = new[]
    {
        Technique.InputBuffering, Technique.HitStop, Technique.LayeredSound, Technique.ComboMeter, Technique.Telegraph,
        Technique.SoClose, Technique.InstantRetry,
    }.Aggregate(TechniqueSet.None, (set, technique) => set.Plus(TechniqueSet.Only(technique)));

    public static bool Uses(Technique technique) => Used.Has(technique);

    public TechniqueSet Techniques { get; set; }
    public Tuning Tuning { get; }
    public IReadOnlyList<MatchEvent> Events => _events;
    public MatchState State { get; private set; }
    public int StateTick { get; private set; }
    public int Tick { get; private set; }
    public int FreezeLeft { get; private set; }
    public int MovesLeft { get; private set; }
    public int GoalLeft { get; private set; }
    public int Score { get; private set; }
    public int Attempts { get; private set; } = 1;
    public int PopCount { get; private set; }
    public DefeatPhase Defeat { get; private set; }

    /// <summary>Which wave of the current chain reaction this is, starting at 1.</summary>
    public int Cascade { get; private set; }

    public int Multiplier => Techniques.Has(Technique.ComboMeter) ? Math.Max(1, Cascade) : 1;
    public Cell? Selected { get; private set; }
    public (Cell From, Cell To) Swap { get; private set; }
    public bool HasBufferedMove => _buffered is not null;
    public (Cell From, Cell To)? BufferedMove => _buffered;

    /// <summary>Points paid by the last wave, multiplier included.</summary>
    public int LastPoints { get; private set; }

    /// <summary>Whether the last wave had more than three pieces, which makes it a heavy hit.</summary>
    public bool LastPopWasBig { get; private set; }

    /// <summary>Telegraph in this room: warn before the moves run out, while there is time to change plans.</summary>
    public bool WarnsLowMoves => Techniques.Has(Technique.Telegraph) && MovesLeft <= LowMoves && State < MatchState.Won;

    public int KindAt(Cell cell) => _kinds[cell.X, cell.Y];

    /// <summary>How many cells above its place the piece still is.</summary>
    public float HeightAt(Cell cell) => _heights[cell.X, cell.Y];

    public bool IsPopping(Cell cell) => _popping[cell.X, cell.Y];

    /// <param name="pick">Cell touched on this tick, if any. Two neighbours in a row make a swap.</param>
    public void Step(Cell? pick, bool restart = false)
    {
        _events.Clear();
        Tick++;
        if (State is MatchState.Won or MatchState.Lost) { StepEnd(pick is not null || restart); return; }

        if (pick is { } cell && Contains(cell)) Pick(cell);
        if (FreezeLeft > 0) { FreezeLeft--; return; }

        StateTick++;
        switch (State)
        {
            case MatchState.Idle:
                if (_buffered is { } move) { _buffered = null; BeginSwap(move.From, move.To); }
                break;
            case MatchState.Swapping when StateTick >= SwapTicks:
                Exchange(Swap.From, Swap.To);
                if (BeginPop(1)) { MovesLeft--; WarnMoves(); break; }
                Exchange(Swap.From, Swap.To);
                _events.Add(new MatchEvent(MatchEventKind.Refuse, Swap.To));
                SetState(MatchState.SwappingBack);
                break;
            case MatchState.SwappingBack when StateTick >= SwapTicks:
                SetState(MatchState.Idle);
                break;
            case MatchState.Popping when StateTick >= PopTicks:
                Drop();
                break;
            case MatchState.Falling:
                StepFall();
                break;
        }
    }

    /// <summary>Every swap that would make a match right now.</summary>
    public IEnumerable<(Cell From, Cell To)> LegalMoves()
    {
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var from = new Cell(x, y);
                foreach (var to in new[] { new Cell(x + 1, y), new Cell(x, y + 1) })
                {
                    if (!Contains(to)) continue;
                    Exchange(from, to);
                    var matches = IsInMatch(from) || IsInMatch(to);
                    Exchange(from, to);
                    if (matches) yield return (from, to);
                }
            }
    }

    public static bool Contains(Cell cell) => cell.X is >= 0 and < Width && cell.Y is >= 0 and < Height;

    private void SetState(MatchState state)
    {
        State = state;
        StateTick = 0;
    }

    private void Pick(Cell cell)
    {
        var busy = State != MatchState.Idle;
        // Without buffering, touching the board while pieces move does nothing. The event only lets the screen say so.
        if (busy && !Techniques.Has(Technique.InputBuffering)) { _events.Add(new MatchEvent(MatchEventKind.Ignored, cell)); return; }

        if (Selected is not { } first || !first.IsNextTo(cell))
        {
            Selected = Selected == cell ? null : cell;
            _events.Add(new MatchEvent(MatchEventKind.Select, cell));
            return;
        }

        Selected = null;
        if (busy) _buffered = (first, cell); // runs as soon as the board settles; only the last one is kept
        else BeginSwap(first, cell);
    }

    private void BeginSwap(Cell from, Cell to)
    {
        Swap = (from, to);
        Cascade = 0;
        SetState(MatchState.Swapping);
        _events.Add(new MatchEvent(MatchEventKind.Swap, to));
    }

    private void WarnMoves()
    {
        if (WarnsLowMoves) _events.Add(new MatchEvent(MatchEventKind.LowMoves, default, MovesLeft));
    }

    /// <summary>Marks every matched piece. Returns false when there is none.</summary>
    private bool BeginPop(int cascade)
    {
        var count = 0;
        var middle = default(Cell);
        foreach (var cell in Cells())
        {
            if (!IsInMatch(cell)) continue;
            _popping[cell.X, cell.Y] = true;
            count++;
            middle = cell;
            if (KindAt(cell) == GoalKind) GoalLeft = Math.Max(0, GoalLeft - 1);
        }
        if (count == 0) return false;

        Cascade = cascade;
        PopCount++;
        LastPoints = count * 10 * Multiplier;
        LastPopWasBig = count > 3;
        Score += LastPoints;
        SetState(MatchState.Popping);
        _events.Add(new MatchEvent(MatchEventKind.Pop, middle, count));
        if (Techniques.Has(Technique.HitStop)) FreezeLeft = LastPopWasBig ? Tuning.HeavyHitStopTicks : Tuning.HitStopTicks;
        return true;
    }

    private void Drop()
    {
        for (var x = 0; x < Width; x++)
        {
            var target = Height - 1;
            for (var y = Height - 1; y >= 0; y--)
            {
                if (_popping[x, y]) { _popping[x, y] = false; continue; }
                _kinds[x, target] = _kinds[x, y];
                _heights[x, target] = target - y;
                target--;
            }
            for (var missing = target + 1; target >= 0; target--)
            {
                _kinds[x, target] = _random.Next(Kinds);
                _heights[x, target] = missing;
            }
        }
        _fallSpeed = 0f;
        SetState(MatchState.Falling);
    }

    private void StepFall()
    {
        _fallSpeed += FallAcceleration;
        var moving = false;
        foreach (var cell in Cells())
        {
            _heights[cell.X, cell.Y] = Math.Max(0f, _heights[cell.X, cell.Y] - _fallSpeed);
            moving |= _heights[cell.X, cell.Y] > 0f;
        }
        if (moving) return;

        _events.Add(new MatchEvent(MatchEventKind.Settle));
        if (BeginPop(Cascade + 1)) return;
        FinishMove();
    }

    private void FinishMove()
    {
        Cascade = 0;
        if (GoalLeft == 0 || MovesLeft == 0)
        {
            var won = GoalLeft == 0;
            _buffered = null;
            Selected = null;
            Defeat = won ? DefeatPhase.None : DefeatPhase.Falling;
            _retryRequested = false;
            SetState(won ? MatchState.Won : MatchState.Lost);
            _events.Add(new MatchEvent(won ? MatchEventKind.Win : MatchEventKind.Lose, default, GoalLeft));
            return;
        }

        SetState(MatchState.Idle);
        if (LegalMoves().Any()) return;
        // Whatever was chosen belonged to the old board.
        _buffered = null;
        Selected = null;
        Fill();
        _events.Add(new MatchEvent(MatchEventKind.Shuffle));
    }

    /// <summary>Same two flows as the action room: back at once, or a fixed animation and a loading fade.</summary>
    private void StepEnd(bool pressed)
    {
        StateTick++;
        if (State == MatchState.Won)
        {
            if (StateTick > 45 && pressed) Restart();
            return;
        }

        var instant = Techniques.Has(Technique.InstantRetry);
        switch (Defeat)
        {
            case DefeatPhase.Falling:
                _retryRequested |= instant && pressed;
                if (StateTick >= (instant ? Tuning.InstantRetryDelayTicks : Tuning.ClassicDeathTicks)) Defeat = DefeatPhase.Ready;
                break;
            case DefeatPhase.Ready when pressed || _retryRequested:
                if (instant) { Restart(); break; }
                Defeat = DefeatPhase.Loading;
                StateTick = 0;
                break;
            case DefeatPhase.Loading when StateTick >= Tuning.ClassicLoadTicks:
                Restart();
                break;
        }
    }

    /// <summary>The same board again: a loss teaches something only if the next try starts from the same place.</summary>
    private void Restart()
    {
        _random = new Random(_seed);
        MovesLeft = _startMoves;
        GoalLeft = _startGoal;
        Score = 0;
        Cascade = 0;
        Attempts++;
        Defeat = DefeatPhase.None;
        Fill();
        SetState(MatchState.Idle);
        _events.Add(new MatchEvent(MatchEventKind.Restart));
    }

    /// <summary>Fills the board with no match on it and at least one possible move.</summary>
    private void Fill()
    {
        do
        {
            Array.Clear(_popping);
            Array.Clear(_heights);
            foreach (var cell in Cells()) _kinds[cell.X, cell.Y] = Empty;
            foreach (var cell in Cells())
                do _kinds[cell.X, cell.Y] = _random.Next(Kinds);
                while (IsInMatch(cell));
        }
        while (!LegalMoves().Any());
    }

    private static IEnumerable<Cell> Cells()
    {
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                yield return new Cell(x, y);
    }

    private void Exchange(Cell a, Cell b) =>
        (_kinds[a.X, a.Y], _kinds[b.X, b.Y]) = (_kinds[b.X, b.Y], _kinds[a.X, a.Y]);

    private bool IsInMatch(Cell cell) =>
        Run(cell, 1, 0) + Run(cell, -1, 0) >= 2 || Run(cell, 0, 1) + Run(cell, 0, -1) >= 2;

    /// <summary>How many equal pieces follow this one in a direction, not counting itself.</summary>
    private int Run(Cell cell, int dx, int dy)
    {
        var kind = KindAt(cell);
        var count = 0;
        for (var next = new Cell(cell.X + dx, cell.Y + dy);
             kind != Empty && Contains(next) && KindAt(next) == kind;
             next = new Cell(next.X + dx, next.Y + dy)) count++;
        return count;
    }
}

/// <summary>Plays the match-3 for the split screen. It keeps tapping while pieces fall, as impatient players do.</summary>
public sealed class MatchBot
{
    private const int TapEvery = 14; // ticks between taps, about 4 per second

    private (Cell From, Cell To)? _plan;

    public Cell? Decide(MatchBoard board)
    {
        if (board.Tick % TapEvery != 0 || board.State is MatchState.Won or MatchState.Lost) return null;
        if (board.Selected is { } selected && _plan is { } plan && selected == plan.From) { _plan = null; return plan.To; }

        // Goal pieces first; the order of LegalMoves is fixed, so the choice is always the same.
        _plan = board.LegalMoves()
            .OrderByDescending(m => board.KindAt(m.From) == MatchBoard.GoalKind || board.KindAt(m.To) == MatchBoard.GoalKind)
            .Cast<(Cell, Cell)?>().FirstOrDefault();
        return _plan?.From;
    }
}
