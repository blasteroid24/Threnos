#!/usr/bin/env python3
"""Makes the sound of the night market train from pure math: wheels over rail joints, night wind and sizzling food.

Usage: python3 tools/make_train.py [output folder]
It goes round without a seam: everything that changes slowly is back where it began, and the end of every noise is
blended into its start. The same code always gives the same file.
"""
import math
import random
import struct
import sys
import wave
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from make_sounds import OUT, RATE, TAU, band, count, noise

LOOP = 28.0
FRAMES = count(LOOP)
BLEND = 0.8
PEAK = 0.6
# Match the sea by integrated loudness. Peak normalization alone lets a single spit change the whole mix.
TARGET_RMS = 0.095

# Metres along the track. The two bogies hear the same joint at different times.
JOINTS = 16
RAIL_LENGTH = 25.0
WHEELBASE = 2.5
BOGIE_SPACING = 11.2
AXLES = (0.0, WHEELBASE, BOGIE_SPACING, BOGIE_SPACING + WHEELBASE)
AXLE_LOADS = (1.0, 0.87, 0.93, 0.82)
ATTACK = (0.050, 0.065)
DECAY = (0.075, 0.100)
TAIL = 0.44

# Relative RMS levels, before the master gain. Leave the middle of the stereo field open for the fight.
RUMBLE = 0.52
ROLL = 0.30
RAIL_SWELL = 0.285
KNOCK = 0.19
WIND = 0.58
SIZZLE = 0.18

# Position, clusters per second and upper filter corner in Hz. The stalls cook independently.
PANS = ((-0.65, 16, 4400), (0.70, 19, 5100))


def balance(sound, level):
    """Use energy so a single random peak cannot set the balance between layers."""
    scale = level / math.sqrt(sum(value * value for value in sound) / len(sound))
    return [value * scale for value in sound]


def drift(seed, changes):
    """Ease between irregular strengths, including across the join."""
    dice = random.Random(seed)
    points = [dice.uniform(-1, 1) for _ in range(changes)]

    def strength(seconds):
        """Round the turns so a change in direction never makes a sharp edge."""
        position = (seconds % LOOP) * changes / LOOP
        index = int(position)
        weight = 0.5 - 0.5 * math.cos(math.pi * (position - index))
        return points[index - 1] * (1 - weight) + points[index % changes] * weight

    return strength


def texture(seed, low, high, passes=2):
    """Crossfade independent noise tails at equal power so there is no dip on the loop boundary."""
    sound = noise(LOOP + BLEND, seed)
    for _ in range(passes):
        sound = band(sound, low, high)
    blend = count(BLEND)
    for index in range(blend):
        angle = TAU * index / (4 * blend)
        sound[index] = sound[index] * math.sin(angle) + sound[FRAMES + index] * math.cos(angle)
    return sound[:FRAMES]


def crossing(distance):
    """Vary travel time per metre smoothly, keeping axle delays tied to the same speed as the joints."""
    fraction = distance / (JOINTS * RAIL_LENGTH)
    angle = TAU * fraction
    return LOOP * (fraction + (0.042 * math.sin(angle) + 0.009 * math.sin(2 * angle + 1.2)) / TAU)


def contacts():
    """A worn joint affects both bogies, while the load on each axle varies slightly."""
    dice = random.Random(71)
    for joint in range(JOINTS):
        strength = dice.uniform(0.76, 1.08)
        for axle, offset in enumerate(AXLES):
            start = crossing(joint * RAIL_LENGTH + offset)
            yield count(start), strength * AXLE_LOADS[axle] * dice.uniform(0.91, 1.09), axle


def wheel_pressure(ear):
    """The deck spreads each contact over time, so even the nearest pair has no hard leading edge."""
    dice = random.Random(72)
    pressure = [0.0] * FRAMES
    for start, strength, axle in contacts():
        attack = dice.uniform(*ATTACK)
        decay = dice.uniform(*DECAY)
        lean = 1 + (0.10 if axle < 2 else -0.10) * ear
        for index in range(count(TAIL)):
            time = index / RATE
            rise = math.sin(0.25 * TAU * min(1.0, time / attack)) ** 2
            tail = math.exp(-max(0.0, time - attack) / decay) * min(1.0, (TAIL - time) / 0.04)
            pressure[(start + index) % FRAMES] += strength * lean * rise * tail
    return pressure


def wheels(ear):
    """Keep knocks deep in the deck. On phones the swell in the continuous rail sound carries the rhythm."""
    pressure = wheel_pressure(ear)
    floor = texture(73, 22, 55, 5)
    surface = drift(75, 33)
    rail = texture(74, lambda time: 490 + 80 * surface(time), lambda time: 730 + 110 * surface(time), 4)
    for index, weight in enumerate(pressure):
        floor[index] *= weight
        rail[index] *= 0.27 + weight
    knocks = balance(floor, KNOCK)
    friction = balance(rail, RAIL_SWELL)
    return [low + middle for low, middle in zip(knocks, friction)]


def rolling(ear):
    """Keep wheel and rail roughness moving between joints, even on a small speaker."""
    deep = texture(100 + ear, 58, 205)
    track = texture(110 + ear, 485, 1270)
    grade = drift(120, 8)
    grain = drift(130 + ear, 43)
    for index in range(FRAMES):
        time = index / RATE
        slope = grade(time)
        deep[index] *= 1 + 0.29 * slope
        track[index] *= 1 + 0.35 * slope + 0.21 * grain(time)
    return balance(deep, RUMBLE), balance(track, ROLL)


def wind(ear):
    """Broad gusts reach both sides together, with finer eddies at the edges of the stalls."""
    breeze = drift(218, 12)
    ripple = drift(220 + ear, 25)

    def gust(time):
        """Link the opening of the wind filter to the strength of each gust."""
        return 0.76 * breeze(time) + 0.24 * ripple(time)

    air = texture(230 + ear, lambda time: 175 + 55 * gust(time), lambda time: 760 + 250 * gust(time))
    for index in range(FRAMES):
        air[index] *= 1 + 0.63 * gust(index / RATE)
    return balance(air, WIND)


def bubbles(seed, rate):
    """Let steam escape in clusters, with a few large bubbles among many small ones."""
    dice = random.Random(seed)
    envelope = [0.0] * FRAMES
    for _ in range(int(LOOP * rate)):
        start = dice.uniform(0, LOOP)
        size = dice.uniform(0.4, 1.0)
        for _ in range(dice.randint(1, 5)):
            first = count(start + dice.expovariate(65))
            strength = size * (0.25 + 0.75 * dice.random() ** 1.6)
            life = dice.uniform(0.002, 0.008)
            for index in range(count(6 * life)):
                time = index / RATE
                shape = min(1.0, time / 0.0009) * math.exp(-time / life)
                envelope[(first + index) % FRAMES] += strength * shape
    return envelope


def pan(ear, number, place, rate, brightness):
    """Give each pan its own simmer and let the same tiny bursts reach the farther ear slightly later."""
    seed = 300 + 10 * number
    heat = drift(seed, 14 + number * 3)
    spits = bubbles(seed + 1, rate)
    oil = texture(seed + 2, 2100, brightness, 3)
    # Overlapping bubbles should thicken the hiss without a single spit giving away the loop.
    for index, amount in enumerate(spits):
        oil[index] *= (1 + 0.26 * heat(index / RATE)) * (0.22 + 0.83 * math.tanh(2.8 * amount))
    if place * ear < 0:
        delay = count(0.00045 * abs(place))
        oil = oil[-delay:] + oil[:-delay]
    return balance(oil, SIZZLE * (1 + ear * place * 0.65))


def side(ear):
    """Render left and right independently so diffuse sounds can spread around the shared wheels."""
    deep, track = rolling(ear)
    air = wind(ear)
    joints = wheels(ear)
    pans = [pan(ear, number, *settings) for number, settings in enumerate(PANS)]
    return [sum(samples) for samples in zip(deep, track, air, joints, *pans)]


def main():
    """Apply one stereo gain to preserve the pan positions and keep peaks within the game's limit."""
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    folder.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(max_workers=2) as pool:
        sides = list(pool.map(side, (-1, 1)))
    peak = max(abs(value) for channel in sides for value in channel)
    rms = math.sqrt(sum(value * value for channel in sides for value in channel) / (2 * FRAMES))
    scale = 32767 * min(PEAK / peak, TARGET_RMS / rms)
    path = folder / "night-market-train.wav"
    with wave.open(str(path), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(b"".join(struct.pack("<hh", int(left * scale), int(right * scale))
                                 for left, right in zip(*sides)))
    print(f"{path.stem}: {LOOP:.2f} s")


if __name__ == "__main__":
    main()
