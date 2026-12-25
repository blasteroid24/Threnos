#!/usr/bin/env python3
"""Makes the sounds of Isolde's magnets, her iron plates and her electricity from recordings and filtered noise.

Usage: python3 tools/make_isolde.py [output folder]        (needs ffmpeg and numpy)
Iron from two recordings of chains, thunder, and the blows of tools/make_blows.py. The crackle is noise cut into sparks at
irregular moments. A regular row of sparks would buzz, and a buzz is a note. The recordings are not changed.
The same code always gives the same files.
"""
import sys
from pathlib import Path

import numpy as np

from make_blows import OUT, RATE, ROOT, air, band, blow, close, crack, deep, drawn_in, drive, fit, hall, level, mix, plank, write
from make_tamsin import CHAIN, HEAVY_CHAIN, TICK, chain_falls, cut, whole

THUNDER = ROOT / "ThirdParty/Higgsfield/thunder.mp3"

# Where in the recordings, in seconds. Single hard contacts of iron.
CLACKS = ((CHAIN, 7.262), (CHAIN, 4.247), (HEAVY_CHAIN, 16.345))
THUNDER_BREAKS = 0.70
PLATES = 7

# Above this a single plate would ring.
IRON_RINGS_FROM = 2200


# --- Electricity ------------------------------------------------------------------------------------------------

def sparks(seconds, seed, a_second, low=1100, high=9500, slowing=6.0):
    """Sparks at irregular moments, most of them small. They get rarer by the given speed."""
    source = np.random.default_rng(seed)
    out = np.zeros(int((seconds + 0.01) * RATE))
    moment = 0.0
    while moment < seconds:
        length = int(source.uniform(0.0004, 0.0035) * RATE)
        first = int(moment * RATE)
        strength = 0.12 + 0.88 * source.random() ** 3
        spark = source.standard_normal(length) * np.exp(-4 * np.arange(length) / length) * strength
        out[first:first + length] += spark[:len(out) - first]
        moment += source.exponential(np.exp(slowing * moment) / a_second)
    time = np.arange(len(out)) / RATE
    return level(band(out, low, high) * np.exp(-0.5 * slowing * time))


def tear(seconds, seed, low=500, high=7000, fall=9.0):
    """An arc that holds: noise that is torn up and down at random, so it is rough and has no pitch."""
    source = np.random.default_rng(seed)
    count = int(seconds * RATE)
    rough = np.abs(band(source.standard_normal(count), 30, 160))
    time = np.arange(count) / RATE
    return level(band(source.standard_normal(count), low, high) * (rough / rough.max()) ** 1.5 * np.exp(-fall * time))


def discharge(number, seconds=0.16):
    """What every hit of hers gives off: one snap, and a few sparks after it."""
    return drive(mix((sparks(0.012, 200 + number, 900, 1500, 9000, 1), 0.9, 0), (tear(seconds, 210 + number, 900, 8000, 26), 0.7, 0),
                     (sparks(seconds, 220 + number, 260, slowing=9), 0.8, 0.008)), 1.6)


def spark(number):
    """Under a fist or a boot, on every hit there is. Dull and short, or it tires the ear."""
    return close(band(discharge(number, 0.095), 700, 5500, 4), 0.2, 0.12, 290 + number)


# --- Iron -------------------------------------------------------------------------------------------------------

def clack(number, speed=1.0, length=0.07):
    """One plate meets iron. Without the ring that a chain has."""
    path, first = CLACKS[number % len(CLACKS)]
    return drive(cut(path, (first, first + length * speed), speed, 260, IRON_RINGS_FROM * min(speed, 1), (0.0008, length * 0.7)), 1.5)


def clatter(seconds, seed, ends_together):
    """Seven plates, one after the other. When they come home, closer and closer together."""
    source = np.random.default_rng(seed)
    way = np.linspace(0, 1, PLATES)
    moments = seconds * (way ** 0.55 if ends_together else way ** 1.4)
    moments[1:-1] += source.uniform(-0.006, 0.006, PLATES - 2)
    return mix(*[(clack(i + seed, source.uniform(0.82, 1.2), 0.05), source.uniform(0.45, 0.9), max(0, moment)) for i, moment in enumerate(moments)])


def flies(seconds, seed, crest):
    """Flat iron tears through the air. It is loudest at the crest, from 0 to 1."""
    count = int(seconds * RATE)
    way = np.linspace(0, 1, count)
    shape = np.where(way < crest, way / crest, (1 - way) / (1 - crest)) ** 1.6
    return level(band(np.random.default_rng(seed).standard_normal(count), 350, 3800) * shape)


# --- Recall -----------------------------------------------------------------------------------------------------

def leave():
    """The plates come off her and fly. They arrive after 11 ticks."""
    way = 11 * TICK
    return close(mix((clatter(0.055, 1, False), 0.7, 0), (flies(way + 0.1, 230, way / (way + 0.1)), 0.9, 0), (tear(0.2, 231, 1200, 8000, 14), 0.3, 0)), 0.4, 0.25, 232)


def home():
    """They come back for 10 ticks, and clamp to her on the last."""
    way = 10 * TICK
    return close(mix((flies(way + 0.03, 233, 0.85), 0.5, 0), (clatter(way, 2, True), 0.8, 0), (chain_falls(1.1, 0.12), 0.8, way),
                     (discharge(1, 0.1), 0.35, way)), 0.35, 0.3, 234)


# --- Dead Drop --------------------------------------------------------------------------------------------------

def stamp(number, weight, speed):
    """A heavy boot on the floor."""
    return drive(mix((blow(number, weight, speed), 1, 0), (plank(1, 0.75, 0.2), 0.55, 0.002), (deep(number, 0.8), 0.4, 0.003)), 2.0)


def leap():
    """The magnets push her off the floor, and she is gone. The iron goes up with her."""
    return close(mix((stamp(1, 0.45, 1.05), 0.7, 0), (discharge(3, 0.2), 0.8, 0), (flies(0.3, 235, 0.18), 0.9, 0.01), (clack(1, 1.1, 0.05), 0.35, 0.03)), 0.45, 0.3, 236)


def live_wire():
    """Both boots land, and the current runs off along the floor. It grows for 7 ticks, and dies away."""
    way = 7 * TICK
    return close(mix((stamp(2, 0.7, 0.86), 1, 0), (clack(2, 0.82, 0.055), 0.55, 0.002),
                     (sparks(way - 0.02, 240, 420, 900, 6500, 6)[::-1], 0.65, 0.01), (tear(way - 0.015, 241, 600, 5500, 8)[::-1], 0.8, 0.015),
                     (sparks(0.26, 243, 330, 900, 6500, 9), 0.4, way), (tear(0.22, 244, 500, 5000, 13), 0.4, way)), 0.6, 0.35, 242)


def shock(number):
    """The current goes through somebody."""
    return close(mix((discharge(number, 0.24), 0.65, 0), (tear(0.26, 250 + number, 300, 4500, 11), 1, 0.003)), 0.4, 0.3, 252 + number)


# --- Railshot ---------------------------------------------------------------------------------------------------

def draw_in():
    """The rails load. It swells for 12 ticks and ends in the shot."""
    seconds = 12 * TICK
    swell = np.linspace(0.02, 1, int(seconds * RATE)) ** 2
    pull = band(np.random.default_rng(260).standard_normal(len(swell)), 180, 1800) * swell
    return close(mix((level(pull), 0.8, 0), (level(sparks(seconds, 261, 160, slowing=0.1)[:len(swell)] * swell), 0.6, 0),
                     (drawn_in(1, 0.16), 0.5, seconds - 0.16)), 0.3, 0.25, 262)


def rail():
    """The rails shoot her out. She hits after 4 ticks, so all of it is in the first moment."""
    return close(mix((level(air(0.04, 265, 900, 11000, 70)), 1, 0), (tear(0.2, 266, 500, 8500, 16), 0.9, 0.001), (clack(0, 0.75, 0.08), 0.7, 0),
                     (blow(2, 0.8, 0.8, 2.2), 0.7, 0.002), (flies(0.22, 267, 0.2), 0.7, 0.005)), 0.6, 0.35, 268)


def grip(number):
    """Iron soles on somebody."""
    return close(mix((blow(number, 0.35 + 0.2 * number, 0.95 - 0.05 * number), 0.9, 0), (clack(number, 0.8, 0.09), 0.7, 0), (clack(number + 1, 0.95), 0.45, 0.022),
                     (discharge(number, 0.2), 0.7, 0)), 0.5, 0.35, 270 + number)


def pull_down():
    """The knee of the Railshot, and the end of the finisher, which takes them down to the floor."""
    return close(mix((blow(3, 0.9, 0.8, 2.6), 1, 0), (band(chain_falls(0.9, 0.12), 140, IRON_RINGS_FROM, 4), 0.5, 0.002), (discharge(2, 0.22), 0.65, 0), (flies(0.24, 280, 0.75), 0.4, 0.06)), 0.6, 0.4, 281)


def land():
    """Somebody comes down from high up. The floor and the deep thud under it are sounds of their own."""
    return hall(mix((level(band(blow(4, 1, 0.78), 180, 3200)), 1, 0), (blow(0, 1, 0.74), 0.5, 0.018), (air(0.35, 290, 200, 2200, 12), 0.2, 0.02)), 0.8, 0.25, 291)


# --- Grounded ---------------------------------------------------------------------------------------------------

def circle(number):
    """The plates pass before each strike. They are nearest after 12 ticks, when it lands."""
    crest = 12 * TICK
    return close(mix((flies(0.36, 300 + number, crest / 0.36), 1, 0), (sparks(0.3, 310 + number, 110, slowing=1), 0.3, 0.03),
                     (clack(number, 1.1, 0.05), 0.3, crest - 0.05)), 0.6, 0.35, 320 + number)


def strike(number):
    """Each is heavier than the last, and leaves more current behind. Its room is small: a second of silence follows the last."""
    return hall(mix((blow(number, 0.3 + 0.2 * number, 0.98 - 0.06 * number), 1, 0), (clack(number, 0.85, 0.09), 0.5, 0),
                    (discharge(number, 0.18 + 0.05 * number), 0.45 + 0.08 * number, 0)), 0.45, 0.3, 330 + number)


def lightning():
    """One stroke, and nothing after it but thunder. It strikes when the body meets the floor."""
    first = int(THUNDER_BREAKS * RATE)
    thunder = whole(THUNDER)[first:first + int(1.25 * RATE)]
    time = np.arange(len(thunder)) / RATE
    thunder = drive(level(band(thunder, 110, 2600)) * np.exp(-2.2 * time), 2.6)
    burst = hall(mix((level(air(0.05, 340, 700, 11000, 60)), 1.2, 0), (tear(0.34, 341, 400, 9000, 9), 0.9, 0.002), (sparks(0.5, 342, 330, 900, 9500, 5), 0.6, 0.01),
                     (blow(3, 1, 0.66, 2.8), 0.6, 0.004), (thunder, 0.7, 0.012)), 1.9, 0.6, 343)
    after = np.arange(len(burst)) / RATE
    return burst * np.exp(-6.0 * np.maximum(0, after - 0.25))[:, None]


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    **{f"isolde-spark-{i + 1}": (spark, (i,), -15.5) for i in range(3)},
    "isolde-leave": (leave, (), -13.0),
    "isolde-home": (home, (), -13.5),
    "isolde-leap": (leap, (), -12.0),
    "isolde-live-wire": (live_wire, (), -9.5),
    **{f"isolde-shock-{i + 1}": (shock, (i,), -10.5) for i in range(2)},
    "isolde-draw-in": (draw_in, (), -13.5),
    "isolde-rail": (rail, (), -9.0),
    **{f"isolde-grip-{i + 1}": (grip, (i,), -10.5 + i) for i in range(2)},
    "isolde-pull-down": (pull_down, (), -8.4),
    "isolde-land": (land, (), -8.7),
    **{f"isolde-circle-{i + 1}": (circle, (i,), -15.5) for i in range(4)},
    **{f"isolde-strike-{i + 1}": (strike, (i,), -15.5 + 1.8 * i) for i in range(4)},
    "isolde-lightning": (lightning, (), -6.0),
}


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        write(folder / f"{name}.wav", fit(sound if sound.ndim == 2 else np.stack([sound, sound], 1), loudness))


if __name__ == "__main__":
    main()
