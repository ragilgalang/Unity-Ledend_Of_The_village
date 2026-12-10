#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.AI.Navigation;
using TMPro;

/// <summary>
/// PORTAL + JUNGLE BIOME untuk Legenda Desa Eldara.
///
///  - Portal Desa  : gerbang batu berlumut di barat laut alun-alun (-9, 0, 21), menghadap ke jalan utara.
///  - Jungle Biome : pusat (350, 0, 350), luas ±250 m — hutan rimba lebat, kuil bertingkat, kolam,
///                   tanaman bercahaya, sulur, satwa, NPC, resource, dan portal kembali ke desa.
///
/// Cara pakai:
///  A) Otomatis: tambahkan  SetupJungleBiome(slavicMat, grassTuftMat);  di SetupScene() setelah SetupMegaExpansion().
///  B) Tanpa membangun ulang desa: menu  Eldara > Tambah Portal Jungle Biome.
/// </summary>
public static partial class SceneSetupTool
{
    // ─────────────────────────────────────────────────────────────────────
    //  KONFIGURASI
    // ─────────────────────────────────────────────────────────────────────
    static readonly Vector3 JungleCenter      = new Vector3(350f, 0f, 350f);
    static readonly Vector3 VillagePortalPos  = new Vector3(-9.5f, 0f, 26.5f); // Dipindahkan ke tepi taman rumput di pinggir jalan
    const float VillagePortalYaw = 115f;       // Menghadap serong ke jalan (tenggara) agar jalan utama tetap bersih & lega

    // Bukaan portal: lebar 2.8 m, tinggi lurus 3.0 m + lengkung di atas (jauh di atas tinggi player 2 m)
    const float PortalOpeningHalfWidth = 1.4f;
    const float PortalOpeningHeight    = 3.0f;
    const float PortalFloorY           = 0.2f; // permukaan lantai portal (tangga 0.1 + 0.1)

    const string JungleArtFolder   = "Assets/_Project/Art/JungleBiome";
    const string JungleSharedMeshP = JungleArtFolder + "/Mesh_JungleSanctuaryShared.asset";

    public struct SharedJungleTreeVariant
    {
        public Mesh trunkMesh;
        public Mesh canopyMesh;
        public Mesh collisionMesh;
        public float baseHeight;
    }

    public struct SharedJungleAssets
    {
        public SharedJungleTreeVariant[] giantVariants;
        public SharedJungleTreeVariant[] midVariants;
        public Mesh[] bushVariants;
        public Mesh sharedDiscMesh;
        public Mesh sharedPondMesh;
        public Mesh cocoaPodMesh;
        public Material trunkBarkMat;
        public Material[] leafMats;
        public Material[] bushMats;
        public Material[] cocoaStageMats;
    }

    static Material JungleCocoaMat(string name, Color color, float smoothness)
    {
        JungleEnsureFolder(JungleArtFolder + "/Materials");
        string path = $"{JungleArtFolder}/Materials/{name}.mat";
        var shader = Shader.Find("Eldara/VertexColorLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        if (mat.HasProperty("_BaseColor"))   mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color"))       mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness"))  mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_GrainAmount")) mat.SetFloat("_GrainAmount", 0.07f);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Memuat / membangun seluruh mesh &amp; material Pohon Rimba, Semak Rimba, &amp; Buah Kakao berbagi (GPU-instanced, 0 MB bloat di scene)
    /// agar bisa dipakai bersama oleh Kuil Rimba maupun seluruh hamparan luas Bioma Jungle!
    /// </summary>
    public static SharedJungleAssets GetOrLoadSharedJungleAssets()
    {
        var trunkBarkMat = JungleMat("M_Jungle_TreeBark", new Color(0.28f, 0.19f, 0.12f), 0.06f);
        var leafMatA     = JungleMat("M_Jungle_CanopyA",  new Color(0.10f, 0.42f, 0.12f), 0.12f);
        var leafMatB     = JungleMat("M_Jungle_CanopyB",  new Color(0.15f, 0.48f, 0.14f), 0.12f);
        var leafMatC     = JungleMat("M_Jungle_CanopyC",  new Color(0.20f, 0.54f, 0.16f), 0.12f);
        var bushMatA     = JungleMat("M_Jungle_BushA",    new Color(0.12f, 0.44f, 0.13f), 0.10f);
        var bushMatB     = JungleMat("M_Jungle_BushB",    new Color(0.18f, 0.50f, 0.15f), 0.10f);
        var cocoaMat0    = JungleCocoaMat("M_Jungle_CocoaPod_Stage0", new Color(0.30f, 0.58f, 0.18f), 0.22f);
        var cocoaMat1    = JungleCocoaMat("M_Jungle_CocoaPod_Stage1", new Color(0.82f, 0.52f, 0.14f), 0.24f);
        var cocoaMat2    = JungleCocoaMat("M_Jungle_CocoaPod_Stage2", new Color(0.48f, 0.21f, 0.08f), 0.28f);

        foreach (var m in new[] { trunkBarkMat, leafMatA, leafMatB, leafMatC, bushMatA, bushMatB })
        {
            if (m != null) m.enableInstancing = true;
        }

        BuildOrLoadSharedJungleSanctuaryMeshes(
            out var giantVariants, out var midVariants, out var bushVariants,
            out Mesh sharedDiscMesh, out Mesh sharedPondMesh, out Mesh cocoaPodMesh);

        return new SharedJungleAssets
        {
            giantVariants  = giantVariants,
            midVariants    = midVariants,
            bushVariants   = bushVariants,
            sharedDiscMesh = sharedDiscMesh,
            sharedPondMesh = sharedPondMesh,
            cocoaPodMesh   = cocoaPodMesh,
            trunkBarkMat   = trunkBarkMat,
            leafMats       = new[] { leafMatA, leafMatB, leafMatC },
            bushMats       = new[] { bushMatA, bushMatB },
            cocoaStageMats = new[] { cocoaMat0, cocoaMat1, cocoaMat2 }
        };
    }

    /// <summary>
    /// Memasang 1-3 Buah Kakao (Biji Coklat) menempel rata di permukaan kulit batang Pohon Rimba
    /// pada ketinggian yang mudah dijangkau pemain (1.5m–3.4m di atas tanah).
    /// </summary>
    public static int SpawnCocoaPodsOnJungleTree(
        Transform treeTr, Mesh cocoaMesh, Material[] cocoaMats,
        int minPods = 1, int maxPods = 3, System.Random rng = null)
    {
        if (treeTr == null || cocoaMesh == null || cocoaMats == null || cocoaMats.Length < 3) return 0;

        var mc = treeTr.Find("TrunkCollision")?.GetComponent<MeshCollider>();
        int podCount = rng != null ? rng.Next(minPods, maxPods + 1) : Random.Range(minPods, maxPods + 1);
        float baseAng = rng != null ? (float)rng.NextDouble() * Mathf.PI * 2f : Random.Range(0f, Mathf.PI * 2f);
        float groundY = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(treeTr.position.x, treeTr.position.z);
        int spawned = 0;

        for (int p = 0; p < podCount; p++)
        {
            float ang = baseAng + p * (Mathf.PI * 2f / Mathf.Max(1, podCount)) + (rng != null ? ((float)rng.NextDouble() - 0.5f) * 0.7f : Random.Range(-0.35f, 0.35f));
            float targetY = groundY + (rng != null ? 1.55f + (float)rng.NextDouble() * 1.85f : Random.Range(1.55f, 3.40f));
            Vector3 outDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 probeOrigin = new Vector3(treeTr.position.x, targetY, treeTr.position.z) + outDir * 6.5f;

            Vector3 attachPos;
            Vector3 attachNorm;
            if (mc != null && mc.Raycast(new Ray(probeOrigin, -outDir), out RaycastHit hit, 8.5f))
            {
                attachPos = hit.point;
                attachNorm = hit.normal;
            }
            else
            {
                float approxR = treeTr.name.ToLowerInvariant().Contains("giant") ? 2.15f : 1.05f;
                attachPos = new Vector3(treeTr.position.x, targetY, treeTr.position.z) + outDir * (approxR * treeTr.lossyScale.x);
                attachNorm = outDir;
            }

            // Sebagian besar matang siap panen (Stage 2), sisanya mengkal (Stage 1) atau muda (Stage 0)
            double rStage = rng != null ? rng.NextDouble() : Random.value;
            int stage = rStage < 0.62 ? 2 : (rStage < 0.86 ? 1 : 0);
            JungleCocoaPod.PlantOnTree(treeTr, attachPos, attachNorm, initialStage: stage, isPlayerPlanted: false,
                meshOverride: cocoaMesh, stageMatOverride: cocoaMats[stage]);
            spawned++;
        }
        return spawned;
    }

    /// <summary>
    /// Menanam 1 Pohon Rimba asli (berakar banir, tajuk berlapis, collider solid, goyangan angin) memakai mesh &amp; material berbagi.
    /// </summary>
    public static GameObject SpawnSharedJungleTree(
        Transform chunkParent, string name, Vector3 worldPos,
        SharedJungleTreeVariant v, float targetHeight,
        Material trunkBarkMat, Material leafMat, float tiltRangeDeg = 1.6f)
    {
        float scale = targetHeight / Mathf.Max(1f, v.baseHeight);
        var go = new GameObject(name);
        go.transform.SetParent(chunkParent, false);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.Euler(
            Random.Range(-tiltRangeDeg, tiltRangeDeg),
            Random.value * 360f,
            Random.Range(-tiltRangeDeg, tiltRangeDeg));
        go.transform.localScale = Vector3.one * scale;

        var trunkGo = new GameObject("Trunk");
        trunkGo.transform.SetParent(go.transform, false);
        trunkGo.AddComponent<MeshFilter>().sharedMesh = v.trunkMesh;
        trunkGo.AddComponent<MeshRenderer>().sharedMaterial = trunkBarkMat;

        var colGo = new GameObject("TrunkCollision");
        colGo.transform.SetParent(go.transform, false);
        colGo.AddComponent<MeshCollider>().sharedMesh = v.collisionMesh;

        var canopyGo = new GameObject("Canopy");
        canopyGo.transform.SetParent(go.transform, false);
        canopyGo.AddComponent<MeshFilter>().sharedMesh = v.canopyMesh;
        var cr = canopyGo.AddComponent<MeshRenderer>();
        cr.sharedMaterial = leafMat;
        cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        go.AddComponent<JungleTreeSway>();
        return go;
    }

    /// <summary>
    /// Menanam 1 Semak Rimba asli (Lumpy JungleBush) memakai mesh &amp; material berbagi.
    /// </summary>
    public static GameObject SpawnSharedJungleBush(
        Transform chunkParent, string name, Vector3 worldPos,
        Mesh bushMesh, Material bushMat, float scale, Vector3 surfaceNormal)
    {
        var go = new GameObject(name);
        go.transform.SetParent(chunkParent, false);
        go.transform.position = worldPos;
        Quaternion yawRot = Quaternion.Euler(0f, Random.value * 360f, 0f);
        Vector3 upDir = Vector3.Slerp(Vector3.up, surfaceNormal.sqrMagnitude > 0.01f ? surfaceNormal.normalized : Vector3.up, 0.45f).normalized;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, upDir) * yawRot;
        go.transform.localScale = Vector3.one * scale;
        go.AddComponent<MeshFilter>().sharedMesh = bushMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = bushMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    /// <summary>
    /// Memindahkan SELURUH isi asli Portal Jungle (Kuil Rimba Bertingkat 3 lapis + Relik Kuno, Jalan Batu Kuno,
    /// Kolam Rimba + Teratai, Pohon Raksasa Purba + 20 Giant Trees + 50 Mid Trees + 75 Jungle Bushes,
    /// 90 semak &amp; 30 batu rimba, hamparan rumput &amp; bunga, 14 Tanaman Bercahaya, 3 Herbal Rimba,
    /// NPC Penjelajah Rimba, &amp; 3 Elite Jungle Guardian) langsung ke Bioma Jungle Dunia Terbuka (350, 0, 350)
    /// TANPA dinding batas tak terlihat &amp; memakai mesh/material berbagi di .asset agar bebas bloat!
    /// </summary>
    public static void BuildOpenWorldJungleSanctuary()
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        foreach (var go in activeScene.GetRootGameObjects())
        {
            if (go != null && (go.name == "--- JUNGLE BIOME ---" || go.name == "--- JUNGLE PORTAL (VILLAGE) ---" || go.name == "--- JUNGLE GRASS & FLOWERS ---"))
            {
                Object.DestroyImmediate(go);
            }
        }

        Random.State prevRng = Random.state;
        Random.InitState(20261115);
        try
        {
            var slavicMat = AssetMaterialSetup.SetupSlavicMaterial();
            var grassMat  = AssetMaterialSetup.SetupGrassMaterial();

            var jungleRoot = new GameObject("--- JUNGLE BIOME ---");
            var root = jungleRoot.transform;

            var stoneMat  = JungleMat("M_Jungle_MossyStone", new Color(0.36f, 0.42f, 0.34f), 0.08f);
            var darkStone = JungleMat("M_Jungle_DarkStone",  new Color(0.20f, 0.24f, 0.21f), 0.10f);
            var runeMat   = JungleMat("M_Jungle_Rune",       new Color(0.35f, 1.00f, 0.60f), 0.30f, new Color(0.15f, 1f, 0.5f) * 3f);
            var vineMat   = JungleMat("M_Jungle_Vine",       new Color(0.12f, 0.38f, 0.10f), 0.15f);
            var glowMat   = JungleMat("M_Jungle_GlowPlant",  new Color(0.50f, 1.00f, 0.90f), 0.40f, new Color(0.1f, 0.9f, 0.8f) * 3f);

            var mossGreenMat = JungleMat("M_Jungle_Moss_Green",  new Color(0.14f, 0.36f, 0.11f), 0.04f);
            var lushGreenMat = JungleMat("M_Jungle_Lush_Green",  new Color(0.19f, 0.44f, 0.13f), 0.04f);
            var deepMossMat  = JungleMat("M_Jungle_Deep_Moss",   new Color(0.10f, 0.28f, 0.08f), 0.04f);
            var moistMudMat  = JungleMat("M_Jungle_Moist_Mud",   new Color(0.15f, 0.10f, 0.06f), 0.08f);
            var richEarthMat = JungleMat("M_Jungle_Rich_Earth",  new Color(0.20f, 0.14f, 0.09f), 0.06f);

            var shared = GetOrLoadSharedJungleAssets();
            var giantVariants  = shared.giantVariants;
            var midVariants    = shared.midVariants;
            var bushVariants   = shared.bushVariants;
            var sharedDiscMesh = shared.sharedDiscMesh;
            var sharedPondMesh = shared.sharedPondMesh;
            var trunkBarkMat   = shared.trunkBarkMat;
            var leafMats       = shared.leafMats;
            var bushMats       = shared.bushMats;

            // Aktifkan GPU Instancing pada semua material Rimba agar 60+ FPS!
            foreach (var m in new[] { stoneMat, darkStone, runeMat, vineMat, glowMat, mossGreenMat, lushGreenMat, deepMossMat, moistMudMat, richEarthMat })
            {
                if (m != null) m.enableInstancing = true;
            }

            Vector3 C            = JungleCenter;                      // (350, 0, 350) — dataran rata luas di jantung Bioma Jungle!
            Vector3 entryPos     = C + new Vector3(0f, 0f, -80f);     // (350, 0, 270) — gerbang masuk jalan batu kuno
            Vector3 templeCenter = C + new Vector3(0f, 0f,  60f);     // (350, 0, 410) — Kuil Rimba Bertingkat 3 lapis
            Vector2 pondXZ       = new Vector2(C.x - 38f, C.z - 5f);  // (312, 345)    — Kolam Rimba + Teratai
            Vector2 lagoonXZ     = new Vector2(460f, 460f);           // (460, 460)    — Laguna Alami Rimba Timur Laut
            Vector2 temple2      = new Vector2(templeCenter.x, templeCenter.z);
            Vector2 entry2       = new Vector2(entryPos.x, entryPos.z);

            // Chunk helper 25m untuk vegetasi agar ChunkRenderDistance mengelola otomatis bebas lag!
            var chunkMap = new Dictionary<Vector2Int, Transform>();
            Transform GetChunk(float wx, float wz)
            {
                var key = new Vector2Int(Mathf.FloorToInt(wx / 25f), Mathf.FloorToInt(wz / 25f));
                if (!chunkMap.TryGetValue(key, out var tr) || tr == null)
                {
                    var cg = new GameObject($"Chunk_{key.x}_{key.y}");
                    cg.transform.SetParent(root, false);
                    tr = cg.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            // 1. Hamparan Tanah Lumut Tropis & Lumpur Subur Organik (pakai 1 mesh disc berbagi!)
            var groundContainer = new GameObject("Jungle_Ground_Patches");
            groundContainer.transform.SetParent(root, false);

            void PlaceSharedPatch(string nm, Vector3 p, float rx, float rz, Material mat, float yOff)
            {
                var go = new GameObject(nm);
                go.transform.SetParent(groundContainer.transform, false);
                go.transform.position = new Vector3(p.x, yOff, p.z);
                go.transform.localScale = new Vector3(rx, 1f, rz);
                go.AddComponent<MeshFilter>().sharedMesh = sharedDiscMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            for (int i = 0; i < 54; i++)
            {
                Vector3 p = JungleRandomOffPath(C, entryPos, templeCenter, 134f);
                if (Vector2.Distance(new Vector2(p.x, p.z), lagoonXZ) < 38f) continue;
                var m = (i % 3 == 0) ? deepMossMat : ((i % 3 == 1) ? mossGreenMat : lushGreenMat);
                PlaceSharedPatch($"Jungle_MossPatch_{i}", p, Random.Range(12f, 24f), Random.Range(10f, 22f), m, 0.007f);
            }
            for (int i = 0; i < 28; i++)
            {
                Vector3 p = JungleRandomOffPath(C, entryPos, templeCenter, 130f);
                if (Vector2.Distance(new Vector2(p.x, p.z), lagoonXZ) < 38f) continue;
                PlaceSharedPatch($"Jungle_EarthPatch_{i}", p, Random.Range(7f, 15f), Random.Range(6f, 13f), (i % 2 == 0) ? richEarthMat : moistMudMat, 0.009f);
            }

            // 2. Bangunan Kuil, Gapura & Jalan Batu di Bioma Jungle ditiadakan agar Jungle murni alami & liar

            // 4. Kolam Rimba + 10 Batu Tepi + 6 Rumpun Teratai 3D Realistis
            var pond = CreateMeshObject("Jungle_Pond", root, sharedPondMesh, GetOrCreateRealisticWaterMaterial(), new Color(0.1f, 0.4f, 0.4f));
            pond.transform.position = new Vector3(pondXZ.x, 0.02f, pondXZ.y);
            var pondRocksRoot = new GameObject("Jungle_Pond_Rocks");
            pondRocksRoot.transform.SetParent(root, false);
            for (int i = 0; i < 10; i++)
            {
                float ang = i / 10f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                float r = 12.5f + Random.Range(0f, 1.5f);
                Vector3 rp = new Vector3(pondXZ.x + Mathf.Cos(ang) * r, 0f, pondXZ.y + Mathf.Sin(ang) * r);
                InstantiateArtModel("EA03_Environment_Rock_Head_01a", rp, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                    Vector3.one * Random.Range(1.3f, 2.2f), pondRocksRoot.transform, slavicMat);
            }
            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                float r = Random.Range(2.8f, 9.2f);
                Vector3 lp = new Vector3(pondXZ.x + Mathf.Cos(ang) * r, 0.068f, pondXZ.y + Mathf.Sin(ang) * r);
                Eldara.RealisticLotusBuilder.SpawnLotusCluster(
                    root, lp, seed: 8800 + i * 53,
                    padCount: Random.Range(3, 5), bloomCount: Random.Range(1, 3),
                    scaleMul: Random.Range(0.95f, 1.25f), name: $"JungleLotusCluster_{i + 1}");
            }

            // 5. Pohon Rimba Raksasa Purba + 42 Giant Trees (36–54m) + 105 Mid Trees (20–34m) — 100% MESH BERBAGI!
            if (!jungleRoot.GetComponent<JungleWind>())
                jungleRoot.AddComponent<JungleWind>();

            var spawnedTrees = new List<Transform>(160);
            void PlaceSharedJungleTree(string nm, Vector3 pos, SharedJungleTreeVariant v, float targetHeight, Material leafM)
            {
                var tGo = SpawnSharedJungleTree(GetChunk(pos.x, pos.z), nm, pos, v, targetHeight, trunkBarkMat, leafM, 1.5f);
                if (tGo != null) spawnedTrees.Add(tGo.transform);
            }

            Vector3 giantPos = C + new Vector3(-42f, 0f, 55f);
            PlaceSharedJungleTree("AncientGiantTree", giantPos, giantVariants[0], 48f, leafMats[0]);

            var placed = new List<Vector2>();
            int giantCount = 0, attempts = 0;
            while (giantCount < 42 && attempts < 4500)
            {
                attempts++;
                float x = C.x + Random.Range(-136f, 136f);
                float z = C.z + Random.Range(-136f, 136f);
                var p2 = new Vector2(x, z);
                if (Mathf.Abs(x - C.x) < 7f && z > entryPos.z - 8f && z < templeCenter.z - 8f) continue;
                if (Vector2.Distance(p2, pondXZ) < 16.5f) continue;
                if (Vector2.Distance(p2, lagoonXZ) < 34f) continue;
                if (Vector2.Distance(p2, temple2) < 28f) continue;
                if (Vector2.Distance(p2, entry2) < 14f) continue;
                if (Vector2.Distance(p2, new Vector2(giantPos.x, giantPos.z)) < 15f) continue;

                bool tooClose = false;
                foreach (var q in placed) if ((q - p2).sqrMagnitude < 121f) { tooClose = true; break; }
                if (tooClose) continue;

                PlaceSharedJungleTree($"GiantTree_{giantCount}", new Vector3(x, 0f, z),
                    giantVariants[giantCount % giantVariants.Length], Random.Range(36f, 54f), leafMats[giantCount % leafMats.Length]);
                placed.Add(p2);
                giantCount++;
            }

            int midCount = 0;
            attempts = 0;
            while (midCount < 105 && attempts < 6500)
            {
                attempts++;
                float x = C.x + Random.Range(-140f, 140f);
                float z = C.z + Random.Range(-140f, 140f);
                var p2 = new Vector2(x, z);
                if (Mathf.Abs(x - C.x) < 5.5f && z > entryPos.z - 6f && z < templeCenter.z - 10f) continue;
                if (Vector2.Distance(p2, pondXZ) < 14.5f) continue;
                if (Vector2.Distance(p2, lagoonXZ) < 33f) continue;
                if (Vector2.Distance(p2, temple2) < 24f) continue;
                if (Vector2.Distance(p2, entry2) < 12f) continue;

                bool tooClose = false;
                foreach (var q in placed) if ((q - p2).sqrMagnitude < 42.25f) { tooClose = true; break; }
                if (tooClose) continue;

                PlaceSharedJungleTree($"MidTree_{midCount}", new Vector3(x, 0f, z),
                    midVariants[midCount % midVariants.Length], Random.Range(20f, 34f), leafMats[(midCount + 1) % leafMats.Length]);
                placed.Add(p2);
                midCount++;
            }

            // 5b. Tumbuhkan Buah Kakao (Biji Coklat) menempel organik di batang Pohon Rimba Inti + 24 Rumpun Bambu HD!
            Physics.SyncTransforms();
            var cocoaRng = new System.Random(20261209);
            for (int i = 0; i < spawnedTrees.Count; i++)
            {
                bool isAncientOrGiant = i == 0 || spawnedTrees[i].name.StartsWith("GiantTree_");
                if (i == 0 || cocoaRng.NextDouble() < (isAncientOrGiant ? 0.68 : 0.56))
                {
                    SpawnCocoaPodsOnJungleTree(spawnedTrees[i], shared.cocoaPodMesh, shared.cocoaStageMats,
                        minPods: isAncientOrGiant ? 2 : 1, maxPods: isAncientOrGiant ? 3 : 2, rng: cocoaRng);
                }
            }

            Eldara.EditorTools.SmoothBiomePropsBuilder.ResetMeshCaches();
            var sanctuaryBiomeMats = Eldara.EditorTools.SmoothBiomePropsBuilder.CreateOrLoadMaterials();
            for (int i = 0; i < 24; i++)
            {
                Vector3 bp = JungleRandomOffPath(C, entryPos, templeCenter, 132f);
                if (Vector2.Distance(new Vector2(bp.x, bp.z), pondXZ) < 15.5f) continue;
                Eldara.EditorTools.SmoothBiomePropsBuilder.BuildSmoothBambooCluster(
                    GetChunk(bp.x, bp.z), bp, Random.Range(0.95f, 1.38f), cocoaRng, sanctuaryBiomeMats);
            }

            // 6. 135 Semak Rimba Berbagi (JungleBush) + 120 Semak Art (bebas collider agar tidak menghalangi bercocok tanam!) + 40 Batu Rimba
            for (int i = 0; i < 135; i++)
            {
                Vector3 bp = JungleRandomOffPath(C, entryPos, templeCenter, 138f);
                SpawnSharedJungleBush(GetChunk(bp.x, bp.z), $"JungleBush_{i}", bp,
                    bushVariants[i % bushVariants.Length], bushMats[i % bushMats.Length],
                    Random.Range(0.85f, 1.32f), Vector3.up);
            }

            string[] bushModels = { "EA03_Nature_Bush_03b", "EA03_Nature_Bush_01c", "EA03_Nature_Bush_01b" };
            string[] rockModels = { "EA03_Environment_Rock_Head_01a", "EA03_Environment_Rock_Head_01b",
                                    "EA03_Environment_Rock_CatHead_01a", "EA03_Environment_Rock_CatHead_01b" };
            for (int i = 0; i < 120; i++)
            {
                Vector3 p = JungleRandomOffPath(C, entryPos, templeCenter, 140f);
                var bushInst = InstantiateArtModel(bushModels[Random.Range(0, bushModels.Length)], p,
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector3.one * Random.Range(1.3f, 2.2f), GetChunk(p.x, p.z), slavicMat);
                if (bushInst != null)
                {
                    foreach (var c in bushInst.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(c);
                }
            }
            for (int i = 0; i < 40; i++)
            {
                Vector3 p = JungleRandomOffPath(C, entryPos, templeCenter, 140f);
                InstantiateArtModel(rockModels[Random.Range(0, rockModels.Length)], p,
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector3.one * Random.Range(1.5f, 3f), GetChunk(p.x, p.z), slavicMat);
            }

            // 7. Bordir Rumput & Bunga Rimba di Jalan Kuno, Tepian Kolam, Kuil, & Dasar Hutan (masuk Chunk 25m agar ringan!)
            if (grassMat != null)
            {
                var flowerColors = new RealisticFlowerBuilder.FlowerColor[]
                {
                    RealisticFlowerBuilder.FlowerColor.MysticPurple,
                    RealisticFlowerBuilder.FlowerColor.SkyBluebell,
                    RealisticFlowerBuilder.FlowerColor.GoldenDandelion,
                    RealisticFlowerBuilder.FlowerColor.RedPoppy,
                    RealisticFlowerBuilder.FlowerColor.WhiteDaisy
                };

                for (float z = entryPos.z + 5f; z <= templeCenter.z - 16f; z += 4.2f)
                {
                    Vector3 pWest = new Vector3(C.x - 2.6f + Random.Range(-0.3f, 0.3f), 0f, z);
                    RealisticGrassBuilder.BuildGrassClump(pWest, 5, 1.8f, GetChunk(pWest.x, pWest.z), grassMat);
                    RealisticFlowerBuilder.BuildFlowerClump(pWest, 3, 1.4f, GetChunk(pWest.x, pWest.z), flowerColors[Mathf.Abs(Mathf.RoundToInt(z * 4)) % flowerColors.Length]);

                    Vector3 pEast = new Vector3(C.x + 2.6f + Random.Range(-0.3f, 0.3f), 0f, z);
                    RealisticGrassBuilder.BuildGrassClump(pEast, 5, 1.8f, GetChunk(pEast.x, pEast.z), grassMat);
                    RealisticFlowerBuilder.BuildFlowerClump(pEast, 3, 1.4f, GetChunk(pEast.x, pEast.z), flowerColors[Mathf.Abs(Mathf.RoundToInt(z * 7)) % flowerColors.Length]);
                }

                for (int i = 0; i < 16; i++)
                {
                    float ang = i / 16f * Mathf.PI * 2f;
                    float r = 13.8f + Random.Range(-0.5f, 1.2f);
                    Vector3 rp = new Vector3(pondXZ.x + Mathf.Cos(ang) * r, 0f, pondXZ.y + Mathf.Sin(ang) * r);
                    RealisticGrassBuilder.BuildGrassClump(rp, 6, 2.2f, GetChunk(rp.x, rp.z), grassMat);
                    RealisticFlowerBuilder.BuildFlowerClump(rp, 3, 1.8f, GetChunk(rp.x, rp.z), flowerColors[i % flowerColors.Length]);
                }

                for (int i = 0; i < 16; i++)
                {
                    float ang = i / 16f * Mathf.PI * 2f;
                    float r = 24.5f + Random.Range(-1f, 1.5f);
                    Vector3 tp = new Vector3(templeCenter.x + Mathf.Cos(ang) * r, 0f, templeCenter.z + Mathf.Sin(ang) * r);
                    RealisticGrassBuilder.BuildGrassClump(tp, 6, 2.5f, GetChunk(tp.x, tp.z), grassMat);
                    RealisticFlowerBuilder.BuildFlowerClump(tp, 3, 2.0f, GetChunk(tp.x, tp.z), flowerColors[(i + 2) % flowerColors.Length]);
                }

                for (int i = 0; i < 110; i++)
                {
                    Vector3 p = JungleRandomOffPath(C, entryPos, templeCenter, 116f);
                    RealisticGrassBuilder.BuildGrassClump(p, Random.Range(4, 7), Random.Range(3.2f, 5.5f), GetChunk(p.x, p.z), grassMat);
                    if (i % 2 == 0)
                    {
                        RealisticFlowerBuilder.BuildFlowerClump(p + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f)),
                            Random.Range(2, 4), Random.Range(2.4f, 4.2f), GetChunk(p.x, p.z), flowerColors[i % flowerColors.Length]);
                    }
                }
            }

            // 8. 20 Tanaman Bercahaya (GlowPlant) + Cahaya Atmosfer Rimba
            for (int i = 0; i < 20; i++)
            {
                Vector3 p = JungleRandomOffPath(C, entryPos, templeCenter, 128f);
                var plant = new GameObject("GlowPlant");
                plant.transform.SetParent(GetChunk(p.x, p.z), false);
                plant.transform.position = p;
                JungleCyl(plant.transform, "Stem", new Vector3(0f, 0.45f, 0f), 0.05f, 0.9f, vineMat);
                JungleSphere(plant.transform, "Bulb", new Vector3(0f, 1.0f, 0f), 0.22f, glowMat);
                var lg = new GameObject("GlowLight");
                lg.transform.SetParent(plant.transform, false);
                lg.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.3f, 1f, 0.9f);
                l.intensity = 1.4f;
                l.range = 7f;
                l.shadows = LightShadows.None;
            }

            var amb = new GameObject("Jungle_AmbientLight");
            amb.transform.SetParent(root, false);
            amb.transform.position = C + new Vector3(0f, 40f, 0f);
            var al = amb.AddComponent<Light>();
            al.type = LightType.Point;
            al.color = new Color(0.5f, 1f, 0.6f);
            al.intensity = 1.2f;
            al.range = 220f;

            // 9. Resource Interaktif: 3 Herbal Rimba
            PlaceArtResource(root, "JungleHerb_1", "EA03_Nature_Bush_03b", "jungle_herb", "Tekan E untuk memetik Herbal Rimba",
                new Vector3(pondXZ.x + 6f, 0f, pondXZ.y + 14f), Quaternion.identity, Vector3.one * 0.9f, slavicMat, new Color(0.4f, 0.9f, 0.3f));
            PlaceArtResource(root, "JungleHerb_2", "EA03_Nature_Bush_03b", "jungle_herb", "Tekan E untuk memetik Herbal Rimba",
                new Vector3(C.x + 14f, 0f, C.z - 20f), Quaternion.identity, Vector3.one * 0.9f, slavicMat, new Color(0.4f, 0.9f, 0.3f));
            PlaceArtResource(root, "JungleHerb_3", "EA03_Nature_Bush_03b", "jungle_herb", "Tekan E untuk memetik Herbal Rimba",
                new Vector3(C.x - 16f, 0f, C.z + 30f), Quaternion.identity, Vector3.one * 0.9f, slavicMat, new Color(0.4f, 0.9f, 0.3f));

            // 10. NPC Penjelajah Rimba di tepi hutan hujan
            SpawnNPC(root, "NPC_PenjelajahRimba", entryPos + new Vector3(4.5f, 0f, 7.5f),
                Quaternion.Euler(0f, -120f, 0f), Color.white,
                "Selamat datang di Hutan Rimba Belantara! Di antara pohon-pohon raksasa ini banyak tumbuh " +
                "buah Kakao di batang pohon serta Semangka segar yang selalu berbuah kembali saat dipetik!");

            // 11. 3 Penjaga Elite Kuil Rimba
            SpawnEnemyMarker(root, "Elite_JungleGuardian_1", templeCenter + new Vector3(-12f, 0f, -22f));
            SpawnEnemyMarker(root, "Elite_JungleGuardian_2", templeCenter + new Vector3( 12f, 0f, -22f));
            SpawnEnemyMarker(root, "Elite_JungleGuardian_3", templeCenter + new Vector3(  0f, 0f, -32f));

            jungleRoot.SetActive(true);
        }
        finally
        {
            Random.state = prevRng;
        }
    }

    private static void BuildOrLoadSharedJungleSanctuaryMeshes(
        out SharedJungleTreeVariant[] giantVariants,
        out SharedJungleTreeVariant[] midVariants,
        out Mesh[] bushVariants,
        out Mesh sharedDiscMesh,
        out Mesh sharedPondMesh,
        out Mesh cocoaPodMesh)
    {
        JungleEnsureFolder(JungleArtFolder);
        var byName = new Dictionary<string, Mesh>();
        var existingAll = AssetDatabase.LoadAllAssetsAtPath(JungleSharedMeshP);
        if (existingAll != null)
        {
            foreach (var obj in existingAll)
                if (obj is Mesh m && !string.IsNullOrEmpty(m.name))
                    byName[m.name] = m;
        }

        bool hasMain = AssetDatabase.LoadMainAssetAtPath(JungleSharedMeshP) != null;
        bool createdAny = false;

        Mesh PersistOrGet(string meshName, System.Func<Mesh> creator)
        {
            if (byName.TryGetValue(meshName, out Mesh existing) && existing != null && existing.vertexCount > 0)
                return existing;
            Mesh created = creator();
            created.name = meshName;
            if (!hasMain)
            {
                AssetDatabase.CreateAsset(created, JungleSharedMeshP);
                hasMain = true;
            }
            else
            {
                AssetDatabase.AddObjectToAsset(created, JungleSharedMeshP);
            }
            byName[meshName] = created;
            createdAny = true;
            return created;
        }

        AssetDatabase.StartAssetEditing();
        try
        {
            // 1. Mesh Disc Tanah Organik (radius 1, diskalakan per-objek -> 1 mesh untuk 66 petak!)
            sharedDiscMesh = PersistOrGet("JungleShared_GroundDisc", () =>
            {
                const int segs = 24;
                var verts = new Vector3[segs + 1];
                var uvs   = new Vector2[segs + 1];
                var tris  = new int[segs * 3];
                verts[0] = Vector3.zero;
                uvs[0]   = new Vector2(0.5f, 0.5f);
                for (int i = 0; i < segs; i++)
                {
                    float ang = i / (float)segs * Mathf.PI * 2f;
                    verts[i + 1] = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    uvs[i + 1]   = new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f);
                    int next = (i + 1) % segs;
                    tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = next + 1;
                }
                var m = new Mesh();
                m.vertices = verts; m.uv = uvs; m.triangles = tris;
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            });

            // 2. Mesh Kolam Rimba
            sharedPondMesh = PersistOrGet("JungleShared_PondWater", () =>
                CreateTessellatedWaterMesh("JungleShared_PondWater", 12f, 0.04f, 12, 48));

            // 3. 3 Varian Pohon Raksasa (Giant) & 3 Varian Pohon Menengah (Mid) dari JungleTree asli!
            SharedJungleTreeVariant BuildTreeVariant(string tag, float h, float baseR, int leaves, int seed)
            {
                string tName = $"JungleShared_{tag}_Trunk";
                string cName = $"JungleShared_{tag}_Canopy";
                string kName = $"JungleShared_{tag}_Col";

                if (byName.ContainsKey(tName) && byName.ContainsKey(cName) && byName.ContainsKey(kName))
                {
                    return new SharedJungleTreeVariant
                    {
                        trunkMesh = byName[tName],
                        canopyMesh = byName[cName],
                        collisionMesh = byName[kName],
                        baseHeight = h
                    };
                }

                var tmp = new GameObject("_TmpJungleTreeGen");
                var jt = tmp.AddComponent<JungleTree>();
                jt.height = h;
                jt.baseRadius = baseR;
                jt.topRadius = baseR * 0.32f;
                jt.buttressCount = 6;
                jt.buttressFlare = 1.4f;
                jt.buttressHeight = h * 0.12f;
                jt.canopyRadius = 10f * (h / 38f);
                jt.leafClusters = leaves;
                jt.canopyStart = 0.58f;
                jt.clusterSize = new Vector2(4.5f, 8f) * (h / 38f);
                jt.Build(seed);

                Mesh rawTrunk = tmp.transform.Find("Trunk")?.GetComponent<MeshFilter>()?.sharedMesh;
                Mesh rawCanopy = tmp.transform.Find("Canopy")?.GetComponent<MeshFilter>()?.sharedMesh;
                Mesh rawCol = tmp.transform.Find("TrunkCollision")?.GetComponent<MeshCollider>()?.sharedMesh;

                Mesh savedTrunk  = rawTrunk  != null ? PersistOrGet(tName, () => Object.Instantiate(rawTrunk))  : null;
                Mesh savedCanopy = rawCanopy != null ? PersistOrGet(cName, () => Object.Instantiate(rawCanopy)) : null;
                Mesh savedCol    = rawCol    != null ? PersistOrGet(kName, () => Object.Instantiate(rawCol))    : null;

                Object.DestroyImmediate(tmp);
                if (rawTrunk  != null && !AssetDatabase.Contains(rawTrunk))  Object.DestroyImmediate(rawTrunk);
                if (rawCanopy != null && !AssetDatabase.Contains(rawCanopy)) Object.DestroyImmediate(rawCanopy);
                if (rawCol    != null && !AssetDatabase.Contains(rawCol))    Object.DestroyImmediate(rawCol);
                return new SharedJungleTreeVariant
                {
                    trunkMesh = savedTrunk,
                    canopyMesh = savedCanopy,
                    collisionMesh = savedCol,
                    baseHeight = h
                };
            }

            giantVariants = new SharedJungleTreeVariant[3];
            for (int v = 0; v < 3; v++)
                giantVariants[v] = BuildTreeVariant($"Giant_v{v}", 44f, 2.25f, 26, 12345 + v * 97);

            midVariants = new SharedJungleTreeVariant[3];
            for (int v = 0; v < 3; v++)
                midVariants[v] = BuildTreeVariant($"Mid_v{v}", 26f, 1.10f, 16, 22345 + v * 83);

            // 4. 3 Varian Semak Rimba Lumpy
            bushVariants = new Mesh[3];
            for (int v = 0; v < 3; v++)
            {
                int seed = 32000 + v * 59;
                bushVariants[v] = PersistOrGet($"JungleShared_Bush_v{v}", () =>
                {
                    Random.State oldR = Random.state;
                    Random.InitState(seed);
                    var parts = new List<CombineInstance>();
                    Mesh lumpy = JungleTree.LumpySphere();
                    int n = Random.Range(3, 6);
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p = new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(0.3f, 0.9f), Random.Range(-1.1f, 1.1f));
                        float s = Random.Range(1.0f, 1.9f);
                        parts.Add(new CombineInstance
                        {
                            mesh = lumpy,
                            transform = Matrix4x4.TRS(p, Quaternion.Euler(0, Random.value * 360f, 0), new Vector3(s, s * 0.6f, s))
                        });
                    }
                    Random.state = oldR;
                    return JungleTree.Combine(parts);
                });
            }

            // 5. Mesh Buah Kakao 3D Beralur 8 Rusuk (1 mesh berbagi untuk seluruh Pohon Rimba!)
            cocoaPodMesh = PersistOrGet("JungleShared_CocoaPod", () => Object.Instantiate(JungleCocoaPod.GetOrCreateSharedCocoaPodMesh()));
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        if (createdAny)
        {
            AssetDatabase.SaveAssets();
            EditorUtility.UnloadUnusedAssetsImmediate();
        }
    }

    public static void AddJunglePortalOnly()
    {
        if (Application.isPlaying)
        {
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Stop!", "Hentikan Play Mode dulu.", "OK");
            return;
        }

        Random.InitState(20261115);
        var slavicMat = AssetMaterialSetup.SetupSlavicMaterial();
        var grassMat  = AssetMaterialSetup.SetupGrassMaterial();
        SetupJungleBiome(slavicMat, grassMat);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Portal Jungle Dibangun!",
                "Portal ada di barat laut alun-alun desa (dekat jalan utara).\n" +
                "Jalan masuk ke gerbang dari arah jalan, lalu Anda tiba di Jungle Biome.", "OK");
    }

    // ─────────────────────────────────────────────────────────────────────
    //  ENTRY POINT
    // ─────────────────────────────────────────────────────────────────────
    static void SetupJungleBiome(Material slavicMat, Material grassMat)
    {
        // Bersihkan hasil build sebelumnya (termasuk yang sedang inactive)
        var activeScene = EditorSceneManager.GetActiveScene();
        var rootObjects = activeScene.GetRootGameObjects();
        foreach (var go in rootObjects)
        {
            if (go != null && (go.name == "--- JUNGLE BIOME ---" || go.name == "--- JUNGLE PORTAL (VILLAGE) ---"))
            {
                Object.DestroyImmediate(go);
            }
        }

        var villageRoot = new GameObject("--- JUNGLE PORTAL (VILLAGE) ---");
        var jungleRoot  = new GameObject("--- JUNGLE BIOME ---");

        // Material
        var barkMat      = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: false);
        var birchBarkMat = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: true);
        var summerLeaf   = AssetMaterialSetup.SetupProceduralFoliageMaterial("SUMMER");
        var springLeaf   = AssetMaterialSetup.SetupProceduralFoliageMaterial("SPRING");

        var stoneMat  = JungleMat("M_Jungle_MossyStone", new Color(0.36f, 0.42f, 0.34f), 0.08f);
        var darkStone = JungleMat("M_Jungle_DarkStone",  new Color(0.20f, 0.24f, 0.21f), 0.10f);
        var runeMat   = JungleMat("M_Jungle_Rune",       new Color(0.35f, 1.00f, 0.60f), 0.30f, new Color(0.15f, 1f, 0.5f) * 3f);
        var vineMat   = JungleMat("M_Jungle_Vine",       new Color(0.12f, 0.38f, 0.10f), 0.15f);
        var groundMat = JungleMat("M_Jungle_Ground",     new Color(0.13f, 0.30f, 0.10f), 0.05f);
        var glowMat   = JungleMat("M_Jungle_GlowPlant",  new Color(0.50f, 1.00f, 0.90f), 0.40f, new Color(0.1f, 0.9f, 0.8f) * 3f);
        var woodMat   = JungleMat("M_Jungle_Wood",       new Color(0.30f, 0.20f, 0.12f), 0.15f);

        var tex     = GetOrCreatePortalTexture();
        var energy1 = GetOrCreatePortalEnergyMat("M_Portal_Energy_1", tex, new Color(0.75f, 1f, 0.85f, 0.85f), new Vector2(1f, 1f));
        var energy2 = GetOrCreatePortalEnergyMat("M_Portal_Energy_2", tex, new Color(0.30f, 1f, 0.60f, 0.60f), new Vector2(1.7f, 1.3f));
        var glowCol = new Color(0.3f, 1f, 0.6f);

        // ── Titik kedatangan ──
        Quaternion vRot = Quaternion.Euler(0f, VillagePortalYaw, 0f);
        Vector3 vFwd = vRot * Vector3.forward;
        var villageArrival = new GameObject("Arrival_Village").transform;
        villageArrival.SetParent(villageRoot.transform);
        villageArrival.position = VillagePortalPos + vFwd * 5.5f + Vector3.up * 1.1f;
        villageArrival.rotation = vRot;

        Vector3 jPortalPos = JungleCenter + new Vector3(0f, 0f, -80f);
        var jungleArrival = new GameObject("Arrival_Jungle").transform;
        jungleArrival.SetParent(jungleRoot.transform);
        jungleArrival.position = jPortalPos + Vector3.forward * 5.5f + Vector3.up * 1.1f;
        jungleArrival.rotation = Quaternion.identity;

        // ── Portal di desa ──
        var vGate = BuildJunglePortalGate(villageRoot.transform, "Portal_To_Jungle", VillagePortalPos, VillagePortalYaw,
            stoneMat, darkStone, runeMat, vineMat, energy1, energy2, glowCol, "Gerbang Rimba Belantara");
        vGate.destination = jungleArrival;

        Vector3 npcOff = vRot * new Vector3(3.8f, 0f, 3.2f);
        SpawnNPC(villageRoot.transform, "NPC_PenjagaPortal", VillagePortalPos + npcOff,
            Quaternion.LookRotation(new Vector3(-npcOff.x, 0f, -npcOff.z)), Color.white,
            "Gerbang kuno ini terbuka ke Rimba Belantara di timur jauh. Udara di sana lembap dan penuh bahaya, " +
            "tapi tanaman langka dan reruntuhan kuil menanti. Melangkahlah ke cahaya hijau itu jika kamu berani!");

        // ── Jungle biome ──
        BuildJungleBiome(jungleRoot.transform, jPortalPos, jungleArrival, slavicMat, grassMat,
            barkMat, birchBarkMat, summerLeaf, springLeaf,
            stoneMat, darkStone, runeMat, vineMat, groundMat, glowMat, woodMat, energy1, energy2, glowCol, out var jGate);
        jGate.destination = villageArrival;

        // Pastikan jungleRoot dan villageRoot selalu aktif
        jungleRoot.SetActive(true);
        villageRoot.SetActive(true);

        // Daftarkan zona Jungle ke ChunkRenderDistance agar tidak di-cull secara salah
        var crd = ChunkRenderDistance.Instance ?? Object.FindObjectOfType<ChunkRenderDistance>(true);
        if (crd != null)
        {
            crd.RegisterZone("Hutan Rimba Belantara", jungleRoot, JungleCenter, 220f);
            EditorUtility.SetDirty(crd);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  PORTAL GATE (gerbang batu + energi)
    // ─────────────────────────────────────────────────────────────────────
    public static PortalGate BuildJunglePortalGate(Transform parent, string name, Vector3 pos, float yaw,
        Material stone, Material dark, Material rune, Material vine,
        Material energy1, Material energy2, Color glowColor, string label)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var t = root.transform;

        float a  = PortalOpeningHalfWidth;
        float h0 = PortalOpeningHeight;
        float fy = PortalFloorY;
        float R  = a + 0.45f; // radius tengah busur batu (tebal 0.9 m)

        // Alas bertingkat (tiap anak tangga <= 0.1 m, mudah dilalui)
        JungleBox(t, "Platform_Tier1", new Vector3(0f, 0.05f, 0f), new Vector3(6.6f, 0.10f, 4.6f), stone);
        JungleBox(t, "Platform_Tier2", new Vector3(0f, 0.10f, 0f), new Vector3(5.2f, 0.20f, 3.2f), dark);

        // Dua pilar + alas pilar
        foreach (float sx in new[] { -1f, 1f })
        {
            JungleBox(t, "Pillar",     new Vector3(sx * R, fy + h0 * 0.5f, 0f), new Vector3(0.9f, h0, 1.1f), stone);
            JungleBox(t, "PillarBase", new Vector3(sx * R, fy + 0.25f, 0f),     new Vector3(1.2f, 0.5f, 1.4f), dark);
        }

        // Busur setengah lingkaran dari 14 balok batu
        const int N = 14;
        float segLen = Mathf.PI * R / N * 1.12f;
        for (int i = 0; i < N; i++)
        {
            float ang = Mathf.PI * (i + 0.5f) / N;
            Vector3 p = new Vector3(Mathf.Cos(ang) * R, fy + h0 + Mathf.Sin(ang) * R, 0f);
            JungleBox(t, "ArchStone", p, new Vector3(0.9f, segLen, 1.1f), (i % 2 == 0) ? stone : dark,
                new Vector3(0f, 0f, ang * Mathf.Rad2Deg));

            // Rune bercahaya di muka depan & belakang busur
            foreach (float sz in new[] { -1f, 1f })
            {
                Vector3 rp = new Vector3(Mathf.Cos(ang) * R, fy + h0 + Mathf.Sin(ang) * R, sz * 0.56f);
                JungleBox(t, "ArchRune", rp, new Vector3(0.14f, segLen * 0.45f, 0.04f), rune,
                    new Vector3(0f, 0f, ang * Mathf.Rad2Deg), false);
            }
        }
        JungleBox(t, "Keystone", new Vector3(0f, fy + h0 + R, 0f), new Vector3(1.2f, 1.1f, 1.3f), dark);

        // Rune pada pilar
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                    JungleBox(t, "PillarRune", new Vector3(sx * R, fy + 0.9f + k * 0.65f, sz * 0.56f),
                        new Vector3(0.12f, 0.34f, 0.04f), rune, default, false);

        // Sulur menjuntai di pilar (hanya visual)
        for (int v = 0; v < 6; v++)
        {
            float sx = (v % 2 == 0) ? -1f : 1f;
            float len = Random.Range(1.6f, 3.2f);
            JungleCyl(t, "Vine", new Vector3(sx * (R + Random.Range(-0.3f, 0.3f)), fy + h0 + 0.2f - len * 0.5f, 0.6f),
                0.04f, len, vine);
        }

        // Selaput energi: 2 lapisan, tekstur digulirkan oleh PortalGate
        var mesh = CreatePortalOpeningMesh(a, h0);
        var l1 = CreateMeshObject("Energy_Layer1", t, mesh, energy1, Color.green);
        l1.transform.localPosition = new Vector3(0f, fy, 0.02f);
        var l2 = CreateMeshObject("Energy_Layer2", t, mesh, energy2, Color.green);
        l2.transform.localPosition = new Vector3(0f, fy, -0.02f);
        foreach (var go in new[] { l1, l2 })
        {
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // Bola cahaya berputar di dalam bukaan
        var pivot = new GameObject("OrbitPivot");
        pivot.transform.SetParent(t, false);
        pivot.transform.localPosition = new Vector3(0f, fy + h0 * 0.6f, 0f);
        for (int i = 0; i < 6; i++)
        {
            float ang = i / 6f * Mathf.PI * 2f;
            JungleSphere(pivot.transform, "Orb", new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * 1.05f, 0.11f, rune);
        }

        // Cahaya portal
        var lightGo = new GameObject("PortalGlow");
        lightGo.transform.SetParent(t, false);
        lightGo.transform.localPosition = new Vector3(0f, fy + h0 * 0.7f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = glowColor;
        light.intensity = 2.5f;
        light.range = 16f;
        light.shadows = LightShadows.None;

        // Papan nama portal — satu label di sisi depan (arah datang pemain), satu di belakang
        float labelY = fy + h0 + R + 1.5f;
        // Side 0 = depan (Z+), menghadap ke pemain yang berdiri di Z negatif → Euler(0, 180, 0)
        // Side 1 = belakang (Z-), menghadap ke pemain yang berdiri di Z positif → Euler(0, 0, 0)
        var labelData = new (float z, float yaw)[] { (1.2f, 180f), (-1.2f, 0f) };
        foreach (var (lz, lyaw) in labelData)
        {
            var lg = new GameObject("Label");
            lg.layer = LayerMask.NameToLayer("UI");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, labelY, lz);
            lg.transform.localRotation = Quaternion.Euler(0f, lyaw, 0f);

            var navMod = lg.AddComponent<NavMeshModifier>();
            navMod.ignoreFromBuild = true;

            var tmp = lg.AddComponent<TextMeshPro>();
            tmp.text            = label;
            tmp.fontSize        = 6f;
            tmp.fontStyle       = FontStyles.Bold;
            tmp.alignment       = TextAlignmentOptions.Center;
            tmp.color           = new Color(0.75f, 1f, 0.85f);
            tmp.rectTransform.sizeDelta = new Vector2(14f, 2f);
            tmp.ForceMeshUpdate();
        }

        // Komponen portal + trigger (menutupi seluruh bukaan)
        var gate = root.AddComponent<PortalGate>();
        var box = root.GetComponent<BoxCollider>();
        box.isTrigger = true;
        float trigH = h0 + 0.6f;
        box.center = new Vector3(0f, fy + trigH * 0.5f, 0f);
        box.size = new Vector3(a * 2f - 0.3f, trigH, 0.6f);

        gate.portalLabel = label;
        gate.energyRenderers = new Renderer[] { l1.GetComponent<Renderer>(), l2.GetComponent<Renderer>() };
        gate.scrollSpeeds = new Vector2[] { new Vector2(0.03f, 0.22f), new Vector2(-0.05f, -0.16f) };
        gate.glowLight = light;
        gate.orbitPivot = pivot.transform;
        return gate;
    }

    /// <summary>Mesh bukaan portal: persegi panjang + setengah lingkaran di atas, double-sided.</summary>
    static Mesh CreatePortalOpeningMesh(float halfW, float straightH, int arcSegs = 24)
    {
        var perim = new List<Vector2>();
        perim.Add(new Vector2(halfW, 0f));
        perim.Add(new Vector2(halfW, straightH));
        for (int i = 1; i < arcSegs; i++)
        {
            float ang = Mathf.PI * i / arcSegs;
            perim.Add(new Vector2(Mathf.Cos(ang) * halfW, straightH + Mathf.Sin(ang) * halfW));
        }
        perim.Add(new Vector2(-halfW, straightH));
        perim.Add(new Vector2(-halfW, 0f));

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs   = new List<Vector2>();
        var tris  = new List<int>();

        void AddFace(float z, Vector3 normal, bool flip)
        {
            int start = verts.Count;
            Vector2 c = new Vector2(0f, straightH * 0.5f);
            verts.Add(new Vector3(c.x, c.y, z)); norms.Add(normal); uvs.Add(c * 0.5f);
            foreach (var p in perim) { verts.Add(new Vector3(p.x, p.y, z)); norms.Add(normal); uvs.Add(p * 0.5f); }
            int n = perim.Count;
            for (int i = 0; i < n; i++)
            {
                int p0 = start + 1 + i;
                int p1 = start + 1 + (i + 1) % n;
                if (!flip) { tris.Add(start); tris.Add(p1); tris.Add(p0); }
                else       { tris.Add(start); tris.Add(p0); tris.Add(p1); }
            }
        }
        AddFace(0f, Vector3.back, false);
        AddFace(0f, Vector3.forward, true);

        var mesh = new Mesh { name = "PortalOpening" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  JUNGLE BIOME
    // ─────────────────────────────────────────────────────────────────────
    static void BuildJungleBiome(Transform root, Vector3 jPortalPos, Transform jungleArrival,
        Material slavicMat, Material grassMat,
        Material barkMat, Material birchBarkMat, Material summerLeaf, Material springLeaf,
        Material stoneMat, Material darkStone, Material runeMat, Material vineMat,
        Material groundMat, Material glowMat, Material woodMat,
        Material energy1, Material energy2, Color glowCol, out PortalGate returnGate)
    {
        Vector3 C = JungleCenter;
        Vector3 templeCenter = C + new Vector3(0f, 0f, 60f);
        Vector2 pondXZ  = new Vector2(C.x - 38f, C.z - 5f);
        Vector2 temple2 = new Vector2(templeCenter.x, templeCenter.z);
        Vector2 portal2 = new Vector2(jPortalPos.x, jPortalPos.z);

        // ── 1. DASAR TANAH HUTAN RIMBA & POLA TANAH ORGANIK (HIJAU LUMUT & COKLAT SUBUR) ──
        var groundContainer = new GameObject("Jungle_Ground_Terrain");
        groundContainer.transform.SetParent(root);

        // A. Dasar Utama: Tanah Hutan Tropis Coklat Hangat (Warm Forest Loam)
        var loamBaseMat = JungleMat("M_Jungle_Earth_Loam", new Color(0.24f, 0.17f, 0.11f), 0.05f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Jungle_Ground_LoamBase";
        ground.transform.SetParent(groundContainer.transform);
        ground.transform.position = C + Vector3.up * 0.015f;
        ground.transform.localScale = new Vector3(26f, 1f, 26f);
        ground.GetComponent<Renderer>().sharedMaterial = loamBaseMat;
        Object.DestroyImmediate(ground.GetComponent<Collider>());

        // B. Material Hamparan Tanah Hijau Lumut Tropis & Tanah Coklat Lumpur Lembap
        var mossGreenMat  = JungleMat("M_Jungle_Moss_Green",   new Color(0.14f, 0.36f, 0.11f), 0.04f);
        var lushGreenMat  = JungleMat("M_Jungle_Lush_Green",   new Color(0.19f, 0.44f, 0.13f), 0.04f);
        var deepMossMat   = JungleMat("M_Jungle_Deep_Moss",    new Color(0.10f, 0.28f, 0.08f), 0.04f);
        var moistMudMat   = JungleMat("M_Jungle_Moist_Mud",    new Color(0.15f, 0.10f, 0.06f), 0.08f);
        var richEarthMat  = JungleMat("M_Jungle_Rich_Earth",   new Color(0.20f, 0.14f, 0.09f), 0.06f);

        // C. Hamparan Tanah Hijau Lumut Tropis di Sepanjang Sisi Jalan Batu Kuno
        for (float zPath = jPortalPos.z + 5f; zPath <= templeCenter.z - 16f; zPath += 12f)
        {
            CreateGroundPatch(groundContainer.transform, "Jungle_Flank_West_Green",
                new Vector3(C.x - 7.5f, 0f, zPath), Random.Range(6.5f, 9.5f), Random.Range(8f, 13f),
                (Mathf.RoundToInt(zPath) % 2 == 0) ? mossGreenMat : lushGreenMat, 0.022f);

            CreateGroundPatch(groundContainer.transform, "Jungle_Flank_East_Green",
                new Vector3(C.x + 7.5f, 0f, zPath), Random.Range(6.5f, 9.5f), Random.Range(8f, 13f),
                (Mathf.RoundToInt(zPath) % 2 == 0) ? lushGreenMat : mossGreenMat, 0.022f);
        }

        // D. Hamparan Hijau Lumut & Lumpur Lembap Membingkai Kolam Rimba
        CreateGroundPatch(groundContainer.transform, "Pond_Moss_Outer",
            new Vector3(pondXZ.x, 0f, pondXZ.y), 24f, 24f, deepMossMat, 0.021f);
        CreateGroundPatch(groundContainer.transform, "Pond_Mud_Inner",
            new Vector3(pondXZ.x, 0f, pondXZ.y), 15f, 15f, moistMudMat, 0.023f);

        // E. 45 Petak Tanah Hijau Lumut & 25 Petak Tanah Coklat Basah Tersebar Alami
        for (int i = 0; i < 45; i++)
        {
            Vector3 p = JungleRandomOffPath(C, jPortalPos, templeCenter, 115f);
            float rx = Random.Range(12f, 25f);
            float rz = Random.Range(10f, 22f);
            var m = (i % 3 == 0) ? deepMossMat : ((i % 3 == 1) ? mossGreenMat : lushGreenMat);
            CreateGroundPatch(groundContainer.transform, $"Jungle_MossPatch_{i}", p, rx, rz, m, 0.024f);
        }

        for (int i = 0; i < 25; i++)
        {
            Vector3 p = JungleRandomOffPath(C, jPortalPos, templeCenter, 110f);
            float rx = Random.Range(7f, 15f);
            float rz = Random.Range(6f, 13f);
            var m = (i % 2 == 0) ? richEarthMat : moistMudMat;
            CreateGroundPatch(groundContainer.transform, $"Jungle_EarthPatch_{i}", p, rx, rz, m, 0.026f);
        }

        // Portal kembali ke desa
        returnGate = BuildJunglePortalGate(root, "Portal_Return_To_Village", jPortalPos, 0f,
            stoneMat, darkStone, runeMat, vineMat, energy1, energy2, glowCol, "Kembali ke Desa Eldara");

        // Jalan batu kuno: portal -> kuil
        var roadMat = GetOrCreateVillageRoadMaterial();
        CreateContinuousPavedRoad(root, "Jungle_Ancient_Path",
            new Vector3(C.x, 0f, jPortalPos.z + 4.5f), new Vector3(C.x, 0f, templeCenter.z - 14f - 2.2f),
            3.4f, roadMat, 2.5f);

        // Kuil bertingkat
        BuildJungleTemple(root, templeCenter, stoneMat, darkStone, runeMat, vineMat, slavicMat);

        // Kolam rimba
        var waterMesh = CreateTessellatedWaterMesh("Jungle_Pond_Mesh", 12f, 0.04f, 12, 48);
        var pond = CreateMeshObject("Jungle_Pond", root, waterMesh, GetOrCreateRealisticWaterMaterial(), new Color(0.1f, 0.4f, 0.4f));
        pond.transform.position = new Vector3(pondXZ.x, 0f, pondXZ.y);
        for (int i = 0; i < 10; i++)
        {
            float ang = i / 10f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            float r = 12.5f + Random.Range(0f, 1.5f);
            Vector3 rp = new Vector3(pondXZ.x + Mathf.Cos(ang) * r, 0f, pondXZ.y + Mathf.Sin(ang) * r);
            InstantiateArtModel("EA03_Environment_Rock_Head_01a", rp, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                Vector3.one * Random.Range(1.3f, 2.2f), root, slavicMat);
        }
        // Rumpun Lilypad 3D Realistis & Bunga Teratai Multi-Kelopak di Kolam Rimba
        for (int i = 0; i < 6; i++)
        {
            float ang = (i / 6f) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
            float r = Random.Range(2.8f, 9.2f);
            Vector3 lp = new Vector3(pondXZ.x + Mathf.Cos(ang) * r, 0.052f, pondXZ.y + Mathf.Sin(ang) * r);
            Eldara.RealisticLotusBuilder.SpawnLotusCluster(
                root, lp, seed: 8800 + i * 53,
                padCount: Random.Range(3, 5), bloomCount: Random.Range(1, 3),
                scaleMul: Random.Range(0.95f, 1.25f), name: $"JungleLotusCluster_{i + 1}");
        }

        // ── POHON RIMBA PROSEDURAL (JungleTree & JungleBush — persis seperti di JungleBiomeGenerator) ──
        if (!root.GetComponent<JungleWind>())
            root.gameObject.AddComponent<JungleWind>();

        // 1) Pohon Raksasa Purba (Pusat Rimba) dengan akar banir besar
        Vector3 giantPos = C + new Vector3(-42f, 0f, 55f);
        SpawnProceduralJungleTree(root, "AncientGiantTree", giantPos, 48f, 2.6f, 40, new Color(0.10f, 0.44f, 0.12f), 12345);

        var placed = new List<Vector2>();
        int treeSeed = 777;

        // 2) Gugusan Pohon Raksasa (Giant Trees) — tinggi 38-52m, batang besar berakar banir
        int giantCount = 0;
        int attempts = 0;
        while (giantCount < 20 && attempts < 2500)
        {
            attempts++;
            float x = C.x + Random.Range(-110f, 110f);
            float z = C.z + Random.Range(-110f, 110f);
            var p2 = new Vector2(x, z);

            if (Mathf.Abs(x - C.x) < 7f && z > jPortalPos.z - 8f && z < templeCenter.z - 8f) continue; // sterilkan jalan setapak
            if (Vector2.Distance(p2, pondXZ) < 16f) continue;
            if (Vector2.Distance(p2, temple2) < 28f) continue;
            if (Vector2.Distance(p2, portal2) < 14f) continue;
            if (Vector2.Distance(p2, new Vector2(giantPos.x, giantPos.z)) < 16f) continue;

            bool tooClose = false;
            foreach (var q in placed) if ((q - p2).sqrMagnitude < 144f) { tooClose = true; break; }
            if (tooClose) continue;

            float h = Random.Range(38f, 52f);
            float r = Random.Range(1.8f, 2.6f);
            Color leafCol = Color.Lerp(new Color(0.08f, 0.38f, 0.10f), new Color(0.20f, 0.52f, 0.14f), Random.value);
            SpawnProceduralJungleTree(root, $"GiantTree_{giantCount}", new Vector3(x, 0f, z), h, r, Random.Range(30, 42), leafCol, treeSeed + giantCount * 37);
            placed.Add(p2);
            giantCount++;
        }

        // 3) Pohon Menengah (Mid Trees) — tinggi 20-32m, tajuk hijau awan bertingkat
        int midCount = 0;
        attempts = 0;
        while (midCount < 50 && attempts < 3500)
        {
            attempts++;
            float x = C.x + Random.Range(-115f, 115f);
            float z = C.z + Random.Range(-115f, 115f);
            var p2 = new Vector2(x, z);

            if (Mathf.Abs(x - C.x) < 5.5f && z > jPortalPos.z - 6f && z < templeCenter.z - 10f) continue;
            if (Vector2.Distance(p2, pondXZ) < 14f) continue;
            if (Vector2.Distance(p2, temple2) < 24f) continue;
            if (Vector2.Distance(p2, portal2) < 12f) continue;

            bool tooClose = false;
            foreach (var q in placed) if ((q - p2).sqrMagnitude < 49f) { tooClose = true; break; }
            if (tooClose) continue;

            float h = Random.Range(20f, 32f);
            float r = Random.Range(0.85f, 1.35f);
            Color leafCol = Color.Lerp(new Color(0.12f, 0.44f, 0.14f), new Color(0.24f, 0.58f, 0.18f), Random.value);
            SpawnProceduralJungleTree(root, $"MidTree_{midCount}", new Vector3(x, 0f, z), h, r, Random.Range(18, 26), leafCol, treeSeed + 1000 + midCount * 23);
            placed.Add(p2);
            midCount++;
        }

        // 4) Semak Rimba Prosedural Lumpy (JungleBush dari JungleTree.LumpySphere) — 75 semak
        for (int i = 0; i < 75; i++)
        {
            Vector3 bp = JungleRandomOffPath(C, jPortalPos, templeCenter, 115f);
            SpawnProceduralJungleBush(root, $"JungleBush_{i}", bp, treeSeed + 2000 + i * 17);
        }

        // Semak, batu, rumput, bunga
        string[] bushModels = { "EA03_Nature_Bush_03b", "EA03_Nature_Bush_01c", "EA03_Nature_Bush_01b" };
        string[] rockModels = { "EA03_Environment_Rock_Head_01a", "EA03_Environment_Rock_Head_01b",
                                "EA03_Environment_Rock_CatHead_01a", "EA03_Environment_Rock_CatHead_01b" };
        for (int i = 0; i < 90; i++)
        {
            Vector3 p = JungleRandomOffPath(C, jPortalPos, templeCenter, 118f);
            InstantiateArtModel(bushModels[Random.Range(0, bushModels.Length)], p,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector3.one * Random.Range(1.3f, 2.2f), root, slavicMat);
        }
        for (int i = 0; i < 30; i++)
        {
            Vector3 p = JungleRandomOffPath(C, jPortalPos, templeCenter, 118f);
            InstantiateArtModel(rockModels[Random.Range(0, rockModels.Length)], p,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector3.one * Random.Range(1.5f, 3f), root, slavicMat);
        }
        if (grassMat != null)
        {
            var flowerColors = new RealisticFlowerBuilder.FlowerColor[]
            {
                RealisticFlowerBuilder.FlowerColor.MysticPurple,
                RealisticFlowerBuilder.FlowerColor.SkyBluebell,
                RealisticFlowerBuilder.FlowerColor.GoldenDandelion,
                RealisticFlowerBuilder.FlowerColor.RedPoppy,
                RealisticFlowerBuilder.FlowerColor.WhiteDaisy
            };

            var grassRoot = new GameObject("--- JUNGLE GRASS & FLOWERS ---");
            grassRoot.transform.SetParent(root);

            // 1) Bordir Rumput Lebat & Bunga di Sepanjang Sisi Jalan Batu Kuno
            for (float z = jPortalPos.z + 5.5f; z <= templeCenter.z - 16f; z += 2.8f)
            {
                // Sisi barat jalan
                Vector3 pWest = new Vector3(C.x - 2.5f + Random.Range(-0.3f, 0.3f), 0f, z);
                RealisticGrassBuilder.BuildGrassClump(pWest, 14, 1.8f, grassRoot.transform, grassMat);
                var colW = flowerColors[Mathf.Abs(Mathf.RoundToInt(z * 4)) % flowerColors.Length];
                RealisticFlowerBuilder.BuildFlowerClump(pWest, 6, 1.4f, grassRoot.transform, colW);

                // Sisi timur jalan
                Vector3 pEast = new Vector3(C.x + 2.5f + Random.Range(-0.3f, 0.3f), 0f, z);
                RealisticGrassBuilder.BuildGrassClump(pEast, 14, 1.8f, grassRoot.transform, grassMat);
                var colE = flowerColors[Mathf.Abs(Mathf.RoundToInt(z * 7)) % flowerColors.Length];
                RealisticFlowerBuilder.BuildFlowerClump(pEast, 6, 1.4f, grassRoot.transform, colE);
            }

            // 2) Bordir Rumput Lebat & Bunga di Tepian Kolam Rimba
            for (int i = 0; i < 20; i++)
            {
                float ang = i / 20f * Mathf.PI * 2f;
                float r = 13.8f + Random.Range(-0.5f, 1.2f);
                Vector3 rp = new Vector3(pondXZ.x + Mathf.Cos(ang) * r, 0f, pondXZ.y + Mathf.Sin(ang) * r);
                RealisticGrassBuilder.BuildGrassClump(rp, 15, 2.2f, grassRoot.transform, grassMat);
                var col = flowerColors[i % flowerColors.Length];
                RealisticFlowerBuilder.BuildFlowerClump(rp, 7, 1.8f, grassRoot.transform, col);
            }

            // 3) Rumput & Bunga Mengelilingi Pelataran Kuil Rimba Kuno
            for (int i = 0; i < 18; i++)
            {
                float ang = i / 18f * Mathf.PI * 2f;
                float r = 24.5f + Random.Range(-1f, 1.5f);
                Vector3 tp = new Vector3(templeCenter.x + Mathf.Cos(ang) * r, 0f, templeCenter.z + Mathf.Sin(ang) * r);
                RealisticGrassBuilder.BuildGrassClump(tp, 16, 2.5f, grassRoot.transform, grassMat);
                var col = flowerColors[(i + 2) % flowerColors.Length];
                RealisticFlowerBuilder.BuildFlowerClump(tp, 8, 2.0f, grassRoot.transform, col);
            }

            // 4) Hamparan Rumput Lebat & Bunga Liar Rimba Tersebar Luas (220 Titik)
            for (int i = 0; i < 220; i++)
            {
                Vector3 p = JungleRandomOffPath(C, jPortalPos, templeCenter, 118f);
                RealisticGrassBuilder.BuildGrassClump(p, Random.Range(12, 18), Random.Range(3.5f, 6.0f), grassRoot.transform, grassMat);
                if (i % 2 == 0)
                {
                    var col = flowerColors[i % flowerColors.Length];
                    RealisticFlowerBuilder.BuildFlowerClump(p + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f)),
                        Random.Range(5, 10), Random.Range(2.5f, 4.5f), grassRoot.transform, col);
                }
            }
        }

        // Tanaman bercahaya (aksen malam hari)
        for (int i = 0; i < 14; i++)
        {
            Vector3 p = JungleRandomOffPath(C, jPortalPos, templeCenter, 100f);
            var plant = new GameObject("GlowPlant");
            plant.transform.SetParent(root);
            plant.transform.position = p;
            JungleCyl(plant.transform, "Stem", new Vector3(0f, 0.45f, 0f), 0.05f, 0.9f, vineMat);
            JungleSphere(plant.transform, "Bulb", new Vector3(0f, 1.0f, 0f), 0.22f, glowMat);
            var lg = new GameObject("GlowLight");
            lg.transform.SetParent(plant.transform, false);
            lg.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.3f, 1f, 0.9f);
            l.intensity = 1.4f;
            l.range = 7f;
            l.shadows = LightShadows.None;
        }

        // Cahaya atmosfer rimba
        var amb = new GameObject("Jungle_AmbientLight");
        amb.transform.SetParent(root);
        amb.transform.position = C + new Vector3(0f, 40f, 0f);
        var al = amb.AddComponent<Light>();
        al.type = LightType.Point;
        al.color = new Color(0.5f, 1f, 0.6f);
        al.intensity = 1.2f;
        al.range = 220f;

        // Resource
        PlaceArtResource(root, "JungleHerb_1", "EA03_Nature_Bush_03b", "jungle_herb", "Tekan E untuk memetik Herbal Rimba",
            new Vector3(pondXZ.x + 6f, 0f, pondXZ.y + 14f), Quaternion.identity, Vector3.one * 0.9f, slavicMat, new Color(0.4f, 0.9f, 0.3f));
        PlaceArtResource(root, "JungleHerb_2", "EA03_Nature_Bush_03b", "jungle_herb", "Tekan E untuk memetik Herbal Rimba",
            new Vector3(C.x + 14f, 0f, C.z - 20f), Quaternion.identity, Vector3.one * 0.9f, slavicMat, new Color(0.4f, 0.9f, 0.3f));
        PlaceArtResource(root, "JungleHerb_3", "EA03_Nature_Bush_03b", "jungle_herb", "Tekan E untuk memetik Herbal Rimba",
            new Vector3(C.x - 16f, 0f, C.z + 30f), Quaternion.identity, Vector3.one * 0.9f, slavicMat, new Color(0.4f, 0.9f, 0.3f));
        PlaceArtResource(root, "AncientRelic", "EA03_Environment_Rock_CatHead_01a", "ancient_relic", "Tekan E untuk mengambil Relik Kuno",
            templeCenter + new Vector3(0f, 6.1f, 0f), Quaternion.identity, Vector3.one * 0.5f, slavicMat, new Color(0.3f, 1f, 0.6f));

        // NPC penjelajah di dekat portal
        SpawnNPC(root, "NPC_PenjelajahRimba", jungleArrival.position + new Vector3(4.5f, -1.1f, 2f),
            Quaternion.Euler(0f, -120f, 0f), Color.white,
            "Syukurlah ada orang lain! Kuil di utara dijaga makhluk rimba yang kuat. " +
            "Ikuti jalan batu kuno itu, dan tetap waspada. Portal kembali ada di belakangmu.");

        // Musuh elite
        SpawnEnemyMarker(root, "Elite_JungleGuardian_1", templeCenter + new Vector3(-12f, 0f, -22f));
        SpawnEnemyMarker(root, "Elite_JungleGuardian_2", templeCenter + new Vector3( 12f, 0f, -22f));
        SpawnEnemyMarker(root, "Elite_JungleGuardian_3", templeCenter + new Vector3(  0f, 0f, -32f));

        BuildJungleBoundary(root, C, 125f);
    }

    static Vector3 JungleRandomOffPath(Vector3 C, Vector3 jPortalPos, Vector3 templeCenter, float range)
    {
        Vector2 pond2   = new Vector2(C.x - 38f, C.z - 5f);
        Vector2 lagoon2 = new Vector2(460f, 460f);
        for (int tries = 0; tries < 28; tries++)
        {
            float x = C.x + Random.Range(-range, range);
            float z = C.z + Random.Range(-range, range);
            var p2 = new Vector2(x, z);
            if (Mathf.Abs(x - C.x) < 4.5f && z > jPortalPos.z - 6f && z < templeCenter.z - 10f) continue;
            if (Vector2.Distance(p2, new Vector2(jPortalPos.x, jPortalPos.z)) < 10f) continue;
            if (Vector2.Distance(p2, new Vector2(templeCenter.x, templeCenter.z)) < 22f) continue;
            if (Vector2.Distance(p2, pond2) < 15.5f) continue;
            if (Vector2.Distance(p2, lagoon2) < 34f) continue;
            return new Vector3(x, 0f, z);
        }
        return new Vector3(C.x - 28f, 0f, C.z - 28f);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  KUIL RIMBA BERTINGKAT (3 tingkat + tangga di tiap tingkat)
    // ─────────────────────────────────────────────────────────────────────
    static void BuildJungleTemple(Transform parent, Vector3 c, Material stone, Material dark, Material rune,
        Material vine, Material slavicMat)
    {
        var root = new GameObject("Jungle_Temple");
        root.transform.SetParent(parent);
        root.transform.position = c;
        var t = root.transform;

        float[] half = { 14f, 9.5f, 5f };
        const float tierH = 1.5f;
        const float run = 0.30f;
        int steps = HouseDimensions.StairSteps(tierH);
        float rise = tierH / steps;

        for (int i = 0; i < 3; i++)
            JungleBox(t, $"Tier_{i}", new Vector3(0f, tierH * (i + 1) * 0.5f, 0f),
                new Vector3(half[i] * 2f, tierH * (i + 1), half[i] * 2f), (i % 2 == 0) ? stone : dark);

        // Tangga di sisi selatan tiap tingkat (lebar 4.5 m)
        for (int i = 0; i < 3; i++)
        {
            float y0 = tierH * i;
            float startZ = -half[i] - steps * run;
            for (int k = 0; k < steps; k++)
            {
                float hgt = rise * (k + 1);
                JungleBox(t, $"Stair_{i}_{k}", new Vector3(0f, y0 + hgt * 0.5f, startZ + run * (k + 0.5f)),
                    new Vector3(4.5f, hgt, run), stone);
            }
        }

        // Kuil puncak: 4 pilar tinggi 4.5 m + atap
        float topY = tierH * 3f;
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                JungleCyl(t, "ShrinePillar", new Vector3(sx * 3.2f, topY + 2.25f, sz * 3.2f), 0.45f, 4.5f, stone, true);
                JungleBox(t, "PillarRune", new Vector3(sx * 3.2f, topY + 2.4f, sz * 3.2f - Mathf.Sign(sz) * 0.46f),
                    new Vector3(0.12f, 1.4f, 0.04f), rune, default, false);
            }
        JungleBox(t, "ShrineRoof", new Vector3(0f, topY + 4.75f, 0f), new Vector3(8.4f, 0.5f, 8.4f), dark);
        JungleBox(t, "Altar", new Vector3(0f, topY + 0.5f, 0f), new Vector3(2.2f, 1.0f, 2.2f), stone);
        JungleBox(t, "AltarRune", new Vector3(0f, topY + 1.02f, 0f), new Vector3(1.6f, 0.04f, 1.6f), rune, default, false);

        // Patung penjaga di 4 sudut tingkat bawah
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                JungleBox(t, "GuardianStatue", new Vector3(sx * 12.5f, tierH + 1.5f, sz * 12.5f), new Vector3(1.2f, 3f, 1.2f), dark);
                JungleBox(t, "GuardianEyes", new Vector3(sx * 12.5f, tierH + 2.4f, sz * 12.5f - 0.62f * Mathf.Sign(sz)),
                    new Vector3(0.7f, 0.12f, 0.04f), rune, default, false);
            }

        // Sulur di tepi atap
        for (int i = 0; i < 12; i++)
        {
            float len = Random.Range(2f, 4f);
            float ang = i / 12f * Mathf.PI * 2f;
            JungleCyl(t, "TempleVine", new Vector3(Mathf.Cos(ang) * 4.1f, topY + 4.5f - len * 0.5f, Mathf.Sin(ang) * 4.1f), 0.04f, len, vine);
        }

        // Cahaya kuil
        var lg = new GameObject("TempleLight");
        lg.transform.SetParent(t, false);
        lg.transform.localPosition = new Vector3(0f, topY + 3f, 0f);
        var l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.3f, 1f, 0.6f);
        l.intensity = 2.5f;
        l.range = 28f;
        l.shadows = LightShadows.None;
    }

    // Dinding batas tak terlihat di sekeliling jungle
    static void BuildJungleBoundary(Transform parent, Vector3 c, float half)
    {
        var rootGo = new GameObject("Jungle_Boundary");
        rootGo.transform.SetParent(parent);
        const float th = 4f, h = 40f;
        var defs = new (string n, Vector3 pos, Vector3 size)[]
        {
            ("N", c + new Vector3(0f, h * 0.5f,  half + th * 0.5f), new Vector3(half * 2f + th * 2f, h, th)),
            ("S", c + new Vector3(0f, h * 0.5f, -half - th * 0.5f), new Vector3(half * 2f + th * 2f, h, th)),
            ("E", c + new Vector3( half + th * 0.5f, h * 0.5f, 0f), new Vector3(th, h, half * 2f)),
            ("W", c + new Vector3(-half - th * 0.5f, h * 0.5f, 0f), new Vector3(th, h, half * 2f)),
        };
        foreach (var d in defs)
        {
            var go = new GameObject("Barrier_" + d.n);
            go.transform.SetParent(rootGo.transform);
            go.transform.position = d.pos;
            go.AddComponent<BoxCollider>().size = d.size;
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  HELPER: MATERIAL, TEKSTUR, PRIMITIF
    // ─────────────────────────────────────────────────────────────────────
    static void JungleEnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) JungleEnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    static Material JungleMat(string name, Color color, float smoothness = 0.1f, Color? emission = null, float metallic = 0f)
    {
        JungleEnsureFolder(JungleArtFolder + "/Materials");
        string path = $"{JungleArtFolder}/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture2D GetOrCreatePortalTexture()
    {
        JungleEnsureFolder(JungleArtFolder);
        string path = JungleArtFolder + "/T_PortalEnergy.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing) return existing;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float s1 = Mathf.Sin(Mathf.PI * 2f * (2f * u + 3f * v));
                float s2 = Mathf.Sin(Mathf.PI * 2f * (3f * u - 2f * v + 0.3f));
                float s3 = Mathf.Sin(Mathf.PI * 2f * (5f * v + u));
                float f = Mathf.Clamp01(0.5f + 0.30f * s1 + 0.25f * s2 + 0.15f * s3);
                Color col = Color.Lerp(new Color(0.02f, 0.30f, 0.18f), new Color(0.55f, 1f, 0.65f), f);
                col.a = Mathf.Lerp(0.45f, 0.95f, f);
                tex.SetPixel(x, y, col);
            }
        }
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp)
        {
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material GetOrCreatePortalEnergyMat(string name, Texture2D tex, Color tint, Vector2 tiling)
    {
        JungleEnsureFolder(JungleArtFolder + "/Materials");
        string path = $"{JungleArtFolder}/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", tiling); }
        mat.SetColor("_BaseColor", tint);

        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend"))   mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_Cull"))    mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetShaderPassEnabled("ShadowCaster", false);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject JungleBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat,
        Vector3 euler = default, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject JungleCyl(Transform parent, string name, Vector3 localPos, float radius, float height,
        Material mat, bool collider = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject JungleSphere(Transform parent, string name, Vector3 localPos, float radius, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * radius * 2f;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  SPAWNER POHON & SEMAK RIMBA (Model JungleTree & JungleBush)
    // ─────────────────────────────────────────────────────────────────────
    static void SpawnProceduralJungleTree(Transform parent, string name, Vector3 pos, float height, float baseRadius, int leaves, Color leafColor, int seed)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(Random.Range(-1.5f, 1.5f), Random.value * 360f, Random.Range(-1.5f, 1.5f));

        var t = go.AddComponent<JungleTree>();
        t.height = height;
        t.baseRadius = baseRadius;
        t.topRadius = baseRadius * 0.32f;
        t.buttressCount = Random.Range(4, 8);
        t.buttressFlare = Random.Range(1.1f, 1.7f);
        t.buttressHeight = height * 0.12f;
        t.canopyRadius = 10f * (height / 38f);
        t.leafClusters = leaves;
        t.canopyStart = 0.58f;
        t.clusterSize = new Vector2(4.5f, 8f) * (height / 38f);
        t.leafTint = leafColor;
        t.Build(seed);
        t.FixCanopyColor();

        if (go.GetComponent<JungleTreeSway>() == null)
            go.AddComponent<JungleTreeSway>();
    }

    static void SpawnProceduralJungleBush(Transform parent, string name, Vector3 pos, int seed)
    {
        Random.State old = Random.state;
        Random.InitState(seed);

        var parts = new List<CombineInstance>();
        Mesh lumpy = JungleTree.LumpySphere();
        if (lumpy == null) { Random.state = old; return; }

        int n = Random.Range(3, 6);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(0.3f, 0.9f), Random.Range(-1.1f, 1.1f));
            float s = Random.Range(1.0f, 1.9f);
            parts.Add(new CombineInstance
            {
                mesh = lumpy,
                transform = Matrix4x4.TRS(p, Quaternion.Euler(0, Random.value * 360f, 0), new Vector3(s, s * 0.6f, s))
            });
        }

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.AddComponent<MeshFilter>().sharedMesh = JungleTree.Combine(parts);
        var mr = go.AddComponent<MeshRenderer>();
        Color c = Color.Lerp(new Color(0.10f, 0.40f, 0.12f), new Color(0.25f, 0.55f, 0.18f), Random.value);
        mr.sharedMaterial = JungleTree.MakeMaterial(c, 0.1f);
        var bush = go.AddComponent<JungleBush>();
        bush.seed = seed;

        Random.state = old;
    }

    /// <summary>
    /// Membuat petak tanah organik (hijau lumut / coklat lembap) berlapis di atas tanah rimba.
    /// Ringan (hanya 25 vertices), berbayang lembut, dan tanpa z-fighting.
    /// </summary>
    static GameObject CreateGroundPatch(Transform parent, string name, Vector3 pos, float rx, float rz, Material mat, float yOffset = 0.025f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, yOffset, pos.z);

        const int segs = 24;
        var verts = new Vector3[segs + 1];
        var uvs   = new Vector2[segs + 1];
        var tris  = new int[segs * 3];

        verts[0] = Vector3.zero;
        uvs[0]   = new Vector2(0.5f, 0.5f);

        for (int i = 0; i < segs; i++)
        {
            float ang = i / (float)segs * Mathf.PI * 2f;
            float x = Mathf.Cos(ang) * rx;
            float z = Mathf.Sin(ang) * rz;
            verts[i + 1] = new Vector3(x, 0f, z);
            uvs[i + 1]   = new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f);

            int next = (i + 1) % segs;
            tris[i * 3]     = 0;
            tris[i * 3 + 1] = i + 1;
            tris[i * 3 + 2] = next + 1;
        }

        var m = new Mesh { name = name + "_Mesh" };
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();

        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;

        return go;
    }
}
#endif
