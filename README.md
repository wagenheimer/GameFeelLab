# 🎮 Game Feel Lab

**The same little game, twelve tricks, one switch for each.**

Turn a game feel technique on, play, turn it off, and feel what it was doing. Every technique has a split screen demo and a short, commented piece of C# you can take to your own game.

[Download for Windows](https://github.com/wagenheimer/GameFeelLab/releases/latest) · [Report a problem](https://github.com/wagenheimer/GameFeelLab/issues) · [More open source](https://wagenheimer.com/opensource) · [Changelog](CHANGELOG.md)

[![Build and test](https://github.com/wagenheimer/GameFeelLab/actions/workflows/ci.yml/badge.svg)](https://github.com/wagenheimer/GameFeelLab/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/wagenheimer/GameFeelLab)](https://github.com/wagenheimer/GameFeelLab/releases/latest)
![MonoGame 3.8.6](https://img.shields.io/badge/MonoGame-3.8.6-E73C00)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![C#](https://img.shields.io/badge/C%23-14-239120)
![Platform: Windows](https://img.shields.io/badge/platform-Windows-0078D4)
![Techniques: 12](https://img.shields.io/badge/techniques-12-FFC629)
![Languages: EN, PT-BR](https://img.shields.io/badge/languages-EN%20%7C%20PT--BR-2F7DF6)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

![Coyote Time: the same jump falls without it and works with it](docs/images/coyote-time.gif)

*Same presses on both sides. The jump came 50 ms after leaving the ledge.*

## Get it

**Just play (Windows):** download the zip from the [latest release](https://github.com/wagenheimer/GameFeelLab/releases/latest), extract it and open `GameFeelLab.exe`. Nothing else to install. The file is not signed, so Windows may ask you to confirm the first time.

**From the source:** install the [.NET 10 SDK](https://dotnet.microsoft.com/download) or newer, then:

```bash
git clone https://github.com/wagenheimer/GameFeelLab.git
cd GameFeelLab
dotnet run --project src/GameFeelLab.Game
```

There is no content pipeline and no asset to download. The drawings and sounds are made in code.

The game has been run on Windows. It uses MonoGame DesktopGL, which also supports Linux and macOS. The Linux build is compiled and its tests run on every push, but nobody has played it there yet. If you do, please [tell me how it went](https://github.com/wagenheimer/GameFeelLab/issues).

## Versions

| Version | Date | Where |
| --- | --- | --- |
| 0.1.0 | 2026-12-29 | [GitHub release](https://github.com/wagenheimer/GameFeelLab/releases/tag/v0.1.0), Windows x64 |

## The twelve techniques

| | Technique | Without it | With it | Value | Where to look |
| --- | --- | --- | --- | --- | --- |
| F1 | **Input Buffering** | A press counts only on its exact tick | A press made early waits for its moment | 100 ms | `World.Player.cs` |
| F2 | **Coyote Time** | No floor, no jump | The jump still works just after the ledge | 100 ms | `World.Player.cs` |
| F3 | **Forgiving Hurtbox** | You can be hurt anywhere on the drawing | Only a smaller area inside it can be hurt | 5 px sides, 7 px top | `World.Combat.cs` |
| F4 | **Hit Stop** | Hits pass through | The game freezes for an instant on contact | 50 ms, 100 ms on a kill | `World.Combat.cs` |
| F5 | **Layered Impact Sound** | One thin sound | Click and thump, plus debris on a kill, at changing pitches | 2 or 3 layers | `Sound.cs`, `Synth.cs` |
| F6 | **Combo Meter** | Every hit is worth the same | Varied hits in a row multiply the score | 2 s, up to x8 | `World.cs` |
| F7 | **Telegraphed Danger** | The enemy attacks with no warning | Pose, sound and marked area come first | 600 ms | `World.Combat.cs` |
| F8 | **So Close** | "You lost" | Shows how far you really got | the real number | `ActionView.cs` |
| F9 | **Instant Retry** | Animation, loading, back to the start | One press, back at the checkpoint | 200 ms | `World.cs` |
| F10 | **Risk and Reward** | One path | A safe path and a dangerous one that pays triple | 3 or 9 coins | `LevelBuilder.cs` |
| F11 | **Teach, Test, Twist** | The hard jump comes first | Safe jump, real jump, jump with a surprise | 3 steps | `LevelBuilder.cs` |
| F12 | **Tension and Release** | Eight enemies in an even line | The same eight in growing waves, with rest between | 2, 3 and 3 | `LevelBuilder.cs` |

All the numbers live in [`Tuning.cs`](src/GameFeelLab.Core/Tuning.cs). They are starting points, not rules. Change one and play again.

"Without it" means the technique is missing. Nothing is made worse on purpose to win the comparison: both sides get the same art, the same particles and the same physics. Layered Impact Sound is also louder than the plain sound, because layers add up.

## In motion

| | |
| --- | --- |
| ![Input Buffering](docs/images/input-buffering.gif) | ![Telegraphed Danger](docs/images/telegraphed-danger.gif) |
| **Input Buffering:** the second jump was pressed 67 ms before landing | **Telegraphed Danger:** the same cautious bot, with and without a warning |
| ![Combo Meter](docs/images/combo-meter.gif) | ![Instant Retry](docs/images/instant-retry.gif) |
| **Combo Meter:** the same kind of fight, a different score | **Instant Retry:** one side is already playing again |

### Does it work in a casual game?

![The match-3 room, plain on the left and with the techniques on the right](docs/images/match-3.gif)

The match-3 room reuses seven of the ideas, adapted. Input Buffering saves the move you make while pieces are still falling. Telegraphed Danger becomes a warning when moves are running out. So Close shows how many pieces were really missing.

## Screenshots

| | |
| --- | --- |
| ![Split screen in the light theme, in Portuguese](docs/images/split-screen-light.png) | ![Match-3 room in the dark theme](docs/images/match-3-dark.png) |
| Split screen, light theme, Portuguese | Match-3 room, dark theme, English |

## Controls

| Key | Action |
| --- | --- |
| Arrows or A/D | Run, or move the cursor in the match-3 |
| Space, Up or W | Jump. In the match-3, Space picks a piece |
| J or X | Hit |
| F1 to F12 | Switch a technique on or off |
| Enter | Start or stop the demo of the highlighted technique |
| Tab | Change room |
| V | Split screen: your input goes to both sides |
| B | In split screen, choose which side you hear |
| G, H | Slow motion, collision boxes |
| N | All techniques on or off |
| T, L, M | Theme, language, sound |
| R | Restart. In the match-3 it also deals a new board |
| Alt+Enter, Esc | Full screen, quit |

A gamepad works too: stick or D-pad to move, A to jump, X to hit. The buttons on screen do the same as the keys.

## Use a technique in your game

The simulation does not know MonoGame exists, so the code is easy to carry to Unity, Godot or anything else. This is all there is to Coyote Time and Input Buffering:

```csharp
// Remember the floor for a moment after leaving it.
// The + 1 is there because the first tick of the fall already counts down.
coyoteLeft = grounded ? CoyoteTicks + 1 : Math.Max(0, coyoteLeft - 1);

// Remember a press for a moment.
jumpBuffer = jumpPressed ? BufferTicks + 1 : Math.Max(0, jumpBuffer - 1);

if (jumpBuffer > 0 && (grounded || coyoteLeft > 0))
{
    Jump();
    jumpBuffer = 0; // spend both, or a second jump comes out in mid-air
    coyoteLeft = 0;
}
```

## How it is built

```
src/GameFeelLab.Core    Rules only: worlds, levels, match-3, bots and demos. No MonoGame.
src/GameFeelLab.Game    Window, drawing, sound, panel and capture.
tests/                  Tests for the rules. They run the same demos you see on screen.
```

- **Fixed ticks.** The simulation always advances 60 times per second and depends only on its input. The same presses give the same result, which is what makes an honest split screen possible.
- **Two worlds.** Split screen is two independent `World` objects, each with its own `TechniqueSet`.
- **Events.** The rules report what happened (`Hit`, `Land`, `Death`) and the drawing and sound react to it.

### Tests

```bash
dotnet run --project tests/GameFeelLab.Core.Tests
```

### Record a demo

Any demo can be rendered to image files and one sound file per side. It does not depend on the speed of your computer.

```bash
dotnet run --project src/GameFeelLab.Game -- --demo CoyoteTime --capture captures/coyote
ffmpeg -framerate 60 -i captures/coyote/frame_%05d.png -i captures/coyote/with.wav -pix_fmt yuv420p coyote.mp4
```

Other options: `--demo Match`, `--every 3` to keep one frame in three, `--size 1280x720`, `--theme light`, `--lang pt` and `--boxes`. The GIFs above were made this way, with `--every 3`.

## Good to know

- So Close never invents a near miss. It only shows the progress that really happened, and I suggest you keep it that way.
- There is no save. Only the theme and the language are remembered, in your local application data folder. Nothing is sent anywhere.

## Contributing

Issues and pull requests are welcome, above all new techniques with a demo and a test. Please keep three rules: "off" means absent, never sabotaged; numbers go in `Tuning.cs`; and the rules stay free of MonoGame.

## Credits

Made by [Cezar Wagenheimer](https://wagenheimer.com), [Green Sauce Games](https://greensaucegames.com).

The idea came from two posts that gathered game design techniques, by [Jessica Daniels](https://x.com/Jessica74087045/status/2137682677822079089) and [Gogna](https://x.com/gognaa/status/2137959034422776174). The code, texts, drawings and sounds here are original.

Built with [MonoGame](https://monogame.net) (Ms-PL) and [FontStashSharp](https://github.com/FontStashSharp/FontStashSharp) (Zlib). The [Inter](https://github.com/rsms/inter) typeface is under the [SIL Open Font License](src/GameFeelLab.Game/Assets/OFL-Inter.txt). Every library in the download is listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=000000)](https://buymeacoffee.com/wagenheimer)

## License

[MIT](LICENSE). Use it, change it, ship it.
