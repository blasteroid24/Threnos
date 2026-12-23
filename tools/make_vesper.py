#!/usr/bin/env python3
"""Makes the sounds of Vesper's stored strikes from pure math: a small bell that sings instead of ringing hard.

Usage: python3 tools/make_vesper.py
The same code always gives the same files.
"""
import math
import wave
import struct
from concurrent.futures import ProcessPoolExecutor

from make_sounds import OUT, RATE, TAU, band, count, drive, drop, fade, level, mix, noise, room, write

# How the overtones of a bell lie above its note, how loud each one is, and how fast it dies away.
# They are not whole multiples. That is what makes metal sound like metal.
OVERTONES = ((0.5, 0.5, 0.7), (1.0, 1.0, 1.0), (1.2, 0.55, 1.3), (1.5, 0.3, 1.7), (2.0, 0.5, 2.0), (2.66, 0.25, 3.0), (3.9, 0.12, 5.0))


def bell(note, seconds, speed, attack=0.002, beat=0.7):
    """Every overtone is two tones a little apart, so the bell breathes."""
    out = [0.0] * count(seconds)
    for ratio, loudness, fall in OVERTONES:
        for apart in (-beat / 2, beat / 2):
            turn = TAU * (note * ratio + apart) / RATE
            for i in range(len(out)):
                t = i / RATE
                out[i] += loudness * math.sin(turn * i) * math.exp(-speed * fall * t) * min(1.0, t / attack)
    return level(out)


def backwards(sound):
    return sound[::-1]


def store():
    """The blow is drawn in: a bell played backwards that ends in a soft closed note."""
    drawn = backwards(bell(392, 0.2, 14))
    return room(mix((drawn, 0.7, 0), (bell(392, 0.5, 9), 0.6, 0.19)), 0.5, 0.25)


def lost():
    """The note cracks: two bells that do not agree, and falling air."""
    air = level(band(noise(0.25, 71), 900, 5200))
    return room(mix((bell(370, 0.35, 13), 0.7, 0), (bell(349, 0.35, 13), 0.7, 0.012), (fade(air, 18), 0.4, 0)), 0.35, 0.2)


def catch():
    """Water closing over a stone: everything falls into one low note."""
    water = level(band(noise(0.3, 72), 250, lambda t: 300 + 2600 * math.exp(-9 * t)))
    return room(mix((fade(water, 10), 0.7, 0), (drop(420, 98, 0.5, 6, 16), 0.9, 0), (bell(294, 0.8, 5), 0.6, 0.05)), 0.8, 0.35)


def answer():
    """The stored blow comes back: a hard bell with a crack in front and a body under it."""
    crack = fade(level(band(noise(0.08, 73), 1200, 7500)), 55)
    return room(drive(mix((crack, 0.7, 0), (bell(587, 0.9, 5.5), 1.0, 0), (drop(190, 70, 0.3, 14), 0.8, 0)), 1.5), 0.9, 0.35, 5000)


def ground_toll():
    dust = fade(level(band(noise(0.35, 74), 180, 1600)), 11)
    return room(drive(mix((drop(150, 46, 0.6, 7), 1.0, 0), (dust, 0.5, 0), (bell(147, 1.4, 2.6), 0.8, 0)), 1.7), 1.1, 0.35)


def toll(note, seconds):
    return room(drive(mix((bell(note, seconds, 2.6), 1.0, 0), (drop(160, 60, 0.3, 14), 0.5, 0)), 1.3), 1.2, 0.4)


def moonburst():
    """All three tolls at once, and the weight of the last blow."""
    crack = fade(level(band(noise(0.2, 75), 600, 6500)), 22)
    return room(drive(mix((bell(196, 2.2, 1.6), 0.9, 0), (bell(247, 2.2, 1.7), 0.7, 0), (bell(294, 2.2, 1.8), 0.7, 0),
                          (drop(130, 40, 0.9, 4.5, 16), 1.0, 0), (crack, 0.6, 0)), 1.8), 1.8, 0.45, 5000)


def hum():
    """Turns round after exactly two seconds. Every tone fits in a whole number of times, so the seam is silent."""
    seconds = 2
    tones = ((196, 1.0), (196.5, 0.8), (294, 0.45), (294.5, 0.4), (392, 0.3), (393, 0.22), (588, 0.08))
    return [[sum(loud * math.sin(TAU * tone * i / RATE + side * tone) for tone, loud in tones) for i in range(seconds * RATE)]
            for side in (0, 0.004)]


SOUNDS = {
    "vesper-store": (store, (), 0.55),
    "vesper-lost": (lost, (), 0.5),
    "vesper-catch": (catch, (), 0.85),
    "vesper-answer": (answer, (), 0.9),
    "vesper-ground-toll": (ground_toll, (), 0.95),
    "vesper-toll-1": (toll, (196, 1.5), 0.75),
    "vesper-toll-2": (toll, (247, 1.5), 0.8),
    "vesper-toll-3": (toll, (294, 1.5), 0.85),
    "vesper-moonburst": (moonburst, (), 0.98),
}


def write_loop(path, sides, peak):
    """Without the silence at the end that the other sounds get."""
    loudest = max(abs(x) for side in sides for x in side)
    data = bytearray()
    for frame in zip(*sides):
        data += struct.pack("<hh", *(int(32767 * peak / loudest * x) for x in frame))
    with wave.open(str(path), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(bytes(data))
    return f"{path.stem}: {len(sides[0]) / RATE:.2f} s, a loop"


def save(name):
    make, details, peak = SOUNDS[name]
    return write(OUT / f"{name}.wav", make(*details), peak)


def main():
    with ProcessPoolExecutor() as pool:
        for line in pool.map(save, SOUNDS):
            print(line)
    print(write_loop(OUT / "vesper-hum.wav", hum(), 0.6))


if __name__ == "__main__":
    main()
