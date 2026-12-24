#!/usr/bin/env python3
"""Makes the sound of the drowned amphitheater from pure math: a quiet sea at low tide, and wind over stone.

Usage: python3 tools/make_sea.py [output folder]
It goes round without a seam: everything that changes slowly fits the length exactly, and the noise at the end is
blended into the noise at the start. The same code always gives the same file.
"""
import math
import struct
import sys
import wave
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from make_sounds import OUT, RATE, TAU, band, count, noise

LOOP = 20.0
BLEND = 1.5
PEAK = 0.6

# When each wave breaks, how strong it is, and where it runs along the shore, from -1 on the left to 1 on the right.
# The gaps differ, or it would sound like a machine.
WAVES = ((1.6, 0.75, -0.5), (6.3, 1.0, 0.35), (10.4, 0.55, 0.7), (14.9, 0.9, -0.2))
RISE = 1.3
FALL = 1.35


def turn(t, times, start=0.0):
    """A slow swing that is back where it began when the loop starts again."""
    return math.sin(TAU * (times * t / LOOP + start))


def swell(t, breaks):
    """A wave draws near, breaks, and runs back over the stones."""
    since = (t - breaks + LOOP / 2) % LOOP - LOOP / 2
    if since < 0:
        return math.exp(-(since / RISE) ** 2)
    return math.exp(-since / FALL)


def side(place):
    """One ear: 0 is the left one, 1 the right one."""
    long, seed = LOOP + BLEND, 40 + 10 * place
    ear = 2 * place - 1
    deep = band(noise(long, seed), 45, 170)
    wash = band(noise(long, seed + 1), 260, 1500)
    foam = band(band(noise(long, seed + 2), 1800, 5200), 1800, 5200)
    wind = noise(long, seed + 3)
    for _ in range(2):
        wind = band(wind, lambda t: 230 + 70 * turn(t, 2), lambda t: 520 + 170 * turn(t, 2) + 80 * turn(t, 5, 0.3))

    out = []
    for i in range(count(long)):
        t = i / RATE
        near = far = 0.0
        for breaks, strength, where in WAVES:
            size = strength * swell(t, breaks) * (1 + 0.45 * ear * where)
            near += size
            far += size * size
        gust = 0.55 + 0.3 * turn(t, 1, 0.1 + 0.06 * place) + 0.15 * turn(t, 3, 0.4)
        out.append(deep[i] * (0.9 + 0.8 * near) + wash[i] * (0.10 + 0.42 * near) + foam[i] * (0.02 + 0.30 * far)
                   + wind[i] * 1.1 * gust)

    # The end runs on into the start. Two different noises keep their loudness when they are blended this way.
    blend = count(BLEND)
    for i in range(blend):
        share = i / blend * math.pi / 2
        out[i] = out[i] * math.sin(share) + out[count(LOOP) + i] * math.cos(share)
    return out[:count(LOOP)]


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor() as pool:
        sides = list(pool.map(side, (0, 1)))
    size = 32767 * PEAK / max(abs(x) for ear in sides for x in ear)
    path = folder / "amphitheater-sea.wav"
    with wave.open(str(path), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(b"".join(struct.pack("<hh", int(a * size), int(b * size)) for a, b in zip(*sides)))
    print(f"{path.stem}: {LOOP:.2f} s")


if __name__ == "__main__":
    main()
