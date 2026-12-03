using System.Collections.Generic;
using UnityEngine;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Satu potongan dunia (chunk): mesh tanah halus + collider, mesh air,
    /// serta dekorasi bioma laut ala Minecraft (terumbu karang, kelp, palem pulau).
    /// </summary>
    public class WorldChunk : MonoBehaviour
    {
        public Vector3Int coord;

        static readonly List<Vector3> V = new List<Vector3>();
        static readonly List<Vector3> N = new List<Vector3>();
        static readonly List<Vector2> UV = new List<Vector2>();
        static readonly List<int> T = new List<int>();
        static readonly List<Vector3> WV = new List<Vector3>();
        static readonly List<Vector2> WUV = new List<Vector2>();
        static readonly List<Vector2> WD = new List<Vector2>();
        static readonly List<int> WT = new List<int>();

        Mesh mesh, waterMesh;
        MeshRenderer terrainRenderer;
        MeshRenderer waterRenderer;
        MeshCollider meshCollider;
        GameObject decorRoot;
        Vector3 worldCenter;
        bool lastRenderVisible = true;
        bool lastDecorVisible = true;
        bool lastColliderEnabled = true;

        /// <returns>false jika chunk kosong (tidak ada tanah maupun air)</returns>
        public bool Build(WorldDensity density, WorldSettings s, Vector3Int chunkCoord, int n,
                          Material terrainMat, Material waterMat)
        {
            coord = chunkCoord;
            V.Clear(); N.Clear(); T.Clear(); UV.Clear();

            Vector3 origin = new Vector3(coord.x * n, coord.y * n, coord.z * n);
            worldCenter = origin + new Vector3(n * 0.5f, n * 0.5f, n * 0.5f);
            SurfaceNets.Build(density, origin, n, V, N, T);

            bool any = false;

            if (V.Count >= 3 && T.Count >= 3)
            {
                for (int i = 0; i < V.Count; i++)
                    UV.Add(BiomeUV(density, s, V[i] + origin, N[i]));

                mesh = new Mesh { name = "WorldChunkMesh" };
                mesh.SetVertices(V);
                mesh.SetNormals(N);
                mesh.SetUVs(0, UV);
                mesh.SetTriangles(T, 0);
                mesh.RecalculateBounds();

                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                terrainRenderer = gameObject.AddComponent<MeshRenderer>();
                terrainRenderer.sharedMaterial = terrainMat;
                meshCollider = gameObject.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = mesh;

                // Hias karang, kelp, lamun, & pohon pulau di bawah satu node Decor agar mudah di-culling
                decorRoot = new GameObject("Decor");
                decorRoot.transform.SetParent(transform, false);
                OceanChunkDecorator.DecorateChunk(decorRoot.transform, density, s, origin, n);
                if (decorRoot.transform.childCount == 0)
                {
                    Destroy(decorRoot);
                    decorRoot = null;
                }
                any = true;
            }

            if (BuildWater(density, s, origin, n, waterMat)) any = true;
            return any;
        }

        public void UpdateRenderLOD(Vector3 playerPos, float renderDistSq, float decorDistSq, float colliderDistSq)
        {
            float dx = worldCenter.x - playerPos.x;
            float dz = worldCenter.z - playerPos.z;
            float dSq = dx * dx + dz * dz;

            bool renderVisible = dSq <= renderDistSq;
            if (renderVisible != lastRenderVisible)
            {
                lastRenderVisible = renderVisible;
                if (terrainRenderer != null) terrainRenderer.enabled = renderVisible;
                if (waterRenderer != null) waterRenderer.enabled = renderVisible;
            }

            bool decorVisible = renderVisible && dSq <= decorDistSq;
            if (decorVisible != lastDecorVisible)
            {
                lastDecorVisible = decorVisible;
                if (decorRoot != null) decorRoot.SetActive(decorVisible);
            }

            bool colEnabled = dSq <= colliderDistSq;
            if (colEnabled != lastColliderEnabled)
            {
                lastColliderEnabled = colEnabled;
                if (meshCollider != null) meshCollider.enabled = colEnabled;
            }
        }

        /// <summary>
        /// Memilih warna lewat UV ke tekstur palet 4x2 (dibuat otomatis oleh WorldManager):
        /// Kolom U: 0=dasar laut sejuk/dalam, 1=pasir karang hangat, 2=pasir pantai, 3=rumput pulau.
        /// Baris V: 0=permukaan biasa, 1=batu tebing / batu dasar laut.
        /// </summary>
        static Vector2 BiomeUV(WorldDensity d, WorldSettings s, Vector3 w, Vector3 normal)
        {
            float h = w.y - s.seaLevel;
            float temp = d.SampleOceanTemperature(w.x, w.z);
            float ui;
            if (h < -2.5f)
                ui = Mathf.Lerp(0f, 1.0f, temp * Mathf.Clamp01(1f - (-h - 2.5f) / 14f));
            else if (h < 0f)
                ui = Mathf.Lerp(temp * 0.8f, 2f, Mathf.InverseLerp(-2.5f, 0f, h));
            else if (h < s.beachHeight)
                ui = 2f;
            else
                ui = 2f + Mathf.InverseLerp(s.beachHeight, s.beachHeight + 2.5f, h);

            float steep = Mathf.Clamp01((0.75f - normal.y) / 0.25f);
            float depth = d.SurfaceHeight(w.x, w.z) - w.y;
            float underground = Mathf.Clamp01((depth - 2.5f) / 2f);
            float vi = Mathf.Max(steep, underground);

            return new Vector2((ui + 0.5f) / 4f, (vi + 0.5f) / 2f);
        }

        bool BuildWater(WorldDensity density, WorldSettings s, Vector3 origin, int n, Material waterMat)
        {
            float ly = s.seaLevel - origin.y;
            if (ly < 0f || ly >= n) return false; // permukaan laut tidak melewati chunk ini

            // Grid rapat 1m agar gelombang Gerstner (vertex shader) tampak halus & bergulung
            const int res = 1;
            int q = n / res;
            int g = q + 1;

            float[] depthAt = new float[g * g];
            bool anyWet = false;
            for (int j = 0; j < g; j++)
                for (int i = 0; i < g; i++)
                {
                    float d = s.seaLevel - density.SurfaceHeight(origin.x + i * res, origin.z + j * res);
                    depthAt[i + g * j] = d;
                    if (d > -0.5f) anyWet = true;
                }
            if (!anyWet) return false;

            WV.Clear(); WUV.Clear(); WD.Clear(); WT.Clear();
            for (int j = 0; j < g; j++)
                for (int i = 0; i < g; i++)
                {
                    float wx = origin.x + i * res;
                    float wz = origin.z + j * res;
                    WV.Add(new Vector3(i * res, ly, j * res));
                    WUV.Add(new Vector2(wx * 0.05f, wz * 0.05f));
                    WD.Add(new Vector2(depthAt[i + g * j], 0f)); // UV1.x = kedalaman air (dipakai shader)
                }

            for (int j = 0; j < q; j++)
                for (int i = 0; i < q; i++)
                {
                    int v00 = i + g * j, v10 = (i + 1) + g * j, v01 = i + g * (j + 1), v11 = (i + 1) + g * (j + 1);
                    // Sel dibuat jika ada sudut yang cukup basah (air tidak muncul di tengah daratan)
                    if (!(depthAt[v00] > -0.5f || depthAt[v10] > -0.5f || depthAt[v01] > -0.5f || depthAt[v11] > -0.5f)) continue;
                    WT.Add(v00); WT.Add(v01); WT.Add(v11);
                    WT.Add(v00); WT.Add(v11); WT.Add(v10);
                }
            if (WT.Count == 0) return false;

            waterMesh = new Mesh { name = "WaterMesh" };
            waterMesh.SetVertices(WV);
            waterMesh.SetUVs(0, WUV);
            waterMesh.SetUVs(1, WD);
            waterMesh.SetTriangles(WT, 0);
            waterMesh.RecalculateNormals();
            waterMesh.RecalculateBounds();

            // Perlebar bounds karena vertex shader menggeser permukaan naik-turun & menyamping
            Bounds wb = waterMesh.bounds;
            wb.Expand(new Vector3(6f, 6f, 6f));
            waterMesh.bounds = wb;

            var go = new GameObject("Water");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            waterRenderer = mr;
            return true;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (waterMesh != null) Destroy(waterMesh);
        }
    }
}
