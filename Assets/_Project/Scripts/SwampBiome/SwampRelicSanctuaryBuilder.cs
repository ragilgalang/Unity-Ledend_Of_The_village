using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Membangun Kuil Suci Relic Rawa Purba HD ("Swamp_RelicSanctuary_HD") jauh di pedalaman
/// map portal SwampBiome (~176m dari Portal Kembali), lengkap dengan:
/// - Arsitektur katedral rawa oktagonal 2 tingkat + tangga batu pahat menghadap portal
/// - 8 pilar batu ukir berlumut dengan sulur akar melilit & 8 rusuk kubah lengkung bermahkota oculus
/// - Material PBR 512px prosedural (Albedo + Normal Map batu pahat berlumut, basalt gelap, perunggu kuno)
/// - Altar pusat berisi Relic Rawa HD interaktif (bisa diambil dengan [E] -> masuk Inventory "relic_swamp")
/// - 6 Tugu Batu Lentera penunjuk arah samar di antara kabut rawa dari area portal menuju kuil
/// </summary>
public static class SwampRelicSanctuaryBuilder
{
    public static readonly Vector2 SanctuaryPosXZ = new Vector2(95f, -135f);
    public const float SanctuaryClearRadius = 24f;
    public const float SanctuaryFloorY = 0.65f;

    public static void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Object.Destroy(obj);
        else Object.DestroyImmediate(obj);
    }

    public static void BuildInSwamp(Transform parent, SwampBiomeGenerator gen)
    {
        if (parent == null || gen == null) return;

        var root = new GameObject("Swamp_RelicSanctuary_HD").transform;
        root.SetParent(parent, false);

        Vector3 center = new Vector3(SanctuaryPosXZ.x, SanctuaryFloorY, SanctuaryPosXZ.y);
        root.position = center;

        // Arahkan pintu masuk kuil menghadap ke arah Portal Kembali (-2, 12.5)
        Vector3 toPortal = new Vector3(-2f - SanctuaryPosXZ.x, 0f, 12.5f - SanctuaryPosXZ.y).normalized;
        float yaw = Mathf.Atan2(toPortal.x, toPortal.z) * Mathf.Rad2Deg;
        root.rotation = Quaternion.Euler(0f, yaw, 0f);

        var mats = CreateMaterials();

        // 1. Pelataran Oktagonal 2 Tingkat (solid + collider akurat)
        Mesh octBase = BuildOctagonPrism(14.5f, 1.4f, 0.55f);
        var baseGo = MakeMeshObj(root, "Sanctuary_BaseDeck", octBase, mats.darkBasalt, true, true);
        baseGo.transform.localPosition = new Vector3(0f, -0.7f, 0f);

        Mesh octFloor = BuildOctagonPrism(12.2f, 0.42f, 0.45f);
        var floorGo = MakeMeshObj(root, "Sanctuary_InnerFloor", octFloor, mats.mossStone, true, true);
        floorGo.transform.localPosition = new Vector3(0f, 0.68f, 0f);

        // Cincin ukiran rune bercahaya tertanam di lantai
        BuildFloorRuneRing(root, 4.6f, 0.16f, 0.91f, 16, mats.tealRune);
        BuildFloorRuneRing(root, 8.8f, 0.14f, 0.91f, 24, mats.bronze);

        // 2. Tangga Batu Pahat Lebar di Sisi Depan (+Z menghadap portal)
        for (int s = 0; s < 4; s++)
        {
            float w = 7.4f - s * 0.42f;
            float y = -0.35f + s * 0.34f;
            float z = 14.9f - s * 0.88f;
            var step = MakeBox(root, $"Entry_Step_{s}", new Vector3(0f, y, z), new Vector3(w, 0.36f, 0.96f), Quaternion.identity, mats.mossStone, true);
            step.isStatic = false;
        }
        // Dinding pipi tangga + 2 Anglo Obor Api Toska di depan pintu masuk
        for (int side = -1; side <= 1; side += 2)
        {
            MakeBox(root, $"Entry_Cheek_{side}", new Vector3(side * 3.9f, 0.45f, 13.6f), new Vector3(0.75f, 1.75f, 4.2f), Quaternion.identity, mats.darkBasalt, true);
            BuildBrazier(root, $"Entry_Brazier_{side}", new Vector3(side * 4.1f, 1.35f, 15.1f), mats);
        }

        // 3. 8 Pilar Batu Berukir Tinggi + 8 Rusuk Kubah Lengkung Katedral Rawa + Dinding Samping
        const float pillarRingR = 10.6f;
        const float pillarH = 9.2f;
        const float domeTopY = 14.8f;
        const float oculusR = 2.6f;

        Mesh flutedPillar = BuildFlutedPillarMesh(0.74f, 0.58f, pillarH, 12);
        for (int i = 0; i < 8; i++)
        {
            // Sudut 0 menghadap +Z (pintu masuk di antara pilar 0 & 7 -> geser +22.5 derajat agar pintu tepat di depan!)
            float deg = i * 45f + 22.5f;
            float rad = deg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 pBase = dir * pillarRingR + Vector3.up * 0.88f;

            // Alas & kapital pilar
            MakeBox(root, $"Pillar_Plinth_{i}", pBase + Vector3.up * 0.45f, new Vector3(2.05f, 0.9f, 2.05f), Quaternion.Euler(0f, deg, 0f), mats.darkBasalt, true);
            var pil = MakeMeshObj(root, $"Pillar_Shaft_{i}", flutedPillar, mats.mossStone, true, true);
            pil.transform.localPosition = pBase + Vector3.up * 0.85f;
            pil.transform.localRotation = Quaternion.Euler(0f, deg, 0f);

            MakeBox(root, $"Pillar_Cap_{i}", pBase + Vector3.up * (pillarH + 0.95f), new Vector3(2.15f, 0.72f, 2.15f), Quaternion.Euler(0f, deg, 0f), mats.darkBasalt, true);
            // Cincin rune di leher pilar
            MakeBox(root, $"Pillar_RuneBand_{i}", pBase + Vector3.up * (pillarH + 0.42f), new Vector3(1.52f, 0.16f, 1.52f), Quaternion.Euler(0f, deg, 0f), mats.tealRune, false);

            // Sulur akar melilit pilar
            BuildPillarVine(root, pBase + Vector3.up * 0.8f, pillarH * 0.88f, 0.72f, i * 1.7f, mats.vine);

            // Rusuk Kubah Lengkung dari puncak pilar menuju cincin oculus di atas altar
            Vector3 ribStart = dir * pillarRingR + Vector3.up * (pillarH + 1.8f);
            Vector3 ribMid = dir * (pillarRingR * 0.62f) + Vector3.up * (domeTopY + 0.65f);
            Vector3 ribEnd = dir * oculusR + Vector3.up * domeTopY;
            Mesh ribMesh = BuildCurvedBeam(ribStart, ribMid, ribEnd, 0.48f, 0.34f, 10, 12);
            MakeMeshObj(root, $"Dome_Rib_{i}", ribMesh, mats.darkBasalt, true, false);

            // Dinding lengkung terbuka antar pilar (sisi depan i=7 -> 0 dibiarkan terbuka sebagai pintu gerbang utama!)
            int next = (i + 1) % 8;
            float nextDeg = next * 45f + 22.5f;
            float nextRad = nextDeg * Mathf.Deg2Rad;
            Vector3 nextDir = new Vector3(Mathf.Sin(nextRad), 0f, Mathf.Cos(nextRad));
            Vector3 midPos = (dir + nextDir) * 0.5f * pillarRingR;
            float span = Vector3.Distance(dir * pillarRingR, nextDir * pillarRingR);
            float midYaw = Mathf.Atan2(midPos.x, midPos.z) * Mathf.Rad2Deg;

            // Balok ambang atas menyambung semua pilar membentuk mahkota segi delapan
            MakeBox(root, $"Crown_Lintels_{i}", midPos + Vector3.up * (pillarH + 1.95f),
                new Vector3(span + 0.4f, 0.85f, 1.25f), Quaternion.Euler(0f, midYaw, 0f), mats.mossStone, false);
            MakeBox(root, $"Crown_Trim_{i}", midPos + Vector3.up * (pillarH + 2.48f),
                new Vector3(span + 0.7f, 0.32f, 1.65f), Quaternion.Euler(0f, midYaw, 0f), mats.darkBasalt, false);

            if (i != 7) // 7 sisi lain diberi tembok rendah + jendela kuil agar terasa megah tapi kabut tetap masuk
            {
                MakeBox(root, $"LowWall_{i}", midPos + Vector3.up * 2.15f,
                    new Vector3(span - 1.2f, 2.5f, 0.85f), Quaternion.Euler(0f, midYaw, 0f), mats.mossStone, true);
                MakeBox(root, $"WallCap_{i}", midPos + Vector3.up * 3.50f,
                    new Vector3(span - 0.9f, 0.28f, 1.10f), Quaternion.Euler(0f, midYaw, 0f), mats.darkBasalt, true);

                // Relung lentera bercahaya di 3 sisi belakang utama
                if (i == 1 || i == 3 || i == 5)
                    BuildBrazier(root, $"Inner_Brazier_{i}", midPos * 0.84f + Vector3.up * 0.90f, mats);
            }
            else
            {
                // Gerbang depan megah dengan ukiran puncak mahkota rune
                MakeBox(root, "Gate_ArchRune", midPos + Vector3.up * (pillarH + 1.95f),
                    new Vector3(span * 0.65f, 0.28f, 1.38f), Quaternion.Euler(0f, midYaw, 0f), mats.tealRune, false);
                MakeBox(root, "Gate_Keystone", midPos + Vector3.up * (pillarH + 2.85f),
                    new Vector3(1.6f, 1.25f, 1.6f), Quaternion.Euler(0f, midYaw, 45f), mats.bronze, false);
            }
        }

        // 4. Mahkota Cincin Oculus di Puncak Kubah + Berkas Cahaya Turun ke Altar
        BuildFloorRuneRing(root, oculusR, 0.45f, domeTopY, 16, mats.bronze);
        BuildFloorRuneRing(root, oculusR - 0.22f, 0.16f, domeTopY - 0.12f, 16, mats.tealRune);

        var beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beamGo.name = "Sanctuary_LightBeam";
        beamGo.transform.SetParent(root, false);
        beamGo.transform.localPosition = new Vector3(0f, 8.2f, 0f);
        beamGo.transform.localScale = new Vector3(3.1f, 6.8f, 3.1f);
        SafeDestroy(beamGo.GetComponent<Collider>());
        var beamMr = beamGo.GetComponent<MeshRenderer>();
        beamMr.sharedMaterial = mats.lightBeam;
        beamMr.shadowCastingMode = ShadowCastingMode.Off;

        // 5. Altar Pusat 3 Tingkat + Relic Rawa Purba Interaktif
        Mesh altarStep1 = BuildOctagonPrism(3.2f, 0.42f, 0.25f);
        MakeMeshObj(root, "Altar_Tier1", altarStep1, mats.darkBasalt, true, true).transform.localPosition = new Vector3(0f, 0.90f, 0f);

        Mesh altarStep2 = BuildOctagonPrism(2.15f, 0.46f, 0.2f);
        MakeMeshObj(root, "Altar_Tier2", altarStep2, mats.mossStone, true, true).transform.localPosition = new Vector3(0f, 1.30f, 0f);

        Mesh pedestal = BuildOctagonPrism(1.05f, 1.15f, 0.15f);
        MakeMeshObj(root, "Altar_Pedestal", pedestal, mats.darkBasalt, true, true).transform.localPosition = new Vector3(0f, 1.72f, 0f);
        MakeBox(root, "Altar_BronzePlate", new Vector3(0f, 2.92f, 0f), new Vector3(1.55f, 0.14f, 1.55f), Quaternion.Euler(0f, 22.5f, 0f), mats.bronze, false);

        var relicGo = new GameObject("SwampRelic_AltarPickup");
        relicGo.transform.SetParent(root, false);
        relicGo.transform.localPosition = new Vector3(0f, 3.85f, 0f);
        var pickup = relicGo.AddComponent<SwampRelicAltarPickup>();
        pickup.Initialize(mats.relicCrystal, mats.tealRune, mats.bronze);

        // 6. 6 Tugu Batu Lentera Penunjuk Jalan Samar dari Portal (-2, 12.5) Menuju Kuil (95, -135)
        BuildWayfinderStones(parent, gen, mats);

        // 7. Node Tambang di Dalam Portal Swamp: 24 Emerald Ore + 42 Batu Tambang Rawa (bisa ditambang & respawn!)
        BuildSwampMiningNodes(parent, gen, mats);

        // 8. Mob Jahat Pelindung Relic Rawa (1 Tetua Rawa Mini-Boss + 4 Penjaga Lumut Rawa)
        if (Application.isPlaying && !EldaraWorldStore.IsPeacefulMode)
            SpawnSanctuaryGuardians(root, gen);
    }

    private static void BuildSwampMiningNodes(Transform parent, SwampBiomeGenerator gen, SanctuaryMatPack mats)
    {
        var nodesRoot = new GameObject("Swamp_MiningNodes").transform;
        nodesRoot.SetParent(parent, false);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material emeraldMat = MakePbr(lit, "M_SwampNode_EmeraldOre",
            new Color(0.14f, 0.92f, 0.44f), 0.92f, 0.25f, null, null, new Color(0.10f, 0.78f, 0.36f) * 0.65f);
        Material diamondMat = MakePbr(lit, "M_SwampNode_DiamondOre",
            new Color(0.30f, 0.92f, 1.00f), 0.95f, 0.30f, null, null, new Color(0.22f, 0.85f, 1.00f) * 0.70f);
        Material lapisMat = MakePbr(lit, "M_SwampNode_LapisOre",
            new Color(0.16f, 0.38f, 0.96f), 0.85f, 0.22f, null, null, new Color(0.12f, 0.32f, 0.90f) * 0.50f);

        var rng = new System.Random(260521);
        var used = new List<Vector2>(120);
        float lim = gen.worldSize * 0.42f;

        Vector3[] nuggetOffsets =
        {
            new Vector3( 0.62f, 0.92f,  0.42f),
            new Vector3(-0.55f, 0.96f,  0.38f),
            new Vector3( 0.15f, 1.22f, -0.25f),
            new Vector3( 0.78f, 0.64f, -0.45f),
            new Vector3(-0.72f, 0.66f, -0.32f),
            new Vector3( 0.05f, 0.78f,  0.78f)
        };

        // 58x Emerald Ore, 40x Diamond Ore, 50x Lapis Lazuli Ore, & 85x Batu Tambang Rawa (melimpah di 480m x 480m!)
        int emPlaced = 0, diaPlaced = 0, lapPlaced = 0, stPlaced = 0;
        for (int attempt = 0; attempt < 3600 && (emPlaced < 58 || diaPlaced < 40 || lapPlaced < 50 || stPlaced < 85); attempt++)
        {
            float wx = (float)(rng.NextDouble() * 2.0 - 1.0) * lim;
            float wz = (float)(rng.NextDouble() * 2.0 - 1.0) * lim;
            if (wx * wx + wz * wz < 16f * 16f) continue; // jaga area spawn/portal tetap lapang
            float sdx = wx - SanctuaryPosXZ.x, sdz = wz - SanctuaryPosXZ.y;
            if (sdx * sdx + sdz * sdz < 25f * 25f) continue; // jaga pelataran Kuil Relic Rawa

            float wy = gen.Height(wx, wz);
            if (wy < 0.16f) continue; // hanya di daratan rawa di atas air

            bool tooClose = false;
            for (int u = 0; u < used.Count; u++)
                if ((used[u] - new Vector2(wx, wz)).sqrMagnitude < 8.5f * 8.5f) { tooClose = true; break; }
            if (tooClose) continue;

            used.Add(new Vector2(wx, wz));
            int kind; // 0 = stone, 1 = emerald, 2 = diamond, 3 = lapis
            if (diaPlaced < 40 && attempt % 5 == 0) kind = 2;
            else if (lapPlaced < 50 && attempt % 4 == 1) kind = 3;
            else if (emPlaced < 58 && attempt % 3 == 2) kind = 1;
            else if (stPlaced < 85) kind = 0;
            else if (emPlaced < 58) kind = 1;
            else if (lapPlaced < 50) kind = 3;
            else kind = 2;

            float yaw = (float)rng.NextDouble() * 360f;
            float s = 1.02f + (float)rng.NextDouble() * 0.42f;
            string nodeName = kind switch
            {
                1 => $"Swamp_EmeraldOre_Vein_{emPlaced:D2}",
                2 => $"Swamp_DiamondOre_Vein_{diaPlaced:D2}",
                3 => $"Swamp_LapisOre_Vein_{lapPlaced:D2}",
                _ => $"Swamp_Stone_Boulder_{stPlaced:D2}"
            };

            var node = new GameObject(nodeName);
            node.transform.SetParent(nodesRoot, false);
            node.transform.position = new Vector3(wx, wy, wz);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            MakeSubSphere(node.transform, "Rock_Main", new Vector3(0f, 0.58f * s, 0f), new Vector3(2.1f * s, 1.42f * s, 1.9f * s), Quaternion.Euler(5f, 10f, -4f), mats.darkBasalt);
            MakeSubSphere(node.transform, "Rock_Side", new Vector3(-0.78f * s, 0.36f * s, 0.40f * s), new Vector3(1.22f * s, 0.90f * s, 1.12f * s), Quaternion.identity, mats.mossStone);

            if (kind != 0)
            {
                Material oreMat = kind == 1 ? emeraldMat : (kind == 2 ? diamondMat : lapisMat);
                for (int n = 0; n < nuggetOffsets.Length; n++)
                {
                    float ns = (0.34f + (n % 2) * 0.11f) * s;
                    MakeBox(node.transform, "Ore_Crystal_" + n, nuggetOffsets[n] * s,
                        new Vector3(ns, ns * 1.05f, ns * 0.92f), Quaternion.Euler(n * 29f, n * 43f, n * 17f), oreMat, false);
                }
                if (kind == 1) emPlaced++;
                else if (kind == 2) diaPlaced++;
                else lapPlaced++;
            }
            else
            {
                MakeSubSphere(node.transform, "Rock_SideB", new Vector3(0.82f * s, 0.32f * s, -0.35f * s), new Vector3(1.12f * s, 0.80f * s, 1.18f * s), Quaternion.identity, mats.mossStone);
                stPlaced++;
            }

            var col = node.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.58f * s, 0f);
            col.radius = 1.28f * s;
        }
    }

    private static void MakeSubSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        SafeDestroy(g.GetComponent<Collider>());
    }

    private static void SpawnSanctuaryGuardians(Transform sanctuaryRoot, SwampBiomeGenerator gen)
    {
        var guardRoot = new GameObject("SwampSanctuary_Guardians").transform;
        guardRoot.SetParent(sanctuaryRoot, false);

        // Tempatkan seluruh 5 penjaga DI LUAR perimeter bangunan Kuil (radius 14.5m - 17m) agar berkeliling di sekitar bangunan, bukan di dalam!
        SwampWardenRole[] roles =
        {
            SwampWardenRole.ElderWarden,
            SwampWardenRole.Stalker,
            SwampWardenRole.Stalker,
            SwampWardenRole.Stalker,
            SwampWardenRole.Stalker
        };

        Vector3 center = sanctuaryRoot.position;
        float baseYaw = sanctuaryRoot.rotation.eulerAngles.y;
        for (int i = 0; i < roles.Length; i++)
        {
            float ang = (i / (float)roles.Length) * Mathf.PI * 2f;
            float rad = (i == 0) ? 14.8f : 16.5f;
            float wx = center.x + Mathf.Cos(ang) * rad;
            float wz = center.z + Mathf.Sin(ang) * rad;
            float wy = gen != null ? Mathf.Max(0.1f, gen.Height(wx, wz)) : center.y;
            Vector3 worldPos = new Vector3(wx, wy, wz);
            SwampBogWardenAI.SpawnSingle(roles[i], i, worldPos, baseYaw, guardRoot, gen, sanctuaryOrbitCenter: center, orbitRad: rad);
        }

        // Pasang spawner mob rawa liar di seluruh peta SwampBiome (bukan hanya di sekitar Kuil Relic!)
        if (sanctuaryRoot.GetComponent<SwampBiomeWildMobSpawner>() == null)
        {
            var spawner = sanctuaryRoot.gameObject.AddComponent<SwampBiomeWildMobSpawner>();
            spawner.swampGen = gen;
            spawner.sanctuaryCenter = center;
        }
    }

    private static void BuildWayfinderStones(Transform parent, SwampBiomeGenerator gen, SanctuaryMatPack mats)
    {
        var pathRoot = new GameObject("Swamp_WayfinderStones").transform;
        pathRoot.SetParent(parent, false);

        Vector2 start = new Vector2(4f, -10f);
        Vector2 end = SanctuaryPosXZ - new Vector2(SanctuaryPosXZ.x + 2f, SanctuaryPosXZ.y - 12.5f).normalized * 22f;
        const int count = 6;
        for (int i = 0; i < count; i++)
        {
            float t = (i + 1f) / (count + 1f);
            Vector2 p = Vector2.Lerp(start, end, t);
            // Berkelok halus alami mengikuti jalur rawa
            float sideOff = Mathf.Sin(t * Mathf.PI * 2.5f) * 9.5f;
            p.x += sideOff;
            float y = Mathf.Max(0.15f, gen.Height(p.x, p.y));

            var stone = new GameObject($"Wayfinder_Lantern_{i}").transform;
            stone.SetParent(pathRoot, false);
            stone.position = new Vector3(p.x, y, p.y);
            stone.rotation = Quaternion.Euler(0f, i * 52f, 0f);

            MakeBox(stone, "Base", new Vector3(0f, 0.35f, 0f), new Vector3(0.95f, 0.7f, 0.95f), Quaternion.identity, mats.darkBasalt, true);
            MakeBox(stone, "Shaft", new Vector3(0f, 1.35f, 0f), new Vector3(0.58f, 1.45f, 0.58f), Quaternion.identity, mats.mossStone, true);
            MakeBox(stone, "RuneCore", new Vector3(0f, 2.25f, 0f), new Vector3(0.36f, 0.42f, 0.36f), Quaternion.Euler(0f, 45f, 0f), mats.tealRune, false);
            MakeBox(stone, "Cap", new Vector3(0f, 2.62f, 0f), new Vector3(0.88f, 0.28f, 0.88f), Quaternion.identity, mats.darkBasalt, false);

            var lGo = new GameObject("WayfinderLight");
            lGo.transform.SetParent(stone, false);
            lGo.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.18f, 0.94f, 0.78f);
            l.intensity = 2.1f;
            l.range = 11f;
            l.shadows = LightShadows.None;
            lGo.AddComponent<LightFlicker>().amplitude = 0.14f;
        }
    }

    private static void BuildBrazier(Transform parent, string name, Vector3 localPos, SanctuaryMatPack mats)
    {
        var g = new GameObject(name).transform;
        g.SetParent(parent, false);
        g.localPosition = localPos;

        MakeBox(g, "Stand", new Vector3(0f, 0.45f, 0f), new Vector3(0.82f, 0.90f, 0.82f), Quaternion.identity, mats.darkBasalt, true);
        MakeBox(g, "Bowl", new Vector3(0f, 1.05f, 0f), new Vector3(1.12f, 0.36f, 1.12f), Quaternion.Euler(0f, 45f, 0f), mats.bronze, false);

        var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "Flame";
        flame.transform.SetParent(g, false);
        flame.transform.localPosition = new Vector3(0f, 1.42f, 0f);
        flame.transform.localScale = new Vector3(0.55f, 0.82f, 0.55f);
        SafeDestroy(flame.GetComponent<Collider>());
        flame.GetComponent<MeshRenderer>().sharedMaterial = mats.tealRune;

        var lGo = new GameObject("BrazierLight");
        lGo.transform.SetParent(g, false);
        lGo.transform.localPosition = new Vector3(0f, 1.75f, 0f);
        var l = lGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.20f, 0.95f, 0.78f);
        l.intensity = 3.2f;
        l.range = 16f;
        l.shadows = LightShadows.None;
        lGo.AddComponent<LightFlicker>().amplitude = 0.18f;
    }

    private static void BuildFloorRuneRing(Transform parent, float radius, float thickness, float y, int segs, Material mat)
    {
        float segLen = (2f * Mathf.PI * radius / segs) * 1.06f;
        for (int i = 0; i < segs; i++)
        {
            float a = i / (float)segs * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
            MakeBox(parent, $"Ring_{radius:F0}_{i}", p, new Vector3(segLen, thickness * 0.45f, thickness),
                Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), mat, false);
        }
    }

    private static void BuildPillarVine(Transform parent, Vector3 basePos, float height, float radius, float phase, Material mat)
    {
        const int steps = 14;
        Vector3 prev = basePos + new Vector3(Mathf.Cos(phase) * radius, 0f, Mathf.Sin(phase) * radius);
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            float ang = phase + t * Mathf.PI * 3.4f;
            float r = radius * (1.03f - 0.12f * t);
            Vector3 cur = basePos + new Vector3(Mathf.Cos(ang) * r, t * height, Mathf.Sin(ang) * r);
            Vector3 diff = cur - prev;
            float len = diff.magnitude;
            if (len > 0.02f)
            {
                var seg = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                seg.name = "PillarVine";
                seg.transform.SetParent(parent, false);
                seg.transform.localPosition = (prev + cur) * 0.5f;
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, diff / len);
                seg.transform.localScale = new Vector3(0.11f, len * 0.55f, 0.11f);
                SwampRelicSanctuaryBuilder.SafeDestroy(seg.GetComponent<Collider>());
                seg.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            prev = cur;
        }
    }

    // ------------------------------------------------------------------ Mesh Prosedural HD

    private static Mesh BuildOctagonPrism(float radius, float height, float bevel)
    {
        const int sides = 8;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        float rTop = Mathf.Max(0.2f, radius - bevel);
        // Tutup atas
        int topCenter = verts.Count;
        verts.Add(new Vector3(0f, height, 0f));
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= sides; i++)
        {
            float a = (i % sides) * 45f * Mathf.Deg2Rad + 22.5f * Mathf.Deg2Rad;
            verts.Add(new Vector3(Mathf.Sin(a) * rTop, height, Mathf.Cos(a) * rTop));
            uvs.Add(new Vector2(0.5f + Mathf.Sin(a) * 0.5f * (rTop / 4f), 0.5f + Mathf.Cos(a) * 0.5f * (rTop / 4f)));
        }
        for (int i = 0; i < sides; i++)
        {
            tris.Add(topCenter); tris.Add(topCenter + 1 + i); tris.Add(topCenter + 2 + i);
        }

        // Sisi samping miring halus (bevel)
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * 45f * Mathf.Deg2Rad + 22.5f * Mathf.Deg2Rad;
            float a1 = (i + 1) * 45f * Mathf.Deg2Rad + 22.5f * Mathf.Deg2Rad;
            Vector3 b0 = new Vector3(Mathf.Sin(a0) * radius, 0f, Mathf.Cos(a0) * radius);
            Vector3 b1 = new Vector3(Mathf.Sin(a1) * radius, 0f, Mathf.Cos(a1) * radius);
            Vector3 t0 = new Vector3(Mathf.Sin(a0) * rTop, height, Mathf.Cos(a0) * rTop);
            Vector3 t1 = new Vector3(Mathf.Sin(a1) * rTop, height, Mathf.Cos(a1) * rTop);
            int v = verts.Count;
            verts.Add(b0); verts.Add(t0); verts.Add(t1); verts.Add(b1);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, height * 0.4f));
            uvs.Add(new Vector2(radius * 0.35f, height * 0.4f)); uvs.Add(new Vector2(radius * 0.35f, 0f));
            tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
        }

        var mesh = new Mesh { name = "OctagonPrism" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildFlutedPillarMesh(float rBot, float rTop, float height, int flutes)
    {
        int radial = flutes * 2;
        const int segs = 10;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int s = 0; s <= segs; s++)
        {
            float f = s / (float)segs;
            float baseR = Mathf.Lerp(rBot, rTop, f);
            for (int i = 0; i <= radial; i++)
            {
                float a = i / (float)radial * Mathf.PI * 2f;
                float flute = (i % 2 == 0) ? 1.0f : 0.91f;
                float r = baseR * flute;
                verts.Add(new Vector3(Mathf.Cos(a) * r, f * height, Mathf.Sin(a) * r));
                uvs.Add(new Vector2(i / (float)radial * 2f, f * height * 0.35f));
            }
        }
        int ring = radial + 1;
        for (int s = 0; s < segs; s++)
        {
            for (int i = 0; i < radial; i++)
            {
                int v = s * ring + i;
                tris.Add(v); tris.Add(v + ring); tris.Add(v + ring + 1);
                tris.Add(v); tris.Add(v + ring + 1); tris.Add(v + 1);
            }
        }

        var mesh = new Mesh { name = "FlutedPillar" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildCurvedBeam(Vector3 a, Vector3 b, Vector3 c, float r0, float r1, int sides, int segs)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3 side = Vector3.right;

        for (int s = 0; s <= segs; s++)
        {
            float f = s / (float)segs;
            Vector3 p = Bezier(a, b, c, f);
            Vector3 dir = (Bezier(a, b, c, Mathf.Min(1f, f + 0.02f)) - Bezier(a, b, c, Mathf.Max(0f, f - 0.02f))).normalized;
            if (s == 0) side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            else side = (side - dir * Vector3.Dot(side, dir)).normalized;
            Vector3 up = Vector3.Cross(dir, side);
            float rad = Mathf.Lerp(r0, r1, f);

            for (int i = 0; i <= sides; i++)
            {
                float ang = i / (float)sides * Mathf.PI * 2f;
                Vector3 n = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                verts.Add(p + n * rad);
                uvs.Add(new Vector2(i / (float)sides, f * 3f));
            }
        }
        int ring = sides + 1;
        for (int s = 0; s < segs; s++)
        {
            for (int i = 0; i < sides; i++)
            {
                int v = s * ring + i;
                tris.Add(v); tris.Add(v + 1); tris.Add(v + ring + 1);
                tris.Add(v); tris.Add(v + ring + 1); tris.Add(v + ring);
            }
        }

        var mesh = new Mesh { name = "DomeRib" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return a * (u * u) + b * (2f * u * t) + c * (t * t);
    }

    private static GameObject MakeMeshObj(Transform parent, string name, Mesh mesh, Material mat, bool shadows, bool addCollider)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = true;
        if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    private static GameObject MakeBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool keepCol)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!keepCol) SafeDestroy(go.GetComponent<Collider>());
        return go;
    }

    // ------------------------------------------------------------------ Material PBR 512px

    private struct SanctuaryMatPack
    {
        public Material mossStone, darkBasalt, bronze, tealRune, relicCrystal, vine, lightBeam;
    }

    private static SanctuaryMatPack CreateMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        CreateStoneTextures(512, new Color(0.24f, 0.30f, 0.24f), new Color(0.46f, 0.56f, 0.42f), true, out var mossAlb, out var mossNorm);
        CreateStoneTextures(512, new Color(0.11f, 0.14f, 0.13f), new Color(0.24f, 0.28f, 0.26f), false, out var basAlb, out var basNorm);

        var p = new SanctuaryMatPack
        {
            mossStone    = MakePbr(lit, "M_SwampSanctuary_MossStone",  Color.white, 0.18f, 0.0f, mossAlb, mossNorm),
            darkBasalt   = MakePbr(lit, "M_SwampSanctuary_DarkBasalt", Color.white, 0.28f, 0.1f, basAlb, basNorm),
            bronze       = MakePbr(lit, "M_SwampSanctuary_Bronze",     new Color(0.42f, 0.62f, 0.50f), 0.72f, 0.82f, null, null),
            vine         = MakePbr(lit, "M_SwampSanctuary_Vine",       new Color(0.14f, 0.34f, 0.15f), 0.15f, 0.0f, null, null),
            tealRune     = MakePbr(lit, "M_SwampSanctuary_TealRune",   new Color(0.16f, 0.94f, 0.78f), 0.85f, 0.1f, null, null, new Color(0.16f, 0.94f, 0.78f) * 3.0f),
            relicCrystal = MakePbr(lit, "M_SwampRelic_Crystal",        new Color(0.20f, 0.98f, 0.82f), 0.95f, 0.15f, null, null, new Color(0.18f, 0.96f, 0.80f) * 3.2f)
        };

        // Berkas cahaya lembut dari oculus kubah
        var beam = new Material(lit) { name = "M_SwampSanctuary_LightBeam" };
        if (beam.HasProperty("_Surface")) beam.SetFloat("_Surface", 1f);
        beam.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        beam.SetOverrideTag("RenderType", "Transparent");
        beam.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        beam.SetInt("_DstBlend", (int)BlendMode.One);
        beam.SetInt("_ZWrite", 0);
        beam.renderQueue = 3020;
        Color bc = new Color(0.18f, 0.92f, 0.76f, 0.09f);
        if (beam.HasProperty("_BaseColor")) beam.SetColor("_BaseColor", bc);
        beam.color = bc;
        beam.EnableKeyword("_EMISSION");
        if (beam.HasProperty("_EmissionColor")) beam.SetColor("_EmissionColor", new Color(0.18f, 0.92f, 0.76f) * 0.45f);
        p.lightBeam = beam;

        return p;
    }

    private static Material MakePbr(Shader sh, string name, Color col, float smooth, float metal,
        Texture2D alb, Texture2D norm, Color? emission = null)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (alb != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
            m.mainTexture = alb;
        }
        if (norm != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", norm);
            m.EnableKeyword("_NORMALMAP");
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.15f);
        }
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    private static void CreateStoneTextures(int size, Color dark, Color light, bool withMoss,
        out Texture2D albedo, out Texture2D normal)
    {
        var h = new float[size * size];
        var cols = new Color[size * size];
        Color mossCol = new Color(0.18f, 0.36f, 0.16f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;

                // Pola blok batu pahat kuno + retakan organik
                int row = Mathf.FloorToInt(v * 6f);
                float bx = Mathf.Repeat(u * 3f + (row % 2) * 0.5f, 1f);
                float by = Mathf.Repeat(v * 6f, 1f);
                float seam = Mathf.Min(Mathf.Min(bx, 1f - bx), Mathf.Min(by, 1f - by));
                float mortar = Mathf.SmoothStep(0.0f, 0.045f, seam);

                float n1 = Mathf.PerlinNoise(u * 12f + 13f, v * 12f + 29f);
                float n2 = Mathf.PerlinNoise(u * 36f + 71f, v * 36f + 19f);
                float val = Mathf.Clamp01((n1 * 0.65f + n2 * 0.35f) * (0.45f + 0.55f * mortar));
                h[y * size + x] = val;

                Color c = Color.Lerp(dark, light, val);
                if (withMoss)
                {
                    float m = Mathf.PerlinNoise(u * 8f + 5f, v * 8f + 41f);
                    float mossMask = Mathf.SmoothStep(0.52f, 0.78f, m + (1f - mortar) * 0.35f);
                    c = Color.Lerp(c, mossCol, mossMask * 0.65f);
                }
                c.a = 1f;
                cols[y * size + x] = c;
            }
        }

        albedo = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        albedo.SetPixels(cols);
        albedo.Apply(true, true);

        var nCols = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = h[y * size + (x + 1) % size] - h[y * size + (x + size - 1) % size];
                float dy = h[((y + 1) % size) * size + x] - h[((y + size - 1) % size) * size + x];
                Vector3 n = new Vector3(-dx * 5.5f, -dy * 5.5f, 1f).normalized;
                nCols[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }
        normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        normal.SetPixels(nCols);
        normal.Apply(true, true);
    }
}

/// <summary>
/// Komponen interaktif Relic Rawa Purba di altar tengah Kuil Rawa.
/// Melayang &amp; berputar bersama 2 cincin rune, dapat diambil pemain dengan tombol [E].
/// </summary>
public class SwampRelicAltarPickup : Interactable
{
    private Transform crystalPivot;
    private Transform outerRing;
    private Transform innerRing;
    private Light relicLight;
    private Vector3 crystalBasePos;
    private bool collected;
    private float phase;
    private static AudioClip pickupClip;

    private static string GetCollectedKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id
            : "default";
        return $"Eldara_SwampSanctuaryRelic_{wid}_Collected";
    }

    public void Initialize(Material crystalMat, Material runeMat, Material bronzeMat)
    {
        collected = PlayerPrefs.GetInt(GetCollectedKey(), 0) == 1;

        // 1. Kristal Oktahedron Berlapis HD
        var cp = new GameObject("RelicSwamp_CrystalPivot").transform;
        cp.SetParent(transform, false);
        cp.localPosition = Vector3.zero;
        crystalPivot = cp;
        crystalBasePos = Vector3.zero;

        Mesh oct = BuildOctahedronMesh(0.48f, 0.92f);
        var core = new GameObject("RelicSwamp_Core");
        core.transform.SetParent(cp, false);
        core.AddComponent<MeshFilter>().sharedMesh = oct;
        core.AddComponent<MeshRenderer>().sharedMaterial = crystalMat;

        // 4 Shard kecil mengelilingi kristal inti
        Mesh shard = BuildOctahedronMesh(0.14f, 0.34f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f * Mathf.Deg2Rad;
            var s = new GameObject("Shard_" + i);
            s.transform.SetParent(cp, false);
            s.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.62f, Mathf.Sin(i * 1.5f) * 0.18f, Mathf.Sin(a) * 0.62f);
            s.transform.localRotation = Quaternion.Euler(14f, i * 90f, -12f);
            s.AddComponent<MeshFilter>().sharedMesh = shard;
            s.AddComponent<MeshRenderer>().sharedMaterial = runeMat;
        }

        // 2. Cincin Perunggu Luar & Cincin Rune Dalam Berputar
        outerRing = BuildSpinRing("RelicSwamp_OuterRing", 1.25f, 8, new Vector3(0.62f, 0.10f, 0.12f), bronzeMat);
        innerRing = BuildSpinRing("RelicSwamp_InnerRing", 0.92f, 6, new Vector3(0.46f, 0.08f, 0.09f), runeMat);

        // 3. Cahaya Zamrud Mistis
        var lGo = new GameObject("RelicSwamp_Light");
        lGo.transform.SetParent(transform, false);
        lGo.transform.localPosition = Vector3.up * 0.15f;
        relicLight = lGo.AddComponent<Light>();
        relicLight.type = LightType.Point;
        relicLight.color = new Color(0.18f, 0.96f, 0.80f);
        relicLight.range = 18f;
        relicLight.intensity = 4.0f;
        relicLight.shadows = LightShadows.None;

        var box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.2f, 0f);
        box.size = new Vector3(3.0f, 3.8f, 3.0f);
        box.isTrigger = false;

        ApplyCollectedState();
        RefreshPrompt();
    }

    private Transform BuildSpinRing(string name, float radius, int segs, Vector3 segScale, Material mat)
    {
        var ring = new GameObject(name).transform;
        ring.SetParent(transform, false);
        ring.localPosition = Vector3.zero;
        for (int i = 0; i < segs; i++)
        {
            float a = i / (float)segs * Mathf.PI * 2f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = "Seg_" + i;
            seg.transform.SetParent(ring, false);
            seg.transform.localPosition = new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
            seg.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = segScale;
            SwampRelicSanctuaryBuilder.SafeDestroy(seg.GetComponent<Collider>());
            seg.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        return ring;
    }

    private static Mesh BuildOctahedronMesh(float r, float h)
    {
        Vector3 top = new Vector3(0f, h, 0f);
        Vector3 bot = new Vector3(0f, -h, 0f);
        Vector3 p0 = new Vector3(r, 0f, 0f);
        Vector3 p1 = new Vector3(0f, 0f, r);
        Vector3 p2 = new Vector3(-r, 0f, 0f);
        Vector3 p3 = new Vector3(0f, 0f, -r);

        var verts = new[]
        {
            top, p1, p0,  top, p2, p1,  top, p3, p2,  top, p0, p3,
            bot, p0, p1,  bot, p1, p2,  bot, p2, p3,  bot, p3, p0
        };
        var tris = new int[verts.Length];
        for (int i = 0; i < tris.Length; i++) tris[i] = i;

        var m = new Mesh { name = "RelicOctahedron" };
        m.vertices = verts;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private void Update()
    {
        if (collected || crystalPivot == null) return;
        float dt = Time.deltaTime;
        phase += dt;
        crystalPivot.localPosition = crystalBasePos + Vector3.up * (Mathf.Sin(phase * 2.2f) * 0.20f);
        crystalPivot.Rotate(0f, 48f * dt, 0f, Space.Self);
        if (outerRing != null) outerRing.Rotate(16f * dt, 32f * dt, 10f * dt, Space.Self);
        if (innerRing != null) innerRing.Rotate(-22f * dt, -52f * dt, 14f * dt, Space.Self);
        if (relicLight != null) relicLight.intensity = 3.6f + Mathf.Sin(phase * 3.4f) * 0.65f;
    }

    private void ApplyCollectedState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(!collected);
        if (outerRing != null) outerRing.gameObject.SetActive(!collected);
        if (innerRing != null) innerRing.gameObject.SetActive(!collected);
        if (relicLight != null) relicLight.enabled = !collected;
    }

    private void RefreshPrompt()
    {
        prompt = collected
            ? "Altar Relic Rawa Purba (Sudah Diambil)"
            : "Tekan E untuk mengambil Relic Rawa Purba";
    }

    public override void Interact(PlayerController player)
    {
        if (collected)
        {
            InventoryUI.ShowToast("<color=#52F2D4>Relic Rawa</color> di Kuil Purba ini sudah kamu ambil.");
            return;
        }

        collected = true;
        PlayerPrefs.SetInt(GetCollectedKey(), 1);
        PlayerPrefs.Save();
        ApplyCollectedState();
        RefreshPrompt();

        Vector3 fxPos = crystalPivot != null ? crystalPivot.position : transform.position;
        EldaraGameplayFx.SpawnBurst(fxPos,
            new Color(0.18f, 0.96f, 0.80f), new Color(0.68f, 1.00f, 0.92f), 42, 5.5f, 0.14f, 1.0f);
        AudioSource.PlayClipAtPoint(GetOrCreatePickupClip(), fxPos, 0.90f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("relic_swamp", 1, showToast: false);
            Inventory.Instance.Add("gold_ingot", 5, showToast: false);
        }
        HotbarHUD.AddExperience(250f);

        InventoryUI.ShowToast(
            "<color=#52F2D4>★ RELIC RAWA BERHASIL DIAMBIL!</color> (+1 Relic Rawa, +5 Batangan Emas, +250 XP)");
    }

    private static AudioClip GetOrCreatePickupClip()
    {
        if (pickupClip != null) return pickupClip;
        int sr = 22050, samples = (int)(sr * 0.65f);
        var data = new float[samples];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sr;
            int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / 0.13f));
            float env = Mathf.Exp(-t * 3.8f);
            data[i] = (Mathf.Sin(2f * Mathf.PI * notes[idx] * t) * 0.65f
                     + Mathf.Sin(2f * Mathf.PI * notes[idx] * 2f * t) * 0.25f) * env * 0.45f;
        }
        pickupClip = AudioClip.Create("SwampRelicPickup", samples, 1, sr, false);
        pickupClip.SetData(data, 0);
        return pickupClip;
    }
}
