using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameFeelLab.Game;

public readonly record struct Area(float X, float Y, float W, float H)
{
    public float Right => X + W;
    public float Bottom => Y + H;
    public Vector2 Centre => new(X + W / 2f, Y + H / 2f);
    public bool Contains(Vector2 p) => p.X >= X && p.X < Right && p.Y >= Y && p.Y < Bottom;
    public Area Inset(float by) => new(X + by, Y + by, W - by * 2f, H - by * 2f);
}

public enum Shape { Disc, Square, Diamond, Triangle, Star, Ring }

/// <summary>
/// Draws rectangles, shapes and text in a 1280x720 space that scales to any size. There are no image files:
/// shapes are generated once at start-up, and text is rasterised at its final size so it stays sharp.
/// </summary>
public sealed class Canvas : IDisposable
{
    public const float Width = 1280f;
    public const float Height = 720f;

    private const int ShapeSize = 96;   // pixels of each generated texture
    private const int Samples = 4;      // per axis, for smooth edges

    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Texture2D _pixel;
    private readonly Texture2D[] _shapes;
    private readonly FontSystem _regular = new(), _heavy = new();
    private readonly RasterizerState _raster = new() { CullMode = CullMode.None };
    private float _scale = 1f;      // screen pixels per canvas unit
    private Vector2 _origin;        // where the canvas starts, when the window has another shape
    private float _batchScale = 1f; // screen pixels per unit of the current batch
    private Viewport _full;

    public Canvas(GraphicsDevice device)
    {
        _device = device;
        _batch = new SpriteBatch(device);
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData([Color.White]);
        _shapes = [.. Enum.GetValues<Shape>().Select(CreateShape)];
        _regular.AddFont(Resource("Inter-SemiBold.ttf"));
        _heavy.AddFont(Resource("Inter-Black.ttf"));
    }

    /// <summary>Call at the start of each frame, after choosing the render target.</summary>
    public void Resize(int width, int height)
    {
        _full = new Viewport(0, 0, width, height);
        _scale = Math.Min(width / Width, height / Height);
        _origin = new Vector2(width - Width * _scale, height - Height * _scale) / 2f;
    }

    public Vector2 FromScreen(Point point) => (point.ToVector2() - _origin) / _scale;

    public void Begin()
    {
        _device.Viewport = _full;
        Start(_scale, Matrix.CreateScale(_scale) * Matrix.CreateTranslation(_origin.X, _origin.Y, 0f));
    }

    /// <summary>Draws inside one area only. World units are multiplied by the zoom, and the camera is its top-left.</summary>
    public void BeginWorld(Area area, float zoom, Vector2 camera)
    {
        _device.Viewport = new Viewport(
            (int)MathF.Round(_origin.X + area.X * _scale), (int)MathF.Round(_origin.Y + area.Y * _scale),
            (int)MathF.Round(area.W * _scale), (int)MathF.Round(area.H * _scale));
        Start(_scale * zoom, Matrix.CreateTranslation(-camera.X, -camera.Y, 0f) * Matrix.CreateScale(_scale * zoom));
    }

    private void Start(float scale, Matrix matrix)
    {
        _batchScale = scale;
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, _raster, null, matrix);
    }

    public void End()
    {
        _batch.End();
        _device.Viewport = _full;
    }

    public void Fill(float x, float y, float w, float h, Color color) =>
        _batch.Draw(_pixel, new Vector2(x, y), null, color, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0f);

    public void Fill(Area a, Color color) => Fill(a.X, a.Y, a.W, a.H, color);

    public void Outline(Area a, Color color, float thickness = 1f)
    {
        Fill(a.X, a.Y, a.W, thickness, color);
        Fill(a.X, a.Bottom - thickness, a.W, thickness, color);
        Fill(a.X, a.Y, thickness, a.H, color);
        Fill(a.Right - thickness, a.Y, thickness, a.H, color);
    }

    public void Line(Vector2 from, Vector2 to, float thickness, Color color)
    {
        var step = to - from;
        _batch.Draw(_pixel, from, null, color, MathF.Atan2(step.Y, step.X), new Vector2(0f, 0.5f),
            new Vector2(step.Length(), thickness), SpriteEffects.None, 0f);
    }

    /// <param name="size">Width and height of the box around the shape.</param>
    public void Draw(Shape shape, Vector2 centre, float size, Color color, float rotation = 0f) =>
        _batch.Draw(_shapes[(int)shape], centre, null, color, rotation, new Vector2(ShapeSize / 2f),
            size / ShapeSize, SpriteEffects.None, 0f);

    public void Disc(float x, float y, float radius, Color color) => Draw(Shape.Disc, new Vector2(x, y), radius * 2f, color);

    public void Oval(float x, float y, float w, float h, Color color, float rotation = 0f) =>
        _batch.Draw(_shapes[(int)Shape.Disc], new Vector2(x, y), null, color, rotation, new Vector2(ShapeSize / 2f),
            new Vector2(w, h) / ShapeSize, SpriteEffects.None, 0f);

    /// <summary>Rounded rectangle: the four quarters of a disc plus three bars. Use opaque colours.</summary>
    public void Round(Area a, float radius, Color color)
    {
        var r = Math.Min(radius, Math.Min(a.W, a.H) / 2f);
        const int half = ShapeSize / 2;
        var disc = _shapes[(int)Shape.Disc];
        for (var i = 0; i < 4; i++)
        {
            int cx = i % 2, cy = i / 2;
            _batch.Draw(disc, new Vector2(cx == 0 ? a.X : a.Right - r, cy == 0 ? a.Y : a.Bottom - r),
                new Rectangle(cx * half, cy * half, half, half), color, 0f, Vector2.Zero, r / half, SpriteEffects.None, 0f);
        }
        Fill(a.X + r, a.Y, a.W - r * 2f, a.H, color);
        Fill(a.X, a.Y + r, r, a.H - r * 2f, color);
        Fill(a.Right - r, a.Y + r, r, a.H - r * 2f, color);
    }

    public void Panel(Area a, float radius, Color fill, Color border)
    {
        Round(a, radius, border);
        Round(a.Inset(1.5f), radius - 1.5f, fill);
    }

    public Vector2 Measure(string text, float size, bool heavy = false) => Font(size, heavy, out var scale).MeasureString(text) * scale;

    /// <param name="align">0 starts at the position, 0.5 is centred on it, 1 ends at it.</param>
    public void Text(string text, float x, float y, float size, Color color, bool heavy = false, float align = 0f)
    {
        var font = Font(size, heavy, out var scale);
        var left = align == 0f ? x : x - font.MeasureString(text).X * scale * align;
        font.DrawText(_batch, text, new Vector2(left, y), color, scale: new Vector2(scale));
    }

    private SpriteFontBase Font(float size, bool heavy, out float scale)
    {
        var pixels = Math.Max(6f, MathF.Round(size * _batchScale));
        scale = size / pixels;
        return (heavy ? _heavy : _regular).GetFont(pixels);
    }

    private static byte[] Resource(string name)
    {
        using var stream = typeof(Canvas).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded file: {name}");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private Texture2D CreateShape(Shape shape)
    {
        var data = new Color[ShapeSize * ShapeSize];
        for (var i = 0; i < data.Length; i++)
        {
            var hits = 0;
            for (var s = 0; s < Samples * Samples; s++)
            {
                var x = (i % ShapeSize + (s % Samples + 0.5f) / Samples) / ShapeSize * 2f - 1f;
                var y = (i / ShapeSize + (s / Samples + 0.5f) / Samples) / ShapeSize * 2f - 1f;
                if (Inside(shape, x, y)) hits++;
            }
            data[i] = Color.White * (hits / (float)(Samples * Samples));
        }
        var texture = new Texture2D(_device, ShapeSize, ShapeSize);
        texture.SetData(data);
        return texture;
    }

    /// <summary>Whether a point is inside the shape. Both coordinates go from -1 to 1.</summary>
    private static bool Inside(Shape shape, float x, float y)
    {
        var distance = MathF.Sqrt(x * x + y * y);
        switch (shape)
        {
            case Shape.Disc: return distance <= 0.98f;
            case Shape.Ring: return distance is <= 0.98f and >= 0.8f;
            case Shape.Square: return Math.Abs(x) <= 0.8f && Math.Abs(y) <= 0.8f;
            case Shape.Diamond: return Math.Abs(x) + Math.Abs(y) <= 0.98f;
            case Shape.Triangle: return y <= 0.75f && Math.Abs(x) <= (y + 0.9f) * 0.58f;
            default:
                // Star: the edge moves between an outer and an inner radius ten times around.
                var turn = (MathF.Atan2(x, -y) / MathF.Tau + 1f) * 5f % 1f;
                var angle = Math.Abs(turn - 0.5f) * 2f; // 1 on a point, 0 in a valley
                const float inner = 0.5f, outer = 0.98f;
                var step = MathF.Tau / 10f;
                // Distance from the centre to the straight edge that joins a tip and the next valley.
                var fromTip = (1f - angle) * step;
                var edge = outer * inner * MathF.Sin(step)
                    / (outer * MathF.Sin(fromTip) + inner * MathF.Sin(step - fromTip));
                return distance <= edge;
        }
    }

    public void Dispose()
    {
        _batch.Dispose();
        _pixel.Dispose();
        foreach (var shape in _shapes) shape.Dispose();
        _regular.Dispose();
        _heavy.Dispose();
        _raster.Dispose();
    }
}
