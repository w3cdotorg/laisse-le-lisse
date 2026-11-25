using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>The byte-level hashing the shell golden tests share (generators 100 and 101).</summary>
    internal static class ShellGoldenHash
    {
        /// <summary>
        /// The shape's plain arrays are the contract (no ToMesh: a shell has no blend shape and Unity computes its tangents).
        /// <paramref name="includeMottle"/> appends ShellLook.Mottle, added after generator 100: false keeps generator 100's hashes as they were. Every caller says it: a later generator's test that forgot would silently leave a look field out.
        /// </summary>
        internal static string HashOf(FoundModel model, FoundTextureData texture, bool includeMottle)
        {
            var shape = model.Shape;
            Assert.That(shape.SmoothDeltaVertices, Is.Null);
            Assert.That(shape.SmoothDeltaNormals, Is.Null);
            var look = (ShellLook)model.Look;

            var bytes = new List<byte>();
            AppendShape(bytes, shape);
            Append(bytes, (int)look.Palette.Species);
            Append(bytes, look.Outer); Append(bytes, look.Band); Append(bytes, look.Inner); Append(bytes, look.Inner2);
            Append(bytes, look.BandPhase); Append(bytes, look.RibJitter);
            if (includeMottle) Append(bytes, look.Mottle);
            Append(bytes, texture.Albedo);
            Append(bytes, texture.WetAlbedo);
            Append(bytes, texture.Inner);
            Append(bytes, texture.Normal);
            Append(bytes, texture.Mask);
            bytes.AddRange(texture.Relief);
            return Sha256Hex(bytes);
        }

        /// <summary>The shape's plain arrays and scalars, in the order the shell hashes have always had (a drift hash reuses it).</summary>
        internal static void AppendShape(List<byte> bytes, FoundShape shape)
        {
            Append(bytes, shape.Vertices);
            Append(bytes, shape.Normals);
            Append(bytes, shape.Uv);
            foreach (int t in shape.Triangles) Append(bytes, t);
            Append(bytes, shape.Size.x); Append(bytes, shape.Size.y); Append(bytes, shape.Size.z);
            Append(bytes, shape.RestOffset);
            bytes.Add(shape.ShowsItsTop ? (byte)1 : (byte)0);
        }

        /// <summary>
        /// One palette's fields in the canonical order of generator 100's tables hash. With <paramref name="withGenerator101Fields"/> the
        /// nine fields generator 101 added follow (the order of its tables hash). Generator 100's bytes are exactly the false case.
        /// </summary>
        internal static void AppendPalette(List<byte> bytes, ShellPalette p, bool withGenerator101Fields)
        {
            Append(bytes, (int)p.Species); Append(bytes, (int)p.Form);
            Append(bytes, p.OuterHex); Append(bytes, p.BandHex); Append(bytes, p.InnerHex);
            Append(bytes, p.Ribs); Append(bytes, p.RibStrength); Append(bytes, p.Rings); Append(bytes, p.RingStrength);
            bytes.Add(p.BandsAround ? (byte)1 : (byte)0);
            Append(bytes, p.Nacre);
            Append(bytes, p.ChalkSmoothMin); Append(bytes, p.ChalkSmoothMax); Append(bytes, p.InnerSmooth);
            Append(bytes, p.WetValue); Append(bytes, p.WetSaturation);
            if (!withGenerator101Fields) return;
            Append(bytes, p.BandStrength); Append(bytes, p.RingRelief);
            bytes.Add(p.InnerEdgeAtRim ? (byte)1 : (byte)0);
            Append(bytes, p.Mottle); Append(bytes, p.MottleHex ?? "");
            Append(bytes, p.Holes); Append(bytes, p.HoleAngle); Append(bytes, p.Spots);
            bytes.Add(p.Slit ? (byte)1 : (byte)0);
        }

        /// <summary>
        /// Which way up each cap species lies, for seeds 1..400 on Grève du Soir: one character per build ('u' when the mean vertex y is
        /// above 0, the dome up; 'd' otherwise), the species' strings joined in the order given. The chance of lying bowl up is a
        /// threshold on a draw in the generator, which no other hash sees.
        /// </summary>
        internal static string WayUp(IShellGenerator gen, int version, params ShellSpecies[] species)
        {
            var sb = new StringBuilder();
            foreach (var sp in species)
                for (int seed = 1; seed <= 400; seed++)
                    sb.Append(DomeUp(gen.BuildSpecies(new FoundKey(seed, version, Beach.GreveDuSoir), sp).Shape) ? 'u' : 'd');
            return sb.ToString();
        }

        internal static bool DomeUp(FoundShape shape)
        {
            float sum = 0f;
            foreach (var v in shape.Vertices) sum += v.y;
            return sum / shape.Vertices.Length > 0f;
        }

        internal static string Sha256OfText(string text)
        {
            using var sha = SHA256.Create();
            var digest = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            var hex = new StringBuilder(digest.Length * 2);
            foreach (byte b in digest) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }

        internal static string Sha256Hex(List<byte> bytes)
        {
            using var sha = SHA256.Create();
            var digest = sha.ComputeHash(bytes.ToArray());
            var hex = new StringBuilder(digest.Length * 2);
            foreach (byte b in digest) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }

        internal static void Append(List<byte> bytes, string value)
        {
            var utf8 = Encoding.UTF8.GetBytes(value);
            Append(bytes, utf8.Length);
            bytes.AddRange(utf8);
        }

        internal static void Append(List<byte> bytes, string[] values)
        {
            Append(bytes, values.Length);
            foreach (var v in values) Append(bytes, v);
        }

        internal static void Append(List<byte> bytes, float value) => bytes.AddRange(BitConverter.GetBytes(value));
        internal static void Append(List<byte> bytes, int value) => bytes.AddRange(BitConverter.GetBytes(value));

        internal static void Append(List<byte> bytes, Vector3[] values)
        {
            foreach (var v in values) { Append(bytes, v.x); Append(bytes, v.y); Append(bytes, v.z); }
        }

        internal static void Append(List<byte> bytes, Vector2[] values)
        {
            foreach (var v in values) { Append(bytes, v.x); Append(bytes, v.y); }
        }

        internal static void Append(List<byte> bytes, Color32[] values)
        {
            foreach (var c in values) { bytes.Add(c.r); bytes.Add(c.g); bytes.Add(c.b); bytes.Add(c.a); }
        }

        internal static void Append(List<byte> bytes, Color c) { Append(bytes, c.r); Append(bytes, c.g); Append(bytes, c.b); Append(bytes, c.a); }
    }
}
