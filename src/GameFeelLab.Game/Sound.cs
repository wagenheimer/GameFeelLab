using GameFeelLab.Core;
using Microsoft.Xna.Framework.Audio;

namespace GameFeelLab.Game;

/// <summary>Where sounds go: the speakers while playing, a file while capturing.</summary>
public interface ISoundOutput
{
    void Play(Sfx sfx, float volume = 1f, float pitch = 0f);

    /// <param name="drums">From 0 to 1.</param>
    void SetMusic(float pad, float drums);
}

/// <summary>
/// Turns what happened in a room into sounds. Layered Impact Sound lives here: without it a hit is only the click;
/// with it the very same click gets a low thump and, on big hits, debris. Nothing else changes between the two.
/// </summary>
public static class SoundCues
{
    public static void Play(World world, ISoundOutput output)
    {
        output.SetMusic(1f, world.State == WorldState.Playing ? world.Tension : 0f);
        foreach (var e in world.Events)
        {
            switch (e.Kind)
            {
                case SimEventKind.Hit: Impact(output, world.Has(Technique.LayeredSound), false, e.Value); break;
                case SimEventKind.Kill: Impact(output, world.Has(Technique.LayeredSound), true, e.Value); break;
                case SimEventKind.Land: output.Play(Sfx.Land, Math.Clamp(e.Value / 600f, 0.2f, 1f)); break;
                case SimEventKind.ComboUp: output.Play(Sfx.Combo, 1f, Math.Min(1f, (e.Value - 2) / 8f)); break;
                case SimEventKind.Jump: output.Play(Sfx.Jump); break;
                case SimEventKind.Swing: output.Play(Sfx.Swing); break;
                case SimEventKind.Hurt: output.Play(Sfx.Hurt); break;
                case SimEventKind.Death: output.Play(Sfx.Death); break;
                case SimEventKind.Coin: output.Play(Sfx.Coin); break;
                case SimEventKind.Checkpoint: output.Play(Sfx.Checkpoint); break;
                case SimEventKind.Windup: output.Play(Sfx.Windup); break;
                case SimEventKind.EnemyStrike: output.Play(Sfx.EnemyStrike); break;
                case SimEventKind.Win: output.Play(Sfx.Win); break;
                case SimEventKind.ComboLost: output.Play(Sfx.ComboLost); break;
            }
        }
    }

    public static void Play(MatchBoard board, ISoundOutput output)
    {
        output.SetMusic(1f, 0f);
        foreach (var e in board.Events)
        {
            switch (e.Kind)
            {
                case MatchEventKind.Pop:
                    Impact(output, board.Techniques.Has(Technique.LayeredSound), e.Value > 3, board.PopCount);
                    if (board.Multiplier > 1) output.Play(Sfx.Combo, 1f, Math.Min(1f, board.Multiplier / 8f));
                    break;
                case MatchEventKind.Select: output.Play(Sfx.Select); break;
                case MatchEventKind.Swap: output.Play(Sfx.Swap); break;
                case MatchEventKind.Refuse: output.Play(Sfx.Refuse); break;
                case MatchEventKind.Settle: output.Play(Sfx.Settle); break;
                case MatchEventKind.LowMoves: output.Play(Sfx.LowMoves); break;
                case MatchEventKind.Win: output.Play(Sfx.Win); break;
                case MatchEventKind.Lose: output.Play(Sfx.Death); break;
            }
        }
    }

    /// <summary>The sound test that opens the layered sound demo: each layer alone, then all of them, twice.</summary>
    public static void PlayAudition(int tick, ISoundOutput output)
    {
        output.SetMusic(0f, 0f);
        if (tick == Audition.Click) output.Play(Sfx.Click);
        if (tick == Audition.Thump) output.Play(Sfx.Thump);
        if (tick == Audition.Debris) output.Play(Sfx.Debris);
        if (tick is Audition.Together or Audition.Again) Impact(output, layered: true, heavy: true, number: 1);
    }

    private static void Impact(ISoundOutput output, bool layered, bool heavy, int number)
    {
        // Goes through five pitches: never the same twice in a row, always the same in a replay.
        var vary = (number * 2 % 5 - 2) * 0.05f;
        output.Play(Sfx.Click, 1f, vary);
        if (!layered) return;
        output.Play(Sfx.Thump, heavy ? 1f : 0.7f, heavy ? vary - 0.2f : vary);
        if (heavy) output.Play(Sfx.Debris, 1f, vary);
    }
}

/// <summary>When each part of the sound test plays, in ticks.</summary>
public static class Audition
{
    public const int Click = 30, Thump = 80, Debris = 130, Together = 195, Again = 245, End = 300;
}

/// <summary>Plays through the speakers. A computer without an audio device simply stays silent.</summary>
public sealed class Speakers : ISoundOutput, IDisposable
{
    internal const float PadVolume = 0.5f, DrumVolume = 0.45f; // the recorder below uses the same

    private readonly Dictionary<Sfx, SoundEffect> _clips = [];
    private readonly List<SoundEffect> _loops = [];
    private readonly SoundEffectInstance? _pad, _drums;
    private float _drumLevel;

    public Speakers()
    {
        try
        {
            foreach (var sfx in Enum.GetValues<Sfx>()) _clips[sfx] = Effect(Clips.Create(sfx));
            _pad = Loop(Clips.CreatePad());
            _drums = Loop(Clips.CreateDrums());
        }
        catch (NoAudioHardwareException error)
        {
            Console.Error.WriteLine($"No sound: {error.Message}");
            _clips.Clear();
            Muted = true;
        }
    }

    public bool Muted { get; private set; }

    public void ToggleMute() => Muted = !Muted || _clips.Count == 0;

    public void Play(Sfx sfx, float volume = 1f, float pitch = 0f)
    {
        if (!Muted && _clips.TryGetValue(sfx, out var clip)) clip.Play(volume, Math.Clamp(pitch, -1f, 1f), 0f);
    }

    public void SetMusic(float pad, float drums)
    {
        _drumLevel += (drums - _drumLevel) * 0.04f; // about half a second to change
        if (_pad is not null) _pad.Volume = Muted ? 0f : pad * PadVolume;
        if (_drums is not null) _drums.Volume = Muted ? 0f : _drumLevel * DrumVolume;
    }

    private SoundEffectInstance Loop(float[] samples)
    {
        var effect = Effect(samples);
        _loops.Add(effect);
        var instance = effect.CreateInstance();
        instance.IsLooped = true;
        instance.Volume = 0f;
        instance.Play();
        return instance;
    }

    private static SoundEffect Effect(float[] samples) => new(Pcm.ToBytes(samples), Clips.Rate, AudioChannels.Mono);

    public void Dispose()
    {
        _pad?.Dispose();
        _drums?.Dispose();
        foreach (var clip in _clips.Values.Concat(_loops)) clip.Dispose();
    }
}

/// <summary>Mixes into memory at the pace of the simulation, for videos that match the image exactly.</summary>
public sealed class Recorder : ISoundOutput
{
    private const int TickSamples = Clips.Rate / 60;

    private readonly List<float> _mix = [];
    private readonly Dictionary<Sfx, float[]> _clips = Enum.GetValues<Sfx>().ToDictionary(sfx => sfx, Clips.Create);
    private readonly float[] _pad = Clips.CreatePad(), _drums = Clips.CreateDrums();
    private int _position;
    private float _padLevel, _drumLevel;

    public void Play(Sfx sfx, float volume = 1f, float pitch = 0f)
    {
        var clip = _clips[sfx];
        var speed = MathF.Pow(2f, pitch);
        for (var i = 0; i * speed < clip.Length - 1; i++) AddAt(_position + i, clip[(int)(i * speed)] * volume);
    }

    public void SetMusic(float pad, float drums) => (_padLevel, _drumLevel) = (pad, _drumLevel + (drums - _drumLevel) * 0.04f);

    /// <summary>Call once per tick, after the sounds of that tick.</summary>
    public void Advance()
    {
        for (var i = 0; i < TickSamples; i++)
        {
            var at = (_position + i) % _pad.Length;
            AddAt(_position + i, _pad[at] * _padLevel * Speakers.PadVolume + _drums[at] * _drumLevel * Speakers.DrumVolume);
        }
        _position += TickSamples;
    }

    public void Save(string path)
    {
        var data = Pcm.ToBytes([.. _mix.Take(_position)]);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8); writer.Write(36 + data.Length); writer.Write("WAVEfmt "u8);
        writer.Write(16); writer.Write((short)1); writer.Write((short)1);          // PCM, mono
        writer.Write(Clips.Rate); writer.Write(Clips.Rate * 2); writer.Write((short)2); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(data.Length); writer.Write(data);
    }

    private void AddAt(int index, float value)
    {
        while (_mix.Count <= index) _mix.Add(0f);
        _mix[index] += value;
    }
}

internal static class Pcm
{
    /// <summary>16-bit samples. Loud moments are rounded off instead of cut, which would crackle.</summary>
    public static byte[] ToBytes(float[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
        {
            var sample = (short)(MathF.Tanh(samples[i]) * short.MaxValue);
            bytes[i * 2] = (byte)sample;
            bytes[i * 2 + 1] = (byte)(sample >> 8);
        }
        return bytes;
    }
}
