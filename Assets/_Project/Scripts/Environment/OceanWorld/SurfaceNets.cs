using System.Collections.Generic;
using UnityEngine;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Naive Surface Nets: mengubah grid density 3D jadi mesh halus.
    /// Satu chunk berisi n x n x n sel. Sample diambil dengan 1 sel padding di tiap sisi
    /// supaya sambungan antar chunk mulus (tidak ada celah/seam).
    /// Vertex & normal dihitung hanya dari sample grid, jadi identik di kedua sisi batas chunk.
    /// </summary>
    public static class SurfaceNets
    {
        static float[] samples = new float[0];
        static int[] vmap = new int[0];
        static readonly float[] c = new float[8];

        // 12 sisi kubus sebagai pasangan indeks sudut. Sudut i: x = i&1, y = (i>>1)&1, z = (i>>2)&1
        static readonly int[,] Edges =
        {
            {0,1},{2,3},{4,5},{6,7},   // sisi sepanjang X
            {0,2},{1,3},{4,6},{5,7},   // sisi sepanjang Y
            {0,4},{1,5},{2,6},{3,7}    // sisi sepanjang Z
        };
        static readonly float[] CX = { 0, 1, 0, 1, 0, 1, 0, 1 };
        static readonly float[] CY = { 0, 0, 1, 1, 0, 0, 1, 1 };
        static readonly float[] CZ = { 0, 0, 0, 0, 1, 1, 1, 1 };

        public static void Build(WorldDensity density, Vector3 origin, int n,
                                 List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            int S = n + 2;       // jumlah sample per sumbu (koordinat -1 .. n)
            int C = n + 1;       // jumlah sel per sumbu    (koordinat -1 .. n-1)

            if (samples.Length != S * S * S) samples = new float[S * S * S];
            if (vmap.Length != C * C * C) vmap = new int[C * C * C];

            // 1) Isi sample density
            for (int z = 0; z < S; z++)
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                        samples[x + S * (y + S * z)] = density.Get(origin.x + x - 1, origin.y + y - 1, origin.z + z - 1);

            // 2) Satu vertex per sel yang dilewati permukaan
            for (int i = 0; i < vmap.Length; i++) vmap[i] = -1;

            for (int z = 0; z < C; z++)
                for (int y = 0; y < C; y++)
                    for (int x = 0; x < C; x++)
                    {
                        int mask = 0;
                        for (int i = 0; i < 8; i++)
                        {
                            float v = samples[(x + (i & 1)) + S * ((y + ((i >> 1) & 1)) + S * (z + ((i >> 2) & 1)))];
                            c[i] = v;
                            if (v > 0f) mask |= 1 << i;
                        }
                        if (mask == 0 || mask == 255) continue; // seluruhnya udara atau padat

                        Vector3 sum = Vector3.zero;
                        int count = 0;
                        for (int e = 0; e < 12; e++)
                        {
                            int a = Edges[e, 0], b = Edges[e, 1];
                            if ((c[a] > 0f) == (c[b] > 0f)) continue;
                            float denom = c[a] - c[b];
                            float t = Mathf.Abs(denom) > 1e-6f ? c[a] / denom : 0.5f;
                            sum.x += CX[a] + t * (CX[b] - CX[a]);
                            sum.y += CY[a] + t * (CY[b] - CY[a]);
                            sum.z += CZ[a] + t * (CZ[b] - CZ[a]);
                            count++;
                        }
                        if (count == 0) continue;

                        Vector3 pos = sum / count + new Vector3(x - 1, y - 1, z - 1);

                        // Normal = arah menuju udara = -gradien density
                        Vector3 g = new Vector3(
                            (c[1] - c[0]) + (c[3] - c[2]) + (c[5] - c[4]) + (c[7] - c[6]),
                            (c[2] - c[0]) + (c[3] - c[1]) + (c[6] - c[4]) + (c[7] - c[5]),
                            (c[4] - c[0]) + (c[5] - c[1]) + (c[6] - c[2]) + (c[7] - c[3]));

                        vmap[x + C * (y + C * z)] = verts.Count;
                        verts.Add(pos);
                        normals.Add(g.sqrMagnitude > 1e-8f ? -g.normalized : Vector3.up);
                    }

            // 3) Satu quad untuk setiap sisi grid yang berpindah padat <-> udara.
            //    Hanya sisi yang berawal di koordinat 0..n-1 (indeks array 1..n) yang jadi milik chunk ini.
            for (int z = 1; z <= n; z++)
                for (int y = 1; y <= n; y++)
                    for (int x = 1; x <= n; x++)
                    {
                        bool solid0 = samples[x + S * (y + S * z)] > 0f;

                        // sisi sepanjang +X
                        if (solid0 != (samples[(x + 1) + S * (y + S * z)] > 0f))
                            Quad(verts, tris, solid0,
                                V(C, x, y - 1, z - 1), V(C, x, y, z - 1), V(C, x, y, z), V(C, x, y - 1, z));

                        // sisi sepanjang +Y
                        if (solid0 != (samples[x + S * ((y + 1) + S * z)] > 0f))
                            Quad(verts, tris, solid0,
                                V(C, x - 1, y, z - 1), V(C, x - 1, y, z), V(C, x, y, z), V(C, x, y, z - 1));

                        // sisi sepanjang +Z
                        if (solid0 != (samples[x + S * (y + S * (z + 1))] > 0f))
                            Quad(verts, tris, solid0,
                                V(C, x - 1, y - 1, z), V(C, x, y - 1, z), V(C, x, y, z), V(C, x - 1, y, z));
                    }
        }

        static int V(int C, int x, int y, int z) { return vmap[x + C * (y + C * z)]; }

        // Urutan a,b,c,d dibuat supaya muka menghadap +sumbu bila sudut awal padat.
        // Kalau sudut awal udara, urutan dibalik.
        static void Quad(List<Vector3> verts, List<int> t, bool solid0, int a, int b, int c, int d)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0) return;

            if (solid0)
            {
                TryAddTri(verts, t, a, b, c);
                TryAddTri(verts, t, a, c, d);
            }
            else
            {
                TryAddTri(verts, t, a, c, b);
                TryAddTri(verts, t, a, d, c);
            }
        }

        static void TryAddTri(List<Vector3> verts, List<int> t, int a, int b, int c)
        {
            if (Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]).sqrMagnitude > 1e-6f)
            {
                t.Add(a); t.Add(b); t.Add(c);
            }
        }
    }
}
