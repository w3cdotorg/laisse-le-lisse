using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SatchelBuilderTests
    {
        // The modelled satchel (spec §5: "modelled in Blender by the builder", CC0 leather), 2026-11-06.

        [Test]
        public void Satchel_IsTheBlenderModelWithLeatherLiningAndBrass()
        {
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var stoneMats = new GameObject("Materials").AddComponent<FoundMaterials>(); stoneMats.Stone = template; stoneMats.Reveal = template; stoneMats.Glass = template;
            SatchelView view = null;
            try
            {
                view = LaisseLeLisse.Editor.BeachSceneBuilder.BuildSatchel(stoneMats);
                var body = view.TiltPivot.Find("Body").GetComponent<MeshFilter>();
                Assert.That(body.sharedMesh.name, Is.EqualTo("Body"), "the Blender mesh, not a cube");
                Assert.That(body.sharedMesh.subMeshCount, Is.EqualTo(3));
                var mats = body.GetComponent<MeshRenderer>().sharedMaterials;
                Assert.That(mats[0].GetTexture("_BaseColorMap"), Is.Not.Null, "leather has its texture");
                Assert.That(mats[0].GetTexture("_NormalMap"), Is.Not.Null);
                Assert.That(mats[1].GetTexture("_BaseColorMap"), Is.Not.Null, "the lining is canvas");
                Assert.That(mats[2].GetFloat("_Metallic"), Is.GreaterThan(0.5f), "brass rings");

                var flap = view.Hinge.Find("Flap").GetComponent<MeshFilter>();
                Assert.That(flap.sharedMesh.name, Is.EqualTo("Flap"));
                Assert.That(view.Hinge.localPosition.z, Is.GreaterThan(0.08f), "the hinge at the back-top edge");
                Assert.That(flap.sharedMesh.bounds.min.z, Is.LessThan(-0.2f), "the flap reaches over to the front");
                Assert.That(view.transform.Find("Strap"), Is.Not.Null);

                Assert.That(body.sharedMesh.bounds.size.x, Is.InRange(0.32f, 0.38f), "metres, not centimetres");
                var slots = view.Lining.localPosition.y;
                Assert.That(slots, Is.InRange(0.042f, 0.047f), "kept pebbles rest on the cavity floor (0.043), not above it");

                // Review of plan 11: a box around the body swallowed clicks on the kept pebbles inside the cavity.
                Assert.That(view.BodyCollider, Is.InstanceOf<MeshCollider>());
                var top = view.transform.TransformPoint(new Vector3(0f, 0.3f, 0f));
                Assert.That(view.BodyCollider.Raycast(new Ray(top, -view.transform.up), out var hit, 1f), Is.True);
                Assert.That(view.transform.InverseTransformPoint(hit.point).y, Is.LessThan(0.05f), "a ray into the bag reaches the cavity floor, under the kept pebbles");

                // Review of plan 11: the flap swung -110° and went down into the sand behind the bag.
                view.SetOpen(1f);
                var flapBounds = view.Hinge.Find("Flap").GetComponent<MeshRenderer>().bounds;
                Assert.That(flapBounds.min.y, Is.GreaterThan(view.transform.TransformPoint(new Vector3(0f, 0.06f, 0f)).y), "open, the flap stands above the rim");
                view.SetOpen(0f);
            }
            finally { if (view != null) Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(stoneMats.gameObject); Object.DestroyImmediate(template); }
        }

        [System.Serializable] class Points { public float floor; }

        [Test]
        public void Cavity_HoldsThreeRows()
        {
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var mats = new GameObject("Materials").AddComponent<FoundMaterials>(); mats.Stone = template; mats.Reveal = template; mats.Glass = template;
            SatchelView view = null;
            try
            {
                view = LaisseLeLisse.Editor.BeachSceneBuilder.BuildSatchel(mats);
                var body = view.TiltPivot.Find("Body");
                var mesh = body.GetComponent<MeshFilter>().sharedMesh;
                const float wall = 0.012f, radius = 0.045f;   // a 9 cm pebble, the biggest; the wall of the bag at its rim
                var b = mesh.bounds;   // the body's own space, which is the satchel's (identity child)
                float cavityFloor = JsonUtility.FromJson<Points>(System.IO.File.ReadAllText("Assets/LaisseLeLisse/Models/Satchel.json")).floor;   // what satchel.py wrote: the cavity floor, relative to the root
                var layout = new SatchelLogic(); layout.Toggle(true, 9);
                foreach (int index in new[] { 0, 2, 6, 8 })
                {
                    var c = view.Lining.localPosition + layout.SlotLocal(index) + new Vector3(0f, radius, 0f);   // lifted by its radius
                    Assert.That(c.x - radius, Is.GreaterThanOrEqualTo(b.min.x + wall), "slot " + index + " left");
                    Assert.That(c.x + radius, Is.LessThanOrEqualTo(b.max.x - wall), "slot " + index + " right");
                    Assert.That(c.z - radius, Is.GreaterThanOrEqualTo(b.min.z + wall), "slot " + index + " front");
                    Assert.That(c.z + radius, Is.LessThanOrEqualTo(b.max.z - wall), "slot " + index + " back");
                    Assert.That(c.y - radius, Is.GreaterThanOrEqualTo(cavityFloor - 1e-4f), "slot " + index + ": the lining floor is not above where the pebble rests");
                    Assert.That(c.y - radius, Is.LessThanOrEqualTo(cavityFloor + 0.005f), "slot " + index + ": and the pebble does not float");
                }
            }
            finally { if (view != null) Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(mats.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Hinge_ComesFromTheModel()
        {
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var mats = new GameObject("Materials").AddComponent<FoundMaterials>(); mats.Stone = template; mats.Reveal = template; mats.Glass = template;
            SatchelView view = null;
            try
            {
                view = LaisseLeLisse.Editor.BeachSceneBuilder.BuildSatchel(mats);
                var json = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/LaisseLeLisse/Models/Satchel.json");
                Assert.That(json, Is.Not.Null, "tools/blender/satchel.py writes Satchel.json next to the FBX");
                var model = JsonUtility.FromJson<ModelPoints>(json.text);
                var expected = new Vector3(model.hinge[0], model.hinge[1], model.hinge[2]);
                Assert.That(Vector3.Distance(view.Hinge.localPosition, expected), Is.LessThan(0.001f));
                Assert.That(view.Lining.localPosition.y, Is.EqualTo(model.floor + 0.001f).Within(0.0005f), "the lining sits on the cavity floor");
                Assert.That(view.Lining.localPosition.z, Is.EqualTo(-SatchelLogic.RowPitch).Within(1e-5f), "front row near the opening, two rows behind it");
            }
            finally { if (view != null) Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(mats.gameObject); Object.DestroyImmediate(template); }
        }

        [System.Serializable] class ModelPoints { public float[] hinge; public float floor; }
    }
}
