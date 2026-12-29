# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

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
