using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The wrack's texture atlas: four painted 128 px cells (three weeds, wood) of a 4 by 4 grid,
    /// the rest mid grey. Pure and deterministic (fixed seeds). The albedo is sRGB, the mask is HDRP's mask map, linear.
    /// </summary>
    public static class WrackAtlas
    {
        public const int Size = 512;
        const int CellSize = Size / WrackCells.Grid;
        const float Lo = 0.02f, Hi = 0.98f;   // no pixel is pure black or white

        public static void Bake(out Color32[] albedo, out Color32[] mask)
        {
            albedo = new Color32[Size * Size];
            mask = new Color32[Size * Size];
            for (int cell = 0; cell < WrackCells.Grid * WrackCells.Grid; cell++)
            {
                int x0 = CellSize * (cell % WrackCells.Grid), y0 = CellSize * (cell / WrackCells.Grid);
                byte smooth = (byte)Mathf.RoundToInt(Smoothness(cell) * 255f);
                for (int y = 0; y < CellSize; y++)
                    for (int x = 0; x < CellSize; x++)
                    {
                        float u = (x + 0.5f) / CellSize, v = (y + 0.5f) / CellSize;
                        var c = Paint(cell, u, v);
                        int i = (y0 + y) * Size + x0 + x;
                        albedo[i] = new Color32(Byte(c.r), Byte(c.g), Byte(c.b), 255);
                        mask[i] = new Color32(0, 255, 0, smooth);
                    }
            }
        }

        public static float Smoothness(int cell)
        {
            switch (cell)
            {
                case WrackCells.WeedOlive: return 0.35f;
                case WrackCells.WeedBrown: return 0.25f;
                case WrackCells.WeedBlack: return 0.15f;
                case WrackCells.Wood: return 0.12f;
                default: return 0.2f;
            }
        }

        internal static byte Byte(float f) => (byte)Mathf.RoundToInt(Mathf.Clamp(f, Lo, Hi) * 255f);

        // The brief's hex values are sRGB as they must appear in the albedo bytes: no gamma conversion here.
        static Color Hex(string hex) => new Color(
            System.Convert.ToByte(hex.Substring(0, 2), 16) / 255f,
            System.Convert.ToByte(hex.Substring(2, 2), 16) / 255f,
            System.Convert.ToByte(hex.Substring(4, 2), 16) / 255f, 1f);

        static float Fbm(int cell, float u, float v, float su, float sv) =>
            Noise3.Fbm(new Vector3(u * su, v * sv, cell * 7.3f), 1000 + cell, 4);

        static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static Color Lerp(Color a, Color b, float t) => Color.Lerp(a, b, t);

        static Color Paint(int cell, float u, float v)
        {
            switch (cell)
            {
                case WrackCells.WeedOlive: return Weed(cell, u, v, "5E5A32");
                case WrackCells.WeedBrown: return Weed(cell, u, v, "4E3F28");
                case WrackCells.WeedBlack: return Weed(cell, u, v, "2E2A20");
                case WrackCells.Wood:
                {
                    var c = Mul(Hex("8C857A"), 0.8f + 0.4f * Fbm(cell, u, v, 30f, 3f));
                    if (Fbm(cell, u, v, 60f, 2f) > 0.55f) c = Mul(c, 0.6f);   // a few dark cracks
                    return c;
                }
                default: return Hex("808080");
            }
        }

        static Color Weed(int cell, float u, float v, string hex)
        {
            var c = Mul(Hex(hex), 0.85f + 0.3f * Fbm(cell, u, v, 6f, 6f));
            float d = Mathf.Abs(u - 0.5f);
            if (d < 0.08f) c = Lerp(c, Hex("8A8050"), 0.25f);   // the paler midrib
            if (d > 0.42f) c = Mul(c, 0.8f);                    // darker edges
            return c;
        }
    }
}
