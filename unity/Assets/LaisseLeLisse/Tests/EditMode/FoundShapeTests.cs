using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class FoundShapeTests
    {
        static FoundShape Tetra(bool withDeltas)
        {
            var v = new[] { new Vector3(0, 0, 0), new Vector3(0.02f, 0, 0), new Vector3(0, 0.03f, 0), new Vector3(0, 0, 0.05f) };
            var n = new[] { Vector3.back, Vector3.right, Vector3.up, Vector3.forward };
            return new FoundShape
            {
                Name = "Tetra",
                Vertices = v,
                Normals = n,
                Uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) },
                Triangles = new[] { 0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3 },
                SmoothDeltaVertices = withDeltas ? new[] { Vector3.zero, new Vector3(-0.001f, 0, 0), Vector3.zero, Vector3.zero } : null,
                SmoothDeltaNormals = withDeltas ? new Vector3[4] : null,
                Size = new Vector3(0.02f, 0.03f, 0.05f),
            };
        }

        [Test]
        public void APebble_RestsAtFortyFiveHundredthsOfItsHeight()
        {
            var model = FoundGenerators.Get(3).Build(new FoundKey(42, 3, Beach.CriqueAuMole));
            Assert.That(model.Shape.RestOffset, Is.EqualTo(0.45f * model.Shape.Size.y).Within(1e-7f));
            Assert.That(model.Shape.RestOffset, Is.GreaterThan(0f));
        }

        [Test]
        public void ToMesh_CarriesEveryArray()
        {
            var shape = Tetra(true);
            var mesh = shape.ToMesh();
            try
            {
                Assert.That(mesh.name, Is.EqualTo("Tetra"));
                Assert.That(mesh.vertexCount, Is.EqualTo(4));
                Assert.That(mesh.GetTriangles(0).Length, Is.EqualTo(12));
                Assert.That(mesh.uv.Length, Is.EqualTo(4));
                Assert.That(mesh.normals.Length, Is.EqualTo(4));
                Assert.That(mesh.tangents.Length, Is.EqualTo(4));
                Assert.That(mesh.blendShapeCount, Is.EqualTo(1));
                Assert.That(mesh.GetBlendShapeName(0), Is.EqualTo("Smooth"));
                Assert.That((mesh.bounds.size - shape.Size).magnitude, Is.LessThan(1e-6f));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void ToMesh_WithoutDeltas_HasNoBlendShape()
        {
            var mesh = Tetra(false).ToMesh();
            try { Assert.That(mesh.blendShapeCount, Is.EqualTo(0)); }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void APebble_DoesNotShowItsTop()
        {
            Assert.That(FoundGenerators.Get(3).Build(new FoundKey(42, 3, Beach.CriqueAuMole)).Shape.ShowsItsTop, Is.False);
        }
    }
}
