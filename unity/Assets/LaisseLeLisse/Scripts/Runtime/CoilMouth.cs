using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Where a coiled shell opens, read from its mesh (mesh-local, as the vertices are). The arrays of <see cref="ShellCoil"/> are a grid of
    /// <see cref="ShellCoil.TubeSteps"/> + 1 columns by rows: the apex pole row, the tube rings, then <see cref="ShellCoil.MouthRings"/> rings
    /// that shrink to the hollow's point (the last row, one point repeated). The last tube ring is the mouth. <c>ShellKernel.Finish</c> only
    /// translates and <c>FoundShape.ToMesh</c> keeps the order, so a view's mesh reads the same as its shape.
    /// </summary>
    public readonly struct CoilMouth
    {
        public readonly Vector3 Centre, Out;
        public readonly float Radius;

        public CoilMouth(Vector3 centre, Vector3 outward, float radius) { Centre = centre; Out = outward; Radius = radius; }

        /// <summary>
        /// False unless the vertices are a coil's grid: a multiple of TubeSteps + 1 with at least 1 + 2 + MouthRings rows, whose first row is one
        /// point (the apex) and last row too (the hollow's point). Centre: the mean of the mouth ring's first TubeSteps vertices (the last column
        /// repeats the first); Out: from the hollow's point to the Centre (the spiral's tangent); Radius: the mean distance of the ring from the Centre.
        /// </summary>
        public static bool TryOf(Vector3[] vertices, out CoilMouth mouth)
        {
            mouth = default;
            int cols = ShellCoil.TubeSteps + 1;
            if (vertices == null || vertices.Length % cols != 0) return false;
            int rows = vertices.Length / cols;
            if (rows < 1 + 2 + ShellCoil.MouthRings) return false;
            if (!OnePoint(vertices, 0, cols) || !OnePoint(vertices, (rows - 1) * cols, cols)) return false;   // a pebble that happens to fit the count
            int ring = (rows - 1 - ShellCoil.MouthRings) * cols;
            var centre = Vector3.zero;
            for (int k = 0; k < ShellCoil.TubeSteps; k++) centre += vertices[ring + k];
            centre /= ShellCoil.TubeSteps;
            var outward = centre - vertices[(rows - 1) * cols];
            if (outward.sqrMagnitude < 1e-14f) return false;
            float radius = 0f;
            for (int k = 0; k < ShellCoil.TubeSteps; k++) radius += (vertices[ring + k] - centre).magnitude;
            radius /= ShellCoil.TubeSteps;
            if (!(radius > 0f)) return false;
            mouth = new CoilMouth(centre, outward.normalized, radius);
            return true;
        }

        static bool OnePoint(Vector3[] v, int first, int count)
        {
            for (int k = 1; k < count; k++) if ((v[first + k] - v[first]).sqrMagnitude > 1e-12f) return false;
            return true;
        }
    }
}
