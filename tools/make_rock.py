#!/usr/bin/env python3
"""Computes the pictures of Bako's rock: wet granite like the stone he wears, with barnacles and cracks (light in alpha), its bumps, and
the cracks a blow leaves in the floor. Everything is math with a fixed seed, no outside pictures.
Needs numpy and Pillow. Usage: tools/make_rock.py [output folder]"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

SIZE = 1024
FLOOR = 512
rng = np.random.default_rng(140)
out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent.parent / "Assets/Threnos/Textures"


def noise(low, high, power=1.0, size=SIZE):
    """Random bumps between two sizes (waves across the picture). They repeat without a seam. About -1 to 1."""
    f = np.fft.fftfreq(size) * size
    r = np.hypot(*np.meshgrid(f, f))
    band = np.where((r >= low) & (r <= high), 1 / np.maximum(r, 1) ** power, 0)
    n = np.fft.ifft2(np.fft.fft2(rng.standard_normal((size, size))) * band).real
    return n / (n.std() * 2.2)


def step(a, b, x):
    t = np.clip((x - a) / (b - a if np.ndim(b - a) == 0 else np.where(b == a, 1e-6, b - a)), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (np.asarray(b) - a) * t[..., None]


def cell_edges(count, warp):
    """Distance to the border between two random cells, in pixels, and a random number for each border."""
    points = rng.random((count, 2)) * SIZE
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(float)
    x, y = x + warp * noise(3, 90, 2), y + warp * noise(3, 90, 2)
    near = np.full((2, SIZE, SIZE), 1e9)
    who = np.zeros((2, SIZE, SIZE), int)
    for i, (px, py) in enumerate(points):
        dx = (x - px + SIZE / 2) % SIZE - SIZE / 2
        dy = (y - py + SIZE / 2) % SIZE - SIZE / 2
        d = np.hypot(dx, dy)
        first, second = d < near[0], (d >= near[0]) & (d < near[1])
        near[1], who[1] = np.where(first, near[0], near[1]), np.where(first, who[0], who[1])
        near[0], who[0] = np.where(first, d, near[0]), np.where(first, i, who[0])
        near[1], who[1] = np.where(second, d, near[1]), np.where(second, i, who[1])
    pair = np.sort(who, axis=0)
    dice = rng.random((count, count))
    apart = (points[pair[0]] - points[pair[1]] + SIZE / 2) % SIZE - SIZE / 2
    return (near[1] ** 2 - near[0] ** 2) / (2 * np.maximum(np.hypot(apart[..., 0], apart[..., 1]), 1)), dice[pair[0], pair[1]]


def rock():
    big, middle, fine, grain = noise(1, 6, 1), noise(5, 40, 1), noise(30, 200, .6), noise(150, 500, 0)
    height = .5 * big + .55 * middle + .22 * fine + .1 * grain
    color = mix(np.ones((SIZE, SIZE, 3)) * (.345, .34, .31), (.53, .52, .475), step(-.9, .9, middle * .7 + big * .5))
    color = mix(color, (.27, .27, .24), step(.35, 1.2, noise(8, 80, .8)) * .7)
    color *= (1 + .2 * fine + .16 * grain)[..., None]
    speck = noise(180, 420, 0)
    color = mix(color, (.70, .685, .63), step(.8, 1.2, speck) * .55)
    color = mix(color, (.16, .16, .15), step(.8, 1.2, -speck) * .6)

    # Marks of the chisel, only in patches.
    y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE * 2 * np.pi
    marks = np.sin(38 * x + 22 * y + 2.2 * noise(2, 10)) * step(.1, .6, noise(2, 5))
    height -= .16 * step(.1, 1, marks)
    color *= (1 - .14 * step(.1, 1, marks))[..., None]

    # Few cracks with light in them, wide in the middle of their way, and many thin dark ones.
    edge, dice = cell_edges(24, 30)
    wide = step(-.5, .9, noise(2, 9)) * (dice > .42)
    gap = 2.2 + 6.5 * wide
    crack = step(1.25, .7, edge / gap) * (wide > .04)
    glow = step(1, .25, edge / gap) * step(.1, .5, wide)
    around = np.exp(-edge / 26) * step(.1, .6, wide)
    thin_edge, thin_dice = cell_edges(46, 20)
    thin = step(2.6, .8, thin_edge) * (thin_dice > .7) * .7
    height -= 1.5 * np.maximum(crack, step(2.4, 1, edge / gap) * .4 * (wide > .04)) + .6 * thin
    color *= (1 - .8 * crack)[..., None] * (1 - .55 * thin)[..., None] * (1 - .3 * around)[..., None]

    # Darker where water stays: in the hollows and beside the cracks. No green here, green is only the light.
    wet = step(.2, 1.1, noise(2, 12, .8) + .5 * around - .35 * middle + .2 * fine) * (1 - crack)
    color = mix(color, color * (.60, .62, .64), wet * .8)

    # Barnacles: little rings with a dark mouth, in groups.
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(float)
    for _ in range(6):
        cx, cy = rng.random(2) * SIZE
        for _ in range(rng.integers(5, 12)):
            px, py = np.array([cx, cy]) + rng.normal(0, 26, 2)
            size = rng.uniform(6, 13)
            r = np.hypot((x - px + SIZE / 2) % SIZE - SIZE / 2, (y - py + SIZE / 2) % SIZE - SIZE / 2) / size
            body, mouth = step(1.05, .85, r), step(.46, .3, r)
            color = mix(color, (.60, .58, .51), body * .85)
            color *= (1 - .7 * mouth)[..., None] * (1 - .4 * step(1.5, 1.05, r) * (1 - body))[..., None]
            height = np.where(body > 0, np.maximum(height, height * .3 + 1.3 * step(1.05, .45, r)) - 1.4 * mouth, height)
            glow *= 1 - body

    save(np.dstack([color, glow]), "Rock.png")
    save(bumps(height, 5.0), "RockBumps.png")


def bumps(height, strength):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength / 2
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength / 2
    n = np.dstack([-dx, dy, np.ones_like(dx)])
    return n / np.linalg.norm(n, axis=2, keepdims=True) / 2 + .5


def floor():
    """Four pictures of cracks around a blow, side by side in a square. Red: how open. Green: light and its glow. Blue: how far
    along from the middle, so they can run outward."""
    whole = np.zeros((FLOOR * 2, FLOOR * 2, 3))
    y, x = np.mgrid[0:FLOOR, 0:FLOOR].astype(float)
    for tile in range(4):
        dark, light, halo = np.zeros((FLOOR, FLOOR)), np.zeros((FLOOR, FLOOR)), np.zeros((FLOOR, FLOOR))
        half = FLOOR / 2

        def line(a, b, wide_a, wide_b):
            ab = b - a
            t = np.clip(((x - a[0]) * ab[0] + (y - a[1]) * ab[1]) / (ab @ ab), 0, 1)
            d = np.hypot(x - a[0] - t * ab[0], y - a[1] - t * ab[1])
            w = wide_a + (wide_b - wide_a) * t
            np.maximum(dark, step(w + 1.4, w - .6, d), out=dark)
            np.maximum(light, step(w * .75, w * .2, d) * np.clip(w / 3, 0, 1), out=light)
            np.maximum(halo, np.exp(-d / (3 + w * 2.6)) * np.clip(w / 5, 0, 1) * .6, out=halo)

        def run(at, angle, length, wide, depth):
            way = [at]
            pieces = max(3, int(length / 17))
            for i in range(pieces):
                left = 1 - i / pieces
                to = at + np.array([np.cos(angle), np.sin(angle)]) * length / pieces * rng.uniform(.7, 1.3)
                line(at, to, wide * left ** .8, wide * max(left - 1 / pieces, 0) ** .8)
                at = to
                way.append(at)
                angle += rng.normal(0, .34)
                if depth and rng.random() < .3:
                    side = rng.choice([-1, 1])
                    run(at, angle + side * rng.uniform(.6, 1.2), length * left * .5, wide * left * .6, depth - 1)
            return way

        arms = rng.integers(7, 10)
        start = rng.random() * 7
        ways = []
        for i in range(arms):
            angle = start + (i + rng.uniform(-.3, .3)) * 2 * np.pi / arms
            at = np.array([half, half]) + np.array([np.cos(angle), np.sin(angle)]) * 6
            ways.append(run(at, angle, half * rng.uniform(.55, .9), rng.uniform(5, 9), 2))

        # The floor between two of them breaks into slabs.
        for i, way in enumerate(ways):
            other = ways[(i + 1) % arms]
            for ring in (2, 4, 6):
                if rng.random() < .3 or ring >= min(len(way), len(other)) or np.hypot(*(way[ring] - other[ring])) > half * .6:
                    continue
                bend = (way[ring] + other[ring]) / 2 + rng.normal(0, 9, 2)
                line(way[ring], bend, 3.4 - ring * .3, 2.6 - ring * .2)
                line(bend, other[ring], 2.6 - ring * .2, 3.2 - ring * .3)

        far = np.hypot(x - half, y - half) / half
        fade = step(1, .86, far)
        picture = np.dstack([dark * fade, np.maximum(light, halo) * fade, np.clip(far, 0, 1)])
        whole[tile // 2 * FLOOR:(tile // 2 + 1) * FLOOR, tile % 2 * FLOOR:(tile % 2 + 1) * FLOOR] = picture
    save(whole, "FloorCracks.png")


def save(picture, name):
    Image.fromarray((np.clip(picture, 0, 1) * 255 + .5).astype(np.uint8)).save(out / name)


rock()
floor()
