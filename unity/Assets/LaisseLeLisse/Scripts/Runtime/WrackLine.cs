using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse
{
    /// <summary>The strand of a tide: every piece (weed and sticks) of <see cref="WrackComposer"/> in one mesh on the sand. Rebuilt with each tide.</summary>
    [ExecuteAlways]   // EditMode calls OnDestroy only for these: the mesh must not leak there
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WrackLine : MonoBehaviour
    {
        public const float Lift = 0.002f;   // above the sand: no z-fighting, no shadow acne

        readonly List<WrackPiece> pieces = new List<WrackPiece>();
        readonly List<DriftSpot> drift = new List<DriftSpot>();
        readonly MeshBuffer scratch = new MeshBuffer();
        Mesh mesh;

        public WrackPath Path { get; private set; }
        public IReadOnlyList<WrackPiece> Pieces => pieces;
        /// <summary>Where this tide's drift things lie; empty before the first Build. Not in the mesh.</summary>
        public IReadOnlyList<DriftSpot> Drift => drift;
        public int TriangleCount { get; private set; }

        /// <summary>Lays the strand of this tide; replaces the one before (its mesh is destroyed).</summary>
        public void Build(Beach beach, int seed, System.Func<Vector3, bool> forbidden)
        {
            var tide = WrackComposer.Compose(beach, seed, forbidden);
            Build(tide.Path, tide.Pieces, tide.Drift);
        }

        /// <summary>Lays these pieces as they are (tests build a single piece through it); the drift, if given, is only kept.</summary>
        internal void Build(WrackPath path, IReadOnlyList<WrackPiece> laid, IReadOnlyList<DriftSpot> spots = null)
        {
            Clear();
            Path = path;
            for (int i = 0; i < laid.Count; i++) pieces.Add(laid[i]);
            if (spots != null) for (int i = 0; i < spots.Count; i++) drift.Add(spots[i]);
            if (pieces.Count == 0) return;

            var all = new MeshBuffer();
            foreach (var piece in pieces)
            {
                scratch.Clear();
                WrackShapes.Append(scratch, piece.Kind, piece.Length, piece.Seed, piece.Variant);
                var rotation = Quaternion.Euler(0f, piece.Yaw, 0f);
                var offset = piece.Position + Vector3.up * Lift;
                float centreSand = SandRelief.Height(piece.Position.x, piece.Position.z);
                int first = all.Vertices.Count;
                for (int i = 0; i < scratch.Vertices.Count; i++)
                {
                    var v = rotation * scratch.Vertices[i] + offset;
                    v.y += SandRelief.Height(v.x, v.z) - centreSand;   // each vertex follows the sloping sand: a long piece lies level on it, not on a plane
                    all.Add(v, rotation * scratch.Normals[i], scratch.Uv[i]);   // normals stay: the slope is 3 %
                }
                foreach (int index in scratch.Triangles) all.Triangles.Add(first + index);
            }
            if (all.Triangles.Count == 0) return;

            // No tangents on purpose: the material has no normal map. Adding one (or a detail map) needs mesh.RecalculateTangents().
            mesh = new Mesh { name = "Wrack" };
            if (all.Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(all.Vertices);
            mesh.SetNormals(all.Normals);
            mesh.SetUVs(0, all.Uv);
            mesh.SetTriangles(all.Triangles, 0);
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            TriangleCount = all.Triangles.Count / 3;
        }

        public void Clear()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null) filter.sharedMesh = null;
            if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            mesh = null;
            pieces.Clear();
            drift.Clear();
            Path = default;
            TriangleCount = 0;
        }

        public bool Blocks(Vector3 point) => WrackComposer.Blocks(pieces, point);

        void OnDestroy() => Clear();
    }
}
