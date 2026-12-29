using GameFeelLab.Core;
using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>Draws one match-3 board and tells which cell is under the mouse.</summary>
public sealed class MatchView
{
    private const float HeaderHeight = 78f;
    private static readonly Shape[] Shapes = [Shape.Star, Shape.Disc, Shape.Diamond, Shape.Triangle, Shape.Square];

    private readonly Particles _particles = new();
    private Area _board;
    private float _cell = 1f;

    public void Observe(MatchBoard board, Palette colors)
    {
        if (board.FreezeLeft == 0) _particles.Step();
        // Pieces burst when they really leave, at the end of the pop.
        if (board.State != MatchState.Popping || board.StateTick != MatchBoard.PopTicks - 1 || board.FreezeLeft > 0) return;
        for (var y = 0; y < MatchBoard.Height; y++)
            for (var x = 0; x < MatchBoard.Width; x++)
                if (board.IsPopping(new Cell(x, y)))
                    _particles.Burst(CentreOf(new Cell(x, y)), colors.Pieces[board.KindAt(new Cell(x, y))], 6, 3f, 4f);
    }

    public Cell? CellAt(Vector2 point)
    {
        if (!_board.Contains(point)) return null;
        return new Cell((int)((point.X - _board.X) / _cell), (int)((point.Y - _board.Y) / _cell));
    }

    public void Draw(Canvas canvas, Area area, MatchBoard board, Look look, Cell? cursor)
    {
        var c = look.Colors;
        _cell = Math.Min((area.W - 40f) / MatchBoard.Width, (area.H - HeaderHeight - 24f) / MatchBoard.Height);
        _board = new Area(area.Centre.X - _cell * MatchBoard.Width / 2f, area.Y + HeaderHeight, _cell * MatchBoard.Width, _cell * MatchBoard.Height);

        // The board clips the pieces that are still above it.
        canvas.Begin();
        canvas.Fill(area, c.Sky);
        canvas.Panel(_board.Inset(-6f), 12f, c.SurfaceRaised, c.Border);
        DrawHeader(canvas, area, board, look);
        canvas.End();

        canvas.BeginWorld(_board, 1f, new Vector2(_board.X, _board.Y));
        for (var y = 0; y < MatchBoard.Height; y++)
            for (var x = 0; x < MatchBoard.Width; x++)
                DrawPiece(canvas, board, new Cell(x, y), c);
        if (cursor is { } at) canvas.Outline(CellArea(at).Inset(2f), c.Accent, 3f);
        canvas.End();

        canvas.Begin();
        _particles.Draw(canvas);
        if (board.Multiplier > 1)
        {
            var plate = new Area(_board.Centre.X - 52f, _board.Y + 10f, 104f, 62f);
            canvas.Panel(plate, 14f, c.Surface, c.Highlight);
            canvas.Text($"x{board.Multiplier}", plate.Centre.X, plate.Y + 5f, 42f, c.Highlight, heavy: true, align: 0.5f);
        }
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
            size *= board.StateTick < 4 ? 1.12f : 1f - (board.StateTick - 4f) / (MatchBoard.PopTicks - 4f);
            if (board.FreezeLeft > 0) color = c.Text; // flash on contact
        }

        if (board.Selected == cell) canvas.Fill(tile.Inset(2f), c.Accent * 0.45f);
        canvas.Draw(Shapes[kind], centre, Math.Max(0f, size), color);
    }

    private static void DrawHeader(Canvas canvas, Area area, MatchBoard board, Look look)
    {
        var c = look.Colors;
        var centre = area.Centre.X;
        var alarm = board.WarnsLowMoves && board.Tick / 18 % 2 == 0;
        canvas.Text(Texts.Get("goal", look.Language), centre - 120f, area.Y + 10f, 15f, c.TextMuted, align: 0.5f);
        canvas.Draw(Shape.Star, new Vector2(centre - 140f, area.Y + 46f), 26f, c.Pieces[MatchBoard.GoalKind]);
        canvas.Text($"{board.GoalLeft}", centre - 120f, area.Y + 30f, 26f, c.Text, heavy: true);
        canvas.Text(Texts.Get("moves", look.Language), centre + 30f, area.Y + 10f, 15f, c.TextMuted, align: 0.5f);
        canvas.Text($"{board.MovesLeft}", centre + 30f, area.Y + 30f, alarm ? 32f : 26f,
            board.WarnsLowMoves ? c.Bad : c.Text, heavy: true, align: 0.5f);
        canvas.Text(Texts.Get("score", look.Language), centre + 170f, area.Y + 10f, 15f, c.TextMuted, align: 0.5f);
        canvas.Text($"{board.Score}", centre + 170f, area.Y + 30f, 26f, c.Text, heavy: true, align: 0.5f);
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
