#!/usr/bin/env python3
"""Cut the island and the far shore out of a reference photograph (plan 19).

The photograph shows the island and its reef against the sea, and a far shore above the horizon, with nothing in
front of them. This writes the two strips the game stands in the sea (EnvironmentBuilder.AddIsland): the island
(RGB its own detail evened out to an albedo, alpha the cut-out) and the far shore (a pale blue-grey, its haze painted
in, its left end drawn out to a point: the headland the lighthouse stands on).

Usage: python3 tools/horizon/cut_island.py <photograph> [--preview out.png]
The photograph is not in the repository: the numbers below are positions in ITS 8064 x 6048 frame.
Needs Pillow and numpy; converts the HEIC with sips (macOS).
"""
import argparse, os, subprocess, sys, tempfile
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "unity", "Assets", "LaisseLeLisse", "Backdrops")
ISLAND_OUT = os.path.join(OUT_DIR, "greve-island.png")
SHORE_OUT = os.path.join(OUT_DIR, "greve-shore.png")

# In the 8064 x 6048 frame. The sea's horizon is row 4232 on the left of the strip.
LEFT, RIGHT, TOP, BOTTOM = 4389, 8064, 4122, 4382        # 3675 x 260
HORIZON = 4232 - TOP                                      # the row of the sea's horizon inside the strip
ISLAND_SIZE = (2048, 128)
SHORE_FROM, SHORE_ROWS = 2700, 32                         # the far shore is clear of the haze from this column on; rows kept above the horizon
SHORE_SIZE = (512, 32)
SHORE_TAPER = 260                                         # columns over which its left end comes down to the sea
ISLAND_ALBEDO = 0.10                                      # mean luminance of the island in the texture
SHORE_COLOUR = (0.30, 0.33, 0.40)                         # the far shore: pale, blue with distance
ISLAND_BELOW = 0.22                                       # luminance under which a pixel is island (it is 0.09 to 0.2, the sea behind 0.25 to 0.48)
SHORE_WARMTH = 0.12                                       # red minus blue under which a pixel above the horizon is far shore (the sky there is 0.16 and more)
REEF_START = 100                                          # the column where the reef comes out of the sea
FORT_END = 3100                                           # the column right of the fort's last wall


def load(source):
    with tempfile.TemporaryDirectory() as tmp:
        png = os.path.join(tmp, "src.png")
        subprocess.run(["sips", "-s", "format", "png", source, "--out", png], check=True, stdout=subprocess.DEVNULL)
        return np.asarray(Image.open(png).convert("RGB").crop((LEFT, TOP, RIGHT, BOTTOM))).astype(np.float32) / 255.0


def blur(a, sigma):
    """A gaussian blur of a 2D float array in 0..1 (through Pillow, 8 bits: enough for a mask)."""
    img = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(sigma))
    return np.asarray(img).astype(np.float32) / 255.0


def opened(mask, size):
    """Morphological opening: specks smaller than `size` pixels go, the rest keeps its outline."""
    img = Image.fromarray(mask.astype(np.uint8) * 255, "L").filter(ImageFilter.MinFilter(size)).filter(ImageFilter.MaxFilter(size))
    return np.asarray(img) > 127


def closed(mask, size):
    """Morphological closing: holes and notches smaller than `size` pixels are filled."""
    img = Image.fromarray(mask.astype(np.uint8) * 255, "L").filter(ImageFilter.MaxFilter(size)).filter(ImageFilter.MinFilter(size))
    return np.asarray(img) > 127


def masks(rgb):
    """The island (dark, standing in the sea) and the far shore (grey where the sky is orange, above the horizon)."""
    lum = blur(rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32), 1.5)
    h, w = lum.shape
    rows = np.arange(h)[:, None]
    cols = np.arange(w)[None, :]

    # Dark, right of where the reef comes out of the sea, and not in the last rows (the near sea's troughs).
    island = closed(opened(lum < ISLAND_BELOW, 7), 9) & (cols > REEF_START) & (rows < h - 6) & (rows > HORIZON - 50)
    island &= ~((cols > FORT_END) & (rows < HORIZON + 25))   # right of the fort, what is dark above the sea is the far shore

    warmth = blur(np.clip(rgb[..., 0] - rgb[..., 2] + 0.5, 0, 1), 1.5) - 0.5     # the sky is orange, the far shore is not
    shore = opened((warmth < SHORE_WARMTH) & (rows <= HORIZON) & (rows > HORIZON - SHORE_ROWS) & (cols >= SHORE_FROM), 5)
    # one height per column (its crest), drawn out to nothing at the left end, and filled down to the horizon
    height = np.where(shore.any(axis=0), HORIZON - shore.argmax(axis=0), 0).astype(np.float32)
    height = np.convolve(height, np.ones(9) / 9, mode="same")
    ramp = np.clip((np.arange(w) - SHORE_FROM) / SHORE_TAPER, 0, 1)
    height *= ramp * ramp * (3 - 2 * ramp)
    shore = (rows > HORIZON - height[None, :]) & (rows <= HORIZON + 1) & (cols >= SHORE_FROM)
    return island, shore


def bleed(rgb, known, rounds=8):
    """Colour bled outward, so that the feathered edge and the mip chain do not pick up black."""
    filled = rgb.copy()
    for _ in range(rounds):
        img = Image.fromarray((np.clip(filled, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").filter(ImageFilter.MaxFilter(3))
        grown = np.asarray(img).astype(np.float32) / 255.0
        filled = np.where(known[..., None], filled, grown)
        known = known | (grown.sum(axis=2) > 0)
    return filled


def island_texture(rgb, island):
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    out = np.zeros(rgb.shape[:2] + (4,), dtype=np.float32)
    detail = np.clip(rgb * (ISLAND_ALBEDO / lum[island].mean()), 0.0, 0.35)
    out[island, :3] = detail[island]
    out[..., :3] = bleed(out[..., :3], island)
    out[..., 3] = blur(island.astype(np.float32), 0.8)
    return out


def shore_texture(shore):
    """The far shore alone: its strip above the horizon, a flat pale colour, the cut-out in alpha."""
    part = shore[HORIZON + 1 - SHORE_ROWS:HORIZON + 1, SHORE_FROM:]
    out = np.zeros(part.shape + (4,), dtype=np.float32)
    out[..., :3] = np.array(SHORE_COLOUR, dtype=np.float32)
    out[..., 3] = blur(part.astype(np.float32), 0.8)
    return out


def to_image(tex, size=None):
    img = Image.fromarray((np.clip(tex, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    return img.resize(size, Image.LANCZOS) if size else img


def over(tex, ground, gain=1.0):
    bg = Image.new("RGBA", (tex.shape[1], tex.shape[0]), ground + (255,))
    return Image.alpha_composite(bg, to_image(tex * np.array([gain, gain, gain, 1], dtype=np.float32))).convert("RGB")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("photograph", help="the reference photograph (HEIC, 8064 x 6048)")
    ap.add_argument("--preview", help="also write the cut-outs over a grey and an orange ground")
    args = ap.parse_args()
    rgb = load(args.photograph)
    island, shore = masks(rgb)
    isle, far = island_texture(rgb, island), shore_texture(shore)
    os.makedirs(OUT_DIR, exist_ok=True)
    to_image(isle, ISLAND_SIZE).save(ISLAND_OUT, optimize=True)
    to_image(far, SHORE_SIZE).save(SHORE_OUT, optimize=True)
    h, w = island.shape
    cols = np.where(island.any(axis=0))[0]
    print(f"wrote {ISLAND_OUT} {ISLAND_SIZE} and {SHORE_OUT} {SHORE_SIZE}")
    print(f"island: {island.mean():.3f} of the strip, columns {cols.min() / w:.4f} to {cols.max() / w:.4f}; the sea's horizon {HORIZON / h:.4f} from the top")
    print(f"far shore: {shore.mean():.4f} of the strip, highest {(shore.any(axis=1).argmax() and HORIZON - shore.any(axis=1).argmax()) / SHORE_ROWS:.3f} of its texture's height")
    if args.preview:
        sheet = Image.new("RGB", (w // 2, (h // 2) * 3 + SHORE_ROWS * 2))
        sheet.paste(Image.fromarray((rgb * 255).astype(np.uint8)).resize((w // 2, h // 2)), (0, 0))
        for i, ground in enumerate([(128, 128, 128), (235, 150, 90)]):
            # the island's texture is an albedo: shown three times brighter here, so that the detail can be judged
            sheet.paste(over(isle, ground, 3.0).resize((w // 2, h // 2)), (0, (i + 1) * (h // 2)))
            sheet.paste(over(far, ground), (i * (far.shape[1] + 20), 3 * (h // 2)))
        sheet.save(args.preview)


if __name__ == "__main__":
    sys.exit(main())
