namespace GameFeelLab.Game;

public enum Sfx
{
    Jump, Land, Swing, ThinHit, Click, Thump, Debris, Hurt, Death, Coin, Checkpoint, Windup, EnemyStrike,
    Win, Combo, ComboLost, Select, Swap, Refuse, Settle, LowMoves,
}

/// <summary>
/// Makes every sound with arithmetic, so the project has no audio files and no licences to track.
/// Clips are mono samples from -1 to 1 at 44.1 kHz.
/// </summary>
public static class Synth
{
    public const int Rate = 44100;

    /// <summary>Length of the music loop: eight beats at 120 per minute.</summary>
    private const float LoopSeconds = 4f;

    public static float[] Create(Sfx sfx) => sfx switch
    {
        Sfx.Jump => Tone(0.14f, 260f, 520f, 0.35f, 9f),
        Sfx.Land => Noise(0.07f, 900f, 0.35f, 45f),
        Sfx.Swing => Noise(0.11f, 2600f, 0.22f, 24f),

        // What a hit sounds like with one plain sound.
        Sfx.ThinHit => Tone(0.05f, 700f, 520f, 0.32f, 50f),

        // The three layers of an impact: attack, body and tail.
        Sfx.Click => Noise(0.025f, 9000f, 0.75f, 130f),
        Sfx.Thump => Tone(0.24f, 170f, 46f, 0.95f, 13f),
        Sfx.Debris => Noise(0.32f, 3200f, 0.3f, 11f),

        Sfx.Hurt => Tone(0.2f, 420f, 150f, 0.45f, 11f),
        Sfx.Death => Tone(0.5f, 380f, 70f, 0.5f, 5f),
        Sfx.Coin => Join(Tone(0.05f, 990f, 990f, 0.25f, 8f), Tone(0.2f, 1320f, 1320f, 0.28f, 15f)),
        Sfx.Checkpoint => Join(Tone(0.09f, 523f, 523f, 0.28f, 6f), Tone(0.22f, 784f, 784f, 0.3f, 11f)),
        Sfx.Windup => Join(Tone(0.09f, 620f, 620f, 0.35f, 4f), Tone(0.16f, 880f, 930f, 0.4f, 9f)),
        Sfx.EnemyStrike => Noise(0.13f, 1700f, 0.4f, 21f),
        Sfx.Win => Join(Tone(0.11f, 523f, 523f, 0.3f, 5f), Tone(0.11f, 659f, 659f, 0.3f, 5f), Tone(0.42f, 1047f, 1047f, 0.34f, 6f)),
        Sfx.Combo => Tone(0.12f, 660f, 680f, 0.26f, 17f),
        Sfx.ComboLost => Tone(0.18f, 330f, 220f, 0.2f, 13f),
        Sfx.Select => Tone(0.04f, 880f, 880f, 0.16f, 40f),
        Sfx.Swap => Noise(0.09f, 1900f, 0.22f, 26f),
        Sfx.Refuse => Tone(0.14f, 200f, 160f, 0.35f, 16f),
        Sfx.Settle => Noise(0.05f, 700f, 0.4f, 60f),
        Sfx.LowMoves => Join(Tone(0.09f, 740f, 740f, 0.3f, 9f), Tone(0.16f, 554f, 554f, 0.3f, 12f)),
        _ => throw new ArgumentOutOfRangeException(nameof(sfx), sfx, null),
    };

    /// <summary>Four soft chords, one per second.</summary>
    public static float[] CreatePad()
    {
        float[][] chords = [[220f, 261.6f, 329.6f], [174.6f, 220f, 261.6f], [196f, 246.9f, 293.7f], [164.8f, 207.7f, 246.9f]];
        return Fill(LoopSeconds, t =>
        {
            var inChord = t % 1f;
            var fade = Math.Min(1f, Math.Min(inChord, 1f - inChord) * 12f); // no click between chords
            return chords[(int)t % 4].Sum(f => MathF.Sin(MathF.Tau * f * inChord)) * fade * 0.05f;
        });
    }

    /// <summary>Kick, snare and hat. Its volume follows the tension of the moment.</summary>
    public static float[] CreateDrums()
    {
        var loop = new float[(int)(LoopSeconds * Rate)];
        float[] kick = Tone(0.2f, 140f, 45f, 0.5f, 15f), snare = Noise(0.14f, 4200f, 0.24f, 22f), hat = Noise(0.04f, 11000f, 0.12f, 80f);
        for (var half = 0; half < 16; half++)
        {
            var start = half * Rate / 4;
            Add(loop, hat, start);
            if (half % 4 == 0) Add(loop, kick, start);
            if (half % 4 == 2) Add(loop, snare, start);
        }
        return loop;
    }

    private static void Add(float[] target, float[] clip, int start)
    {
        for (var i = 0; i < clip.Length && start + i < target.Length; i++) target[start + i] += clip[i];
    }

    private static float[] Fill(float seconds, Func<float, float> sample)
    {
        var data = new float[(int)(seconds * Rate)];
        for (var i = 0; i < data.Length; i++) data[i] = sample(i / (float)Rate);
        return data;
    }

    /// <summary>Tone that slides between two pitches and fades out. A little third harmonic keeps it audible on phones.</summary>
    private static float[] Tone(float seconds, float from, float to, float volume, float decay)
    {
        var phase = 0f;
        return Fill(seconds, t =>
        {
            phase += MathF.Tau * (from + (to - from) * t / seconds) / Rate;
            return (MathF.Sin(phase) + MathF.Sin(phase * 3f) * 0.18f) * volume * Envelope(t, seconds, decay);
        });
    }

    /// <summary>Noise through a one-pole low-pass filter. The fixed seed keeps every build sounding the same.</summary>
    private static float[] Noise(float seconds, float cutoff, float volume, float decay)
    {
        var random = new Random(1);
        var blend = 1f - MathF.Exp(-MathF.Tau * cutoff / Rate);
        var gain = volume / MathF.Sqrt(blend); // darker noise loses level, so give it back
        var last = 0f;
        return Fill(seconds, t =>
        {
            last += (random.NextSingle() * 2f - 1f - last) * blend;
            return Math.Clamp(last * gain, -1f, 1f) * Envelope(t, seconds, decay);
        });
    }

    /// <summary>1 ms fade in and a fade out that always ends at zero, so nothing clicks.</summary>
    private static float Envelope(float t, float seconds, float decay) =>
        Math.Min(1f, t * 1000f) * MathF.Exp(-decay * t) * Math.Min(1f, (seconds - t) * 200f);

    private static float[] Join(params float[][] clips) => [.. clips.SelectMany(clip => clip)];
}
