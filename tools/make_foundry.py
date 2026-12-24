#!/usr/bin/env python3
"""Makes the sound of the bell foundry from pure math: furnaces, metal running into a mold, and water on stone.

Usage: python3 tools/make_foundry.py [output folder]        (needs numpy)
It goes round without a seam, because every noise is built to repeat after exactly one loop, and whatever crosses the end
goes on at the start. The same code always gives the same file.
"""
import sys
import wave
from pathlib import Path

import numpy as np

RATE = 44100
SECONDS = 24
FRAMES = RATE * SECONDS
OUT = Path(__file__).resolve().parent.parent / "Assets/Threnos/Audio"
PEAK = 0.6
# The same as the sea and the train, so no arena is louder than another.
TARGET_RMS = 0.095

TIME = np.arange(FRAMES) / RATE
PITCH = np.fft.rfftfreq(FRAMES, 1 / RATE)

# Where each fire burns, from -1 on the left to 1 on the right, and how strong it is.
FIRES = ((-0.7, 1.0), (0.6, 0.85), (0.1, 0.5))
CRACKLES_PER_SECOND = 2.6
DROPS = 15


def noise(source, low, high, order=2):
    """Repeats after one loop, because it is made of whole waves only."""
    shape = 1 / np.sqrt((1 + (low / np.maximum(PITCH, 1e-3)) ** (2 * order)) * (1 + (PITCH / high) ** (2 * order)))
    out = np.fft.irfft(shape * np.exp(2j * np.pi * source.random(len(PITCH))), FRAMES)
    return out / out.std()


def slow(source, most, least=0.0):
    """Wanders between least and 1, no faster than a few times a second."""
    out = noise(source, 0.05, most)
    return least + (1 - least) * np.clip(0.5 + 0.3 * out, 0, 1)


def place(out, sound, start, side):
    """Adds a short sound at one place. What goes past the end comes in at the start."""
    where = (int(start * RATE) + np.arange(len(sound))) % FRAMES
    out[where, 0] += sound * np.sqrt((1 - side) / 2)
    out[where, 1] += sound * np.sqrt((1 + side) / 2)


def burst(source, seconds, low, high, speed):
    count = int(seconds * RATE)
    time = np.arange(count) / RATE
    pitch = np.fft.rfftfreq(count, 1 / RATE)
    raw = np.fft.rfft(source.standard_normal(count)) * ((pitch > low) & (pitch < high))
    out = np.fft.irfft(raw, count) * np.exp(-speed * time) * np.clip(time / 0.0008, 0, 1) * np.clip((seconds - time) / 0.005, 0, 1)
    return out / np.abs(out).max()


def fires(source):
    """A low roar that breathes, and a brighter flutter over it that a phone can play."""
    out = np.zeros((FRAMES, 2))
    for side, strength in FIRES:
        flicker = slow(source, 5, 0.45)
        sound = 1.0 * noise(source, 45, 190) * slow(source, 0.6, 0.6) + 0.55 * noise(source, 260, 900) * flicker + 0.10 * noise(source, 1200, 3500) * flicker ** 2
        out += strength * sound[:, None] * np.sqrt([(1 - side) / 2, (1 + side) / 2])
    return out


def crackles(source):
    out = np.zeros((FRAMES, 2))
    for _ in range(int(CRACKLES_PER_SECOND * SECONDS)):
        side = FIRES[source.integers(len(FIRES))][0]
        low = source.uniform(700, 1800)
        place(out, burst(source, source.uniform(0.012, 0.05), low, low * 3.2, source.uniform(60, 160)) * source.uniform(0.15, 1) ** 2, source.uniform(0, SECONDS), side)
    return out


def pouring(source):
    """Heavy and thick, not like water: dull, with slow lumps in it."""
    sound = noise(source, 180, 620) * slow(source, 3, 0.35)
    return sound[:, None] * np.sqrt([0.35, 0.65])


def drops(source):
    """Water from the beams onto wet stone: a soft tick and a little spray, never a note."""
    out = np.zeros((FRAMES, 2))
    for start in np.sort(source.uniform(0, SECONDS, DROPS)):
        side, size = source.uniform(-0.8, 0.8), source.uniform(0.3, 1)
        place(out, burst(source, 0.018, 900, 3800, 220) * size, start, side)
        place(out, burst(source, 0.07, 2200, 6500, 60) * size * 0.25, start + 0.012, side)
    return out


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    source = np.random.default_rng(1200)
    out = 1.0 * fires(source) + 1.3 * crackles(source) + 0.42 * pouring(source) + 1.1 * drops(source)
    out *= TARGET_RMS / np.sqrt((out ** 2).mean())
    # Rounds off the few loudest crackles, so they do not decide how quiet the rest is.
    out = PEAK * np.tanh(out / PEAK)
    with wave.open(str(folder / "foundry-fire.wav"), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((out * 32767).round().astype("<i2").tobytes())
    print(f"foundry-fire: {SECONDS} s, a loop, peak {np.abs(out).max():.2f}")


if __name__ == "__main__":
    main()
