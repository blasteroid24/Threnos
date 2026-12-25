#!/usr/bin/env python3
"""Makes Vesper's sounds: the stored blow, Still Water, Answer, Ground Toll and his finisher, in which a moon comes down.

Usage: python3 tools/make_vesper.py [output folder]        (needs ffmpeg and numpy)
Recordings of blows, stone, rope, cloth and wind. Only the hum is computed. The bell under Ground Toll is a real one, because bells
made from math sounded like a tin can. The recordings are not changed. The same code always gives the same files.
"""
import math
import struct
import sys
import wave
from pathlib import Path

import numpy as np

from make_bako import BOULDERS, FABRIC, ROPE, SLAB, breaks, cloth, dies, pieces, rubble, smash, stone
from make_blows import (KENNEY, OUT, RATE, air, band, body, close, crack, deep, drawn_in,
                        drive, fade, fit, flesh, heavy, kenney, level, loudness_on_a_phone,
                        mix, plank, read, write)
from make_tamsin import FREESOUND, whole

WIND = FREESOUND / "569109__nikoknecht__short-wind-woosh.mp3"
BELL = KENNEY / "impactBell_heavy_000.ogg"
TAU = 2 * math.pi
TICK = 1 / 60
FRAMES = RATE // 60


# --- Editing the recordings --------------------------------------------------------------------------------------

def shape(sound, *points):
    """Gain at given times in seconds, with straight lines between them."""
    times, gains = zip(*points)
    return sound * np.interp(np.arange(len(sound)) / RATE, times, gains)


def contact(sound):
    """Take out the run-in, including the quiet lead on the punch recordings."""
    start = np.argmax(abs(sound) >= 0.16 * abs(sound).max())
    return shape(sound[start:], (0, 0), (0.00018, 1))


def cut_off(sound, seconds, release):
    return shape(sound[:round(seconds * RATE)], (seconds - release, 1), (seconds - 1 / RATE, 0))


def motion(path, first, seconds, speeds, low, high):
    """Change playback speed continuously. Even out the take before riding its level."""
    n = round(seconds * RATE)
    source = whole(path)
    steps = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(speeds)), speeds)
    positions = first * RATE + steps.cumsum()
    start, end = int(positions[0]), int(positions[-1]) + 2
    x = band(np.interp(positions, np.arange(start, end), source[start:end]), low, high)
    # A moving 24 ms RMS leaves the fibres and little catches intact.
    window = round(0.012 * RATE)
    power = np.pad(x * x, window, mode="reflect").cumsum()
    power = (power[2 * window:] - power[:-2 * window]) / (2 * window)
    return level(x / np.sqrt(power + 0.06 * power.mean()))


def stage(*layers):
    """Mono source, gain, start time and pan (fixed or moving). Keep a solid mono sum."""
    n = max(round(start * RATE) + len(x) for x, _, start, _ in layers)
    out = np.zeros((n, 2))
    for x, gain, start, pan in layers:
        i = round(start * RATE)
        if isinstance(pan, tuple):
            pan = np.linspace(*pan, len(x))
        out[i:i + len(x), 0] += x * gain * (1 - pan)
        out[i:i + len(x), 1] += x * gain * (1 + pan)
    return out


def knock(number, speed):
    return contact(kenney("Generic_light", number, speed, 290, 3600, 0.012, 0.067))


def chip(number, speed, seconds=0.08):
    return contact(pieces(f"falling_{number:02}", seconds, speed, 650, 5100))


def bell():
    """Skip the hammer, retain the muted cluster of partials above the game thud."""
    x = read(BELL, 1.07, 0.055)
    return level(fade(band(x, 335, 870, 4), 0.07, 0.48))


# --- The stored blow --------------------------------------------------------------------------------------------

def store():
    """The blow is drawn in and shut away."""
    return close(mix((drawn_in(0, 0.19), 0.9, 0), (level(band(body(2, 0.8), None, 1100)), 0.8, 0.19)), 0.5, 0.35, 10)


def lost():
    """What he held falls apart."""
    return close(mix((plank(4, 1.25, 0.12), 0.8, 0), (plank(0, 1.0, 0.14), 0.6, 0.06),
                     (air(0.25, 11, 900, 5200, 16), 0.3, 0.01)), 0.35, 0.3, 12)


def catch():
    """A dead stop, tightening fibres moving to centre, then a two-part latch."""
    home = 11 * TICK
    stop = mix((flesh(0.81), 1, 0), (contact(body(1, 1.12)), 0.82, 0),
               (deep(3, 0.86), 0.52, 0), (cloth(2, 0.07), 0.45, 0))
    stop = cut_off(drive(stop, 2.3), 0.038, 0.019)
    span = home - 0.032
    pull = motion(ROPE, 0.84, span, (0.45, 0.74, 1.58), 370, 3950)
    skin = motion(FABRIC, 3.19, span, (0.56, 0.95, 1.3), 240, 2200)
    windup = shape(drive(pull + skin * np.linspace(1, 0.08, len(pull)), 2), (0, 0),
                   (0.019, 0.22), (span - 0.016, 0.62), (span - 0.006, 0), (span, 0))
    shut = mix((knock(1, 1.07), 1, 0), (chip(8, 0.58, 0.04), 0.67, 0),
               (contact(plank(4, 0.9, 0.13)), 0.68, 0.006),
               (contact(body(0, 1.22)), 0.52, 0.004))
    return stage((stop, 1, 0, 0), (windup, 1, 0.032, (-0.36, 0)),
                 (dies(drive(shut, 2.4), 0.024, 0.037), 0.89, home, 0))[:24 * FRAMES]


def draw():
    span = 12 * TICK
    cord = motion(ROPE, 0.69, span, (0.57, 0.68, 1.24), 370, 3600)
    hand = motion(FABRIC, 13.11, span, (0.7, 0.85), 250, 1450)
    return shape(drive(cord + hand * 0.56, 1.6), (0, 0.14), (0.07, 0.28), (0.155, 0.66), (span, 1))


def answer(is_full):
    """The same narrow whip off the palm, but only the full return carries a second mass."""
    line = motion(ROPE, 1.02, 0.068, (1.65, 1.05, 0.67), 900, 4900)
    line = shape(line, (0, 0), (0.009, 1), (0.046, 0.52), (0.068, 0))
    if not is_full:
        snap = mix((crack(1.16, 1150, 6100, 0.044), 1, 0), (knock(3, 1.42), 0.75, 0),
                   (contact(band(flesh(1.24), 720, 3200)), 0.65, 0))
        return stage((cut_off(drive(snap, 2.3), 0.069, 0.046), 1, 0, 0), (line, 0.51, 0, (0, 0.35)))
    palm = mix((crack(0.86, 700, 4600, 0.065), 0.74, 0), (flesh(0.74), 1, 0),
               (contact(body(1, 1.08)), 0.84, 0), (heavy(3, 0.85), 0.56, 0))
    back = mix((contact(stone(2, 0.14, 0.93, 1900)), 0.76, 0),
               (contact(body(3, 1.15)), 0.63, 0.003), (flesh(0.62), 0.9, 0))
    return stage((cut_off(drive(palm, 2.6), 0.13, 0.092), 1, 0, 0), (line, 0.68, 0, (0, 0.36)),
                 (cut_off(drive(back, 2), 0.176, 0.106), 0.84, 0.046, 0.06))


def ground_toll():
    floor = mix((contact(stone(1, 0.2, 0.98, 2500)), 1, 0), (flesh(0.78), 0.8, 0),
                (contact(plank(4, 0.78)), 0.64, 0), (heavy(2, 0.88), 0.59, 0.003),
                (contact(breaks(0, 0.14, 0.79, 2900)), 0.62, 0.012))
    ring = shape(bell(), (0, 0), (0.049, 0.7), (0.116, 1), (0.48, 0.7))
    return stage((cut_off(drive(floor, 2.4), 0.24, 0.184), 1, 0, 0),
                 (ring, 0.59, 0.013, 0), (chip(5, 0.52, 0.12), 0.21, 0.04, -0.36))


# --- Moonfall ---------------------------------------------------------------------------------------------------

def moon_rises():
    span = 18 * TICK
    breath = motion(WIND, 1.32, span, (0.65, 0.85, 1.3), 390, 3600)
    collar = motion(FABRIC, 5.47, span, (0.62, 0.8), 240, 2700)
    inhale = shape(breath, (0, 0.166), (0.09, 0.29), (0.22, 1), (0.262, 0.9), (span, 0))
    return stage((inhale, 1, 0, (0, 0.31)),
                 (shape(collar, (0, 0.395), (0.19, 0.67), (span, 0)), 0.86, 0, (0, -0.35)))


def lifting_blow(number):
    """Palm, turning shin, axe heel, rising kick and throw. The feet leave the floor once."""
    if number == 0:
        hit = mix((crack(1.09, 850, 5300, 0.05), 0.78, 0), (flesh(1.04), 1, 0),
                  (contact(body(1, 1.34)), 0.66, 0), (contact(stone(2, 0.083, 1.12)), 0.53, 0.007))
    elif number == 1:
        hit = mix((contact(plank(4, 1.08)), 0.82, 0), (crack(0.96), 0.64, 0),
                  (cloth(0, 0.115, 1.25), 0.86, 0), (contact(body(0, 1.32)), 0.85, 0.005),
                  (knock(3, 1.26), 0.55, 0.023))
    elif number == 2:
        hit = mix((knock(1, 1.09), 1.55, 0), (contact(plank(2, 0.88)), 0.68, 0),
                  (crack(0.78, 590, 3700), 0.5, 0), (heavy(3, 1.02), 0.46, 0),
                  (flesh(0.83), 0.86, 0.011), (knock(2, 1.31), 1.15, 0.014))
    elif number == 3:
        hit = mix((contact(body(3, 1.19)), 0.61, 0), (flesh(0.71), 1, 0),
                  (cloth(1, 0.154, 0.9), 0.9, 0), (knock(2, 1.5), 0.94, 0.021),
                  (crack(1.02, 670, 4500), 0.73, 0.026))
    else:
        hit = mix((contact(plank(0, 0.8)), 0.58, 0), (crack(0.71), 0.96, 0),
                  (knock(1, 0.98), 0.88, 0), (contact(body(1, 1.04)), 0.74, 0),
                  (heavy(4, 0.88), 0.74, 0), (flesh(0.62), 1, 0.004),
                  (cloth(3, 0.15, 0.74), 0.87, 0.027), (knock(3, 0.96), 0.83, 0.033))

    # Carry the width in two independent air trails. No reflected punch or room tail.
    duration = (0.095, 0.12, 0.141, 0.163, 0.154)[number]
    span = (0.14, 0.18, 0.195, 0.219, 0.15)[number]
    speeds = ((0.77, 1.2), (1.38, 0.71), (1.08, 0.51), (0.5, 1.29), (1.21, 0.48))[number]
    air1 = motion(WIND, 1.24 + 0.066 * number, span, speeds, 355, 3000)
    air2 = motion(FABRIC, (3.2, 5.47, 10.67, 13.13, 3.24)[number], span, speeds, 410, 3300)
    width = 0.2 + number * 0.18
    trail = 0.27 + 0.112 * number
    if number == 1:
        width = -width
    weight = cut_off(drive(hit, 2.6), duration, duration * 0.68)
    swell = ((0, 0), (span * 0.29, 1), (span * 0.62, 0.48), (span, 0))
    return stage((weight, 1, 0, 0), (shape(air1, *swell), trail, 0.01, (-width, width)),
                 (shape(air2, *swell), trail * 0.83, 0.014, -width))


def moon_cracks():
    shell = mix((contact(breaks(1, 0.115, 1.02)), 0.86, 0), (knock(0, 0.98), 0.85, 0),
                (contact(stone(2, 0.19, 0.78, 1600)), 0.86, 0.004))
    return stage((drive(shell, 1.9), 1, 0, 0),
                 (contact(pieces("breaking_03", 0.151, 0.72)), 0.89, 0, -0.29),
                 (chip(8, 0.64), 0.48, 0.061, 0.54), (chip(9, 0.58, 0.124), 0.32, 0.143, -0.49))


def moon_splits():
    palms = mix((flesh(0.72), 1, 0), (contact(body(3, 1.1)), 0.81, 0),
                (contact(stone(0, 0.16, 0.72)), 0.95, 0), (contact(plank(4, 0.97)), 0.73, 0.008))
    return stage((cut_off(drive(palms, 2.3), 0.157, 0.092), 1, 0, 0),
                 (contact(breaks(2, 0.195, 0.89)), 0.74, 0.012, 0.14),
                 (contact(pieces("breaking_01", 0.19, 0.67)), 0.8, 0.043, -0.3),
                 (contact(breaks(1, 0.16, 0.87)), 0.71, 0.081, 0.42),
                 (contact(breaks(0, 0.147, 1.07)), 0.56, 0.158, -0.52),
                 (contact(pieces("breaking_02", 0.18, 0.86)), 0.46, 0.22, 0.66),
                 (chip(5, 0.64, 0.116), 0.27, 0.294, -0.73),
                 (chip(8, 0.76, 0.078), 0.15, 0.37, 0.78))[:28 * FRAMES]


def light_returns():
    span = 32 * TICK
    air = motion(WIND, 1.22, span, (0.6, 0.69, 0.86, 1.39), 370, 3400)
    cord = motion(ROPE, 1.148, span, (0.59, 0.94, 1.27), 430, 3800)
    # The catch's tightening fibres, now coming in from both sides.
    pull = ((0, 0.089), (0.18, 0.114), (0.32, 0.26), (0.45, 0.53), (span, 1))
    return stage((shape(air, *pull), 0.83, 0, (-0.77, 0)), (shape(cord, *pull), 1, 0, (0.77, 0)))


def moon_falls():
    span = 24 * TICK
    fall = motion(BOULDERS, 37.53, span, (0.52, 0.57, 0.74, 1.05, 1.83), 125, 2300)
    drag = motion(SLAB, 8.43, span, (0.47, 0.53, 0.72, 1.27), 280, 3000)
    rush = motion(WIND, 1.27, span, (0.57, 0.65, 0.82, 1.53), 330, 3500)
    plunge = ((0, 0.095), (0.15, 0.19), (0.27, 0.36), (0.35, 0.61), (span, 1))
    return stage((shape(fall, *plunge), 1, 0, 0), (shape(drag, *plunge), 0.73, 0, (-0.58, 0)),
                 (shape(rush, *plunge), 0.9, 0, (0.58, 0)))


def moonburst():
    """A flat landing. Leave the low centre to the game thud and knockout toll."""
    strike = mix((contact(smash(0.25, 0.84, 4200)), 1, 0), (contact(stone(0, 0.27, 0.9)), 1, 0),
                 (crack(0.68, 650, 4400), 0.85, 0), (contact(breaks(1, 0.22, 0.83)), 0.88, 0.003),
                 (contact(body(1, 1.13)), 0.71, 0))
    # After the initial impact, open out into falling masonry during the freeze.
    return stage((cut_off(drive(band(strike, 210, 4800), 3), 0.24, 0.18), 1, 0, 0),
                 (rubble(0.35, 0.74, 2800), 0.67, 0.071, -0.36),
                 (contact(breaks(0, 0.24, 0.74)), 0.67, 0.138, 0.33),
                 (contact(smash(0.31, 0.59, 3300)), 0.68, 0.164, 0),
                 (chip(5, 0.52, 0.185), 0.4, 0.186, 0.57),
                 (contact(pieces("breaking_01", 0.24, 0.54)), 0.39, 0.211, -0.61))


def moon_rain():
    """Two close slabs, then individual stones. Leave a clear pocket around tick 370."""
    grit = motion(SLAB, 4.67, 0.64, (0.98, 0.77), 760, 3100)
    distant = dies(grit, 0, 0.106)
    return stage((contact(stone(0, 0.215, 0.82)), 1, 0, -0.19),
                 (chip(8, 0.57, 0.118), 0.67, 0, -0.36),
                 (rubble(0.295, 0.87, 3200), 0.47, 0.016, 0.28),
                 (contact(stone(2, 0.181, 0.97)), 0.91, 0.123, 0.36),
                 (chip(5, 0.49, 0.112), 0.58, 0.174, 0.48),
                 (contact(stone(1, 0.146, 1.14)), 0.53, 0.315, -0.42),
                 (chip(9, 0.69, 0.13), 0.47, 0.35, -0.58),
                 (chip(1, 0.72, 0.11), 0.44, 0.542, 0.61),
                 (chip(8, 0.84, 0.129), 0.31, 0.591, 0.46),
                 (chip(5, 0.78, 0.14), 0.19, 0.84, -0.65),
                 (shape(distant, (0, 0), (0.024, 1)), 0.12, 0.832, 0.68))


def last_piece():
    flake = mix((chip(8, 0.69, 0.026), 1, 0), (knock(3, 1.63), 0.58, 0),
                (cloth(2, 0.059, 1.33), 0.29, 0))
    return cut_off(dies(flake, 0.004, 0.012), 0.054, 0.028)


# --- The hum ----------------------------------------------------------------------------------------------------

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


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    "vesper-store": (store, (), -12.1),
    "vesper-lost": (lost, (), -12.6),
    "vesper-catch": (catch, (), -10.0),
    "vesper-draw": (draw, (), -16.0),
    "vesper-answer-faint": (answer, (False,), -10.5),
    "vesper-answer-full": (answer, (True,), -7.6),
    "vesper-ground-toll": (ground_toll, (), -8.2),
    "vesper-moon-rises": (moon_rises, (), -15.0),
    **{f"vesper-blow-{i + 1}": (lifting_blow, (i,), loudness)
       for i, loudness in enumerate((-12.3, -11.2, -9.7, -7.95, -6.85))},
    "vesper-moon-cracks": (moon_cracks, (), -9.0),
    "vesper-moon-splits": (moon_splits, (), -7.6),
    "vesper-light-returns": (light_returns, (), -20.0),
    "vesper-moon-falls": (moon_falls, (), -12.0),
    "vesper-moonburst": (moonburst, (), -5.6),
    "vesper-moon-rain": (moon_rain, (), -14.0),
    "vesper-last-piece": (last_piece, (), -22.0),
}


# --- Loudness and writing ----------------------------------------------------------------------------------------

def master(name, sound, target):
    """Set the loudest 50 ms after the edit. Preserve exact lengths and hard stops."""
    if sound.ndim == 1:
        sound = np.stack([sound, sound], 1)
    sound = np.stack([band(side, 83, 7200) for side in sound.T], 1)
    edge = np.ones(len(sound))
    # Tiny ramps at the edit points, including the last 2 ms of each pull.
    edge[:10] = np.linspace(0, 1, 10)
    edge[-88:] = np.linspace(1, 0, 88)
    ceiling = {"vesper-ground-toll": 0.55, "vesper-answer-full": 0.63,
               "vesper-catch": 0.71, "vesper-moonburst": 0.61}.get(name, 0.79)
    if name == "vesper-moonburst":
        # The game layers crest together between 35 and 150 ms.
        edge = shape(edge, (0, 1), (0.011, 1), (0.016, 0.84), (0.024, 0.84), (0.035, 0.33),
                     (0.076, 0.27), (0.102, 0.29), (0.146, 0.46), (0.176, 1), (0.29, 0.84), (0.4, 0.26), (0.47, 0))
    for density in (0.35, 0.85, 1.3, 1.8, 2.4, 3.1, 4.0, 5.0):
        sides = drive(sound, density) * edge[:, None]
        # Remove any offset left by saturation without adding signal inside the gaps.
        sides -= sides.sum(axis=0) * abs(sides) / abs(sides).sum(axis=0)
        sides = level(sides) * ceiling
        measured = loudness_on_a_phone(sides)
        if measured >= target:
            break
    if measured < target - 0.1:
        raise ValueError(f"{name} cannot reach {target} within the peak limit")
    return sides * min(1, 10 ** ((target - measured) / 20))


def save(path, sides):
    if np.max(abs(sides)) > 0.92:
        raise ValueError(f"{path.stem} exceeds the peak limit")
    with wave.open(str(path), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(np.rint(sides * 32767).astype("<i2").tobytes())
    print(f"{path.stem}: {len(sides) / RATE:.4f} s, peak {abs(sides).max():.3f}, "
          f"on a phone {loudness_on_a_phone(sides):.1f}")


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        path = folder / f"{name}.wav"
        if make in (store, lost):
            write(path, fit(sound, loudness))
        else:
            save(path, master(name, sound, loudness))
    print(write_loop(folder / "vesper-hum.wav", hum(), 0.6))


if __name__ == "__main__":
    main()
