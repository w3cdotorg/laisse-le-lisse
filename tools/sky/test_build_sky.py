"""Tests of the sky asset tool. Synthetic data only, in a temporary directory.
The EXR round trip is skipped when the OpenEXR package is not installed."""
import contextlib
import gzip
import hashlib
import io
import math
import struct
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))

import build_sky
from build_sky import (blur_wrap, box_half, check_source, pack_stars, parse_catalogue, parse_line, unit_vector,
                       unpack_stars)

try:
    import OpenEXR  # noqa: F401
    HAVE_EXR = True
except ImportError:
    HAVE_EXR = False

# Real lines of the catalogue, cut after the B-V column (byte 114).
HR1 = "   1          BD+44 4550      3 36042          46           000001.1+444022000509.9+451345114.44-16.88 6.70  +0.07 +0.08"
HR92 = "  92 NOVA 1572                                     B Cas                                                                                                                                            *"
SIRIUS = "2491  9Alp CMaBD-16 1591  48915151881 257I   5423           064044.6-163444064508.9-164258227.22-08.88-1.46   0.00 -0.05"


def line(ra="064508.9", dec="-164258", v=" 6.00", bv=" 0.50"):
    """A synthetic catalogue line: coordinates at bytes 76-90, V at 103-107, B-V at 110-114."""
    s = [" "] * 120
    def put(col, text):
        s[col - 1:col - 1 + len(text)] = list(text)
    put(76, ra)
    put(84, dec)
    put(103, v)
    put(110, bv)
    return "".join(s).rstrip()


class StarTests(unittest.TestCase):
    def test_sirius(self):
        ra, dec, v, bv = parse_line(SIRIUS)
        self.assertAlmostEqual(ra, 6 + 45 / 60 + 8.9 / 3600, places=6)
        self.assertAlmostEqual(dec, -(16 + 42 / 60 + 58 / 3600), places=6)
        self.assertAlmostEqual(v, -1.46)
        self.assertAlmostEqual(bv, 0.00)

    def test_positive_declination(self):
        ra, dec, v, bv = parse_line(HR1)
        self.assertAlmostEqual(ra, 0 + 5 / 60 + 9.9 / 3600, places=6)
        self.assertAlmostEqual(dec, 45 + 13 / 60 + 45 / 3600, places=6)
        self.assertAlmostEqual(v, 6.70)
        self.assertAlmostEqual(bv, 0.07)

    def test_declination_between_zero_and_minus_one_keeps_its_sign(self):
        ra, dec, v, bv = parse_line(line(dec="-003011"))   # HR 2's: minus zero degrees
        self.assertAlmostEqual(dec, -(30 / 60 + 11 / 3600), places=6)
        x, y, z = unit_vector(6.0, -30.0)
        self.assertAlmostEqual(y, -0.5, places=6)

    def test_no_coordinates_is_skipped(self):
        self.assertIsNone(parse_line(HR92))
        self.assertIsNone(parse_line(""))

    def test_blank_vmag_is_skipped_and_blank_bv_is_065(self):
        self.assertIsNone(parse_line(line(v="     ")))
        self.assertEqual(parse_line(line(bv="     "))[3], 0.65)
        self.assertEqual(parse_line(line(bv="")), parse_line(line(bv="     ")))

    def test_unit_vector(self):
        for got, want in ((unit_vector(6, 0), (0, 0, 1)), (unit_vector(0, 0), (1, 0, 0)),
                          (unit_vector(3.3, 90), (0, 1, 0)), (unit_vector(12, 0), (-1, 0, 0))):
            for g, w in zip(got, want):
                self.assertAlmostEqual(g, w, places=9)

    def test_catalogue_sorted_by_magnitude_stable(self):
        lines = [line(v=" 3.00", bv=" 0.10"), HR92, line(v="-1.00", bv=" 0.20"),
                 line(v=" 3.00", bv=" 0.30"), line(v=" 0.50", bv=" 0.40")]
        stars = parse_catalogue(lines)
        self.assertEqual(len(stars), 4)
        self.assertEqual([round(s[3], 2) for s in stars], [-1.0, 0.5, 3.0, 3.0])
        self.assertEqual([round(s[4], 2) for s in stars], [0.2, 0.4, 0.1, 0.3])  # ties in catalogue order

    def test_binary_round_trip(self):
        stars = parse_catalogue([SIRIUS, HR1, HR92, line(bv="")])
        data = pack_stars(stars)
        self.assertEqual(data[:4], b"LLLS")
        self.assertEqual(struct.unpack("<ii", data[4:12]), (1, 3))
        self.assertEqual(len(data), 12 + 20 * 3)
        back = unpack_stars(data)
        self.assertEqual(len(back), 3)
        for a, b in zip(stars, back):
            for x, y in zip(a, b):
                self.assertAlmostEqual(x, y, places=5)
        self.assertAlmostEqual(back[0][3], -1.46, places=5)

    def test_unpack_refuses_garbage(self):
        data = pack_stars(parse_catalogue([SIRIUS]))
        with self.assertRaises(ValueError):
            unpack_stars(b"XXXX" + data[4:])
        with self.assertRaises(ValueError):
            unpack_stars(data[:-1])


class MapTests(unittest.TestCase):
    def test_box_half_keeps_mean_and_halves_shape(self):
        rng = np.random.default_rng(1)
        img = rng.random((8, 16, 3)).astype(np.float32)
        out = box_half(img)
        self.assertEqual(out.shape, (4, 8, 3))
        self.assertAlmostEqual(float(out.mean()), float(img.mean()), places=5)
        self.assertAlmostEqual(float(out[0, 0, 0]), float(img[:2, :2, 0].mean()), places=6)

    def test_blur_keeps_constant_and_wraps(self):
        flat = np.full((16, 32, 3), 0.7, np.float32)
        self.assertTrue(np.allclose(blur_wrap(flat, 2.0), 0.7, atol=1e-5))
        col = np.zeros((16, 32, 3), np.float32)
        col[:, 0, :] = 1.0
        out = blur_wrap(col, 1.5)
        self.assertGreater(float(out[8, -1, 0]), 0.05)   # leaks to the last column
        self.assertAlmostEqual(float(out.sum()), float(col.sum()), places=3)

    def test_blur_sphere_keeps_constant_wraps_and_widens_toward_the_poles(self):
        flat = np.full((32, 64, 3), 0.7, np.float32)
        self.assertTrue(np.allclose(build_sky.blur_sphere(flat, 2.0), 0.7, atol=1e-4))
        col = np.zeros((32, 64, 3), np.float32)
        col[:, 0, :] = 1.0
        out = build_sky.blur_sphere(col, 1.5)
        self.assertGreater(float(out[16, -1, 0]), 0.05)                      # leaks to the last column
        self.assertGreater(float(out[1, 8, 0]), 10.0 * float(out[16, 8, 0]))  # near the pole the same angle is many more columns
        self.assertAlmostEqual(float(out[16].sum()), float(col[16].sum()), places=2)
        self.assertTrue(np.array_equal(build_sky.blur_sphere(col, 0), col))

    def test_soften_smooths_the_faint_sky_and_keeps_the_bright_band(self):
        rng = np.random.default_rng(4)
        img = np.empty((64, 128, 3), np.float32)
        img[:, :64] = 0.01 + 0.01 * rng.random((64, 64, 1))     # faint and grainy
        img[:, 64:] = 0.5 + 0.3 * rng.random((64, 64, 1))       # bright and grainy
        out = build_sky.soften(img)
        faint_in, faint_out = float(img[24:40, 16:48].std()), float(out[24:40, 16:48].std())
        bright_in, bright_out = float(img[24:40, 80:112].std()), float(out[24:40, 80:112].std())
        self.assertLess(faint_out, 0.25 * faint_in)
        self.assertGreater(bright_out / bright_in, 2.0 * faint_out / faint_in)
        self.assertGreaterEqual(float(out.min()), 0.0)
        self.assertAlmostEqual(float(out[24:40, 16:48].mean()), float(img[24:40, 16:48].mean()), places=3)

    def test_blur_zero_is_identity(self):
        img = np.random.default_rng(2).random((4, 8, 3)).astype(np.float32)
        self.assertTrue(np.array_equal(blur_wrap(img, 0), img))

    @unittest.skipUnless(HAVE_EXR, "OpenEXR is not installed")
    def test_exr_round_trip(self):
        with tempfile.TemporaryDirectory() as td:
            p = Path(td) / "a.exr"
            img = np.random.default_rng(3).random((8, 16, 3)).astype(np.float32)
            build_sky.write_exr(p, img)
            back = build_sky.read_exr(p)
            self.assertEqual(back.shape, (8, 16, 3))
            self.assertTrue(np.allclose(back, img, atol=1e-3))


class SourceTests(unittest.TestCase):
    def setUp(self):
        self._td = tempfile.TemporaryDirectory()
        self.addCleanup(self._td.cleanup)
        self.tmp = Path(self._td.name)

    def src(self, content=b"hello"):
        (self.tmp / "x.bin").write_bytes(content)
        return {"id": "x", "file": "x.bin", "sha256": hashlib.sha256(b"hello").hexdigest()}

    def test_good_hash_passes(self):
        self.assertEqual(check_source(self.src(), self.tmp), self.tmp / "x.bin")

    def test_wrong_hash_is_refused(self):
        with self.assertRaisesRegex(ValueError, "sha256"):
            check_source(self.src(b"tampered"), self.tmp)

    def test_missing_file_says_fetch(self):
        with self.assertRaisesRegex(FileNotFoundError, "fetch"):
            check_source({"id": "y", "file": "y.bin", "sha256": "0" * 64}, self.tmp)

    def test_fetch_refuses_wrong_hash_and_keeps_nothing(self):
        s = {"id": "x", "file": "x.bin", "url": "http://invalid.example/x.bin", "sha256": "0" * 64}
        def fake(source, part):
            Path(part).write_bytes(b"hello")
        orig = build_sky._download
        build_sky._download = fake
        try:
            with self.assertRaisesRegex(ValueError, "sha256"):
                build_sky.fetch(s, self.tmp)
        finally:
            build_sky._download = orig
        self.assertFalse((self.tmp / "x.bin").exists())
        self.assertEqual(list(self.tmp.iterdir()), [])

    def test_stars_command_refuses_wrong_hash(self):
        gz = self.tmp / "bsc5.dat.gz"
        gz.write_bytes(gzip.compress(SIRIUS.encode()))
        manifest = {"sources": [{"id": "bsc5", "file": "bsc5.dat.gz", "sha256": "0" * 64}]}
        with self.assertRaisesRegex(ValueError, "sha256"):
            build_sky.build_stars(manifest, self.tmp, self.tmp / "Stars.bytes")
        manifest["sources"][0]["sha256"] = hashlib.sha256(gz.read_bytes()).hexdigest()
        with contextlib.redirect_stdout(io.StringIO()):
            n = build_sky.build_stars(manifest, self.tmp, self.tmp / "Stars.bytes")
        self.assertEqual(n, 1)


if __name__ == "__main__":
    unittest.main()
