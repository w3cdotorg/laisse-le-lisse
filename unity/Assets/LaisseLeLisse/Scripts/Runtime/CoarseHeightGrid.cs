using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Heights on a coarse regular grid, sampled bilinearly and clamped outside. Holds the base swell for the swash film
    /// (plan 8): the swell is slow and metres long, so a node per metre is plenty and the CPU water queries stay few. Pure.
    /// </summary>
    public sealed class CoarseHeightGrid
    {
        public readonly float MinX, MaxX, MinZ, MaxZ;
        public readonly int CountX, CountZ;
        readonly float[] h;

        public CoarseHeightGrid(float minX, float maxX, float minZ, float maxZ, int nx, int nz)
        {
            MinX = minX; MaxX = maxX; MinZ = minZ; MaxZ = maxZ; CountX = nx; CountZ = nz;
            h = new float[nx * nz];
        }

        public float NodeX(int i) => Mathf.Lerp(MinX, MaxX, i / (float)(CountX - 1));
        public float NodeZ(int j) => Mathf.Lerp(MinZ, MaxZ, j / (float)(CountZ - 1));
        public void Set(int i, int j, float height) => h[j * CountX + i] = height;

        public float Sample(float x, float z)
        {
            float fx = Mathf.Clamp01((x - MinX) / (MaxX - MinX)) * (CountX - 1);
            float fz = Mathf.Clamp01((z - MinZ) / (MaxZ - MinZ)) * (CountZ - 1);
            int i = Mathf.Min((int)fx, CountX - 2), j = Mathf.Min((int)fz, CountZ - 2);
            float tx = fx - i, tz = fz - j;
            float a = Mathf.Lerp(h[j * CountX + i], h[j * CountX + i + 1], tx);
            float b = Mathf.Lerp(h[(j + 1) * CountX + i], h[(j + 1) * CountX + i + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }
    }
}
