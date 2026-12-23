"""Makes the computer opponent's colors from Marrow's, so both share one model and neither can be mistaken.

Usage: /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/recolor_opponent.py
Reads Models/Marrow/Marrow_Color.png and writes Models/Opponent/Opponent_Color.png. Dark cloth turns to pale bone, plum to
rust, the silver hair to black and the copper to dark steel. They differ in brightness, not only in color.
tools/marrow_parts.png, baked together with Marrow's texture, says what is what: red is plum cloth, green dark cloth, blue
copper, red and green together hair. Everything else, like skin and leather, stays.
"""
from pathlib import Path

import bpy
import numpy as np

TOOLS = Path(__file__).resolve().parent
MODELS = TOOLS.parent / "Assets/Threnos/Models"


def read(path):
    image = bpy.data.images.load(str(path))
    image.colorspace_settings.name = "Non-Color"
    pixels = np.empty(len(image.pixels), dtype=np.float32)
    image.pixels.foreach_get(pixels)
    return image, pixels.reshape(-1, 4)


def tint(color, value):
    return np.array(color)[None, :] * value[:, None]


source, pixels = read(MODELS / "Marrow/Marrow_Color.png")
_, parts = read(TOOLS / "marrow_parts.png")
assert len(parts) == len(pixels), "marrow_parts.png was baked for another texture"
rgb = pixels[:, :3]
value = rgb.max(1)
hair = np.minimum(parts[:, 0], parts[:, 1])
plum = parts[:, 0] - hair
cloth = parts[:, 1] - hair
copper = parts[:, 2]

result = rgb.copy()
for mask, new in (
    (cloth, tint((0.93, 0.87, 0.76), np.clip(0.36 + value * 1.9, 0, 0.9))),
    (plum, tint((1.0, 0.27, 0.13), np.clip(value * 1.25, 0, 0.85))),
    (hair, tint((0.24, 0.2, 0.22), value)),
    (copper, tint((0.42, 0.45, 0.52), np.clip(value * 0.75 + 0.05, 0, 0.8))),
):
    result = result * (1 - mask[:, None]) + new * mask[:, None]

pixels[:, :3] = result
out = bpy.data.images.new("Opponent_Color", *source.size, alpha=True)
out.colorspace_settings.name = "Non-Color"
out.pixels.foreach_set(pixels.ravel())
out.filepath_raw = str(MODELS / "Opponent/Opponent_Color.png")
out.file_format = "PNG"
out.save()
