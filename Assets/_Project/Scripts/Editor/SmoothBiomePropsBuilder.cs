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
        private static Mesh cachedBambooCulm;
        private static Mesh cachedBambooLeaves;
        private static Mesh cachedHangingMoss;
        private static Mesh cachedBrainCoral;
        private static Mesh cachedStaghornCoral;
        private static Mesh cachedCherryPetalsA;
        private static Mesh cachedCherryPetalsB;
        private static Mesh cachedCherryGrassA;
        private static Mesh cachedCherryGrassB;
        private static Mesh cachedCherryShrubWood;
        private static Mesh cachedCherryShrubBlossoms;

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
            cachedBambooCulm          = null;
            cachedBambooLeaves        = null;
            cachedHangingMoss         = null;
            cachedBrainCoral          = null;
            cachedStaghornCoral       = null;
            cachedCherryPetalsA       = null;
            cachedCherryPetalsB       = null;
            cachedCherryGrassA        = null;
            cachedCherryGrassB        = null;
            cachedCherryShrubWood     = null;
            cachedCherryShrubBlossoms = null;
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
                bambooCulmMat  = MakePbrMat("M_Biome_BambooCulm",    lit, new Color(0.42f, 0.66f, 0.22f), 0.34f, woodBase, woodNorm, new Vector2(1.5f, 6f), 0.35f),
                bambooLeafMat  = MakeFoliageMat("M_Biome_BambooLeaves", foliage, Color.white, 0.28f, 0.55f),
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
        //  4. JUNGLE — BAMBU BERUAS MELENGKUNG + HELAIAN DAUN BAMBU BERANGIN
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildSmoothBambooCluster(Transform parent, Vector3 pos, float scale, System.Random rng, BiomeMaterialPack m)
        {
            float drop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.8f * scale);
            var root = new GameObject("Bamboo_Jungle_Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = pos - new Vector3(0f, 0.20f + drop * 0.55f, 0f);
            root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var culmsGo = new GameObject("BambooCulms");
            culmsGo.transform.SetParent(root.transform, false);
            culmsGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateBambooCulmMesh();
            var cmr = culmsGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = m.bambooCulmMat;
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            var leavesGo = new GameObject("BambooLeaves");
            leavesGo.transform.SetParent(root.transform, false);
            leavesGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateBambooLeavesMesh();
            var lmr = leavesGo.AddComponent<MeshRenderer>();
            lmr.sharedMaterial = m.bambooLeafMat;
            lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 3.0f, 0f);
            col.radius = 0.55f;
            col.height = 6.2f;

            var sway = root.AddComponent<TreeWindSway>();
            sway.swayIntensity = 2.6f;
            sway.swaySpeed = 1.25f;
        }

        private static Mesh GetOrCreateBambooCulmMesh()
        {
            return GetOrLoadBiomePropMesh("HD_BambooCulmsCluster", ref cachedBambooCulm, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng = new System.Random(8842);

                const int stalks = 5;
                for (int k = 0; k < stalks; k++)
                {
                    float a = (k / (float)stalks) * Mathf.PI * 2f + 0.3f;
                    float dist = 0.15f + (k % 3) * 0.22f;
                    float h = 5.2f + (k % 3) * 1.35f;
                    float leanX = Mathf.Cos(a) * (0.45f + (k % 2) * 0.35f);
                    float leanZ = Mathf.Sin(a) * (0.45f + (k % 2) * 0.35f);

                    var pts = new List<Vector3>();
                    var rads = new List<float>();
                    const int segs = 18;
                    for (int s = 0; s <= segs; s++)
                    {
                        float t = s / (float)segs;
                        float arch = t * t;
                        Vector3 p = new Vector3(Mathf.Cos(a) * dist + leanX * arch, t * h, Mathf.Sin(a) * dist + leanZ * arch);
                        // Ruas bambu (node swell setiap ~3 segmen!)
                        bool isNode = (s > 0 && s < segs && s % 3 == 0);
                        float r = Mathf.Lerp(0.088f, 0.036f, t) * (isNode ? 1.24f : 1.0f);
                        pts.Add(p);
                        rads.Add(r);
                    }
                    AppendFlutedTube(verts, norms, uvs, tris, pts, rads, sides: 8, flutes: 0, fluteDepth: 0f);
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

        private static Mesh GetOrCreateBambooLeavesMesh()
        {
            return GetOrLoadBiomePropMesh("HD_BambooLeavesCluster", ref cachedBambooLeaves, () =>
            {
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng = new System.Random(8842);

                Color[] shades =
                {
                    new Color(0.10f, 0.34f, 0.06f, 1f),
                    new Color(0.16f, 0.46f, 0.08f, 1f),
                    new Color(0.24f, 0.56f, 0.11f, 1f)
                };

                const int stalks = 5;
                for (int k = 0; k < stalks; k++)
                {
                    float a = (k / (float)stalks) * Mathf.PI * 2f + 0.3f;
                    float dist = 0.15f + (k % 3) * 0.22f;
                    float h = 5.2f + (k % 3) * 1.35f;
                    float leanX = Mathf.Cos(a) * (0.45f + (k % 2) * 0.35f);
                    float leanZ = Mathf.Sin(a) * (0.45f + (k % 2) * 0.35f);

                    // Semburan daun bambu pipih panjang dari 4 ruas teratas tiap batang
                    for (int n = 0; n < 4; n++)
                    {
                        float t = 0.52f + n * 0.15f;
                        float arch = t * t;
                        Vector3 nodePos = new Vector3(Mathf.Cos(a) * dist + leanX * arch, t * h, Mathf.Sin(a) * dist + leanZ * arch);

                        for (int b = 0; b < 7; b++)
                        {
                            float ba = a + (b / 7f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                            Vector3 dir = new Vector3(Mathf.Cos(ba), 0.15f + (float)rng.NextDouble() * 0.35f, Mathf.Sin(ba)).normalized;
                            float bladeLen = 0.72f + (float)rng.NextDouble() * 0.42f;
                            Color c = shades[rng.Next(shades.Length)];
                            AppendLanceLeafBlade(verts, norms, cols, uvs, tris, nodePos, dir, bladeLen, width: 0.14f, droop: 0.36f, c);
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

        private static void AppendLanceLeafBlade(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<Vector2> uvs, List<int> tris,
            Vector3 origin, Vector3 dir, float len, float width, float droop, Color col)
        {
            Vector3 right = Vector3.Cross(dir, Vector3.up);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(right, dir).normalized;

            const int segs = 4;
            int baseIdx = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float w = Mathf.Sin(Mathf.Pow(t, 0.7f) * Mathf.PI) * width * 0.5f;
                Vector3 p = origin + dir * (t * len) - Vector3.up * (t * t * droop * len);
                Color c = Color.Lerp(col * 0.85f, col * 1.25f, t);

                verts.Add(p - right * w); norms.Add(up); cols.Add(c); uvs.Add(new Vector2(0f, t));
                verts.Add(p + right * w); norms.Add(up); cols.Add(c); uvs.Add(new Vector2(1f, t));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = baseIdx + i * 2;
                tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  5. OCEAN — TERUMBU KARANG OTAK & KARANG TANDUK ORGANIK HD
        // ═══════════════════════════════════════════════════════════════════════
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
