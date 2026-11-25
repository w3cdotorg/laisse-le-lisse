using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using LaisseLeLisse.Editor;

namespace LaisseLeLisse.Tests
{
    public class WrackAtlasTests
    {
        const int Cell = WrackAtlas.Size / WrackCells.Grid;
        static readonly int[] Used = { 0, 1, 2, 3 };
        static readonly string[] Hex = { "5E5A32", "4E3F28", "2E2A20", "8C857A" };
        static readonly float[] Smooth = { 0.35f, 0.25f, 0.15f, 0.12f };

        static Color32[] albedo, mask;

        [OneTimeSetUp]
        public void Bake() { WrackAtlas.Bake(out albedo, out mask); }

        static int Index(int cell, int x, int y) => (CellY(cell) + y) * WrackAtlas.Size + CellX(cell) + x;
        // A cell's first texel, read back from the mesh's own mapping: Uv(cell, 0, 0) sits Inset inside the cell's corner.
        static int CellX(int cell) => Mathf.RoundToInt((WrackCells.Uv(cell, 0f, 0f).x - WrackCells.Inset / WrackCells.Grid) * WrackAtlas.Size);
        static int CellY(int cell) => Mathf.RoundToInt((WrackCells.Uv(cell, 0f, 0f).y - WrackCells.Inset / WrackCells.Grid) * WrackAtlas.Size);

        static int[] BaseOf(int i) => new[]
        {
            System.Convert.ToInt32(Hex[i].Substring(0, 2), 16),
            System.Convert.ToInt32(Hex[i].Substring(2, 2), 16),
            System.Convert.ToInt32(Hex[i].Substring(4, 2), 16),
        };

        static float[] Mean(int cell, int x0, int x1, int y0, int y1)
        {
            double r = 0, g = 0, b = 0; int n = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) { var c = albedo[Index(cell, x, y)]; r += c.r; g += c.g; b += c.b; n++; }
            return new[] { (float)(r / n), (float)(g / n), (float)(b / n) };
        }

        static float Sum(float[] c) => c[0] + c[1] + c[2];

        [Test]
        public void Bake_IsDeterministic()
        {
            WrackAtlas.Bake(out var a2, out var m2);
            CollectionAssert.AreEqual(albedo, a2);
            CollectionAssert.AreEqual(mask, m2);
        }

        [Test]
        public void Bake_SizesAreSizeSquared()
        {
            Assert.AreEqual(WrackAtlas.Size * WrackAtlas.Size, albedo.Length);
            Assert.AreEqual(WrackAtlas.Size * WrackAtlas.Size, mask.Length);
        }

        [Test]
        public void Bake_UsedCellsStayNearTheirBaseColour()
        {
            for (int i = 0; i < Used.Length; i++)
            {
                var m = Mean(Used[i], 0, Cell, 0, Cell);
                var b = BaseOf(i);
                for (int ch = 0; ch < 3; ch++)
                    Assert.LessOrEqual(Mathf.Abs(m[ch] - b[ch]), 40f, $"cell {Used[i]} channel {ch}: mean {m[ch]} base {b[ch]}");
            }
        }

        [Test]
        public void Bake_UsedCellsDifferFromEachOther()
        {
            for (int i = 0; i < Used.Length; i++)
                for (int j = i + 1; j < Used.Length; j++)
                {
                    var a = Mean(Used[i], 0, Cell, 0, Cell); var b = Mean(Used[j], 0, Cell, 0, Cell);
                    float d = Mathf.Max(Mathf.Abs(a[0] - b[0]), Mathf.Max(Mathf.Abs(a[1] - b[1]), Mathf.Abs(a[2] - b[2])));
                    Assert.Greater(d, 12f, $"cells {Used[i]} and {Used[j]}: means ({a[0]:F1},{a[1]:F1},{a[2]:F1}) and ({b[0]:F1},{b[1]:F1},{b[2]:F1})");
                }
        }

        [Test]
        public void Clamp_KeepsEveryChannelOffPureBlackAndWhite()
        {
            // The recipes' colours stay inside the clamp, so no texel shows it: test the clamp itself.
            Assert.AreEqual(Mathf.RoundToInt(0.02f * 255f), WrackAtlas.Byte(0f));
            Assert.AreEqual(Mathf.RoundToInt(0.02f * 255f), WrackAtlas.Byte(-3f));
            Assert.AreEqual(Mathf.RoundToInt(0.98f * 255f), WrackAtlas.Byte(1f));
            Assert.AreEqual(Mathf.RoundToInt(0.98f * 255f), WrackAtlas.Byte(7f));
            Assert.AreEqual(128, WrackAtlas.Byte(128f / 255f), "inside the clamp it is the plain byte");
            Assert.Greater(WrackAtlas.Byte(0f), 0);
            Assert.Less(WrackAtlas.Byte(1f), 255);
        }

        [Test]
        public void Bake_NoUsedPixelIsPureBlackOrWhite()
        {
            foreach (int cell in Used)
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        var c = albedo[Index(cell, x, y)];
                        Assert.IsFalse(c.r == 0 && c.g == 0 && c.b == 0, $"black at cell {cell} ({x},{y})");
                        Assert.IsFalse(c.r == 255 && c.g == 255 && c.b == 255, $"white at cell {cell} ({x},{y})");
                    }
        }

        [Test]
        public void Bake_WeedMidribIsPalerThanItsEdge()
        {
            foreach (int cell in new[] { WrackCells.WeedOlive, WrackCells.WeedBrown, WrackCells.WeedBlack })
            {
                var rib = Mean(cell, 63, 65, 0, Cell);    // u = 0.5
                var plain = Mean(cell, 37, 39, 0, Cell);  // u = 0.3: neither the midrib nor an edge (the edges are darker anyway)
                Assert.Greater(Sum(rib), Sum(plain), $"cell {cell}");
            }
        }

        [Test]
        public void Bake_MaskIsHdrpMaskMap()
        {
            for (int cell = 0; cell < WrackCells.Grid * WrackCells.Grid; cell++)
            {
                float expect = cell < Smooth.Length ? Smooth[cell] : 0.2f;
                for (int y = 0; y < Cell; y += 5)
                    for (int x = 0; x < Cell; x += 5)
                    {
                        var m = mask[Index(cell, x, y)];
                        Assert.AreEqual(0, m.r); Assert.AreEqual(0, m.b); Assert.AreEqual(255, m.g);
                        Assert.AreEqual(expect * 255f, m.a, 3f, $"cell {cell}");
                    }
            }
        }

        [Test]
        public void Bake_BorderTexelsBelongToTheirCell()
        {
            for (int cell = 0; cell < WrackCells.Grid * WrackCells.Grid; cell++)
            {
                float expect = (cell < Smooth.Length ? Smooth[cell] : 0.2f) * 255f;
                foreach (var (x, y) in new[] { (0, 0), (Cell - 1, 0), (0, Cell - 1), (Cell - 1, Cell - 1) })
                    Assert.AreEqual(expect, mask[Index(cell, x, y)].a, 3f, $"cell {cell} corner ({x},{y})");
                // Used cells are painted right to their border: no corner keeps the mid-grey of an unpainted cell.
                if (cell < Used.Length)
                {
                    var c = albedo[Index(cell, 0, 0)];
                    Assert.IsFalse(c.r == 128 && c.g == 128 && c.b == 128, $"cell {cell} corner unpainted");
                }
            }
        }

        [Test]
        public void Bake_EveryUnusedCellIsMidGrey_WithSmoothnessOneFifth()
        {
            for (int cell = Used.Length; cell < WrackCells.Grid * WrackCells.Grid; cell++)
            {
                int last = Cell - 1, mid = Cell / 2;
                foreach (var (x, y) in new[] { (0, 0), (last, 0), (0, last), (last, last), (mid, mid) })
                {
                    var c = albedo[Index(cell, x, y)];
                    Assert.That(new[] { c.r, c.g, c.b }, Is.EqualTo(new byte[] { 128, 128, 128 }), $"cell {cell} ({x},{y})");
                    Assert.AreEqual(0.2f * 255f, mask[Index(cell, x, y)].a, 1f, $"cell {cell} ({x},{y}) smoothness");
                }
            }
        }

        [Test]
        public void WrackAssets_EnsureMaterial_ShipsWhatTheStrandNeeds()
        {
            var mat = WrackAssets.EnsureMaterial();
            Assert.IsNotNull(mat);
            Assert.AreEqual("Assets/LaisseLeLisse/Materials/Wrack.mat", AssetDatabase.GetAssetPath(mat));
            Assert.AreEqual("HDRP/Lit", mat.shader.name);
            Assert.AreEqual(1f, mat.GetFloat("_DoubleSidedEnable"));
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LaisseLeLisse/Generated/WrackAlbedo.png"), mat.GetTexture("_BaseColorMap"));
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LaisseLeLisse/Generated/WrackMask.png"), mat.GetTexture("_MaskMap"));
            Assert.IsNotNull(mat.GetTexture("_BaseColorMap"));
            Assert.IsTrue(mat.IsKeywordEnabled("_MASKMAP"), "_MASKMAP");
            Assert.IsTrue(mat.IsKeywordEnabled("_DOUBLESIDED_ON"), "_DOUBLESIDED_ON");
            string guid = AssetDatabase.AssetPathToGUID("Assets/LaisseLeLisse/Materials/Wrack.mat");

            var again = WrackAssets.EnsureMaterial();
            Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(again)));
            Assert.AreEqual(1, AssetDatabase.FindAssets("t:Material Wrack", new[] { "Assets/LaisseLeLisse/Materials" }).Length);
        }

        [Test]
        public void WrackAssets_MaskIsLinear_AlbedoIsSrgb_AndASecondRunLeavesBothPngsAlone()
        {
            const string albedoPath = "Assets/LaisseLeLisse/Generated/WrackAlbedo.png", maskPath = "Assets/LaisseLeLisse/Generated/WrackMask.png";
            string Full(string asset) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", asset));
            WrackAssets.EnsureMaterial();
            Assert.IsFalse(((TextureImporter)AssetImporter.GetAtPath(maskPath)).sRGBTexture, "the mask map is linear");
            Assert.IsTrue(((TextureImporter)AssetImporter.GetAtPath(albedoPath)).sRGBTexture, "the albedo is sRGB");
            var albedoBytes = System.IO.File.ReadAllBytes(Full(albedoPath));
            var maskBytes = System.IO.File.ReadAllBytes(Full(maskPath));
            WrackAssets.EnsureMaterial();
            Assert.That(System.IO.File.ReadAllBytes(Full(albedoPath)), Is.EqualTo(albedoBytes), "the albedo PNG is unchanged");
            Assert.That(System.IO.File.ReadAllBytes(Full(maskPath)), Is.EqualTo(maskBytes), "the mask PNG is unchanged");
        }
    }
}
