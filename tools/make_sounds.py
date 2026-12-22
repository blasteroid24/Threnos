#!/usr/bin/env python3
"""Makes the training room's sounds from pure math, so every one of them is ours.

Usage: python3 tools/make_sounds.py
Writes WAV files to Assets/Threnos/Audio. The same code always gives the same files.
"""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets/Threnos/Audio"

# Partials of a struck bell: frequency ratio, loudness, how fast it fades compared to the others.
BELL = [(0.5, 0.45, 0.6), (1.0, 1.0, 1.0), (1.19, 0.55, 1.3), (1.5, 0.35, 1.6), (2.0, 0.6, 1.8), (2.74, 0.3, 2.6),
        (3.76, 0.2, 3.6), (5.1, 0.1, 5.0)]


def samples(seconds):
    return range(int(seconds * RATE))


def bell(pitch, seconds, fade):
    out = []
    for i in samples(seconds):
        t = i / RATE
        out.append(sum(loud * math.exp(-fade * speed * t) * math.sin(2 * math.pi * pitch * ratio * t)
                       for ratio, loud, speed in BELL) * min(1.0, t / 0.002))
    return out


def thump(start, end, seconds, fade, crack, seed):
    """A falling low tone for weight, with a short burst of noise for the contact."""
    noise = random.Random(seed)
    out, phase, low = [], 0.0, 0.0
    for i in samples(seconds):
        t = i / RATE
        phase += 2 * math.pi * (end + (start - end) * math.exp(-t * 38)) / RATE
        low += 0.35 * (noise.uniform(-1, 1) - low)
        out.append(math.sin(phase) * math.exp(-fade * t) + crack * low * math.exp(-t * 85))
    return [math.tanh(1.6 * x) for x in out]


def whoosh(seconds, brightness, seed):
    noise = random.Random(seed)
    out, low, lower = [], 0.0, 0.0
    for i in samples(seconds):
        x = i / (seconds * RATE)
        swell = math.sin(math.pi * x) ** 2
        cut = brightness * (0.25 + 0.75 * swell)
        low += cut * (noise.uniform(-1, 1) - low)
        lower += 0.03 * (low - lower)
        out.append((low - lower) * swell)
    return out


def snap(seed):
    noise = random.Random(seed)
    return [(noise.uniform(-1, 1) * math.exp(-t * 160) + 0.7 * math.sin(2 * math.pi * 1900 * t) * math.exp(-t * 70))
            for t in (i / RATE for i in samples(0.16))]


def refused():
    return [math.sin(2 * math.pi * 130 * t) * math.exp(-t * 26) * (1 if t < 0.09 else 0.8)
            for t in (i / RATE for i in samples(0.2))]


def save(name, sound, peak):
    loudest = max(abs(x) for x in sound)
    tail = int(0.008 * RATE)
    data = bytearray()
    for i, x in enumerate(sound):
        fade = min(1.0, (len(sound) - 1 - i) / tail)  # end at silence, so it never clicks
        data += struct.pack("<h", int(32767 * peak * x / loudest * fade))
    with wave.open(str(OUT / f"{name}.wav"), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(bytes(data))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    save("whoosh-light", whoosh(0.16, 0.5, 1), 0.5)
    save("whoosh-heavy", whoosh(0.26, 0.3, 2), 0.7)
    save("hit-light", thump(210, 95, 0.16, 26, 1.5, 3), 0.7)
    save("hit-medium", thump(180, 72, 0.24, 17, 1.7, 4), 0.85)
    save("hit-heavy", thump(150, 46, 0.42, 9, 2.0, 5), 0.95)
    save("refused", refused(), 0.5)
    save("snap", snap(6), 0.8)
    save("needle", bell(1567.98, 1.1, 4.0), 0.55)
    # A minor-key ladder: A, C, D, E, G.
    for number, pitch in enumerate((440.0, 523.25, 587.33, 659.25, 783.99), start=1):
        save(f"note-{number}", bell(pitch, 1.3, 3.2), 0.6)
    save("deep-bell", bell(110.0, 4.5, 0.9), 0.95)


if __name__ == "__main__":
    main()
