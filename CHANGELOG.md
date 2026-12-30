# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.3.0] - 2026-12-29

### Added
- **The Hit Stop demo plays twice**, first at normal speed and then in slow motion around each hit, and writes over both sides how long the game froze (`HitStopStage`).

### Changed
- **Hit Stop can be seen as well as felt**: 133 ms on a hit and 267 ms on a finishing blow, before 83 and 167 (`Tuning`). While it lasts the camera closes in on the contact and the scenery fades; in the match-3 the other pieces fade.

### Fixed
- **The camera kept moving and shaking during a freeze**, which hid most of it. It now stops, and the shake comes when the game lets go (`ActionView`, `MatchView`).

## [0.2.0] - 2026-12-29

### Added
- **Every press of the jump button is visible**: a key at the top lights up while it is down, and a mark stays where the feet were with the result, such as "50 ms late: accepted" or "67 ms early: ignored". It works with the techniques on or off and on both sides of the split screen (`JumpPress`, `ActionView`). (83d474b)
- **One demo per technique in the match-3**, on two equal boards that differ only in that technique and start close to the moment that matters (`MatchDemos`). From the command line: `--demo Match.ComboMeter`. (83d474b)
- **Sound test** in the Layered Impact Sound demo: each layer alone, then all together, then the same scene heard without and with the technique, with lights that show which layers are playing (`LayeredSoundStage`, `LayerMeter`). (83d474b)

### Changed
- **Hits have weight.** The enemy flashes, flattens and slides back 24 px over several ticks instead of moving 12 px at once; a defeated enemy is thrown away spinning instead of vanishing; the camera shakes and a star marks the contact. The big enemy, which did not react at all, now leans back. All of this is the same with every technique on or off (`CharacterArt`, `ActionView`, `World.Combat`). (83d474b)
- **Hit Stop is longer**: 83 ms on a hit and 167 ms on a finishing blow, before 50 and 100 (`Tuning`). The stick is now level with the enemy during the freeze. (83d474b)
- **New sounds**, built from public domain recordings by Kenney instead of beeps made in code (`Clips`, `tools/prepare_sounds.py`). The music is much quieter. (83d474b)
- **Layered Impact Sound compares the same hit**: without it only the click plays, with it the very same click gains a thump and debris. Before, the plain side had a different sound. (83d474b)
- **The match-3 lists only its seven techniques.** The other five are gone from the panel, their keys do nothing there, and "Turn all on" leaves the choices of the action room alone (`Panel`, `LabGame`). (83d474b)
- **Match-3 differences are easy to see**: an arrow over a saved move and a cross over a lost one, points on every match and a large multiplier, a red frame when moves are running out, the time spent waiting after a defeat, and a flash held by Hit Stop (`MatchView`). (83d474b)

### Performance
- **The window opens sooner**, in about 0.8 s instead of 1.6 s on the computer used for testing, because SDL no longer looks for controllers through DirectInput (`Program`). Old generic gamepads that only speak DirectInput need `SDL_DIRECTINPUT_ENABLED=1`. Openings of ten seconds or more were still seen now and then on that computer, and their cause is not known yet. (83d474b)

### Internal
- New tests: the match-3 demos, the timing reported for a jump press and the slide after a hit. (83d474b)

## [0.1.0] - 2026-12-29

### Added
- **Action room** with twelve techniques that can be switched on and off while playing, using F1 to F12 or the mouse: Input Buffering, Coyote Time, Forgiving Hurtbox, Hit Stop, Layered Impact Sound, Combo Meter, Telegraphed Danger, So Close, Instant Retry, Risk and Reward, Teach Test Twist, and Tension and Release (`GameFeelLab.Core`).
- **Match-3 room** that applies seven of the same ideas to a casual game (`MatchBoard`).
- **Split screen** that sends the same input to a side without techniques and a side with them (`Stage`).
- **Twelve demos**, one per technique, that play by themselves and show the difference (`Demos`, `Bot`). The tests run the same demos.
- **Slow motion** at a quarter of the speed and a view of the **collision boxes**.
- **Sound made in code**, including the three layers of an impact and drums that follow the tension of the fight (`Synth`).
- **Capture mode** that renders any demo to PNG frames and one WAV file per side, always at 60 ticks per second (`Capture`).
- **Light and dark themes**, and English and Brazilian Portuguese. Both follow the system until the player chooses, and the choice is saved (`Palette`, `Texts`, `Settings`).
- **Keyboard, mouse and gamepad** input (`Controls`).

### Internal
- Continuous integration builds and tests on Windows and Linux. Pushing a `v*` tag publishes a Windows download.
