#!/usr/bin/env python3
"""Sky asset pipeline: the public sources named in tools/sky/sources.json become the night sky's two assets.

    python3 tools/sky/build_sky.py fetch      # download what is missing into refs/sky-src/, refusing a wrong sha256
    python3 tools/sky/build_sky.py stars      # BSC5 -> unity/Assets/LaisseLeLisse/Sky/Stars.bytes
    python3 tools/sky/build_sky.py milkyway [--blur SIGMA]   # NASA Deep Star Maps 4k -> Sky/MilkyWay.exr (2048 x 1024)
    python3 tools/sky/build_sky.py all        # check hashes, stars, milkyway

Stars.bytes, little-endian: ASCII magic "LLLS", int32 version (1), int32 count, then count records of five float32:
x, y, z, V magnitude, B-V; (x, y, z) = (cos dec cos ra, sin dec, cos dec sin ra), J2000, brightest first.

Needs numpy; the milkyway command also needs OpenEXR (pip install OpenEXR).
"""
import argparse
import gzip
import hashlib
import json
import math
import shutil
import struct
import sys
import urllib.request
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
MANIFEST = Path(__file__).resolve().parent / "sources.json"
CACHE = REPO / "refs" / "sky-src"
ASSETS = REPO / "unity" / "Assets" / "LaisseLeLisse" / "Sky"

MAGIC = b"LLLS"
VERSION = 1
HEADER_BYTES = 12
RECORD_BYTES = 20
DEFAULT_BV = 0.65


# ---------------------------------------------------------------- sources

def load_manifest(path: Path = MANIFEST) -> dict:
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def _source(manifest: dict, sid: str) -> dict:
    for s in manifest["sources"]:
        if s["id"] == sid:
            return s
    raise KeyError(f"no source {sid!r} in the manifest")


def _sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def check_source(source: dict, cache: Path) -> Path:
    """The cached file of a source, after its sha256 is verified."""
    path = cache / source["file"]
    if not path.is_file():
        raise FileNotFoundError(f"source {source['id']}: {path} is missing: run `build_sky.py fetch`")
    got = _sha256(path)
    if got != source["sha256"].lower():
        raise ValueError(f"source {source['id']}: {path.name} has sha256 {got}, the manifest pins {source['sha256']}")
    return path


def _download(source: dict, part: Path) -> None:
    req = urllib.request.Request(source["url"], headers={"User-Agent": "Mozilla/5.0"})
    with urllib.request.urlopen(req, timeout=300) as r, open(part, "wb") as f:
        shutil.copyfileobj(r, f)


def fetch(source: dict, cache: Path) -> Path:
    """Download the source if it is not cached; refuse (and keep nothing) when the sha256 is wrong."""
    dest = cache / source["file"]
    if dest.is_file():
        return check_source(source, cache)
    cache.mkdir(parents=True, exist_ok=True)
    part = cache / (source["file"] + ".part")
    try:
        _download(source, part)
        got = _sha256(part)
        if got != source["sha256"].lower():
            raise ValueError(f"source {source['id']}: the download has sha256 {got}, the manifest pins {source['sha256']}")
        part.replace(dest)
    finally:
        if part.exists():
            part.unlink()
    return dest


# ---------------------------------------------------------------- the star catalogue

def _field(line: str, first: int, last: int) -> str:
    """Bytes first..last of a catalogue line (1-based, inclusive)."""
    return line[first - 1:last]


def parse_line(line: str):
    """One BSC5 line -> (ra_hours, dec_deg, vmag, bv), J2000; None when the entry has no place or no magnitude.
    A blank B-V is 0.65."""
    try:
        ra_h = _field(line, 76, 77).strip()
        if not ra_h or not _field(line, 85, 86).strip():
            return None
        ra = int(ra_h) + int(_field(line, 78, 79)) / 60 + float(_field(line, 80, 83)) / 3600
        dec = int(_field(line, 85, 86)) + int(_field(line, 87, 88)) / 60 + int(_field(line, 89, 90)) / 3600
    except ValueError:
        return None
    sign = _field(line, 84, 84)
    if sign not in ("+", "-"):
        return None
    if sign == "-":
        dec = -dec
    v = _field(line, 103, 107).strip()
    if not v:
        return None
    bv = _field(line, 110, 114).strip()
    return ra, dec, float(v), float(bv) if bv else DEFAULT_BV


def unit_vector(ra_hours: float, dec_deg: float):
    ra = math.radians(ra_hours * 15.0)
    dec = math.radians(dec_deg)
    return (math.cos(dec) * math.cos(ra), math.sin(dec), math.cos(dec) * math.sin(ra))


def parse_catalogue(lines) -> list:
    """Lines -> [(x, y, z, vmag, bv)], brightest first, ties in catalogue order."""
    stars = []
    for ln in lines:
        p = parse_line(ln.rstrip("\r\n"))
        if p is None:
            continue
        ra, dec, v, bv = p
        stars.append(unit_vector(ra, dec) + (v, bv))
    stars.sort(key=lambda s: s[3])   # list.sort is stable
    return stars


def pack_stars(stars) -> bytes:
    out = bytearray(MAGIC + struct.pack("<ii", VERSION, len(stars)))
    for s in stars:
        out += struct.pack("<5f", *s)
    return bytes(out)


def unpack_stars(data: bytes) -> list:
    if len(data) < HEADER_BYTES or data[:4] != MAGIC:
        raise ValueError("not a star catalogue: wrong magic")
    version, count = struct.unpack("<ii", data[4:12])
    if version != VERSION:
        raise ValueError(f"star catalogue version {version}, expected {VERSION}")
    if len(data) != HEADER_BYTES + RECORD_BYTES * count:
        raise ValueError(f"star catalogue is {len(data)} bytes, {count} stars need {HEADER_BYTES + RECORD_BYTES * count}")
    return [struct.unpack_from("<5f", data, HEADER_BYTES + RECORD_BYTES * i) for i in range(count)]


def build_stars(manifest: dict, cache: Path, out: Path) -> int:
    src = check_source(_source(manifest, "bsc5"), cache)
    with gzip.open(src, "rt", encoding="latin-1") as f:
        stars = parse_catalogue(f)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(pack_stars(stars))
    print(f"{out}: {len(stars)} stars, {out.stat().st_size} bytes")
    for s in stars[:3]:
        print(f"  V {s[3]:+.2f}  B-V {s[4]:+.2f}  ({s[0]:+.4f}, {s[1]:+.4f}, {s[2]:+.4f})")
    return len(stars)


# ---------------------------------------------------------------- the Milky Way's map

def box_half(img):
    """Halve an (H, W, C) image by a 2x2 box filter (H and W even); the mean is preserved."""
    import numpy as np
    h, w = img.shape[0] // 2 * 2, img.shape[1] // 2 * 2
    a = np.asarray(img, dtype=np.float32)[:h, :w]
    return (a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) * np.float32(0.25)


def _kernel(sigma: float):
    import numpy as np
    r = max(1, int(math.ceil(3 * sigma)))
    x = np.arange(-r, r + 1, dtype=np.float64)
    k = np.exp(-0.5 * (x / sigma) ** 2)
    return (k / k.sum()).astype(np.float32), r


def blur_wrap(img, sigma: float):
    """Separable gaussian (sigma in pixels): wraps around horizontally, clamps vertically. sigma <= 0: unchanged."""
    import numpy as np
    if sigma <= 0:
        return img
    k, r = _kernel(sigma)
    a = np.asarray(img, dtype=np.float32)
    w = a.shape[1]
    out = np.zeros_like(a)
    for i, kv in enumerate(k):                      # horizontal, wrapping
        out += kv * np.roll(a, r - i, axis=1)
    a, out = out, np.zeros_like(a)
    h = a.shape[0]
    for i, kv in enumerate(k):                      # vertical, clamped
        idx = np.clip(np.arange(h) + (i - r), 0, h - 1)
        out += kv * a[idx]
    return out


def blur_sphere(img, sigma: float):
    """Gaussian of `sigma` pixels at the equator and the same ANGLE everywhere: a row's horizontal sigma grows as 1 / cos(dec)
    (a plate carree stretches the poles), wrapping around; clamped vertically. sigma <= 0: unchanged."""
    import numpy as np
    if sigma <= 0:
        return img
    a = np.asarray(img, dtype=np.float32)
    h, w = a.shape[0], a.shape[1]
    k, r = _kernel(sigma)
    out = np.zeros_like(a)
    for i, kv in enumerate(k):                      # vertical, clamped
        idx = np.clip(np.arange(h) + (i - r), 0, h - 1)
        out += kv * a[idx]
    dec = (0.5 - (np.arange(h) + 0.5) / h) * np.pi
    row_sigma = np.minimum(sigma / np.maximum(np.cos(dec), 1e-3), w / 6.0)
    freq = np.fft.rfftfreq(w)                       # cycles per pixel
    transfer = np.exp(-2.0 * (np.pi * freq[None, :] * row_sigma[:, None]) ** 2)
    spectrum = np.fft.rfft(out, axis=1) * transfer[..., None]
    return np.fft.irfft(spectrum, n=w, axis=1).astype(np.float32)


# The map's dark sky is grain (Gaia's counts, binned): seen from a beach it reads as noise, where the real sky is smooth. The grain is
# blurred away where the map is faint and the band keeps its dust lanes (by eye, 2026-11-24: 4 px and 0.8 px lost the lanes' edges).
FAINT_SIGMA, BRIGHT_SIGMA, FAINT_BELOW, BRIGHT_ABOVE = 3.0, 0.6, 0.03, 0.12


def soften(img, faint: float = FAINT_SIGMA, bright: float = BRIGHT_SIGMA, lo: float = FAINT_BELOW, hi: float = BRIGHT_ABOVE):
    """A wide blur where the map is faint, a fine one where it is bright, blended by the wide blur's luminance (smoothstep lo..hi)."""
    import numpy as np
    wide = blur_sphere(img, faint)
    fine = blur_sphere(img, bright)
    lum = wide @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    t = np.clip((lum - lo) / (hi - lo), 0.0, 1.0)[..., None]
    t = t * t * (3.0 - 2.0 * t)
    return np.maximum(wide + (fine - wide) * t, 0.0).astype(np.float32)


def read_exr(path: Path):
    import OpenEXR
    return OpenEXR.File(str(path)).channels()["RGB"].pixels


def write_exr(path: Path, img) -> None:
    import numpy as np
    import OpenEXR
    header = {"compression": OpenEXR.ZIP_COMPRESSION, "type": OpenEXR.scanlineimage}
    channels = {"RGB": np.ascontiguousarray(img).astype(np.float16)}
    OpenEXR.File(header, channels).write(str(path))


def build_milkyway(manifest: dict, cache: Path, out: Path, blur: float = 0.0, raw: bool = False) -> None:
    src = check_source(_source(manifest, "milkyway"), cache)
    img = box_half(read_exr(src).astype("float32"))
    if not raw:
        img = soften(img)
    img = blur_wrap(img, blur)
    out.parent.mkdir(parents=True, exist_ok=True)
    write_exr(out, img)
    back = read_exr(out).astype("float32")
    print(f"{out}: shape {back.shape}, min {back.min():.5f}, max {back.max():.5f}, mean {back.mean():.5f}")


# ---------------------------------------------------------------- command line

def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("fetch")
    sub.add_parser("stars")
    for name in ("milkyway", "all"):
        p = sub.add_parser(name)
        p.add_argument("--blur", type=float, default=0.0, help="one more gaussian over the whole map, sigma in output pixels (default 0: none)")
        p.add_argument("--raw", action="store_true", help="skip the denoising of the faint sky (soften)")
    args = ap.parse_args(argv)
    manifest = load_manifest()
    try:
        if args.cmd == "fetch":
            for s in manifest["sources"]:
                print(f"{s['id']}: {fetch(s, CACHE)}")
        else:
            if args.cmd == "all":
                for s in manifest["sources"]:
                    check_source(s, CACHE)
            if args.cmd in ("stars", "all"):
                build_stars(manifest, CACHE, ASSETS / "Stars.bytes")
            if args.cmd in ("milkyway", "all"):
                build_milkyway(manifest, CACHE, ASSETS / "MilkyWay.exr", args.blur, args.raw)
    except (ValueError, FileNotFoundError) as e:
        print(f"error: {e}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
