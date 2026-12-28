"""Makes the second colors of a fighter, for when two of the same meet, from their normal ones. No new model, and the same metal and folds.

Usage: /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/recolor_fighters.py [-- OUT_FOLDER [NAME ...]]
Reads Models/<Name>/<Name>_Color.png and writes Models/<Name>/<Name>_Color2.png, or into OUT_FOLDER. Run it after every new bake.
What was dark becomes light and the other way round, so the two differ in brightness, not only in color. Skin and faces stay.
Marrow is not here: the second colors of that one come from recolor_opponent.py.
"""
import sys
from pathlib import Path

import bpy
import numpy as np

MODELS = Path(__file__).resolve().parent.parent / "Assets/Threnos/Models"


def ramp(x, low, high):
    """0 below low, 1 above high, straight in between."""
    return np.clip((x - low) / (high - low), 0, 1)


def band(x, low, high, soft):
    return ramp(x, low - soft, low) * (1 - ramp(x, high, high + soft))


class Sheet:
    def __init__(self, path):
        self.image = bpy.data.images.load(str(path))
        self.image.colorspace_settings.name = "Non-Color"
        self.size = tuple(self.image.size)
        self.pixels = np.empty(len(self.image.pixels), dtype=np.float32)
        self.image.pixels.foreach_get(self.pixels)
        self.pixels = self.pixels.reshape(-1, 4)
        rgb = self.pixels[:, :3]
        self.result = rgb.copy()
        self.value = rgb.max(1)
        spread = self.value - rgb.min(1)
        self.saturation = spread / np.maximum(self.value, 1e-4)
        r, g, b = rgb.T
        d = np.maximum(spread, 1e-4)
        self.hue = 60 * np.where(self.value == r, ((g - b) / d) % 6, np.where(self.value == g, (b - r) / d + 2, (r - g) / d + 4))

    def within(self, *boxes):
        """1 inside of the boxes (left, top, right, bottom), as shares of the sheet seen as a picture."""
        width, height = self.size
        inside = np.zeros((height, width), dtype=np.float32)
        for left, top, right, bottom in boxes:
            inside[int((1 - bottom) * height):int((1 - top) * height), int(left * width):int(right * width)] = 1
        return inside.ravel()

    def paint(self, mask, color, gain, lift=0.0, most=0.92):
        """The folds and the wear stay: they are in the brightness of what was there."""
        new = np.array(color)[None, :] * np.clip(self.value * gain + lift, 0, most)[:, None]
        self.result = self.result * (1 - mask[:, None]) + new * mask[:, None]

    def save(self, path):
        self.pixels[:, :3] = self.result
        out = bpy.data.images.new(path.stem, *self.size, alpha=True)
        out.colorspace_settings.name = "Non-Color"
        out.pixels.foreach_set(self.pixels.ravel())
        out.filepath_raw = str(path)
        out.file_format = "PNG"
        out.save()


def vesper(s):
    """The coat turns from night to pale ash, the light cloth to night, the silver to old gold."""
    coat = band(s.hue, 225, 285, 10) * ramp(s.saturation, 0.08, 0.16)
    cream = band(s.hue, 32, 60, 5) * band(s.saturation, 0.1, 0.36, 0.05) * ramp(s.value, 0.38, 0.5)
    hair = s.within((0.14, 0.25, 0.31, 0.42))
    silver = (1 - ramp(s.saturation, 0.1, 0.16)) * ramp(s.value, 0.25, 0.4) * (1 - hair) * (1 - cream) * (1 - coat)
    s.paint(coat, (0.84, 0.88, 0.93), 2.6, 0.12)
    s.paint(cream, (0.62, 0.64, 1.0), 0.32)
    s.paint(silver, (1.0, 0.78, 0.42), 0.9)


def tamsin(s):
    """Yellow turns to deep plum, the charcoal to pale canvas."""
    head = s.within((0.0, 0.5, 0.52, 1.0), (0.36, 0.48, 0.58, 0.7))
    yellow = band(s.hue, 24, 54, 5) * ramp(s.saturation, 0.6, 0.72) * ramp(s.value, 0.12, 0.25)
    charcoal = (1 - ramp(s.saturation, 0.2, 0.3)) * band(s.value, 0.1, 0.42, 0.05) * (1 - head)
    s.paint(yellow, (0.62, 0.3, 0.72), 0.62)
    s.paint(charcoal, (0.9, 0.87, 0.8), 2.5, 0.1)


def bako(s):
    """Moss cloth turns to sand, the pale stone to black basalt."""
    skin = band(s.hue, 8, 34, 4) * ramp(s.saturation, 0.3, 0.38)
    green = band(s.hue, 66, 160, 6) * ramp(s.saturation, 0.1, 0.18) * (1 - ramp(s.value, 0.36, 0.42))
    moss = band(s.hue, 48, 130, 6) * ramp(s.value, 0.3, 0.38)
    stone = np.maximum(1 - ramp(s.saturation, 0.3, 0.42), moss) * ramp(s.value, 0.26, 0.34) * (1 - skin) * (1 - green)
    s.paint(green, (0.95, 0.8, 0.55), 3.3, 0.08)
    s.paint(stone, (0.8, 0.86, 1.0), 0.36)


def isolde(s):
    """Blue turns to white, the steel to near black."""
    blue = np.maximum(band(s.hue, 212, 255, 8) * ramp(s.saturation, 0.55, 0.68), band(s.hue, 236, 290, 3) * ramp(s.saturation, 0.12, 0.2))
    navy = band(s.hue, 205, 250, 8) * band(s.saturation, 0.3, 0.6, 0.06) * (1 - ramp(s.value, 0.32, 0.42)) * (1 - blue)
    s.paint(blue, (0.95, 0.93, 0.89), 1.35, 0.1)
    s.paint(navy, (0.62, 0.16, 0.18), 1.7)


def oriel(s):
    """White paper turns to ink, coral to gold, and the black suit to pale grey."""
    eyes = s.within((0.05, 0.64, 0.28, 0.82))
    coral = (band(s.hue, 335, 360, 6) + band(s.hue, 0, 6, 3)) * ramp(s.saturation, 0.5, 0.62)
    paper = (1 - ramp(s.saturation, 0.14, 0.2)) * ramp(s.value, 0.5, 0.62) * (1 - eyes)
    black = (1 - ramp(s.value, 0.2, 0.28)) * (1 - ramp(s.saturation, 0.3, 0.45)) * ramp(s.value, 0.03, 0.06) * (1 - eyes)
    s.paint(coral, (1.0, 0.74, 0.28), 0.95)
    s.paint(paper, (0.42, 0.45, 0.78), 0.42)
    s.paint(black, (0.86, 0.88, 0.9), 3.2, 0.22)


FIGHTERS = {"Vesper": vesper, "Tamsin": tamsin, "Bako": bako, "Isolde": isolde, "Oriel": oriel}

arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
folder = Path(arguments[0]) if arguments else None
for name in arguments[1:] or FIGHTERS:
    sheet = Sheet(MODELS / name / f"{name}_Color.png")
    FIGHTERS[name](sheet)
    sheet.save((folder or MODELS / name) / f"{name}_Color2.png")
    print("saved", name)
