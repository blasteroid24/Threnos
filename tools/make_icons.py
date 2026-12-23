#!/usr/bin/env python3
"""Draws the icons on the touch controls and the app icon, so every one of them is ours.

Usage: python3 tools/make_icons.py <headless Chrome or Chromium>
Writes PNG files to Assets/Threnos/UI/TouchIcons and Assets/Threnos/Icons. The browser only turns our shapes into pixels.
"""
import subprocess
import sys
import tempfile
from pathlib import Path

ASSETS = Path(__file__).resolve().parent.parent / "Assets/Threnos"
TOUCH_SIZE = 256
APP_SIZE = 1024
ADAPTIVE_SIZE = 432

# White, so the style sheet can tint them. Drawn on a 64 x 64 grid.
FILL = "fill='#fff' stroke='none'"
LINE = "fill='none' stroke='#fff' stroke-width='4.5' stroke-linecap='round' stroke-linejoin='round'"

TOUCH = {
    # A quick straight line of force that ends in a small spark.
    "light": f"""<path {LINE} d='M8 40H34M14 28H30M18 52H30'/>
        <path {FILL} d='M45 25L49.2 35.8L60 40L49.2 44.2L45 55L40.8 44.2L30 40L40.8 35.8Z'/>""",
    # The sweep of a kick that ends in a large burst.
    "heavy": f"""<path {FILL} d='M6 20C8 44 24 58 44 56C30 52 17 40 6 20Z'/>
        <polygon {FILL} points='46.8,11.2 48.5,22.8 59.4,20.5 51.4,28.6 60.1,35.9 48.9,36.8
            48.8,48.1 42.1,39 33.3,45.9 35.7,34.9 24.7,32.1 34.7,26.7 29.5,16.7 39.8,21.6'/>""",
    # An open palm, with the push coming off it. The gaps between the fingers are cut out.
    "palm": f"""<mask id='gaps'><rect width='64' height='64' fill='#fff'/>
            <path stroke='#000' stroke-width='2.2' stroke-linecap='round' d='M25.2 17V31M32.4 11V30M39.6 13V31'/></mask>
        <path {FILL} mask='url(#gaps)' d='M18 34V17a3.6 3.6 0 0 1 7.2 0V11a3.6 3.6 0 0 1 7.2 0V9a3.6 3.6 0 0 1 7.2 0V13
            a3.6 3.6 0 0 1 7.2 0V36C46.8 50 41 58 31 58C22 58 18 53 14 46L7 35C5 31 10 28 13 31Z'/>
        <path {LINE} d='M54 20C57 27 57 37 54 44'/>""",
    # Marrow's plated forearm guard.
    "guard": f"""<path {LINE} d='M12 12L32 6L52 12V30C52 44 44 53 32 58C20 53 12 44 12 30Z'/>
        <path {LINE} d='M13 26L32 34L51 26M18 42L32 48L46 42'/>""",
    # A needle in a fast dash.
    "needle-step": f"""<path {FILL} fill-rule='evenodd' d='M60 4L25 45C21 50 15 52 12 52C12 49 14 43 19 39Z
            M22 40C19 42 17 45 16 48C19 47 22 45 24 42Z'/>
        <path {LINE} d='M8 32L22 18M32 56L46 42M6 18L14 10'/>""",
    # A mark that rings outward.
    "resonance": f"""<circle {FILL} cx='32' cy='32' r='6'/>
        <path {LINE} d='M32 17A15 15 0 0 1 47 32M32 47A15 15 0 0 1 17 32M32 6A26 26 0 0 1 58 32M32 58A26 26 0 0 1 6 32'/>""",
    # The cracked bell.
    "last-chord": f"""<path {FILL} fill-rule='evenodd' d='M32 5C35 5 37 7 37 10C46 13 49 21 50 32C51 40 54 44 58 48H6
            C10 44 13 40 14 32C15 21 18 13 27 10C27 7 29 5 32 5Z
            M34 13L28 24L35 30L29 38L33 48H37L34 39L40 30L33 23L37 14Z'/>
        <circle {FILL} cx='32' cy='55' r='5'/>""",
    # On the stick: push up to sidestep.
    "up": f"<path {FILL} d='M32 16L56 46H8Z'/>",
}

# The app icon: the foundry's bell with a crack of teal light. Drawn on a 512 x 512 grid.
SHAPE = ("M256 92c14 0 24 9 24 23 52 14 74 58 80 116 5 48 22 74 50 96H102c28-22 45-48 50-96 6-58 28-102 80-116 "
         "0-14 10-23 24-23Z")
CRACK = "M268 116L236 176L272 214L240 262L258 327"
COLORS = """<defs>
    <linearGradient id='plum' x1='0' y1='0' x2='0' y2='1'>
        <stop offset='0' stop-color='#8a3a74'/><stop offset='1' stop-color='#2a1428'/></linearGradient>
    <linearGradient id='bronze' x1='0' y1='0' x2='1' y2='1'>
        <stop offset='0' stop-color='#f3b873'/><stop offset='.5' stop-color='#b8692f'/>
        <stop offset='1' stop-color='#5e2f18'/></linearGradient>
    <radialGradient id='glow'>
        <stop offset='0' stop-color='#2be0cf' stop-opacity='.55'/>
        <stop offset='1' stop-color='#2be0cf' stop-opacity='0'/></radialGradient></defs>"""
GLOW = "<circle cx='256' cy='250' r='220' fill='url(#glow)'/>"
BELL = f"""<path fill='url(#bronze)' d='{SHAPE}'/>
    <path fill='#e2a25c' d='M96 327H416V350H96Z'/><circle cx='256' cy='380' r='28' fill='#b8692f'/>
    <g fill='none' stroke-linejoin='round'><path d='{CRACK}' stroke='#0c3f3e' stroke-width='22'/>
    <path d='{CRACK}' stroke='#7ffbee' stroke-width='10'/></g>"""

# For phones that show every icon in one color of their own.
ONE_COLOR = f"""<mask id='crack'><rect width='512' height='512' fill='#fff'/>
        <path d='{CRACK}' fill='none' stroke='#000' stroke-width='16' stroke-linejoin='round'/></mask>
    <g fill='#fff' mask='url(#crack)'><path d='{SHAPE}'/><path d='M96 327H416V350H96Z'/>
    <circle cx='256' cy='380' r='28'/></g>"""

# Android cuts its own shape out of the middle two thirds of the picture, so the art fills only those.
AROUND = "-128 -128 768 768"

APP = {
    "app-icon": (APP_SIZE, "0 0 512 512", f"{COLORS}<rect width='512' height='512' fill='url(#plum)'/>{GLOW}{BELL}"),
    "app-icon-background": (
        ADAPTIVE_SIZE, AROUND, f"{COLORS}<rect x='-128' y='-128' width='768' height='768' fill='url(#plum)'/>{GLOW}"),
    "app-icon-foreground": (ADAPTIVE_SIZE, AROUND, f"{COLORS}{BELL}"),
    "app-icon-one-color": (ADAPTIVE_SIZE, AROUND, ONE_COLOR),
}


def draw(browser, path, size, view, shapes):
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        page = Path(folder) / "icon.html"
        page.write_text(
            f"<style>*{{margin:0}}svg{{display:block}}</style><svg xmlns='http://www.w3.org/2000/svg' width='{size}' "
            f"height='{size}' viewBox='{view}'>{shapes}</svg>")
        subprocess.run(
            [browser, "--headless", "--hide-scrollbars", "--force-device-scale-factor=1",
             "--default-background-color=00000000", f"--window-size={size},{size}", f"--screenshot={path}",
             page.as_uri()],
            check=True, capture_output=True)
    print(path.relative_to(ASSETS.parent.parent))


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    for name, shapes in TOUCH.items():
        draw(sys.argv[1], ASSETS / f"UI/TouchIcons/{name}.png", TOUCH_SIZE, "0 0 64 64", shapes)
    for name, (size, view, shapes) in APP.items():
        draw(sys.argv[1], ASSETS / f"Icons/{name}.png", size, view, shapes)


if __name__ == "__main__":
    main()
