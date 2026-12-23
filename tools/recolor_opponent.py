"""Makes the computer opponent's colors from Marrow's, so both share one model and neither can be mistaken.

Usage: /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/recolor_opponent.py
Reads Models/Marrow/Marrow_Color.png and writes Models/Opponent/Opponent_Color.png. Dark cloth turns to pale bone, plum to
rust, the silver braid to black and the bronze guards to dark steel. They differ in brightness, not only in color.
"""
from pathlib import Path

import bpy
import numpy as np

MODELS = Path(__file__).resolve().parent.parent / "Assets/Threnos/Models"


def ramp(x, start, end):
    """0 before the start, 1 after the end, smooth in between. The start may be the larger one."""
    x = np.clip((x - start) / (end - start), 0, 1)
    return x * x * (3 - 2 * x)


def tint(color, value):
    return np.array(color)[None, :] * value[:, None]


source = bpy.data.images.load(str(MODELS / "Marrow/Marrow_Color.png"))
source.colorspace_settings.name = "Non-Color"
pixels = np.empty(len(source.pixels), dtype=np.float32)
source.pixels.foreach_get(pixels)
pixels = pixels.reshape(-1, 4)
rgb = pixels[:, :3]

value = rgb.max(1)
low = rgb.min(1)
spread = value - low
saturation = spread / np.maximum(value, 1e-4)
red, green, blue = rgb.T
hue = np.where(value == red, (green - blue) / np.maximum(spread, 1e-4) % 6,
               np.where(value == green, (blue - red) / np.maximum(spread, 1e-4) + 2,
                        (red - green) / np.maximum(spread, 1e-4) + 4)) * 60

used = ramp(value, 0.015, 0.05)
plum = ramp(hue, 285, 300) * ramp(hue, 345, 335) * ramp(saturation, 0.35, 0.5) * used
bronze = ramp(hue, 5, 10) * ramp(hue, 45, 40) * ramp(saturation, 0.62, 0.72) * used
silver = ramp(saturation, 0.2, 0.12) * ramp(value, 0.36, 0.48)
cloth = ramp(saturation, 0.5, 0.4) * ramp(value, 0.42, 0.34) * (ramp(hue, 215, 230) * ramp(hue, 325, 310)) * used

result = rgb.copy()
for mask, new in (
    (cloth, tint((0.93, 0.87, 0.76), np.clip(0.5 + value * 1.5, 0, 0.95))),
    (plum, tint((1.0, 0.27, 0.13), np.clip(value * 1.35, 0, 0.85))),
    (silver, tint((0.24, 0.2, 0.22), value)),
    (bronze, tint((0.42, 0.45, 0.52), np.clip(value * 0.75 + 0.05, 0, 0.8))),
):
    result = result * (1 - mask[:, None]) + new * mask[:, None]

pixels[:, :3] = result
out = bpy.data.images.new("Opponent_Color", *source.size, alpha=True)
out.colorspace_settings.name = "Non-Color"
out.pixels.foreach_set(pixels.ravel())
out.filepath_raw = str(MODELS / "Opponent/Opponent_Color.png")
out.file_format = "PNG"
out.save()
