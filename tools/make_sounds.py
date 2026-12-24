#!/usr/bin/env python3
"""Makes the swings, dashes and other small fight sounds from pure math, so every one of them is ours.

Usage: python3 tools/make_sounds.py [output folder]
Writes WAV files to Assets/Threnos/Audio. The same code always gives the same files.

Punches and kicks are recordings: see tools/cut_hits.py and tools/make_blows.py. The specials are in
tools/make_specials.py.
"""
import math
import random
import struct
import sys
import wave
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets/Threnos/Audio"
TAU = 2 * math.pi

# Echo times of the room in seconds. None is a multiple of another, or the echoes would ring.
ROOM = (0.0297, 0.0371, 0.0411, 0.0437)
SPREAD = 0.0007


def count(seconds):
    return int(seconds * RATE)


def mix(*layers):
    """Adds layers given as (sound, loudness, start in seconds)."""
    out = [0.0] * max(count(start) + len(sound) for sound, _, start in layers)
    for sound, loudness, start in layers:
        first = count(start)
        for i, x in enumerate(sound):
            out[first + i] += x * loudness
    return out


def level(sound, peak=1.0):
    loudest = max(abs(x) for x in sound)
    return [x * peak / loudest for x in sound]


def drive(sound, amount):
    """Soft clipping: makes a hit denser and louder without a higher peak."""
    return [math.tanh(amount * x) for x in level(sound)]


def band(sound, low, high):
    """Keeps what lies between two pitches. Each may be a number or a function of time in seconds."""
    out, a, b = [], 0.0, 0.0
    low_at = low if callable(low) else lambda t: low
    high_at = high if callable(high) else lambda t: high
    for i, x in enumerate(sound):
        if i % 32 == 0:
            t = i / RATE
            keep_low = 1 - math.exp(-TAU * low_at(t) / RATE)
            keep_high = 1 - math.exp(-TAU * high_at(t) / RATE)
        a += keep_high * (x - a)
        b += keep_low * (a - b)
        out.append(a - b)
    return out


def noise(seconds, seed):
    source = random.Random(seed)
    return [source.uniform(-1, 1) for _ in range(count(seconds))]


def fade(sound, speed, attack=0.0005):
    return [x * math.exp(-speed * i / RATE) * min(1.0, i / RATE / attack) for i, x in enumerate(sound)]


def drop(start, end, seconds, speed, fall=38):
    """A tone that falls from one pitch to another: the weight of a hit."""
    out, phase = [], 0.0
    for i in range(count(seconds)):
        t = i / RATE
        phase += TAU * (end + (start - end) * math.exp(-t * fall)) / RATE
        out.append(math.sin(phase) * math.exp(-speed * t) * min(1.0, t / 0.001))
    return out


def room(sound, seconds, amount, bright=3500):
    """Adds a small room and gives left and right slightly different echoes."""
    sides = []
    for side in (0, 1):
        dry = sound + [0.0] * count(seconds)
        wet = [0.0] * len(dry)
        damp = 1 - math.exp(-TAU * bright / RATE)
        for echo in ROOM:
            size = count(echo + side * SPREAD)
            keep = 10 ** (-3 * echo / seconds)
            line, low = [0.0] * size, 0.0
            for i, x in enumerate(dry):
                old = line[i % size]
                low += damp * (old - low)
                line[i % size] = x + low * keep
                wet[i] += old / len(ROOM)
        for echo in (0.0051, 0.0017):
            size, line = count(echo), [0.0] * count(echo)
            for i, x in enumerate(wet):
                old = line[i % size]
                line[i % size] = x + old * 0.6
                wet[i] = old - x * 0.6
        sides.append([d + w * amount for d, w in zip(dry, wet)])
    return tuple(sides)


# --- The sounds -------------------------------------------------------------------------------------------------

def whoosh(seed, seconds, low, high, peak_at):
    """Air parted by a limb: the pitch rises toward the fastest moment, then falls away."""
    def swell(t):
        x = t / seconds
        return max(0.0, math.sin(math.pi * x ** (math.log(0.5) / math.log(peak_at)))) ** 2

    air = band(band(noise(seconds, seed), lambda t: low * (0.6 + swell(t)), lambda t: low + (high - low) * swell(t)),
               lambda t: low * 0.6, lambda t: high)
    return room([x * swell(i / RATE) for i, x in enumerate(air)], 0.1, 0.15)


def dash(seed):
    """A body going past: longer and fuller than a strike."""
    return whoosh(seed, 0.24, 260, 3800, 0.42)


def block(seed):
    """A strike stopped by padded forearms: a dull slap with no ring, and a low push behind it."""
    slap = fade(level(band(noise(0.09, seed), 350, 2300)), 75)
    # What a phone can play of it. Without this, a guard almost vanishes there.
    edge = fade(level(band(band(noise(0.09, seed), 1000, 2400), 1000, 2400)), 60)
    push = drop(150 + 6 * (seed % 10), 82, 0.13, 30, 30)
    return room(drive(mix((slap, 0.9, 0), (edge, 0.6, 0), (push, 0.63, 0.002)), 1.8), 0.12, 0.1, 2200)


def refused():
    low = mix((drop(310, 262, 0.12, 24), 1.0, 0), (drop(262, 208, 0.14, 24), 0.9, 0.085))
    dull = level(band(noise(0.05, 10), 200, 900))
    return room(drive(mix((low, 1.0, 0), (fade(dull, 60), 0.8, 0), (fade(dull, 60), 0.7, 0.085)), 1.6), 0.1, 0.1)


def lights_out():
    """The room going dark: a hit that keeps falling."""
    fall = drop(120, 34, 1.3, 2.6, 5)
    breath = level([x * math.exp(-4 * i / RATE) for i, x in enumerate(band(noise(1.1, 11), 200, 1500))])
    return room(drive(mix((fall, 1.0, 0), (breath, 1.1, 0)), 1.7), 0.9, 0.35, 2600)


SOUNDS = {
    # Loudest just before a jab lands, 83 ms after it starts.
    **{f"whoosh-quick-{i}": (whoosh, (60 + i, 0.115, 700, 4600 + 300 * i, 0.62), 0.42) for i in (1, 2, 3)},
    **{f"whoosh-light-{i}": (whoosh, (20 + i, 0.17, 500, 4200 + 300 * i, 0.6), 0.42) for i in (1, 2, 3)},
    **{f"whoosh-heavy-{i}": (whoosh, (30 + i, 0.27, 240, 2600 + 250 * i, 0.62), 0.6) for i in (1, 2, 3)},
    **{f"dash-{i}": (dash, (40 + i,), 0.5) for i in (1, 2, 3)},
    **{f"block-{i}": (block, (50 + i,), 0.7) for i in (1, 2, 3)},
    "refused": (refused, (), 0.5),
    "lights-out": (lights_out, (), 0.9),
}


def write(path, sides, peak):
    """Saves a left and right side as one stereo file."""
    loudest = max(abs(x) for side in sides for x in side)
    length = min(map(len, sides))
    # Stop once it is too quiet to hear, and end at silence, so it never clicks.
    while length > 1 and max(abs(side[length - 1]) for side in sides) < loudest * 0.0008:
        length -= 1
    tail = min(count(0.02), length // 4)
    data = bytearray()
    for i in range(length):
        size = 32767 * peak / loudest * min(1.0, (length - 1 - i) / tail)
        data += struct.pack("<hh", *(int(side[i] * size) for side in sides))
    with wave.open(str(path), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(bytes(data))
    return f"{path.stem}: {length / RATE:.2f} s"


def save(folder, name):
    make, details, peak = SOUNDS[name]
    return write(folder / f"{name}.wav", make(*details), peak)


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor() as pool:
        for line in pool.map(save, [folder] * len(SOUNDS), SOUNDS):
            print(line)


if __name__ == "__main__":
    main()
