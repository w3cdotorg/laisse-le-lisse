using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The bright-star catalogue (Sky/Stars.bytes, written by tools/sky/build_sky.py): ASCII "LLLS", int32 version 1,
    /// int32 count, then count records of five little-endian float32 (x, y, z, V magnitude, B-V), brightest first.
    /// </summary>
    public sealed class StarCatalog
    {
        const int HeaderBytes = 12, RecordBytes = 20;

        public int Count { get; private set; }
        /// <summary>Equatorial unit vectors. Read-only by convention.</summary>
        public Vector3[] Direction = new Vector3[0];
        public float[] Magnitude = new float[0];
        public float[] ColorIndex = new float[0];

        public static StarCatalog Empty { get; } = new StarCatalog();

        /// <summary>Throws <see cref="FormatException"/> naming what is wrong.</summary>
        public static StarCatalog Parse(byte[] bytes)
        {
            if (bytes == null) throw new FormatException("Stars: the bytes are null");
            if (bytes.Length < HeaderBytes) throw new FormatException("Stars: too short for a header (" + bytes.Length + " bytes)");
            if (bytes[0] != 'L' || bytes[1] != 'L' || bytes[2] != 'L' || bytes[3] != 'S') throw new FormatException("Stars: wrong magic, not LLLS");
            var version = BitConverter.ToInt32(bytes, 4);
            if (version != 1) throw new FormatException("Stars: version " + version + ", expected 1");
            var count = BitConverter.ToInt32(bytes, 8);
            if (count < 0) throw new FormatException("Stars: negative count " + count);
            if (bytes.Length != HeaderBytes + (long)RecordBytes * count)
                throw new FormatException("Stars: length " + bytes.Length + " does not fit " + count + " stars (expected " + (HeaderBytes + (long)RecordBytes * count) + ")");

            var c = new StarCatalog { Count = count, Direction = new Vector3[count], Magnitude = new float[count], ColorIndex = new float[count] };
            for (var i = 0; i < count; i++)
            {
                var o = HeaderBytes + RecordBytes * i;
                var x = BitConverter.ToSingle(bytes, o); var y = BitConverter.ToSingle(bytes, o + 4); var z = BitConverter.ToSingle(bytes, o + 8);
                var mag = BitConverter.ToSingle(bytes, o + 12); var bv = BitConverter.ToSingle(bytes, o + 16);
                if (!Finite(x) || !Finite(y) || !Finite(z) || !Finite(mag) || !Finite(bv)) throw new FormatException("Stars: star " + i + " has a non-finite number");
                var d = new Vector3(x, y, z);
                if (Mathf.Abs(d.magnitude - 1f) > 1e-3f) throw new FormatException("Stars: star " + i + " direction is not a unit vector (length " + d.magnitude + ")");
                if (i > 0 && mag < c.Magnitude[i - 1]) throw new FormatException("Stars: magnitudes not ascending at star " + i);
                c.Direction[i] = d; c.Magnitude[i] = mag; c.ColorIndex[i] = bv;
            }
            return c;
        }

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
    }
}
