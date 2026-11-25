"""Tests of the audio asset tool. Synthetic sources only, in a temporary directory."""
import contextlib
import hashlib
import io
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))

import build_audio
from build_audio import (_have_encoder, check, fetch, main, measure_lufs, peak_db, read_samples, render,
                         seam_jump, short_term_spread_db)

FFMPEG = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y"]


def asset(**over):
    a = {"out": "a.wav", "source": "s", "recipe": "loop", "start": 0.0, "seconds": 10.0,
         "crossfade": 2.0, "level": False, "highpass": 0, "lowpass": 0, "lufs": -26.0, "channels": 1}
    a.update(over)
    return a


def source(**over):
    s = {"id": "s", "title": "", "author": "", "page": "https://example.org", "url": "https://example.org/x.wav",
         "licence": "CC0-1.0", "sha256": "a" * 64, "previewOnly": False}
    s.update(over)
    return s


class BuildAudioTests(unittest.TestCase):
    def setUp(self):
        self._td = tempfile.TemporaryDirectory()
        self.addCleanup(self._td.cleanup)
        self.tmp = Path(self._td.name)
        self._n = 0

    def lavfi(self, graph, channels=1):
        self._n += 1
        p = self.tmp / f"src{self._n}.wav"
        subprocess.run(FFMPEG + ["-f", "lavfi", "-i", graph, "-ar", "44100", "-ac", str(channels),
                                 "-c:a", "pcm_s16le", str(p)], check=True)
        return p

    def seconds(self, path):
        channels, rate, samples = read_samples(path, all_channels=True)
        return len(samples) / channels / rate

    def test_loop_is_seamless_and_exact(self):
        # 30 s of a 220 Hz sine whose amplitude ramps 0.2 -> 0.8. Over 20 s the sine makes a whole number
        # of cycles, so only a start that is not on a cycle boundary (2.0011) makes a plain cut jump.
        src = self.lavfi("sine=f=220:d=30,volume='0.2+0.02*t':eval=frame")
        plain = self.tmp / "plain.wav"
        subprocess.run(FFMPEG + ["-ss", "2.0011", "-t", "20", "-i", str(src), "-c:a", "pcm_s16le", str(plain)],
                       check=True)
        self.assertGreater(seam_jump(plain), 1.5)  # the premise: a plain cut does jump
        render(asset(start=2.0011, seconds=20.0, crossfade=3.0), src, self.tmp / "a.wav")
        self.assertAlmostEqual(self.seconds(self.tmp / "a.wav"), 20.0, delta=0.02)
        self.assertLessEqual(seam_jump(self.tmp / "a.wav"), 1.5)

    def test_loop_samples_continue_across_the_join(self):
        src = self.lavfi("anoisesrc=color=white:d=30:amplitude=0.3:seed=7")
        out = self.tmp / "j.wav"
        start, seconds, cf = 2.0, 10.0, 2.0
        render(asset(out="j.wav", start=start, seconds=seconds, crossfade=cf), src, out)
        _, rate, s = read_samples(src)
        _, _, loop = read_samples(out)
        a, c, n = int(start * rate), int(cf * rate), int((seconds - cf) * rate)
        self.assertAlmostEqual(len(loop), int(seconds * rate), delta=2)
        body = s[a + c:a + c + n]
        gain = sum(x * y for x, y in zip(loop[:n], body)) / sum(y * y for y in body)
        # the body is the source from start+crossfade on, times one constant gain
        self.assertLess(max(abs(loop[i] - gain * body[i]) for i in range(n)), 2.0)
        # the last sample continues into the first as the source's samples do
        self.assertLess(abs(loop[-1] - gain * s[a + c - 1]), 3.0)
        # half way through the crossfade both ends weigh sqrt(1/2) (equal power)
        m = c // 2
        want = gain * 0.70710678 * (s[a + int(seconds * rate) + m] + s[a + m])
        self.assertLess(abs(loop[n + m] - want), 3.0)

    def test_level_flattens_a_wave_rhythm(self):
        src = self.lavfi("anoisesrc=color=pink:d=40,volume='0.15+0.12*sin(2*PI*t/8)':eval=frame")
        self.assertGreater(short_term_spread_db(src), 8.0)
        out = self.tmp / "l.wav"
        render(asset(out="l.wav", start=0.0, seconds=30.0, crossfade=4.0, level=True), src, out)
        self.assertLess(short_term_spread_db(out), 4.0)

    def test_lufs_target_is_met(self):
        src = self.lavfi("anoisesrc=color=pink:d=20:amplitude=0.5")
        out = self.tmp / "lufs.wav"
        render(asset(out="lufs.wav", seconds=10.0, crossfade=2.0, lufs=-26.0), src, out)
        self.assertLessEqual(abs(measure_lufs(out) - (-26.0)), 1.0)

    def test_stereo_stays_stereo_and_mono_is_mono(self):
        src = self.lavfi("anoisesrc=color=pink:d=15", channels=2)
        st, mo = self.tmp / "st.wav", self.tmp / "mo.wav"
        render(asset(out="st.wav", channels=2), src, st)
        render(asset(out="mo.wav", channels=1), src, mo)
        self.assertEqual(read_samples(st, all_channels=True)[0], 2)
        self.assertEqual(read_samples(mo, all_channels=True)[0], 1)

    def test_cut_peaks_and_fades(self):
        src = self.lavfi("anoisesrc=color=white:d=2:amplitude=0.5:seed=3")
        out = self.tmp / "c.wav"
        render({"out": "c.wav", "source": "s", "recipe": "cut", "start": 0.5, "seconds": 0.2,
                "fadeIn": 0.002, "fadeOut": 0.03, "peakDb": -6.0, "channels": 1}, src, out)
        self.assertLessEqual(abs(peak_db(out) + 6.0), 0.5)
        _, _, x = read_samples(out)

        def rms(v):
            return (sum(i * i for i in v) / len(v)) ** 0.5
        middle = rms(x[1500:6000])
        self.assertLess(rms(x[:8]), 0.15 * middle)    # faded in: fadeIn=0 would give about 1.0
        self.assertLess(rms(x[-8:]), 0.15 * middle)

    def test_cut_past_the_end_of_the_source_is_refused(self):
        src = self.lavfi("anoisesrc=color=white:d=2:amplitude=0.5")
        with self.assertRaises(ValueError):
            render({"out": "c.wav", "source": "s", "recipe": "cut", "start": 1.9, "seconds": 0.5,
                    "fadeIn": 0.002, "fadeOut": 0.03, "peakDb": -6.0, "channels": 1}, src, self.tmp / "c.wav")

    def test_a_target_that_needs_clipping_is_refused(self):
        # quiet pink noise with a 0.9 click each second: -20 LUFS needs a gain that puts the click over 0 dBFS
        src = self.lavfi("anoisesrc=color=pink:d=20:amplitude=0.01[n];"
                         "aevalsrc='0.9*lt(mod(t,1),0.0005)':d=20[c];[n][c]amix=inputs=2:normalize=0")
        with self.assertRaises(ValueError) as cm:
            render(asset(out="Beds/loud.wav", start=0.0, seconds=10.0, crossfade=2.0, lufs=-20.0), src,
                   self.tmp / "loud.wav")
        self.assertIn("Beds/loud.wav", str(cm.exception))
        self.assertRegex(str(cm.exception), r"\d+\.\d dBFS")

    def test_a_silent_segment_is_refused(self):
        src = self.lavfi("anullsrc=r=44100:cl=mono,atrim=0:20")
        with self.assertRaisesRegex(ValueError, "x.wav: source segment is silent"):
            render(asset(out="x.wav", seconds=10.0, crossfade=2.0), src, self.tmp / "x.wav")
        with self.assertRaisesRegex(ValueError, "y.wav: source segment is silent"):
            render({"out": "y.wav", "source": "s", "recipe": "cut", "start": 0.5, "seconds": 0.2,
                    "fadeIn": 0.0, "fadeOut": 0.0, "peakDb": -6.0, "channels": 1}, src, self.tmp / "y.wav")

    def test_a_crossfade_outside_zero_and_seconds_is_refused(self):
        src = self.lavfi("anoisesrc=color=pink:d=30:amplitude=0.3")
        for cf in (0.0, -1.0, 10.0, 12.0):
            with self.subTest(crossfade=cf), self.assertRaises(ValueError):
                render(asset(seconds=10.0, crossfade=cf), src, self.tmp / "z.wav")

    def test_mono_ogg_is_refused_when_only_the_stereo_native_encoder_exists(self):
        if _have_encoder("libvorbis"):
            self.skipTest("libvorbis writes mono: nothing to refuse")
        src = self.lavfi("anoisesrc=color=pink:d=15:amplitude=0.3")
        with self.assertRaises(ValueError):
            render(asset(out="m.ogg", channels=1), src, self.tmp / "m.ogg")

    def test_level_filter_replaces_the_default(self):
        src = self.lavfi("anoisesrc=color=pink:d=40,volume='0.15+0.12*sin(2*PI*t/8)':eval=frame")
        kept, flat = self.tmp / "kept.wav", self.tmp / "flat.wav"
        render(asset(out="kept.wav", start=0.0, seconds=30.0, crossfade=4.0, level=True, levelFilter="anull"),
               src, kept)
        render(asset(out="flat.wav", start=0.0, seconds=30.0, crossfade=4.0, level=True), src, flat)
        self.assertGreater(short_term_spread_db(kept), 8.0)
        self.assertLess(short_term_spread_db(flat), 4.0)

    def test_ogg_output_decodes_to_the_same_length(self):
        src = self.lavfi("anoisesrc=color=pink:d=30", channels=2)
        out = self.tmp / "b.ogg"
        render(asset(out="b.ogg", seconds=20.0, crossfade=3.0, channels=2), src, out)
        self.assertAlmostEqual(self.seconds(out), 20.0, delta=0.05)

    def test_check_rejects_a_licence_that_is_not_public_domain(self):
        root = self.tmp / "root"
        root.mkdir()
        (root / "a.wav").write_bytes(b"x")
        m = {"sources": [source(id="bad-one", licence="CC-BY-4.0")], "assets": [asset(source="bad-one")]}
        problems = check(m, root, self.tmp / "cache")
        self.assertEqual(len(problems), 1)
        self.assertIn("bad-one", problems[0])

    def test_check_rejects_an_asset_without_its_source_and_a_duplicate_out(self):
        root = self.tmp / "root"
        root.mkdir()
        (root / "a.wav").write_bytes(b"x")
        m = {"sources": [source()], "assets": [asset(source="nowhere"), asset(source="s"), asset(source="s")]}
        problems = check(m, root, self.tmp / "cache")
        self.assertTrue(any("nowhere" in p for p in problems), problems)
        self.assertTrue(any("a.wav" in p and "twice" in p for p in problems), problems)
        self.assertEqual(check({"sources": [source()], "assets": [asset()]}, root, self.tmp / "cache"), [])

    def test_check_reports_a_missing_out_file_and_a_cache_with_a_wrong_hash(self):
        root = self.tmp / "root"
        cache = self.tmp / "cache"
        root.mkdir()
        cache.mkdir()
        (cache / "s.wav").write_bytes(b"hello")
        m = {"sources": [source(sha256="0" * 64)], "assets": [asset()]}
        problems = check(m, root, cache)
        self.assertEqual(len(problems), 2, problems)

    def test_fetch_refuses_a_wrong_sha256(self):
        f = self.tmp / "remote.wav"
        f.write_bytes(b"not really audio")
        cache = self.tmp / "cache"
        with self.assertRaises(ValueError):
            fetch(source(url=f.as_uri(), sha256="0" * 64), cache)
        self.assertEqual(list(cache.glob("*")), [])


    def remote(self, content=b"not really audio"):
        f = self.tmp / "remote.wav"
        f.write_bytes(content)
        return f

    def test_fetch_with_the_right_hash(self):
        f = self.remote()
        cache = self.tmp / "cache"
        got = fetch(source(url=f.as_uri(), sha256=hashlib.sha256(f.read_bytes()).hexdigest()), cache)
        self.assertEqual(got, cache / "s.wav")
        self.assertEqual(got.read_bytes(), f.read_bytes())
        self.assertEqual(list(cache.glob("*.part")), [])

    def test_sha256_comparison_ignores_case(self):
        f = self.remote()
        cache = self.tmp / "cache"
        upper = hashlib.sha256(f.read_bytes()).hexdigest().upper()
        self.assertEqual(fetch(source(url=f.as_uri(), sha256=upper), cache), cache / "s.wav")
        fetch(source(url=f.as_uri(), sha256=upper), cache)   # cached branch
        root = self.tmp / "root"
        root.mkdir()
        (root / "a.wav").write_bytes(b"x")
        self.assertEqual(check({"sources": [source(sha256=upper)], "assets": [asset()]}, root, cache), [])

    def test_a_leftover_part_file_is_not_a_cached_source(self):
        f = self.remote()
        cache = self.tmp / "cache"
        cache.mkdir()
        (cache / "s.wav.part").write_bytes(b"half a download")
        root = self.tmp / "root"
        root.mkdir()
        (root / "a.wav").write_bytes(b"x")
        self.assertEqual(check({"sources": [source(sha256="0" * 64)], "assets": [asset()]}, root, cache), [])
        got = fetch(source(url=f.as_uri(), sha256=""), cache)
        self.assertEqual(got.name, "s.wav")
        self.assertEqual(got.read_bytes(), f.read_bytes())

    def test_an_unpinned_source_is_reported_by_check_and_printed_by_fetch(self):
        f = self.remote()
        root = self.tmp / "root"
        root.mkdir()
        (root / "a.wav").write_bytes(b"x")
        problems = check({"sources": [source(sha256="")], "assets": [asset()]}, root, self.tmp / "cache")
        self.assertEqual(problems, ["s: no sha256 pinned"])
        # an unpinned source no asset uses is not a problem
        self.assertEqual(check({"sources": [source(sha256="")], "assets": []}, root, self.tmp / "cache"), [])
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            got = fetch(source(url=f.as_uri(), sha256=""), self.tmp / "cache")
        self.assertTrue(got.is_file())
        self.assertIn(hashlib.sha256(f.read_bytes()).hexdigest(), buf.getvalue())

    # ---- sources that are previews: "decode": "wav" (an MP3 url whose pinned hash is that of the WAV decoded from it)

    def mp3(self):
        """A short MP3 made with lavfi in the temp dir; the case is skipped, cleanly, when this ffmpeg cannot encode MP3."""
        if not _have_encoder("libmp3lame"):
            self.skipTest("this ffmpeg has no MP3 encoder (libmp3lame): the decode cases are not run here")
        p = self.tmp / "remote.mp3"
        subprocess.run(FFMPEG + ["-f", "lavfi", "-i", "sine=frequency=440:duration=0.5", "-ar", "44100", "-ac", "1", str(p)], check=True)
        return p

    def decoded_hash(self, mp3_path):
        out = self.tmp / "ref.wav"
        subprocess.run(FFMPEG + ["-i", str(mp3_path), str(out)], check=True)   # plain ffmpeg -i, as the reviewer reproduced the pins
        return hashlib.sha256(out.read_bytes()).hexdigest()

    def test_a_decode_source_is_fetched_decoded_and_accepted(self):
        f = self.mp3()
        cache = self.tmp / "cache"
        src = source(url=f.as_uri(), sha256=self.decoded_hash(f), decode="wav")
        got = fetch(src, cache)
        self.assertEqual(got, cache / "s.wav")
        self.assertEqual(hashlib.sha256(got.read_bytes()).hexdigest(), src["sha256"])
        self.assertTrue((cache / "s.mp3").is_file(), "the download stays beside the decoded file")
        self.assertEqual(list(cache.glob("*.part")), [])
        again = fetch(src, cache)   # a cache that holds the decoded file with the right hash is used as it is
        self.assertEqual(again, got)
        (cache / "s.mp3").unlink()
        self.assertEqual(fetch(src, cache), got, "the decoded file alone is enough")
        root = self.tmp / "root"
        root.mkdir()
        (root / "a.wav").write_bytes(b"x")
        (cache / "s.mp3").write_bytes(b"the raw download, never hashed")
        self.assertEqual(check({"sources": [src], "assets": [asset()]}, root, cache), [], "check accepts both files")

    def test_a_decode_source_with_a_wrong_hash_names_the_decoded_file(self):
        f = self.mp3()
        cache = self.tmp / "cache"
        with self.assertRaises(ValueError) as e:
            fetch(source(url=f.as_uri(), sha256="0" * 64, decode="wav"), cache)
        self.assertIn("s.wav", str(e.exception))
        self.assertIn("decoded", str(e.exception))
        self.assertFalse((cache / "s.wav").exists(), "a decoded file that does not match is not left to be trusted")

    def test_check_reports_a_cached_extension_that_is_not_the_urls_unless_decode_is_declared(self):
        root = self.tmp / "root"
        cache = self.tmp / "cache"
        root.mkdir()
        cache.mkdir()
        (root / "a.wav").write_bytes(b"x")
        (cache / "s.wav").write_bytes(b"hello")
        digest = hashlib.sha256(b"hello").hexdigest()
        plain = source(url="https://example.org/x.mp3", sha256=digest)
        problems = check({"sources": [plain], "assets": [asset()]}, root, cache)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("s.wav", problems[0])
        self.assertIn(".mp3", problems[0])
        declared = dict(plain, decode="wav")
        self.assertEqual(check({"sources": [declared], "assets": [asset()]}, root, cache), [])

    def test_main_reports_an_only_that_matches_nothing(self):
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            code = main(["--only", "no-such-asset"])
        self.assertEqual(code, 1)
        self.assertIn("no asset matches no-such-asset", buf.getvalue())

    def test_main_prints_the_probed_duration_without_decoding_the_output(self):
        src = self.lavfi("anoisesrc=color=pink:d=15:amplitude=0.3")
        m = self.tmp / "sources.json"
        m.write_text('{"sources": [{"id": "s", "licence": "CC0-1.0", "sha256": "", "url": "%s"}], '
                     '"assets": [{"out": "t.wav", "source": "s", "recipe": "loop", "start": 0.0, "seconds": 8.0, '
                     '"crossfade": 2.0, "level": false, "highpass": 0, "lowpass": 0, "lufs": -26.0, '
                     '"channels": 1}]}' % src.as_uri())
        buf = io.StringIO()
        with mock.patch.object(build_audio, "MANIFEST", m), \
                mock.patch.object(build_audio, "ASSETS_ROOT", self.tmp / "out"), \
                mock.patch.object(build_audio, "CACHE", self.tmp / "cache"), \
                mock.patch.object(build_audio, "read_samples", side_effect=AssertionError("decoded")), \
                contextlib.redirect_stdout(buf):
            code = main([])
        self.assertEqual(code, 0)
        self.assertRegex(buf.getvalue(), r"t\.wav  8\.0\d s")


if __name__ == "__main__":
    unittest.main()
