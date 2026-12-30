using GameFeelLab.Core;

namespace GameFeelLab.Game;

public enum ThemeName { Dark, Light }

public enum Language { En, Pt }

public enum Room { Action, Match }

/// <summary>
/// Command line. Without arguments the game opens normally.
/// <code>
/// --demo NAME       opens on a demo: a technique, "Match" (everything on) or "Match.TECHNIQUE"
/// --capture FOLDER  renders that demo to PNG frames and two WAV files, then quits
/// --every N         keeps one frame out of N (default 1, which gives 60 fps)
/// --size WxH        size of the captured frames (default 1920x1080)
/// --theme dark|light   --lang en|pt   --boxes
/// </code>
/// </summary>
public sealed record Options(
    Technique? Demo = null, Room Room = Room.Action, string? CaptureFolder = null, int Every = 1,
    int Width = 1920, int Height = 1080, ThemeName? Theme = null, Language? Language = null, bool Boxes = false)
{
    public bool HasDemo => Demo is not null || Room == Room.Match;

    public static Options Parse(string[] args)
    {
        var options = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => ++i < args.Length ? args[i] : throw new ArgumentException($"{args[i - 1]} needs a value.");
            options = args[i] switch
            {
                "--demo" => WithDemo(options, Next()),
                "--capture" => options with { CaptureFolder = Path.GetFullPath(Next()) },
                "--every" => options with { Every = Positive(Next()) },
                "--size" => WithSize(options, Next()),
                "--theme" => options with { Theme = Named<ThemeName>(Next()) },
                "--lang" => options with { Language = Named<Language>(Next()) },
                "--boxes" => options with { Boxes = true },
                _ => throw new ArgumentException($"Unknown option: {args[i]}"),
            };
        }

        if (options.CaptureFolder is not null && !options.HasDemo) throw new ArgumentException("--capture needs --demo.");
        return options;
    }

    private static Options WithDemo(Options options, string name) =>
        name.Equals("Match", StringComparison.OrdinalIgnoreCase) ? options with { Room = Room.Match }
        : name.StartsWith("Match.", StringComparison.OrdinalIgnoreCase) ? options with { Room = Room.Match, Demo = MatchTechnique(name["Match.".Length..]) }
        : options with { Demo = Named<Technique>(name) };

    private static Technique MatchTechnique(string name)
    {
        var technique = Named<Technique>(name);
        return MatchBoard.Uses(technique) ? technique : throw new ArgumentException($"{technique} has no demo in the match-3.");
    }

    private static Options WithSize(Options options, string size)
    {
        var parts = size.Split('x');
        if (parts.Length != 2) throw new ArgumentException("--size looks like 1920x1080.");
        return options with { Width = Positive(parts[0]), Height = Positive(parts[1]) };
    }

    private static T Named<T>(string text) where T : struct, Enum =>
        Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw new ArgumentException($"{text} is not one of: {string.Join(", ", Enum.GetNames<T>())}");

    private static int Positive(string text) =>
        int.TryParse(text, out var value) && value > 0 ? value : throw new ArgumentException($"Not a positive number: {text}");
}
