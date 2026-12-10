using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pemuncul kawanan hewan ternak organik (Sapi, Domba, Babi, Ayam) di seluruh dunia Eldara:
/// - Muncul di Desa Eldara, perbukitan luar desa, Hutan Birch, Pegunungan Taiga/Salju,
///   Savanna/Gurun, Dataran Badlands/Mesa, Hutan Rimba (Jungle), dan Hutan Peri.
/// - DILARANG keras muncul di Bioma Rawa (SwampWetland / Kemah Rawa / SwampBiome) maupun Lautan (OceanWorld / Kuil Laut / Danau / Sungai).
/// - Dilengkapi director dinamis (EldaraLivestockWorldDirector) saat pemain menjelajah bioma jauh.
/// </summary>
public static class EldaraLivestockSpawner
{
    public const string RootObjectName = "--- LIVESTOCK PASTURES ---";
    private const string OuterBiomesGroupName = "OuterBiomes_WildHerds";

    private struct HerdSpec
    {
        public string areaName;
        public LivestockSpecies species;
        public Vector3 center;
        public float spreadRadius;
        public int count;
        public int[] variants;
    }

    // 1. Kawanan di Desa & Pinggiran Desa Eldara (Plains — 100% aman di utara perbatasan Rawa!)
    private static readonly HerdSpec[] VillageHerds =
    {
        // Kawanan Padang Selatan dekat jalur awal menuju gerbang Desa Eldara (di atas batas Rawa!)
        new HerdSpec { areaName = "PadangAwal_Sapi",       species = LivestockSpecies.Cow,     center = new Vector3(-22f, 0f,  -88f), spreadRadius = 7.0f, count = 3, variants = new[] { 0, 1, 2 } },
        new HerdSpec { areaName = "PadangAwal_Domba",      species = LivestockSpecies.Sheep,   center = new Vector3( 22f, 0f,  -86f), spreadRadius = 7.0f, count = 3, variants = new[] { 0, 1, 2 } },
        new HerdSpec { areaName = "PadangAwal_Babi",       species = LivestockSpecies.Pig,     center = new Vector3(-34f, 0f,  -76f), spreadRadius = 6.5f, count = 3, variants = new[] { 0, 1, 2 } },
        new HerdSpec { areaName = "PadangAwal_Ayam",       species = LivestockSpecies.Chicken, center = new Vector3( 26f, 0f,  -74f), spreadRadius = 5.5f, count = 3, variants = new[] { 0, 1, 2 } },

        // Sapi sekitar pertanian, lumbung & padang timur
        new HerdSpec { areaName = "PadangSapi_Pertanian",  species = LivestockSpecies.Cow,     center = new Vector3(-38f, 0f,   38f), spreadRadius = 8.5f, count = 3, variants = new[] { 0, 1, 2 } },
        new HerdSpec { areaName = "PadangSapi_Lumbung",    species = LivestockSpecies.Cow,     center = new Vector3(-94f, 0f,   26f), spreadRadius = 7.5f, count = 3, variants = new[] { 1, 0, 2 } },
        new HerdSpec { areaName = "PadangSapi_Timur",      species = LivestockSpecies.Cow,     center = new Vector3( 54f, 0f,  -34f), spreadRadius = 8.0f, count = 3, variants = new[] { 0, 2, 1 } },

        // Domba sekitar desa
        new HerdSpec { areaName = "PadangDomba_UtaraBarat", species = LivestockSpecies.Sheep,  center = new Vector3(-20f, 0f,   46f), spreadRadius = 8.0f, count = 3, variants = new[] { 0, 1, 2 } },
        new HerdSpec { areaName = "PadangDomba_Tenggara",   species = LivestockSpecies.Sheep,  center = new Vector3( 34f, 0f,  -44f), spreadRadius = 8.5f, count = 3, variants = new[] { 0, 3, 2 } },
        new HerdSpec { areaName = "PadangDomba_BukitUtara", species = LivestockSpecies.Sheep,  center = new Vector3( 28f, 0f,   58f), spreadRadius = 7.5f, count = 3, variants = new[] { 0, 1, 0 } },

        // Babi sekitar desa
        new HerdSpec { areaName = "PadangBabi_BaratDaya",  species = LivestockSpecies.Pig,     center = new Vector3(-42f, 0f,  -14f), spreadRadius = 7.0f, count = 3, variants = new[] { 0, 1, 0 } },
        new HerdSpec { areaName = "PadangBabi_Timur",      species = LivestockSpecies.Pig,     center = new Vector3( 62f, 0f,    4f), spreadRadius = 7.0f, count = 3, variants = new[] { 0, 2, 1 } },

        // Ayam sekitar desa
        new HerdSpec { areaName = "KawananAyam_Petani",    species = LivestockSpecies.Chicken, center = new Vector3(-25f, 0f,   12f), spreadRadius = 5.5f, count = 3, variants = new[] { 0, 1, 2 } },
        new HerdSpec { areaName = "KawananAyam_Timur",     species = LivestockSpecies.Chicken, center = new Vector3( 20f, 0f,  -14f), spreadRadius = 5.0f, count = 3, variants = new[] { 1, 0, 2 } },
        new HerdSpec { areaName = "KawananAyam_Selatan",   species = LivestockSpecies.Chicken, center = new Vector3(-24f, 0f,  -48f), spreadRadius = 5.5f, count = 3, variants = new[] { 0, 2, 1 } }
    };

    // 2. Kawanan Hewan di Bioma Luar Desa (Cherry Grove, Jungle, Desert, Pale Garden — DILARANG di Ocean!)
    private static readonly HerdSpec[] OuterBiomeCuratedHerds =
    {
        // A. Cherry Grove (Utara & Barat Laut)
        new HerdSpec { areaName = "CherryGrove_Domba",       species = LivestockSpecies.Sheep,   center = new Vector3(-165f, 0f,  170f), spreadRadius = 11f, count = 4, variants = new[] { 0, 3, 1, 0 } },
        new HerdSpec { areaName = "CherryGrove_Sapi",        species = LivestockSpecies.Cow,     center = new Vector3(-340f, 0f,  420f), spreadRadius = 12f, count = 3, variants = new[] { 0, 2, 1 } },
        new HerdSpec { areaName = "CherryGrove_Ayam",        species = LivestockSpecies.Chicken, center = new Vector3( -40f, 0f,  260f), spreadRadius = 10f, count = 4, variants = new[] { 0, 1, 2, 0 } },

        // B. Jungle (Timur Laut)
        new HerdSpec { areaName = "Jungle_Ayam",             species = LivestockSpecies.Chicken, center = new Vector3( 285f, 0f,  295f), spreadRadius = 12f, count = 4, variants = new[] { 1, 2, 0, 1 } },
        new HerdSpec { areaName = "Jungle_Babi",             species = LivestockSpecies.Pig,     center = new Vector3( 365f, 0f,  325f), spreadRadius = 12f, count = 3, variants = new[] { 0, 2, 1 } },
        new HerdSpec { areaName = "Jungle_Sapi",             species = LivestockSpecies.Cow,     center = new Vector3( 520f, 0f,  460f), spreadRadius = 12f, count = 3, variants = new[] { 1, 0, 2 } },

        // C. Desert & Oasis (Timur, Tenggara & Tengah Selatan — Padang Pasir Luas + Kawanan Unta!)
        new HerdSpec { areaName = "Desert_Unta_Gerbang",      species = LivestockSpecies.Camel,   center = new Vector3( 160f, 0f, -155f), spreadRadius = 14f, count = 4, variants = new[] { 0, 1, 2, 0 } },
        new HerdSpec { areaName = "Desert_Unta_OasisUtama",   species = LivestockSpecies.Camel,   center = new Vector3( 265f, 0f, -225f), spreadRadius = 15f, count = 4, variants = new[] { 0, 2, 1, 0 } },
        new HerdSpec { areaName = "Desert_Unta_OasisBarat",   species = LivestockSpecies.Camel,   center = new Vector3( 175f, 0f, -385f), spreadRadius = 15f, count = 4, variants = new[] { 1, 0, 2, 1 } },
        new HerdSpec { areaName = "Desert_Unta_Tengah",       species = LivestockSpecies.Camel,   center = new Vector3( 365f, 0f, -275f), spreadRadius = 16f, count = 4, variants = new[] { 0, 1, 2, 1 } },
        new HerdSpec { areaName = "Desert_Unta_OasisTimur",   species = LivestockSpecies.Camel,   center = new Vector3( 585f, 0f, -245f), spreadRadius = 15f, count = 4, variants = new[] { 2, 0, 1, 0 } },
        new HerdSpec { areaName = "Desert_Unta_OasisDalam",   species = LivestockSpecies.Camel,   center = new Vector3( 515f, 0f, -495f), spreadRadius = 16f, count = 4, variants = new[] { 0, 1, 2, 2 } },
        new HerdSpec { areaName = "Desert_Unta_OasisSelatan", species = LivestockSpecies.Camel,   center = new Vector3( 355f, 0f, -630f), spreadRadius = 15f, count = 4, variants = new[] { 1, 2, 0, 1 } },
        new HerdSpec { areaName = "Desert_Domba",             species = LivestockSpecies.Sheep,   center = new Vector3( 410f, 0f, -360f), spreadRadius = 12f, count = 3, variants = new[] { 2, 0, 1 } },
        new HerdSpec { areaName = "DesertOasis_Ayam",         species = LivestockSpecies.Chicken, center = new Vector3( 620f, 0f, -540f), spreadRadius = 11f, count = 4, variants = new[] { 1, 2, 0, 1 } },

        // D. Pale Garden (Barat Daya & Selatan)
        new HerdSpec { areaName = "PaleGarden_Babi",         species = LivestockSpecies.Pig,     center = new Vector3(-220f, 0f, -280f), spreadRadius = 11f, count = 3, variants = new[] { 1, 2, 0 } },
        new HerdSpec { areaName = "PaleGarden_Domba",        species = LivestockSpecies.Sheep,   center = new Vector3(  18f, 0f, -348f), spreadRadius = 11f, count = 3, variants = new[] { 0, 1, 3 } },
        new HerdSpec { areaName = "PaleGarden_Ayam",         species = LivestockSpecies.Chicken, center = new Vector3(-520f, 0f, -440f), spreadRadius = 10f, count = 4, variants = new[] { 0, 1, 2, 0 } }
    };

    /// <summary>
    /// Memastikan scene layak untuk hewan ternak darat (BLOKIR total di Rawa/Swamp, Lautan/Ocean, dan MainMenu!).
    /// </summary>
    public static bool IsSceneEligible(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return false;
        string lower = (scene.name ?? string.Empty).ToLowerInvariant();
        if (lower.Contains("menu") || lower.Contains("swamp") || lower.Contains("rawa") || lower.Contains("ocean") || lower.Contains("laut"))
            return false;
        return true;
    }

    /// <summary>
    /// Memeriksa apakah koordinat (x, z) di SampleScene boleh ditempati hewan ternak:
    /// Boleh di Desa, Luar Desa, Plains, BirchForest, TaigaSnow, DesertSavanna, BadlandsMesa, Jungle, & Hutan Peri;
    /// DILARANG di Bioma Rawa (SwampWetland / Kemah Rawa), Lautan (Kuil Laut), Danau, Sungai, & Kawah Gunung Api.
    /// </summary>
    public static bool IsPositionEligibleForLivestock(float x, float z)
    {
        float maxRange = Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize - 40f;
        if (Mathf.Abs(x) > maxRange || Mathf.Abs(z) > maxRange)
            return false;

        if (SceneManager.GetActiveScene().name != "SampleScene")
            return true;

        // 1. Kecualikan Lautan (Ocean) & Rawa Goblin agar hewan ternak pasif tidak masuk wilayah monster/air
        var biome = Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(x, z);
        if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean ||
            biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome)
            return false;

        // 2. Kecualikan Lautan / Kolam Kuil Laut Barat (-380, 0), Danau Desa, 4 Danau Alami, & Sungai
        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 3.5f))
            return false;
        float dxSea = x + 380f;
        if (dxSea * dxSea + z * z <= 58f * 58f)
            return false;
        if (x > -73f && x < -52f && z > -58f && z < 58f)
            return false; // Sungai Desa Eldara
        if (x > -156f && x < -140f && z > -64f && z < 64f)
            return false; // Sungai Perak Desa Nelayan Barat

        // 3. Kecualikan pusat kawah gunung api Ngarai Api (380, 0)
        float dxVolc = x - 380f;
        if (dxVolc * dxVolc + z * z <= 38f * 38f)
            return false;

        return true;
    }

    public static LivestockSpecies PickBiomeWeightedSpecies(float x, float z, System.Random rng)
    {
        var biome = Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(x, z);
        bool isJungle = biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle ||
                        (x >= 215f && x <= 485f && z >= 215f && z <= 485f);
        double r = rng.NextDouble();

        if (isJungle)
            return r < 0.40 ? LivestockSpecies.Chicken : (r < 0.72 ? LivestockSpecies.Pig : (r < 0.88 ? LivestockSpecies.Cow : LivestockSpecies.Sheep));

        switch (biome)
        {
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove:
                return r < 0.42 ? LivestockSpecies.Sheep : (r < 0.70 ? LivestockSpecies.Cow : (r < 0.88 ? LivestockSpecies.Pig : LivestockSpecies.Chicken));
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden:
                return r < 0.34 ? LivestockSpecies.Pig : (r < 0.64 ? LivestockSpecies.Chicken : (r < 0.84 ? LivestockSpecies.Cow : LivestockSpecies.Sheep));
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert:
                return r < 0.72 ? LivestockSpecies.Camel : (r < 0.88 ? LivestockSpecies.Sheep : LivestockSpecies.Chicken);
            default:
                return r < 0.27 ? LivestockSpecies.Cow : (r < 0.54 ? LivestockSpecies.Sheep : (r < 0.78 ? LivestockSpecies.Pig : LivestockSpecies.Chicken));
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoSpawnOnStart()
    {
        EnsureLivestockInScene(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureLivestockInScene(scene);
    }

    public static void EnsureLivestockInScene(Scene scene)
    {
        if (!IsSceneEligible(scene)) return;

        // Hormati pengaturan dunia "Kemunculan mob" jika cheat aktif dan dimatikan
        var w = EldaraWorldStore.ActiveWorld;
        if (w != null && w.cheatsEnabled && !w.mobSpawning) return;

        var existing = UnityEngine.Object.FindObjectsByType<EldaraLivestockAI>(FindObjectsSortMode.None);
        int validCount = 0;
        int outerBiomeCount = 0;
        var occupiedSpots = new List<Vector3>();

        if (existing != null)
        {
            for (int i = 0; i < existing.Length; i++)
            {
                var animal = existing[i];
                if (animal == null) continue;
                Vector3 p = animal.transform.position;

                // Bersihkan ternak lama yang kebetulan berada di pinggir Rawa atau air
                if (!IsPositionEligibleForLivestock(p.x, p.z))
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(animal.gameObject);
                    else UnityEngine.Object.DestroyImmediate(animal.gameObject);
                    continue;
                }

                validCount++;
                occupiedSpots.Add(p);
                if (!Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z) &&
                    Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 115f)
                {
                    outerBiomeCount++;
                }
            }
        }

        if (Application.isPlaying)
        {
            int camelCount = 0;
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                    if (existing[i] != null && existing[i].species == LivestockSpecies.Camel) camelCount++;
            }

            if (validCount == 0 || outerBiomeCount < 25)
            {
                GameObject root = GameObject.Find(RootObjectName) ?? new GameObject(RootObjectName);
                var runner = root.GetComponent<AsyncLivestockSpawnRunner>() ?? root.AddComponent<AsyncLivestockSpawnRunner>();
                runner.BeginSpawn(spawnVillage: validCount == 0, existingOccupied: occupiedSpots);
            }
            else if (camelCount < 8 && scene.name == "SampleScene")
            {
                EnsureDesertCamelsInScene(occupiedSpots);
            }
            EnsureWorldDirector();
            return;
        }

        if (validCount == 0)
        {
            SpawnAllHerds(destroyExisting: false);
        }
        else if (outerBiomeCount < 25)
        {
            // Scene lama hanya punya ternak desa -> tambahkan kawanan bioma luar & seluruh dunia!
            GameObject root = GameObject.Find(RootObjectName) ?? new GameObject(RootObjectName);
            int added = SpawnOuterBiomeHerds(root.transform, occupiedSpots);
            Debug.Log($"[EldaraLivestockSpawner] +{added} hewan ternak bioma luar ditambahkan di seluruh bioma darat (non-Rawa & non-Lautan).");
        }
    }

    private sealed class AsyncLivestockSpawnRunner : MonoBehaviour
    {
        private bool started;

        public void BeginSpawn(bool spawnVillage, List<Vector3> existingOccupied)
        {
            if (started) return;
            started = true;
            StartCoroutine(SpawnGraduallyRoutine(spawnVillage, existingOccupied));
        }

        private System.Collections.IEnumerator SpawnGraduallyRoutine(bool spawnVillage, List<Vector3> occupied)
        {
            // Tunggu 2 frame agar pemain masuk ke SampleScene secara instan (0 ms freeze!)
            yield return null;
            yield return null;

            int totalSpawned = 0;
            if (spawnVillage)
            {
                for (int h = 0; h < VillageHerds.Length; h++)
                {
                    totalSpawned += SpawnSingleHerdSpec(VillageHerds[h], transform, occupied, 4100 + h * 73);
                    yield return null;
                }
            }

            Transform oldOuter = transform.Find(OuterBiomesGroupName);
            if (oldOuter != null) Destroy(oldOuter.gameObject);

            var outerRoot = new GameObject(OuterBiomesGroupName);
            outerRoot.transform.SetParent(transform, false);

            for (int h = 0; h < OuterBiomeCuratedHerds.Length; h++)
            {
                totalSpawned += SpawnSingleHerdSpec(OuterBiomeCuratedHerds[h], outerRoot.transform, occupied, 6200 + h * 73);
                if ((h & 1) == 1) yield return null;
            }

            var rng = new System.Random(8421);
            const float gridStep = 185f;
            const int maxWildHerds = 24;
            float bound = Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize - 90f;
            int wildIdx = 0;

            for (float gx = -bound; gx <= bound && wildIdx < maxWildHerds; gx += gridStep)
            {
                for (float gz = -bound; gz <= bound && wildIdx < maxWildHerds; gz += gridStep)
                {
                    float cx = gx + ((float)rng.NextDouble() - 0.5f) * 58f;
                    float cz = gz + ((float)rng.NextDouble() - 0.5f) * 58f;

                    if (Mathf.Abs(cx) < 110f && Mathf.Abs(cz) < 95f) continue;
                    if (!IsPositionEligibleForLivestock(cx, cz)) continue;

                    bool nearExisting = false;
                    for (int k = 0; k < occupied.Count; k++)
                    {
                        float dx = occupied[k].x - cx;
                        float dz = occupied[k].z - cz;
                        if (dx * dx + dz * dz < 48f * 48f) { nearExisting = true; break; }
                    }
                    if (nearExisting) continue;

                    LivestockSpecies sp = PickBiomeWeightedSpecies(cx, cz, rng);
                    int herdSize = (sp == LivestockSpecies.Chicken || sp == LivestockSpecies.Sheep) ? rng.Next(2, 4) : 2;

                    wildIdx++;
                    var grp = new GameObject($"WildBiome_{wildIdx:00}_{sp}");
                    grp.transform.SetParent(outerRoot.transform, false);

                    int placedInHerd = 0;
                    for (int m = 0; m < herdSize; m++)
                    {
                        if (!TryFindClearPastureSpot(new Vector3(cx, 0f, cz), 11f, sp, occupied, rng, out Vector3 spot))
                            continue;
                        occupied.Add(spot);
                        int variant = rng.Next(0, sp == LivestockSpecies.Sheep ? 4 : 3);
                        float yaw = (float)rng.NextDouble() * 360f;
                        SpawnSingleLivestock(sp, variant, spot, yaw, grp.transform, m + 1);
                        placedInHerd++;
                        totalSpawned++;
                    }

                    if (placedInHerd == 0) Destroy(grp);
                    else yield return null;
                }
            }

            Debug.Log($"[EldaraLivestockSpawner] {totalSpawned} hewan ternak organik berhasil dimunculkan bertahap (0 ms lag startup).");
            Destroy(this);
        }
    }

    private static int SpawnSingleHerdSpec(HerdSpec herd, Transform parent, List<Vector3> occupiedSpots, int seed)
    {
        var rng = new System.Random(seed);
        if (!IsPositionEligibleForLivestock(herd.center.x, herd.center.z))
            return 0;

        var groupGo = new GameObject(herd.areaName);
        groupGo.transform.SetParent(parent, false);

        int placed = 0;
        for (int i = 0; i < herd.count; i++)
        {
            if (!TryFindClearPastureSpot(herd.center, herd.spreadRadius, herd.species, occupiedSpots, rng, out Vector3 spot))
                continue;
            occupiedSpots.Add(spot);
            int variant = herd.variants != null && herd.variants.Length > 0
                ? herd.variants[i % herd.variants.Length]
                : (i + seed) % (herd.species == LivestockSpecies.Sheep ? 4 : 3);
            float yaw = (float)rng.NextDouble() * 360f;
            SpawnSingleLivestock(herd.species, variant, spot, yaw, groupGo.transform, i + 1);
            placed++;
        }

        if (placed == 0)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(groupGo);
            else UnityEngine.Object.DestroyImmediate(groupGo);
        }
        return placed;
    }

    private static void EnsureWorldDirector()
    {
        GameObject root = GameObject.Find(RootObjectName) ?? new GameObject(RootObjectName);
        if (root.GetComponent<EldaraLivestockWorldDirector>() == null)
            root.AddComponent<EldaraLivestockWorldDirector>();
    }

    public static int EnsureDesertCamelsInScene(List<Vector3> occupiedSpots = null)
    {
        GameObject root = GameObject.Find(RootObjectName) ?? new GameObject(RootObjectName);
        Transform outerRoot = root.transform.Find(OuterBiomesGroupName);
        if (outerRoot == null)
        {
            var go = new GameObject(OuterBiomesGroupName);
            go.transform.SetParent(root.transform, false);
            outerRoot = go.transform;
        }

        var occ = occupiedSpots ?? new List<Vector3>();
        int spawned = 0;
        for (int i = 0; i < OuterBiomeCuratedHerds.Length; i++)
        {
            var h = OuterBiomeCuratedHerds[i];
            if (h.species != LivestockSpecies.Camel) continue;
            if (outerRoot.Find(h.areaName) != null) continue;
            spawned += SpawnSingleHerdSpec(h, outerRoot, occ, 6200 + i * 97);
        }
        return spawned;
    }

    public static int SpawnAllHerds(bool destroyExisting)
    {
        GameObject root = GameObject.Find(RootObjectName);
        if (destroyExisting && root != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(root);
            else UnityEngine.Object.DestroyImmediate(root);
            root = null;
        }

        if (root == null) root = new GameObject(RootObjectName);

        var occupiedSpots = new List<Vector3>();
        int spawnedCount = SpawnHerdArray(VillageHerds, root.transform, occupiedSpots, seedBase: 4100);
        spawnedCount += SpawnOuterBiomeHerds(root.transform, occupiedSpots);

        if (Application.isPlaying)
            EnsureWorldDirector();

        Debug.Log($"[EldaraLivestockSpawner] {spawnedCount} hewan ternak organik (Sapi, Domba, Babi, Ayam) ditempatkan di Desa & seluruh bioma luar (kecuali Rawa & Lautan).");
        return spawnedCount;
    }

    private static int SpawnOuterBiomeHerds(Transform rootTransform, List<Vector3> occupiedSpots)
    {
        Transform oldOuter = rootTransform.Find(OuterBiomesGroupName);
        if (oldOuter != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(oldOuter.gameObject);
            else UnityEngine.Object.DestroyImmediate(oldOuter.gameObject);
        }

        var outerRoot = new GameObject(OuterBiomesGroupName);
        outerRoot.transform.SetParent(rootTransform, false);

        // 1. Kawanan terkurasi di seluruh bioma darat luar desa
        int count = SpawnHerdArray(OuterBiomeCuratedHerds, outerRoot.transform, occupiedSpots, seedBase: 6200);

        // 2. Sebaran prosedural ringan di dunia 1800m (dibatasi maks 24 kawanan liar agar loading Play Mode cepat!)
        var rng = new System.Random(8421);
        const float gridStep = 185f;
        const int maxWildHerds = 24;
        float bound = Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize - 90f;
        int wildIdx = 0;

        for (float gx = -bound; gx <= bound && wildIdx < maxWildHerds; gx += gridStep)
        {
            for (float gz = -bound; gz <= bound && wildIdx < maxWildHerds; gz += gridStep)
            {
                float cx = gx + ((float)rng.NextDouble() - 0.5f) * 58f;
                float cz = gz + ((float)rng.NextDouble() - 0.5f) * 58f;

                // Lewati inti desa (sudah diisi VillageHerds) & bioma terlarang (Rawa / Lautan)
                if (Mathf.Abs(cx) < 110f && Mathf.Abs(cz) < 95f) continue;
                if (!IsPositionEligibleForLivestock(cx, cz)) continue;

                // Hindari terlalu menumpuk dengan kawanan luar yang sudah terpasang (< 48m)
                bool nearExisting = false;
                for (int k = 0; k < occupiedSpots.Count; k++)
                {
                    float dx = occupiedSpots[k].x - cx;
                    float dz = occupiedSpots[k].z - cz;
                    if (dx * dx + dz * dz < 48f * 48f) { nearExisting = true; break; }
                }
                if (nearExisting) continue;

                LivestockSpecies sp = PickBiomeWeightedSpecies(cx, cz, rng);
                int herdSize = (sp == LivestockSpecies.Chicken || sp == LivestockSpecies.Sheep) ? rng.Next(2, 4) : 2;

                wildIdx++;
                var grp = new GameObject($"WildBiome_{wildIdx:00}_{sp}");
                grp.transform.SetParent(outerRoot.transform, false);

                int placedInHerd = 0;
                for (int m = 0; m < herdSize; m++)
                {
                    if (!TryFindClearPastureSpot(new Vector3(cx, 0f, cz), 11f, sp, occupiedSpots, rng, out Vector3 spot))
                        continue;
                    occupiedSpots.Add(spot);
                    int variant = rng.Next(0, sp == LivestockSpecies.Sheep ? 4 : 3);
                    float yaw = (float)rng.NextDouble() * 360f;
                    SpawnSingleLivestock(sp, variant, spot, yaw, grp.transform, m + 1);
                    placedInHerd++;
                    count++;
                }

                if (placedInHerd == 0)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(grp);
                    else UnityEngine.Object.DestroyImmediate(grp);
                }
            }
        }

        return count;
    }

    private static int SpawnHerdArray(HerdSpec[] specs, Transform parent, List<Vector3> occupiedSpots, int seedBase)
    {
        int spawnedCount = 0;
        for (int h = 0; h < specs.Length; h++)
        {
            HerdSpec herd = specs[h];
            if (!IsPositionEligibleForLivestock(herd.center.x, herd.center.z))
                continue;

            var herdGroup = new GameObject(herd.areaName);
            herdGroup.transform.SetParent(parent, false);

            var rng = new System.Random(seedBase + h * 97);
            int placed = 0;
            for (int i = 0; i < herd.count; i++)
            {
                if (!TryFindClearPastureSpot(herd.center, herd.spreadRadius, herd.species, occupiedSpots, rng, out Vector3 spot))
                    continue;

                occupiedSpots.Add(spot);
                int variant = herd.variants != null && herd.variants.Length > 0
                    ? herd.variants[i % herd.variants.Length]
                    : i;

                float yaw = (float)rng.NextDouble() * 360f;
                SpawnSingleLivestock(herd.species, variant, spot, yaw, herdGroup.transform, i + 1);
                placed++;
                spawnedCount++;
            }

            if (placed == 0)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(herdGroup);
                else UnityEngine.Object.DestroyImmediate(herdGroup);
            }
        }
        return spawnedCount;
    }

    public static EldaraLivestockAI SpawnSingleLivestock(
        LivestockSpecies species, int variant, Vector3 position, float yawDeg, Transform parent = null, int index = 1)
    {
        string indoName = species switch
        {
            LivestockSpecies.Cow     => "Sapi",
            LivestockSpecies.Sheep   => "Domba",
            LivestockSpecies.Pig     => "Babi",
            LivestockSpecies.Chicken => "Ayam",
            LivestockSpecies.Camel   => "Unta",
            _                        => "Ternak"
        };

        var go = new GameObject($"{indoName}_Eldara_{index:00}");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        var ai = go.AddComponent<EldaraLivestockAI>();
        ai.Configure(species, variant, indoName);
        return ai;
    }

    internal static bool TryFindClearPastureSpot(
        Vector3 center, float spread, LivestockSpecies species,
        List<Vector3> occupied, System.Random rng, out Vector3 validPos)
    {
        float minSeparation = species == LivestockSpecies.Camel ? 3.4f : (species == LivestockSpecies.Cow ? 2.8f : (species == LivestockSpecies.Chicken ? 1.5f : 2.2f));
        float checkRadius = species == LivestockSpecies.Camel ? 1.05f : (species == LivestockSpecies.Cow ? 0.90f : (species == LivestockSpecies.Chicken ? 0.45f : 0.72f));

        for (int attempt = 0; attempt < 24; attempt++)
        {
            float r = spread * Mathf.Sqrt((float)rng.NextDouble()) * (attempt > 13 ? 1.55f : 1.0f);
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float x = center.x + Mathf.Cos(ang) * r;
            float z = center.z + Mathf.Sin(ang) * r;

            if (!IsPositionEligibleForLivestock(x, z)) continue;
            if (!TrySampleDryGround(x, z, out float y)) continue;
            if (y < -0.05f || y > 46f) continue;

            Vector3 candidate = new Vector3(x, y, z);

            bool tooClose = false;
            for (int k = 0; k < occupied.Count; k++)
            {
                if ((occupied[k] - candidate).sqrMagnitude < minSeparation * minSeparation)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            Vector3 probeCenter = candidate + Vector3.up * (checkRadius + 0.35f);
            var overlaps = Physics.OverlapSphere(probeCenter, checkRadius, ~0, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int j = 0; j < overlaps.Length; j++)
            {
                var col = overlaps[j];
                if (col == null) continue;
                string nm = col.name.ToLowerInvariant();
                if (nm.Contains("ground") || nm.Contains("terrain") || nm.Contains("chunk") || nm.Contains("floor") || nm.Contains("grass") || nm.Contains("jungleground"))
                    continue;
                blocked = true;
                break;
            }
            if (blocked) continue;

            validPos = candidate;
            return true;
        }

        // Fallback aman: hanya izinkan jika titik pusat benar-benar kering & bukan Rawa/Lautan
        if (IsPositionEligibleForLivestock(center.x, center.z) && TrySampleDryGround(center.x, center.z, out float fy) && fy >= -0.05f && fy <= 46f)
        {
            validPos = new Vector3(center.x, fy, center.z);
            return true;
        }

        validPos = Vector3.zero;
        return false;
    }

    private static bool TrySampleDryGround(float x, float z, out float y)
    {
        y = 0f;
        var hits = Physics.RaycastAll(new Vector3(x, 95f, z), Vector3.down, 130f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                string nm = col.name.ToLowerInvariant();
                if (nm.Contains("water") || nm.Contains("ocean") || nm.Contains("sea") || nm.Contains("swamp") || nm.Contains("rawa") || nm.Contains("river") || nm.Contains("lake") || nm.Contains("pool") || nm.Contains("lava"))
                    return false;
                if (nm.Contains("roof") || nm.Contains("leaf") || nm.Contains("canopy") || nm.Contains("tree") || nm.Contains("house") || nm.Contains("wall") || nm.Contains("barrier"))
                    return false;
                if (hits[i].normal.y < 0.70f) continue;
                y = hits[i].point.y;
                return true;
            }
        }

        // Fallback permukaan terrain halus untuk bukit/gunung luar yang collider chunk-nya sedang jauh
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float sy, out Vector3 sn);
            if (sn.y >= 0.72f && sy >= 0.02f && sy <= 46f)
            {
                y = sy;
                return true;
            }
        }

        return false;
    }
}
