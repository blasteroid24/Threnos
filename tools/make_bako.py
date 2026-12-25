#!/usr/bin/env python3
"""Makes the sounds of Bako's stone hand, his armor, his throws and the rock he breaks out of the floor, from recordings.

Usage: python3 tools/make_bako.py [output folder]        (needs ffmpeg and numpy)
Heavy stone dropped on stone, concrete breaking, a slab dragged along the ground, falling rubble, cloth and rope, and the
blows of tools/make_blows.py. Nothing has a note: of recordings that ring only the dull part is used. The recordings are
not changed. The same code always gives the same files.
"""
import sys
from pathlib import Path

import numpy as np

from make_blows import OUT, RATE, band, blow, close, deep, drive, fit, hall, heavy, level, mix, plank, write
from make_tamsin import FREESOUND, OPEN_GAME_ART, TICK, TORCH, TORCH_SWINGS, cut, lasting

STONE_ON_STONE = FREESOUND / "675741__craigsmith__heavy-stone-falling-onto-stone.mp3"
BOULDERS = FREESOUND / "675733__craigsmith__boulders-fall-down-mountain.mp3"
WALL = FREESOUND / "675899__craigsmith__wall-falls-down.mp3"
CONCRETE = FREESOUND / "843339__loganzsound__concrete-breaks-several.mp3"
SMASH = FREESOUND / "522099__magnuswaker__concrete-smash-2.mp3"
SLAB = FREESOUND / "738784__cheatinsloth__heavy-stone-scraping.mp3"
DEBRIS = FREESOUND / "550342__nox_sound__stones-falls-debris.mp3"
ROCK_SLIDE = FREESOUND / "500638__betchkal__cathedral-mountain-rock-slide.mp3"
FABRIC = FREESOUND / "846612__takimeko__fabric-grab.mp3"
ROPE = FREESOUND / "664929__vestibule-door__rope-leathery-creaking.mp3"

# Where in the recordings, in seconds. Contacts begin on the given moment.
STONE_DROPS = (6.665, 2.644, 0.214)
CONCRETE_BREAKS = (6.173, 3.211, 0.111)
FABRIC_GRABS = (3.185, 13.108, 10.654, 5.468)
SLAB_PULLS = (4.62, 8.42, 22.36)
RUBBLE_FALLS = 25.165
WALL_BREAKS = 3.455
BOULDERS_ROLL = 37.52
ROPE_TIGHTENS = 0.75

# When things happen, in ticks from the start of the sound.
OVER_THE_SHOULDER_LANDS = 23
BOULDER_FREE, BOULDER_THROWN = 16, 32

# A swung torch hums around 300 Hz. Where it is heard alone, it starts above that.
TORCH_HUMS_UNTIL = 420

# Above this broken concrete rings like a plate.
CONCRETE_RINGS_FROM = 4200


# --- Layers -----------------------------------------------------------------------------------------------------

def dies(sound, hold, fall):
    """Holds, and then dies away: after each `fall` seconds a third is left."""
    time = np.arange(sound.shape[-1]) / RATE
    return sound * np.exp(-np.maximum(0, time - hold) / fall)


def grows(sound, power):
    return level(sound * np.linspace(0.03, 1, len(sound)) ** power)


def crest(sound, at):
    """Loudest at a moment between 0 and 1."""
    way = np.linspace(0, 1, len(sound))
    return level(sound * np.where(way < at, way / at, (1 - way) / (1 - at)) ** 1.5)


def struck(path, first, length, speed, low, high):
    """The contact of a recording, and how it dies away."""
    piece = cut(path, (first, first + length * speed), speed, low, high, (0.0006, length * 0.4))
    return level(dies(piece, 0.012, length * 0.3))


def stone(number, length=0.3, speed=0.8, high=3000):
    """Heavy stone meets stone."""
    return drive(struck(STONE_ON_STONE, STONE_DROPS[number % 3], length, speed, 130, high), 1.8)


def breaks(number, length=0.25, speed=0.85, high=CONCRETE_RINGS_FROM):
    """Something hard cracks through."""
    return drive(struck(CONCRETE, CONCRETE_BREAKS[number % 3], length, speed, 180, high), 2.0)


def smash(length=0.6, speed=0.8, high=5000):
    return drive(struck(SMASH, 0.004, length, speed, 90, high), 1.8)


def pieces(name, seconds, speed=0.8, low=350, high=6000, start=0.0):
    """Small stones fall and roll out."""
    return drive(cut(OPEN_GAME_ART / f"bfh1_rock_{name}.ogg", (start, start + seconds * speed), speed, low, high, (0.001, seconds * 0.4)), 1.6)


def rubble(seconds, speed=0.8, high=5000):
    """A heap of stones comes down."""
    return drive(cut(DEBRIS, (RUBBLE_FALLS, RUBBLE_FALLS + seconds * speed), speed, 120, high, (0.002, seconds * 0.6)), 2.0)


def drags(number, seconds, speed=0.8, high=4500):
    """A slab is pulled along the ground."""
    first = SLAB_PULLS[number]
    return drive(cut(SLAB, (first, first + seconds * speed), speed, 160, high, (0.02, 0.05)), 2.4)


def rumble(seconds, speed=0.7, high=1500):
    """Boulders that roll, far down."""
    return drive(cut(BOULDERS, (BOULDERS_ROLL, BOULDERS_ROLL + seconds * speed), speed, 80, high, (0.01, 0.06)), 1.5)


def mass(number, seconds, at, high=1300, low=110):
    """Something heavy goes through the air: a torch swung past, without its fire."""
    return crest(lasting(TORCH, TORCH_SWINGS[number], seconds, low, high, (0.02, 0.05)), at)


def cloth(number, seconds=0.22, speed=0.85):
    """A fist closes on thick cloth."""
    first = FABRIC_GRABS[number]
    return drive(cut(FABRIC, (first, first + seconds * speed), speed, 220, 6500, (0.002, seconds * 0.5)), 2.2)


def rope(seconds, speed=0.8):
    """Rope and leather are pulled tight."""
    return drive(cut(ROPE, (ROPE_TIGHTENS, ROPE_TIGHTENS + seconds * speed), speed, 300, 5000, (0.02, 0.06)), 2.0)


# --- Strikes ----------------------------------------------------------------------------------------------------

def hand(number):
    """The stone hand meets a body: dull and heavy, with a bit of grit."""
    return close(mix((blow(number, 0.7, 0.84 - 0.03 * number), 1, 0), (stone(number, 0.16, 0.75, 1800), 0.55, 0),
                     (pieces("falling_08", 0.14, 0.8 + 0.08 * number), 0.14, 0.012)), 0.45, 0.3, 400 + number)


def guarded(number):
    """The stone hand is stopped: a dry knock, and what crumbles off it."""
    return close(mix((stone(number, 0.13, 0.95, 3000), 1, 0), (plank(number, 0.8, 0.1), 0.45, 0), (heavy(number, 0.9), 0.4, 0),
                     (pieces("falling_05", 0.16, 0.9 + 0.1 * number), 0.3, 0.01)), 0.35, 0.25, 410 + number)


def boot(number):
    """A heavy sole pushes them away: short, and cloth after it."""
    return close(mix((dies(band(blow(2 + number, 0.9, 0.80 - 0.04 * number, 1.7), 125, 3500), 0.028, 0.065), 1, 0),
                     (plank(number, 0.62, 0.13), 0.5, 0), (cloth(number, 0.16), 0.35, 0.01)), 0.45, 0.3, 420 + number)


def stomp(number):
    """The boot first, and then the floor answers: the crack that runs off, and crumbs."""
    return close(mix((dies(blow(1 + number, 1, 0.74, 2.6), 0.035, 0.07), 1, 0), (stone(number, 0.28, 0.7, 2200), 0.5, 0.004), (breaks(number, 0.3, 0.75), 0.75, 0.048),
                     (pieces(("breaking_02", "falling_09")[number], 0.42, 0.8), 0.32, 0.095)), 0.9, 0.45, 430 + number)


def charge(number):
    """A shoulder of stone with the whole man behind it, that grinds on after it has met them."""
    return close(mix((dies(blow(3 + number, 1, 0.76, 2.6), 0.04, 0.08), 1, 0), (stone(number, 0.24, 0.7, 2200), 0.85, 0.002), (drags(0, 0.18, 0.85, 2800), 0.45, 0.035),
                     (pieces("falling_01", 0.3, 0.85, start=0.215), 0.22, 0.05)), 0.6, 0.35, 440 + number)


def scrape(number):
    """The stone hand along the floor. It is loudest after 10 ticks, when it goes through them."""
    seconds = 0.38
    return close(mix((crest(drags(number + 1, seconds, 0.85), 10 * TICK / seconds), 1, 0), (crest(rumble(seconds, 0.9), 10 * TICK / seconds), 0.4, 0),
                     (pieces("falling_03", 0.32, 0.9, start=0.05), 0.2, 0.09)), 0.4, 0.25, 450 + number)


# --- Throws -----------------------------------------------------------------------------------------------------

def grab(number):
    """The bare hand closes on cloth, and the rope at his wrist goes tight."""
    return close(mix((cloth(number, 0.24, 0.8), 1, 0), (heavy(number, 1.0), 0.5, 0), (rope(0.22, 0.85), 0.35, 0.05)), 0.35, 0.25, 460 + number)


def heave():
    """From the grip he lifts them over his shoulder: rope and cloth under a growing load, then the swing. They lie after 23 ticks."""
    lands = OVER_THE_SHOULDER_LANDS * TICK
    return close(mix((grows(rope(10 * TICK, 0.75), 0.8), 0.7, 0), (cloth(3, 0.22, 0.75), 0.8, 2 * TICK), (cloth(1, 0.2, 0.8), 0.7, 11 * TICK),
                     (mass(2, lands - 6 * TICK, 0.55, 2000, 200), 0.8, 7 * TICK)), 0.35, 0.25, 470)


def slammed():
    """He drives them into the floor, and the floor gives."""
    return hall(mix((dies(blow(3, 1, 0.70, 2.8), 0.045, 0.09), 1, 0), (blow(0, 0.8, 0.82), 0.4, 0.024), (stone(1, 0.4, 0.65, 2000), 0.55, 0.004), (breaks(1, 0.22, 0.75), 0.4, 0.008),
                     (pieces("falling_09", 0.5, 0.8), 0.25, 0.06)), 1.0, 0.45, 480)


def thrown():
    """They come down behind him from shoulder height: back first, then the legs. Less stone, more body."""
    return hall(mix((blow(4, 0.9, 0.78, 2.4), 1, 0), (blow(2, 0.4, 0.92), 0.55, 0.095), (cloth(0, 0.2), 0.3, 0.01), (stone(2, 0.22, 0.7, 1600), 0.35, 0.004)),
                0.8, 0.4, 490)


# --- The armor --------------------------------------------------------------------------------------------------

def part(number):
    """A part of the armor cracks off, and its blocks fall. It must be heard through the hit that broke it."""
    crumbles = ("breaking_03", "falling_01", "breaking_02")[number]
    return close(mix((breaks(number, 0.16, 1.0), 1, 0), (pieces("breaking_01", 0.16, 1.0 - 0.08 * number, 1200, 8000), 1, 0),
                     (stone(number, 0.14, 1.0, 3500), 0.3, 0.002), (pieces(crumbles, 0.42, 0.9, 400, 7000), 0.6, 0.07),
                     (stone(number + 1, 0.12, 1.15, 2600), 0.3, 0.19), (stone(number + 2, 0.1, 1.3, 2600), 0.2, 0.29)), 0.6, 0.35, 500 + number)


def last_part():
    """The rest goes at once: two cracks, and then the heap."""
    return hall(mix((breaks(0, 0.3, 0.8), 1, 0), (pieces("breaking_01", 0.16, 0.85, 1200, 8000), 0.8, 0), (stone(0, 0.4, 0.7, 3000), 0.8, 0.002),
                    (dies(blow(3, 0.9, 0.76), 0.035, 0.07), 0.6, 0), (breaks(1, 0.24, 0.95), 0.6, 0.065), (rubble(0.75, 0.85), 0.5, 0.13),
                    (pieces("breaking_02", 0.5, 0.85, 400, 7000), 0.45, 0.16), (stone(1, 0.16, 1.0), 0.35, 0.29)), 1.0, 0.3, 510)


# --- Two Stones -------------------------------------------------------------------------------------------------

def blocks_rise():
    """He stamps, and two blocks break out of the floor, one a moment after the other. They stand after 10 ticks."""
    return close(mix((blow(2, 0.9, 0.78, 2.4), 0.9, 0), (breaks(0, 0.24, 0.8), 0.75, 0.015), (breaks(2, 0.22, 0.9), 0.6, 0.075), (drags(0, 0.24, 0.8), 0.5, 0.02),
                     (rumble(0.3, 0.8), 0.4, 0), (pieces("falling_03", 0.4, 0.85), 0.3, 0.12)), 0.7, 0.4, 520)


def punched(number):
    """Stone on stone, and the block is gone. Nobody is hit yet, so there is no body in it."""
    return close(mix((stone(number, 0.12, 0.9, 3200), 1, 0), (breaks(number + 1, 0.1, 1.0), 0.55, 0), (heavy(number, 0.85), 0.35, 0), (mass(number, 0.26, 0.2), 0.4, 0.035),
                     (pieces("falling_05", 0.2, 0.9), 0.2, 0.02)), 0.45, 0.3, 530 + number)


def flies():
    """A block passes, low and short. It is nearest after 7 ticks."""
    return close(mix((mass(4, 0.32, 7 * TICK / 0.32, 1500), 1, 0), (crest(rumble(0.3, 0.8, 900), 7 * TICK / 0.3), 0.45, 0)), 0.3, 0.2, 540)


def block_hits(number):
    """A block meets a body and goes to pieces on it."""
    return close(mix((dies(blow(number, 0.8, 0.82, 2.4), 0.03, 0.07), 0.65, 0), (stone(number, 0.2, 0.8, 2600), 0.7, 0), (breaks(number, 0.14, 0.95), 0.75, 0.004),
                     (pieces(("falling_01", "falling_09")[number], 0.32, 0.9, start=(0.215, 0)[number]), 0.5, 0.065)), 0.5, 0.35, 550 + number)


def bursts(number):
    """A block breaks on a guard or at the edge of the arena. No body in it."""
    return close(mix((breaks(1 - number, 0.22, 0.9, 6000), 1, 0), (stone(number, 0.2, 0.9, 3200), 0.7, 0),
                     (pieces(("breaking_02", "breaking_03")[number], 0.44, 0.85), 0.55, 0.03), (rubble(0.35, 1.0), 0.3, 0.02)), 0.6, 0.35, 560 + number)


# --- Boulder ----------------------------------------------------------------------------------------------------

def boulder_pull():
    """The floor cracks, and he drags at a rock that does not want to come. It breaks free after 16 ticks; then only its weight
    is left, and crumbs that fall from it, until he throws it after 32."""
    whole, free = BOULDER_THROWN * TICK, BOULDER_FREE * TICK
    strain = grows(mix((drags(2, free + 0.05, 0.75), 1, 0), (rumble(free + 0.05, 0.7), 0.8, 0)), 1.1)
    held = mix((grows(rope(whole - free, 0.75), 0.7), 0.6, 0), (grows(rumble(whole - free, 0.75), 0.7), 0.7, 0))
    return close(mix((breaks(0, 0.2, 0.72), 0.3, 0), (strain, 0.9, 0), (breaks(1, 0.2, 0.75), 0.9, free), (stone(1, 0.2, 0.7, 2200), 0.5, free),
                     (held, 0.75, free), (pieces("falling_03", 0.34, 0.85), 0.4, free + 0.03)), 0.4, 0.3, 570)


def boulder_throw():
    """It leaves his hands: cloth, and a great mass in the air."""
    return close(mix((mass(4, 0.42, 0.3, 2200, TORCH_HUMS_UNTIL), 0.8, 0), (cloth(2, 0.2, 0.75), 0.6, 0), (rumble(0.4, 0.9, 1400), 0.45, 0.02), (pieces("falling_08", 0.3, 0.8), 0.14, 0.06)),
                 0.5, 0.3, 580)


def boulder_hit():
    """A rock as big as a barrel. It breaks a moment after it has met them."""
    meets = dies(mix((blow(3, 1, 0.68, 2.8), 1, 0), (stone(0, 0.5, 0.62, 2600), 0.8, 0), (breaks(1, 0.12, 0.8), 0.5, 0), (smash(0.5, 0.8), 0.32, 0.004)), 0.045, 0.09)
    return hall(mix((meets, 1, 0), (rubble(0.7, 0.75), 0.4, 0.13)), 1.0, 0.3, 590)


# --- The Last Arch ----------------------------------------------------------------------------------------------

def arch_block(number):
    """A block of the arch comes up under them. Each is heavier than the last. The room stays small: silence follows the last."""
    speed = 0.94 - 0.07 * number
    return hall(mix((dies(blow(number, 0.3 + 0.2 * number, speed), 0.03, 0.055 + 0.01 * number), 1, 0), (stone(number, 0.14 + 0.03 * number, speed * 0.9, 2600), 0.6 + 0.08 * number, 0),
                    (breaks(number, 0.14 + 0.03 * number, speed), 0.4, 0.003), (drags(number % 3, 0.2, speed), 0.3, 0.02),
                    (pieces(("falling_08", "falling_05", "falling_09", "falling_01")[number], 0.24, speed), 0.2, 0.05)), 0.45, 0.3, 600 + number)


def dust():
    """Grains fall in the second of silence, fewer and fewer. Nothing else."""
    seconds = 52 * TICK
    grains = cut(ROCK_SLIDE, (13.2, 13.2 + seconds), 1.0, 1100, 7000, (0.05, 0.4))
    return close(mix((dies(grains, 0.1, 0.35), 1, 0), (pieces("falling_05", 0.24, 0.9, 1200, 7000), 0.25, 0.2)), 0.5, 0.35, 610)


def keystone_falls():
    """A mass comes down from above, for 14 ticks. It stops dead: the blow takes over."""
    seconds = 14 * TICK
    way = int(seconds * RATE)
    return grows(drive(mix((lasting(TORCH, TORCH_SWINGS[0], seconds * 2, TORCH_HUMS_UNTIL, 2600, (0.02, 0.05))[:way], 1, 0), (rumble(seconds, 0.9, 1800), 0.9, 0)), 2.0), 1.7)


def keystone():
    """The biggest blow he has: it closes the arch, and them in it."""
    burst = hall(mix((blow(3, 1, 0.64, 2.8), 1, 0), (blow(0, 1, 0.76, 2.6), 0.55, 0.028), (stone(0, 0.6, 0.55, 2600), 0.9, 0), (smash(0.6, 0.7), 0.8, 0.003),
                     (breaks(1, 0.3, 0.7), 0.5, 0.006), (deep(3, 0.6), 0.5, 0.004)), 1.6, 0.42, 620)
    return dies(burst.T, 0.055, 0.15).T


def arch_falls():
    """The arch comes down with it: a wall of blocks, the last ones one by one."""
    falls = hall(mix((drive(cut(WALL, (WALL_BREAKS, WALL_BREAKS + 0.9), 0.85, 130, 5000, (0.02, 0.7)), 2.0), 1, 0), (rubble(0.95, 0.75), 0.8, 0.03),
                    (stone(1, 0.24, 0.75, 2400), 0.7, 0.14), (stone(2, 0.22, 0.85, 2400), 0.6, 0.31), (stone(0, 0.2, 0.95, 2600), 0.45, 0.52),
                    (pieces("falling_03", 0.6, 0.8), 0.35, 0.45)), 0.6, 0.4, 630)
    return dies(falls.T, 0.48, 0.16).T


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    **{f"bako-hand-{i + 1}": (hand, (i,), -9.5) for i in range(3)},
    **{f"bako-guard-{i + 1}": (guarded, (i,), -12.5) for i in range(2)},
    **{f"bako-boot-{i + 1}": (boot, (i,), -8.4) for i in range(2)},
    **{f"bako-stomp-{i + 1}": (stomp, (i,), -8.4) for i in range(2)},
    **{f"bako-charge-{i + 1}": (charge, (i,), -8.4) for i in range(2)},
    **{f"bako-scrape-{i + 1}": (scrape, (i,), -13.0) for i in range(2)},
    **{f"bako-grab-{i + 1}": (grab, (i,), -12.5) for i in range(2)},
    "bako-heave": (heave, (), -13.5),
    "bako-slam": (slammed, (), -7.5),
    "bako-thrown": (thrown, (), -8.4),
    **{f"bako-part-{i + 1}": (part, (i,), -9.0) for i in range(3)},
    "bako-last-part": (last_part, (), -7.5),
    "bako-blocks-rise": (blocks_rise, (), -10.0),
    **{f"bako-punched-{i + 1}": (punched, (i,), -10.0) for i in range(2)},
    "bako-block-flies": (flies, (), -16.0),
    **{f"bako-block-hit-{i + 1}": (block_hits, (i,), -9.0) for i in range(2)},
    **{f"bako-burst-{i + 1}": (bursts, (i,), -10.5) for i in range(2)},
    "bako-boulder-pull": (boulder_pull, (), -11.5),
    "bako-boulder-throw": (boulder_throw, (), -12.5),
    "bako-boulder-hit": (boulder_hit, (), -7.8),
    **{f"bako-arch-{i + 1}": (arch_block, (i,), -15.5 + 1.8 * i) for i in range(4)},
    "bako-dust": (dust, (), -30.0),
    "bako-keystone-falls": (keystone_falls, (), -12.5),
    "bako-keystone": (keystone, (), -5.8),
    "bako-arch-falls": (arch_falls, (), -10.0),
}


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        write(folder / f"{name}.wav", fit(sound if sound.ndim == 2 else np.stack([sound, sound], 1), loudness))


if __name__ == "__main__":
    main()
