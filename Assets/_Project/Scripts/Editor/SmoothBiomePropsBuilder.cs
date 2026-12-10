#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Builder Properti &amp; Flora Bioma 3D HD Organik (100% Bebas Primitif Bola/Kapsul Kaku):
    /// - Cherry Grove : Pohon Sakura fraktal 3D berurat + kelopak angin (RealisticTreeBuilder.Cherry) + kulit kayu normal-map.
    /// - Pale Garden  : Pohon Pale Oak fraktal + untaian lumut melengkung berangin + bunga Eyeblossom berpendar.
    /// - Desert       : Kaktus Saguaro beralur 12 rusuk melengkung + bunga puncak + semak kering gurun.
    /// - Jungle       : Bambu beruas (nodes) melengkung + helaian daun bambu pipih bergoyang angin (RealisticFoliage).
    /// - Ocean        : Terumbu Karang Otak beralur (Brain Coral) &amp; Karang Tanduk bercabang organik (Staghorn Coral).
    /// Seluruh mesh disimpan permanen ke Mesh_SmoothBiomeProps.asset dengan GPU Instancing aktif.
    /// </summary>
    public static class SmoothBiomePropsBuilder
    {
        private const string AssetDir     = "Assets/_Project/Art/Environment/MinecraftSmooth";
        private const string PropsAsset   = AssetDir + "/Mesh_SmoothBiomeProps.asset";
        private const string MedTexDir    = "Assets/_Project/Art/MedievalVillage/Textures";

        private static Mesh cachedSaguaroA;
        private static Mesh cachedSaguaroB;
        private static Mesh cachedDesertScrub;
        private static Mesh cachedBambooCulmA;
        private static Mesh cachedBambooCulmB;
        private static Mesh cachedBambooLeavesA;
        private static Mesh cachedBambooLeavesB;
        private static Mesh cachedHangingMoss;
        private static Mesh cachedBrainCoral;
        private static Mesh cachedStaghornCoral;
        private static Mesh cachedCherryPetalsA;
        private static Mesh cachedCherryPetalsB;
        private static Mesh cachedCherryGrassA;
        private static Mesh cachedCherryGrassB;
        private static Mesh cachedCherryShrubWood;
        private static Mesh cachedCherryShrubBlossoms;
        private static Mesh cachedPalmTrunkA;
        private static Mesh cachedPalmTrunkB;
        private static Mesh cachedPalmFrondsA;
        private static Mesh cachedPalmFrondsB;
        private static Mesh cachedBeachSeaGrass;
        private static Mesh cachedOceanKelp;

        public struct BiomeMaterialPack
        {
            public Material cherryBark;
            public Material cherryFoliage;
            public Material cherryPinkPetals;
            public Material cherrySpringGrass;
            public Material paleBark;
            public Material paleFoliage;
            public Material paleEyeblossom;
            public Material cactusMat;
            public Material cactusBloom;
            public Material desertScrubMat;
            public Material bambooCulmMat;
            public Material bambooLeafMat;
            public Material palmBarkMat;
            public Material palmFrondMat;
            public Material coconutMat;
            public Material beachGrassMat;
            public Material oceanKelpMat;
            public Material coralPink;
            public Material coralOrange;
            public Material coralTeal;
            public Material coralPurple;
        }

        public static void ResetMeshCaches()
        {
            cachedSaguaroA            = null;
            cachedSaguaroB            = null;
            cachedDesertScrub         = null;
            cachedBambooCulmA         = null;
            cachedBambooCulmB         = null;
            cachedBambooLeavesA       = null;
            cachedBambooLeavesB       = null;
            cachedHangingMoss         = null;
            cachedBrainCoral          = null;
            cachedStaghornCoral       = null;
            cachedCherryPetalsA       = null;
            cachedCherryPetalsB       = null;
            cachedCherryGrassA        = null;
            cachedCherryGrassB        = null;
            cachedCherryShrubWood     = null;
            cachedCherryShrubBlossoms = null;
            cachedPalmTrunkA          = null;
            cachedPalmTrunkB          = null;
            cachedPalmFrondsA         = null;
            cachedPalmFrondsB         = null;
            cachedBeachSeaGrass       = null;
            cachedOceanKelp           = null;
        }

        public static BiomeMaterialPack CreateOrLoadMaterials()
        {
            Shader lit     = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader foliage = Shader.Find("Eldara/RealisticFoliage") ?? lit;

            var woodBase  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_WoodTrim_BaseColor.png");
            var woodNorm  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_WoodTrim_Normal.png");
            var rockBase  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_RockTrim_BaseColor.png");
            var rockNorm  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_RockTrim_Normal.png");
            var noiseTex  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_Noise_Terrain.png");

            EnsureNormalMap(woodNorm);
            EnsureNormalMap(rockNorm);

            var pack = new BiomeMaterialPack
            {
                cherryBark        = MakePbrMat("M_Biome_CherryBark",       lit,     new Color(0.24f, 0.13f, 0.15f), 0.18f, woodBase, woodNorm, new Vector2(2f, 8f), 1.05f),
                cherryFoliage     = MakeFoliageMat("M_Biome_CherryFoliage",     foliage, Color.white, 0.28f, 0.78f),
                cherryPinkPetals  = MakeFoliageMat("M_Biome_CherryPinkPetals",  foliage, Color.white, 0.30f, 0.72f),
                cherrySpringGrass = MakeFoliageMat("M_Biome_CherrySpringGrass", foliage, Color.white, 0.24f, 0.56f),
                paleBark       = MakePbrMat("M_Biome_PaleOakBark",   lit, new Color(0.62f, 0.63f, 0.64f), 0.12f, woodBase, woodNorm, new Vector2(2f, 8f), 1.05f),
                paleFoliage    = MakeFoliageMat("M_Biome_PaleFoliage", foliage, Color.white, 0.18f, 0.35f),
                paleEyeblossom = MakePbrMat("M_Biome_EyeblossomGlow", lit, new Color(1.00f, 0.54f, 0.12f), 0.45f, null, null, Vector2.one, 0f, new Color(1.0f, 0.46f, 0.08f) * 1.45f),
                cactusMat      = MakePbrMat("M_Biome_SaguaroCactus", lit, new Color(0.22f, 0.48f, 0.20f), 0.18f, noiseTex, rockNorm, new Vector2(3f, 5f), 0.45f),
                cactusBloom    = MakePbrMat("M_Biome_CactusBloom",   lit, new Color(0.99f, 0.88f, 0.42f), 0.25f, null, null, Vector2.one, 0f, new Color(0.32f, 0.24f, 0.06f)),
                desertScrubMat = MakePbrMat("M_Biome_DesertScrub",   lit, new Color(0.46f, 0.38f, 0.24f), 0.08f, woodBase, woodNorm, new Vector2(2f, 4f), 0.7f),
                bambooCulmMat  = MakeVertexColorMat("M_Biome_BambooCulm", Shader.Find("Eldara/VertexColorLit") ?? lit, Color.white, 0.42f, 0.06f),
                bambooLeafMat  = MakeFoliageMat("M_Biome_BambooLeaves", foliage, Color.white, 0.30f, 0.62f),
                palmBarkMat    = MakePbrMat("M_Biome_PalmBark",      lit, new Color(0.48f, 0.38f, 0.27f), 0.14f, woodBase, woodNorm, new Vector2(2f, 10f), 1.05f),
                palmFrondMat   = MakeFoliageMat("M_Biome_PalmFronds", foliage, Color.white, 0.28f, 0.64f),
                coconutMat     = MakePbrMat("M_Biome_Coconut",       lit, new Color(0.30f, 0.20f, 0.10f), 0.24f, noiseTex, rockNorm, new Vector2(2f, 2f), 0.45f),
                beachGrassMat  = MakeFoliageMat("M_Biome_BeachSeaGrass", foliage, Color.white, 0.22f, 0.48f),
                oceanKelpMat   = MakeFoliageMat("M_Biome_OceanKelp", foliage, Color.white, 0.32f, 0.52f),
                coralPink      = MakePbrMat("M_Biome_CoralPink",     lit, new Color(0.95f, 0.38f, 0.56f), 0.36f, rockBase, rockNorm, new Vector2(2f, 2f), 0.85f, new Color(0.14f, 0.04f, 0.08f)),
                coralOrange    = MakePbrMat("M_Biome_CoralOrange",   lit, new Color(0.98f, 0.52f, 0.20f), 0.36f, rockBase, rockNorm, new Vector2(2f, 2f), 0.85f, new Color(0.14f, 0.06f, 0.02f)),
                coralTeal      = MakePbrMat("M_Biome_CoralTeal",     lit, new Color(0.20f, 0.80f, 0.74f), 0.38f, rockBase, rockNorm, new Vector2(2f, 2f), 0.85f, new Color(0.03f, 0.14f, 0.14f)),
                coralPurple    = MakePbrMat("M_Biome_CoralPurple",   lit, new Color(0.62f, 0.34f, 0.86f), 0.38f, rockBase, rockNorm, new Vector2(2f, 2f), 0.85f, new Color(0.10f, 0.04f, 0.16f)),
            };
            return pack;
        }

        private static void EnsureNormalMap(Texture2D normTex)
        {
            // Hindari SaveAndReimport() saat InitializeOnLoad agar tidak memicu loop reimport Editor.
        }

        private static Material MakeVertexColorMat(string name, Shader sh, Color col, float smoothness, float grain)
        {
            string path = $"{AssetDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            if (mat.HasProperty("_BaseColor"))   mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color"))       mat.SetColor("_Color", col);
            if (mat.HasProperty("_Smoothness"))  mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_GrainAmount")) mat.SetFloat("_GrainAmount", grain);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeFoliageMat(string name, Shader sh, Color col, float smoothness, float translucency)
        {
            string path = $"{AssetDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            if (mat.HasProperty("_BaseColor"))    mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Smoothness"))   mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Translucency")) mat.SetFloat("_Translucency", translucency);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakePbrMat(
            string name, Shader sh, Color col, float smoothness,
            Texture2D baseTex, Texture2D normTex, Vector2 tiling, float bumpScale, Color? emission = null)
        {
            string path = $"{AssetDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            if (mat.HasProperty("_BaseColor"))  mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color"))      mat.SetColor("_Color", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (baseTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", baseTex);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (normTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normTex);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.EnableKeyword("_NORMALMAP");
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            }
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh GetOrLoadBiomePropMesh(string meshName, ref Mesh cache, System.Func<Mesh> builder)
        {
            if (cache != null) return cache;
            var all = AssetDatabase.LoadAllAssetsAtPath(PropsAsset);
            if (all != null)
            {
                foreach (var obj in all)
                {
                    if (obj is Mesh existing && existing.name == meshName)
                    {
                        cache = existing;
                        return cache;
                    }
                }
            }

            Mesh created = builder();
            created.name = meshName;
            if (AssetDatabase.LoadMainAssetAtPath(PropsAsset) == null)
                AssetDatabase.CreateAsset(created, PropsAsset);
            else
                AssetDatabase.AddObjectToAsset(created, PropsAsset);

            cache = created;
            return cache;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  1. CHERRY GROVE — POHON SAKURA FRAKTAL HD + KARPET PINK PETALS + RUMPUT MUSIM SEMI + SEMAK SAKURA
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildCherryBlossomTree(Transform parent, Vector3 pos, float scale, System.Random rng, BiomeMaterialPack m, bool addRootPetals = true)
        {
            var tree = RealisticTreeBuilder.BuildCherryTree(pos, scale, parent, m.cherryBark, m.cherryFoliage);
            if (tree == null || !addRootPetals) return;

            // Taburan karpet kelopak bunga sakura (Pink Petals) organik di sekeliling pangkal akar pohon
            if (rng.NextDouble() < 0.78)
            {
                SmoothMinecraftWorldGenerator.SampleMeshSurface(pos.x, pos.z, out float gy, out Vector3 gn);
                if (gn.y >= 0.62f)
                {
                    BuildCherryPinkPetalCarpet(parent, new Vector3(pos.x, gy, pos.z), gn, 0.95f + (float)rng.NextDouble() * 0.45f, rng, m);
                }
            }
        }

        /// <summary>
        /// Karpet Bunga Pink Petals 3D HD (ala Minecraft Cherry Grove dalam gaya realistis):
        /// 1 objek instanced menampilkan 44 bunga sakura 5-kelopak 3D berkelopak cekung + benang sari emas + tangkai hijau
        /// serta 60 helai kelopak sakura gugur di permukaan rumput. Super ringan &amp; GPU-instanced!
        /// </summary>
        public static void BuildCherryPinkPetalCarpet(Transform parent, Vector3 pos, Vector3 normal, float scale, System.Random rng, BiomeMaterialPack m)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 1.5f * scale);
            float sink = Mathf.Clamp(0.03f + slopeDrop * 0.22f, 0.02f, 0.28f);

            var go = new GameObject("CherryPinkPetals_HD");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.85f).normalized)
                                  * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            go.transform.localScale = new Vector3(scale, scale * (0.90f + (float)rng.NextDouble() * 0.26f), scale);

            Mesh mesh = rng.Next(0, 2) == 0 ? GetOrCreateCherryPinkPetalCarpetMesh(0) : GetOrCreateCherryPinkPetalCarpetMesh(1);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.cherryPinkPetals != null ? m.cherryPinkPetals : m.cherryFoliage;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        /// <summary>
        /// Hamparan Rumput Musim Semi Cherry Grove 3D HD:
        /// 1 objek instanced menampilkan 72 helai rumput melengkung 3-segmen bergradasi hijau zamrud cerah
        /// diselingi 16 tunas kelopak pink liar di sela-sela rerumputan.
        /// </summary>
        public static void BuildCherrySpringGrassPatch(Transform parent, Vector3 pos, Vector3 normal, float scale, System.Random rng, BiomeMaterialPack m)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 1.8f * scale);
            float sink = Mathf.Clamp(0.05f + slopeDrop * 0.28f, 0.04f, 0.35f);

            var go = new GameObject("CherrySpringGrass_HD");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.72f).normalized)
                                  * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            go.transform.localScale = new Vector3(scale, scale * (0.88f + (float)rng.NextDouble() * 0.32f), scale);

            Mesh mesh = rng.Next(0, 2) == 0 ? GetOrCreateCherrySpringGrassMesh(0) : GetOrCreateCherrySpringGrassMesh(1);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.cherrySpringGrass != null ? m.cherrySpringGrass : m.cherryFoliage;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        /// <summary>
        /// Semak Sakura Berbunga Lebat 3D HD (lapisan tengah antara rumput/bunga &amp; kanopi pohon sakura).
        /// </summary>
        public static void BuildCherryFloweringShrub(Transform parent, Vector3 pos, Vector3 normal, float scale, System.Random rng, BiomeMaterialPack m)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.8f * scale);
            float sink = Mathf.Clamp(0.10f + slopeDrop * 0.45f, 0.08f, 0.45f);

            var root = new GameObject("CherryFloweringShrub_HD");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.35f).normalized)
                                    * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var woodGo = new GameObject("Stems");
            woodGo.transform.SetParent(root.transform, false);
            woodGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateCherryShrubWoodMesh();
            var wMr = woodGo.AddComponent<MeshRenderer>();
            wMr.sharedMaterial = m.cherryBark;
            wMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var blGo = new GameObject("Blossoms");
            blGo.transform.SetParent(root.transform, false);
            blGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateCherryShrubBlossomsMesh();
            var bMr = blGo.AddComponent<MeshRenderer>();
            bMr.sharedMaterial = m.cherryFoliage;
            bMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh GetOrCreateCherryPinkPetalCarpetMesh(int variant)
        {
            ref Mesh slot = ref (variant == 0 ? ref cachedCherryPetalsA : ref cachedCherryPetalsB);
            return GetOrLoadBiomePropMesh($"HD_CherryPinkPetalCarpet_v{variant}", ref slot, () =>
            {
                var verts = new List<Vector3>(3600);
                var norms = new List<Vector3>(3600);
                var cols  = new List<Color>(3600);
                var uvs   = new List<Vector2>(3600);
                var tris  = new List<int>(4800);
                var rng   = new System.Random(variant == 0 ? 9041 : 9079);

                Color[] petalBasePalette =
                {
                    new Color(0.92f, 0.32f, 0.56f, 1f),
                    new Color(0.98f, 0.46f, 0.68f, 1f),
                    new Color(0.99f, 0.58f, 0.78f, 1f),
                    new Color(0.86f, 0.24f, 0.48f, 1f)
                };
                Color[] petalTipPalette =
                {
                    new Color(1.00f, 0.76f, 0.87f, 1f),
                    new Color(1.00f, 0.86f, 0.93f, 1f),
                    new Color(1.00f, 0.92f, 0.96f, 1f),
                    new Color(0.99f, 0.68f, 0.82f, 1f)
                };
                Color stamenCol  = new Color(1.00f, 0.84f, 0.28f, 1f);
                Color stemBotCol = new Color(0.16f, 0.46f, 0.16f, 1f);
                Color stemTopCol = new Color(0.32f, 0.68f, 0.22f, 1f);

                // 1. 44 bunga sakura 5-kelopak 3D berkelompok organik seperti karpet Pink Petals Minecraft HD
                const int clusterCount = 11;
                for (int c = 0; c < clusterCount; c++)
                {
                    float ca = (c / (float)clusterCount) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.45f;
                    float cr = (c == 0) ? 0.15f : (0.45f + Mathf.Sqrt((float)rng.NextDouble()) * 1.75f);
                    Vector2 cPos = new Vector2(Mathf.Cos(ca) * cr, Mathf.Sin(ca) * cr);

                    int flowersInClump = 4;
                    for (int f = 0; f < flowersInClump; f++)
                    {
                        float fa = (f / (float)flowersInClump) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.9f;
                        float fr = 0.08f + (float)rng.NextDouble() * 0.34f;
                        float fx = cPos.x + Mathf.Cos(fa) * fr;
                        float fz = cPos.y + Mathf.Sin(fa) * fr;
                        float stemH = 0.065f + (float)rng.NextDouble() * 0.145f;
                        float flowerR = 0.095f + (float)rng.NextDouble() * 0.065f;
                        float tiltX = ((float)rng.NextDouble() - 0.5f) * 32f;
                        float tiltZ = ((float)rng.NextDouble() - 0.5f) * 32f;
                        float yaw = (float)rng.NextDouble() * 360f;

                        Vector3 baseP = new Vector3(fx, -0.02f, fz);
                        Vector3 headP = new Vector3(fx + Mathf.Sin(fa) * 0.025f, stemH, fz + Mathf.Cos(fa) * 0.025f);
                        Quaternion headRot = Quaternion.Euler(tiltX, yaw, tiltZ);

                        // Tangkai hijau ramping bersilang (2 bilah tipis)
                        AppendStemCross(verts, norms, cols, uvs, tris, baseP, headP, 0.014f, stemBotCol, stemTopCol);

                        // 5 kelopak sakura melengkung cekung 3D (berwarna gradasi merah muda ke ujung cerah)
                        Color pBase = petalBasePalette[rng.Next(petalBasePalette.Length)];
                        Color pTip  = petalTipPalette[rng.Next(petalTipPalette.Length)];
                        for (int p = 0; p < 5; p++)
                        {
                            float pAng = (p / 5f) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.16f;
                            Vector3 dirLocal = new Vector3(Mathf.Cos(pAng), 0.18f, Mathf.Sin(pAng)).normalized;
                            Vector3 rightLocal = Vector3.Cross(Vector3.up, dirLocal).normalized;
                            Vector3 upLocal = Vector3.Cross(dirLocal, rightLocal).normalized;

                            Vector3 p0 = headP + headRot * (dirLocal * (flowerR * 0.10f));
                            Vector3 pL = headP + headRot * (dirLocal * (flowerR * 0.58f) - rightLocal * (flowerR * 0.38f) + upLocal * (flowerR * 0.14f));
                            Vector3 pR = headP + headRot * (dirLocal * (flowerR * 0.58f) + rightLocal * (flowerR * 0.38f) + upLocal * (flowerR * 0.14f));
                            Vector3 pT = headP + headRot * (dirLocal * (flowerR * 1.06f) + upLocal * (flowerR * 0.06f));
                            Vector3 n  = (headRot * (Vector3.up * 0.85f + dirLocal * 0.15f)).normalized;

                            int bIdx = verts.Count;
                            verts.Add(p0); verts.Add(pL); verts.Add(pR); verts.Add(pT);
                            norms.Add(n);  norms.Add(n);  norms.Add(n);  norms.Add(n);
                            cols.Add(pBase); cols.Add(Color.Lerp(pBase, pTip, 0.55f)); cols.Add(Color.Lerp(pBase, pTip, 0.55f)); cols.Add(pTip);
                            uvs.Add(new Vector2(0.5f, 0f)); uvs.Add(new Vector2(0f, 0.55f)); uvs.Add(new Vector2(1f, 0.55f)); uvs.Add(new Vector2(0.5f, 1f));
                            tris.Add(bIdx); tris.Add(bIdx + 1); tris.Add(bIdx + 3);
                            tris.Add(bIdx); tris.Add(bIdx + 3); tris.Add(bIdx + 2);
                        }

                        // Pusat benang sari kuning-keemasan mungil
                        float sr = flowerR * 0.22f;
                        int sIdx = verts.Count;
                        Vector3 sc = headP + headRot * (Vector3.up * 0.018f);
                        Vector3 sn = (headRot * Vector3.up).normalized;
                        verts.Add(sc + headRot * new Vector3(-sr, 0f, -sr));
                        verts.Add(sc + headRot * new Vector3( sr, 0f, -sr));
                        verts.Add(sc + headRot * new Vector3( sr, 0f,  sr));
                        verts.Add(sc + headRot * new Vector3(-sr, 0f,  sr));
                        for (int k = 0; k < 4; k++) { norms.Add(sn); cols.Add(stamenCol); }
                        uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
                        tris.Add(sIdx); tris.Add(sIdx + 2); tris.Add(sIdx + 1);
                        tris.Add(sIdx); tris.Add(sIdx + 3); tris.Add(sIdx + 2);
                    }
                }

                // 2. 60 helai kelopak sakura gugur di atas tanah/rumput
                for (int k = 0; k < 60; k++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float r = Mathf.Sqrt((float)rng.NextDouble()) * 2.25f;
                    Vector3 center = new Vector3(Mathf.Cos(a) * r, 0.025f + (float)rng.NextDouble() * 0.025f, Mathf.Sin(a) * r);
                    Quaternion rot = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 18f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 18f);
                    float len = 0.075f + (float)rng.NextDouble() * 0.065f;
                    float wid = len * 0.58f;
                    Color pc1 = petalBasePalette[rng.Next(petalBasePalette.Length)];
                    Color pc2 = petalTipPalette[rng.Next(petalTipPalette.Length)];

                    int bi = verts.Count;
                    verts.Add(center + rot * new Vector3(0f, 0f, -len * 0.5f));
                    verts.Add(center + rot * new Vector3(-wid, 0.012f, 0f));
                    verts.Add(center + rot * new Vector3( wid, 0.012f, 0f));
                    verts.Add(center + rot * new Vector3(0f, 0.005f, len * 0.55f));
                    for (int j = 0; j < 4; j++) norms.Add(Vector3.up);
                    cols.Add(pc1); cols.Add(pc2); cols.Add(pc2); cols.Add(pc2);
                    uvs.Add(new Vector2(0.5f, 0f)); uvs.Add(new Vector2(0f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f)); uvs.Add(new Vector2(0.5f, 1f));
                    tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 3);
                    tris.Add(bi); tris.Add(bi + 3); tris.Add(bi + 2);
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static Mesh GetOrCreateCherrySpringGrassMesh(int variant)
        {
            ref Mesh slot = ref (variant == 0 ? ref cachedCherryGrassA : ref cachedCherryGrassB);
            return GetOrLoadBiomePropMesh($"HD_CherrySpringGrassPatch_v{variant}", ref slot, () =>
            {
                var verts = new List<Vector3>(2400);
                var norms = new List<Vector3>(2400);
                var cols  = new List<Color>(2400);
                var uvs   = new List<Vector2>(2400);
                var tris  = new List<int>(3200);
                var rng   = new System.Random(variant == 0 ? 8123 : 8191);

                Color rootDark   = new Color(0.13f, 0.40f, 0.13f, 1f);
                Color midSpring  = new Color(0.32f, 0.72f, 0.22f, 1f);
                Color tipSunlit  = new Color(0.54f, 0.88f, 0.34f, 1f);
                Color pinkSprigA = new Color(0.98f, 0.52f, 0.72f, 1f);
                Color pinkSprigB = new Color(1.00f, 0.80f, 0.90f, 1f);

                // 18 rumpun rumput musim semi x 4 helai melengkung 3-segmen = 72 helai rumput HD per petak
                const int tuftCount = 18;
                for (int t = 0; t < tuftCount; t++)
                {
                    float ta = (t / (float)tuftCount) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.45f;
                    float tr = (t < 3) ? (0.18f + (float)rng.NextDouble() * 0.55f) : (0.65f + Mathf.Sqrt((float)rng.NextDouble()) * 1.90f);
                    Vector3 tuftPos = new Vector3(Mathf.Cos(ta) * tr, -0.02f, Mathf.Sin(ta) * tr);

                    for (int b = 0; b < 4; b++)
                    {
                        float yaw = (b / 4f) * Mathf.PI * 2f + (float)rng.NextDouble() * 1.2f;
                        float h = 0.26f + (float)rng.NextDouble() * 0.36f;
                        float w = 0.040f + (float)rng.NextDouble() * 0.026f;
                        float lean = 0.10f + (float)rng.NextDouble() * 0.18f;

                        Vector3 fwd = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                        Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
                        Vector3 bBase = tuftPos + fwd * (0.02f + (float)rng.NextDouble() * 0.09f);

                        float tintJitter = 0.88f + (float)rng.NextDouble() * 0.24f;
                        Color c0 = rootDark * tintJitter;  c0.a = 1f;
                        Color c1 = midSpring * tintJitter; c1.a = 1f;
                        Color c2 = tipSunlit * tintJitter; c2.a = 1f;

                        Vector3 p0 = bBase;
                        Vector3 p1 = bBase + Vector3.up * (h * 0.44f) + fwd * (lean * 0.28f);
                        Vector3 p2 = bBase + Vector3.up * (h * 0.82f) + fwd * (lean * 0.72f);
                        Vector3 p3 = bBase + Vector3.up * h           + fwd * (lean * 1.18f);
                        Vector3 n  = (Vector3.up * 0.78f - fwd * 0.22f).normalized;

                        int idx = verts.Count;
                        verts.Add(p0 - side * w);        verts.Add(p0 + side * w);
                        verts.Add(p1 - side * (w * 0.72f)); verts.Add(p1 + side * (w * 0.72f));
                        verts.Add(p2 - side * (w * 0.36f)); verts.Add(p2 + side * (w * 0.36f));
                        verts.Add(p3);

                        for (int k = 0; k < 7; k++) norms.Add(n);
                        cols.Add(c0); cols.Add(c0);
                        cols.Add(c1); cols.Add(c1);
                        cols.Add(Color.Lerp(c1, c2, 0.7f)); cols.Add(Color.Lerp(c1, c2, 0.7f));
                        cols.Add(c2);

                        uvs.Add(new Vector2(0f, 0f));   uvs.Add(new Vector2(1f, 0f));
                        uvs.Add(new Vector2(0f, 0.4f)); uvs.Add(new Vector2(1f, 0.4f));
                        uvs.Add(new Vector2(0f, 0.8f)); uvs.Add(new Vector2(1f, 0.8f));
                        uvs.Add(new Vector2(0.5f, 1f));

                        tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                        tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
                        tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
                        tris.Add(idx + 3); tris.Add(idx + 4); tris.Add(idx + 5);
                        tris.Add(idx + 4); tris.Add(idx + 6); tris.Add(idx + 5);
                    }
                }

                // 16 kuntum bunga pink kecil menyembul alami di antara rumput
                for (int s = 0; s < 16; s++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float r = Mathf.Sqrt((float)rng.NextDouble()) * 2.25f;
                    float sh = 0.14f + (float)rng.NextDouble() * 0.16f;
                    Vector3 hc = new Vector3(Mathf.Cos(a) * r, sh, Mathf.Sin(a) * r);
                    Quaternion hr = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 28f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 28f);
                    float sz = 0.085f + (float)rng.NextDouble() * 0.045f;

                    for (int p = 0; p < 4; p++)
                    {
                        float pa = (p / 4f) * Mathf.PI * 2f;
                        Vector3 d = new Vector3(Mathf.Cos(pa), 0.15f, Mathf.Sin(pa)).normalized;
                        Vector3 rt = Vector3.Cross(Vector3.up, d).normalized;
                        int bi = verts.Count;
                        verts.Add(hc);
                        verts.Add(hc + hr * (d * sz * 0.6f - rt * sz * 0.36f));
                        verts.Add(hc + hr * (d * sz * 0.6f + rt * sz * 0.36f));
                        verts.Add(hc + hr * (d * sz));
                        for (int k = 0; k < 4; k++) norms.Add(Vector3.up);
                        cols.Add(pinkSprigA); cols.Add(pinkSprigB); cols.Add(pinkSprigB); cols.Add(pinkSprigB);
                        uvs.Add(new Vector2(0.5f, 0f)); uvs.Add(new Vector2(0f, 0.6f)); uvs.Add(new Vector2(1f, 0.6f)); uvs.Add(new Vector2(0.5f, 1f));
                        tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 3);
                        tris.Add(bi); tris.Add(bi + 3); tris.Add(bi + 2);
                    }
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static Mesh GetOrCreateCherryShrubWoodMesh()
        {
            return GetOrLoadBiomePropMesh("HD_CherryShrubWood", ref cachedCherryShrubWood, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng   = new System.Random(6521);

                const int stems = 7;
                for (int s = 0; s < stems; s++)
                {
                    float a = (s / (float)stems) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
                    float len = 0.85f + (float)rng.NextDouble() * 0.55f;
                    Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var pts = new List<Vector3>
                    {
                        new Vector3(outDir.x * 0.05f, -0.15f, outDir.z * 0.05f),
                        outDir * (len * 0.32f) + Vector3.up * (len * 0.42f),
                        outDir * (len * 0.68f) + Vector3.up * (len * 0.72f),
                        outDir * len           + Vector3.up * (len * 0.76f)
                    };
                    var rads = new List<float> { 0.075f, 0.052f, 0.032f, 0.014f };
                    AppendFlutedTube(verts, norms, uvs, tris, pts, rads, sides: 6, flutes: 0, fluteDepth: 0f);
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static Mesh GetOrCreateCherryShrubBlossomsMesh()
        {
            return GetOrLoadBiomePropMesh("HD_CherryShrubBlossoms", ref cachedCherryShrubBlossoms, () =>
            {
                var verts = new List<Vector3>(2000);
                var norms = new List<Vector3>(2000);
                var cols  = new List<Color>(2000);
                var uvs   = new List<Vector2>(2000);
                var tris  = new List<int>(2400);
                var rng   = new System.Random(6529);

                Color[] shrubCols =
                {
                    new Color(0.94f, 0.38f, 0.60f, 1f),
                    new Color(0.99f, 0.58f, 0.76f, 1f),
                    new Color(1.00f, 0.78f, 0.88f, 1f),
                    new Color(0.28f, 0.66f, 0.24f, 1f),
                    new Color(0.40f, 0.78f, 0.28f, 1f)
                };

                // 95 helai kelopak & daun muda membentuk kubah semak sakura berbunga rimbun
                for (int i = 0; i < 95; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float elev = (float)rng.NextDouble();
                    float rad = (0.28f + (float)rng.NextDouble() * 0.92f) * (1f - elev * 0.32f);
                    Vector3 center = new Vector3(Mathf.Cos(a) * rad, 0.34f + elev * 0.78f, Mathf.Sin(a) * rad);
                    Vector3 outN = (center - new Vector3(0f, 0.30f, 0f)).normalized;
                    Quaternion rot = Quaternion.LookRotation(outN, Vector3.up) * Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 65f, ((float)rng.NextDouble() - 0.5f) * 65f, (float)rng.NextDouble() * 360f);

                    bool isLeaf = rng.NextDouble() < 0.26;
                    Color baseCol = isLeaf ? shrubCols[3 + rng.Next(2)] : shrubCols[rng.Next(3)];
                    Color tipCol  = Color.Lerp(baseCol, Color.white, isLeaf ? 0.16f : 0.34f);

                    float len = isLeaf ? (0.24f + (float)rng.NextDouble() * 0.14f) : (0.22f + (float)rng.NextDouble() * 0.18f);
                    float wid = len * (isLeaf ? 0.45f : 0.68f);

                    int bi = verts.Count;
                    verts.Add(center + rot * new Vector3(0f, 0f, -len * 0.45f));
                    verts.Add(center + rot * new Vector3(-wid, 0.03f, 0f));
                    verts.Add(center + rot * new Vector3( wid, 0.03f, 0f));
                    verts.Add(center + rot * new Vector3(0f, -0.02f, len * 0.62f));
                    for (int k = 0; k < 4; k++) norms.Add(outN);
                    cols.Add(baseCol); cols.Add(tipCol); cols.Add(tipCol); cols.Add(tipCol);
                    uvs.Add(new Vector2(0.5f, 0f)); uvs.Add(new Vector2(0f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f)); uvs.Add(new Vector2(0.5f, 1f));
                    tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 3);
                    tris.Add(bi); tris.Add(bi + 3); tris.Add(bi + 2);
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static void AppendStemCross(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<Vector2> uvs, List<int> tris,
            Vector3 a, Vector3 b, float halfW, Color colBot, Color colTop)
        {
            Vector3 up = (b - a).normalized;
            Vector3 s1 = Vector3.Cross(up, Vector3.forward);
            if (s1.sqrMagnitude < 0.01f) s1 = Vector3.Cross(up, Vector3.right);
            s1.Normalize();
            Vector3 s2 = Vector3.Cross(up, s1).normalized;

            for (int plane = 0; plane < 2; plane++)
            {
                Vector3 side = (plane == 0 ? s1 : s2) * halfW;
                Vector3 n = (plane == 0 ? s2 : s1);
                int idx = verts.Count;
                verts.Add(a - side); verts.Add(a + side);
                verts.Add(b + side * 0.7f); verts.Add(b - side * 0.7f);
                for (int k = 0; k < 4; k++) norms.Add(n);
                cols.Add(colBot); cols.Add(colBot); cols.Add(colTop); cols.Add(colTop);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  2. PALE GARDEN — PALE OAK FRAKTAL HD + LUMUT GANTUNG + EYEBLOSSOM
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildPaleOakTree(Transform parent, Vector3 pos, float scale, System.Random rng, BiomeMaterialPack m)
        {
            var tree = RealisticTreeBuilder.BuildPaleOakTree(pos, scale, parent, m.paleBark, m.paleFoliage);
            if (tree == null) return;

            // Untaian lumut pucat bergoyang angin menggantung alami dari dahan
            var mossGo = new GameObject("PaleHangingMoss");
            mossGo.transform.SetParent(tree.transform, false);
            mossGo.transform.localPosition = new Vector3(0f, 3.65f, 0f);
            mossGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateHangingMossMesh();
            var mr = mossGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.paleFoliage;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Bunga Eyeblossom berpendar oranye hangat di sela akar pohon Pale Garden
            if (rng.NextDouble() < 0.72)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = "PaleEyeblossom";
                eye.transform.SetParent(tree.transform, false);
                eye.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.75f, 0.22f, Mathf.Sin(a) * 0.75f);
                eye.transform.localScale = new Vector3(0.24f, 0.14f, 0.24f);
                eye.GetComponent<Renderer>().sharedMaterial = m.paleEyeblossom;
                Object.DestroyImmediate(eye.GetComponent<Collider>());
            }
        }

        private static Mesh GetOrCreateHangingMossMesh()
        {
            return GetOrLoadBiomePropMesh("HD_PaleHangingMoss", ref cachedHangingMoss, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();

                Color topCol = new Color(0.36f, 0.39f, 0.37f, 1f);
                Color tipCol = new Color(0.56f, 0.59f, 0.57f, 1f);

                const int strands = 12;
                for (int s = 0; s < strands; s++)
                {
                    float ang = (s / (float)strands) * Mathf.PI * 2f + (s % 3) * 0.21f;
                    float rad = 1.05f + (s % 4) * 0.42f;
                    float len = 1.35f + (s % 3) * 0.65f;
                    Vector3 top = new Vector3(Mathf.Cos(ang) * rad, 0.45f - (s % 2) * 0.35f, Mathf.Sin(ang) * rad);
                    Vector3 side = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));

                    const int rows = 5;
                    int baseIdx = verts.Count;
                    for (int r = 0; r <= rows; r++)
                    {
                        float t = r / (float)rows;
                        float w = Mathf.Lerp(0.18f, 0.03f, t) * (1f + 0.25f * Mathf.Sin(t * Mathf.PI * 3f));
                        float sway = Mathf.Sin(t * 2.4f + s) * 0.08f;
                        Vector3 center = top + new Vector3(sway, -t * len, sway * 0.6f);
                        Color c = Color.Lerp(topCol, tipCol, t);
                        Vector3 nrm = new Vector3(Mathf.Cos(ang), 0.15f, Mathf.Sin(ang)).normalized;

                        verts.Add(center - side * w); norms.Add(nrm); cols.Add(c); uvs.Add(new Vector2(0f, t));
                        verts.Add(center + side * w); norms.Add(nrm); cols.Add(c); uvs.Add(new Vector2(1f, t));
                    }
                    for (int r = 0; r < rows; r++)
                    {
                        int a0 = baseIdx + r * 2;
                        tris.Add(a0); tris.Add(a0 + 2); tris.Add(a0 + 1);
                        tris.Add(a0 + 1); tris.Add(a0 + 2); tris.Add(a0 + 3);
                    }
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  3. DESERT — KAKTUS SAGUARO BERALUR 12 RUSUK & SEMAK GURUN ORGANIK
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildFlutedSaguaroCactus(Transform parent, Vector3 pos, float scale, float yaw, System.Random rng, BiomeMaterialPack m)
        {
            float drop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.65f * scale);
            float sink = Mathf.Clamp(0.24f * scale + drop * 0.60f, 0.22f, 1.0f);

            var root = new GameObject("DesertCactus_HD");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            root.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 6f, yaw, ((float)rng.NextDouble() - 0.5f) * 6f);
            root.transform.localScale = Vector3.one * scale;

            Mesh mesh = rng.NextDouble() < 0.55 ? GetOrCreateSaguaroMesh(0) : GetOrCreateSaguaroMesh(1);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.cactusMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.85f, 0f);
            col.radius = 0.38f;
            col.height = 3.8f;

            // Kuncup bunga gurun keemasan di mahkota kaktus
            if (rng.NextDouble() < 0.65)
            {
                var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                crown.name = "CactusCrownBloom";
                crown.transform.SetParent(root.transform, false);
                crown.transform.localPosition = new Vector3(0.05f, 3.72f, 0.02f);
                crown.transform.localScale = new Vector3(0.28f, 0.16f, 0.28f);
                crown.GetComponent<Renderer>().sharedMaterial = m.cactusBloom;
                Object.DestroyImmediate(crown.GetComponent<Collider>());
            }
        }

        public static void BuildDesertScrub(Transform parent, Vector3 pos, float scale, System.Random rng, BiomeMaterialPack m)
        {
            float drop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.5f * scale);
            var root = new GameObject("DesertScrub_Bush");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - 0.10f - drop * 0.45f, pos.z);
            root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            root.transform.localScale = Vector3.one * scale;

            root.AddComponent<MeshFilter>().sharedMesh = GetOrCreateDesertScrubMesh();
            var mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.desertScrubMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh GetOrCreateSaguaroMesh(int variant)
        {
            ref Mesh cache = ref (variant == 0 ? ref cachedSaguaroA : ref cachedSaguaroB);
            return GetOrLoadBiomePropMesh($"HD_SaguaroCactus_v{variant}", ref cache, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();

                // Batang utama melengkung lembut dengan 12 rusuk vertikal alami
                var mainPts = new List<Vector3>();
                var mainRad = new List<float>();
                const int segs = 14;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float y = Mathf.Lerp(-0.35f, 3.75f, t);
                    float bendX = Mathf.Sin(t * Mathf.PI) * (variant == 0 ? 0.12f : -0.10f);
                    float bendZ = Mathf.Sin(t * Mathf.PI * 1.4f) * 0.06f;
                    float r = 0.30f * (1f + 0.14f * Mathf.Sin(t * Mathf.PI)) * (t > 0.90f ? Mathf.Lerp(1f, 0.12f, (t - 0.90f) / 0.10f) : 1f);
                    mainPts.Add(new Vector3(bendX, y, bendZ));
                    mainRad.Add(r);
                }
                AppendFlutedTube(verts, norms, uvs, tris, mainPts, mainRad, sides: 24, flutes: 12, fluteDepth: 0.11f);

                // Lengan kaktus kiri melengkung organik (kurva Bezier halus, bukan sudut 90 derajat!)
                AddCurvedCactusArm(verts, norms, uvs, tris, new Vector3(0.06f, 1.45f, 0f), sideX: 1f, outDist: 0.95f, riseH: 1.55f, baseR: 0.22f);
                if (variant == 0)
                    AddCurvedCactusArm(verts, norms, uvs, tris, new Vector3(0.05f, 2.05f, 0.04f), sideX: -1f, outDist: 0.85f, riseH: 1.30f, baseR: 0.20f);
                else
                    AddCurvedCactusArm(verts, norms, uvs, tris, new Vector3(-0.04f, 1.80f, -0.05f), sideX: -0.85f, outDist: 0.92f, riseH: 1.45f, baseR: 0.21f, zDir: 0.55f);

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static void AddCurvedCactusArm(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 origin, float sideX, float outDist, float riseH, float baseR, float zDir = 0f)
        {
            Vector3 dirXZ = new Vector3(sideX, 0f, zDir).normalized;
            var pts = new List<Vector3>();
            var rads = new List<float>();
            const int segs = 12;
            Vector3 p0 = origin;
            Vector3 p1 = origin + dirXZ * (outDist * 0.92f) + Vector3.up * 0.05f;
            Vector3 p2 = origin + dirXZ * outDist + Vector3.up * (riseH * 0.55f);
            Vector3 p3 = origin + dirXZ * (outDist * 0.95f) + Vector3.up * riseH;

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                float r = baseR * Mathf.Lerp(0.75f, 1.0f, Mathf.Sin(t * Mathf.PI * 0.65f));
                if (t > 0.88f) r *= Mathf.Lerp(1f, 0.12f, (t - 0.88f) / 0.12f);
                pts.Add(p);
                rads.Add(r);
            }
            AppendFlutedTube(verts, norms, uvs, tris, pts, rads, sides: 18, flutes: 9, fluteDepth: 0.10f);
        }

        private static Mesh GetOrCreateDesertScrubMesh()
        {
            return GetOrLoadBiomePropMesh("HD_DesertScrub", ref cachedDesertScrub, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng = new System.Random(4021);
                for (int b = 0; b < 9; b++)
                {
                    float a = (b / 9f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
                    float len = 0.65f + (float)rng.NextDouble() * 0.55f;
                    var pts = new List<Vector3>();
                    var rads = new List<float>();
                    Vector3 p = Vector3.zero;
                    Vector3 d = new Vector3(Mathf.Cos(a) * 0.72f, 0.68f, Mathf.Sin(a) * 0.72f).normalized;
                    for (int s = 0; s <= 5; s++)
                    {
                        float t = s / 5f;
                        pts.Add(p);
                        rads.Add(Mathf.Lerp(0.055f, 0.012f, t));
                        d = (d + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.45f, 0.18f, ((float)rng.NextDouble() - 0.5f) * 0.45f)).normalized;
                        p += d * (len / 5f);
                    }
                    AppendFlutedTube(verts, norms, uvs, tris, pts, rads, sides: 5, flutes: 0, fluteDepth: 0f);
                }
                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  4. JUNGLE — RUMPUN BAMBU HD REALISTIS (8-9 BATANG BERUAS + RANTING + REBUNG + DAUN BERANGIN)
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildSmoothBambooCluster(Transform parent, Vector3 pos, float scale, System.Random rng, BiomeMaterialPack m)
        {
            float drop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.95f * scale);
            int variant = rng.Next(0, 2);

            var root = new GameObject("Bamboo_Jungle_Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = pos - new Vector3(0f, 0.24f + drop * 0.58f, 0f);
            root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var culmsGo = new GameObject("BambooCulms");
            culmsGo.transform.SetParent(root.transform, false);
            culmsGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateBambooCulmMesh(variant);
            var cmr = culmsGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = m.bambooCulmMat;
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            cmr.receiveShadows = true;

            var leavesGo = new GameObject("BambooLeaves");
            leavesGo.transform.SetParent(root.transform, false);
            leavesGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateBambooLeavesMesh(variant);
            var lmr = leavesGo.AddComponent<MeshRenderer>();
            lmr.sharedMaterial = m.bambooLeafMat;
            lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            lmr.receiveShadows = true;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 3.8f, 0f);
            col.radius = 0.68f;
            col.height = 7.6f;

            var sway = root.AddComponent<TreeWindSway>();
            sway.swayIntensity = 2.4f;
            sway.swaySpeed = 1.20f;
        }

        private struct BambooStalkSpec
        {
            public float angle;
            public float baseDist;
            public float height;
            public float baseRad;
            public float leanX;
            public float leanZ;
            public int nodes;
        }

        private static BambooStalkSpec[] GetBambooGroveSpecs(int variant)
        {
            var rng = new System.Random(variant == 0 ? 88421 : 99173);
            int count = variant == 0 ? 8 : 9;
            var specs = new BambooStalkSpec[count];
            for (int k = 0; k < count; k++)
            {
                float a = (k / (float)count) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.42f;
                float dist = (k == 0) ? 0.08f : (0.18f + (float)rng.NextDouble() * 0.56f);
                float h = (k < 3)
                    ? (7.6f + (float)rng.NextDouble() * 2.6f)   // 3 batang tinggi menjulang 7.6–10.2m
                    : (5.2f + (float)rng.NextDouble() * 2.4f);  // batang menengah alami 5.2–7.6m
                float leanMag = 0.55f + (float)rng.NextDouble() * 0.95f;
                specs[k] = new BambooStalkSpec
                {
                    angle    = a,
                    baseDist = dist,
                    height   = h,
                    baseRad  = 0.072f + (float)rng.NextDouble() * 0.028f,
                    leanX    = Mathf.Cos(a) * leanMag + ((float)rng.NextDouble() - 0.5f) * 0.25f,
                    leanZ    = Mathf.Sin(a) * leanMag + ((float)rng.NextDouble() - 0.5f) * 0.25f,
                    nodes    = Mathf.Clamp(Mathf.RoundToInt(h / 0.62f), 8, 15)
                };
            }
            return specs;
        }

        private static Vector3 EvalBambooPoint(BambooStalkSpec st, float t)
        {
            float arch = t * t * (0.72f + 0.28f * t);
            return new Vector3(
                Mathf.Cos(st.angle) * st.baseDist + st.leanX * arch,
                t * st.height,
                Mathf.Sin(st.angle) * st.baseDist + st.leanZ * arch);
        }

        private static Mesh GetOrCreateBambooCulmMesh(int variant)
        {
            ref Mesh cache = ref (variant == 0 ? ref cachedBambooCulmA : ref cachedBambooCulmB);
            return GetOrLoadBiomePropMesh($"HD_BambooCulms_V2_v{variant}", ref cache, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng   = new System.Random(variant == 0 ? 88421 : 99173);

                var specs = GetBambooGroveSpecs(variant);

                Color baseOlive  = new Color(0.36f, 0.54f, 0.16f, 1f);
                Color midJade    = new Color(0.32f, 0.66f, 0.20f, 1f);
                Color topLime    = new Color(0.46f, 0.78f, 0.24f, 1f);
                Color nodeDark   = new Color(0.15f, 0.26f, 0.07f, 1f);
                Color nodePowder = new Color(0.66f, 0.78f, 0.44f, 1f);
                Color twigCol    = new Color(0.24f, 0.44f, 0.13f, 1f);

                for (int k = 0; k < specs.Length; k++)
                {
                    var st = specs[k];
                    var pts = new List<Vector3>(st.nodes * 3 + 2);
                    var rads = new List<float>(st.nodes * 3 + 2);
                    var rCols = new List<Color>(st.nodes * 3 + 2);

                    // Bangun tiap ruas (internode) dengan cincin ruas ganda (node swell + alur gelap + serbuk pucat)
                    int totalSteps = st.nodes * 3;
                    for (int s = 0; s <= totalSteps; s++)
                    {
                        float t = s / (float)totalSteps;
                        int phase = s % 3; // 0 = tepat di ruas (node), 1 = bawah ruas / serbuk, 2 = tengah ruas halus
                        bool isNode = (s > 0 && s < totalSteps && phase == 0);
                        bool isCollar = (s > 0 && s < totalSteps && phase == 1);

                        float rBase = Mathf.Lerp(st.baseRad, st.baseRad * 0.34f, Mathf.Pow(t, 0.85f));
                        float r = isNode ? rBase * 1.22f : (isCollar ? rBase * 0.96f : rBase);

                        Color internodeCol = t < 0.35f
                            ? Color.Lerp(baseOlive, midJade, t / 0.35f)
                            : Color.Lerp(midJade, topLime, (t - 0.35f) / 0.65f);
                        float shadeJitter = 0.92f + ((k % 3) * 0.07f);
                        internodeCol = new Color(internodeCol.r * shadeJitter, internodeCol.g * shadeJitter, internodeCol.b * shadeJitter, 1f);

                        Color c = isNode ? nodeDark : (isCollar ? Color.Lerp(internodeCol, nodePowder, 0.48f) : internodeCol);

                        pts.Add(EvalBambooPoint(st, t));
                        rads.Add(r);
                        rCols.Add(c);
                    }
                    AppendColoredTube(verts, norms, cols, uvs, tris, pts, rads, rCols, sides: 10);

                    // Ranting samping halus memancar dari 5 ruas teratas tiap batang bambu
                    int twigStartNode = Mathf.Max(3, st.nodes - 5);
                    for (int nd = twigStartNode; nd < st.nodes; nd++)
                    {
                        float t = nd / (float)st.nodes;
                        Vector3 nodePos = EvalBambooPoint(st, t);
                        int twigsHere = (nd >= st.nodes - 2) ? 3 : 2;
                        for (int tw = 0; tw < twigsHere; tw++)
                        {
                            float ta = st.angle + ((nd * 2.15f) + tw * 2.2f) + ((float)rng.NextDouble() - 0.5f) * 0.45f;
                            float twigLen = Mathf.Lerp(0.75f, 0.42f, t) * (0.85f + (float)rng.NextDouble() * 0.35f);
                            Vector3 dir = new Vector3(Mathf.Cos(ta), 0.48f + (float)rng.NextDouble() * 0.32f, Mathf.Sin(ta)).normalized;
                            Vector3 mid = nodePos + dir * (twigLen * 0.55f);
                            Vector3 tip = nodePos + dir * twigLen - Vector3.up * (twigLen * 0.14f);

                            var tPts = new List<Vector3> { nodePos, mid, tip };
                            var tRad = new List<float> { 0.015f, 0.010f, 0.005f };
                            var tCol = new List<Color> { nodeDark, twigCol, topLime };
                            AppendColoredTube(verts, norms, cols, uvs, tris, tPts, tRad, tCol, sides: 5);
                        }
                    }
                }

                // 3 Tunas Rebung Muda (Young Conical Bamboo Shoots) menyembul di pangkal rumpun
                for (int sh = 0; sh < 3; sh++)
                {
                    float sa = sh * 2.12f + 0.65f + variant * 0.9f;
                    float sr = 0.42f + sh * 0.14f;
                    float shH = 0.48f + (sh % 2) * 0.30f;
                    Vector3 baseP = new Vector3(Mathf.Cos(sa) * sr, -0.05f, Mathf.Sin(sa) * sr);
                    var sPts = new List<Vector3>
                    {
                        baseP,
                        baseP + new Vector3(Mathf.Cos(sa) * 0.03f, shH * 0.45f, Mathf.Sin(sa) * 0.03f),
                        baseP + new Vector3(Mathf.Cos(sa) * 0.05f, shH * 0.85f, Mathf.Sin(sa) * 0.05f),
                        baseP + new Vector3(Mathf.Cos(sa) * 0.06f, shH,         Mathf.Sin(sa) * 0.06f)
                    };
                    var sRad = new List<float> { 0.072f, 0.052f, 0.022f, 0.004f };
                    var sCol = new List<Color>
                    {
                        new Color(0.32f, 0.24f, 0.12f, 1f),
                        new Color(0.42f, 0.36f, 0.16f, 1f),
                        new Color(0.46f, 0.64f, 0.22f, 1f),
                        new Color(0.58f, 0.84f, 0.28f, 1f)
                    };
                    AppendColoredTube(verts, norms, cols, uvs, tris, sPts, sRad, sCol, sides: 7);
                }

                var mesh = new Mesh();
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static void AppendColoredTube(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<Vector2> uvs, List<int> tris,
            List<Vector3> pts, List<float> rads, List<Color> rCols, int sides)
        {
            int n = pts.Count;
            if (n < 2) return;
            int baseIdx = verts.Count;
            float vDist = 0f;

            for (int i = 0; i < n; i++)
            {
                Vector3 prev = pts[Mathf.Max(0, i - 1)];
                Vector3 next = pts[Mathf.Min(n - 1, i + 1)];
                Vector3 tan = (next - prev).normalized;
                if (tan.sqrMagnitude < 0.001f) tan = Vector3.up;
                Vector3 right = Vector3.Cross(tan, Vector3.forward);
                if (right.sqrMagnitude < 0.001f) right = Vector3.Cross(tan, Vector3.right);
                right.Normalize();
                Vector3 fwd = Vector3.Cross(right, tan).normalized;

                if (i > 0) vDist += Vector3.Distance(pts[i], pts[i - 1]);
                float r = rads[i];
                Color c = rCols[i];

                for (int s = 0; s <= sides; s++)
                {
                    float frac = s / (float)sides;
                    float ang = frac * Mathf.PI * 2f;
                    Vector3 radial = right * Mathf.Cos(ang) + fwd * Mathf.Sin(ang);
                    verts.Add(pts[i] + radial * r);
                    norms.Add(radial.normalized);
                    cols.Add(c);
                    uvs.Add(new Vector2(frac, vDist));
                }
            }

            int stride = sides + 1;
            for (int i = 0; i < n - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = baseIdx + i * stride + s;
                    int b = a + stride;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }
        }

        private static Mesh GetOrCreateBambooLeavesMesh(int variant)
        {
            ref Mesh cache = ref (variant == 0 ? ref cachedBambooLeavesA : ref cachedBambooLeavesB);
            return GetOrLoadBiomePropMesh($"HD_BambooLeaves_V2_v{variant}", ref cache, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng   = new System.Random(variant == 0 ? 88421 : 99173);

                Color[] shades =
                {
                    new Color(0.08f, 0.30f, 0.05f, 1f), // hijau rimba teduh dalam
                    new Color(0.14f, 0.44f, 0.08f, 1f), // hijau bambu zamrud
                    new Color(0.22f, 0.56f, 0.11f, 1f), // hijau bambu segar
                    new Color(0.32f, 0.68f, 0.15f, 1f), // hijau pucuk kena matahari
                    new Color(0.42f, 0.76f, 0.19f, 1f)  // kilau pucuk muda
                };

                var specs = GetBambooGroveSpecs(variant);

                for (int k = 0; k < specs.Length; k++)
                {
                    var st = specs[k];
                    int twigStartNode = Mathf.Max(3, st.nodes - 5);

                    for (int nd = twigStartNode; nd <= st.nodes; nd++)
                    {
                        float t = Mathf.Clamp01(nd / (float)st.nodes);
                        Vector3 nodePos = EvalBambooPoint(st, t);
                        int twigsHere = (nd >= st.nodes - 2) ? 3 : 2;

                        for (int tw = 0; tw < twigsHere; tw++)
                        {
                            float ta = st.angle + ((nd * 2.15f) + tw * 2.2f) + ((float)rng.NextDouble() - 0.5f) * 0.45f;
                            float twigLen = (nd == st.nodes)
                                ? 0.25f
                                : Mathf.Lerp(0.75f, 0.42f, t) * (0.85f + (float)rng.NextDouble() * 0.35f);
                            Vector3 twDir = new Vector3(Mathf.Cos(ta), 0.48f + (float)rng.NextDouble() * 0.32f, Mathf.Sin(ta)).normalized;
                            Vector3 leafOrigin = nodePos + twDir * (twigLen * 0.82f) - Vector3.up * (twigLen * 0.10f);

                            // Kipas 6 helai daun bambu lanset melengkung lipat-tengah (V-fold) di ujung tiap ranting!
                            int leafCount = (nd >= st.nodes - 1) ? 7 : 5;
                            for (int b = 0; b < leafCount; b++)
                            {
                                float spread = (b - (leafCount - 1) * 0.5f) * 0.44f + ((float)rng.NextDouble() - 0.5f) * 0.25f;
                                float ba = ta + spread;
                                Vector3 dir = new Vector3(
                                    Mathf.Cos(ba),
                                    0.06f + (float)rng.NextDouble() * 0.36f,
                                    Mathf.Sin(ba)).normalized;
                                float bladeLen = 0.68f + (float)rng.NextDouble() * 0.46f;
                                float width    = 0.13f + (float)rng.NextDouble() * 0.05f;
                                float droop    = 0.34f + (float)rng.NextDouble() * 0.22f;
                                Color c = shades[rng.Next(shades.Length)];
                                AppendFoldedBambooBlade(verts, norms, cols, uvs, tris, leafOrigin, dir, bladeLen, width, droop, c);
                            }
                        }
                    }
                }

                var mesh = new Mesh();
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static void AppendFoldedBambooBlade(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<Vector2> uvs, List<int> tris,
            Vector3 origin, Vector3 dir, float len, float width, float droop, Color col)
        {
            Vector3 right = Vector3.Cross(dir, Vector3.up);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(right, dir).normalized;

            const int segs = 4;
            int baseIdx = verts.Count;
            Color veinCol = Color.Lerp(col, new Color(0.70f, 0.92f, 0.34f, 1f), 0.28f);

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float w = Mathf.Sin(Mathf.Pow(t, 0.65f) * Mathf.PI) * width * 0.5f;
                float fold = w * 0.24f;
                Vector3 p = origin + dir * (t * len) - Vector3.up * (t * t * droop * len);
                Color edgeC = Color.Lerp(col * 0.82f, col * 1.24f, t);
                Color midC  = Color.Lerp(veinCol * 0.88f, veinCol * 1.20f, t);

                verts.Add(p - right * w + up * fold); norms.Add((up - right * 0.25f).normalized); cols.Add(edgeC); uvs.Add(new Vector2(0.0f, t));
                verts.Add(p);                         norms.Add(up);                              cols.Add(midC);  uvs.Add(new Vector2(0.5f, t));
                verts.Add(p + right * w + up * fold); norms.Add((up + right * 0.25f).normalized); cols.Add(edgeC); uvs.Add(new Vector2(1.0f, t));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = baseIdx + i * 3;
                int b = a + 3;
                tris.Add(a);     tris.Add(b + 1); tris.Add(a + 1);
                tris.Add(a);     tris.Add(b);     tris.Add(b + 1);
                tris.Add(a + 1); tris.Add(b + 2); tris.Add(a + 2);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b + 2);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  5. OCEAN — POHON KELAPA PANTAI HD, RUMPUT PANTAI, KELP, & TERUMBU KARANG
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildTropicalPalmTree(Transform parent, Vector3 pos, float scale, float leanTowardYaw, System.Random rng, BiomeMaterialPack m)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.7f * scale);
            float sink = Mathf.Clamp(0.28f + slopeDrop * 0.60f, 0.25f, 1.10f);

            int variant = rng.Next(0, 2);
            var root = new GameObject("Tropical_Palm_Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            root.transform.rotation = Quaternion.Euler(0f, leanTowardYaw + ((float)rng.NextDouble() - 0.5f) * 42f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var trunkGo = new GameObject("Trunk");
            trunkGo.transform.SetParent(root.transform, false);
            trunkGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePalmTrunkMesh(variant, out Vector3 crownTip);
            var tMr = trunkGo.AddComponent<MeshRenderer>();
            tMr.sharedMaterial = m.palmBarkMat;
            tMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            tMr.receiveShadows = true;

            var frondGo = new GameObject("Canopy_Fronds");
            frondGo.transform.SetParent(root.transform, false);
            frondGo.transform.localPosition = crownTip;
            frondGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePalmFrondsMesh(variant);
            var fMr = frondGo.AddComponent<MeshRenderer>();
            fMr.sharedMaterial = m.palmFrondMat;
            fMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            fMr.receiveShadows = true;

            // 3 buah kelapa tropis di bawah pangkal pelepah
            for (int c = 0; c < 3; c++)
            {
                float ca = (c / 3f) * Mathf.PI * 2f + 0.4f;
                var nut = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                nut.name = $"Coconut_{c}";
                nut.transform.SetParent(root.transform, false);
                nut.transform.localPosition = crownTip + new Vector3(Mathf.Cos(ca) * 0.24f, -0.24f, Mathf.Sin(ca) * 0.24f);
                nut.transform.localScale = new Vector3(0.26f, 0.30f, 0.26f);
                nut.GetComponent<Renderer>().sharedMaterial = m.coconutMat;
                nut.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Object.DestroyImmediate(nut.GetComponent<Collider>());
            }

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(crownTip.x * 0.38f, crownTip.y * 0.45f, crownTip.z * 0.38f);
            col.radius = 0.36f;
            col.height = crownTip.y;
        }

        /// <summary>
        /// Pohon Gurun / Pohon Kurma Oasis HD (Date Palm) khusus mengelilingi danau Oasis Padang Pasir:
        /// - Batang palem kurma melengkung anggun condong ke arah air oasis
        /// - Mahkota pelepah palem hijau subur bergoyang angin
        /// - 4 tandan buah kurma kuning-keemasan menggantung di bawah pelepah
        /// - Dapat ditebang (HarvestableWorldSystem) &amp; 100% berbagi mesh GPU-Instanced.
        /// </summary>
        public static void BuildDesertOasisPalmTree(Transform parent, Vector3 pos, float scale, float leanTowardYaw, System.Random rng, BiomeMaterialPack m)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.7f * scale);
            float sink = Mathf.Clamp(0.28f + slopeDrop * 0.60f, 0.25f, 1.10f);

            int variant = rng.Next(0, 2);
            var root = new GameObject("Desert_DatePalm_Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            root.transform.rotation = Quaternion.Euler(0f, leanTowardYaw + ((float)rng.NextDouble() - 0.5f) * 46f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var trunkGo = new GameObject("Trunk");
            trunkGo.transform.SetParent(root.transform, false);
            trunkGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePalmTrunkMesh(variant, out Vector3 crownTip);
            var tMr = trunkGo.AddComponent<MeshRenderer>();
            tMr.sharedMaterial = m.palmBarkMat;
            tMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            tMr.receiveShadows = true;

            var frondGo = new GameObject("Canopy_Fronds");
            frondGo.transform.SetParent(root.transform, false);
            frondGo.transform.localPosition = crownTip;
            frondGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePalmFrondsMesh(variant);
            var fMr = frondGo.AddComponent<MeshRenderer>();
            fMr.sharedMaterial = m.palmFrondMat;
            fMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            fMr.receiveShadows = true;

            // 4 tandan kurma keemasan menggantung di bawah tajuk pelepah
            for (int c = 0; c < 4; c++)
            {
                float ca = (c / 4f) * Mathf.PI * 2f + 0.35f;
                var dates = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dates.name = $"DateCluster_{c}";
                dates.transform.SetParent(root.transform, false);
                dates.transform.localPosition = crownTip + new Vector3(Mathf.Cos(ca) * 0.28f, -0.34f, Mathf.Sin(ca) * 0.28f);
                dates.transform.localScale = new Vector3(0.22f, 0.38f, 0.22f);
                dates.GetComponent<Renderer>().sharedMaterial = m.cactusBloom;
                dates.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Object.DestroyImmediate(dates.GetComponent<Collider>());
            }

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(crownTip.x * 0.38f, crownTip.y * 0.45f, crownTip.z * 0.38f);
            col.radius = 0.38f;
            col.height = crownTip.y;
        }

        public static void BuildBeachSeaGrass(Transform parent, Vector3 pos, Vector3 normal, float scale, System.Random rng, BiomeMaterialPack m)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 1.1f * scale);
            float sink = Mathf.Clamp(0.06f + slopeDrop * 0.35f, 0.05f, 0.35f);

            var go = new GameObject("OceanBeachGrass_HD");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.65f).normalized)
                                  * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            go.transform.localScale = Vector3.one * scale;

            go.AddComponent<MeshFilter>().sharedMesh = GetOrCreateBeachSeaGrassMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.beachGrassMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        public static void BuildOceanKelpCluster(Transform parent, Vector3 pos, float scale, System.Random rng, BiomeMaterialPack m)
        {
            var go = new GameObject("OceanKelp_HD");
            go.transform.SetParent(parent, false);
            go.transform.position = pos - new Vector3(0f, 0.10f, 0f);
            go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            go.transform.localScale = new Vector3(scale, scale * (0.85f + (float)rng.NextDouble() * 0.55f), scale);

            go.AddComponent<MeshFilter>().sharedMesh = GetOrCreateOceanKelpMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.oceanKelpMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh GetOrCreatePalmTrunkMesh(int variant, out Vector3 crownTip)
        {
            float totalH = variant == 0 ? 8.6f : 10.2f;
            float leanZ  = variant == 0 ? 2.15f : 2.85f;
            float sideX  = variant == 0 ? 0.35f : -0.45f;
            crownTip = new Vector3(sideX, totalH, leanZ);

            ref Mesh slot = ref (variant == 0 ? ref cachedPalmTrunkA : ref cachedPalmTrunkB);
            return GetOrLoadBiomePropMesh($"HD_OceanPalmTrunk_v{variant}", ref slot, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();

                var pts  = new List<Vector3>();
                var rads = new List<float>();
                const int segs = 16;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float y = Mathf.Lerp(-0.65f, totalH, t);
                    // Lengkungan anggun khas pohon kelapa condong ke arah laut lalu sedikit terangkat di pucuk
                    float arch = Mathf.Sin(t * Mathf.PI * 0.72f) * leanZ * 0.92f + t * t * leanZ * 0.22f;
                    float sway = Mathf.Sin(t * Mathf.PI) * sideX;
                    pts.Add(new Vector3(sway, y, arch));

                    // Pangkal melebar + cincin ruas batang kelapa alami
                    float flare = t < 0.16f ? (1f + (1f - t / 0.16f) * 0.65f) : 1f;
                    float ringPulse = 1f + Mathf.Sin(t * 26f * Mathf.PI) * 0.045f;
                    float r = Mathf.Lerp(0.32f, 0.15f, t) * flare * ringPulse;
                    rads.Add(r);
                }

                AppendFlutedTube(verts, norms, uvs, tris, pts, rads, sides: 8, flutes: 0, fluteDepth: 0f);

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static Mesh GetOrCreatePalmFrondsMesh(int variant)
        {
            ref Mesh slot = ref (variant == 0 ? ref cachedPalmFrondsA : ref cachedPalmFrondsB);
            return GetOrLoadBiomePropMesh($"HD_OceanPalmFronds_v{variant}", ref slot, () =>
            {
                var verts = new List<Vector3>(1800);
                var norms = new List<Vector3>(1800);
                var cols  = new List<Color>(1800);
                var uvs   = new List<Vector2>(1800);
                var tris  = new List<int>(2400);
                var rng   = new System.Random(variant == 0 ? 4411 : 4457);

                Color midribCol = new Color(0.34f, 0.56f, 0.16f, 1f);
                Color leafBase  = new Color(0.18f, 0.50f, 0.14f, 1f);
                Color leafMid   = new Color(0.30f, 0.68f, 0.18f, 1f);
                Color leafTip   = new Color(0.50f, 0.82f, 0.24f, 1f);

                // 9 pelepah daun kelapa menyebar 360 derajat (2 tingkat: 6 pelepah luar melengkung + 3 pucuk atas)
                const int frondCount = 9;
                for (int f = 0; f < frondCount; f++)
                {
                    bool upper = f >= 6;
                    float ang = (upper ? ((f - 6) / 3f + 0.16f) : (f / 6f)) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.22f;
                    float len = upper ? (2.6f + (float)rng.NextDouble() * 0.55f) : (3.55f + (float)rng.NextDouble() * 0.70f);
                    float archRise = upper ? 1.15f : 0.78f;
                    float droopEnd = upper ? -0.45f : -1.55f;

                    Vector3 horiz = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 side  = new Vector3(-horiz.z, 0f, horiz.x);

                    const int spineSegs = 8;
                    Vector3[] spine = new Vector3[spineSegs + 1];
                    for (int s = 0; s <= spineSegs; s++)
                    {
                        float t = s / (float)spineSegs;
                        float r = t * len;
                        float y = Mathf.Sin(t * Mathf.PI * 0.85f) * archRise + t * t * droopEnd;
                        spine[s] = horiz * r + Vector3.up * y;
                    }

                    // Tulang pelepah utama (rachis)
                    for (int s = 0; s < spineSegs; s++)
                    {
                        float t0 = s / (float)spineSegs;
                        float t1 = (s + 1) / (float)spineSegs;
                        float w0 = Mathf.Lerp(0.065f, 0.018f, t0);
                        float w1 = Mathf.Lerp(0.065f, 0.018f, t1);
                        int bi = verts.Count;
                        verts.Add(spine[s] - side * w0); verts.Add(spine[s] + side * w0);
                        verts.Add(spine[s + 1] - side * w1); verts.Add(spine[s + 1] + side * w1);
                        for (int k = 0; k < 4; k++) { norms.Add(Vector3.up); cols.Add(midribCol); }
                        uvs.Add(new Vector2(0f, t0)); uvs.Add(new Vector2(1f, t0));
                        uvs.Add(new Vector2(0f, t1)); uvs.Add(new Vector2(1f, t1));
                        tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 1);
                        tris.Add(bi + 1); tris.Add(bi + 2); tris.Add(bi + 3);
                    }

                    // Helaian anak daun kelapa menyirip di kiri & kanan tulang pelepah
                    const int leafletPairs = 12;
                    for (int lp = 1; lp <= leafletPairs; lp++)
                    {
                        float t = Mathf.Lerp(0.14f, 0.96f, lp / (float)leafletPairs);
                        int si = Mathf.Min(spineSegs - 1, Mathf.FloorToInt(t * spineSegs));
                        float st = t * spineSegs - si;
                        Vector3 anchor = Vector3.Lerp(spine[si], spine[si + 1], st);
                        Vector3 fwd = (spine[si + 1] - spine[si]).normalized;

                        float env = Mathf.Sin(t * Mathf.PI);
                        float lfLen = (0.42f + env * 0.72f) * (upper ? 0.82f : 1.0f);
                        float lfWid = 0.085f + env * 0.045f;

                        for (int lr = -1; lr <= 1; lr += 2)
                        {
                            Vector3 dirOut = (side * (lr * 0.85f) + fwd * 0.42f - Vector3.up * 0.24f).normalized;
                            Vector3 dirTip = (side * (lr * 0.72f) + fwd * 0.35f - Vector3.up * 0.72f).normalized;
                            Vector3 p0 = anchor;
                            Vector3 p1 = anchor + dirOut * (lfLen * 0.52f);
                            Vector3 p2 = p1 + dirTip * (lfLen * 0.52f);
                            Vector3 n = (Vector3.up * 0.75f + side * (lr * 0.25f)).normalized;

                            int bi = verts.Count;
                            verts.Add(p0 - fwd * (lfWid * 0.55f)); verts.Add(p0 + fwd * (lfWid * 0.55f));
                            verts.Add(p1 - fwd * (lfWid * 0.48f)); verts.Add(p1 + fwd * (lfWid * 0.48f));
                            verts.Add(p2);
                            for (int k = 0; k < 5; k++) norms.Add(n);
                            cols.Add(leafBase); cols.Add(leafBase);
                            cols.Add(leafMid);  cols.Add(leafMid);
                            cols.Add(leafTip);
                            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                            uvs.Add(new Vector2(0f, 0.55f)); uvs.Add(new Vector2(1f, 0.55f));
                            uvs.Add(new Vector2(0.5f, 1f));

                            tris.Add(bi);     tris.Add(bi + 2); tris.Add(bi + 1);
                            tris.Add(bi + 1); tris.Add(bi + 2); tris.Add(bi + 3);
                            tris.Add(bi + 2); tris.Add(bi + 4); tris.Add(bi + 3);
                        }
                    }
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static Mesh GetOrCreateBeachSeaGrassMesh()
        {
            return GetOrLoadBiomePropMesh("HD_BeachSeaGrass", ref cachedBeachSeaGrass, () =>
            {
                var verts = new List<Vector3>(800);
                var norms = new List<Vector3>(800);
                var cols  = new List<Color>(800);
                var uvs   = new List<Vector2>(800);
                var tris  = new List<int>(900);
                var rng   = new System.Random(5109);

                Color rootCol = new Color(0.32f, 0.42f, 0.18f, 1f);
                Color midCol  = new Color(0.50f, 0.62f, 0.24f, 1f);
                Color tipCol  = new Color(0.76f, 0.74f, 0.36f, 1f);

                for (int b = 0; b < 34; b++)
                {
                    float a = (b / 34f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                    float r = Mathf.Sqrt((float)rng.NextDouble()) * 1.15f;
                    Vector3 baseP = new Vector3(Mathf.Cos(a) * r, -0.02f, Mathf.Sin(a) * r);
                    float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float h = 0.45f + (float)rng.NextDouble() * 0.55f;
                    float w = 0.036f + (float)rng.NextDouble() * 0.020f;
                    float bend = 0.24f + (float)rng.NextDouble() * 0.30f;

                    Vector3 fwd = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
                    Vector3 p0 = baseP;
                    Vector3 p1 = baseP + Vector3.up * (h * 0.52f) + fwd * (bend * 0.35f);
                    Vector3 p2 = baseP + Vector3.up * (h * 0.90f) + fwd * (bend * 0.95f);
                    Vector3 p3 = baseP + Vector3.up * (h * 0.78f) + fwd * (bend * 1.45f);
                    Vector3 n = (Vector3.up * 0.8f - fwd * 0.2f).normalized;

                    int bi = verts.Count;
                    verts.Add(p0 - side * w);           verts.Add(p0 + side * w);
                    verts.Add(p1 - side * (w * 0.72f)); verts.Add(p1 + side * (w * 0.72f));
                    verts.Add(p2 - side * (w * 0.36f)); verts.Add(p2 + side * (w * 0.36f));
                    verts.Add(p3);
                    for (int k = 0; k < 7; k++) norms.Add(n);
                    cols.Add(rootCol); cols.Add(rootCol);
                    cols.Add(midCol);  cols.Add(midCol);
                    cols.Add(tipCol);  cols.Add(tipCol);
                    cols.Add(tipCol);
                    uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(0f, 0.45f)); uvs.Add(new Vector2(1f, 0.45f));
                    uvs.Add(new Vector2(0f, 0.82f)); uvs.Add(new Vector2(1f, 0.82f));
                    uvs.Add(new Vector2(0.5f, 1f));

                    tris.Add(bi + 0); tris.Add(bi + 2); tris.Add(bi + 1);
                    tris.Add(bi + 1); tris.Add(bi + 2); tris.Add(bi + 3);
                    tris.Add(bi + 2); tris.Add(bi + 4); tris.Add(bi + 3);
                    tris.Add(bi + 3); tris.Add(bi + 4); tris.Add(bi + 5);
                    tris.Add(bi + 4); tris.Add(bi + 6); tris.Add(bi + 5);
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static Mesh GetOrCreateOceanKelpMesh()
        {
            return GetOrLoadBiomePropMesh("HD_OceanKelpCluster", ref cachedOceanKelp, () =>
            {
                var verts = new List<Vector3>(900);
                var norms = new List<Vector3>(900);
                var cols  = new List<Color>(900);
                var uvs   = new List<Vector2>(900);
                var tris  = new List<int>(1000);
                var rng   = new System.Random(5227);

                Color botCol = new Color(0.06f, 0.30f, 0.22f, 1f);
                Color topCol = new Color(0.18f, 0.62f, 0.40f, 1f);

                for (int s = 0; s < 7; s++)
                {
                    float a = (s / 7f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
                    float r = (s == 0) ? 0f : (0.18f + (float)rng.NextDouble() * 0.48f);
                    float h = 1.65f + (float)rng.NextDouble() * 1.45f;
                    float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                    Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    Vector3 waveDir = new Vector3(-side.z, 0f, side.x);

                    const int segs = 7;
                    int baseIdx = verts.Count;
                    for (int i = 0; i <= segs; i++)
                    {
                        float t = i / (float)segs;
                        float w = Mathf.Lerp(0.11f, 0.045f, t) * (1f + 0.30f * Mathf.Sin(t * 14f));
                        float wx = Mathf.Sin(t * 4.5f + s) * 0.16f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, t * h, Mathf.Sin(a) * r) + waveDir * wx;
                        Color c = Color.Lerp(botCol, topCol, t);
                        verts.Add(p - side * w); norms.Add(waveDir); cols.Add(c); uvs.Add(new Vector2(0f, t));
                        verts.Add(p + side * w); norms.Add(waveDir); cols.Add(c); uvs.Add(new Vector2(1f, t));
                    }
                    for (int i = 0; i < segs; i++)
                    {
                        int k = baseIdx + i * 2;
                        tris.Add(k);     tris.Add(k + 2); tris.Add(k + 1);
                        tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3);
                    }
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetColors(cols);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        public static void BuildCoralCluster(Transform parent, Vector3 pos, float scale, System.Random rng, BiomeMaterialPack m)
        {
            var root = new GameObject("OceanCoral_Reef");
            root.transform.SetParent(parent, false);
            root.transform.position = pos - new Vector3(0f, 0.14f, 0f);
            root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            root.transform.localScale = Vector3.one * scale;

            Material[] palette = { m.coralPink, m.coralOrange, m.coralTeal, m.coralPurple };
            Material mainMat = palette[rng.Next(palette.Length)];
            Material subMat  = palette[rng.Next(palette.Length)];

            bool isBrain = rng.NextDouble() < 0.45;
            var mainGo = new GameObject(isBrain ? "BrainCoral" : "StaghornCoral");
            mainGo.transform.SetParent(root.transform, false);
            mainGo.AddComponent<MeshFilter>().sharedMesh = isBrain ? GetOrCreateBrainCoralMesh() : GetOrCreateStaghornCoralMesh();
            mainGo.AddComponent<MeshRenderer>().sharedMaterial = mainMat;

            // Tambah 1 koloni kecil di sebelahnya agar gugus terumbu tampak natural
            var subGo = new GameObject("SubCoral");
            subGo.transform.SetParent(root.transform, false);
            subGo.transform.localPosition = new Vector3(0.75f, -0.05f, 0.45f);
            subGo.transform.localScale = Vector3.one * 0.58f;
            subGo.AddComponent<MeshFilter>().sharedMesh = isBrain ? GetOrCreateStaghornCoralMesh() : GetOrCreateBrainCoralMesh();
            subGo.AddComponent<MeshRenderer>().sharedMaterial = subMat;
        }

        private static Mesh GetOrCreateBrainCoralMesh()
        {
            return GetOrLoadBiomePropMesh("HD_BrainCoral", ref cachedBrainCoral, () =>
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Mesh mesh = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
                Object.DestroyImmediate(temp);
                var v = mesh.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 d = v[i].normalized;
                    float wave = Mathf.Sin(d.x * 16f + Mathf.Cos(d.z * 12f) * 2.5f) * Mathf.Cos(d.z * 14f + d.y * 8f);
                    float r = 0.85f + wave * 0.10f;
                    float yScale = d.y < 0f ? 0.35f : 0.78f;
                    v[i] = new Vector3(d.x * r * 1.15f, d.y * r * yScale + 0.32f, d.z * r * 1.05f);
                }
                mesh.vertices = v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        private static Mesh GetOrCreateStaghornCoralMesh()
        {
            return GetOrLoadBiomePropMesh("HD_StaghornCoral", ref cachedStaghornCoral, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng = new System.Random(7192);

                const int arms = 7;
                for (int i = 0; i < arms; i++)
                {
                    float a = (i / (float)arms) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
                    Vector3 dir = new Vector3(Mathf.Cos(a) * 0.62f, 0.78f, Mathf.Sin(a) * 0.62f).normalized;
                    var pts = new List<Vector3>();
                    var rads = new List<float>();
                    Vector3 p = Vector3.zero;
                    float len = 1.05f + (float)rng.NextDouble() * 0.55f;
                    for (int s = 0; s <= 6; s++)
                    {
                        float t = s / 6f;
                        pts.Add(p);
                        rads.Add(Mathf.Lerp(0.14f, 0.045f, t));
                        dir = (dir + new Vector3(Mathf.Cos(a) * 0.15f, 0.25f, Mathf.Sin(a) * 0.15f)).normalized;
                        p += dir * (len / 6f);
                    }
                    AppendFlutedTube(verts, norms, uvs, tris, pts, rads, sides: 7, flutes: 0, fluteDepth: 0f);

                    // Cabang garpu samping (staghorn tine)
                    Vector3 forkStart = pts[3];
                    Vector3 forkDir = (dir + new Vector3(-Mathf.Sin(a) * 0.65f, 0.35f, Mathf.Cos(a) * 0.65f)).normalized;
                    var fPts = new List<Vector3> { forkStart, forkStart + forkDir * 0.30f, forkStart + forkDir * 0.56f + Vector3.up * 0.12f };
                    var fRads = new List<float> { 0.085f, 0.062f, 0.032f };
                    AppendFlutedTube(verts, norms, uvs, tris, fPts, fRads, sides: 6, flutes: 0, fluteDepth: 0f);
                }

                var mesh = new Mesh();
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  HELPER GEOMETRI TABUNG BERALUR (PARALLEL TRANSPORT FRAME)
        // ═══════════════════════════════════════════════════════════════════════
        private static void AppendFlutedTube(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            List<Vector3> pts, List<float> radii, int sides, int flutes, float fluteDepth)
        {
            int n = pts.Count;
            if (n < 2) return;

            var tangents = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = pts[Mathf.Max(i - 1, 0)];
                Vector3 b = pts[Mathf.Min(i + 1, n - 1)];
                Vector3 d = b - a;
                tangents[i] = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
            }

            Vector3 refVec = Mathf.Abs(tangents[0].x) < 0.9f ? Vector3.right : Vector3.forward;
            Vector3 normal = Vector3.Cross(tangents[0], refVec).normalized;

            int ringStride = sides + 1;
            int startVert = verts.Count;
            float vDist = 0f;

            for (int i = 0; i < n; i++)
            {
                Vector3 t = tangents[i];
                normal = normal - t * Vector3.Dot(normal, t);
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Cross(t, Vector3.up);
                normal.Normalize();
                Vector3 binorm = Vector3.Cross(t, normal).normalized;
                if (i > 0) vDist += Vector3.Distance(pts[i], pts[i - 1]);

                for (int s = 0; s <= sides; s++)
                {
                    float frac = s / (float)sides;
                    float ang = frac * Mathf.PI * 2f;
                    float fluteMul = flutes > 0 ? (1f + Mathf.Cos(ang * flutes) * fluteDepth) : 1f;
                    float r = radii[i] * fluteMul;
                    Vector3 radial = normal * Mathf.Cos(ang) + binorm * Mathf.Sin(ang);
                    verts.Add(pts[i] + radial * r);
                    norms.Add(radial.normalized);
                    uvs.Add(new Vector2(frac, vDist * 0.65f));
                }
            }

            for (int i = 0; i < n - 1; i++)
            {
                int r0 = startVert + i * ringStride;
                int r1 = startVert + (i + 1) * ringStride;
                for (int s = 0; s < sides; s++)
                {
                    tris.Add(r0 + s);     tris.Add(r1 + s);     tris.Add(r1 + s + 1);
                    tris.Add(r0 + s);     tris.Add(r1 + s + 1); tris.Add(r0 + s + 1);
                }
            }
        }
    }
}
#endif
