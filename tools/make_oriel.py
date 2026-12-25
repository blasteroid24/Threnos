#!/usr/bin/env python3
"""Makes Oriel's paper, wind and blows from the game's recordings.

Usage: python3 tools/make_oriel.py [output folder]        (needs ffmpeg and numpy)
"""
import sys
from pathlib import Path

import numpy as np

from make_bako import crest, dies, grows
from make_blows import OUT, RATE, band, blow, body, close, drive, fade, fit, hall, heavy, level, mix, write
from make_tamsin import FREESOUND, TICK, cut, lasting

UNFOLDING = FREESOUND / "344369__brokenphono__paper-unfolding-refolding.mp3"
CREASING = FREESOUND / "118606__krb21__creasing-paper.mp3"
RIP = FREESOUND / "843666__ria2118656__paper-being-ripped-fast.mp3"
TEARING = FREESOUND / "529217__nox_sound__foley-paper-tearing.mp3"
SHAKING = FREESOUND / "119847__kbnevel__paper-shake.mp3"
NEWSPAPER = FREESOUND / "67040__waterboy920__newspaper-9.mp3"
SLIDE = FREESOUND / "464302__eyesonlegs__paperslide.mp3"
MAP = FREESOUND / "447931__breviceps__unfold-a-map.mp3"
CRUMPLING = FREESOUND / "272015__aldenroth2__crumpling-paper.mp3"
WIND = FREESOUND / "569109__nikoknecht__short-wind-woosh.mp3"

# Seconds in the recordings, just before the first flex or crack.
OPENINGS = (2.666, 2.020, 4.657, 19.603, 36.044, 12.708, 3.892, 4.452)
CREASES = (2.308, 2.963, 2.532, 3.058, 4.584, 2.843)
MAP_SNAPS = (1.042, 0.872, 0.592, 0.811)
FLAPS = (1.525, 2.225, 1.241, 2.316, 6.134, 6.441)
CRUMPLES = (0.242, 1.455, 0.674, 1.028, 1.712, 1.196)
SLAP = 0.013

SWAP_HAPPENS = 5
BLADE_ARRIVES = 4
COPY_IS_OPEN = 6
GATHERED = 32


# --- Layers -----------------------------------------------------------------------------------------------------

def paper(path, first, seconds, speed, low, high, attack=0.001, release=0.35):
    """Keep the little gaps between cracks. They give a sheet its texture."""
    ramps = (attack, seconds * release)
    return drive(cut(path, (first, first + seconds * speed), speed, low, high, ramps), 1.55)


def opens(number, seconds=0.14, speed=0.95):
    return paper(UNFOLDING, OPENINGS[number], seconds, speed, 290, 10500)


def crease(number, seconds=0.05, speed=1.0):
    # The mic picked up a low bump under the fingernail.
    return paper(CREASING, CREASES[number], seconds, speed, 440, 8600)


def snap(number, seconds=0.075, speed=0.9):
    return paper(MAP, MAP_SNAPS[number], seconds, speed, 280, 9400)


def flap(number, seconds=0.085, speed=1.0):
    # One rounded beat to fill the space below the dry paper crackle.
    return paper(SHAKING, FLAPS[number], seconds, speed, 270, 3800, 0.004, 0.55)


def slap(seconds=0.085, speed=0.9, high=5800):
    return paper(NEWSPAPER, SLAP, seconds, speed, 180, high, 0.0006, 0.5)


def crumples(number, seconds=0.13, speed=0.95):
    return paper(CRUMPLING, CRUMPLES[number], seconds, speed, 320, 10000, 0.002)


def gust(first, seconds, speed=1.0):
    """Use the noisy crest of the wind. The run up to it whistles."""
    return paper(WIND, first, seconds, speed, 230, 4800, 0.012, 0.45)


def across(sound, side):
    """Keep both channels close in level so the hit stays clear in mono."""
    return sound * np.array([1 - side, 1 + side])


# --- The decoy --------------------------------------------------------------------------------------------------

def unfold(number):
    """The sheet stretches out, locks at tick six and settles."""
    lock = COPY_IS_OPEN * TICK
    return close(mix((opens(number, 0.156, 0.88), 0.82, 0),
                     (flap(4 + number, 0.115, 1.04), 0.44, 0.012),
                     (snap(number, 0.082, 0.82), 1.15, lock - 0.006),
                     (opens(6 + number, 0.076, 0.78), 0.29, lock + 0.048)), 0.32, 0.21, 700 + number)


def warn():
    """Four dry shivers. Leave an audible gap after each even on a small speaker."""
    beats = []
    for i, at in enumerate((0, 0.058, 0.108, 0.151)):
        speed = 1.28 + 0.1 * i
        flick = mix((flap(i, 0.036, speed), 0.85, 0),
                    (crease((1, 5, 0, 3)[i], 0.027, speed), 0.72, 0.003))
        beats.append((flick, (0.91, 0.73, 0.88, 1.08)[i], at))
    return close(mix(*beats), 0.18, 0.15, 710)


def copy_hits(number):
    """The game supplies the blow. Leave the sheet's recoil exposed over it."""
    # Keep the loudest part of the kick clear around 30 ms.
    contact = snap((2, 0, 1)[number], 0.024, 0.88 + 0.08 * number)
    recoil = mix((opens((2, 5, 3)[number], 0.151, 0.88), 0.84, 0),
                 (crumples(3 + number, 0.154, 1.04), 0.77, 0.02),
                 (flap(number, 0.081, 1.15), 0.39, 0.073),
                 (opens((5, 0, 1)[number], 0.103, 1.15), 0.85, 0.124))
    return close(mix((contact, 0.89, 0), (drive(recoil, 2.2), 1, 0.051)), 0.32, 0.2, 720 + number)


def crumple(number):
    """A continuous scrunch, then a tight little crunch as the ball closes."""
    return close(mix((crumples(number, 0.146, 1.18), 1, 0),
                     (crumples(4 + number, 0.094, 0.73), 0.72, 0.049),
                     (crease(2 + number, 0.048, 0.68), 0.59, 0.104 + number * 0.017)), 0.27, 0.17, 730 + number)


def torn(number):
    """Catch, pull through the fibres and let the two loose ends spring apart."""
    # Keep the whole uneven pull and its sudden release on each take.
    stretch = ((4.323, 4.842), (1.272, 1.693))[number]
    length = (0.385, 0.332)[number]
    tear = lasting(TEARING, stretch, length, 230, 7350, (0.002, 0.018))
    grain = paper(RIP, 3.261, length, 0.66 + 0.13 * number, 220, 3850, 0.003, 0.16)
    pull = mix((crease(3 + number, 0.059, 0.88), 0.76, 0),
               (drive(tear, 1.45), 1, 0.009),
               (crest(grain, (0.68, 0.45)[number]), 0.43, 0.007),
               (crumples(2 + number, 0.152, 0.72), 0.42, 0.028),
               (opens((3, 0)[number], 0.225, 0.76), 0.46, 0.133))
    free = length - 0.032
    ends = mix((snap(1 + number, 0.075, 0.79), 0.72, free),
               (flap(3 + number, 0.064, 1.2), 0.16, free + 0.011),
               (opens(6 - number, 0.107, 0.81), 0.4, free + 0.079))
    return close(mix((pull, 1, 0), (ends, 1, 0)), 0.33, 0.2, 740 + number)


# --- Trading places ---------------------------------------------------------------------------------------------

def swap():
    """One sheet shuts into the other. Put the crossing itself on tick five."""
    now = SWAP_HAPPENS * TICK
    rush = gust(1.418, 0.236, 1.25)
    return close(mix((crease(4, 0.046, 0.9), 0.55, 0),
                     (opens(2, now, 0.96)[::-1], 0.71, 0),
                     (crest(rush, now / 0.236), 0.66, 0),
                     (snap(2, 0.078, 0.94), 1.18, now - 0.004),
                     (slap(0.07, 1.18), 0.5, now),
                     (opens(3, 0.174, 1.24), 0.65, now + 0.024)), 0.47, 0.26, 750)


# --- Paper Blades -----------------------------------------------------------------------------------------------

def blades_fold():
    """Three distinct creases, with a short scrape along each edge."""
    folds = []
    for i, at in enumerate((0, 0.068, 0.132)):
        edge = paper(SLIDE, 0.34 + 0.14 * i, 0.042, 0.85, 600, 7500, 0.006)
        folds.extend(((edge, 0.23, at), (crease((5, 0, 2)[i], 0.048, 0.95), 0.69 + 0.18 * i, at + 0.009)))
    return close(mix(*folds), 0.23, 0.18, 760)


def blade_flies(number):
    """Air first, then the edge. Clear the way for the hit four ticks in."""
    flight = BLADE_ARRIVES * TICK
    speed = 1.04 + 0.12 * number
    # Earlier in the slide the scrape is still within a phone's range.
    edge = paper(SLIDE, 0.39 + 0.13 * number, 0.089, speed, 600, 8000, 0.008)
    air = gust(1.39 + 0.104 * number, 0.092, 1.52)
    return close(mix((crest(air, 0.4), 0.63, 0),
                     (crest(edge, (flight - 0.011) / 0.089), 1, 0)), 0.2, 0.13, 770 + number)


def blade_hits(number):
    """A sharp nick and a short split, out of the way before the next flight."""
    split = paper(TEARING, (1.353, 2.875, 4.645)[number], 0.075, 0.89 + 0.08 * number, 430, 7950)
    return close(mix((opens((7, 1, 4)[number], 0.05, 1.17), 1.05, 0),
                     (split, 0.89, 0.003),
                     (slap(0.049, 1.28 - 0.1 * number, 3100), 0.59, 0),
                     (crease((1, 3, 4)[number], 0.038, 1.18), 0.52, 0.029)), 0.25, 0.24, 780 + number)


# --- A Thousand Folds -------------------------------------------------------------------------------------------

def gone():
    """Shorter folds close in on the last snap at tick thirteen."""
    shut = 13 * TICK
    folds = mix(*((crease(i, 0.056 - i * 0.006, 0.91 + 0.08 * i), 0.65 + 0.08 * i, at)
                  for i, at in enumerate((0, 0.066, 0.12, 0.163, 0.19))))
    return close(mix((folds, 1, 0), (grows(gust(1.45, shut, 1.22)[::-1], 1.3), 0.55, 0),
                     (snap(3, 0.045, 1.0), 1.39, shut - 0.005)), 0.25, 0.16, 790)


def copy_opens(number):
    """The previous copy crumples one tick into this sound. Lift out of it late."""
    rise = gust(1.383 + 0.102 * number, 0.199, 1.31 - 0.22 * number)
    return close(mix((crease(1 + number, 0.037, 1.18), 0.37, 0),
                     (crest(rise, 0.69), 0.62, 0),
                     (opens(4 + number, 0.093, 1.12), 0.84, 0.103),
                     (flap(1 + number, 0.064, 1.21), 0.46, 0.122)), 0.23, 0.16, 800 + number)


def copy_strikes(number):
    """Alternate sides. Let the room open up as the hits get heavier."""
    speed = 1.08 - 0.075 * number
    impact = fade(blow(number, 0.19 + 0.18 * number, speed), 0.034, 0.095 + 0.012 * number)
    impact = band(impact, 135)
    sheet = mix((opens((1, 6, 0, 4, 2)[number], 0.102, speed), 1, 0),
                (snap((0, 2, 3, 1, 0)[number], 0.076, speed * 0.84), 0.74, 0.011),
                (crumples(number, 0.075, speed), 0.52, 0.024))
    strike = mix((sheet, 1, 0), (slap(0.088, speed), 0.46, 0),
                 (impact, 0.41 + 0.105 * number, 0))
    room = hall(strike, 0.28 + 0.045 * number, 0.13 + 0.025 * number, 810 + number)
    return across(room, (-0.16, 0.16, -0.13, 0.13, -0.09)[number])


def gather():
    """Five balls open in a single rising breath. No room tail into the pause."""
    seconds = GATHERED * TICK
    lift = mix(*((crumples(i, 0.118, 0.81 + 0.08 * i)[::-1], 0.52, at)
                 for i, at in enumerate((0, 0.117, 0.223, 0.314, 0.402))))
    wind = lasting(WIND, (1.386, 1.93), seconds, 250, 3800, (0.025, 0.02))[::-1]
    figure = mix((wind, 0.55, 0), (lift, 1, 0),
                 (opens(3, 0.165, 1.08)[::-1], 0.45, seconds - 0.165))
    # The remaining 24 ticks are silence in the game.
    return grows(figure[:int(seconds * RATE)], 1.42)


def last_palm():
    """The real palm lands dead centre. A fan of loose sheets follows the contact."""
    palm = mix((blow(3, 1, 0.78, 2.6), 1, 0),
               (body(1, 1.03), 0.61, 0.006), (heavy(2, 0.74), 0.51, 0.002),
               (slap(0.12, 0.82), 0.92, 0), (snap(0, 0.084, 0.7), 0.98, 0))
    burst = mix((paper(RIP, 3.263, 0.22, 0.83, 380, 7800), 0.54, 0.015),
                (opens(2, 0.164, 0.78), 0.83, 0.046),
                (opens(5, 0.128, 0.71), 0.62, 0.102),
                (opens(0, 0.23, 1.13), 0.45, 0.169),
                (gust(1.49, 0.31), 0.37, 0.041))
    strike = hall(mix((dies(palm, 0.048, 0.086), 1, 0), (burst, 1, 0)), 1.06, 0.32, 840)
    return dies(strike.T, 0.128, 0.2).T


def sheets_fall():
    """Let individual corners catch the air as the sheets settle."""
    layers = [(dies(gust(1.42, 0.68, 0.71), 0.05, 0.22), 0.29, 0)]
    # Vary both the time between landings and the stiffness of each sheet.
    landings = ((0, 1, 0.92, 3), (0.12, 0.72, 1.21, 6), (0.221, 0.81, 0.87, 0),
                (0.398, 0.57, 1.05, 2), (0.543, 0.38, 0.79, 5), (0.759, 0.28, 0.89, 4))
    for i, (at, loud, speed, sheet) in enumerate(landings):
        layers.extend(((flap(i, 0.107, speed), 0.31 * loud, at),
                       (opens(sheet, 0.132, speed), 0.69 * loud, at + 0.016),
                       (crumples(i, 0.103, speed), 0.52 * loud, at + 0.047)))
    return close(mix(*layers), 0.42, 0.27, 850)


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    **{f"oriel-unfold-{i + 1}": (unfold, (i,), -12.0) for i in range(2)},
    "oriel-warn": (warn, (), -13.5),
    **{f"oriel-copy-hit-{i + 1}": (copy_hits, (i,), -9.5) for i in range(3)},
    **{f"oriel-crumple-{i + 1}": (crumple, (i,), -13.5) for i in range(2)},
    **{f"oriel-tear-{i + 1}": (torn, (i,), -10.0) for i in range(2)},
    "oriel-swap": (swap, (), -10.5),
    "oriel-blades-fold": (blades_fold, (), -14.0),
    **{f"oriel-blade-fly-{i + 1}": (blade_flies, (i,), -14.0) for i in range(3)},
    **{f"oriel-blade-hit-{i + 1}": (blade_hits, (i,), -9.5) for i in range(3)},
    "oriel-gone": (gone, (), -11.5),
    **{f"oriel-copy-opens-{i + 1}": (copy_opens, (i,), -14.5) for i in range(2)},
    **{f"oriel-strike-{i + 1}": (copy_strikes, (i,), -13.0 + 1.3 * i) for i in range(5)},
    "oriel-gather": (gather, (), -19.0),
    "oriel-last-palm": (last_palm, (), -5.8),
    "oriel-sheets-fall": (sheets_fall, (), -17.0),
}


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        write(folder / f"{name}.wav", fit(sound if sound.ndim == 2 else np.stack([sound, sound], 1), loudness))


if __name__ == "__main__":
    main()
