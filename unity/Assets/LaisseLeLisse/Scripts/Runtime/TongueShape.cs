using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The tongue's resting form (plan 27): pure functions of t (0 at the root, 1 at the tip) and a builder of the skinned mesh. Lengths in
    /// metres. The front is defined by the distance from the tip, so it does not stretch with <see cref="Length"/> (the extra length is plain
    /// body at the root, never in view). Target measures by eye from photographs, 2026-11-24: 4.4 cm wide at the widest, 1.8 cm thick at the
    /// blade (2 at the root) thinning to 0.7 cm at 1 cm from the tip, a broad round tip, a median groove on the top.
    /// </summary>
    public static class TongueShape
    {
        public const float Length = 0.16f;   // 12 cm let the root's open end into the frame at the top of a big stone (2026-11-24); the rest is body nobody sees
        public const int Bones = 26, Rings = 80, Segments = 32;
        public const float WidestHalfWidth = 0.022f;   // 4.4 cm: put out, a tongue is narrower than at rest; 5 cm read too wide beside the thumb (by eye, 2026-11-24)

        // By eye, 2026-11-24 (metres from the tip).
        const float WidestAt = 0.030f, EasedAt = 0.060f, EasedShare = 0.9f;       // widest here; 0.9 of it from EasedAt to the root
        const float ThickRoot = 0.010f, ThickAtBlade = 0.009f, ThickAtTip = 0.0035f;
        const float BladeAt = 0.045f, ThickRootAt = 0.060f, ThickTipAt = 0.010f;   // the blade's thickness here, the root's from there back, the cap's start
        const float GrooveDepth = 0.002f, GrooveFullAt = 0.036f, GrooveGoneAt = 0.018f, GrooveSigma = 0.2f;   // two soft lobes, not a scratch on a board
        const float Exponent = 2.3f, UndersideFlat = 0.8f, MinSpread = 0.5f, MaxSpread = 2f;

        static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        /// <summary>Half the width at <paramref name="metresFromTip"/>: an elliptic cap to the widest, then easing back to 0.9 of it.</summary>
        public static float HalfWidthAt(float metresFromTip)
        {
            float d = metresFromTip;
            if (d <= 0f) return 0f;
            if (d < WidestAt) { float q = 1f - d / WidestAt; return WidestHalfWidth * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)); }
            return WidestHalfWidth * (1f - (1f - EasedShare) * Smooth((d - WidestAt) / (EasedAt - WidestAt)));
        }

        /// <summary>Half the thickness at <paramref name="metresFromTip"/>: 0.010 on the body, easing to 0.009 at 45 mm, 0.0035 at 10 mm, a rounded end.</summary>
        public static float HalfThicknessAt(float metresFromTip)
        {
            float d = metresFromTip;
            if (d <= 0f) return 0f;
            if (d >= ThickRootAt) return ThickRoot;
            if (d >= BladeAt) return Mathf.Lerp(ThickAtBlade, ThickRoot, Smooth((d - BladeAt) / (ThickRootAt - BladeAt)));
            if (d >= ThickTipAt) return Mathf.Lerp(ThickAtTip, ThickAtBlade, Smooth((d - ThickTipAt) / (BladeAt - ThickTipAt)));
            float q = 1f - d / ThickTipAt;
            return ThickAtTip * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q));
        }

        /// <summary>The median groove's depth on the top at <paramref name="metresFromTip"/>, x across -1 (left edge) to 1 (right edge).</summary>
        public static float GrooveAt(float metresFromTip, float x)
        {
            if (Mathf.Abs(x) >= 1f || metresFromTip <= GrooveGoneAt) return 0f;
            float along = Smooth((metresFromTip - GrooveGoneAt) / (GrooveFullAt - GrooveGoneAt));
            return GrooveDepth * along * Mathf.Exp(-x * x / (2f * GrooveSigma * GrooveSigma));
        }

        public static float HalfWidth(float t) => HalfWidthAt((1f - t) * Length);
        public static float HalfThickness(float t) => HalfThicknessAt((1f - t) * Length);
        public static float Groove(float t, float x) => GrooveAt((1f - t) * Length, x);

        /// <summary>The section at t spread by <paramref name="spread"/> (clamped 0.5 to 2): wider and flatter, the area held.</summary>
        public static void Section(float t, float spread, out float halfWidth, out float halfThickness)
        {
            spread = Mathf.Clamp(spread, MinSpread, MaxSpread);
            halfWidth = HalfWidth(t) * spread;
            halfThickness = HalfThickness(t) / spread;
        }

        /// <summary>The outline of the section at t: x across, y up (+y the top). Angle 0 the right edge, pi/2 the top, pi the left edge.</summary>
        public static Vector2 SectionPoint(float t, float angle, float spread)
        {
            Section(t, spread, out float hw, out float ht);
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle), p = 2f / Exponent;
            float x = hw * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), p);
            float y = ht * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), p);
            if (s > 0f) { if (hw > 0f) y -= Groove(t, x / hw); }
            else if (s < 0f) y *= UndersideFlat;
            return new Vector2(x, y);
        }

        /// <summary>
        /// The mesh, in the root bone's space (z 0 at the root, +z toward the tip), skinned to <see cref="Bones"/> bones with origins every
        /// Length / Bones along z and no rotation. Winding: Unity's front face is clockwise and its normal is cross(b - a, c - a) of the
        /// component formula; at ring r, segment 0 (the right edge, +x) the quad (a = (r,0), b = (r+1,0), c = (r,1)) gives cross(b - a, c - a)
        /// = (-dz * d, 0, 0), inward; so the triangles are (a, c, b) and (b, c, d), whose cross is +x there. The tests check the normals out.
        /// </summary>
        public static Mesh Build()
        {
            int S = Segments + 1, R = Rings + 1;
            var verts = new Vector3[R * S];
            var uvs = new Vector2[R * S];
            var weights = new BoneWeight[R * S];
            float spacing = Length / Bones;
            for (int r = 0; r < R; r++)
            {
                float t = (float)r / Rings, z = t * Length;
                float f = z / spacing;
                int bi = Mathf.Min(Mathf.FloorToInt(f), Bones - 1);
                BoneWeight bw = default;
                if (bi >= Bones - 1) { bw.boneIndex0 = Bones - 1; bw.weight0 = 1f; }
                else { float w1 = Mathf.Clamp01(f - bi); bw.boneIndex0 = bi; bw.weight0 = 1f - w1; bw.boneIndex1 = bi + 1; bw.weight1 = w1; }
                for (int s = 0; s < S; s++)
                {
                    float a = (float)s / Segments * 2f * Mathf.PI;
                    Vector2 p = SectionPoint(t, a, 1f);
                    verts[r * S + s] = new Vector3(p.x, p.y, z);
                    uvs[r * S + s] = new Vector2((float)s / Segments, t);
                    weights[r * S + s] = bw;
                }
            }
            var tris = new int[Rings * Segments * 6];
            int k = 0;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Segments; s++)
                {
                    int a = r * S + s, b = (r + 1) * S + s, c = a + 1, d = b + 1;
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            var bind = new Matrix4x4[Bones];
            for (int i = 0; i < Bones; i++) bind[i] = Matrix4x4.Translate(new Vector3(0f, 0f, -i * spacing));
            var mesh = new Mesh { name = "Tongue" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int r = 0; r < R; r++)
            {
                Vector3 avg = normals[r * S] + normals[r * S + S - 1];
                avg = avg.sqrMagnitude > 1e-12f ? avg.normalized : normals[r * S];
                normals[r * S] = avg; normals[r * S + S - 1] = avg;
            }
            for (int s = 0; s < S; s++) normals[(R - 1) * S + s] = Vector3.forward;   // the last ring is one point: it looks along the tongue (left alone, each of its vertices took one face's normal: a fan)
            mesh.normals = normals;
            mesh.boneWeights = weights;
            mesh.bindposes = bind;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
