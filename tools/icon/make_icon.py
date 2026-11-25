"""Composes the app icon (1024 px, macOS shape) from a painted sunset beach and the Blender pebble of tools/icon/pebble.py.

Usage: python3 -I tools/icon/make_icon.py <pebble.png> <out_dir>
Writes out_dir/AppIcon.png (1024 x 1024, RGBA) and out_dir/AppIcon-sizes.png (a sheet at 16 to 512 px to judge it small).
A centred, symmetrical layout: top half the sky at sunset with the sun half set in the middle; bottom half a strip of
sea with the sun's path, wet then dry sand; in front, large and centred, the dark pebble with its white vein, an emblem
over the scene rather than a stone lying on the beach. Painted at 2048 px and downsampled.
"""
import math, sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops

PEBBLE, OUT = sys.argv[1], sys.argv[2]
S = 2048                                   # working size
BODY = int(S * 824 / 1024)                 # macOS (Big Sur) icon grid: an 824 px body in a 1024 canvas
OFF = (S - BODY) // 2

def lerp(a, b, t): return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))

def gradient(h, stops):
    """stops: (position 0..1, rgb); returns a list of h colours."""
    out = []
    for y in range(h):
        t = y / max(1, h - 1)
        for k in range(len(stops) - 1):
            (p0, c0), (p1, c1) = stops[k], stops[k + 1]
            if p0 <= t <= p1:
                u = (t - p0) / max(1e-6, p1 - p0); u = u * u * (3 - 2 * u)
                out.append(lerp(c0, c1, u)); break
        else:
            out.append(stops[-1][1])
    return out

def squircle(size, n=5.0):
    """The macOS continuous-corner shape as a mask (superellipse)."""
    m = Image.new("L", (size, size), 0); px = m.load(); r = size / 2
    for y in range(size):
        dy = abs((y + 0.5 - r) / r) ** n
        if dy >= 1: continue
        half = r * (1 - dy) ** (1 / n)
        x0, x1 = int(math.ceil(r - half)), int(math.floor(r + half))
        for x in range(max(0, x0), min(size, x1 + 1)): px[x, y] = 255
    return m

art = Image.new("RGB", (BODY, BODY))
d = ImageDraw.Draw(art)
HZ = int(BODY * 0.50)                     # the horizon: sky and beach half and half
SEA = int(BODY * 0.085)                   # the strip of sea under the horizon
PEBBLE_WIDTH = 0.74                        # of the body
PEBBLE_TOP = 0.45                          # of the body: the sun shows above it, from 0.33 to here
SUNX = BODY // 2                          # the sun half set, in the middle, behind the pebble

# sky: dusk violet at the top, rose, orange, gold at the horizon
for y, c in enumerate(gradient(HZ, [(0.0, (52, 44, 96)), (0.35, (150, 72, 118)), (0.7, (236, 120, 82)), (1.0, (255, 196, 112))])):
    d.line([(0, y), (BODY, y)], fill=c)
# sun: a soft glow, then the disc, cut by the horizon
glow = Image.new("L", (BODY, BODY), 0); gd = ImageDraw.Draw(glow)
R = int(BODY * 0.17)                      # large enough that its cap clears the pebble
gd.ellipse([SUNX - R * 2, HZ - R * 2, SUNX + R * 2, HZ + R * 2], fill=140)   # the halo stays low: the dusk violet keeps the top
glow = glow.filter(ImageFilter.GaussianBlur(BODY * 0.05))
art = Image.composite(Image.new("RGB", art.size, (255, 214, 140)), art, glow); d = ImageDraw.Draw(art)
d.ellipse([SUNX - R, HZ - R, SUNX + R, HZ + R], fill=(255, 236, 190))
# sea: deep violet-teal, lighter toward the shore, the sun's path in short golden strokes
for y, c in enumerate(gradient(SEA, [(0.0, (92, 70, 112)), (1.0, (150, 104, 118))])):
    d.line([(0, HZ + y), (BODY, HZ + y)], fill=c)
# the sun's path: a soft glow down the water, glints scattered on it (broken strokes, not a staircase)
path = Image.new("L", (BODY, BODY), 0); pd = ImageDraw.Draw(path)
pd.polygon([(SUNX - R * 0.45, HZ), (SUNX + R * 0.45, HZ), (SUNX + R * 1.1, HZ + SEA), (SUNX - R * 1.1, HZ + SEA)], fill=95)
path = path.filter(ImageFilter.GaussianBlur(BODY * 0.012))
glints = Image.new("L", (BODY, BODY), 0); gl = ImageDraw.Draw(glints)
seed = 7
for k in range(34):
    seed = (seed * 1103515245 + 12345) % 2147483648; u = seed / 2147483648.0
    seed = (seed * 1103515245 + 12345) % 2147483648; v = seed / 2147483648.0
    t = (k + 0.5) / 34; y = HZ + 2 + int(t * (SEA - 4))
    spread = R * (0.4 + 0.8 * t)
    cx = SUNX + (u * 2 - 1) * spread
    w = R * (0.06 + 0.22 * v) * (0.6 + t)
    gl.line([(cx - w, y), (cx + w, y)], fill=235, width=max(2, int(BODY * 0.004)))
glints = glints.filter(ImageFilter.GaussianBlur(BODY * 0.0015))
light = ImageChops.lighter(path, glints)
art = Image.composite(Image.new("RGB", art.size, (255, 216, 152)), art, light); d = ImageDraw.Draw(art)
# wet sand then dry sand, warm, with soft wind ripples
SAND = BODY - HZ - SEA
for y, c in enumerate(gradient(SAND, [(0.0, (168, 104, 82)), (0.18, (200, 128, 88)), (0.45, (228, 162, 104)), (1.0, (206, 134, 82))])):
    d.line([(0, HZ + SEA + y), (BODY, HZ + SEA + y)], fill=c)
# the sun's sheen on the wet sand
sheen = Image.new("L", (BODY, BODY), 0); sd = ImageDraw.Draw(sheen)
sd.ellipse([SUNX - R * 0.9, HZ + SEA, SUNX + R * 0.9, HZ + SEA + int(SAND * 0.35)], fill=110)
sheen = sheen.filter(ImageFilter.GaussianBlur(BODY * 0.025))
art = Image.composite(Image.new("RGB", art.size, (255, 200, 140)), art, sheen); d = ImageDraw.Draw(art)
rip = Image.new("L", (BODY, BODY), 0); rd = ImageDraw.Draw(rip)
for k in range(9):
    y0 = HZ + SEA + int(SAND * (0.22 + 0.09 * k))
    pts = [(x, y0 + int(BODY * 0.006 * math.sin(x / BODY * 2 * math.pi * 2.3 + k))) for x in range(0, BODY + 16, 16)]
    rd.line(pts, fill=55, width=max(2, int(BODY * (0.004 + 0.0015 * k))))
rip = rip.filter(ImageFilter.GaussianBlur(BODY * 0.004))
art = Image.composite(Image.new("RGB", art.size, (150, 88, 56)), art, rip)

# the pebble, cropped to the stone, large and centred; its top sits under the horizon's sun cap, so the sun crowns it
peb = Image.open(PEBBLE).convert("RGBA")
peb = peb.crop(peb.getchannel("A").getbbox())
pw = int(BODY * PEBBLE_WIDTH); ph = int(peb.height * pw / peb.width)
peb = peb.resize((pw, ph), Image.LANCZOS)
art = art.convert("RGBA")
art.alpha_composite(peb, ((BODY - pw) // 2, int(BODY * PEBBLE_TOP)))

# into the macOS shape, with its soft drop shadow
mask = squircle(BODY)
canvas = Image.new("RGBA", (S, S), (0, 0, 0, 0))
shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
sh = Image.new("L", (S, S), 0); sh.paste(mask, (OFF, OFF + int(S * 0.012)))
shadow.putalpha(sh.point(lambda v: int(v * 0.35)).filter(ImageFilter.GaussianBlur(S * 0.014)))
canvas.alpha_composite(shadow)
body = art.copy(); body.putalpha(mask)
canvas.alpha_composite(body, (OFF, OFF))
icon = canvas.resize((1024, 1024), Image.LANCZOS)
icon.save(OUT + "/AppIcon.png")

sizes = [16, 32, 64, 128, 256, 512]
sheet = Image.new("RGBA", (sum(sizes) + 20 * len(sizes) + 20, 552), (236, 236, 236, 255))
x = 20
for s in sizes:
    sheet.alpha_composite(icon.resize((s, s), Image.LANCZOS), (x, 20)); x += s + 20
sheet.save(OUT + "/AppIcon-sizes.png")
print("icon", OUT + "/AppIcon.png")
