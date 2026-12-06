"""Draw the wordmark in the two logo SVGs as outlines of the Inter font (SIL OFL 1.1).

    py tools/branding/build_wordmark.py --godot=PATH --font=PATH

The font is not part of this repository (https://github.com/rsms/inter). Godot reads its glyph outlines
(wordmark.gd, same folder), so the SVGs hold paths only and need no font to render. Only the title, the
width, the viewBox and the wordmark group of the logo SVGs change; the icon in them stays as it is.
Run build_branding.py afterwards. Standard library only.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
import tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "assets" / "branding"
SCRIPT = Path(__file__).resolve().with_name("wordmark.gd")

NAME = "Ladderlane"
WORDS = ("Ladder", "lane")          # two colours, shaped as one word
WEIGHT, OPTICAL_SIZE = 600, 32      # SemiBold, the display cut
LOGOS = {"ladderlane-logo.svg": "#1E2A44", "ladderlane-logo-light.svg": "#E8ECF2"}
ACCENT = "#F5A70D"

# Geometry of the logo, in the units of its viewBox.
HEIGHT = 512
INK_LEFT = 606.75                   # where the first letter starts, right of the icon
BASELINE = 355.8
CAP_HEIGHT = 199.8
RIGHT_MARGIN = 12.0


def outlines(godot: str, font: str) -> dict:
    """SVG path data per word, in units of a font size of 100 with the baseline at y = 0."""
    args = [godot, "--headless", "--script", str(SCRIPT), "--",
            str(Path(font).resolve()), str(WEIGHT), str(OPTICAL_SIZE), *WORDS]
    with tempfile.TemporaryDirectory(prefix="wordmark_") as empty:
        run = subprocess.run(args, cwd=empty, capture_output=True, text=True, encoding="utf-8", check=False)
    for line in run.stdout.splitlines():
        if line.startswith("WORDMARK "):
            return json.loads(line[len("WORDMARK "):])
    raise RuntimeError(f"Godot printed no outlines:\n{run.stdout}\n{run.stderr}")


def replace_once(pattern: str, replacement: str, text: str, file: str) -> str:
    result, count = re.subn(pattern, lambda _: replacement, text, flags=re.DOTALL)
    if count != 1:
        raise ValueError(f"{file}: expected one match of {pattern}, found {count}")
    return result


def draw(svg: Path, colour: str, data: dict) -> float:
    scale = round(CAP_HEIGHT / -data["top"], 4)
    x = round(INK_LEFT - data["left"] * scale, 2)
    width = round(x + data["right"] * scale + RIGHT_MARGIN, 1)

    with svg.open(encoding="utf-8", newline="") as file:
        text = file.read()
    newline = "\r\n" if "\r\n" in text else "\n"
    group = newline.join([
        f'<g transform="translate({x} {BASELINE}) scale({scale})">',
        f'<path fill="{colour}" d="{data["paths"][0]}"/>',
        f'<path fill="{ACCENT}" d="{data["paths"][1]}"/>',
        "</g>"])
    text = replace_once(r"<title>.*?</title>", f"<title>{NAME}</title>", text, svg.name)
    text = replace_once(r'width="[\d.]+" height="\d+" viewBox="0 0 [\d.]+ \d+"',
                        f'width="{width}" height="{HEIGHT}" viewBox="0 0 {width} {HEIGHT}"', text, svg.name)
    text = replace_once(r'<g transform="translate\([^"]*\) scale\([^"]*\)">.*?</g>', group, text, svg.name)
    with svg.open("w", encoding="utf-8", newline="") as file:
        file.write(text)
    return width


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--godot", required=True, help="path to the Godot console exe")
    parser.add_argument("--font", required=True, help="path to the Inter variable font (ttf, otf or woff2)")
    args = parser.parse_args()

    data = outlines(args.godot, args.font)
    if data["axes"] != 2:
        print(f"{args.font} has no weight and optical size axes; use the variable Inter font", file=sys.stderr)
        return 2
    for file, colour in LOGOS.items():
        width = draw(SOURCE / file, colour, data)
        print(f"{file}: {width} x {HEIGHT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
