#!/usr/bin/env python3
"""Makes the steps and falls for each floor, and the sounds of rounds and menu buttons, from recordings.

Usage: python3 tools/make_steps.py [output folder]        (needs ffmpeg and numpy)
Uses the layers of tools/make_blows.py. Nothing has a note. The same code always gives the same files.
"""
import sys
from pathlib import Path

import numpy as np

from make_blows import KENNEY, OUT, air, band, blow, close, deep, drive, fade, fit, hall, kenney, level, mix, plank, read, write


def tap(name, number, speed, low, high, length):
    """The first moment of a recording."""
    return level(fade(band(read(KENNEY / f"{name}_00{number}.ogg", speed), low, high), length * 0.3, length))


def splash(seed, seconds, speed):
    """Thin water thrown aside: air that starts a moment after the foot, and breaks up."""
    water = band(air(seconds, seed, 1800, 7000, speed), 1500, 7500)
    grain = np.random.default_rng(seed + 100).random(len(water) // 180 + 2)
    return level(water * np.interp(np.arange(len(water)) / 180, np.arange(len(grain)), grain ** 2))


# --- Floors: wet stone in the foundry, mosaic in the amphitheater, planks on the train ----------------------------

def step_stone(number):
    return mix((tap("footstep_concrete", number, 0.85, 120, 3500, 0.10), 1, 0), (splash(20 + number, 0.12, 30), 0.30, 0.008))


def step_mosaic(number):
    return mix((tap("footstep_concrete", number, 1.2, 250, 6000, 0.07), 1, 0),
               (tap("impactGeneric_light", number, 1.5, 1200, 7000, 0.04), 0.30, 0.004))


def step_wood(number):
    return mix((tap("footstep_wood", number, 1.1, 90, 3000, 0.14), 1, 0), (plank(number, 1.2, 0.12), 0.45, 0.002))


def body_falls(number):
    """Back and shoulders, then a leg. The deep thud of the game plays under it."""
    return mix((kenney("Punch_medium", number, 0.72, 120, 1400, 0.06, 0.3), 1, 0), (deep(number, 0.8), 0.5, 0),
               (kenney("Punch_medium", (number + 1) % 5, 0.9, 150, 1600, 0.04, 0.2), 0.4, 0.095))


def fall_stone(number):
    return close(mix((body_falls(number), 1, 0), (splash(40 + number, 0.35, 11), 0.35, 0.012)), 0.9, 0.5, 50 + number)


def fall_mosaic(number):
    return close(mix((body_falls(number), 1, 0), (tap("impactGeneric_light", number, 0.9, 900, 6000, 0.07), 0.35, 0.004),
                     (tap("impactGeneric_light", number + 1, 1.2, 1200, 6000, 0.05), 0.2, 0.1)), 0.7, 0.4, 60 + number)


def fall_wood(number):
    return close(mix((body_falls(number), 1, 0), (plank(number, 0.62, 0.34), 0.75, 0.002), (plank(number + 1, 0.8, 0.2), 0.3, 0.098)),
                 0.3, 0.25, 70 + number)


# --- Rounds: drums, because the announcer has the words -----------------------------------------------------------

def drum(number, speed, hard=2.0):
    """A big skin struck once: a low body, and the stick, which a phone can play."""
    return drive(mix((deep(number, speed), 1, 0), (kenney("Punch_medium", number, speed * 0.8, 110, 1300, 0.08, 0.4), 0.8, 0),
                     (plank(number, speed * 0.8, 0.14), 0.4, 0)), hard)


def rush(seconds, seed):
    """Air drawn toward a blow."""
    return level(air(seconds, seed, 250, 2600, 0) * np.linspace(0, 1, int(seconds * 44100)) ** 3)


def round_start():
    return hall(mix((rush(0.30, 1), 0.22, 0), (drum(0, 0.75), 1, 0.30)), 1.4, 0.6, 81)


def round_final():
    """Heavier, and struck twice."""
    return hall(mix((rush(0.30, 2), 0.25, 0), (drum(1, 0.72), 0.75, 0.30), (drum(2, 0.62, 2.6), 1, 0.52)), 1.7, 0.7, 82)


def time_over():
    """Two dry blows on wood that sink, then the air goes out."""
    return hall(mix((plank(2, 0.8, 0.22), 0.8, 0), (drum(3, 0.9), 0.6, 0), (plank(3, 0.62, 0.26), 0.9, 0.24), (drum(4, 0.7), 0.9, 0.24),
                    (air(0.7, 3, 180, 1400, 5), 0.12, 0.28)), 1.2, 0.5, 83)


def victory():
    """The drums run up to one great blow."""
    run = [(drum(i % 5, 0.95 - 0.06 * i), 0.35 + 0.13 * i, start) for i, start in enumerate((0, 0.17, 0.32, 0.45))]
    return hall(mix(*run, (rush(0.22, 4), 0.2, 0.38), (blow(3, 1, 0.68, 2.6), 1, 0.62), (drum(2, 0.6, 2.4), 0.9, 0.62),
                    (air(0.9, 5, 300, 3800, 4), 0.14, 0.64)), 2.0, 0.75, 84)


def defeat():
    """Three blows, each lower, slower and weaker."""
    return hall(mix((drum(1, 0.72), 1, 0), (drum(3, 0.6), 0.7, 0.42), (drum(4, 0.5), 0.45, 0.95),
                    (air(1.2, 6, 120, 900, 2.5), 0.16, 0.05)), 1.9, 0.7, 85)


# --- Menu ---------------------------------------------------------------------------------------------------------

def button_move():
    """Past one choice to the next: a small dry tick."""
    return mix((tap("impactGeneric_light", 2, 1.35, 500, 7000, 0.035), 1, 0))


def button_confirm():
    """A latch falls shut."""
    return close(mix((tap("impactGeneric_light", 0, 1.0, 300, 6000, 0.06), 0.7, 0), (plank(1, 1.15, 0.13), 1, 0.012),
                     (deep(1, 1.3), 0.4, 0.012)), 0.4, 0.3, 91)


def button_back():
    """The same latch, opened: softer and the other way round."""
    return close(mix((plank(3, 1.0, 0.09), 0.7, 0), (tap("impactGeneric_light", 3, 0.8, 300, 3500, 0.05), 0.5, 0.055)), 0.35, 0.25, 92)


def button_fight():
    """Into the fight: the latch and a drum behind it."""
    return hall(mix((tap("impactGeneric_light", 0, 1.0, 300, 6000, 0.06), 0.4, 0), (plank(1, 1.0, 0.15), 0.6, 0.012), (drum(0, 0.85), 1, 0.012)),
                1.1, 0.5, 93)


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    **{f"step-{floor}-{i + 1}": (make, (number,), -14.0) for floor, make in (("stone", step_stone), ("mosaic", step_mosaic), ("wood", step_wood))
       for i, number in enumerate((0, 2, 3))},
    **{f"fall-{floor}-{i + 1}": (make, (number,), -10.0) for floor, make in (("stone", fall_stone), ("mosaic", fall_mosaic), ("wood", fall_wood))
       for i, number in enumerate((0, 2))},
    "round-start": (round_start, (), -11.0),
    "round-final": (round_final, (), -10.0),
    "time-over": (time_over, (), -10.5),
    "victory": (victory, (), -8.5),
    "defeat": (defeat, (), -11.0),
    "button-move": (button_move, (), -17.0),
    "button-confirm": (button_confirm, (), -14.0),
    "button-back": (button_back, (), -16.0),
    "button-fight": (button_fight, (), -11.5),
}


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        write(folder / f"{name}.wav", fit(sound if sound.ndim == 2 else np.stack([sound, sound], 1), loudness))


if __name__ == "__main__":
    main()
