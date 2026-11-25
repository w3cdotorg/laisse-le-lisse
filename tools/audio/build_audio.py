#!/usr/bin/env python3
"""Audio asset pipeline: public-domain sources named in tools/audio/sources.json are rendered
with ffmpeg into the game's audio assets (seamless loops, levelled textures, cut one-shots).

    python3 tools/audio/build_audio.py [--only <substring of out>] [--check] [--spectrograms <dir>]

Standard library and ffmpeg / ffprobe only.
"""
import argparse
import hashlib
import json
import math
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.request
from array import array
from pathlib import Path
from urllib.parse import urlparse

ALLOWED_LICENCES = {"CC0-1.0", "PDM-1.0", "US-Gov-PD"}
RATE = 44100
MAX_PEAK_DB = -0.1   # the loudest peak a render may reach: no limiter, so a gain that exceeds it is an error
LEVEL_FILTER = "dynaudnorm=f=100:g=3:m=100"

REPO = Path(__file__).resolve().parents[2]
MANIFEST = Path(__file__).resolve().parent / "sources.json"
ASSETS_ROOT = REPO / "unity" / "Assets" / "LaisseLeLisse" / "Audio"
CACHE = REPO / "refs" / "audio-src"

_FFMPEG = ["ffmpeg", "-hide_banner", "-nostdin", "-y"]


def _run(cmd, **kw):
    r = subprocess.run(cmd, capture_output=True, **kw)
    if r.returncode != 0:
        raise RuntimeError(f"{cmd[0]} failed: {r.stderr.decode(errors='replace')[-800:]}")
    return r


def load_manifest(path: Path) -> dict:
    with open(path, encoding="utf-8") as f:
        m = json.load(f)
    m.setdefault("sources", [])
    m.setdefault("assets", [])
    return m


# ---------------------------------------------------------------- sources

def _sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def _cached(source: dict, cache: Path):
    if not cache.is_dir():
        return []
    return sorted(f for f in cache.glob(source["id"] + ".*") if not f.name.endswith(".part"))


def check(manifest: dict, assets_root: Path, cache: Path) -> list:
    problems = []
    sources = {}
    for s in manifest.get("sources", []):
        sources[s["id"]] = s
        if s.get("licence") not in ALLOWED_LICENCES:
            problems.append(f"source {s['id']}: licence {s.get('licence')!r} is not one of "
                            f"{sorted(ALLOWED_LICENCES)}")
        want = s.get("sha256", "").lower()
        decode = s.get("decode")
        url_ext = _url_ext(s)
        for f in _cached(s, cache):
            if decode:
                # a preview: the download (the url's extension) is kept beside the decoded file; only the decoded one carries the pin
                if f.suffix == "." + decode and want and _sha256(f) != want:
                    problems.append(f"source {s['id']}: decoded file {f.name} does not match its sha256")
                continue
            if f.suffix != url_ext:
                problems.append(f"source {s['id']}: cached file {f.name} has not the extension of its url ({url_ext}): "
                                f"it was decoded or converted by hand; declare \"decode\": \"wav\" on the source, or fetch the original")
            if want and _sha256(f) != want:
                problems.append(f"source {s['id']}: cached file {f.name} does not match its sha256")
    used = {a.get("source") for a in manifest.get("assets", [])}
    for s in manifest.get("sources", []):
        if s["id"] in used and not s.get("sha256", ""):
            problems.append(f"{s['id']}: no sha256 pinned")
    seen = set()
    for a in manifest.get("assets", []):
        out = a["out"]
        if a.get("source") not in sources:
            problems.append(f"asset {out}: unknown source {a.get('source')!r}")
        if out in seen:
            problems.append(f"asset {out}: listed twice")
        seen.add(out)
        if not (assets_root / out).is_file():
            problems.append(f"asset {out}: file is missing under {assets_root}")
    return problems


def _url_ext(source: dict) -> str:
    return Path(urlparse(source["url"]).path).suffix or ".bin"


def _download(source: dict, part: Path) -> None:
    req = urllib.request.Request(source["url"], headers={"User-Agent": "Mozilla/5.0"})
    with urllib.request.urlopen(req, timeout=120) as r, open(part, "wb") as f:
        shutil.copyfileobj(r, f)


def _fetch_decoded(source: dict, cache: Path) -> Path:
    """A source with "decode": "wav": the url serves something else (a Freesound preview, an MP3); the download goes to
    <id>.<the url's extension>, plain `ffmpeg -i` decodes it to <id>.wav beside it, and the DECODED file is the one the sha256 pins."""
    want = source.get("sha256", "").lower()
    kind = source["decode"]
    if kind != "wav":
        raise ValueError(f"source {source['id']}: unknown decode {kind!r} (only \"wav\")")
    dest = cache / (source["id"] + "." + kind)
    if dest.is_file():
        got = _sha256(dest)
        if want and got != want:
            raise ValueError(f"source {source['id']}: cached decoded file {dest.name} does not match its sha256")
        if not want:
            print(f"{source['id']}: sha256 {got} of the decoded file (not pinned: paste it into the manifest)")
        return dest
    ext = _url_ext(source)
    cache.mkdir(parents=True, exist_ok=True)
    raw = cache / (source["id"] + ext)
    if raw.suffix == dest.suffix:
        raise ValueError(f"source {source['id']}: its url is already a .{kind}: drop the decode key")
    part = cache / (source["id"] + ".part")
    try:
        if not raw.is_file():
            _download(source, part)
            part.replace(raw)
        _run(_FFMPEG + ["-i", str(raw), "-f", kind, str(part)])
        got = _sha256(part)
        if want and got != want:
            raise ValueError(f"source {source['id']}: the decoded file {dest.name} (decoded from {raw.name}) does not match its sha256")
        if not want:
            print(f"{source['id']}: sha256 {got} of the decoded file (not pinned: paste it into the manifest)")
        part.replace(dest)
    finally:
        if part.exists():
            part.unlink()
    return dest


def fetch(source: dict, cache: Path) -> Path:
    if source.get("decode"):
        return _fetch_decoded(source, cache)
    want = source.get("sha256", "").lower()
    have = _cached(source, cache)
    if have:
        got = _sha256(have[0])
        if want and got != want:
            raise ValueError(f"source {source['id']}: cached {have[0].name} does not match its sha256")
        if not want:
            print(f"{source['id']}: sha256 {got} (not pinned: paste it into the manifest)")
        return have[0]
    ext = _url_ext(source)
    cache.mkdir(parents=True, exist_ok=True)
    dest = cache / (source["id"] + ext)
    part = cache / (source["id"] + ext + ".part")
    try:
        _download(source, part)
        got = _sha256(part)
        if want and got != want:
            raise ValueError(f"source {source['id']}: downloaded file does not match its sha256")
        if not want:
            print(f"{source['id']}: sha256 {got} (not pinned: paste it into the manifest)")
        part.replace(dest)
    finally:
        if part.exists():
            part.unlink()
    return dest


# ---------------------------------------------------------------- measuring

def _probe(path: Path):
    r = _run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries",
              "stream=channels,sample_rate", "-of", "json", str(path)])
    s = json.loads(r.stdout)["streams"][0]
    return int(s["channels"]), int(s["sample_rate"])


def read_samples(path: Path, all_channels: bool = False):
    """Decode to s16 at the file's own rate and channel count. Returns (channels, rate, samples):
    the first channel only, or interleaved when all_channels."""
    channels, rate = _probe(path)
    r = _run(["ffmpeg", "-v", "error", "-nostdin", "-i", str(path), "-f", "s16le", "-c:a", "pcm_s16le", "-"])
    a = array("h")
    a.frombytes(r.stdout[: len(r.stdout) // 2 * 2])
    if sys.byteorder == "big":
        a.byteswap()
    samples = list(a) if all_channels else list(a[::channels])
    return channels, rate, samples


def measure_lufs(path: Path) -> float:
    r = _run(["ffmpeg", "-hide_banner", "-nostdin", "-nostats", "-i", str(path), "-af", "ebur128", "-f", "null", "-"])
    text = r.stderr.decode(errors="replace")
    summary = text[text.rfind("Summary:"):]
    m = re.findall(r"\bI:\s+(-?[\d.]+|-inf)\s+LUFS", summary)
    if not m:
        raise RuntimeError("no loudness in ebur128 output")
    return float(m[-1])


def peak_db(path: Path) -> float:
    r = _run(["ffmpeg", "-hide_banner", "-nostdin", "-nostats", "-i", str(path), "-af", "astats=measure_perchannel=none",
              "-f", "null", "-"])
    text = r.stderr.decode(errors="replace")
    m = re.findall(r"Peak level dB:\s+(-?[\d.]+|-inf)", text)
    if not m:
        raise RuntimeError("no peak in astats output")
    return float(m[-1])


def seam_jump(path: Path) -> float:
    """|x[0] - x[-1]| over the largest step between neighbours inside the file (first channel)."""
    _, _, x = read_samples(path)
    biggest = max(abs(x[i + 1] - x[i]) for i in range(len(x) - 1))
    return abs(x[0] - x[-1]) / max(biggest, 1)


def short_term_spread_db(path: Path, window: float = 1.0) -> float:
    _, rate, x = read_samples(path)
    n = int(rate * window)
    levels = []
    for i in range(0, len(x) - n + 1, n):
        ms = sum(v * v for v in x[i:i + n]) / n
        levels.append(10 * math.log10(max(ms, 1e-3) / (32768.0 ** 2)))
    return max(levels) - min(levels)


def spectrogram(path: Path, png: Path) -> None:
    png.parent.mkdir(parents=True, exist_ok=True)
    _run(["ffmpeg", "-v", "error", "-nostdin", "-y", "-i", str(path), "-lavfi",
          "showspectrumpic=s=1600x600:legend=1", str(png)])


# ---------------------------------------------------------------- rendering

def _duration(path: Path) -> float:
    r = _run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(path)])
    return float(r.stdout.decode().strip())


def _have_encoder(name: str) -> bool:
    r = subprocess.run(["ffmpeg", "-hide_banner", "-encoders"], capture_output=True)
    return re.search(rf"\s{name}\s", r.stdout.decode()) is not None


def _encode_args(out: Path, channels: int):
    """Codec arguments and the channel count actually written."""
    if out.suffix == ".wav":
        return ["-c:a", "pcm_s16le"], channels
    if out.suffix == ".ogg":
        if _have_encoder("libvorbis"):
            return ["-c:a", "libvorbis", "-q:a", "6"], channels
        # This ffmpeg has no libvorbis: the native encoder is experimental, stereo only, bitrate-based.
        if channels != 2:
            raise ValueError(f"{out.name}: this ffmpeg has no libvorbis and its native Vorbis encoder "
                             f"writes stereo only, so {channels} channel(s) cannot be written")
        return ["-c:a", "vorbis", "-strict", "-2", "-b:a", "192k"], 2
    raise ValueError(f"unsupported output type {out.suffix}")


def _pre_filters(asset: dict) -> list:
    f = [f"aresample={RATE}", f"aformat=sample_fmts=fltp:channel_layouts={'mono' if asset['channels'] == 1 else 'stereo'}"]
    if asset.get("highpass"):
        f.append(f"highpass=f={asset['highpass']}")
    if asset.get("lowpass"):
        f.append(f"lowpass=f={asset['lowpass']}")
    return f


def _linear_gain(asset: dict, raw: Path, gain: float, peak: float) -> float:
    """The one linear gain, or ValueError: a silent segment, or a gain that would put the peak above MAX_PEAK_DB."""
    if not math.isfinite(gain) or not math.isfinite(peak):
        raise ValueError(f"{asset['out']}: source segment is silent")
    if peak + gain > MAX_PEAK_DB:
        raise ValueError(f"{asset['out']}: the gain for its target would need a peak of {peak + gain:.1f} dBFS "
                         f"(limit {MAX_PEAK_DB} dBFS); the plan has no limiter, so lower the target or choose "
                         f"another segment")
    return gain


def render(asset: dict, src: Path, out: Path) -> None:
    recipe = asset["recipe"]
    seconds = float(asset["seconds"])
    start = float(asset.get("start", 0.0))
    codec, channels = _encode_args(out, asset["channels"])
    out.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as td:
        raw = Path(td) / "raw.wav"
        if recipe == "loop":
            cf = float(asset["crossfade"])
            if not 0 < cf < seconds:
                raise ValueError(f"{asset['out']}: crossfade {cf} s must be above 0 and below the loop's "
                                 f"{seconds} s")
            need = start + seconds + cf
            if _duration(src) < need - 0.01:
                raise ValueError(f"{asset['out']}: source is {_duration(src):.2f} s, the loop needs {need:.2f} s")
            chain = _pre_filters(asset)
            if asset.get("level"):
                chain.append(asset.get("levelFilter") or LEVEL_FILTER)
            graph = (f"[0:a]{','.join(chain)},asplit=3[a][b][c];"
                     f"[a]atrim=0:{cf},asetpts=PTS-STARTPTS[head];"
                     f"[b]atrim={cf}:{seconds},asetpts=PTS-STARTPTS[body];"
                     f"[c]atrim={seconds}:{seconds + cf},asetpts=PTS-STARTPTS[tail];"
                     f"[tail][head]acrossfade=d={cf}:c1=qsin:c2=qsin[x];"
                     f"[body][x]concat=n=2:v=0:a=1[o]")
            _run(_FFMPEG + ["-ss", str(start), "-t", str(seconds + cf), "-i", str(src),
                            "-filter_complex", graph, "-map", "[o]", "-c:a", "pcm_f32le", str(raw)])
            gain = _linear_gain(asset, raw, float(asset["lufs"]) - measure_lufs(raw), peak_db(raw))
        elif recipe == "cut":
            need = start + seconds
            if _duration(src) < need - 0.01:
                raise ValueError(f"{asset['out']}: source is {_duration(src):.2f} s, the cut needs {need:.2f} s")
            fi, fo = float(asset.get("fadeIn", 0.0)), float(asset.get("fadeOut", 0.0))
            chain = _pre_filters(asset)
            if fi > 0:
                chain.append(f"afade=t=in:st=0:d={fi}")
            if fo > 0:
                chain.append(f"afade=t=out:st={max(seconds - fo, 0)}:d={fo}")
            _run(_FFMPEG + ["-ss", str(start), "-t", str(seconds), "-i", str(src),
                            "-af", ",".join(chain), "-c:a", "pcm_f32le", str(raw)])
            peak = peak_db(raw)
            gain = _linear_gain(asset, raw, float(asset["peakDb"]) - peak, peak)
        else:
            raise ValueError(f"unknown recipe {recipe!r}")
        _run(_FFMPEG + ["-i", str(raw), "-af", f"volume={gain:.4f}dB", "-ar", str(RATE), "-ac", str(channels),
                        "-t", f"{seconds}", *codec, str(out)])


# ---------------------------------------------------------------- command line

def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--only", help="render only the assets whose out contains this text")
    ap.add_argument("--check", action="store_true", help="render nothing; exit 1 listing the problems")
    ap.add_argument("--spectrograms", type=Path, help="also write one spectrogram PNG per rendered asset here")
    args = ap.parse_args(argv)

    manifest = load_manifest(MANIFEST)
    if args.check:
        problems = check(manifest, ASSETS_ROOT, CACHE)
        for p in problems:
            print(p)
        return 1 if problems else 0

    sources = {s["id"]: s for s in manifest["sources"]}
    todo = [a for a in manifest["assets"] if not args.only or args.only in a["out"]]
    if args.only and not todo:
        print(f"no asset matches {args.only}")
        return 1
    for a in todo:
        src = fetch(sources[a["source"]], CACHE)
        out = ASSETS_ROOT / a["out"]
        render(a, src, out)
        print(f"{a['out']}  {_duration(out):.2f} s  {measure_lufs(out):.1f} LUFS  {peak_db(out):.1f} dBFS")
        if args.spectrograms:
            spectrogram(out, args.spectrograms / (a["out"].replace("/", "_") + ".png"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
