#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class SceneSetupTool
{
    private const string ExtraVillageForestRootName = "--- VILLAGE SURROUNDING FOREST ---";

    [InitializeOnLoadMethod]
    private static void AutoPopulateVillageForestOnLoad()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            if (!scene.name.Contains("SampleScene")) return;

            if (GameObject.Find(ExtraVillageForestRootName) == null)
            {
                PopulateDenseVillageForest(saveScene: true);
            }
        };
    }

    [MenuItem("Eldara/Dunia/Perbanyak Pohon Sekitar Desa", priority = 16)]
    public static void PopulateDenseVillageForestMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (!scene.name.Contains("SampleScene"))
        {
            EditorUtility.DisplayDialog("Buka SampleScene", "Silakan buka SampleScene (Desa Eldara) terlebih dahulu.", "OK");
            return;
        }

        PopulateDenseVillageForest(saveScene: true);
    }

    /// <summary>
    /// Memperbanyak pepohonan rimbun secara alami di sekeliling & pinggiran Desa Eldara
    /// (mulai lingkar tepi desa R = 24m hingga sabuk hutan R = 158m) dengan deteksi otomatis
    /// seluruh jalan, bangunan, pekarangan, sungai, jembatan, dan portal agar 100% bebas tabrakan.
    /// </summary>
    public static void PopulateDenseVillageForest(bool saveScene = false)
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;

        var oldRoot = GameObject.Find(ExtraVillageForestRootName);
        while (oldRoot != null)
        {
            Object.DestroyImmediate(oldRoot);
            oldRoot = GameObject.Find(ExtraVillageForestRootName);
        }

        // Kumpulkan posisi pohon yang sudah ada serta area terlarang (jalan, sungai, rumah, portal, rute NPC) BEFORE membuat root baru
        CollectVillageExclusionData(out List<Vector2> treePositions, out List<Rect> forbiddenRects, out List<(Vector2 a, Vector2 b)> npcRoutes);

        var forestRoot = new GameObject(ExtraVillageForestRootName);

        var barkMat       = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: false);
        var birchBarkMat  = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: true);
        var summerLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("SUMMER");
        var springLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("SPRING");
        var autumnLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("AUTUMN");
        var slavicMat     = AssetMaterialSetup.SetupSlavicMaterial();

        string[] bushModels =
        {
            "EA03_Nature_Bush_03b",
            "EA03_Nature_Bush_01c",
            "EA03_Nature_Bush_01b"
        };

        string[] rockModels =
        {
            "EA03_Environment_Rock_CatHead_01a",
            "EA03_Environment_Rock_Head_01a",
            "EA03_Environment_Rock_Head_01b"
        };

        var prevRandom = Random.state;
        Random.InitState(20261124);

        Physics.SyncTransforms();

        int addedNearVillage = 0;
        int addedForestBelt  = 0;

        // ─────────────────────────────────────────────────────────────────────
        // LAPIS 1: LINGKAR PINGGIRAN & SUDUT DESA (24m s.d. 74m dari pusat alun-alun)
        // Mengisi lahan rumput kosong di sekeliling rumah warga, belakang Balai Desa,
        // tepi luar sungai, area timur pandai besi, dan padang selatan desa.
        // ─────────────────────────────────────────────────────────────────────
        const float nearCell = 6.2f;
        const float nearLim  = 74f;
        for (float gx = -nearLim; gx <= nearLim; gx += nearCell)
        {
            for (float gz = -nearLim; gz <= nearLim; gz += nearCell)
            {
                float x = gx + Random.Range(-2.1f, 2.1f);
                float z = gz + Random.Range(-2.1f, 2.1f);

                float distCenter = Mathf.Sqrt(x * x + z * z);
                if (distCenter < 23.5f) continue;

                float boxEdge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                if (boxEdge > nearLim) continue;

                // Buat pengelompokan alami (groves) agar ada celah taman terbuka & rumpun teduh
                float groveNoise = Mathf.PerlinNoise(130f + x * 0.055f, 210f + z * 0.055f);
                float targetChance = Mathf.Lerp(0.48f, 0.85f, Mathf.InverseLerp(26f, 65f, distCenter));
                if (groveNoise < 0.28f || Random.value > targetChance) continue;

                if (!IsSafeTreeSpot(x, z, minTreeDist: 5.4f, treePositions, forbiddenRects, npcRoutes))
                    continue;
                if (Eldara.SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(x, z, 4f) ||
                    Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 1f))
                    continue;

                Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float surfY, out Vector3 surfN);
                if (surfN.y < 0.62f) continue;

                Vector3 pos = new Vector3(x, surfY, z);
                float scale = Random.Range(1.08f, 1.48f);
                SpawnVariedVillageTree(pos, scale, forestRoot.transform,
                    barkMat, birchBarkMat, summerLeafMat, springLeafMat, autumnLeafMat,
                    slavicMat, bushModels, rockModels, isInnerBelt: true);

                treePositions.Add(new Vector2(x, z));
                addedNearVillage++;
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // LAPIS 2: SABUK HUTAN RIMBUN MENGELILINGI DESA (58m s.d. 156m)
        // Mempertebal hutan di sekeliling desa agar siluet pepohonan tampak lebat & berlapis.
        // ─────────────────────────────────────────────────────────────────────
        const float beltCell = 6.4f;
        const float beltLim  = 156f;
        for (float gx = -beltLim; gx <= beltLim; gx += beltCell)
        {
            for (float gz = -beltLim; gz <= beltLim; gz += beltCell)
            {
                float x = gx + Random.Range(-2.3f, 2.3f);
                float z = gz + Random.Range(-2.3f, 2.3f);

                float boxEdge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                if (boxEdge < 58f || boxEdge > beltLim) continue;

                float macro = Mathf.PerlinNoise(410f + x * 0.022f, 520f + z * 0.022f);
                float micro = Mathf.PerlinNoise(710f + x * 0.085f, 830f + z * 0.085f);
                float density = macro * 0.72f + micro * 0.28f;

                // Sisakan sedikit bukaan alami (clearing) kecil di tengah hutan, selebihnya lebat
                if (density < 0.30f) continue;
                if (Random.value > Mathf.Lerp(0.62f, 0.94f, density)) continue;

                if (!IsSafeTreeSpot(x, z, minTreeDist: 4.9f, treePositions, forbiddenRects, npcRoutes))
                    continue;
                if (Eldara.SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(x, z, 4f) ||
                    Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 1f))
                    continue;

                Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float surfY, out Vector3 surfN);
                if (surfN.y < 0.62f) continue;

                Vector3 pos = new Vector3(x, surfY, z);
                float scale = Mathf.Lerp(1.05f, 1.68f, density) * Random.Range(0.92f, 1.12f);
                SpawnVariedVillageTree(pos, scale, forestRoot.transform,
                    barkMat, birchBarkMat, summerLeafMat, springLeafMat, autumnLeafMat,
                    slavicMat, bushModels, rockModels, isInnerBelt: false);

                treePositions.Add(new Vector2(x, z));
                addedForestBelt++;
            }
        }

        Random.state = prevRandom;

        EditorSceneManager.MarkSceneDirty(scene);
        if (saveScene)
        {
            EditorSceneManager.SaveScene(scene);
        }

        SceneView.RepaintAll();
        int totalAdded = addedNearVillage + addedForestBelt;
        Debug.Log($"<color=#00FF88>✓ Pepohonan sekitar desa berhasil diperbanyak: +{totalAdded} pohon baru ({addedNearVillage} pinggiran desa + {addedForestBelt} sabuk hutan keliling)!</color>");
    }

    private static void SpawnVariedVillageTree(
        Vector3 pos, float scale, Transform parent,
        Material barkMat, Material birchBarkMat,
        Material summerLeafMat, Material springLeafMat, Material autumnLeafMat,
        Material slavicMat, string[] bushModels, string[] rockModels,
        bool isInnerBelt)
    {
        float selector = Mathf.PerlinNoise(950f + pos.x * 0.019f, 640f + pos.z * 0.019f) * 0.65f + Random.value * 0.35f;

        if (isInnerBelt)
        {
            // Pinggiran desa: dominan Oak hijau teduh, Birch segar, sedikit aksen Autumn keemasan & Pine
            if (selector < 0.44f)      RealisticTreeBuilder.BuildOakTree(pos, scale, parent, barkMat, summerLeafMat);
            else if (selector < 0.68f) RealisticTreeBuilder.BuildBirchTree(pos, scale, parent, birchBarkMat, springLeafMat);
            else if (selector < 0.85f) RealisticTreeBuilder.BuildAutumnOakTree(pos, scale, parent, barkMat, autumnLeafMat);
            else                       RealisticTreeBuilder.BuildPineTree(pos, scale, parent, barkMat, summerLeafMat);
        }
        else
        {
            // Sabuk hutan luar: perpaduan lebat Pine tinggi, Oak rimbun, Birch, dan Autumn Oak
            if (selector < 0.36f)      RealisticTreeBuilder.BuildOakTree(pos, scale, parent, barkMat, summerLeafMat);
            else if (selector < 0.66f) RealisticTreeBuilder.BuildPineTree(pos, scale, parent, barkMat, summerLeafMat);
            else if (selector < 0.84f) RealisticTreeBuilder.BuildBirchTree(pos, scale, parent, birchBarkMat, springLeafMat);
            else                       RealisticTreeBuilder.BuildAutumnOakTree(pos, scale, parent, barkMat, autumnLeafMat);
        }

        // Tambahkan semak botani realistis di sekitar kaki pohon (minimum 1.9m dari batang agar 100% bebas tembus)
        if (Random.value < 0.38f)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(1.90f, 3.05f);
            Vector3 bPos = pos + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
            if (!RealisticGrassBuilder.IsPositionOnStoneOrRoad(bPos))
            {
                var style = selector >= 0.84f
                    ? RealisticBushBuilder.ShrubStyle.AutumnShrub
                    : (selector >= 0.36f && selector < 0.66f ? RealisticBushBuilder.ShrubStyle.AlpineFern : RealisticBushBuilder.ShrubStyle.ForestBush);
                RealisticBushBuilder.BuildForestShrub(bPos, Random.Range(0.78f, 1.15f), parent, style, barkMat);
            }
        }

        if (!isInnerBelt && Random.value < 0.08f && rockModels != null && rockModels.Length > 0 &&
            !Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(pos.x, pos.z))
        {
            PlaceForestRock(parent, pos, rockModels, slavicMat);
        }
    }

    private static bool IsSafeTreeSpot(
        float x, float z, float minTreeDist,
        List<Vector2> treePositions, List<Rect> forbiddenRects,
        List<(Vector2 a, Vector2 b)> npcRoutes)
    {
        var p = new Vector2(x, z);

        // 1. Alun-alun pusat & dua area Portal Desa
        if (p.sqrMagnitude < 16f * 16f) return false;
        if ((p - new Vector2(-9.5f, 26.5f)).sqrMagnitude < 8.8f * 8.8f) return false;
        if ((p - new Vector2(10.5f, 26.0f)).sqrMagnitude < 8.8f * 8.8f) return false;

        // 2. Danau Desa Eldara (-62, 0) & garis pantainya agar bebas pohon & dahan menjuntai ke dermaga
        if (Eldara.SmoothMinecraftWorldGenerator.SampleVillageLakeNormDist(x, z) <= 1.22f) return false;

        // 3. Koridor jalan raya utama & segmen jalan belok serta titik khusus (SpawnUtama, menara, sungai barat)
        if (DistanceToRoads(x, z) < 6.2f) return false;
        if (IsReservedSpot(x, z)) return false;

        // 3b. Jalur patroli warga desa (NpcMover waypoints) agar NPC tidak menabrak pohon
        for (int i = 0; i < npcRoutes.Count; i++)
        {
            if (DistanceToSegment(p, npcRoutes[i].a, npcRoutes[i].b) < 3.0f) return false;
        }

        // 4. Cek seluruh kotak batas (Rect) bangunan, jalan setapak, halaman rumah, ladang, jembatan, dll.
        for (int i = 0; i < forbiddenRects.Count; i++)
        {
            if (forbiddenRects[i].Contains(p)) return false;
        }

        // 5. Jaga jarak minimum antar batang pohon (pohon lama maupun pohon baru)
        float minSq = minTreeDist * minTreeDist;
        for (int i = 0; i < treePositions.Count; i++)
        {
            if ((treePositions[i] - p).sqrMagnitude < minSq) return false;
        }

        // 6. Cek fisik OverlapBox di ketinggian batang/kanopi rendah agar 100% bebas tabrakan dengan collider apa pun
        var hits = Physics.OverlapBox(
            new Vector3(x, 2.2f, z),
            new Vector3(2.1f, 1.8f, 2.1f),
            Quaternion.identity,
            ~0,
            QueryTriggerInteraction.Ignore
        );
        for (int i = 0; i < hits.Length; i++)
        {
            string hn = hits[i].name;
            if (hn == "Ground" || hn.StartsWith("Underground")) continue;
            return false;
        }

        return true;
    }

    private static void CollectVillageExclusionData(
        out List<Vector2> existingTrees,
        out List<Rect> forbiddenRects,
        out List<(Vector2 a, Vector2 b)> npcRoutes)
    {
        existingTrees = new List<Vector2>(512);
        forbiddenRects = new List<Rect>(512);
        npcRoutes = new List<(Vector2 a, Vector2 b)>(64);

        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == null || !root.activeInHierarchy) continue;
            string rn = root.name;

            if (rn == "Ground" || rn == ExtraVillageForestRootName || rn.Contains("UNDERGROUND") ||
                rn == "--- GRASS FIELDS ---" || rn == "Managers" || rn == "HUD")
                continue;

            // Kumpulkan rute jalan patroli NPC
            foreach (var mover in root.GetComponentsInChildren<NpcMover>(true))
            {
                if (mover == null || mover.waypoints == null || mover.waypoints.Count < 2) continue;
                for (int w = 0; w < mover.waypoints.Count; w++)
                {
                    Vector3 p0 = mover.waypoints[w];
                    Vector3 p1 = mover.waypoints[(w + 1) % mover.waypoints.Count];
                    npcRoutes.Add((new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z)));
                }
            }

            // Catat posisi semua pohon eksisting agar tidak bertumpuk
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null) continue;
                string tn = tr.name;
                if (tn.StartsWith("Realistic_") || tn.Contains("Tree") && tr.parent == root.transform)
                {
                    existingTrees.Add(new Vector2(tr.position.x, tr.position.z));
                }
            }

            // Jangan jadikan pohon/semak di WILDERNESS sebagai forbiddenRect kotak besar (cukup lewat jarak batang di atas)
            if (rn == "--- WILDERNESS ---") continue;

            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                if (rend == null || rend is ParticleSystemRenderer) continue;
                string on = rend.gameObject.name;
                if (on.Contains("Grass") || on.Contains("Flower") || on.Contains("Cloud")) continue;

                Bounds b = rend.bounds;
                // Abaikan bidang tanah zona raksasa (> 120m) agar tidak memblokir satu kuadran penuh
                if (b.size.x > 110f && b.size.z > 110f) continue;
                // Fokus di area sekitar desa (±180m)
                if (Mathf.Abs(b.center.x) > 185f || Mathf.Abs(b.center.z) > 185f) continue;

                bool isRoadOrWater =
                    on.Contains("Road") || on.Contains("Avenue") || on.Contains("Path") ||
                    on.Contains("Apron") || on.Contains("Junction") || on.Contains("Ring") ||
                    on.Contains("Curb") || on.Contains("Bridge") || on.Contains("River") ||
                    on.Contains("Pond") || on.Contains("Water");

                float pad = isRoadOrWater ? 3.4f : 5.2f;
                var rect = new Rect(
                    b.min.x - pad,
                    b.min.z - pad,
                    b.size.x + pad * 2f,
                    b.size.z + pad * 2f
                );
                forbiddenRects.Add(rect);
            }
        }
    }
}
#endif
