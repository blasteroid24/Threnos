#!/usr/bin/env python3
"""Makes the kicks and the sounds of Vesper's stored strikes and specials from recordings of real blows.

Usage: python3 tools/make_blows.py [output folder]        (needs ffmpeg and numpy)
Every sound has layers: a crack and a body that a phone can play, and a low weight. Nothing in it has a note, because
bells made from math sounded like a tin can. The recordings are not changed. The same code always gives the same files.
"""
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

RATE = 44100
ROOT = Path(__file__).resolve().parent.parent / "Assets"
KENNEY = ROOT / "ThirdParty/Kenney"
PUNCH = ROOT / "ThirdParty/Freesound/799658__katzuyitsu__light-punch.wav"
PUNCH_CONTACT = 0.044
OUT = ROOT / "Threnos/Audio"

MOST_PEAK = 0.92
LOUDEST_STRETCH = 0.05
PHONE_LOWEST = 250     # Hz. A small speaker plays little below this.
DENSITIES = (0.3, 0.6, 1, 1.5, 2, 2.6, 3.3, 4)


# --- Tools ------------------------------------------------------------------------------------------------------

def read(path, speed=1.0, start=None):
    """One recording from its contact on, as mono. Playing it slower also lowers it."""
    command = ["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"]
    sound = np.frombuffer(subprocess.run(command, check=True, capture_output=True).stdout, "<f4").astype(float)
    first = int(start * RATE) if start else np.argmax(np.abs(sound) > 0.05 * np.abs(sound).max())
    sound = sound[first:]
    return level(np.interp(np.arange(0, len(sound) - 1, speed), np.arange(len(sound)), sound))


def level(sound):
    return sound / np.abs(sound).max()


def band(sound, low=None, high=None, order=2):
    """Keeps what lies between two pitches."""
    size = 2 * len(sound)
    pitch = np.maximum(np.fft.rfftfreq(size, 1 / RATE), 1e-6)
    keep = np.ones_like(pitch)
    if low:
        keep /= np.sqrt(1 + (low / pitch) ** (2 * order))
    if high:
        keep /= np.sqrt(1 + (pitch / high) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(sound, size) * keep, size)[:len(sound)]


def fade(sound, begin, end):
    time = np.arange(len(sound)) / RATE
    return (sound * (0.5 + 0.5 * np.cos(np.pi * np.clip((time - begin) / (end - begin), 0, 1))))[:int(end * RATE) + 1]


def mix(*layers):
    """Adds layers given as (sound, loudness, start in seconds)."""
    out = np.zeros(max(int(start * RATE) + len(sound) for sound, _, start in layers))
    for sound, loudness, start in layers:
        first = int(start * RATE)
        out[first:first + len(sound)] += sound * loudness
    return out


def drive(sound, amount):
    """Soft clipping: makes a hit denser and louder without a higher peak."""
    return np.tanh(amount * level(sound)) / np.tanh(amount)


def convolve(sound, other):
    size = 2 * (len(sound) + len(other))
    return np.fft.irfft(np.fft.rfft(sound, size) * np.fft.rfft(other, size), size)[:len(sound) + len(other)]


def hall(sound, seconds, amount, seed):
    """A dark room made of noise that dies away, a little different on each side. It has no pitch, so it cannot ring."""
    source = np.random.default_rng(seed)
    time = np.arange(int(seconds * RATE)) / RATE
    sides = []
    for _ in range(2):
        tail = band(source.standard_normal(len(time)), 160, 1800) * np.exp(-6.9 * time / seconds)
        tail *= np.clip((time - 0.012) / 0.02, 0, 1)
        wet = convolve(sound, tail / np.sqrt((tail ** 2).sum()))
        wet[:len(sound)] += sound / amount
        sides.append(wet * amount)
    return np.stack(sides, 1)


def close(sound, seconds, amount, seed):
    """The same room, but small: for blows that are heard from near."""
    return hall(sound, seconds * 0.35, amount * 0.35, seed)


# --- Layers -----------------------------------------------------------------------------------------------------

def crack(speed, low=700, high=6500, length=0.09):
    return level(fade(band(read(PUNCH, speed, PUNCH_CONTACT), low, high), 0.02, length))


def flesh(speed):
    return level(fade(band(read(PUNCH, speed, PUNCH_CONTACT), 250, 2600), 0.05, 0.22))


def kenney(name, number, speed, low, high, begin, length):
    return level(fade(band(read(KENNEY / f"impact{name}_00{number}.ogg", speed), low, high), begin, length))


def body(number, speed):
    return kenney("Punch_medium", number, speed, 140, 1500, 0.08, 0.35)


def heavy(number, speed):
    return kenney("Punch_heavy", number, speed, 45, 700, 0.1, 0.45)


def deep(number, speed):
    return kenney("Soft_heavy", number, speed, 38, 300, 0.08, 0.4)


def plank(number, speed, length=0.3):
    return kenney("Plank_medium", number, speed, 200, 3500, 0.05, length)


def air(seconds, seed, low, high, speed):
    time = np.arange(int(seconds * RATE)) / RATE
    return level(band(np.random.default_rng(seed).standard_normal(len(time)), low, high) * np.exp(-speed * time))


def blow(number, weight, speed, hard=2.2):
    """One heavy blow. The weight goes from 0 to 1."""
    return drive(mix((crack(speed * 1.05), 0.75, 0), (flesh(speed), 0.8, 0), (body(number, speed), 0.9, 0.002),
                     (heavy(number, speed * 0.85), 0.5 + 0.3 * weight, 0.003),
                     (deep(number, speed * 0.9), 0.25 + 0.3 * weight, 0.003)), hard)


def drawn_in(number, seconds):
    """A blow played backwards: it is swallowed instead of struck."""
    sound = level(band(blow(number, 0.2, 0.9), 180, 2600))[:int(seconds * RATE)][::-1]
    return level(sound * np.linspace(0, 1, len(sound)) ** 1.6)


# --- Kicks ------------------------------------------------------------------------------------------------------

def kick_light(number):
    """The shin slaps a leg."""
    return drive(mix((kenney("Punch_medium", number, 1.15, 160, 2200, 0.05, 0.22), 1.0, 0),
                     (kenney("Generic_light", number, 0.9, 500, 5000, 0.015, 0.07), 0.45, 0)), 1.8)


def kick_heavy(number):
    """A heel or a knee drives in: a hard edge, a full body and weight under it."""
    return drive(mix((kenney("Plank_medium", number, 0.8, 600, 4500, 0.02, 0.1), 0.7, 0),
                     (kenney("Punch_medium", number, 0.95, 260, 1800, 0.07, 0.3), 1.0, 0),
                     (heavy(number, 0.85), 0.3, 0.002)), 2.4)


# --- Vesper -----------------------------------------------------------------------------------------------------

def toll(number, weight, speed, seconds, amount):
    """A strike of his finisher, in a dark hall."""
    return hall(blow(number, weight, speed), seconds, amount, number + 1)


def moonburst():
    """Everything he held comes out: three blows so close together that they are one, and rubble after it."""
    return hall(mix((blow(3, 1, 0.6956, 2.8), 1, 0), (blow(0, 0.8, 0.8084), 0.55, 0.028), (blow(4, 1, 0.6204), 0.6, 0.062),
                    (air(0.7, 5, 200, 2200, 6), 0.16, 0.05)), 1.9, 0.75, 4)


def answer():
    """The stored blow goes back: a sharp crack and two fists."""
    return close(mix((crack(1.15, 900, 8000, 0.06), 0.5, 0), (blow(4, 0.7, 0.936, 2.8), 1, 0),
                     (blow(1, 0.4, 1.092), 0.4, 0.045)), 0.8, 0.45, 6)


def ground_toll():
    """A palm breaks the floor."""
    return close(mix((blow(2, 0.9, 0.8112, 2.6), 1, 0), (plank(1, 0.7), 0.5, 0.004),
                     (air(0.45, 7, 300, 3200, 9), 0.22, 0.03)), 1.1, 0.55, 8)


def catch():
    """A strike stops dead in his hand and is swallowed."""
    return close(mix((level(band(blow(3, 0.7, 0.832), None, 900)), 1, 0), (drawn_in(1, 0.16), 0.45, 0.07),
                     (deep(3, 0.7), 0.35, 0.22)), 0.7, 0.45, 9)


def store():
    """The blow is drawn in and shut away."""
    return close(mix((drawn_in(0, 0.19), 0.9, 0), (level(band(body(2, 0.8), None, 1100)), 0.8, 0.19)), 0.5, 0.35, 10)


def lost():
    """What he held falls apart."""
    return close(mix((plank(4, 1.25, 0.12), 0.8, 0), (plank(0, 1.0, 0.14), 0.6, 0.06),
                     (air(0.25, 11, 900, 5200, 16), 0.3, 0.01)), 0.35, 0.3, 12)


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    **{f"kick-light-{i + 1}": (kick_light, (number,), -11.0) for i, number in enumerate((0, 2, 3))},
    **{f"kick-heavy-{i + 1}": (kick_heavy, (number,), -6.4) for i, number in enumerate((2, 4, 1))},
    "vesper-toll-1": (toll, (0, 0.3, 0.94, 0.9, 0.5), -10.4),
    "vesper-toll-2": (toll, (1, 0.6, 0.8648, 1.0, 0.55), -9.2),
    "vesper-toll-3": (toll, (2, 0.9, 0.7896, 1.1, 0.6), -8.0),
    "vesper-moonburst": (moonburst, (), -8.4),
    "vesper-answer": (answer, (), -8.4),
    "vesper-ground-toll": (ground_toll, (), -8.7),
    "vesper-catch": (catch, (), -10.6),
    "vesper-store": (store, (), -12.1),
    "vesper-lost": (lost, (), -12.6),
}


# --- Loudness ---------------------------------------------------------------------------------------------------

def ear(pitch):
    """How well the ear hears each pitch: the K curve of the broadcast standard ITU-R BS.1770."""
    def bend(b, a):
        z = np.exp(-2j * np.pi * pitch / RATE)
        return np.abs((b[0] + b[1] * z + b[2] * z * z) / (a[0] + a[1] * z + a[2] * z * z))

    k, q, high = np.tan(np.pi * 1681.974 / RATE), 0.7071752, 10 ** (3.99984 / 20)
    middle, a0 = high ** 0.4996667741545416, 1 + k / q + k * k
    shelf = bend([(high + middle * k / q + k * k) / a0, 2 * (k * k - high) / a0, (high - middle * k / q + k * k) / a0],
                 [1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0])
    k, q = np.tan(np.pi * 38.13547 / RATE), 0.5003270
    a0 = 1 + k / q + k * k
    return shelf * bend([1, -2, 1], [1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0])


def loudness_on_a_phone(sides):
    sound = sides.mean(1)
    size, stretch = 2 * len(sound), int(LOUDEST_STRETCH * RATE)
    pitch = np.fft.rfftfreq(size, 1 / RATE)
    speaker = (np.maximum(pitch, 1e-9) / PHONE_LOWEST) ** 4
    heard = np.fft.irfft(np.fft.rfft(sound, size) * speaker / np.sqrt(1 + speaker ** 2) * ear(pitch), size)[:len(sound)]
    power = np.convolve(2 * heard ** 2, np.ones(stretch) / stretch, "valid" if len(heard) > stretch else "full").max()
    return -0.691 + 10 * np.log10(power)


def fit(sides, wanted):
    """Denser first, then louder, until it is as loud as it should be without a higher peak."""
    sides = sides - 0.45 * np.stack([band(side, None, 110) for side in sides.T], 1)     # bass that only eats the headroom
    for density in DENSITIES:
        out = np.tanh(density * sides / np.abs(sides).max())
        out *= MOST_PEAK / np.abs(out).max()
        has = loudness_on_a_phone(out)
        if has >= wanted:
            break
    return out * min(1, 10 ** ((wanted - has) / 20))


def write(path, sides):
    loud = np.abs(sides).max(1)
    sides = sides[:np.nonzero(loud > loud.max() * 0.0015)[0][-1] + 1].copy()
    ramp, tail = int(0.0005 * RATE), min(int(0.03 * RATE), len(sides) // 4)
    sides[:ramp] *= np.linspace(0, 1, ramp)[:, None]
    sides[-tail:] *= np.linspace(1, 0, tail)[:, None]
    with wave.open(str(path), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((sides * 32767).round().astype("<i2").tobytes())
    print(f"{path.stem}: {len(sides) / RATE:.2f} s, peak {np.abs(sides).max():.2f}, on a phone {loudness_on_a_phone(sides):.1f}")


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        write(folder / f"{name}.wav", fit(sound if sound.ndim == 2 else np.stack([sound, sound], 1), loudness))


if __name__ == "__main__":
    main()
