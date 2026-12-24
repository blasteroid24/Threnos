#!/usr/bin/env python3
"""Makes the hum that Vesper hears as long as he holds a stored strike. His other sounds are in tools/make_blows.py.

Usage: python3 tools/make_vesper.py
The same code always gives the same file.
"""
import math
import struct
import wave

from make_sounds import OUT, RATE, TAU


def hum():
    """Turns round after exactly two seconds. Every tone fits in a whole number of times, so the seam is silent."""
    seconds = 2
    tones = ((196, 1.0), (196.5, 0.8), (294, 0.45), (294.5, 0.4), (392, 0.3), (393, 0.22), (588, 0.08))
    return [[sum(loud * math.sin(TAU * tone * i / RATE + side * tone) for tone, loud in tones) for i in range(seconds * RATE)]
            for side in (0, 0.004)]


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


def main():
    print(write_loop(OUT / "vesper-hum.wav", hum(), 0.6))


if __name__ == "__main__":
    main()
