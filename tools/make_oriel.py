#!/usr/bin/env python3
"""Makes Oriel's paper, wind and blows from the game's recordings.

Usage: python3 tools/make_oriel.py [output folder]        (needs ffmpeg and numpy)
"""
import sys
from pathlib import Path

import numpy as np

from make_bako import crest, grows
from make_blows import OUT, RATE, band, blow, body, close, drive, fade, fit, hall, heavy, loudness_on_a_phone, mix, write
from make_tamsin import FREESOUND, TICK, cut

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

# Ticks from the start of a sound to what is seen.
BOMB_IS_FOLDED = 10
BOMB_IS_PULLED = 8
BLADE_ARRIVES = 4
COPIES_ARE_OPEN = (11, 14, 16, 19, 21)
PACKET_IS_CLOSED = 19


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


def spread(*layers):
    """Pan separate sheets by level only. Their sum in mono stays the same."""
    return np.stack([mix(*((sound, gain * (1 + side * pan), at) for sound, gain, at, pan in layers))
                     for side in (-1, 1)], axis=1)


def palm(seconds, speed):
    """Just the flat contact of the newspaper, before the second beat."""
    return paper(NEWSPAPER, 0.015, seconds, speed, 190, 5200, 0.0005, 0.55)


def rush(first, seconds, speed, peak):
    """A short gust with the broader scrape of paper sliding through it."""
    air = gust(first, seconds, speed)
    edge = paper(SLIDE, 0.26, seconds, speed * 0.86, 600, 5800, 0.004)
    return crest(mix((air, 1, 0), (edge, 0.54, 0)), peak)


# --- The bomb ---------------------------------------------------------------------------------------------------

def bomb_folds():
    """Four narrowing folds and a lock inside the single tick left before release."""
    lock = BOMB_IS_FOLDED * TICK
    folds = [(crease(n, 0.042 - 0.005 * i, 0.86 + 0.11 * i), 0.55 + 0.09 * i, at)
             for i, (n, at) in enumerate(((5, 0), (0, 0.055), (1, 0.1), (4, 0.134)))]
    # A dense, short contact survives the writer's fade across the lock.
    latch = mix((palm(0.019, 1.06), 0.7, 0), (snap(1, 0.018, 1.08), 1, 0.001))
    return mix(*folds, (flap(1, 0.045, 1.1), 0.26, 0), (opens(4, 0.038, 0.92), 0.38, 0.055),
               (drive(latch, 2.25), 1.85, lock - 0.004))


def bomb_flies():
    """Most of the push fits in two ticks. Only the corners turning in air trail behind."""
    layers = [(opens(7, 0.036, 1.12), 1, 0, 0), (rush(1.48, 0.067, 1.26, 0.24), 0.96, 0, 0),
              (flap(0, 0.032, 1.3), 0.58, 0, 0)]
    for i, (at, gain, side) in enumerate(((0.052, 0.31, -0.18), (0.119, 0.23, 0.22),
                                          (0.198, 0.15, -0.2), (0.291, 0.085, 0.17))):
        speed = 1.28 - 0.115 * i
        layers.extend(((flap((1, 3, 0, 2)[i], 0.038, speed), gain * 0.83, at, side),
                       (opens((2, 1, 6, 3)[i], 0.048, speed), gain * 1.03, at + 0.009, side)))
    return spread(*layers)


def bomb_sticks(number):
    """A flat slap, then the four corners take hold individually."""
    speed = 1.02 - 0.12 * number
    layers = [(palm(0.039, speed), 1, 0, 0), (snap(1 - number, 0.028, speed), 0.76, 0, 0),
              (flap(2 + number, 0.029, 0.88), 0.33, 0, 0)]
    times = ((0.038, 0.067, 0.093, 0.116), (0.035, 0.06, 0.09, 0.118))[number]
    for i, at in enumerate(times):
        fold = (0, 1, 4, 5)[(i + number) % 4]
        layers.append((crease(fold, 0.021, speed + 0.05 * i), (0.66, 0.59, 0.53, 0.72)[i], at, (-1) ** i * 0.14))
    return spread(*layers)


def bomb_swells(number):
    """One recognisable flex and snap. Shorten the intake, raise the whole sheet and choke the release."""
    speed = (0.69, 0.94, 1.32)[number]
    catch = (0.032, 0.019, 0.009)[number]
    flex = flap(0, catch + 0.012, speed * 1.14)
    split = mix((snap(1, 0.041 / speed, speed), 1, 0), (crease(0, 0.034 / speed, speed), 0.87, 0),
                (palm(0.031 / speed, speed), 0.74 - 0.11 * number, 0),
                (opens(7, 0.068 / speed, speed), 0.63 + 0.13 * number, 0.004))
    return mix((flex[::-1], 0.4, 0), (crumples(0, catch + 0.01, speed), 0.28, 0),
               (split, 1, catch), (flap(3, 0.059 / speed, speed), 0.24, catch + 0.005))


def bomb_pulled():
    """A small tug, then the edges and air suck in together and stop short of the pop."""
    end = BOMB_IS_PULLED * TICK - 0.018
    edge = paper(SLIDE, 0.31, end, 1.16, 550, 6200, 0.003, 0.06)
    air = paper(WIND, 1.51, end, 1.27, 340, 4700, 0.004, 0.12)
    return mix((opens(4, 0.028, 1.08), 0.19, 0), (grows(air[::-1], 1.5), 0.85, 0),
               (grows(edge, 2.6), 0.88, 0), (opens(7, 0.061, 1.12)[::-1], 1.25, end - 0.074))


def bomb_bursts():
    """A dry pop with room underneath for the game's own punch. The split blows out into separate leaves."""
    pop = mix((palm(0.039, 0.89), 1.06, 0), (snap(0, 0.035, 0.85), 1.1, 0),
              (paper(RIP, 4.832, 0.067, 0.91, 240, 3700), 0.8, 0),
              (fade(band(blow(2, 0.4, 1.02), 160, 3900), 0.018, 0.074), 0.86, 0))
    burst = spread((drive(pop, 2.85), 1, 0, 0),
                   (paper(RIP, 3.28, 0.115, 1.05, 460, 7300), 0.55, 0.011, -0.12),
                   (opens(2, 0.104, 0.9), 0.58, 0.052, 0.21),
                   (rush(1.415, 0.238, 1.14, 0.37), 0.44, 0.038, 0),
                   (opens(5, 0.092, 0.83), 0.45, 0.104, -0.32),
                   (flap(1, 0.058, 1.12), 0.24, 0.123, -0.28),
                   (opens(0, 0.122, 0.94), 0.31, 0.178, 0.37),
                   (flap(3, 0.067, 0.86), 0.13, 0.211, 0.32),
                   (opens(6, 0.106, 0.96), 0.17, 0.261, -0.22))
    # Leave peak headroom where the rip, pop and the separate punch coincide.
    return drive(burst, 1.2)


def bomb_lost():
    """A seam slips, then the slack sheet droops and drops away."""
    return mix((crumples(3, 0.073, 0.89), 0.85, 0), (opens(6, 0.079, 0.87), 0.54, 0.008),
               (flap(1, 0.054, 0.91), 0.32, 0.069), (opens(3, 0.107, 0.71), 0.42, 0.14),
               (flap(3, 0.078, 0.73), 0.17, 0.153))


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
    """The wind and folds narrow to a single line at tick ten."""
    shut = 10 * TICK
    folds = [(crease(n, 0.042 - i * 0.005, 0.8 + 0.14 * i), 0.45 + 0.06 * i, at, side)
             for i, (n, at, side) in enumerate(((0, 0, -0.38), (5, 0.049, 0.3), (4, 0.088, -0.23),
                                               (1, 0.119, 0.15), (3, 0.143, -0.08)))]
    return spread(*folds, (rush(1.44, shut, 1.19, 0.8), 0.41, 0, 0),
                  (opens(1, 0.061, 1.12)[::-1], 0.53, shut - 0.061, 0),
                  (snap(3, 0.033, 1.09), 1.19, shut - 0.002, 0),
                  (palm(0.041, 1.16), 1, shut - 0.005, 0))


def copies_open():
    """Air draws back. Five quick openings walk around the target, yielding to the first strike."""
    layers = [(opens(6, 0.068, 0.85), 0.24, 0, 0), (rush(1.4, 0.184, 1.16, 0.75), 0.29, 0, 0)]
    for i, tick in enumerate(COPIES_ARE_OPEN):
        at = tick * TICK
        side = (-0.36, 0.33, -0.18, 0.28, -0.32)[i]
        gain = (1, 1.03, 1.02, 0.76, 0.73)[i]
        speed = 0.9 + 0.065 * i
        sheet = mix((opens((7, 4, 1, 2, 7)[i], 0.027, speed), 1.05, 0),
                    (snap((1, 0, 1, 3, 0)[i], 0.024, speed), 0.86, 0),
                    (palm(0.022, speed), 0.64, 0))
        layers.extend(((flap(i % 4, 0.022, speed)[::-1], 0.21 * gain, at - 0.021, side),
                       (sheet, gain, at - 0.003, side)))
    return spread(*layers)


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


def wraps(number):
    """Leave the attack to the strike. Short brushes of air turn into soft, staggered contacts."""
    side = 0.23 if number else -0.23
    layers = [(paper(SLIDE, 0.2, 0.087, 0.81, 520, 3900), 0.12, 0, side),
              (rush(1.51, 0.078, 0.96, 0.54), 0.52, 0, side)]
    times = ((4.1, 7.9, 10.1, 14.3, 17.6), (4.4, 7.1, 11.4, 13.7, 17.1))[number]
    for i, tick in enumerate(times):
        at = tick * TICK
        gain = (0.67, 0.39, 0.32, 0.26, 0.19)[i]
        speed = 0.83 + 0.07 * ((i * 2 + number) % 5)
        edge = paper(UNFOLDING, OPENINGS[(i + 2 * number) % 8], 0.041, speed, 450, 4200, 0.003)
        layers.extend(((flap((i + number) % 4, 0.028, speed)[::-1], gain * 0.55, at - 0.024, side),
                       (edge, gain * 0.72, at, -side), (palm(0.021, speed), gain * 0.39, at, 0)))
    return spread(*layers)


def packet_closes():
    """Stack larger folds from both sides, then shut the whole stack together and cut to quiet."""
    shut = PACKET_IS_CLOSED * TICK
    layers = [(rush(1.425, 0.203, 0.93, 0.72), 0.32, 0.092, 0)]
    for i, at in enumerate((0, 0.077, 0.142, 0.198, 0.243, 0.279)):
        speed = 0.69 + 0.062 * i
        side = (-1) ** i * (0.35 - 0.055 * i)
        gain = 0.36 + i * 0.059
        layers.extend(((crease((0, 5, 2, 1, 4, 3)[i], 0.052 - 0.005 * i, speed), gain, at, side),
                       (flap(i % 4, 0.05 - 0.004 * i, speed), gain * 0.56, at, side)))
    lock = mix((snap(0, 0.04, 0.74), 1.13, 0), (palm(0.053, 0.71), 1.1, 0),
               (paper(RIP, 4.832, 0.049, 0.74, 220, 3200), 0.77, 0),
               (fade(body(1, 1.22), 0.021, 0.053), 1.12, 0))
    layers.append((drive(lock, 2.1), 1.42, shut - 0.004, 0))
    return spread(*layers)


def packet_cracks(number):
    """A buckling sheet at the centre. Each split travels farther, in time and across the packet."""
    speed = 0.93 - 0.105 * number
    width = (0.12, 0.34, 0.56)[number]
    length = (0.053, 0.079, 0.107)[number]
    tear = paper(TEARING, (1.353, 4.61, 0.265)[number], length, speed, 380, 6600)
    return spread((fade(body(number, 1.31 - 0.09 * number), 0.021, length), 0.53 + 0.082 * number, 0, 0),
                  (palm(0.028, speed), 0.73, 0, 0), (crumples(4 - number, 0.043, speed), 0.61, 0, 0),
                  (snap((3, 1, 0)[number], 0.027, speed), 0.94, 0.006, 0),
                  (tear, 0.6, 0.008, -width),
                  (opens((1, 2, 7)[number], length * 0.72, speed), 0.93, length * 0.35, width),
                  (crease((4, 0, 5)[number], 0.031, speed), 0.63, length * 0.69, width))


def packet_bursts():
    """The heel and both sides of the tear hit together. Let the storm break up before the fall."""
    heel = mix((fade(band(blow(3, 1, 0.84, 2.5), 110), 0.039, 0.131), 1, 0),
               (fade(body(1, 1.17), 0.036, 0.099), 0.72, 0),
               (palm(0.048, 0.75), 1.14, 0), (snap(0, 0.044, 0.72), 1.19, 0),
               (paper(RIP, 4.832, 0.081, 0.8, 220, 4200), 0.95, 0))
    layers = [(drive(heel, 2.35), 1.25, 0, 0), (opens(7, 0.036, 0.94), 0.78, 0, 0),
              (paper(RIP, 3.292, 0.162, 0.76, 320, 7800), 0.77, 0, -0.19),
              (paper(TEARING, 5.927, 0.118, 0.71, 320, 7200), 0.72, 0.002, 0.3),
              (rush(1.395, 0.324, 0.91, 0.34), 0.69, 0.027, 0)]
    for i, at in enumerate((0.028, 0.061, 0.106, 0.137, 0.183, 0.232, 0.264, 0.318)):
        side = (-1) ** i * (0.2 + 0.042 * i)
        gain = (0.85, 0.72, 0.68, 0.62, 0.54, 0.44, 0.35, 0.22)[i]
        speed = 0.74 + 0.09 * ((i * 3) % 5)
        layers.extend(((opens((3, 7, 5, 0, 2, 6, 1, 4)[i], 0.105, speed), gain, at, side),
                       (flap(i % 4, 0.058, speed), gain * 0.59, at + 0.01, side)))
    return spread(*layers)


def crash():
    """Low floor contact, a broad slap above it, then a small fountain of paper settling unevenly."""
    fall = mix((fade(band(heavy(1, 0.93), 100), 0.04, 0.141), 0.93, 0),
               (fade(body(0, 1.13), 0.041, 0.147), 0.88, 0),
               (slap(0.097, 0.77, 3800), 0.99, 0), (opens(7, 0.049, 0.73), 0.58, 0))
    layers = [(drive(fall, 2.1), 1, 0, 0), (crumples(2, 0.101, 0.82), 0.37, 0.015, -0.15),
              (flap(0, 0.075, 1.14)[::-1], 0.27, 0.05, 0.17)]
    landings = ((0.124, 0.49, 1.08, 3), (0.183, 0.37, 0.96, 6), (0.293, 0.3, 0.85, 0),
                (0.448, 0.2, 0.91, 2), (0.637, 0.115, 0.73, 4))
    for i, (at, gain, speed, sheet) in enumerate(landings):
        side = (-0.38, 0.31, 0.14, -0.23, 0.41)[i]
        layers.extend(((flap(i % 4, 0.059, speed), 0.56 * gain, at, side),
                       (opens(sheet, 0.11, speed), gain, at + 0.005, side),
                       (crumples(i, 0.082, speed), 0.45 * gain, at + 0.026, side)))
    return spread(*layers)


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    "oriel-bomb-fold": (bomb_folds, (), -14.0),
    "oriel-bomb-throw": (bomb_flies, (), -13.7),
    **{f"oriel-bomb-stick-{i + 1}": (bomb_sticks, (i,), -11.5) for i in range(2)},
    **{f"oriel-bomb-swell-{i + 1}": (bomb_swells, (i,), -13.3 + 1.55 * i) for i in range(3)},
    "oriel-bomb-pull": (bomb_pulled, (), -15.0),
    "oriel-bomb-burst": (bomb_bursts, (), -6.2),
    "oriel-bomb-lost": (bomb_lost, (), -16.4),
    "oriel-blades-fold": (blades_fold, (), -14.0),
    **{f"oriel-blade-fly-{i + 1}": (blade_flies, (i,), -14.0) for i in range(3)},
    **{f"oriel-blade-hit-{i + 1}": (blade_hits, (i,), -9.5) for i in range(3)},
    "oriel-gone": (gone, (), -11.5),
    "oriel-copies-open": (copies_open, (), -12.5),
    **{f"oriel-strike-{i + 1}": (copy_strikes, (i,), -13.0 + 1.3 * i) for i in range(5)},
    **{f"oriel-wrap-{i + 1}": (wraps, (i,), -16.0) for i in range(2)},
    "oriel-packet-close": (packet_closes, (), -10.8),
    **{f"oriel-packet-crack-{i + 1}": (packet_cracks, (i,), -12.5 + 1.5 * i) for i in range(3)},
    "oriel-packet-burst": (packet_bursts, (), -4.45),
    "oriel-crash": (crash, (), -9.0),
}


def balance(sides, loudness):
    """Remove low rumble after drive, and account for write's fade on short, late accents."""
    clean = np.stack([band(side, 75) for side in sides.T], 1)
    ramp, tail = int(0.0005 * RATE), min(int(0.03 * RATE), len(clean) // 4)
    envelope = np.ones((len(clean), 1))
    envelope[:ramp, 0] = np.linspace(0, 1, ramp)
    envelope[-tail:, 0] = np.linspace(1, 0, tail)
    clean -= np.average(clean, axis=0, weights=envelope[:, 0])
    gain = 10 ** ((loudness - loudness_on_a_phone(clean * envelope)) / 20)
    return clean * min(gain, 0.9199 / np.abs(clean).max())


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        sides = fit(sound if sound.ndim == 2 else np.stack([sound, sound], 1), loudness)
        if make not in (blades_fold, blade_flies, blade_hits, copy_strikes):
            sides = balance(sides, loudness)
        write(folder / f"{name}.wav", sides)


if __name__ == "__main__":
    main()
