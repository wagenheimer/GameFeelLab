using GameFeelLab.Core;
using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>
/// Draws one match-3 board and tells which cell is under the mouse. The line under the board says in words what a
/// technique has just done, because some of them last less than a fifth of a second.
/// </summary>
public sealed class MatchView
{
    private const float HeaderHeight = 78f, FooterHeight = 46f;

    // In ticks: how long each message or mark stays.
    private const int IgnoredTicks = 70, FreezeNoteTicks = 45, PointsTicks = 50, BackTicks = 110, TapTicks = 16;
    private const int Long = 100000; // "never happened"

    // In canvas units.
    private const float PopShake = 3f, BigPopShake = 6f, ShakeKept = 0.84f, Shiver = 3f;
    private const float FreezeFade = 0.3f; // what is left of the other pieces while Hit Stop holds a match
    private static readonly Shape[] Shapes = [Shape.Star, Shape.Disc, Shape.Diamond, Shape.Triangle, Shape.Square];

    private readonly Particles _particles = new();
    private Area _board;
    private float _cell = 1f;
    private float _shake;
    private (Cell Cell, int Age) _ignored = (default, Long), _tap = (default, Long);
    private (Cell Cell, int Points, int Multiplier, int Age) _points = (default, 0, 1, Long);
    private int _freezeAge = Long, _frozenTicks;
    private int _waited = -1;                     // ticks since the defeat, or -1 while playing
    private (int Waited, int Age) _back = (0, Long);

    /// <summary>The last match, for the display of the sound layers.</summary>
    public ImpactClock LastImpact { get; private set; } = ImpactClock.Never;

    /// <summary>Shows how long a defeat keeps the player waiting. Only useful next to another board.</summary>
    public bool ShowsWait { get; init; }

    public void Observe(MatchBoard board, Palette colors)
    {
        Age(board);
        foreach (var e in board.Events) React(board, e);
        if (board.FreezeLeft == 0) _particles.Step();
        // Pieces burst when they really leave, at the end of the pop.
        if (board.State != MatchState.Popping || board.StateTick != MatchBoard.PopTicks - 1 || board.FreezeLeft > 0) return;
        for (var y = 0; y < MatchBoard.Height; y++)
            for (var x = 0; x < MatchBoard.Width; x++)
                if (board.IsPopping(new Cell(x, y)))
                    _particles.Burst(CentreOf(new Cell(x, y)), colors.Pieces[board.KindAt(new Cell(x, y))], 9, 5f, 5f);
    }

    private void Age(MatchBoard board)
    {
        if (board.FreezeLeft == 0) _shake *= ShakeKept; // a freeze keeps the shake for the moment it lets go
        LastImpact = LastImpact.Next();
        _ignored.Age++;
        _tap.Age++;
        _points.Age++;
        _back.Age++;
        _freezeAge = board.FreezeLeft > 0 ? 0 : _freezeAge + 1;
        if (_waited >= 0) _waited++;
    }

    private void React(MatchBoard board, MatchEvent e)
    {
        switch (e.Kind)
        {
            case MatchEventKind.Pop:
                _shake = board.LastPopWasBig ? BigPopShake : PopShake;
                _points = (e.Cell, board.LastPoints, board.Multiplier, 0);
                LastImpact = new ImpactClock(0, board.LastPopWasBig);
                if (board.FreezeLeft > 0) _frozenTicks = board.FreezeLeft;
                break;
            case MatchEventKind.Ignored: _ignored = (e.Cell, 0); break;
            case MatchEventKind.Select or MatchEventKind.Swap: _tap = (e.Cell, 0); break;
            case MatchEventKind.Lose: _waited = 0; break;
            case MatchEventKind.Restart when _waited >= 0:
                _back = (_waited, 0);
                _waited = -1;
                break;
        }
    }

    public Cell? CellAt(Vector2 point)
    {
        if (!_board.Contains(point)) return null;
        return new Cell((int)((point.X - _board.X) / _cell), (int)((point.Y - _board.Y) / _cell));
    }

    public void Draw(Canvas canvas, Area area, MatchBoard board, Look look, Cell? cursor)
    {
        var c = look.Colors;
        _cell = Math.Min((area.W - 40f) / MatchBoard.Width, (area.H - HeaderHeight - FooterHeight) / MatchBoard.Height);
        _board = new Area(area.Centre.X - _cell * MatchBoard.Width / 2f, area.Y + HeaderHeight, _cell * MatchBoard.Width, _cell * MatchBoard.Height);

        // The board clips the pieces that are still above it.
        canvas.Begin();
        canvas.Fill(area, c.Sky);
        // Telegraph: the whole frame of the board beats while the moves are running out.
        var beat = 0.5f + 0.5f * MathF.Sin(board.Tick * 0.16f);
        if (board.WarnsLowMoves) canvas.Round(_board.Inset(-10f - 5f * beat), 16f, c.Bad);
        canvas.Panel(_board.Inset(-6f), 12f, c.SurfaceRaised, board.WarnsLowMoves ? c.Bad : c.Border);
        DrawHeader(canvas, area, board, look);
        canvas.End();

        var shake = new Vector2(MathF.Cos(board.Tick * 2.4f), MathF.Sin(board.Tick * 3.1f)) * (board.FreezeLeft > 0 ? 0f : _shake);
        canvas.BeginWorld(_board, 1f, new Vector2(_board.X, _board.Y) + shake);
        for (var y = 0; y < MatchBoard.Height; y++)
            for (var x = 0; x < MatchBoard.Width; x++)
                DrawPiece(canvas, board, new Cell(x, y), c);
        DrawTouches(canvas, board, c);
        if (cursor is { } at) canvas.Outline(CellArea(at).Inset(2f), c.Accent, 3f);
        canvas.End();

        canvas.Begin();
        _particles.Draw(canvas);
        DrawPoints(canvas, c);
        DrawFooter(canvas, board, look);
        if (board.State is MatchState.Won or MatchState.Lost) DrawResult(canvas, _board, board, look);
        canvas.End();
    }

    private void DrawPiece(Canvas canvas, MatchBoard board, Cell cell, Palette c)
    {
        var tile = CellArea(cell);
        canvas.Fill(tile.Inset(2f), c.Surface);
        var kind = board.KindAt(cell);
        var size = _cell * 0.76f;
        var centre = CentreOf(cell) - new Vector2(0f, board.HeightAt(cell) * _cell);
        var color = c.Pieces[kind];

        if (board.State is MatchState.Swapping or MatchState.SwappingBack && (cell == board.Swap.From || cell == board.Swap.To))
        {
            // On the way back the pieces have already returned to their cells, so the slide runs in reverse.
            var amount = Math.Clamp(board.StateTick / (float)MatchBoard.SwapTicks, 0f, 1f);
            if (board.State == MatchState.SwappingBack) amount = 1f - amount;
            var other = cell == board.Swap.From ? board.Swap.To : board.Swap.From;
            centre = Vector2.Lerp(centre, CentreOf(other), amount * amount * (3f - 2f * amount));
        }
        else if (board.IsPopping(cell))
        {
            // Every match flashes for four ticks. The state does not advance during a freeze, so Hit Stop holds
            // this same image, and the pieces shiver while they are held.
            size *= board.StateTick < 4 ? 1.24f : 1f - (board.StateTick - 4f) / (MatchBoard.PopTicks - 4f);
            if (board.StateTick < 4) { color = c.Text; canvas.Fill(tile.Inset(2f), c.Pieces[kind]); }
            if (board.FreezeLeft > 0) centre.X += board.Tick % 2 == 0 ? Shiver : -Shiver;
        }

        else if (board.FreezeLeft > 0) color *= FreezeFade;

        if (board.Selected == cell) canvas.Fill(tile.Inset(2f), c.Accent * 0.45f);
        canvas.Draw(Shapes[kind], centre, Math.Max(0f, size), color);
    }

    /// <summary>What the finger did: a ring on a touch that counted, a cross on one that was lost, an arrow on a saved move.</summary>
    private void DrawTouches(Canvas canvas, MatchBoard board, Palette c)
    {
        if (_tap.Age < TapTicks)
            canvas.Draw(Shape.Ring, CentreOf(_tap.Cell), _cell * (0.7f + _tap.Age * 0.05f), c.Accent * (1f - _tap.Age / (float)TapTicks));

        if (_ignored.Age < IgnoredTicks)
        {
            var at = CentreOf(_ignored.Cell);
            var arm = _cell * 0.3f;
            canvas.Outline(CellArea(_ignored.Cell).Inset(2f), c.Bad, 4f);
            canvas.Line(at - new Vector2(arm), at + new Vector2(arm), 9f, c.Bad);
            canvas.Line(at + new Vector2(-arm, arm), at + new Vector2(arm, -arm), 9f, c.Bad);
        }

        if (board.BufferedMove is not { } move) return;
        Vector2 from = CentreOf(move.From), to = CentreOf(move.To);
        var way = Vector2.Normalize(to - from);
        foreach (var cell in new[] { move.From, move.To }) canvas.Outline(CellArea(cell).Inset(2f), c.Accent, 5f);
        canvas.Line(from, to - way * 10f, 12f, c.Accent);
        canvas.Draw(Shape.Triangle, to, 40f, c.Accent, MathF.Atan2(way.Y, way.X) + MathHelper.PiOver2);
    }

    /// <summary>
    /// Points rise from every match, on both boards. With the Combo Meter the multiplier comes along in the middle of
    /// the board, bigger on each wave of the chain.
    /// </summary>
    private void DrawPoints(Canvas canvas, Palette c)
    {
        if (_points.Age >= PointsTicks) return;
        var (cell, points, multiplier, age) = _points;
        var at = CentreOf(cell);
        canvas.Text($"+{points}", Math.Clamp(at.X, _board.X + 50f, _board.Right - 50f), Math.Max(at.Y, _board.Y + 60f) - 20f - age * 0.9f,
            22f + multiplier * 3f, c.Text, heavy: true, align: 0.5f);
        if (multiplier < 2) return;

        var punch = 1f + 0.7f * Math.Max(0f, 1f - age / 8f); // lands big and settles
        var size = (58f + multiplier * 16f) * punch;
        var plate = new Area(_board.Centre.X - size * 0.95f, _board.Centre.Y - size * 0.66f, size * 1.9f, size * 1.32f);
        canvas.Panel(plate, 20f, c.Surface, c.Highlight);
        canvas.Text($"x{multiplier}", plate.Centre.X, plate.Centre.Y - size * 0.62f, size, c.Highlight, heavy: true, align: 0.5f);
    }

    private void DrawFooter(Canvas canvas, MatchBoard board, Look look)
    {
        var c = look.Colors;
        string Say(string key, params object[] values) => string.Format(Texts.Get(key, look.Language), values);
        (string Text, Color Color)? note =
            board.HasBufferedMove ? (Say("queued"), c.Accent)
            : _ignored.Age < IgnoredTicks ? (Say("match.ignored"), c.Bad)
            : ShowsWait && _waited >= 0 ? (Say("match.wait", _waited / 60f), c.Bad)
            : ShowsWait && _back.Age < BackTicks ? (Say("match.back", _back.Waited / 60f), c.Good)
            : board.WarnsLowMoves && board.MovesLeft > 0 ? (board.MovesLeft == 1 ? Say("match.last") : Say("match.low", board.MovesLeft), c.Bad)
            : ShowsWait && _freezeAge < FreezeNoteTicks ? (Say("match.freeze", Texts.Milliseconds(_frozenTicks)), c.Accent)
            : null;
        if (note is not { } shown) return;

        var width = canvas.Measure(shown.Text, 17f, heavy: true).X + 32f;
        var pill = new Area(_board.Centre.X - width / 2f, _board.Bottom + 12f, width, 28f);
        canvas.Round(pill, 14f, shown.Color);
        canvas.Text(shown.Text, pill.Centre.X, pill.Y + 3.5f, 17f, c.Surface, heavy: true, align: 0.5f);
    }

    private static void DrawHeader(Canvas canvas, Area area, MatchBoard board, Look look)
    {
        var c = look.Colors;
        var centre = area.Centre.X;
        var alarm = board.WarnsLowMoves && board.Tick / 18 % 2 == 0;
        canvas.Text(Texts.Get("goal", look.Language), centre - 120f, area.Y + 10f, 15f, c.TextMuted, align: 0.5f);
        canvas.Draw(Shape.Star, new Vector2(centre - 140f, area.Y + 46f), 26f, c.Pieces[MatchBoard.GoalKind]);
        canvas.Text($"{board.GoalLeft}", centre - 120f, area.Y + 30f, 26f, c.Text, heavy: true);
        if (board.WarnsLowMoves) canvas.Round(new Area(centre - 14f, area.Y + 6f, 88f, 58f), 10f, alarm ? c.Bad : c.Border);
        var onAlarm = alarm ? c.Surface : c.Text;
        canvas.Text(Texts.Get("moves", look.Language), centre + 30f, area.Y + 10f, 15f, alarm ? onAlarm : c.TextMuted, align: 0.5f);
        canvas.Text($"{board.MovesLeft}", centre + 30f, area.Y + 30f, 26f, onAlarm, heavy: true, align: 0.5f);
        canvas.Text(Texts.Get("score", look.Language), centre + 170f, area.Y + 10f, 15f, c.TextMuted, align: 0.5f);
        canvas.Text($"{board.Score}", centre + 170f, area.Y + 30f, 26f, c.Text, heavy: true, align: 0.5f);
        if (board.Attempts > 1)
            canvas.Text(string.Format(Texts.Get("attempt", look.Language), board.Attempts), area.Right - 16f, area.Y + 10f, 15f, c.TextMuted, align: 1f);
    }

    private static void DrawResult(Canvas canvas, Area area, MatchBoard board, Look look)
    {
        var c = look.Colors;
        if (board.State == MatchState.Won) { ResultPanel.Draw(canvas, area, look, Texts.Get("won", look.Language), c.Good); return; }
        if (board.Defeat == DefeatPhase.Loading) { ResultPanel.DrawLoading(canvas, area, look, board.StateTick / 20f); return; }

        var honest = board.Techniques.Has(Technique.SoClose);
        // "Only" is a word for when little was missing; otherwise the number speaks for itself.
        var key = board.GoalLeft <= 4 ? "left" : "left.many";
        ResultPanel.Draw(canvas, area, look, Texts.Get("lost", look.Language), c.Bad,
            honest ? string.Format(Texts.Get(key, look.Language), board.GoalLeft) : null,
            honest ? 1f - board.GoalLeft / (float)MatchBoard.GoalCount : null, 0f,
            board.Defeat == DefeatPhase.Ready ? Texts.Get("again.match", look.Language) : null);
    }

    private Area CellArea(Cell cell) => new(_board.X + cell.X * _cell, _board.Y + cell.Y * _cell, _cell, _cell);

    private Vector2 CentreOf(Cell cell) => CellArea(cell).Centre;
}
