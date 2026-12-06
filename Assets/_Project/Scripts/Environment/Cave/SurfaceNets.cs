using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ekstraktor permukaan halus 3D (Naive Surface Nets) dari medan density.
/// Density > 0 = padat (batu/tanah), density <= 0 = udara/ruang gua.
/// Menghasilkan mesh lokal (0..n) yang tersambung mulus antar-chunk.
/// </summary>
public static class SurfaceNets
{
    private static readonly int[,] EdgeCorners = new int[12, 2]
    {
        { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, // 4 edge sejajar X
        { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, // 4 edge sejajar Y
        { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }  // 4 edge sejajar Z
    };

    private static readonly Vector3[] CornerOffsets = new Vector3[8]
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(1f, 0f, 0f),
        new Vector3(0f, 1f, 0f),
        new Vector3(1f, 1f, 0f),
        new Vector3(0f, 0f, 1f),
        new Vector3(1f, 0f, 1f),
        new Vector3(0f, 1f, 1f),
        new Vector3(1f, 1f, 1f)
    };

    public static void Build(
        CaveDensity density, Vector3 origin, int n,
        List<Vector3> verts, List<Vector3> norms, List<int> tris,
        float cellSize = 1f)
    {
        int gSize = n + 2; // grid sudut: 0 .. n+1
        int cSize = n + 1; // grid sel:   0 .. n

        float[] field = new float[gSize * gSize * gSize];
        for (int z = 0; z < gSize; z++)
        {
            float wz = origin.z + z * cellSize;
            int zOff = z * gSize * gSize;
            for (int y = 0; y < gSize; y++)
            {
                float wy = origin.y + y * cellSize;
                int yOff = zOff + y * gSize;
                for (int x = 0; x < gSize; x++)
                {
                    field[yOff + x] = density.Get(origin.x + x * cellSize, wy, wz);
                }
            }
        }

        int[] cellVerts = new int[cSize * cSize * cSize];
        for (int i = 0; i < cellVerts.Length; i++) cellVerts[i] = -1;

        float[] cd = new float[8];

        // 1. Tempatkan 1 vertex per sel aktif (rata-rata titik potong zero-crossing)
        for (int cz = 0; cz < cSize; cz++)
        {
            for (int cy = 0; cy < cSize; cy++)
            {
                for (int cx = 0; cx < cSize; cx++)
                {
                    int mask = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        int gx = cx + (c & 1);
                        int gy = cy + ((c >> 1) & 1);
                        int gz = cz + ((c >> 2) & 1);
                        float d = field[(gz * gSize + gy) * gSize + gx];
                        cd[c] = d;
                        if (d > 0f) mask |= (1 << c);
                    }

                    if (mask == 0 || mask == 255) continue;

                    Vector3 sum = Vector3.zero;
                    int crossings = 0;
                    for (int e = 0; e < 12; e++)
                    {
                        int c0 = EdgeCorners[e, 0];
                        int c1 = EdgeCorners[e, 1];
                        float d0 = cd[c0];
                        float d1 = cd[c1];
                        if ((d0 > 0f) == (d1 > 0f)) continue;

                        float denom = d0 - d1;
                        float t = Mathf.Abs(denom) > 1e-6f ? Mathf.Clamp01(d0 / denom) : 0.5f;
                        sum += Vector3.Lerp(CornerOffsets[c0], CornerOffsets[c1], t);
                        crossings++;
                    }

                    if (crossings == 0) continue;

                    Vector3 localPos = (new Vector3(cx, cy, cz) + sum / crossings) * cellSize;

                    // Normal dari gradien density (-∇density, karena >0 adalah padat dan <=0 adalah udara)
                    float wx = origin.x + localPos.x;
                    float wy = origin.y + localPos.y;
                    float wz = origin.z + localPos.z;
                    float eps = 0.35f * cellSize;
                    Vector3 grad = new Vector3(
                        density.Get(wx - eps, wy, wz) - density.Get(wx + eps, wy, wz),
                        density.Get(wx, wy - eps, wz) - density.Get(wx, wy + eps, wz),
                        density.Get(wx, wy, wz - eps) - density.Get(wx, wy, wz + eps)
                    );
                    Vector3 norm = grad.sqrMagnitude > 1e-8f ? grad.normalized : Vector3.up;

                    int vIdx = verts.Count;
                    verts.Add(localPos);
                    norms.Add(norm);
                    cellVerts[(cz * cSize + cy) * cSize + cx] = vIdx;
                }
            }
        }

        if (verts.Count == 0) return;

        // 2. Bangun quad di setiap edge interior yang memotong permukaan
        for (int cz = 0; cz < cSize; cz++)
        {
            for (int cy = 0; cy < cSize; cy++)
            {
                for (int cx = 0; cx < cSize; cx++)
                {
                    float d0 = field[(cz * gSize + cy) * gSize + cx];
                    bool solid0 = d0 > 0f;

                    // Edge X: (cx,cy,cz) -> (cx+1,cy,cz)
                    if (cx < n && cy >= 1 && cz >= 1)
                    {
                        bool solidX = field[(cz * gSize + cy) * gSize + (cx + 1)] > 0f;
                        if (solid0 != solidX)
                        {
                            int i0 = cellVerts[((cz - 1) * cSize + (cy - 1)) * cSize + cx];
                            int i1 = cellVerts[((cz - 1) * cSize + cy) * cSize + cx];
                            int i2 = cellVerts[(cz * cSize + cy) * cSize + cx];
                            int i3 = cellVerts[(cz * cSize + (cy - 1)) * cSize + cx];
                            EmitQuad(verts, tris, i0, i1, i2, i3, solid0);
                        }
                    }

                    // Edge Y: (cx,cy,cz) -> (cx,cy+1,cz)
                    if (cy < n && cx >= 1 && cz >= 1)
                    {
                        bool solidY = field[(cz * gSize + (cy + 1)) * gSize + cx] > 0f;
                        if (solid0 != solidY)
                        {
                            int i0 = cellVerts[((cz - 1) * cSize + cy) * cSize + (cx - 1)];
                            int i1 = cellVerts[(cz * cSize + cy) * cSize + (cx - 1)];
                            int i2 = cellVerts[(cz * cSize + cy) * cSize + cx];
                            int i3 = cellVerts[((cz - 1) * cSize + cy) * cSize + cx];
                            EmitQuad(verts, tris, i0, i1, i2, i3, solid0);
                        }
                    }

                    // Edge Z: (cx,cy,cz) -> (cx,cy,cz+1)
                    if (cz < n && cx >= 1 && cy >= 1)
                    {
                        bool solidZ = field[((cz + 1) * gSize + cy) * gSize + cx] > 0f;
                        if (solid0 != solidZ)
                        {
                            int i0 = cellVerts[(cz * cSize + (cy - 1)) * cSize + (cx - 1)];
                            int i1 = cellVerts[(cz * cSize + (cy - 1)) * cSize + cx];
                            int i2 = cellVerts[(cz * cSize + cy) * cSize + cx];
                            int i3 = cellVerts[(cz * cSize + cy) * cSize + (cx - 1)];
                            EmitQuad(verts, tris, i0, i1, i2, i3, solid0);
                        }
                    }
                }
            }
        }
    }

    private static void EmitQuad(List<Vector3> verts, List<int> tris, int i0, int i1, int i2, int i3, bool positiveDir)
    {
        if (i0 < 0 || i1 < 0 || i2 < 0 || i3 < 0) return;

        if (positiveDir)
        {
            TryAddTri(verts, tris, i0, i1, i2);
            TryAddTri(verts, tris, i0, i2, i3);
        }
        else
        {
            TryAddTri(verts, tris, i0, i3, i2);
            TryAddTri(verts, tris, i0, i2, i1);
        }
    }

    private static void TryAddTri(List<Vector3> verts, List<int> tris, int a, int b, int c)
    {
        Vector3 ab = verts[b] - verts[a];
        Vector3 ac = verts[c] - verts[a];
        // Tolak segitiga degenerate / nol-area agar PhysX MeshCollider tidak pernah gagal cleaning
        if (Vector3.Cross(ab, ac).sqrMagnitude > 1e-6f)
        {
            tris.Add(a);
            tris.Add(b);
            tris.Add(c);
        }
    }
}
