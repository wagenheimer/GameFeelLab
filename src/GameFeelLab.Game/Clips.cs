namespace GameFeelLab.Game;

/// <summary>One file in Assets/Sounds for each name. tools/prepare_sounds.py says what each one is made of.</summary>
public enum Sfx
{
    Jump, Land, Swing, Click, Thump, Debris, Hurt, Death, Coin, Checkpoint, Windup, EnemyStrike,
    Win, Combo, ComboLost, Select, Swap, Refuse, Settle, LowMoves,
}

/// <summary>
/// Loads the sounds, which are embedded in the program, and builds the two music loops. The speakers and the video
/// capture both read from here, so a recording always sounds like the game. Clips are mono, from -1 to 1, at 44.1 kHz.
/// </summary>
public static class Clips
{
    public const int Rate = 44100;

    private const int HeaderBytes = 44;     // the script always writes the plain header
    private const float LoopSeconds = 4f;   // eight beats at 120 per minute
    private const float PadLevel = 0.045f;  // each note of the chord; the music stays far under the hits

    public static float[] Create(Sfx sfx) => Load(sfx.ToString());

    /// <summary>Four low chords, one per second. Slow edges and a slight detune keep it soft.</summary>
    public static float[] CreatePad()
    {
        float[][] chords = [[110f, 164.8f, 261.6f], [87.3f, 130.8f, 220f], [98f, 146.8f, 246.9f], [82.4f, 123.5f, 207.7f]];
        var data = new float[(int)(LoopSeconds * Rate)];
        for (var i = 0; i < data.Length; i++)
        {
            var inChord = i % Rate / (float)Rate;
            var fade = MathF.Sin(MathF.PI * inChord); // rises and falls once per chord, so the loop has no edge
            foreach (var note in chords[i / Rate])
                data[i] += (MathF.Sin(MathF.Tau * note * inChord) + MathF.Sin(MathF.Tau * note * 1.004f * inChord)) * fade * PadLevel;
        }
        return data;
    }

    /// <summary>Kick, snare and hat. The volume follows the tension of the moment.</summary>
    public static float[] CreateDrums()
    {
        var loop = new float[(int)(LoopSeconds * Rate)];
        float[] kick = Load("Kick"), snare = Load("Snare"), hat = Load("Hat");
        for (var half = 0; half < 16; half++)
        {
            var start = half * Rate / 4;
            Add(loop, hat, start);
            if (half % 4 == 0) Add(loop, kick, start);
            if (half % 4 == 2) Add(loop, snare, start);
        }
        return loop;
    }

    private static float[] Load(string name)
    {
        using var stream = typeof(Clips).Assembly.GetManifestResourceStream($"{name}.wav")
            ?? throw new InvalidOperationException($"Missing embedded sound: {name}.wav");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var samples = new float[(bytes.Length - HeaderBytes) / 2];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = BitConverter.ToInt16(bytes, HeaderBytes + i * 2) / (float)short.MaxValue;
        return samples;
    }

    private static void Add(float[] target, float[] clip, int start)
    {
        for (var i = 0; i < clip.Length && start + i < target.Length; i++) target[start + i] += clip[i];
    }
}
