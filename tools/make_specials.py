#!/usr/bin/env python3
"""Makes the sounds of the three specials and the finisher from one AI-made thunder strike.

Usage: python3 tools/make_specials.py        (needs ffmpeg and numpy)
Every sound is the same strike at another pitch and length, so the specials sound related. Bursts and strikes climb in
pitch and loudness, and strikes last longer than the gap between them, so a run of them flows together.
"""
import array
import subprocess
import wave
from concurrent.futures import ProcessPoolExecutor

import numpy as np

import make_blows
from make_sounds import OUT, RATE, count, drive, drop, fade, level, mix, room, write

SOURCE = OUT.parent.parent / "ThirdParty/Higgsfield/thunder.mp3"
# The best strike in the recording, in seconds.
START, LENGTH = 1.495, 0.5
# Phones cannot play the deepest bass, and it would use up the loudness.
FILTERS = "highpass=f=45,bass=g=-14:f=130,treble=g=2:f=2500"

# Name: pitch, seconds, how fast it fades, echo in seconds, echo amount, peak.
SPECIALS = {
    "special-needle": (1.25, 0.55, 5.5, 0.6, 0.35, 0.62),
    "special-snap": (1.12, 0.45, 8, 0.5, 0.35, 0.7),
    **{f"special-burst-{i + 1}": (pitch, 0.32, 11, 0.4, 0.3, 0.48 + 0.05 * i)
       for i, pitch in enumerate((0.9, 1.0, 1.12, 1.26, 1.42))},
    **{f"special-strike-{i + 1}": (pitch, 0.6, 4.6, 0.7, 0.35, 0.5 + 0.05 * i)
       for i, pitch in enumerate((0.8, 0.9, 1.0, 1.12, 1.26))},
    "special-final": (0.62, 1.6, 1.9, 1.8, 0.5, 0.95),
}

# How loud the loudest 50 ms of the last blow are on a phone at full volume (LUFS), like the ends of the other finishers.
FINAL_ON_A_PHONE = -7.5


def read(pitch):
    """Reads the strike as mono. Playing it faster also raises it."""
    command = ["ffmpeg", "-v", "error", "-i", str(SOURCE), "-af",
               f"aformat=channel_layouts=mono,aresample={RATE},atrim=start={START}:duration={LENGTH},"
               f"asetrate={round(RATE * pitch)},aresample={RATE},{FILTERS}", "-ac", "1", "-f", "f32le", "-"]
    return array.array("f", subprocess.run(command, check=True, capture_output=True).stdout)


def make(name):
    pitch, seconds, speed, echo, echo_amount, peak = SPECIALS[name]
    sound = read(pitch)[:count(seconds)]
    tail = min(count(0.12), len(sound) // 2)
    sound = [x * min(1.0, (len(sound) - 1 - i) / tail) for i, x in enumerate(sound)]
    sound = drive(fade(sound, speed, 0.002), 1.6)
    if name == "special-final":
        sound = mix((sound, 1.0, 0), (level(drop(120, 42, 0.9, 4.5, 16)), 0.55, 0))
    path = OUT / f"{name}.wav"
    said = write(path, room(sound, echo, echo_amount, 4500), peak)
    if name != "special-final":
        return said

    with wave.open(str(path)) as file:
        sides = np.frombuffer(file.readframes(file.getnframes()), "<i2").reshape(-1, file.getnchannels()) / 32768
    make_blows.write(path, make_blows.fit(sides if sides.shape[1] == 2 else np.repeat(sides, 2, 1), FINAL_ON_A_PHONE))
    return f"{name}: made as loud as the ends of the other finishers"


def main():
    with ProcessPoolExecutor() as pool:
        for line in pool.map(make, SPECIALS):
            print(line)


if __name__ == "__main__":
    main()
