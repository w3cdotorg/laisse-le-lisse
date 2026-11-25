using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>Growing arrays of one mesh: pure, no Unity object.</summary>
    public sealed class MeshBuffer
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector2> Uv = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>Appends a vertex and returns its index.</summary>
        public int Add(Vector3 position, Vector3 normal, Vector2 uv)
        {
            Vertices.Add(position); Normals.Add(normal); Uv.Add(uv);
            return Vertices.Count - 1;
        }

        public void Triangle(int a, int b, int c) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); }

        public void Clear() { Vertices.Clear(); Normals.Clear(); Uv.Clear(); Triangles.Clear(); }
    }
}
