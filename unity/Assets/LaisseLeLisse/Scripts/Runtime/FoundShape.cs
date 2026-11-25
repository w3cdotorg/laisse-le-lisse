using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A mesh not yet made: plain arrays a generator fills on any thread. <see cref="ToMesh"/> turns it into a Unity
    /// Mesh on the main thread, with the same calls in the same order the pebble generators always made (the golden
    /// hashes cover the tangents Unity computes).
    /// </summary>
    public sealed class FoundShape
    {
        public string Name;
        public Vector3[] Vertices, Normals;
        public Vector2[] Uv;
        public int[] Triangles;
        /// <summary>Both null: no "Smooth" blend shape.</summary>
        public Vector3[] SmoothDeltaVertices, SmoothDeltaNormals;
        /// <summary>Extent of <see cref="Vertices"/>, computed with the arrays; what mesh.bounds.size gives.</summary>
        public Vector3 Size;
        /// <summary>Metres from the origin down to where the thing touches what it lies on, in its rest pose. Hashed by ShellGoldenTests (a shell's is part of generator 100's contract); not by the stone golden test.</summary>
        public float RestOffset;
        /// <summary>True: in the hand, what faced the sky is turned toward the eye (a shell, too thin to be held edge-on). False for a pebble. Hashed by ShellGoldenTests; not by the stone golden test.</summary>
        public bool ShowsItsTop;

        /// <summary>Main thread only: creates a UnityEngine.Object.</summary>
        public Mesh ToMesh()
        {
            var mesh = new Mesh { name = Name };
            mesh.SetVertices(Vertices);
            mesh.SetTriangles(Triangles, 0);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uv);
            mesh.RecalculateTangents();
            if (SmoothDeltaVertices != null) mesh.AddBlendShapeFrame("Smooth", 100f, SmoothDeltaVertices, SmoothDeltaNormals, null);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
