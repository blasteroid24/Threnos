#!/usr/bin/env python3
"""Makes the sounds of Tamsin's lantern, its chain and her fire from recordings.

Usage: python3 tools/make_tamsin.py [output folder]        (needs ffmpeg and numpy)
A torch swung through the air, chains whipped and pulled tight, glass, one fireball, and the blows of tools/make_blows.py.
Nothing has a note. The recordings are not changed. The same code always gives the same files.
"""
import sys
from functools import lru_cache
from pathlib import Path

import numpy as np

from make_blows import OUT, RATE, ROOT, air, band, blow, close, crack, drive, fit, hall, level, mix, read, write

FREESOUND = ROOT / "ThirdParty/Freesound"
OPEN_GAME_ART = ROOT / "ThirdParty/OpenGameArt"
CHAIN = FREESOUND / "733608__c_sander__chains-whip-and-tighten.mp3"
HEAVY_CHAIN = FREESOUND / "734608__vrymaa__chains-heavy.mp3"
TORCH = FREESOUND / "483316__craigsmith__fire-torch.mp3"
FIREBALL = OPEN_GAME_ART / "105016__julien-matthey__jm-fx-fireball-01.wav"

# Above this the heavy chain rings like a bell.
CHAIN_RINGS_FROM = 2400
TICK = 1 / 60

# Where in the recordings, in seconds. Of the torch only swings during which nobody speaks.
TORCH_SWINGS = ((16.68, 17.14), (17.36, 17.82), (17.98, 18.46), (19.16, 19.62), (19.80, 20.18))
RATTLES = ((13.76, 14.09), (16.84, 17.17), (14.24, 14.57))
CHAIN_SNAPS = ((7.135, 7.34), (4.235, 4.34))
CHAIN_COMES_IN = ((4.275, 4.66), (13.965, 14.36))


# --- Layers -----------------------------------------------------------------------------------------------------

@lru_cache(None)
def whole(path):
    return read(path, 1.0, 1e-9)


def cut(path, stretch, speed=1.0, low=None, high=None, ramps=(0.004, 0.03)):
    """A piece of a recording. Playing it slower also lowers it."""
    piece = whole(path)[int(stretch[0] * RATE):int(stretch[1] * RATE)]
    piece = band(np.interp(np.arange(0, len(piece) - 1, speed), np.arange(len(piece)), piece), low, high)
    rise, fall = (int(ramp * RATE) for ramp in ramps)
    piece[:rise] *= np.linspace(0, 1, rise)
    piece[-fall:] *= np.linspace(1, 0, fall)
    return level(piece)


def lasting(path, stretch, seconds, low=None, high=None, ramps=(0.004, 0.03)):
    """The same, as slow or fast as it takes to last this long."""
    return cut(path, stretch, (stretch[1] - stretch[0]) / seconds, low, high, ramps)


def torch(number, seconds, high=9000):
    """Fire torn along by a swing. It is loudest at about two fifths of its length."""
    return drive(lasting(TORCH, TORCH_SWINGS[number], seconds, 130, high, (0.02, 0.06)), 1.8)


def rattle(number, seconds, speed=0.85):
    first = RATTLES[number][0]
    return drive(cut(CHAIN, (first, first + seconds * speed), speed, 900, 10000, (0.01, 0.06)), 1.8)


def snap(number, speed=0.8):
    """A slack chain is pulled tight. The snap comes 0.13 s after the start."""
    return drive(cut(CHAIN, CHAIN_SNAPS[0], speed, 180, 8000), 2.4) if number == 0 else np.concatenate(
        [np.zeros(int(0.095 * RATE)), drive(cut(CHAIN, CHAIN_SNAPS[1], speed, 180, 8000), 2.4)])


def chain_falls(speed=0.85, length=0.32):
    """The weight of a whole chain, without its ring."""
    return drive(cut(HEAVY_CHAIN, (16.345, 16.345 + length * speed), speed, 140, CHAIN_RINGS_FROM, (0.001, min(0.12, length * 0.7))), 1.8)


def glass(number, speed=0.8, length=0.11):
    name = ("hit_01", "hit_02", "breaking_01")[number]
    path = OPEN_GAME_ART / f"bfh1_glass_{name}.ogg"
    return cut(path, (0, length * speed), speed, 900, 7500, (0.0005, length * 0.6))


def fire(speed, start, end, high=8000, ramps=(0.03, 0.25)):
    """The fireball: it swells until 0.5 s and has gone out after 1.3 s."""
    return drive(cut(FIREBALL, (start, end), speed, 90, high, ramps), 1.6)


def puff(number, seconds=0.2):
    """A flame flares up on whatever was hit."""
    first = TORCH_SWINGS[number][0] + 0.09
    return drive(cut(TORCH, (first, first + seconds), 1.0, 180, 8000, (0.004, seconds * 0.8)), 2.0)


def meets(number):
    """The lantern meets a body: iron, glass, and a little weight."""
    return mix((chain_falls(1.0 + 0.08 * number, 0.16), 0.75, 0), (glass(number % 2, 0.78 + 0.06 * number), 0.42, 0),
               (crack(0.95), 0.5, 0), (puff(number), 0.45, 0.01))


# --- The chain --------------------------------------------------------------------------------------------------

def cast(number):
    """It leaves the hand, and the chain runs out after it. It arrives after 7 ticks."""
    return close(mix((torch(number, 0.30), 0.7, 0), (rattle(number, 0.26), 1, 0.01)), 0.4, 0.25, 20 + number)


def pull(number):
    """It hits, holds for the 8 ticks of the freeze, and then the chain drags them in."""
    freeze = 8 * TICK
    return close(mix((meets(number), 1, 0), (snap(number), 1, freeze - 0.13 + 0.02), (rattle(number + 1, 0.26), 0.5, freeze + 0.04)),
                 0.5, 0.3, 30 + number)


def hit(number):
    return close(meets(number), 0.4, 0.3, 40 + number)


def comes_home(number):
    """Links run through the hand for 20 ticks, and it is caught."""
    way = 20 * TICK
    return close(mix((lasting(CHAIN, CHAIN_COMES_IN[number], way + 0.06, 900, 9000, (0.02, 0.05)), 1, 0),
                     (torch(3 + number, way, 3500), 0.18, 0), (glass(number, 0.9, 0.08), 0.32, way), (chain_falls(1.2, 0.12), 0.5, way)),
                 0.35, 0.25, 50 + number)


def lash():
    """Low and all around her: 9 ticks to the front, and on."""
    return close(mix((torch(2, 0.40, 5000), 0.75, 0), (rattle(2, 0.34, 0.75), 0.9, 0.02)), 0.4, 0.25, 60)


# --- Fire -------------------------------------------------------------------------------------------------------

def flare():
    """She blows: it is there within 6 ticks, and roars as long as the stream."""
    return close(mix((puff(0, 0.14), 0.5, 0), (fire(1.0, 0.30, 1.12), 1, 0), (torch(0, 0.75), 0.45, 0.04)), 0.7, 0.35, 70)


def burn(number):
    """One lick of the stream meets a body."""
    return close(mix((puff(number, 0.17), 1, 0), (crack(0.8 + 0.07 * number), 0.55, 0), (air(0.14, 71 + number, 1500, 7000, 26), 0.25, 0.005)),
                 0.3, 0.2, 72 + number)


def haul():
    """It hits, the chain winds around them during the 14 ticks of the freeze, and she heaves them over."""
    freeze = 14 * TICK
    return close(mix((meets(0), 1, 0), (rattle(0, 0.24, 1.0), 0.7, 0.03), (snap(0, 0.72), 1, freeze - 0.14),
                     (torch(2, 0.46), 0.95, freeze), (rattle(1, 0.34, 0.75), 0.35, freeze + 0.03)), 0.6, 0.35, 80)


def slam():
    """They come down in a ring of flames, and the chain on top of them."""
    return hall(mix((blow(3, 1, 0.74, 2.6), 1, 0), (chain_falls(0.75, 0.42), 0.65, 0.02), (fire(1.25, 0.42, 1.25, 6000, (0.05, 0.4)), 0.5, 0.03)),
                1.1, 0.5, 81)


# --- Every Lamp Home --------------------------------------------------------------------------------------------

def swing(number):
    """Before each strike. It is loudest after 10 ticks, when it goes through them."""
    return close(mix((torch(number, 0.42), 1, 0), (rattle(number % 3, 0.28, 0.8), 0.7, 0.03)), 0.5, 0.3, 90 + number)


def strike(number):
    """Each is heavier than the last, and leaves a flame after 4 ticks."""
    return hall(mix((blow(number, 0.3 + 0.2 * number, 0.98 - 0.06 * number), 1, 0), (meets(number % 3), 0.45, 0),
                    (puff(number, 0.26), 0.28 + 0.04 * number, 4 * TICK)), 0.8, 0.45, 100 + number)


def wind():
    """Twice around them, and tight. The snap comes after 23 ticks."""
    tight = 23 * TICK
    around = mix((rattle(0, 0.2, 0.95), 0.8, 0), (rattle(1, 0.22, 0.85), 1.1, 0.17))
    return hall(mix((around, 1, 0), (torch(4, 0.36, 4000), 0.25, 0), (snap(0, 0.7), 1.2, tight - 0.143), (chain_falls(0.8, 0.25), 0.6, tight)),
                0.8, 0.4, 110)


def rush():
    """The flames are sucked in for 9 ticks."""
    seconds = 9 * TICK
    drawn = fire(1.0, 0.45, 0.45 + seconds * 1.4, 7000, (0.001, 0.05))[::-1][-int(seconds * RATE):]
    return level(drawn * np.linspace(0.05, 1, len(drawn)) ** 1.8)


def every_lamp():
    """All the flames at once: three blows that are one, glass, and fire that rolls away. After 0.6 s the body falls to the
    floor, and by then this must have made room for it."""
    burst = hall(mix((blow(3, 1, 0.68, 2.8), 1, 0), (blow(0, 0.8, 0.79), 0.5, 0.03), (glass(2, 0.7, 0.4), 0.35, 0.005),
                     (fire(0.8, 0.42, 1.6, 7000, (0.08, 0.9)), 0.6, 0.04), (chain_falls(0.7, 0.5), 0.35, 0.07)), 1.9, 0.7, 120)
    time = np.arange(len(burst)) / RATE
    return burst * np.exp(-3.5 * np.maximum(0, time - 0.2))[:, None]


# Name: how it is made, and how loud its loudest 50 ms are on a phone at full volume (LUFS).
SOUNDS = {
    **{f"tamsin-cast-{i + 1}": (cast, (i,), -13.0) for i in range(2)},
    **{f"tamsin-pull-{i + 1}": (pull, (i,), -9.5) for i in range(2)},
    **{f"tamsin-hit-{i + 1}": (hit, (i,), -10.5) for i in range(2)},
    **{f"tamsin-home-{i + 1}": (comes_home, (i,), -15.0) for i in range(2)},
    "tamsin-lash": (lash, (), -13.0),
    "tamsin-flare": (flare, (), -10.0),
    **{f"tamsin-burn-{i + 1}": (burn, (i,), -10.5) for i in range(3)},
    "tamsin-haul": (haul, (), -9.5),
    "tamsin-slam": (slam, (), -8.4),
    **{f"tamsin-swing-{i + 1}": (swing, (i,), -12.5) for i in range(4)},
    **{f"tamsin-strike-{i + 1}": (strike, (i,), -15.5 + 1.8 * i) for i in range(4)},
    "tamsin-wind": (wind, (), -11.0),
    "tamsin-rush": (rush, (), -12.0),
    "tamsin-every-lamp": (every_lamp, (), -6.0),
}


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    for name, (make, details, loudness) in SOUNDS.items():
        sound = make(*details)
        write(folder / f"{name}.wav", fit(sound if sound.ndim == 2 else np.stack([sound, sound], 1), loudness))


if __name__ == "__main__":
    main()
