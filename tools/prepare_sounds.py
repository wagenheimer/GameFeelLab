"""Builds the sounds of the game from four public domain (CC0) packs by Kenney, https://kenney.nl

    python tools/prepare_sounds.py FOLDER_WITH_THE_PACKS

The folder needs the packs "impact-sounds", "interface-sounds", "rpg-audio" and "music-jingles", each one extracted in
a folder with that name. Needs numpy and ffmpeg. The results go to src/GameFeelLab.Game/Assets/Sounds and are kept
in the repository, so this is only needed to change a sound.

Every clip loses its silent start, so it is heard on the tick it is played, and ends in a fade. Levels are relative:
the hit is the loudest thing in the game and everything else stays under it.
"""
import glob
import os
import subprocess
import sys

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "src", "GameFeelLab.Game", "Assets", "Sounds")


def load(packs, name, speed=1.0):
    """Reads one file, by name. Speed above 1 is higher and shorter."""
    found = glob.glob(os.path.join(packs, "*", "**", name + ".ogg"), recursive=True)
    if len(found) != 1:
        raise SystemExit(f"Expected one {name}.ogg, found {len(found)}")
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", found[0], "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    data = np.frombuffer(raw, np.float32).astype(np.float64)
    data = data[np.argmax(np.abs(data) > np.abs(data).max() * 0.05):]
    if speed != 1.0:
        data = np.interp(np.arange(0, len(data) - 1, speed), np.arange(len(data)), data)
    return data / np.abs(data).max()


def band(data, low=None, high=None):
    """Keeps only one part of the spectrum. The edges are soft, so nothing rings."""
    padded = np.concatenate([data, np.zeros(4096)])
    spectrum, freq = np.fft.rfft(padded), np.maximum(np.fft.rfftfreq(len(padded), 1 / RATE), 1.0)
    if low:
        spectrum /= np.sqrt(1 + (low / freq) ** 6)
    if high:
        spectrum /= np.sqrt(1 + (freq / high) ** 6)
    return np.fft.irfft(spectrum, len(padded))[:len(data)]


def drive(data, amount):
    """Saturation. It adds overtones to the low sounds, which is what a laptop speaker can reproduce of them."""
    return np.tanh(data * amount) / np.tanh(amount)


def mix(*parts):
    """Each part is (sound, start in seconds, level)."""
    total = np.zeros(max(int(start * RATE) + len(data) for data, start, _ in parts))
    for data, start, level in parts:
        at = int(start * RATE)
        total[at:at + len(data)] += data * level
    return total


def finish(data, peak, seconds):
    data = data[:int(seconds * RATE)].copy()
    fade = min(len(data) // 3, int(0.06 * RATE))
    data[-fade:] *= np.linspace(1, 0, fade) ** 2
    return data / np.abs(data).max() * peak


def build(packs):
    def one(name, speed=1.0):
        return load(packs, name, speed)

    # The three layers use different parts of the spectrum and different moments, so none hides another.
    click = band(one("impactMetal_light_000"), low=900)
    # The low part is felt on good speakers; the wood and the plank are what small speakers, deaf below 200 Hz, can play.
    body = band(mix((one("impactPlank_medium_000", 0.85), 0, 1.0), (one("impactPunch_medium_000"), 0, 0.8)), low=220, high=1400)
    thump = mix((drive(mix((one("impactPunch_heavy_000"), 0, 1.0), (one("impactSoft_heavy_000"), 0, 0.8)), 3.5), 0, 1.0),
                (drive(body / np.abs(body).max(), 4.0), 0, 0.75))
    # Small pieces of wood and stone falling after the blow, each one softer than the last.
    pieces = ["impactWood_light_000", "impactPlank_medium_001", "impactWood_light_002", "impactGlass_light_001",
              "impactWood_light_003", "impactPlank_medium_003", "impactWood_light_004"]
    times = [0.07, 0.115, 0.155, 0.215, 0.27, 0.345, 0.43]
    debris = band(mix(*[(one(name, 1.25), at, 0.86 ** i) for i, (name, at) in enumerate(zip(pieces, times))]), low=350)

    def silence(data, seconds):  # keeps the delay that belongs to the layer
        return np.concatenate([np.zeros(int(seconds * RATE)), data])

    return {
        "Click": finish(click, 0.55, 0.09),
        "Thump": finish(silence(thump, 0.012), 0.95, 0.30),
        "Debris": finish(debris, 0.72, 0.62),
        "Jump": finish(mix((band(one("cloth1", 1.5), low=300), 0, 0.8), (one("impactSoft_medium_001", 1.6), 0, 0.5)), 0.34, 0.16),
        "Land": finish(mix((one("footstep_carpet_001"), 0, 1), (one("footstep_concrete_001"), 0, 0.5)), 0.40, 0.14),
        "Swing": finish(band(one("knifeSlice", 1.5), low=250, high=5000), 0.26, 0.17),
        "Hurt": finish(drive(mix((one("impactPunch_medium_001"), 0, 1), (one("error_004", 0.6), 0.02, 0.35)), 1.8), 0.62, 0.28),
        "Death": finish(mix((one("impactPunch_heavy_002", 0.8), 0, 0.9), (one("jingles_PIZZI05"), 0.16, 0.8)), 0.62, 0.75),
        "Coin": finish(mix((one("glass_005"), 0, 0.7), (one("glass_005", 1.335), 0.06, 1), (one("handleCoins", 1.2), 0, 0.3)), 0.34, 0.26),
        "Checkpoint": finish(one("confirmation_001"), 0.36, 0.29),
        "Windup": finish(mix((one("error_004"), 0, 0.8), (one("error_004", 1.335), 0.12, 1)), 0.40, 0.24),
        "EnemyStrike": finish(mix((band(one("knifeSlice2", 0.9), low=150, high=3000), 0, 0.7), (one("impactWood_heavy_001"), 0.05, 0.8)), 0.42, 0.24),
        "Win": finish(one("jingles_PIZZI02"), 0.55, 0.96),
        "Combo": finish(one("glass_006"), 0.36, 0.13),
        "ComboLost": finish(one("question_004"), 0.20, 0.33),
        "Select": finish(one("click_002"), 0.30, 0.06),
        "Swap": finish(mix((one("drop_002"), 0, 0.6), (band(one("cloth2", 1.6), low=300), 0, 0.6)), 0.28, 0.16),
        "Refuse": finish(one("error_006"), 0.34, 0.24),
        "Settle": finish(one("impactWood_medium_001"), 0.24, 0.11),
        "LowMoves": finish(one("question_002"), 0.46, 0.33),
        # For the music.
        "Kick": finish(drive(one("impactSoft_heavy_002"), 1.6), 0.55, 0.22),
        "Snare": finish(mix((one("impactPlank_medium_002"), 0, 1), (band(one("scratch_002"), low=2500), 0, 0.3)), 0.34, 0.12),
        "Hat": finish(band(one("tick_002"), low=5000), 0.12, 0.05),
    }


def main():
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    os.makedirs(OUT, exist_ok=True)
    for name, data in build(sys.argv[1]).items():
        pcm = (np.clip(data, -1, 1) * 32767).astype("<i2").tobytes()
        # A plain 44-byte header: the game reads exactly this format.
        header = b"RIFF" + (36 + len(pcm)).to_bytes(4, "little") + b"WAVEfmt " + (16).to_bytes(4, "little") \
            + (1).to_bytes(2, "little") + (1).to_bytes(2, "little") + RATE.to_bytes(4, "little") + (RATE * 2).to_bytes(4, "little") \
            + (2).to_bytes(2, "little") + (16).to_bytes(2, "little") + b"data" + len(pcm).to_bytes(4, "little")
        with open(os.path.join(OUT, name + ".wav"), "wb") as file:
            file.write(header + pcm)
        print(f"{name}: {len(data) / RATE:.2f} s")


if __name__ == "__main__":
    main()
