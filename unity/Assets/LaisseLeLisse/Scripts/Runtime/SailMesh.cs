using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The boat (plan 23), in metres, origin at the waterline amidships, bow along +z. Submesh 0 is the hull (7 m long, 2.4 m beam,
    /// 0.8 m of freeboard, a pointed bow); submesh 1 the sails, double-sided triangles abaft and before a 9 m mast.
    /// </summary>
    public static class SailMesh
    {
        public const float Length = 7f, Beam = 2.4f, Freeboard = 0.8f, Draught = 0.45f;
        public const float MastZ = 0.3f, MastHeight = 9f;
        public const float MainLuff = 8f, MainFoot = 3.2f, JibLuff = 6.5f, JibFoot = 2.5f;

        public static Mesh Build()
        {
            var v = new List<Vector3>(); var hull = new List<int>(); var cloth = new List<int>();

            // hull: five stations, each a V section (gunwale, bilge, keel, bilge, gunwale); the bow station is a point
            float[] z = { -3.5f, -1.8f, 0.2f, 2.0f, 3.5f };
            float[] half = { 1.1f, 1.2f, 1.2f, 0.75f, 0f };
            const int per = 5;
            for (int s = 0; s < z.Length; s++)
            {
                float h = half[s], keel = s == z.Length - 1 ? Freeboard : -Draught;
                v.Add(new Vector3(-h, Freeboard, z[s]));
                v.Add(new Vector3(-h * 0.8f, -Draught * 0.4f, z[s]));
                v.Add(new Vector3(0f, keel, z[s]));
                v.Add(new Vector3(h * 0.8f, -Draught * 0.4f, z[s]));
                v.Add(new Vector3(h, Freeboard, z[s]));
            }
            for (int s = 0; s < z.Length - 1; s++)
                for (int k = 0; k < per - 1; k++)
                {
                    int a = s * per + k, b = a + 1, c = a + per, d = c + 1;
                    hull.Add(a); hull.Add(b); hull.Add(c);
                    hull.Add(b); hull.Add(d); hull.Add(c);
                }
            // the deck between the gunwales (wound to face up), and the transom at the stern (facing aft)
            for (int s = 0; s < z.Length - 1; s++)
            {
                int pl = s * per, pr = s * per + 4, nl = pl + per, nr = pr + per;
                hull.Add(pl); hull.Add(nl); hull.Add(pr);
                hull.Add(pr); hull.Add(nl); hull.Add(nr);
            }
            hull.Add(0); hull.Add(4); hull.Add(1); hull.Add(1); hull.Add(4); hull.Add(3); hull.Add(1); hull.Add(3); hull.Add(2);

            // sails: the mainsail abaft the mast, the jib before it, each drawn from both sides
            float deck = Freeboard + 0.4f;
            Triangle(v, cloth, new Vector3(0f, deck, MastZ - 0.1f), new Vector3(0f, deck + MainLuff, MastZ - 0.1f), new Vector3(0f, deck, MastZ - 0.1f - MainFoot));
            float tackZ = 3.2f, headZ = MastZ + 0.4f, dz = tackZ - headZ;
            float headY = deck + Mathf.Sqrt(JibLuff * JibLuff - dz * dz);
            Triangle(v, cloth, new Vector3(0f, deck, tackZ), new Vector3(0f, headY, headZ), new Vector3(0f, deck, tackZ - JibFoot));

            var mesh = new Mesh { name = "SailBoat" };
            mesh.SetVertices(v);
            mesh.subMeshCount = 2;
            mesh.SetIndices(hull, MeshTopology.Triangles, 0);
            mesh.SetIndices(cloth, MeshTopology.Triangles, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Triangle(List<Vector3> v, List<int> indices, Vector3 tack, Vector3 head, Vector3 clew)
        {
            int a = v.Count;   // two copies, so the two faces keep their own normals
            v.Add(tack); v.Add(head); v.Add(clew); v.Add(tack); v.Add(head); v.Add(clew);
            indices.Add(a); indices.Add(a + 1); indices.Add(a + 2);
            indices.Add(a + 3); indices.Add(a + 5); indices.Add(a + 4);
        }
    }
}
