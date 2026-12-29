using Microsoft.Xna.Framework;

namespace GameFeelLab.Game;

/// <summary>Small bits that fly out of hits and landings. Both sides of a comparison always get the same ones.</summary>
public sealed class Particles
{
    private const int Limit = 240;
    private const float Gravity = 0.16f; // units per tick²

    private readonly record struct Bit(Vector2 Position, Vector2 Velocity, Color Color, float Size, int Life, int MaxLife);

    private readonly List<Bit> _bits = [];
    private readonly Random _random = new(3);

    public void Burst(Vector2 at, Color color, int count, float speed, float size, int life = 26)
    {
        for (var i = 0; i < count && _bits.Count < Limit; i++)
        {
            var angle = _random.NextSingle() * MathF.Tau;
            var velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed * (0.3f + _random.NextSingle() * 0.7f);
            _bits.Add(new Bit(at, velocity, color, size * (0.6f + _random.NextSingle() * 0.7f), life, life));
        }
    }

    public void Step()
    {
        for (var i = _bits.Count - 1; i >= 0; i--)
        {
            var bit = _bits[i];
            if (bit.Life <= 1) { _bits.RemoveAt(i); continue; }
            _bits[i] = bit with
            {
                Position = bit.Position + bit.Velocity,
                Velocity = bit.Velocity * 0.96f + new Vector2(0f, Gravity),
                Life = bit.Life - 1,
            };
        }
    }

    public void Clear() => _bits.Clear();

    public void Draw(Canvas canvas)
    {
        foreach (var bit in _bits)
            canvas.Draw(Shape.Disc, bit.Position, bit.Size * bit.Life / bit.MaxLife * 2f, bit.Color);
    }
}
