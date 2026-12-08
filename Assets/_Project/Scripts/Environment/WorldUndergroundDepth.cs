using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eldara
{
    /// <summary>
    /// Membangun lapisan kedalaman bawah tanah setebal 64 meter (Y = 0 s.d. -64m) ala dunia Minecraft
    /// menggunakan dua komponen terpadu:
    /// 1. 4 Dinding Tebing Tepi Luar + Alas Bedrock (Y = -64m): terlihat padat dari luar batas dunia.
    /// 2. Penampang Padat Otomatis berbasis Heightmap (Eldara/UndergroundCrossSectionURP): saat kamera
    ///    Scene View dalam mode Orthographic (Iso / Back / Front / Left / Right) memotong ke dalam dunia,
    ///    area di bawah permukaan tanah tampil 100% padat berlapis (Tanah -> Batu -> Deepslate -> Bedrock)
    ///    mengikuti kontur bukit &amp; danau tanpa sekat kisi segitiga dan tanpa ruang kosong berlubang.
    /// </summary>
    [ExecuteAlways]
    public class WorldUndergroundDepth : MonoBehaviour
    {
        public const string RootObjectName = "--- UNDERGROUND DEPTH (64M) ---";
        public const float DefaultDepthMeters = 64f;
        public const float DefaultDirtThickness = 11f;
        public const int CurrentMeshVersion = 4;

        private const float HeightEncodeMin = -32f;
        private const float HeightEncodeMax = 128f;
        private const int HeightMapResolution = 128;

        [SerializeField] public int meshVersion = CurrentMeshVersion;
        [SerializeField] public Vector4 worldXZMinSize = new Vector4(-500f, -500f, 1000f, 1000f);
        [SerializeField] public float surfaceBaseY = 0f;
        [SerializeField] public float bottomY = -64f;
        [SerializeField] public float dirtThickness = DefaultDirtThickness;
        [SerializeField] public Shader crossSectionShader;

        // Objek penampang padat runtime/editor (HideAndDontSave agar tidak mengotori Hierarchy / ukuran scene)
        private GameObject runtimeSliceGo;
        private Mesh runtimeSliceMesh;
        private Material runtimeSliceMat;
        private Texture2D runtimeHeightTex;
        private Texture2D runtimeFallbackDirtTex;
        private Texture2D runtimeFallbackStoneTex;

        private void OnEnable()
        {
            RefreshCrossSectionSlice();
        }

        private void OnDisable()
        {
            CleanupCrossSectionSlice();
        }

        private void OnDestroy()
        {
            CleanupCrossSectionSlice();
        }

        public void RefreshCrossSectionSlice()
        {
            CleanupCrossSectionSlice();

            // Penampang Orthographic ini hanya dipakai oleh Scene View di Editor — lewati saat Play Mode agar loading instan!
            if (Application.isPlaying) return;

            Shader sliceShader = crossSectionShader != null
                ? crossSectionShader
                : Shader.Find("Eldara/UndergroundCrossSectionURP");
            if (sliceShader == null) return;
            crossSectionShader = sliceShader;

            float minX = worldXZMinSize.x;
            float minZ = worldXZMinSize.y;
            float sizeX = Mathf.Max(40f, worldXZMinSize.z);
            float sizeZ = Mathf.Max(40f, worldXZMinSize.w);
            float centerX = minX + sizeX * 0.5f;
            float centerZ = minZ + sizeZ * 0.5f;

            // 1. Bangun tekstur heightmap 256x256 dari fungsi permukaan asli scene
            Func<float, float, float> sampler = ResolveActiveHeightSampler();
            runtimeHeightTex = BakeHeightMapTexture(minX, minZ, sizeX, sizeZ, surfaceBaseY, sampler);

            // 2. Ambil tekstur Dirt & Stone yang sama dengan dinding tepi luar agar warna & pola serasi 100%
            Texture dirtTex = null;
            Texture stoneTex = null;
            var strataTr = transform.Find("Underground_Strata_Mesh");
            var strataMr = strataTr != null ? strataTr.GetComponent<MeshRenderer>() : GetComponentInChildren<MeshRenderer>();
            if (strataMr != null && strataMr.sharedMaterials != null)
            {
                if (strataMr.sharedMaterials.Length > 0 && strataMr.sharedMaterials[0] != null)
                    dirtTex = ExtractMainTex(strataMr.sharedMaterials[0]);
                if (strataMr.sharedMaterials.Length > 1 && strataMr.sharedMaterials[1] != null)
                    stoneTex = ExtractMainTex(strataMr.sharedMaterials[1]);
            }

            if (dirtTex == null)
            {
                runtimeFallbackDirtTex = MakeProceduralNoiseTex(128, new Color(0.45f, 0.31f, 0.18f), new Color(0.34f, 0.23f, 0.13f), 71);
                runtimeFallbackDirtTex.hideFlags = HideFlags.HideAndDontSave;
                dirtTex = runtimeFallbackDirtTex;
            }
            if (stoneTex == null)
            {
                runtimeFallbackStoneTex = MakeProceduralNoiseTex(128, new Color(0.46f, 0.47f, 0.49f), new Color(0.32f, 0.33f, 0.35f), 137);
                runtimeFallbackStoneTex.hideFlags = HideFlags.HideAndDontSave;
                stoneTex = runtimeFallbackStoneTex;
            }

            // 3. Buat material penampang padat URP
            runtimeSliceMat = new Material(sliceShader)
            {
                name = "M_UndergroundCrossSection_Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
            runtimeSliceMat.SetTexture("_DirtTex", dirtTex);
            runtimeSliceMat.SetTexture("_StoneTex", stoneTex);
            runtimeSliceMat.SetTexture("_HeightMap", runtimeHeightTex);
            runtimeSliceMat.SetVector("_WorldXZ", new Vector4(minX, minZ, sizeX, sizeZ));
            runtimeSliceMat.SetVector("_DepthParams", new Vector4(bottomY, dirtThickness, HeightEncodeMin, HeightEncodeMax));
            runtimeSliceMat.SetVector("_TileParams", new Vector4(8f, 10f, 0f, 0f));

            // 4. Buat 1 quad fullscreen (diproyeksikan tepat di near-plane kamera Orthographic oleh vertex shader)
            runtimeSliceMesh = new Mesh
            {
                name = "Mesh_UndergroundCrossSectionQuad",
                hideFlags = HideFlags.HideAndDontSave
            };
            runtimeSliceMesh.SetVertices(new[]
            {
                new Vector3(-1f, -1f, 0f),
                new Vector3( 1f, -1f, 0f),
                new Vector3( 1f,  1f, 0f),
                new Vector3(-1f,  1f, 0f)
            });
            runtimeSliceMesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            runtimeSliceMesh.bounds = new Bounds(
                new Vector3(centerX, (surfaceBaseY + bottomY) * 0.5f, centerZ),
                new Vector3(sizeX + 1200f, 1200f, sizeZ + 1200f)
            );

            runtimeSliceGo = new GameObject("Underground_CrossSection_Slice")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            runtimeSliceGo.transform.SetParent(transform, false);
            runtimeSliceGo.transform.localPosition = Vector3.zero;
            runtimeSliceGo.transform.localRotation = Quaternion.identity;
            runtimeSliceGo.transform.localScale = Vector3.one;

            var mf = runtimeSliceGo.AddComponent<MeshFilter>();
            mf.sharedMesh = runtimeSliceMesh;

            var mr = runtimeSliceGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = runtimeSliceMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void CleanupCrossSectionSlice()
        {
            DestroySafe(runtimeSliceGo);          runtimeSliceGo = null;
            DestroySafe(runtimeSliceMesh);        runtimeSliceMesh = null;
            DestroySafe(runtimeSliceMat);         runtimeSliceMat = null;
            DestroySafe(runtimeHeightTex);        runtimeHeightTex = null;
            DestroySafe(runtimeFallbackDirtTex);  runtimeFallbackDirtTex = null;
            DestroySafe(runtimeFallbackStoneTex); runtimeFallbackStoneTex = null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static Texture ExtractMainTex(Material mat)
        {
            if (mat == null) return null;
            if (mat.HasProperty("_BaseMap"))
            {
                var t = mat.GetTexture("_BaseMap");
                if (t != null) return t;
            }
            if (mat.HasProperty("_MainTex"))
                return mat.GetTexture("_MainTex");
            return null;
        }

        private static Func<float, float, float> ResolveActiveHeightSampler()
        {
            var swampGen = FindFirstObjectByType<SwampBiomeGenerator>();
            if (swampGen != null)
                return (wx, wz) => swampGen.Height(wx, wz);

            var scene = SceneManager.GetActiveScene();
            if ((scene.IsValid() && scene.name.Contains("SampleScene")) ||
                GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) != null)
            {
                return SmoothMinecraftWorldGenerator.SampleHeight;
            }

            return null;
        }

        private static Texture2D BakeHeightMapTexture(
            float minX, float minZ, float sizeX, float sizeZ,
            float fallbackY, Func<float, float, float> sampler)
        {
            int res = sampler != null ? HeightMapResolution : 4;
            TextureFormat fmt = SystemInfo.SupportsTextureFormat(TextureFormat.RHalf)
                ? TextureFormat.RHalf
                : TextureFormat.RGBA32;

            var tex = new Texture2D(res, res, fmt, mipChain: false, linear: true)
            {
                name = "Tex_UndergroundSurfaceHeight",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var cols = new Color[res * res];
            float invRange = 1f / (HeightEncodeMax - HeightEncodeMin);
            float denom = Mathf.Max(1f, res - 1);

            for (int iz = 0; iz < res; iz++)
            {
                float wz = minZ + (iz / denom) * sizeZ;
                int row = iz * res;
                for (int ix = 0; ix < res; ix++)
                {
                    float wx = minX + (ix / denom) * sizeX;
                    float h = sampler != null ? sampler(wx, wz) : fallbackY;
                    float hNorm = Mathf.Clamp01((h - HeightEncodeMin) * invRange);
                    cols[row + ix] = new Color(hNorm, hNorm, hNorm, 1f);
                }
            }

            tex.SetPixels(cols);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureUndergroundAtRuntime()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name == "MainMenu") return;

            var existing = GameObject.Find(RootObjectName);
            if (existing != null)
            {
                var marker = existing.GetComponent<WorldUndergroundDepth>();
                if (marker != null && marker.meshVersion >= CurrentMeshVersion) return;

                var mr = existing.GetComponentInChildren<MeshRenderer>();
                Material oldDirt = mr != null && mr.sharedMaterials != null && mr.sharedMaterials.Length > 0 ? mr.sharedMaterials[0] : null;
                Material oldStone = mr != null && mr.sharedMaterials != null && mr.sharedMaterials.Length > 1 ? mr.sharedMaterials[1] : null;
                BuildForActiveScene(oldDirt, oldStone, null);
                return;
            }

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

            // Pasang WorldUndergroundDepth SETELAH Underground_Strata_Mesh siap agar tekstur Dirt & Stone langsung tersalin ke penampang padat
            var depthComp = root.AddComponent<WorldUndergroundDepth>();
            depthComp.meshVersion = CurrentMeshVersion;
            depthComp.worldXZMinSize = new Vector4(centerX - sizeX * 0.5f, centerZ - sizeZ * 0.5f, sizeX, sizeZ);
            depthComp.surfaceBaseY = surfaceBaseY;
            depthComp.bottomY = bottomY;
            depthComp.dirtThickness = DefaultDirtThickness;
            depthComp.crossSectionShader = Shader.Find("Eldara/UndergroundCrossSectionURP");
            depthComp.RefreshCrossSectionSlice();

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

            if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) != null)
            {
                float full = SmoothMinecraftWorldGenerator.WorldHalfSize * 2f;
                return new Bounds(Vector3.zero, new Vector3(full, 0f, full));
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
        /// Mencakup 4 tebing batas luar peta (resolusi tinggi mengikuti kontur bukit)
        /// dan penutup dasar batu/bedrock di Y = -64m tanpa sekat kisi dalam yang memotong kamera.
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

            // Dinding tepi luar memakai resolusi tinggi (setiap ~2.5m) agar pas 100% dengan kontur bukit & lembah!
            int outerSegsX = Mathf.Clamp(Mathf.RoundToInt(sizeX / 2.5f), 64, 400);
            int outerSegsZ = Mathf.Clamp(Mathf.RoundToInt(sizeZ / 2.5f), 64, 400);

            var verts = new List<Vector3>(16384);
            var norms = new List<Vector3>(16384);
            var uvs   = new List<Vector2>(16384);
            var dirtTris  = new List<int>(24576);
            var stoneTris = new List<int>(24576);

            const float dirtTileSize = 8f;
            const float stoneTileSize = 10f;

            float SampleTopY(float x, float z)
            {
                return heightSampler != null ? heightSampler(x, z) : surfaceBaseY;
            }

            float SampleDirtBottomY(float x, float z, float topY)
            {
                // Batas tanah-batu horizontal stabil (tidak ikut membengkok tajam di bawah cekungan danau)
                float strataRef = Mathf.Max(0f, topY * 0.30f);
                float wave = Mathf.Sin(x * 0.045f + z * 0.031f) * 0.35f
                           + Mathf.Cos(x * 0.11f - z * 0.085f) * 0.20f;
                float b = strataRef - dirtThickness + wave;
                return Mathf.Clamp(b, bottomY + 6f, topY);
            }

            // Helper untuk membuat 4 dinding tebing tepi luar peta (Dirt di atas, Stone di bawah)
            void AddOuterPerimeterWall(bool alongX, float fixedCoord)
            {
                int segs = alongX ? outerSegsX : outerSegsZ;
                float start = alongX ? minX : minZ;
                float length = alongX ? sizeX : sizeZ;

                // Normal akurat sesuai winding Unity left-handed (+X x -Y = -Z; +Z x -Y = +X)
                Vector3 nFrontHoriz = alongX ? Vector3.back : Vector3.right;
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

                        float topY = SampleTopY(wx, wz);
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

                        float topY = SampleTopY(wx, wz);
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

            // Hanya 4 dinding batas luar dunia (Selatan, Utara, Barat, Timur) — bersih tanpa kisi sekat di dalam tanah!
            AddOuterPerimeterWall(true,  minZ);
            AddOuterPerimeterWall(true,  maxZ);
            AddOuterPerimeterWall(false, minX);
            AddOuterPerimeterWall(false, maxX);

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

            // Penutup dasar Batu/Bedrock di Y = -64m (menghadap atas & bawah sehingga tertutup rapat dari bawah peta)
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
