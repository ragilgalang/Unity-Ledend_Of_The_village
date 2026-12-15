using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem pemunculan otomatis Desa &amp; Villager di SELURUH bioma dunia Eldara
/// KECUALI Bioma Goblin Swamp (GoblinBiome) dan Laut/Pantai (Ocean):
/// - Plains: sudah dihuni Desa Eldara utama.
/// - Desert (Desa Gurun): dekat /tp desert (355, -242) — 3 rumah batu pasir + alun-alun + 5 villager.
/// - Jungle (Desa Rimba): dekat /tp jungle (350, 304) — 3 rumah panggung rimba + alun-alun + 5 villager.
/// - CherryGrove (Desa Sakura): dekat /tp cherry (-345, 418) — 3 paviliun sakura + alun-alun + 5 villager.
/// - PaleGarden (Desa Taman Pucat): dekat /tp palegarden (-240, -298) — 3 pondok pucat + alun-alun + 4 villager.
/// </summary>
public class BiomeVillagerSpawner : MonoBehaviour
{
    public const string RootName = "--- BIOME VILLAGERS ---";
    private static BiomeVillagerSpawner instance;

    private struct VillagerSpec
    {
        public string name;
        public string roleTitle;
        public ProceduralNpcBuilder.NpcStyle style;
        public string giftItemId;
        public int giftQty;
        public string[] lines;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureBiomeVillagersInScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureBiomeVillagersInScene();
    }

    private static void EnsureBiomeVillagersInScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var rootGo = new GameObject(RootName);
        instance = rootGo.AddComponent<BiomeVillagerSpawner>();
        instance.SpawnAllBiomeVillagers();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void SpawnAllBiomeVillagers()
    {
        // 1. BIOMA DESERT (Desa Gurun tepat di dekat /tp desert (360, -260))
        SpawnBiomeSettlement(
            Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert,
            "Desert_Village",
            new Color(0.95f, 0.78f, 0.44f),
            new[] { new Vector2(355f, -242f), new Vector2(375f, -278f), new Vector2(262f, -218f) },
            new[]
            {
                new VillagerSpec
                {
                    name = "Syekh Tariq", roleTitle = "Pedagang Gurun", style = ProceduralNpcBuilder.NpcStyle.Merchant,
                    giftItemId = "bread", giftQty = 2,
                    lines = new[]
                    {
                        "Selamat datang di Desa Gurun! Hati-hati bila malam tiba, Zombie Gurun sering bangkit dari balik bukit pasir.",
                        "Kabarnya di dalam Desert Temple ada 3 Relik Emas Asli yang membuka ruang bawah tanah berisi Relic Desert!"
                    }
                },
                new VillagerSpec
                {
                    name = "Nadia", roleTitle = "Penjaga Oasis", style = ProceduralNpcBuilder.NpcStyle.Woman,
                    giftItemId = "date_fruit", giftQty = 3,
                    lines = new[]
                    {
                        "Air Oasis menyejukkan di tengah teriknya gurun. Di tepian hijau Oasis kamu masih bisa menanam pohon kurma.",
                        "Hujan hampir tidak pernah turun di gurun, jadi Oasis adalah sumber kehidupan desa kami."
                    }
                },
                new VillagerSpec
                {
                    name = "Karim", roleTitle = "Penjelajah Kuil", style = ProceduralNpcBuilder.NpcStyle.Hunter,
                    giftItemId = "torch", giftQty = 4,
                    lines = new[]
                    {
                        "Jangan asal mengambil relik di Desert Temple! Hanya relik bercahaya Emas Murni yang asli.",
                        "Bawalah pedang kuat dan ramuan sebelum turun ke ruang bawah tanah kuil — Firaun Zombie Gurun menjaganya."
                    }
                },
                new VillagerSpec
                {
                    name = "Salim", roleTitle = "Petani Kurma", style = ProceduralNpcBuilder.NpcStyle.Farmer,
                    giftItemId = "date_fruit", giftQty = 2,
                    lines = new[]
                    {
                        "Buah kurma segar sangat cocok untuk mengembalikan stamina saat menjelajahi gurun yang luas.",
                        "Unta di sekitar gurun jinak, tapi jangan lupa jaga jarak saat malam tiba."
                    }
                },
                new VillagerSpec
                {
                    name = "Hafiz", roleTitle = "Pengawal Kafilah", style = ProceduralNpcBuilder.NpcStyle.Guard,
                    giftItemId = "coal", giftQty = 3,
                    lines = new[]
                    {
                        "Kami berjaga di Desa Gurun agar para musafir tetap aman dari Zombie Gurun.",
                        "Jika butuh melebur bijih besi atau tembaga, buatlah Tungku lewat menu Kerajinan [C]."
                    }
                }
            });

        // 2. BIOMA JUNGLE (Desa Rimba tepat di dekat /tp jungle (350, 282))
        SpawnBiomeSettlement(
            Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle,
            "Jungle_Village",
            new Color(0.32f, 0.78f, 0.36f),
            new[] { new Vector2(350f, 304f), new Vector2(330f, 270f), new Vector2(380f, 320f) },
            new[]
            {
                new VillagerSpec
                {
                    name = "Bima Rimba", roleTitle = "Pemburu Rimba", style = ProceduralNpcBuilder.NpcStyle.Hunter,
                    giftItemId = "melon_slice", giftQty = 3,
                    lines = new[]
                    {
                        "Selamat datang di Desa Rimba! Hutan ini penuh semangka segar, bambu, dan buah kakao di batang pohon raksasa.",
                        "Kalau kamu memanen semangka liar, buahnya akan tumbuh kembali secara alami."
                    }
                },
                new VillagerSpec
                {
                    name = "Sari Kakao", roleTitle = "Peramu Kakao", style = ProceduralNpcBuilder.NpcStyle.Herbalist,
                    giftItemId = "cocoa_beans", giftQty = 3,
                    lines = new[]
                    {
                        "Biji kakao dari pohon rimba bisa diolah bersama gandum menjadi kue coklat renyah!",
                        "Daun herbal di semak-semak rimba juga sangat bagus untuk meracik Ramuan Penyembuh."
                    }
                },
                new VillagerSpec
                {
                    name = "Jaka Bambu", roleTitle = "Penebang Bambu", style = ProceduralNpcBuilder.NpcStyle.Woodcutter,
                    giftItemId = "bamboo", giftQty = 4,
                    lines = new[]
                    {
                        "Bambu rimba sangat praktis—dua batang bambu bisa langsung dijadikan tangkai alat!",
                        "Gunakan kapak tembaga atau besi agar menebang pohon rimba raksasa jauh lebih cepat."
                    }
                },
                new VillagerSpec
                {
                    name = "Laras", roleTitle = "Petani Semangka", style = ProceduralNpcBuilder.NpcStyle.Farmer,
                    giftItemId = "melon_seeds", giftQty = 2,
                    lines = new[]
                    {
                        "Kamu bisa mengekstrak Benih Semangka di menu [C] lalu menanamnya sendiri di desa atau tanah subur!",
                        "Jangan lupa siram dengan Ember Air agar buahnya cepat matang."
                    }
                },
                new VillagerSpec
                {
                    name = "Damar", roleTitle = "Pemuda Rimba", style = ProceduralNpcBuilder.NpcStyle.VillageYouth,
                    giftItemId = "rare_herb", giftQty = 2,
                    lines = new[]
                    {
                        "Suara hujan di tengah Desa Rimba ini menenangkan sekali, apalagi saat petir menyambar di kejauhan.",
                        "Peta [M] sangat membantumu menemukan jalan pulang ke Desa Eldara."
                    }
                }
            });

        // (Desa di Bioma Cherry Grove dihapus sesuai permintaan user — bioma Cherry Grove fokus pada Hutan Sakura HD & Kuil Relic Sakura)

        // 4. BIOMA PALE GARDEN (Desa Taman Pucat tepat di dekat /tp palegarden (-240, -320))
        SpawnBiomeSettlement(
            Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden,
            "PaleGarden_Village",
            new Color(0.76f, 0.78f, 0.86f),
            new[] { new Vector2(-240f, -298f), new Vector2(-220f, -330f), new Vector2(-260f, -275f) },
            new[]
            {
                new VillagerSpec
                {
                    name = "Tetua Arka", roleTitle = "Pertapa Taman Pucat", style = ProceduralNpcBuilder.NpcStyle.Wizard,
                    giftItemId = "charcoal", giftQty = 3,
                    lines = new[]
                    {
                        "Selamat datang di Desa Taman Pucat. Hutan putih ini sunyi dan berkabut, namun menyimpan resin berharga.",
                        "Jangan melangkah terlalu jauh ke selatan—di balik kabut terbentang Rawa Goblin yang berbahaya!"
                    }
                },
                new VillagerSpec
                {
                    name = "Selena", roleTitle = "Pengumpul Resin", style = ProceduralNpcBuilder.NpcStyle.Herbalist,
                    giftItemId = "rare_herb", giftQty = 2,
                    lines = new[]
                    {
                        "Bunga Eyeblossom yang berpendar di Taman Pucat menandakan tanah yang kaya energi kuno.",
                        "Kayu dan herbal di sini dapat dilebur di Tungku menjadi Bata Resin yang indah."
                    }
                },
                new VillagerSpec
                {
                    name = "Garen", roleTitle = "Pengawal Kabut", style = ProceduralNpcBuilder.NpcStyle.Guard,
                    giftItemId = "torch", giftQty = 4,
                    lines = new[]
                    {
                        "Kami berjaga di perbatasan Desa Taman Pucat agar kawanan Goblin dari rawa selatan tidak menyusup ke utara.",
                        "Bawalah obor saat melintasi Taman Pucat di malam hari!"
                    }
                },
                new VillagerSpec
                {
                    name = "Klara", roleTitle = "Pengelana Pucat", style = ProceduralNpcBuilder.NpcStyle.Woman,
                    giftItemId = "bread", giftQty = 2,
                    lines = new[]
                    {
                        "Jika kamu punya Meja Tempa Eldara, Pecahan Relik dan Obsidian bisa ditempa menjadi Netherite!",
                        "Semoga perjalananmu melintasi tanah Eldara selalu selamat."
                    }
                }
            });
    }

    private void SpawnBiomeSettlement(
        Eldara.SmoothMinecraftWorldGenerator.BiomeKind targetBiome,
        string groupName,
        Color biomeAccent,
        Vector2[] anchorCandidates,
        VillagerSpec[] specs)
    {
        // Tolak keras GoblinBiome dan Ocean (sesuai aturan: semua biome KECUALI Goblin Swamp & Ocean)
        if (targetBiome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome ||
            targetBiome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
            return;

        if (!TryFindSettlementAnchor(targetBiome, anchorCandidates, out Vector2 anchor))
            return;

        var groupGo = new GameObject(groupName);
        groupGo.transform.SetParent(transform, false);

        // Bangun Desa Bioma nyata: alun-alun api unggun + 3 rumah khas bioma yang bisa dimasuki!
        BuildBiomeVillageStructures(groupGo.transform, targetBiome, anchor);

        for (int i = 0; i < specs.Length; i++)
        {
            if (!TryFindVillagerSpot(targetBiome, anchor, i, specs.Length, out Vector3 pos))
                continue;

            Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            string fullName = $"{specs[i].name} ({specs[i].roleTitle})";
            GameObject npcGo = ProceduralNpcBuilder.BuildNpc(specs[i].style, pos, rot, groupGo.transform, fullName);
            if (npcGo == null) continue;

            // Nonaktifkan NavMeshAgent / NpcMover lama bila ada agar bebas berjalan mulus di luar NavMesh Desa
            var agent = npcGo.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            var oldMover = npcGo.GetComponent<NpcMover>();
            if (oldMover != null) oldMover.enabled = false;

            ApplySubtleBiomeAccent(npcGo, biomeAccent);

            var actor = npcGo.AddComponent<BiomeVillagerActor>();
            actor.Configure(specs[i].name, specs[i].roleTitle, targetBiome, pos,
                specs[i].lines, specs[i].giftItemId, specs[i].giftQty);
        }

        Debug.Log($"<color=#88FFAA>[BiomeVillages] {groupName} + {specs.Length} villager dipasang di ({anchor.x:F0}, {anchor.y:F0}).</color>");
    }

    // ════════════════════════════════════════════════════════════════════════
    //  PEMBANGUN DESA BIOMA (ALUN-ALUN + 3 RUMAH KHAS BIOMA YANG BISA DIMASUKI)
    // ════════════════════════════════════════════════════════════════════════
    private static void BuildBiomeVillageStructures(
        Transform parent,
        Eldara.SmoothMinecraftWorldGenerator.BiomeKind biome,
        Vector2 anchor)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        Color wallCol, trimCol, roofCol, floorCol, glowCol;
        switch (biome)
        {
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert:
                wallCol  = new Color(0.88f, 0.74f, 0.48f);
                trimCol  = new Color(0.66f, 0.44f, 0.24f);
                roofCol  = new Color(0.80f, 0.56f, 0.34f);
                floorCol = new Color(0.72f, 0.58f, 0.38f);
                glowCol  = new Color(1.00f, 0.68f, 0.22f);
                break;
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle:
                wallCol  = new Color(0.48f, 0.33f, 0.20f);
                trimCol  = new Color(0.32f, 0.22f, 0.13f);
                roofCol  = new Color(0.24f, 0.46f, 0.20f);
                floorCol = new Color(0.56f, 0.40f, 0.24f);
                glowCol  = new Color(1.00f, 0.72f, 0.28f);
                break;
            case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove:
                wallCol  = new Color(0.92f, 0.85f, 0.80f);
                trimCol  = new Color(0.45f, 0.26f, 0.24f);
                roofCol  = new Color(0.86f, 0.44f, 0.58f);
                floorCol = new Color(0.76f, 0.62f, 0.52f);
                glowCol  = new Color(1.00f, 0.82f, 0.60f);
                break;
            default: // PaleGarden
                wallCol  = new Color(0.74f, 0.75f, 0.78f);
                trimCol  = new Color(0.38f, 0.40f, 0.45f);
                roofCol  = new Color(0.28f, 0.30f, 0.36f);
                floorCol = new Color(0.54f, 0.55f, 0.58f);
                glowCol  = new Color(0.42f, 0.86f, 1.00f);
                break;
        }

        Material wallMat  = MakeVillageMat(lit, $"M_{biome}_Wall",  wallCol,  0.14f);
        Material trimMat  = MakeVillageMat(lit, $"M_{biome}_Trim",  trimCol,  0.18f);
        Material roofMat  = MakeVillageMat(lit, $"M_{biome}_Roof",  roofCol,  0.16f);
        Material floorMat = MakeVillageMat(lit, $"M_{biome}_Floor", floorCol, 0.15f);
        Material glowMat  = MakeVillageMat(lit, $"M_{biome}_Glow",  glowCol,  0.85f, emissive: true);

        // 1. Alun-alun tengah desa: Api unggun batu + tiang lentera penanda desa
        float centerY = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(anchor.x, anchor.y);
        var plaza = new GameObject($"{biome}_Village_Plaza");
        plaza.transform.SetParent(parent, false);
        plaza.transform.position = new Vector3(anchor.x, centerY, anchor.y);

        VPart(plaza.transform, "Plaza_HearthRing", PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(2.2f, 0.18f, 2.2f), Quaternion.identity, trimMat, true);
        VPart(plaza.transform, "Plaza_Fire", PrimitiveType.Sphere, new Vector3(0f, 0.55f, 0f), new Vector3(0.75f, 0.95f, 0.75f), Quaternion.identity, glowMat, false);
        VPart(plaza.transform, "Plaza_SignPost", PrimitiveType.Cylinder, new Vector3(2.8f, 2.1f, 0f), new Vector3(0.22f, 2.2f, 0.22f), Quaternion.identity, trimMat, true);
        VPart(plaza.transform, "Plaza_Lantern", PrimitiveType.Sphere, new Vector3(2.8f, 4.35f, 0f), new Vector3(0.55f, 0.65f, 0.55f), Quaternion.identity, glowMat, false);

        var pLightGo = new GameObject("Plaza_Light");
        pLightGo.transform.SetParent(plaza.transform, false);
        pLightGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
        var pLight = pLightGo.AddComponent<Light>();
        pLight.type = LightType.Point;
        pLight.color = glowCol;
        pLight.range = 24f;
        pLight.intensity = 2.8f;
        pLight.shadows = LightShadows.None;

        // 2. Bangun 3 Rumah Khas Bioma mengelilingi alun-alun (menghadap ke api unggun)
        float[] houseAngles = { -35f, 85f, 205f };
        for (int h = 0; h < houseAngles.Length; h++)
        {
            float rad = houseAngles[h] * Mathf.Deg2Rad;
            float hx = anchor.x + Mathf.Cos(rad) * 15.5f;
            float hz = anchor.y + Mathf.Sin(rad) * 15.5f;
            if (!IsValidVillagerPoint(biome, hx, hz)) continue;

            float hy = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(hx, hz);
            Vector3 toPlaza = new Vector3(anchor.x - hx, 0f, anchor.y - hz);
            Quaternion rot = toPlaza.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlaza.normalized, Vector3.up) : Quaternion.identity;

            BuildBiomeHouse(parent, $"{biome}_House_{h + 1}", biome, new Vector3(hx, hy, hz), rot,
                wallMat, trimMat, roofMat, floorMat, glowMat, glowCol);
        }
    }

    private static void BuildBiomeHouse(
        Transform parent, string name,
        Eldara.SmoothMinecraftWorldGenerator.BiomeKind biome,
        Vector3 worldPos, Quaternion worldRot,
        Material wallMat, Material trimMat, Material roofMat, Material floorMat, Material glowMat, Color glowCol)
    {
        var house = new GameObject(name);
        house.transform.SetParent(parent, false);
        house.transform.position = worldPos;
        house.transform.rotation = worldRot;

        float floorY = biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle ? 1.0f : 0.45f;
        VPart(house.transform, "House_Foundation", PrimitiveType.Cube, new Vector3(0f, floorY - 2.0f, 0f), new Vector3(7.6f, 4.0f, 6.8f), Quaternion.identity, trimMat, true);
        VPart(house.transform, "House_Floor", PrimitiveType.Cube, new Vector3(0f, floorY, 0f), new Vector3(7.2f, 0.25f, 6.4f), Quaternion.identity, floorMat, true);

        // Tangga depan menuju pintu masuk (+Z menghadap alun-alun)
        VPart(house.transform, "House_Step_1", PrimitiveType.Cube, new Vector3(0f, floorY * 0.45f, 3.7f), new Vector3(2.8f, 0.45f, 1.1f), Quaternion.identity, trimMat, true);
        VPart(house.transform, "House_Step_2", PrimitiveType.Cube, new Vector3(0f, floorY * 0.85f, 3.25f), new Vector3(2.6f, 0.35f, 0.8f), Quaternion.identity, floorMat, true);

        // Dinding belakang, kiri, kanan, dan depan (menyisakan pintu masuk lebar 2.2m di +Z)
        float wallH = 3.6f;
        float wallMidY = floorY + wallH * 0.5f;
        VPart(house.transform, "House_Wall_Back", PrimitiveType.Cube, new Vector3(0f, wallMidY, -3.05f), new Vector3(7.2f, wallH, 0.35f), Quaternion.identity, wallMat, true);
        VPart(house.transform, "House_Wall_Left", PrimitiveType.Cube, new Vector3(-3.45f, wallMidY, 0f), new Vector3(0.35f, wallH, 6.4f), Quaternion.identity, wallMat, true);
        VPart(house.transform, "House_Wall_Right", PrimitiveType.Cube, new Vector3( 3.45f, wallMidY, 0f), new Vector3(0.35f, wallH, 6.4f), Quaternion.identity, wallMat, true);
        VPart(house.transform, "House_Wall_FrontL", PrimitiveType.Cube, new Vector3(-2.3f, wallMidY, 3.05f), new Vector3(2.5f, wallH, 0.35f), Quaternion.identity, wallMat, true);
        VPart(house.transform, "House_Wall_FrontR", PrimitiveType.Cube, new Vector3( 2.3f, wallMidY, 3.05f), new Vector3(2.5f, wallH, 0.35f), Quaternion.identity, wallMat, true);
        VPart(house.transform, "House_DoorLintel", PrimitiveType.Cube, new Vector3(0f, floorY + 3.25f, 3.05f), new Vector3(2.4f, 0.7f, 0.42f), Quaternion.identity, trimMat, true);

        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                VPart(house.transform, $"House_Corner_{sx}_{sz}", PrimitiveType.Cube,
                    new Vector3(sx * 3.55f, wallMidY, sz * 3.12f), new Vector3(0.45f, wallH + 0.2f, 0.45f), Quaternion.identity, trimMat, true);

        // Atap unik sesuai arsitektur bioma
        float roofBaseY = floorY + wallH;
        if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert)
        {
            VPart(house.transform, "House_Roof_Slab", PrimitiveType.Cube, new Vector3(0f, roofBaseY + 0.25f, 0f), new Vector3(7.9f, 0.5f, 7.1f), Quaternion.identity, roofMat, true);
            VPart(house.transform, "House_Roof_Terrace", PrimitiveType.Cube, new Vector3(0f, roofBaseY + 0.72f, 0f), new Vector3(5.6f, 0.45f, 4.8f), Quaternion.identity, wallMat, true);
            VPart(house.transform, "House_Porch_Awning", PrimitiveType.Cube, new Vector3(0f, floorY + 3.0f, 3.9f), new Vector3(3.4f, 0.18f, 1.5f), Quaternion.Euler(14f, 0f, 0f), roofMat, false);
        }
        else if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove)
        {
            VPart(house.transform, "House_Roof_Tier1", PrimitiveType.Cube, new Vector3(0f, roofBaseY + 0.28f, 0f), new Vector3(8.8f, 0.42f, 8.0f), Quaternion.identity, roofMat, true);
            VPart(house.transform, "House_Roof_Tier2", PrimitiveType.Cube, new Vector3(0f, roofBaseY + 0.95f, 0f), new Vector3(6.6f, 0.42f, 5.8f), Quaternion.identity, trimMat, true);
            VPart(house.transform, "House_Roof_Ridge", PrimitiveType.Cube, new Vector3(0f, roofBaseY + 1.55f, 0f), new Vector3(4.2f, 0.45f, 3.2f), Quaternion.identity, roofMat, true);
        }
        else
        {
            VPart(house.transform, "House_Roof_Left", PrimitiveType.Cube, new Vector3(-2.15f, roofBaseY + 0.95f, 0f), new Vector3(4.9f, 0.35f, 7.6f), Quaternion.Euler(0f, 0f, 26f), roofMat, true);
            VPart(house.transform, "House_Roof_Right", PrimitiveType.Cube, new Vector3( 2.15f, roofBaseY + 0.95f, 0f), new Vector3(4.9f, 0.35f, 7.6f), Quaternion.Euler(0f, 0f, -26f), roofMat, true);
            VPart(house.transform, "House_Roof_Beam", PrimitiveType.Cube, new Vector3(0f, roofBaseY + 1.95f, 0f), new Vector3(0.5f, 0.45f, 7.8f), Quaternion.identity, trimMat, false);
        }

        // Perabot sederhana di dalam rumah (meja kayu, tempat tidur, & lentera hangat)
        VPart(house.transform, "House_Table", PrimitiveType.Cube, new Vector3(-1.9f, floorY + 0.55f, -1.6f), new Vector3(1.4f, 0.85f, 1.0f), Quaternion.identity, trimMat, true);
        VPart(house.transform, "House_Bed", PrimitiveType.Cube, new Vector3(1.9f, floorY + 0.42f, -1.5f), new Vector3(1.3f, 0.55f, 2.2f), Quaternion.identity, roofMat, true);
        VPart(house.transform, "House_Lantern", PrimitiveType.Sphere, new Vector3(0f, roofBaseY - 0.45f, 0f), new Vector3(0.42f, 0.48f, 0.42f), Quaternion.identity, glowMat, false);

        var hLightGo = new GameObject("House_Light");
        hLightGo.transform.SetParent(house.transform, false);
        hLightGo.transform.localPosition = new Vector3(0f, roofBaseY - 0.7f, 0f);
        var hLight = hLightGo.AddComponent<Light>();
        hLight.type = LightType.Point;
        hLight.color = glowCol;
        hLight.range = 12f;
        hLight.intensity = 1.9f;
        hLight.shadows = LightShadows.None;
    }

    private static void VPart(Transform parent, string name, PrimitiveType type,
        Vector3 lp, Vector3 ls, Quaternion lr, Material mat, bool keepCol)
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
        if (col != null && !keepCol) Destroy(col);
    }

    private static Material MakeVillageMat(Shader sh, string name, Color col, float smooth, bool emissive = false)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 2.6f);
        }
        return m;
    }

    private static bool TryFindSettlementAnchor(
        Eldara.SmoothMinecraftWorldGenerator.BiomeKind targetBiome,
        Vector2[] candidates,
        out Vector2 foundAnchor)
    {
        foundAnchor = Vector2.zero;
        for (int i = 0; i < candidates.Length; i++)
        {
            Vector2 c = candidates[i];
            if (IsValidVillagerPoint(targetBiome, c.x, c.y))
            {
                foundAnchor = c;
                return true;
            }
        }

        Vector2 origin = candidates.Length > 0 ? candidates[0] : Vector2.zero;
        for (float r = 18f; r <= 120f; r += 18f)
        {
            for (int a = 0; a < 12; a++)
            {
                float ang = (a / 12f) * Mathf.PI * 2f;
                float x = origin.x + Mathf.Cos(ang) * r;
                float z = origin.y + Mathf.Sin(ang) * r;
                if (IsValidVillagerPoint(targetBiome, x, z))
                {
                    foundAnchor = new Vector2(x, z);
                    return true;
                }
            }
        }
        return false;
    }

    private static bool TryFindVillagerSpot(
        Eldara.SmoothMinecraftWorldGenerator.BiomeKind targetBiome,
        Vector2 anchor, int index, int total, out Vector3 worldPos)
    {
        worldPos = Vector3.zero;
        float baseAng = (index / (float)Mathf.Max(1, total)) * Mathf.PI * 2f;

        for (int attempt = 0; attempt < 10; attempt++)
        {
            float ang = baseAng + attempt * 0.45f;
            float dist = 4.5f + (index % 3) * 2.6f + attempt * 1.4f;
            float wx = anchor.x + Mathf.Cos(ang) * dist;
            float wz = anchor.y + Mathf.Sin(ang) * dist;

            if (!IsValidVillagerPoint(targetBiome, wx, wz)) continue;
            float wy = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(wx, wz);
            worldPos = new Vector3(wx, wy + 0.05f, wz);
            return true;
        }
        return false;
    }

    private static bool IsValidVillagerPoint(Eldara.SmoothMinecraftWorldGenerator.BiomeKind targetBiome, float x, float z)
    {
        if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != targetBiome) return false;
        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 8f)) return false;
        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(x, z, 14f)) return false;

        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float h, out Vector3 normal);
        if (h < 1.2f || normal.y < 0.65f) return false;
        return true;
    }

    private static void ApplySubtleBiomeAccent(GameObject npcGo, Color accent)
    {
        var rends = npcGo.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            var r = rends[i];
            if (r == null || r.sharedMaterial == null) continue;
            string nm = r.gameObject.name.ToLowerInvariant();
            if (nm.Contains("cape") || nm.Contains("cloak") || nm.Contains("hat") || nm.Contains("scarf") || nm.Contains("apron"))
            {
                var mat = new Material(r.sharedMaterial);
                Color baseCol = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
                Color tinted = Color.Lerp(baseCol, accent, 0.55f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tinted);
                mat.color = tinted;
                r.sharedMaterial = mat;
            }
        }
    }
}

/// <summary>
/// Perilaku jalan santai, animasi langkah prosedural, &amp; interaksi [E] untuk Villager Bioma.
/// </summary>
public class BiomeVillagerActor : Interactable
{
    private string villagerName;
    private string roleTitle;
    private Eldara.SmoothMinecraftWorldGenerator.BiomeKind homeBiome;
    private Vector3 homePos;
    private Vector3 walkTarget;
    private string[] dialogueLines;
    private string giftItemId;
    private int giftQty;
    private int lineIndex;

    private Transform playerTr;
    private Transform visualRoot;
    private Transform torsoTr;
    private Transform headTr;
    private Transform leftArm;
    private Transform rightArm;
    private Transform leftLeg;
    private Transform rightLeg;

    private float waitTimer;
    private float gaitPhase;
    private float breathPhase;
    private float currentSpeed;

    private string GiftPrefKey
    {
        get
        {
            string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
                ? EldaraWorldStore.ActiveWorld.id
                : "default";
            return $"Eldara_BiomeVillagerGift_{wid}_{villagerName}";
        }
    }

    public void Configure(
        string vName, string vRole,
        Eldara.SmoothMinecraftWorldGenerator.BiomeKind biome,
        Vector3 origin, string[] lines, string giftId, int giftAmount)
    {
        villagerName = vName;
        roleTitle = vRole;
        homeBiome = biome;
        homePos = origin;
        walkTarget = origin;
        dialogueLines = lines;
        giftItemId = giftId;
        giftQty = giftAmount;
        waitTimer = Random.Range(1.2f, 4.0f);
        breathPhase = Random.Range(0f, Mathf.PI * 2f);
        prompt = $"[E] Bicara dengan {villagerName} ({roleTitle})";

        CacheRigParts();
    }

    private void CacheRigParts()
    {
        visualRoot = transform.Find("Visual");
        Transform searchRoot = visualRoot != null ? visualRoot : transform;
        foreach (Transform t in searchRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (torsoTr == null && n == "torso") torsoTr = t;
            else if (headTr == null && n == "head") headTr = t;
            else if (leftArm == null && (n == "leftarm" || n == "l_arm")) leftArm = t;
            else if (rightArm == null && (n == "rightarm" || n == "r_arm")) rightArm = t;
            else if (leftLeg == null && (n == "leftleg" || n == "l_leg")) leftLeg = t;
            else if (rightLeg == null && (n == "rightleg" || n == "r_leg")) rightLeg = t;
        }
    }

    public override void Interact(PlayerController player)
    {
        if (dialogueLines == null || dialogueLines.Length == 0) return;

        if (player != null)
        {
            Vector3 toP = player.transform.position - transform.position;
            toP.y = 0f;
            if (toP.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(toP.normalized, Vector3.up);
        }

        string line = dialogueLines[lineIndex % dialogueLines.Length];
        lineIndex++;

        string giftNote = "";
        if (!string.IsNullOrEmpty(giftItemId) && giftQty > 0 && PlayerPrefs.GetInt(GiftPrefKey, 0) == 0 && Inventory.Instance != null)
        {
            PlayerPrefs.SetInt(GiftPrefKey, 1);
            PlayerPrefs.Save();
            Inventory.Instance.Add(giftItemId, giftQty, showToast: false);
            var def = ItemDatabase.Get(giftItemId);
            string itemName = def != null ? def.name : giftItemId;
            giftNote = $"  <color=#68FF8A>(Hadiah: +{giftQty} {itemName})</color>";
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.6f);
        }

        InventoryUI.ShowToast($"<color=#FFD166>{villagerName} ({roleTitle}):</color> \"{line}\"{giftNote}");
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }

        if (playerTr != null && (playerTr.position - transform.position).sqrMagnitude > 95f * 95f)
            return;

        bool nearPlayer = false;
        if (playerTr != null)
        {
            Vector3 toP = playerTr.position - transform.position;
            toP.y = 0f;
            if (toP.sqrMagnitude < 4.2f * 4.2f)
            {
                nearPlayer = true;
                currentSpeed = Mathf.Lerp(currentSpeed, 0f, dt * 6f);
                if (toP.sqrMagnitude > 0.05f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toP.normalized), dt * 5f);
            }
        }

        if (!nearPlayer)
        {
            if (waitTimer > 0f)
            {
                waitTimer -= dt;
                currentSpeed = Mathf.Lerp(currentSpeed, 0f, dt * 6f);
            }
            else
            {
                Vector3 toTarget = walkTarget - transform.position;
                toTarget.y = 0f;
                if (toTarget.magnitude < 0.8f)
                {
                    PickNewWanderTarget();
                    waitTimer = Random.Range(2.2f, 5.5f);
                    currentSpeed = 0f;
                }
                else
                {
                    Vector3 dir = toTarget.normalized;
                    currentSpeed = Mathf.Lerp(currentSpeed, 1.55f, dt * 5f);
                    Vector3 nextPos = transform.position + dir * (currentSpeed * dt);

                    if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(nextPos.x, nextPos.z) == homeBiome &&
                        !Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(nextPos.x, nextPos.z, 6f))
                    {
                        nextPos.y = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(nextPos.x, nextPos.z) + 0.04f;
                        transform.position = nextPos;
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6f);
                    }
                    else
                    {
                        PickNewWanderTarget();
                        waitTimer = 1.5f;
                    }
                }
            }
        }

        AnimateRig(dt);
    }

    private void PickNewWanderTarget()
    {
        for (int i = 0; i < 6; i++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float rad = Random.Range(3.0f, 10.0f);
            float wx = homePos.x + Mathf.Cos(ang) * rad;
            float wz = homePos.z + Mathf.Sin(ang) * rad;
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) == homeBiome &&
                !Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 7f))
            {
                walkTarget = new Vector3(wx, homePos.y, wz);
                return;
            }
        }
        walkTarget = homePos;
    }

    private void AnimateRig(float dt)
    {
        breathPhase += dt * 2.2f;
        if (currentSpeed > 0.05f) gaitPhase += dt * currentSpeed * 3.6f;

        float walkAmt = Mathf.Clamp01(currentSpeed / 1.55f);
        float swing = Mathf.Sin(gaitPhase) * 26f * walkAmt;

        if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
        if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-swing * 0.7f, 0f, 0f);
        if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.7f, 0f, 0f);
        if (headTr != null) headTr.localRotation = Quaternion.Euler(Mathf.Sin(breathPhase) * 2.5f, Mathf.Sin(breathPhase * 0.6f) * 5f, 0f);
    }
}
