using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pemunculan otomatis sumber daya tambang &amp; galian di Bioma Padang Pasir (Desert):
/// - Batu Gurun (Desert_Stone_Boulder) -> Batu + Batu Bara (respawn 95 detik).
/// - Urat Bijih Tembaga Gurun (Desert_CopperOre_Vein) -> 2–4 Bijih Tembaga + Batu (respawn 110 detik).
/// - Urat Bijih Besi Gurun (Desert_IronOre_Vein) -> 2–4 Bijih Besi + Batu (respawn 120 detik).
/// - Gundukan Pasir Gurun (Desert_Sand_Mound) -> 2–5 Pasir Gurun (respawn 75 detik).
/// Seluruh node terintegrasi langsung dengan HarvestableWorldSystem (tahan Klik Kiri).
/// </summary>
public class DesertResourceNodeSpawner : MonoBehaviour
{
    public const string RootName = "--- DESERT RESOURCE NODES ---";
    private static DesertResourceNodeSpawner instance;

    private Material matDesertRock;
    private Material matDesertRockDark;
    private Material matForestRock;
    private Material matForestRockDark;
    private Material matPaleRock;
    private Material matPaleRockDark;
    private Material matGoblinRock;
    private Material matGoblinRockDark;
    private Material matCopperOre;
    private Material matCopperPatina;
    private Material matIronOre;
    private Material matCoalOre;
    private Material matGoldOre;
    private Material matEmeraldOre;
    private Material matDiamondOre;
    private Material matLapisOre;
    private Material matSandMound;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureNodesInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureNodesInActiveScene();
    }

    private static void EnsureNodesInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var rootGo = new GameObject(RootName);
        instance = rootGo.AddComponent<DesertResourceNodeSpawner>();
        instance.SpawnAllDesertNodes();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void SpawnAllDesertNodes()
    {
        CreateMaterials();

        var rng = new System.Random(260413);
        var usedSpots = new List<Vector2>(1400);
        Transform templeTr = GameObject.Find("Desert_Temple_HD")?.transform;

        // 1. Bioma Desert: Batu, Copper Ore, Iron Ore, Gold Ore, & Gundukan Pasir (diperbanyak ~2.5x!)
        int dStone  = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert, 110f, 760f, -740f, -120f, 80, 0);
        int dCopper = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert, 110f, 760f, -740f, -120f, 72, 1);
        int dIron   = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert, 110f, 760f, -740f, -120f, 68, 2);
        int dGold   = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert, 110f, 760f, -740f, -120f, 38, 5);
        int dSand   = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert, 110f, 760f, -740f, -120f, 65, 3);

        // 2. Semua Bioma Daratan Lain (kecuali Ocean): Batu, Copper Ore, Iron Ore, & Gold Ore (TANPA Pasir!)
        int totalStone = dStone, totalCopper = dCopper, totalIron = dIron, totalGold = dGold;

        // Jungle (Timur Laut)
        totalStone  += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle, -120f, 760f, -80f, 760f, 65, 0);
        totalCopper += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle, -120f, 760f, -80f, 760f, 62, 1);
        totalIron   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle, -120f, 760f, -80f, 760f, 58, 2);
        totalGold   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle, -120f, 760f, -80f, 760f, 36, 5);

        // Cherry Grove (Utara & Barat Laut)
        totalStone  += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove, -720f, 80f, 80f, 760f, 60, 0);
        totalCopper += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove, -720f, 80f, 80f, 760f, 56, 1);
        totalIron   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove, -720f, 80f, 80f, 760f, 52, 2);
        totalGold   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove, -720f, 80f, 80f, 760f, 32, 5);

        // Pale Garden (Barat Daya & Selatan Tengah)
        totalStone  += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden, -700f, 60f, -460f, -80f, 56, 0);
        totalCopper += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden, -700f, 60f, -460f, -80f, 52, 1);
        totalIron   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden, -700f, 60f, -460f, -80f, 50, 2);
        totalGold   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden, -700f, 60f, -460f, -80f, 32, 5);

        // Goblin Biome (Selatan Jauh & Barat Daya Jauh): Batu, Copper, Iron, Gold, Emerald, Diamond, & Lapis Lazuli Ore!
        totalStone  += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome, -700f, 20f, -780f, -475f, 48, 0);
        totalCopper += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome, -700f, 20f, -780f, -475f, 46, 1);
        totalIron   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome, -700f, 20f, -780f, -475f, 46, 2);
        totalGold   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome, -700f, 20f, -780f, -475f, 32, 5);
        int goblinEmerald = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome, -700f, 20f, -780f, -475f, 45, 6);
        int goblinDiamond = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome, -700f, 20f, -780f, -475f, 36, 7);
        int goblinLapis   = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome, -700f, 20f, -780f, -475f, 42, 8);

        // Plains (Pinggiran luar Desa Eldara, bebas dari inti desa): Batu, Copper, Iron, Coal, & Gold Ore!
        totalStone  += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Plains, -170f, 170f, -145f, 145f, 26, 0);
        totalCopper += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Plains, -170f, 170f, -145f, 145f, 26, 1);
        totalIron   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Plains, -170f, 170f, -145f, 145f, 22, 2);
        totalGold   += SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Plains, -170f, 170f, -145f, 145f, 16, 5);
        int plainsCoal = SpawnInBiome(rng, usedSpots, templeTr, Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Plains, -170f, 170f, -145f, 145f, 42, 4);

        Debug.Log($"<color=#FFD260>[WorldResources] Terpasang di seluruh bioma daratan: {totalStone} Batu, {totalCopper} Copper, {totalIron} Iron, {totalGold} Gold, {goblinEmerald} Emerald, {goblinDiamond} Diamond, {goblinLapis} Lapis Lazuli (Goblin), {plainsCoal} Coal (Plains), & {dSand} Pasir (Gurun)!</color>");
    }

    private int SpawnInBiome(System.Random rng, List<Vector2> usedSpots, Transform templeTr,
        Eldara.SmoothMinecraftWorldGenerator.BiomeKind targetBiome,
        float minX, float maxX, float minZ, float maxZ, int targetCount, int kind)
    {
        int spawned = 0;
        int maxAttempts = targetCount * 26;

        for (int a = 0; a < maxAttempts && spawned < targetCount; a++)
        {
            float wx = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
            float wz = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());

            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != targetBiome)
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(wx, wz))
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 10f))
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 10f))
                continue;
            if (templeTr != null && Vector2.Distance(new Vector2(wx, wz), new Vector2(templeTr.position.x, templeTr.position.z)) < 34f)
                continue;
            // Hindari pusat desa-desa bioma
            if (Vector2.Distance(new Vector2(wx, wz), new Vector2( 355f, -242f)) < 24f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), new Vector2( 348f,  290f)) < 24f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), new Vector2(-355f,  442f)) < 24f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), new Vector2(-240f, -298f)) < 24f) continue;

            bool tooClose = false;
            float minGap = kind == 3 ? 9.0f : 8.5f;
            float minGapSqr = minGap * minGap;
            for (int u = 0; u < usedSpots.Count; u++)
            {
                Vector2 d = usedSpots[u] - new Vector2(wx, wz);
                if (d.sqrMagnitude < minGapSqr) { tooClose = true; break; }
            }
            if (tooClose) continue;

            Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(wx, wz, out float wy, out Vector3 normal);
            if (wy < 1.2f || normal.y < 0.65f) continue;

            usedSpots.Add(new Vector2(wx, wz));
            Vector3 pos = new Vector3(wx, wy, wz);
            float yaw = (float)rng.NextDouble() * 360f;
            GetBiomeRockMats(targetBiome, out Material rockMain, out Material rockDark);
            string biomeTag = targetBiome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert ? "Desert" : targetBiome.ToString();

            switch (kind)
            {
                case 0: BuildStoneBoulder(pos, yaw, spawned, biomeTag, rockMain, rockDark, rng); break;
                case 1: BuildOreVein(pos, yaw, spawned, biomeTag, oreType: 0, rockMain, rockDark, rng); break;
                case 2: BuildOreVein(pos, yaw, spawned, biomeTag, oreType: 1, rockMain, rockDark, rng); break;
                case 3: BuildSandMound(pos, yaw, spawned, rng); break;
                case 4: BuildOreVein(pos, yaw, spawned, biomeTag, oreType: 2, rockMain, rockDark, rng); break;
                case 5: BuildOreVein(pos, yaw, spawned, biomeTag, oreType: 3, rockMain, rockDark, rng); break;
                case 6: BuildOreVein(pos, yaw, spawned, biomeTag, oreType: 4, rockMain, rockDark, rng); break;
                case 7: BuildOreVein(pos, yaw, spawned, biomeTag, oreType: 5, rockMain, rockDark, rng); break;
                case 8: BuildOreVein(pos, yaw, spawned, biomeTag, oreType: 6, rockMain, rockDark, rng); break;
            }
            spawned++;
        }
        return spawned;
    }

    private void GetBiomeRockMats(Eldara.SmoothMinecraftWorldGenerator.BiomeKind biome, out Material mainMat, out Material darkMat)
    {
        switch (biome)
        {
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert:
                mainMat = matDesertRock; darkMat = matDesertRockDark; break;
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden:
                mainMat = matPaleRock; darkMat = matPaleRockDark; break;
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome:
                mainMat = matGoblinRock; darkMat = matGoblinRockDark; break;
            default:
                mainMat = matForestRock; darkMat = matForestRockDark; break;
        }
    }

    private void BuildStoneBoulder(Vector3 pos, float yaw, int idx, string biomeTag, Material rockMain, Material rockDark, System.Random rng)
    {
        var root = new GameObject($"{biomeTag}_Stone_Boulder_{idx:D2}");
        root.transform.SetParent(transform, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        float s = 0.85f + (float)rng.NextDouble() * 0.45f;
        MakeSub(root.transform, "Rock_Main", PrimitiveType.Sphere, new Vector3(0f, 0.55f * s, 0f), new Vector3(2.1f * s, 1.35f * s, 1.85f * s), Quaternion.Euler(6f, 12f, -5f), rockMain);
        MakeSub(root.transform, "Rock_SideA", PrimitiveType.Sphere, new Vector3(0.85f * s, 0.35f * s, 0.45f * s), new Vector3(1.25f * s, 0.92f * s, 1.15f * s), Quaternion.identity, rockDark);
        MakeSub(root.transform, "Rock_SideB", PrimitiveType.Sphere, new Vector3(-0.78f * s, 0.32f * s, -0.35f * s), new Vector3(1.1f * s, 0.80f * s, 1.2f * s), Quaternion.identity, rockDark);

        var col = root.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, 0.55f * s, 0f);
        col.radius = 1.25f * s;
    }

    private void BuildOreVein(Vector3 pos, float yaw, int idx, string biomeTag, int oreType, Material rockMain, Material rockDark, System.Random rng)
    {
        string prefix = oreType switch
        {
            0 => $"{biomeTag}_CopperOre_Vein_",
            1 => $"{biomeTag}_IronOre_Vein_",
            2 => $"{biomeTag}_CoalOre_Vein_",
            3 => $"{biomeTag}_GoldOre_Vein_",
            4 => $"{biomeTag}_EmeraldOre_Vein_",
            5 => $"{biomeTag}_DiamondOre_Vein_",
            _ => $"{biomeTag}_LapisOre_Vein_"
        };
        var root = new GameObject($"{prefix}{idx:D2}");
        root.transform.SetParent(transform, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        float s = 1.05f + (float)rng.NextDouble() * 0.42f;
        MakeSub(root.transform, "Vein_HostRock", PrimitiveType.Sphere, new Vector3(0f, 0.62f * s, 0f), new Vector3(2.15f * s, 1.48f * s, 1.95f * s), Quaternion.Euler(4f, 0f, -6f), rockDark);
        MakeSub(root.transform, "Vein_SideRock", PrimitiveType.Sphere, new Vector3(-0.82f * s, 0.38f * s, 0.42f * s), new Vector3(1.25f * s, 0.95f * s, 1.15f * s), Quaternion.identity, rockMain);

        // Bongkahan bijih menonjol di permukaan batu agar langsung dikenali pemain
        Material oreMat = oreType switch
        {
            0 => matCopperOre,
            1 => matIronOre,
            2 => matCoalOre,
            3 => matGoldOre,
            4 => matEmeraldOre,
            5 => matDiamondOre,
            _ => matLapisOre
        };
        Vector3[] nuggetOffsets =
        {
            new Vector3( 0.62f, 0.92f,  0.42f),
            new Vector3(-0.55f, 0.96f,  0.38f),
            new Vector3( 0.15f, 1.22f, -0.25f),
            new Vector3( 0.78f, 0.64f, -0.45f),
            new Vector3(-0.72f, 0.66f, -0.32f),
            new Vector3( 0.05f, 0.78f,  0.78f)
        };
        for (int n = 0; n < nuggetOffsets.Length; n++)
        {
            Material m = (oreType == 0 && n % 3 == 0) ? matCopperPatina : oreMat;
            float ns = (0.34f + (n % 2) * 0.10f) * s;
            MakeSub(root.transform, "Ore_Nugget_" + n, PrimitiveType.Cube,
                nuggetOffsets[n] * s, new Vector3(ns, ns * 0.85f, ns * 1.1f),
                Quaternion.Euler(n * 27f, n * 41f, n * 19f), m);
        }

        var col = root.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, 0.62f * s, 0f);
        col.radius = 1.32f * s;
    }

    private void BuildSandMound(Vector3 pos, float yaw, int idx, System.Random rng)
    {
        var root = new GameObject($"Desert_Sand_Mound_{idx:D2}");
        root.transform.SetParent(transform, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        float s = 0.85f + (float)rng.NextDouble() * 0.45f;
        MakeSub(root.transform, "Sand_Heap_Main", PrimitiveType.Sphere, new Vector3(0f, 0.22f * s, 0f), new Vector3(2.45f * s, 0.72f * s, 2.25f * s), Quaternion.identity, matSandMound);
        MakeSub(root.transform, "Sand_Heap_Drift", PrimitiveType.Sphere, new Vector3(0.75f * s, 0.14f * s, 0.35f * s), new Vector3(1.55f * s, 0.48f * s, 1.45f * s), Quaternion.identity, matSandMound);

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.28f * s, 0f);
        col.size = new Vector3(2.4f * s, 0.68f * s, 2.2f * s);
    }

    private static void MakeSub(Transform parent, string name, PrimitiveType type,
        Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localRotation = lr;
        go.transform.localScale = ls;
        var mr = go.GetComponent<Renderer>();
        if (mr != null) mr.sharedMaterial = mat;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    private void CreateMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        matDesertRock     = MakeMat(lit, "M_DesertNode_Rock",         new Color(0.68f, 0.58f, 0.44f), 0.14f, 0.00f);
        matDesertRockDark = MakeMat(lit, "M_DesertNode_RockDark",     new Color(0.46f, 0.41f, 0.35f), 0.16f, 0.00f);
        matForestRock     = MakeMat(lit, "M_ForestNode_Rock",         new Color(0.50f, 0.52f, 0.49f), 0.14f, 0.00f);
        matForestRockDark = MakeMat(lit, "M_ForestNode_RockDark",     new Color(0.34f, 0.36f, 0.34f), 0.16f, 0.00f);
        matPaleRock       = MakeMat(lit, "M_PaleNode_Rock",           new Color(0.58f, 0.60f, 0.62f), 0.16f, 0.00f);
        matPaleRockDark   = MakeMat(lit, "M_PaleNode_RockDark",       new Color(0.38f, 0.40f, 0.44f), 0.18f, 0.00f);
        matGoblinRock     = MakeMat(lit, "M_GoblinNode_Rock",         new Color(0.28f, 0.34f, 0.28f), 0.14f, 0.00f);
        matGoblinRockDark = MakeMat(lit, "M_GoblinNode_RockDark",     new Color(0.18f, 0.22f, 0.19f), 0.16f, 0.00f);
        matCopperOre      = MakeMat(lit, "M_DesertNode_CopperOre",    new Color(0.86f, 0.44f, 0.20f), 0.68f, 0.82f);
        matCopperPatina   = MakeMat(lit, "M_DesertNode_CopperPatina", new Color(0.28f, 0.72f, 0.58f), 0.45f, 0.45f);
        matIronOre        = MakeMat(lit, "M_DesertNode_IronOre",      new Color(0.82f, 0.74f, 0.66f), 0.62f, 0.78f);
        matCoalOre        = MakeMat(lit, "M_PlainsNode_CoalOre",      new Color(0.09f, 0.10f, 0.11f), 0.44f, 0.25f);
        matGoldOre        = MakeMat(lit, "M_WorldNode_GoldOre",       new Color(0.98f, 0.78f, 0.16f), 0.86f, 0.92f);
        matEmeraldOre     = MakeMat(lit, "M_WorldNode_EmeraldOre",    new Color(0.14f, 0.90f, 0.42f), 0.92f, 0.25f);
        matEmeraldOre.EnableKeyword("_EMISSION");
        if (matEmeraldOre.HasProperty("_EmissionColor")) matEmeraldOre.SetColor("_EmissionColor", new Color(0.10f, 0.75f, 0.32f) * 0.55f);
        matDiamondOre     = MakeMat(lit, "M_WorldNode_DiamondOre",    new Color(0.30f, 0.92f, 1.00f), 0.95f, 0.30f);
        matDiamondOre.EnableKeyword("_EMISSION");
        if (matDiamondOre.HasProperty("_EmissionColor")) matDiamondOre.SetColor("_EmissionColor", new Color(0.22f, 0.85f, 1.00f) * 0.65f);
        matLapisOre       = MakeMat(lit, "M_WorldNode_LapisOre",      new Color(0.16f, 0.38f, 0.96f), 0.85f, 0.22f);
        matLapisOre.EnableKeyword("_EMISSION");
        if (matLapisOre.HasProperty("_EmissionColor")) matLapisOre.SetColor("_EmissionColor", new Color(0.12f, 0.32f, 0.90f) * 0.45f);
        matSandMound      = MakeMat(lit, "M_DesertNode_SandMound",    new Color(0.95f, 0.83f, 0.55f), 0.10f, 0.00f);
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        return m;
    }
}
