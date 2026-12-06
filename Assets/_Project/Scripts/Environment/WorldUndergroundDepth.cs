using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eldara
{
    /// <summary>
    /// Membangun lapisan kedalaman bawah tanah setebal 64 meter (Y = 0 s.d. -64m) ala dunia Minecraft
    /// menggunakan dua lapisan alami:
    /// 1. Lapisan Tanah (Dirt)  : Y = 0 s.d. ~ -10m
    /// 2. Lapisan Batu  (Stone) : Y = ~ -10m s.d. -64m (lengkap dengan penutup dasar di Y = -64m)
    /// Dilengkapi dinding tebing tepi dunia serta sekat penampang dalam agar tetap terlihat padat
    /// baik dari luar batas peta maupun saat dipotong kamera Scene View (mode Iso/samping).
    /// </summary>
    public class WorldUndergroundDepth : MonoBehaviour
    {
        public const string RootObjectName = "--- UNDERGROUND DEPTH (64M) ---";
        public const float DefaultDepthMeters = 64f;
        public const float DefaultDirtThickness = 10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureUndergroundAtRuntime()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name == "MainMenu") return;
            if (GameObject.Find(RootObjectName) != null) return;

            BuildForActiveScene(null, null, null);
        }

        public static GameObject BuildForActiveScene(Material dirtMat, Material stoneMat, Mesh prebuiltMesh)
        {
            var existing = GameObject.Find(RootObjectName);
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing);
                else DestroyImmediate(existing);
            }

            Bounds groundBounds = DetectGroundBounds(out SwampBiomeGenerator swampGen);
            float centerX = groundBounds.center.x;
            float centerZ = groundBounds.center.z;
            float sizeX = Mathf.Max(40f, groundBounds.size.x);
            float sizeZ = Mathf.Max(40f, groundBounds.size.z);
            float surfaceBaseY = swampGen != null ? 0f : groundBounds.max.y;
            float bottomY = surfaceBaseY - DefaultDepthMeters;

            if (dirtMat == null) dirtMat = CreateRuntimeDirtMaterial();
            if (stoneMat == null) stoneMat = CreateRuntimeStoneMaterial();

            Mesh mesh = prebuiltMesh;
            if (mesh == null)
            {
                Func<float, float, float> heightSampler = null;
                bool hasSmoothCaves = false;
                if (swampGen != null)
                {
                    heightSampler = (wx, wz) => swampGen.Height(wx, wz);
                }
                else if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) != null)
                {
                    heightSampler = SmoothMinecraftWorldGenerator.SampleHeight;
                    hasSmoothCaves = true;
                }
                mesh = GenerateStrataMesh(
                    centerX, centerZ, sizeX, sizeZ,
                    surfaceBaseY, bottomY, DefaultDirtThickness,
                    heightSampler,
                    hasSmoothCaves
                );
            }

            var root = new GameObject(RootObjectName);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            var visualGo = new GameObject("Underground_Strata_Mesh");
            visualGo.transform.SetParent(root.transform, false);

            var mf = visualGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = visualGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new Material[] { dirtMat, stoneMat };
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Collider dasar batuan induk (Bedrock) di Y = -64m agar ruang gua bawah tanah (Y = 0 s.d. -60m) bebas dijelajahi pemain
            var colGo = new GameObject("Underground_BedrockCollider");
            colGo.transform.SetParent(root.transform, false);
            colGo.transform.position = new Vector3(centerX, bottomY - 2f, centerZ);
            var box = colGo.AddComponent<BoxCollider>();
            box.size = new Vector3(sizeX + 20f, 4f, sizeZ + 20f);
            box.isTrigger = false;

            return root;
        }

        public static Bounds DetectGroundBounds(out SwampBiomeGenerator swampGen)
        {
            swampGen = FindFirstObjectByType<SwampBiomeGenerator>();
            if (swampGen != null)
            {
                float ws = Mathf.Max(50f, swampGen.worldSize);
                return new Bounds(swampGen.transform.position, new Vector3(ws, 0f, ws));
            }

            var groundGo = GameObject.Find("Ground");
            if (groundGo != null)
            {
                var r = groundGo.GetComponent<Renderer>();
                if (r != null && r.bounds.size.x > 10f)
                {
                    return r.bounds;
                }
                Vector3 s = groundGo.transform.lossyScale;
                return new Bounds(groundGo.transform.position, new Vector3(s.x * 10f, 0f, s.z * 10f));
            }

            var terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.terrainData != null)
            {
                Vector3 ts = terrain.terrainData.size;
                Vector3 tp = terrain.transform.position;
                return new Bounds(new Vector3(tp.x + ts.x * 0.5f, tp.y, tp.z + ts.z * 0.5f), new Vector3(ts.x, 0f, ts.z));
            }

            return new Bounds(Vector3.zero, new Vector3(1000f, 0f, 1000f));
        }

        /// <summary>
        /// Menghasilkan 1 Mesh gabungan ringan dengan 2 submesh:
        /// Submesh 0 = Tanah (Dirt), Submesh 1 = Batu (Stone).
        /// Mencakup 4 tebing batas luar peta, sekat penampang dalam (agar tampak padat saat kamera memotong di Scene View),
        /// serta penutup plafon bawah permukaan, bidang transisi tanah-batu, dan dasar batu di Y = -64m.
        /// </summary>
        public static Mesh GenerateStrataMesh(
            float centerX, float centerZ, float sizeX, float sizeZ,
            float surfaceBaseY, float bottomY, float dirtThickness,
            Func<float, float, float> heightSampler = null,
            bool carveCaveZones = false)
        {
            float minX = centerX - sizeX * 0.5f;
            float maxX = centerX + sizeX * 0.5f;
            float minZ = centerZ - sizeZ * 0.5f;
            float maxZ = centerZ + sizeZ * 0.5f;

            // Jarak antar sekat penampang dalam: ~25m; dinding tepi luar memakai resolusi tinggi (setiap 2.5m) agar pas 100% dengan kontur bukit!
            int ribsX = Mathf.Clamp(Mathf.RoundToInt(sizeX / 25f), 12, 40);
            int ribsZ = Mathf.Clamp(Mathf.RoundToInt(sizeZ / 25f), 12, 40);
            int innerSegsX = Mathf.Clamp(Mathf.RoundToInt(sizeX / 25f), 16, 40);
            int innerSegsZ = Mathf.Clamp(Mathf.RoundToInt(sizeZ / 25f), 16, 40);
            int outerSegsX = Mathf.Clamp(Mathf.RoundToInt(sizeX / 2.5f), 64, 400);
            int outerSegsZ = Mathf.Clamp(Mathf.RoundToInt(sizeZ / 2.5f), 64, 400);

            var verts = new List<Vector3>(49152);
            var norms = new List<Vector3>(49152);
            var uvs   = new List<Vector2>(49152);
            var dirtTris  = new List<int>(65536);
            var stoneTris = new List<int>(65536);

            const float dirtTileSize = 8f;
            const float stoneTileSize = 10f;

            bool IsInsideCaveOrLakeCorridor(float x, float z)
            {
                if (!carveCaveZones) return false;
                if (SmoothMinecraftWorldGenerator.EvaluateSurfaceOpeningSdf(x, z) < 28f) return true;

                Vector2 p = new Vector2(x, z);
                for (int c = 0; c < SmoothMinecraftWorldGenerator.CaveEntrances.Length; c++)
                {
                    var ce = SmoothMinecraftWorldGenerator.CaveEntrances[c];
                    Vector2 caveMid = ce.entranceXZ + ce.inwardDirXZ * 32f;
                    if ((p - caveMid).sqrMagnitude < 58f * 58f) return true;
                }
                for (int l = 0; l < SmoothMinecraftWorldGenerator.NaturalLakes.Length; l++)
                {
                    var lk = SmoothMinecraftWorldGenerator.NaturalLakes[l];
                    float lr = lk.radius + 16f;
                    if ((p - lk.centerXZ).sqrMagnitude < lr * lr) return true;
                }
                return false;
            }

            float SampleTopY(float x, float z, bool isOuterWall)
            {
                float top = heightSampler != null ? heightSampler(x, z) : surfaceBaseY;
                if (isOuterWall) return top;

                // PENTING: Sekat penampang DALAM wajib selalu berada di bawah permukaan tanah (<= -0.6m)
                // agar garis lurus antar-titik sekat TIDAK PERNAH menembus keluar lereng bukit atau lembah jalan!
                return Mathf.Min(top - 1.5f, -0.60f);
            }

            float SampleDirtBottomY(float x, float z, float topY)
            {
                // Gelombang organik halus (+/- 1.1m) pada batas tanah dan batu
                float wave = Mathf.Sin(x * 0.045f + z * 0.031f) * 0.75f
                           + Mathf.Cos(x * 0.11f - z * 0.085f) * 0.40f;
                float b = topY - dirtThickness + wave;
                return Mathf.Clamp(b, bottomY + 4f, topY - 2.5f);
            }

            // Helper untuk membuat pita vertikal (Dirt di atas, Stone di bawah)
            void AddVerticalSectionLine(bool alongX, float fixedCoord, bool isOuterMin, bool isOuterMax)
            {
                bool isOuter = isOuterMin || isOuterMax;
                int segs = isOuter ? (alongX ? outerSegsX : outerSegsZ) : (alongX ? innerSegsX : innerSegsZ);
                float start = alongX ? minX : minZ;
                float length = alongX ? sizeX : sizeZ;

                // Normal sedikit diarahkan ke atas agar semua sisi tebing tetap mendapat cahaya matahari & langit secara merata
                Vector3 nFrontHoriz = alongX ? Vector3.back : Vector3.left;
                Vector3 nBackHoriz  = -nFrontHoriz;
                Vector3 nFront = (nFrontHoriz + Vector3.up * 0.48f).normalized;
                Vector3 nBack  = (nBackHoriz  + Vector3.up * 0.48f).normalized;

                AddStripSide(true, nFront);
                AddStripSide(false, nBack);

                void AddStripSide(bool frontFace, Vector3 normal)
                {
                    // 1) Pita Tanah (Dirt)
                    int baseDirt = verts.Count;
                    for (int i = 0; i <= segs; i++)
                    {
                        float t = i / (float)segs;
                        float run = start + t * length;
                        float wx = alongX ? run : fixedCoord;
                        float wz = alongX ? fixedCoord : run;

                        float topY = SampleTopY(wx, wz, isOuter);
                        float midY = SampleDirtBottomY(wx, wz, topY);

                        verts.Add(new Vector3(wx, topY, wz));
                        verts.Add(new Vector3(wx, midY, wz));
                        norms.Add(normal);
                        norms.Add(normal);
                        uvs.Add(new Vector2(run / dirtTileSize, topY / dirtTileSize));
                        uvs.Add(new Vector2(run / dirtTileSize, midY / dirtTileSize));
                    }

                    for (int i = 0; i < segs; i++)
                    {
                        if (!isOuter)
                        {
                            float x0 = alongX ? (start + (i / (float)segs) * length) : fixedCoord;
                            float z0 = alongX ? fixedCoord : (start + (i / (float)segs) * length);
                            float x1 = alongX ? (start + ((i + 1) / (float)segs) * length) : fixedCoord;
                            float z1 = alongX ? fixedCoord : (start + ((i + 1) / (float)segs) * length);
                            float mx = (x0 + x1) * 0.5f;
                            float mz = (z0 + z1) * 0.5f;
                            if (IsInsideCaveOrLakeCorridor(mx, mz) ||
                                IsInsideCaveOrLakeCorridor(x0, z0) ||
                                IsInsideCaveOrLakeCorridor(x1, z1)) continue;
                        }

                        int a = baseDirt + i * 2;
                        int b = a + 1;
                        int c = a + 2;
                        int d = a + 3;
                        if (frontFace)
                        {
                            dirtTris.Add(a); dirtTris.Add(c); dirtTris.Add(b);
                            dirtTris.Add(c); dirtTris.Add(d); dirtTris.Add(b);
                        }
                        else
                        {
                            dirtTris.Add(a); dirtTris.Add(b); dirtTris.Add(c);
                            dirtTris.Add(c); dirtTris.Add(b); dirtTris.Add(d);
                        }
                    }

                    // 2) Pita Batu (Stone) dari batas tanah hingga Y = -64m
                    int baseStone = verts.Count;
                    for (int i = 0; i <= segs; i++)
                    {
                        float t = i / (float)segs;
                        float run = start + t * length;
                        float wx = alongX ? run : fixedCoord;
                        float wz = alongX ? fixedCoord : run;

                        float topY = SampleTopY(wx, wz, isOuter);
                        float midY = SampleDirtBottomY(wx, wz, topY);

                        verts.Add(new Vector3(wx, midY, wz));
                        verts.Add(new Vector3(wx, bottomY, wz));
                        norms.Add(normal);
                        norms.Add(normal);
                        uvs.Add(new Vector2(run / stoneTileSize, midY / stoneTileSize));
                        uvs.Add(new Vector2(run / stoneTileSize, bottomY / stoneTileSize));
                    }

                    for (int i = 0; i < segs; i++)
                    {
                        if (!isOuter)
                        {
                            float x0 = alongX ? (start + (i / (float)segs) * length) : fixedCoord;
                            float z0 = alongX ? fixedCoord : (start + (i / (float)segs) * length);
                            float x1 = alongX ? (start + ((i + 1) / (float)segs) * length) : fixedCoord;
                            float z1 = alongX ? fixedCoord : (start + ((i + 1) / (float)segs) * length);
                            float mx = (x0 + x1) * 0.5f;
                            float mz = (z0 + z1) * 0.5f;
                            if (IsInsideCaveOrLakeCorridor(mx, mz) ||
                                IsInsideCaveOrLakeCorridor(x0, z0) ||
                                IsInsideCaveOrLakeCorridor(x1, z1)) continue;
                        }

                        int a = baseStone + i * 2;
                        int b = a + 1;
                        int c = a + 2;
                        int d = a + 3;
                        if (frontFace)
                        {
                            stoneTris.Add(a); stoneTris.Add(c); stoneTris.Add(b);
                            stoneTris.Add(c); stoneTris.Add(d); stoneTris.Add(b);
                        }
                        else
                        {
                            stoneTris.Add(a); stoneTris.Add(b); stoneTris.Add(c);
                            stoneTris.Add(c); stoneTris.Add(b); stoneTris.Add(d);
                        }
                    }
                }
            }

            // Garis melintang sumbu X (Z tetap: dari minZ ke maxZ, termasuk dinding Selatan & Utara)
            for (int r = 0; r <= ribsZ; r++)
            {
                float z = Mathf.Lerp(minZ, maxZ, r / (float)ribsZ);
                AddVerticalSectionLine(true, z, r == 0, r == ribsZ);
            }

            // Garis melintang sumbu Z (X tetap: dari minX ke maxX, termasuk dinding Barat & Timur)
            for (int r = 0; r <= ribsX; r++)
            {
                float x = Mathf.Lerp(minX, maxX, r / (float)ribsX);
                AddVerticalSectionLine(false, x, r == 0, r == ribsX);
            }

            // Helper bidang horizontal
            void AddHorizontalCap(float yLevel, bool faceUp, List<int> targetTris, float tileSize, Vector3 customNormal)
            {
                int idx = verts.Count;
                verts.Add(new Vector3(minX, yLevel, minZ));
                verts.Add(new Vector3(maxX, yLevel, minZ));
                verts.Add(new Vector3(maxX, yLevel, maxZ));
                verts.Add(new Vector3(minX, yLevel, maxZ));

                for (int k = 0; k < 4; k++) norms.Add(customNormal);

                uvs.Add(new Vector2(minX / tileSize, minZ / tileSize));
                uvs.Add(new Vector2(maxX / tileSize, minZ / tileSize));
                uvs.Add(new Vector2(maxX / tileSize, maxZ / tileSize));
                uvs.Add(new Vector2(minX / tileSize, maxZ / tileSize));

                if (faceUp)
                {
                    targetTris.Add(idx + 0); targetTris.Add(idx + 3); targetTris.Add(idx + 2);
                    targetTris.Add(idx + 0); targetTris.Add(idx + 2); targetTris.Add(idx + 1);
                }
                else
                {
                    targetTris.Add(idx + 0); targetTris.Add(idx + 2); targetTris.Add(idx + 3);
                    targetTris.Add(idx + 0); targetTris.Add(idx + 1); targetTris.Add(idx + 2);
                }
            }

            if (!carveCaveZones)
            {
                float ceilingY = heightSampler != null ? -1.25f : (surfaceBaseY - 0.04f);
                AddHorizontalCap(ceilingY, false, dirtTris, dirtTileSize, Vector3.up * 0.35f + Vector3.back * 0.93f);

                float midCapY = surfaceBaseY - dirtThickness;
                AddHorizontalCap(midCapY, true, stoneTris, stoneTileSize, Vector3.up);
                AddHorizontalCap(midCapY, false, dirtTris, dirtTileSize, Vector3.up * 0.35f + Vector3.forward * 0.93f);
            }

            // Penutup dasar Batu di Y = -64m (menghadap atas & bawah sehingga tertutup rapat dari bawah peta)
            AddHorizontalCap(bottomY, true, stoneTris, stoneTileSize, Vector3.up);
            AddHorizontalCap(bottomY, false, stoneTris, stoneTileSize, (Vector3.down + Vector3.up * 0.2f).normalized);

            var mesh = new Mesh
            {
                name = "Mesh_UndergroundDepth_64m",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(dirtTris, 0);
            mesh.SetTriangles(stoneTris, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateRuntimeDirtMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "M_Underground_Dirt_Runtime" };
            var tex = MakeProceduralNoiseTex(128, new Color(0.45f, 0.31f, 0.18f), new Color(0.34f, 0.23f, 0.13f), 71);
            ApplyLitProps(mat, tex, Color.white, 0.05f, new Color(0.05f, 0.035f, 0.02f));
            return mat;
        }

        private static Material CreateRuntimeStoneMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "M_Underground_Stone_Runtime" };
            var tex = MakeProceduralNoiseTex(128, new Color(0.46f, 0.47f, 0.49f), new Color(0.32f, 0.33f, 0.35f), 137);
            ApplyLitProps(mat, tex, Color.white, 0.10f, new Color(0.04f, 0.04f, 0.045f));
            return mat;
        }

        public static void ApplyLitProps(Material mat, Texture2D baseTex, Color tint, float smoothness, Color subtleEmission)
        {
            if (mat.HasProperty("_BaseMap") && baseTex != null) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("_MainTex") && baseTex != null) mat.SetTexture("_MainTex", baseTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", subtleEmission);
        }

        private static Texture2D MakeProceduralNoiseTex(int size, Color cA, Color cB, int seedOffset)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n1 = Mathf.PerlinNoise((x + seedOffset) * 0.12f, (y + seedOffset) * 0.12f);
                    float n2 = Mathf.PerlinNoise((x + seedOffset) * 0.37f, (y + seedOffset) * 0.37f) * 0.35f;
                    px[y * size + x] = Color.Lerp(cA, cB, Mathf.Clamp01(n1 * 0.75f + n2));
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
