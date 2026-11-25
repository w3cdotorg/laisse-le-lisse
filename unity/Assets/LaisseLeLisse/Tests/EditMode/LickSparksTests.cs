using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class LickSparksTests
    {
        GameObject go;
        Material material;

        [TearDown]
        public void TearDown()
        {
            if (go != null)
            {
                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) Object.DestroyImmediate(mf.sharedMesh);
                Object.DestroyImmediate(go);
            }
            if (material != null) Object.DestroyImmediate(material);
            go = null; material = null;
        }

        LickSparks New()
        {
            go = new GameObject("Thing");
            material = new Material(Shader.Find("HDRP/Unlit"));
            var s = go.AddComponent<LickSparks>();
            s.Material = material;
            s.Ensure();
            return s;
        }

        [Test]
        public void Brightness_RisesTwinklesAndEnds()
        {
            Assert.That(LickSparks.Brightness(0f, 10f, 0.3f), Is.EqualTo(0f));
            Assert.That(LickSparks.Brightness(-1f, 10f, 0.3f), Is.EqualTo(0f));
            Assert.That(LickSparks.Brightness(10f, 10f, 0.3f), Is.EqualTo(0f));
            Assert.That(LickSparks.Brightness(11f, 10f, 0.3f), Is.EqualTo(0f));
            float early = LickSparks.Brightness(0.1f, 10f, 0.3f), later = LickSparks.Brightness(0.3f, 10f, 0.3f);
            Assert.That(early, Is.GreaterThan(0f));
            Assert.That(early, Is.LessThan(later), "it rises over the first 0.3 s");
            float min = 2f, max = -1f;
            for (float t = 1f; t < 3f; t += 0.02f) { float b = LickSparks.Brightness(t, 100f, 0.5f); min = Mathf.Min(min, b); max = Mathf.Max(max, b); Assert.That(b, Is.InRange(0f, 1f)); }
            Assert.That(max - min, Is.GreaterThan(0.1f), "it twinkles");
            Assert.That(LickSparks.Brightness(9.9f, 10f, 0.3f), Is.LessThan(0.05f), "a straight fade to the end");
        }

        [Test]
        public void Add_SpacesTheSparks_AndStopsAtTheMost()
        {
            var s = New();
            Assert.That(s.Add(Vector3.zero, Vector3.up, 0f, 1), Is.True);
            Assert.That(s.Add(new Vector3(LickSparks.MinSpacingMetres * 0.5f, 0f, 0f), Vector3.up, 0f, 2), Is.False, "too near");
            Assert.That(s.Add(new Vector3(LickSparks.MinSpacingMetres * 2f, 0f, 0f), Vector3.up, 0f, 3), Is.True);
            Assert.That(s.Alive, Is.EqualTo(2));
            for (int i = 0; i < 40; i++) s.Add(new Vector3(0.1f + i * 0.05f, 0f, 0f), Vector3.up, 0f, i);
            Assert.That(s.Alive, Is.EqualTo(LickSparks.Max));
            Assert.That(s.Add(new Vector3(9f, 0f, 0f), Vector3.up, 0f, 99), Is.False, "full");
            Assert.That(s.enabled, Is.True);
        }

        [Test]
        public void Add_IsTheSameForTheSameSeed()
        {
            var a = New();
            a.Add(new Vector3(0.01f, 0f, 0f), Vector3.up, 0f, 7);
            a.Add(new Vector3(0.03f, 0f, 0f), Vector3.up, 0f, 8);
            a.Tick(2f, new Vector3(0f, 1f, 0f));
            var va = (Vector3[])go.GetComponentInChildren<MeshFilter>().sharedMesh.vertices.Clone();
            var meshA = go.GetComponentInChildren<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go); Object.DestroyImmediate(meshA); Object.DestroyImmediate(material);
            var b = New();
            b.Add(new Vector3(0.01f, 0f, 0f), Vector3.up, 0f, 7);
            b.Add(new Vector3(0.03f, 0f, 0f), Vector3.up, 0f, 8);
            b.Tick(2f, new Vector3(0f, 1f, 0f));
            var vb = go.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;
            Assert.That(vb, Is.EqualTo(va));
        }

        [Test]
        public void Tick_EndsEachSparkAtItsLife_AndDisablesItselfWhenNoneIsLeft()
        {
            var s = New();
            s.Add(Vector3.zero, Vector3.up, 0f, 1);
            s.Add(new Vector3(0.05f, 0f, 0f), Vector3.up, 0f, 2);
            var eye = new Vector3(0f, 1f, 0f);
            s.Tick(LickSparks.MinSeconds * 0.5f, eye);
            Assert.That(s.Alive, Is.EqualTo(2));
            s.Tick(LickSparks.MaxSeconds + 1f, eye);
            Assert.That(s.Alive, Is.EqualTo(0));
            Assert.That(s.enabled, Is.False);
            Assert.That(go.GetComponentInChildren<MeshRenderer>().enabled, Is.False);
            var v = go.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;
            Assert.That(v[0], Is.EqualTo(v[1]), "unused quads are degenerate");
            Assert.That(v[0], Is.EqualTo(v[3]));
        }

        [Test]
        public void Tick_TurnsTheQuadsToTheEye()
        {
            var s = New();
            s.Add(new Vector3(0.02f, 0f, 0f), Vector3.right, 0f, 5);
            var eye = new Vector3(0.3f, 0.4f, -0.2f);
            s.Tick(1f, eye);
            var v = go.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;
            var n = Vector3.Cross(v[1] - v[0], v[2] - v[0]).normalized;
            var centre = (v[0] + v[1] + v[2] + v[3]) * 0.25f;
            var toEye = (eye - centre).normalized;
            Assert.That(Mathf.Abs(Vector3.Angle(n, toEye)) < 1f || Mathf.Abs(Vector3.Angle(-n, toEye)) < 1f, Is.True, "the quad faces the eye");
            Assert.That((v[1] - v[0]).magnitude, Is.GreaterThan(0f));
        }

        [Test]
        public void Clear_IsSafeBeforeEnsure()
        {
            go = new GameObject("Thing");
            var s = go.AddComponent<LickSparks>();
            Assert.DoesNotThrow(() => s.Clear());
            Assert.That(s.Alive, Is.EqualTo(0));
        }

        [Test]
        public void Clear_EmptiesAndKeepsTheMesh()
        {
            var s = New();
            s.Add(Vector3.zero, Vector3.up, 0f, 1);
            var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
            s.Clear();
            Assert.That(s.Alive, Is.EqualTo(0));
            Assert.That(go.GetComponentInChildren<MeshFilter>().sharedMesh, Is.SameAs(mesh));
        }

        [Test]
        public void TheMaterial_IsShared()
        {
            New();
            var r = go.GetComponentInChildren<MeshRenderer>();
            Assert.That(r.sharedMaterial, Is.SameAs(material));
            Assert.That(r.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            Assert.That(r.gameObject.name, Is.EqualTo("Sparks"));
            Assert.That(r.transform.parent, Is.SameAs(go.transform));
        }
    }
}
