#!/usr/bin/env python3
"""Cuts the punch sounds from the recording in Assets/ThirdParty/Freesound. The kicks are in tools/make_blows.py.

Usage: python3 tools/cut_hits.py        (needs ffmpeg)
The recording is trimmed to the moment of contact, so the sound lands on the hit, and saved at three pitches, so a
combo does not repeat itself. The recording is not changed.
"""
import array
import math
import subprocess
import wave
from pathlib import Path

RATE = 44100
ROOT = Path(__file__).resolve().parent.parent / "Assets"
SOURCE = ROOT / "ThirdParty/Freesound"
OUT = ROOT / "Threnos/Audio"

PUNCH = ("799658__katzuyitsu__light-punch.wav", 0.044)
MOST_PEAK = 0.95
FADE_IN = 0.001
WINDOW = 0.05

# Name: recording and its contact in seconds, three pitches, length in seconds, loudness in dB, channels.
# Unity plays a file with one channel 3 dB quieter, so the hard hits have two.
SOUNDS = {
    "punch-light": (PUNCH, (1.08, 1.02, 1.14), 0.24, -13.0, 1),
    "punch-heavy": (PUNCH, (0.90, 0.86, 0.94), 0.34, -9.5, 2),
}


def read(name, start, pitch):
    """Reads one recording as mono from the contact on. Playing it faster also raises it."""
    command = ["ffmpeg", "-v", "error", "-i", str(SOURCE / name), "-af",
               f"aresample={RATE},atrim=start={start},asetrate={round(RATE * pitch)},aresample={RATE}",
               "-ac", "1", "-f", "f32le", "-"]
    return array.array("f", subprocess.run(command, check=True, capture_output=True).stdout)


def loudest(sound):
    """The loudest short stretch in dB, which is closer to how loud a hit seems than its peak."""
    size = int(WINDOW * RATE)
    total = best = sum(x * x for x in sound[:size])
    for i in range(size, len(sound)):
        total += sound[i] ** 2 - sound[i - size] ** 2
        best = max(best, total)
    return 10 * math.log10(best / size)


def cut(name, recording, pitch, seconds, loudness, channels):
    sound = read(*recording, pitch)[:int(seconds * RATE)]
    fade_from = len(sound) // 2
    for i in range(len(sound)):
        fade = 0.5 + 0.5 * math.cos(math.pi * max(0, i - fade_from) / (len(sound) - fade_from))
        sound[i] *= min(1.0, i / (FADE_IN * RATE)) * fade
    gain = 10 ** ((loudness - loudest(sound)) / 20)
    gain = min(gain, MOST_PEAK / max(abs(x) for x in sound))
    data = array.array("h", (int(32767 * gain * x) for x in sound for _ in range(channels)))
    with wave.open(str(OUT / f"{name}.wav"), "wb") as file:
        file.setnchannels(channels)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(data.tobytes())
    peak = gain * max(abs(x) for x in sound)
    print(f"{name}: {len(sound) / RATE:.2f} s, peak {peak:.2f}, {loudest([gain * x for x in sound]):.1f} dB")


def main():
    for name, (recording, pitches, seconds, loudness, channels) in SOUNDS.items():
        for number, pitch in enumerate(pitches, start=1):
            cut(f"{name}-{number}", recording, pitch, seconds, loudness, channels)


if __name__ == "__main__":
    main()
