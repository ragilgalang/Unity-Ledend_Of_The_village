using UnityEngine;
using UnityEngine.SceneManagement;
using Eldara;

/// <summary>
/// Kuil Agung Altar Semua Relic Bioma HD ("--- KUIL AGUNG RELIC ELDARA ---") di dataran bundar (0, 380):
/// - Menghapus Altar ungu/pink lama ("Seal_Altar" &amp; lingkaran batunya di (0, 75)).
/// - Membangun Kuil Pantheon marmer-emas HD bertingkat 3 dengan 4 tangga utama, 14 pilar koloni,
///   cincin atap agung, 7 obor suci, &amp; 7 Altar Pedestal Interaktif untuk SEMUA 7 Relic Bioma:
///   1. Relic Desert (relic_desert)
///   2. Relic Rawa (relic_swamp)
///   3. Relic Goblin (relic_goblin)
///   4. Relic Rimba (relic_jungle)
///   5. Relic Sakura (relic_sakura)
///   6. Relic Samudra (relic_ocean)
///   7. Relic Taman Pucat (relic_pale)
/// - Setelah 7/7 Relic dipasang, Altar Utama di tengah menyala memancarkan pilar cahaya agung ke langit!
/// </summary>
public class GrandBiomeRelicTempleBuilder : MonoBehaviour
{
    public const string RootName = "--- KUIL AGUNG RELIC ELDARA ---";
    public static readonly Vector2 TemplePosXZ = new Vector2(0f, 380f);
    private static readonly Vector2 OldAltarPosXZ = new Vector2(0f, 75f);

    private static GrandBiomeRelicTempleBuilder instance;

    private Material matMarble, matMarbleDark, matGold, matObsidian, matCenterCrystal;
    private readonly BiomeRelicSlot[] slots = new BiomeRelicSlot[7];
    private GrandEldaraRelicPickup grandRelicPickup;
    private GameObject centerSkyBeam;
    private GameObject fivePortalsRoot;
    private readonly Vector3[] portalWorldPositions = new Vector3[5];
    private Light centerLight;
    private bool didLateSweep;

    private struct RelicSlotSpec
    {
        public string itemId;
        public string displayName;
        public string biomeHint;
        public Color color;
    }

    private static readonly RelicSlotSpec[] AllRelics =
    {
        new RelicSlotSpec { itemId = "relic_desert", displayName = "Relic Desert",      biomeHint = "Kuil Gurun (/structure tp desert_temple)",       color = new Color(1.00f, 0.78f, 0.14f) },
        new RelicSlotSpec { itemId = "relic_swamp",  displayName = "Relic Rawa",        biomeHint = "Kuil Rawa di dalam Portal Swamp",                color = new Color(0.18f, 0.94f, 0.76f) },
        new RelicSlotSpec { itemId = "relic_goblin", displayName = "Relic Goblin",      biomeHint = "Benteng Rawa Goblin (/tp goblin)",               color = new Color(0.94f, 0.22f, 0.86f) },
        new RelicSlotSpec { itemId = "relic_jungle", displayName = "Relic Rimba",       biomeHint = "Kuil Rimba (/structure tp jungle_dungeon)",      color = new Color(0.28f, 0.96f, 0.42f) },
        new RelicSlotSpec { itemId = "relic_sakura", displayName = "Relic Sakura",      biomeHint = "Kuil Sakura (/structure tp cherry_shrine)",      color = new Color(1.00f, 0.54f, 0.80f) },
        new RelicSlotSpec { itemId = "relic_ocean",  displayName = "Relic Samudra",     biomeHint = "Reruntuhan Prismarin (/structure tp ocean_ruins)", color = new Color(0.18f, 0.90f, 1.00f) },
        new RelicSlotSpec { itemId = "relic_pale",   displayName = "Relic Taman Pucat", biomeHint = "Pohon Induk Pale Garden (/structure tp pale_greattree)", color = new Color(1.00f, 0.54f, 0.14f) },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInActiveScene();
    }

    private static void EnsureInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;

        RemoveOldPurpleSealAltar();

        if (instance != null || GameObject.Find(RootName) != null) return;
        var go = new GameObject(RootName);
        instance = go.AddComponent<GrandBiomeRelicTempleBuilder>();
        instance.BuildGrandTemple();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>Hapus 100% Altar ungu/pink lama (Seal_Altar + lingkaran batu di (0, 75)).</summary>
    private static void RemoveOldPurpleSealAltar()
    {
        var sealAltar = GameObject.Find("Seal_Altar");
        if (sealAltar != null) Destroy(sealAltar);

        foreach (var sa in FindObjectsByType<SealAltar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (sa != null) Destroy(sa.gameObject);

        // Bersihkan juga 12 batu/pilar lingkaran & objek pink di sekitar (0, 75)
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;
        var roots = scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            var go = roots[r];
            if (go == null) continue;
            string rn = go.name.ToLowerInvariant();
            if (rn.Contains("terrain") || rn.Contains("player") || rn.Contains("camera") ||
                rn.Contains("canvas") || rn.Contains("light") || rn.Contains("cloud") ||
                rn.Contains("weather") || rn.Contains("manager") || rn.Contains("kuil agung"))
                continue;

            RemoveOldAltarChildrenRecursive(go.transform);
        }
    }

    private static void RemoveOldAltarChildrenRecursive(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform ch = parent.GetChild(i);
            if (ch == null) continue;
            string cn = ch.name.ToLowerInvariant();

            if (cn == "seal_altar" || cn.StartsWith("altarpillar_") || cn.Contains("seal_altar"))
            {
                Destroy(ch.gameObject);
                continue;
            }

            Vector2 p2 = new Vector2(ch.position.x, ch.position.z);
            if (Vector2.Distance(p2, OldAltarPosXZ) <= 9.5f)
            {
                bool looksLikeOldAltarProp = cn.Contains("rock_head") || cn.Contains("altar") ||
                                             cn.Contains("pillar") || cn.Contains("cylinder") ||
                                             cn.Contains("portal") || cn.Contains("rune") ||
                                             cn.Contains("ring") || cn.Contains("seal");
                if (looksLikeOldAltarProp)
                {
                    Destroy(ch.gameObject);
                    continue;
                }
            }

            if (ch.childCount > 0)
                RemoveOldAltarChildrenRecursive(ch);
        }
    }

    private static float SampleTerrainGroundY(float x, float z)
    {
        var hits = Physics.RaycastAll(new Vector3(x, 140f, z), Vector3.down, 260f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            if (col == null || !(col is MeshCollider)) continue;
            if (!col.gameObject.name.ToLowerInvariant().Contains("terrain")) continue;
            if (hits[i].point.y > bestY) bestY = hits[i].point.y;
        }
        if (bestY > float.MinValue + 1f) return bestY;
        SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float sy, out _);
        return sy;
    }

    private void BuildGrandTemple()
    {
        CreateTempleMaterials();

        float gy = SampleTerrainGroundY(TemplePosXZ.x, TemplePosXZ.y);
        transform.position = new Vector3(TemplePosXZ.x, gy, TemplePosXZ.y);

        var t = new GameObject("GrandRelicTemple_HD").transform;
        t.SetParent(transform, false);
        t.localPosition = Vector3.zero;

        // 1. Fondasi batu dalam anti-melayang + 3 tingkat podium bundar marmer-emas (diameter 28m)
        Cyl(t, "Foundation_Deep", new Vector3(0f, -2.5f, 0f), new Vector3(29.0f, 2.6f, 29.0f), matObsidian, true);
        Cyl(t, "Podium_Tier1",    new Vector3(0f,  0.22f, 0f), new Vector3(28.0f, 0.24f, 28.0f), matMarbleDark, true);
        Cyl(t, "Podium_Tier2",    new Vector3(0f,  0.62f, 0f), new Vector3(25.2f, 0.22f, 25.2f), matMarble, true);
        Cyl(t, "Podium_Deck",     new Vector3(0f,  1.00f, 0f), new Vector3(22.6f, 0.20f, 22.6f), matMarble, true);
        Cyl(t, "Deck_GoldRing",   new Vector3(0f,  1.21f, 0f), new Vector3(17.5f, 0.03f, 17.5f), matGold, false);
        Cyl(t, "Deck_InnerFloor", new Vector3(0f,  1.23f, 0f), new Vector3(16.6f, 0.03f, 16.6f), matMarbleDark, false);

        // 2. 4 Tangga Agung menghadap Utara, Selatan, Timur, & Barat
        for (int s = 0; s < 4; s++)
        {
            var stair = new GameObject($"GrandStairs_{s}").transform;
            stair.SetParent(t, false);
            stair.localRotation = Quaternion.Euler(0f, s * 90f, 0f);
            for (int k = 0; k < 4; k++)
            {
                float zOff = 14.8f - k * 1.05f;
                float yOff = 0.16f + k * 0.28f;
                Box(stair, $"Step_{k}", new Vector3(0f, yOff, zOff), new Vector3(5.6f, 0.28f, 1.25f), Quaternion.identity, (k % 2 == 0) ? matMarble : matMarbleDark, true);
            }
            // Dinding pengapit tangga + obor emas di ujung tangga
            for (int side = -1; side <= 1; side += 2)
            {
                Box(stair, $"Rail_{side}", new Vector3(side * 3.1f, 0.85f, 13.4f), new Vector3(0.65f, 1.55f, 4.4f), Quaternion.identity, matMarbleDark, true);
                Box(stair, $"RailCap_{side}", new Vector3(side * 3.1f, 1.68f, 13.4f), new Vector3(0.78f, 0.14f, 4.6f), Quaternion.identity, matGold, false);
            }
        }

        // 3. 14 Pilar Koloni Marmer-Emas mengelilingi kuil + Cincin Atap Pantheon Terbuka
        const int colCount = 14;
        const float colRad = 10.6f;
        for (int i = 0; i < colCount; i++)
        {
            float ang = (i / (float)colCount) * Mathf.PI * 2f;
            float deg = ang * Mathf.Rad2Deg;
            // Sisakan celah pintu masuk di 4 arah tangga utama jika terlalu dekat
            float px = Mathf.Sin(ang) * colRad;
            float pz = Mathf.Cos(ang) * colRad;

            Box(t, $"ColBase_{i}", new Vector3(px, 1.48f, pz), new Vector3(1.18f, 0.56f, 1.18f), Quaternion.Euler(0f, deg, 0f), matMarbleDark, true);
            Cyl(t, $"ColShaft_{i}", new Vector3(px, 4.75f, pz), new Vector3(0.76f, 3.05f, 0.76f), matMarble, true);
            Box(t, $"ColGoldLow_{i}", new Vector3(px, 1.82f, pz), new Vector3(0.92f, 0.14f, 0.92f), Quaternion.Euler(0f, deg, 0f), matGold, false);
            Box(t, $"ColCapital_{i}", new Vector3(px, 7.86f, pz), new Vector3(1.26f, 0.34f, 1.26f), Quaternion.Euler(0f, deg, 0f), matGold, false);

            // Segmen cincin atap penghubung antar pilar
            float nextAng = ((i + 1) / (float)colCount) * Mathf.PI * 2f;
            Vector3 pA = new Vector3(px, 8.32f, pz);
            Vector3 pB = new Vector3(Mathf.Sin(nextAng) * colRad, 8.32f, Mathf.Cos(nextAng) * colRad);
            Vector3 mid = (pA + pB) * 0.5f;
            float segLen = Vector3.Distance(pA, pB) + 0.45f;
            Quaternion segRot = Quaternion.LookRotation((pB - pA).normalized);
            Box(t, $"RingBeam_{i}", mid, new Vector3(1.38f, 0.68f, segLen), segRot, matMarble, false);
            Box(t, $"RingCornice_{i}", mid + Vector3.up * 0.46f, new Vector3(1.72f, 0.24f, segLen + 0.15f), segRot, matGold, false);
            Box(t, $"RingRoof_{i}", mid + Vector3.up * 0.85f, new Vector3(2.20f, 0.52f, segLen + 0.2f), segRot, matObsidian, false);
        }

        // 4. Altar Persatuan Agung di Pusat Kuil (KOSONG sampai semua 7 Relic Bioma terpasang — tidak ada kotak putih!)
        Cyl(t, "CenterBase",     new Vector3(0f, 1.48f, 0f), new Vector3(4.2f, 0.28f, 4.2f), matObsidian, true);
        Cyl(t, "CenterPedestal", new Vector3(0f, 2.20f, 0f), new Vector3(2.2f, 0.58f, 2.2f), matMarble, true);
        Cyl(t, "CenterGoldCap",  new Vector3(0f, 2.84f, 0f), new Vector3(2.5f, 0.10f, 2.5f), matGold, false);

        // Relic Agung Eldara baru (hanya muncul & bisa diambil setelah 7/7 Relic Bioma diletakkan!)
        var grandGo = new GameObject("GrandEldaraRelic_Pickup");
        grandGo.transform.SetParent(t, false);
        grandGo.transform.localPosition = new Vector3(0f, 4.15f, 0f);
        grandRelicPickup = grandGo.AddComponent<GrandEldaraRelicPickup>();
        grandRelicPickup.BuildVisuals(matCenterCrystal, matGold);
        grandGo.SetActive(false);

        centerSkyBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        centerSkyBeam.name = "GrandUnity_SkyBeam";
        centerSkyBeam.transform.SetParent(t, false);
        centerSkyBeam.transform.localPosition = new Vector3(0f, 28f, 0f);
        centerSkyBeam.transform.localScale = new Vector3(0.42f, 24f, 0.42f);
        Destroy(centerSkyBeam.GetComponent<Collider>());
        centerSkyBeam.GetComponent<Renderer>().sharedMaterial = matCenterCrystal;
        centerSkyBeam.SetActive(false);

        var cLightGo = new GameObject("GrandUnity_Light");
        cLightGo.transform.SetParent(t, false);
        cLightGo.transform.localPosition = new Vector3(0f, 4.4f, 0f);
        centerLight = cLightGo.AddComponent<Light>();
        centerLight.type = LightType.Point;
        centerLight.color = new Color(1.00f, 0.88f, 0.45f);
        centerLight.range = 26f;
        centerLight.intensity = 1.6f;
        centerLight.shadows = LightShadows.None;

        // 5. 7 Altar Pedestal Interaktif untuk SEMUA 7 Relic Bioma (melingkar radius 7.2m mengelilingi Altar Pusat!)
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        for (int i = 0; i < AllRelics.Length; i++)
        {
            var spec = AllRelics[i];
            float ang = (i / (float)AllRelics.Length) * Mathf.PI * 2f;
            float rx = Mathf.Sin(ang) * 7.2f;
            float rz = Mathf.Cos(ang) * 7.2f;

            var pedRoot = new GameObject($"RelicPedestal_{spec.itemId}").transform;
            pedRoot.SetParent(t, false);
            pedRoot.localPosition = new Vector3(rx, 1.24f, rz);
            pedRoot.localRotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg + 180f, 0f);

            Material relicGlowMat = MakeMat(lit, $"M_SlotGlow_{spec.itemId}", spec.color, 0.92f, 0.15f, spec.color * 3.2f);
            Box(pedRoot, "Base",     new Vector3(0f, 0.22f, 0f), new Vector3(1.65f, 0.44f, 1.65f), Quaternion.identity, matObsidian, true);
            Box(pedRoot, "Shaft",    new Vector3(0f, 0.86f, 0f), new Vector3(1.05f, 0.92f, 1.05f), Quaternion.identity, matMarble, true);
            Box(pedRoot, "RuneBand", new Vector3(0f, 0.86f, 0f), new Vector3(1.10f, 0.14f, 1.10f), Quaternion.identity, relicGlowMat, false);
            Box(pedRoot, "Cap",      new Vector3(0f, 1.38f, 0f), new Vector3(1.28f, 0.14f, 1.28f), Quaternion.identity, matGold, false);

            var slotGo = new GameObject($"SlotInteract_{spec.itemId}");
            slotGo.transform.SetParent(pedRoot, false);
            slotGo.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            var slot = slotGo.AddComponent<BiomeRelicSlot>();
            slot.Initialize(this, spec.itemId, spec.displayName, spec.biomeHint, spec.color, relicGlowMat, matGold);
            slots[i] = slot;
        }

        // 6. 5 Portal Agung di sekeliling Kuil (radius 23.5m) — HANYA muncul saat 7/7 Relic sudah diletakkan!
        BuildFiveSurroundingPortals(t, lit);

        RefreshUnityProgress(showCompletionToast: false);
        Debug.Log($"<color=#FFE07D>[GrandRelicTemple] Kuil Agung Altar 7 Relic Bioma terpasang di ({TemplePosXZ.x:F0}, {gy:F1}, {TemplePosXZ.y:F0}) &amp; Altar ungu lama dihapus!</color>");
    }

    private void BuildFiveSurroundingPortals(Transform templeParent, Shader lit)
    {
        fivePortalsRoot = new GameObject("FiveGrandPortals_Root");
        fivePortalsRoot.transform.SetParent(templeParent, false);
        fivePortalsRoot.transform.localPosition = Vector3.zero;

        var specs = new (string name, Vector2 destXZ, Color col)[]
        {
            ("Portal Gurun & Kuil Matahari",       new Vector2( 360f, -260f), new Color(1.00f, 0.78f, 0.14f)),
            ("Portal Hutan Rimba & Kuil Zamrud",   new Vector2( 420f,  345f), new Color(0.24f, 0.96f, 0.44f)),
            ("Portal Samudra & Pantai Karang",     new Vector2(-214f,   18f), new Color(0.18f, 0.90f, 1.00f)),
            ("Portal Taman Pucat & Pohon Induk",   new Vector2(-155f, -245f), new Color(1.00f, 0.54f, 0.14f)),
            ("Portal Benteng Rawa Goblin",         new Vector2(-360f, -605f), new Color(0.88f, 0.24f, 0.96f)),
        };

        const float ringRadius = 23.5f;
        for (int i = 0; i < specs.Length; i++)
        {
            var sp = specs[i];
            // Sebar 5 portal simetris mengelilingi kuil (sedikit digeser 36 derajat agar tidak menghalangi tangga lurus utara-selatan)
            float ang = (i / 5f) * Mathf.PI * 2f + 0.628f;
            float wx = TemplePosXZ.x + Mathf.Sin(ang) * ringRadius;
            float wz = TemplePosXZ.y + Mathf.Cos(ang) * ringRadius;
            float wy = SampleTerrainGroundY(wx, wz);

            var pGo = new GameObject($"GrandPortal_{i + 1}");
            pGo.transform.SetParent(fivePortalsRoot.transform, false);
            pGo.transform.position = new Vector3(wx, wy, wz);
            // Menghadap ke pusat Kuil Agung
            Vector3 toCenter = new Vector3(TemplePosXZ.x - wx, 0f, TemplePosXZ.y - wz).normalized;
            pGo.transform.rotation = Quaternion.LookRotation(toCenter);
            portalWorldPositions[i] = pGo.transform.position;

            Material vortexMat = MakeMat(lit, $"M_GrandPortal_Vortex_{i}", sp.col, 0.95f, 0.15f, sp.col * 3.4f);

            // Alas & fondasi dalam anti-melayang
            Box(pGo.transform, "Portal_Found",  new Vector3(0f, -0.75f, 0f), new Vector3(5.6f, 1.6f, 2.2f), Quaternion.identity, matObsidian, true);
            Box(pGo.transform, "Portal_Step",   new Vector3(0f,  0.18f, 0f), new Vector3(5.2f, 0.36f, 2.0f), Quaternion.identity, matMarbleDark, true);

            // 2 Pilar gerbang marmer-obsidian berlis emas
            for (int side = -1; side <= 1; side += 2)
            {
                Box(pGo.transform, $"PBase_{side}",  new Vector3(side * 2.05f, 0.62f, 0f), new Vector3(1.15f, 0.56f, 1.15f), Quaternion.identity, matObsidian, true);
                Cyl(pGo.transform, $"PShaft_{side}", new Vector3(side * 2.05f, 3.10f, 0f), new Vector3(0.76f, 2.35f, 0.76f), matMarble, true);
                Box(pGo.transform, $"PRune_{side}",  new Vector3(side * 2.05f, 3.10f, 0f), new Vector3(0.84f, 0.24f, 0.84f), Quaternion.identity, vortexMat, false);
                Box(pGo.transform, $"PCap_{side}",   new Vector3(side * 2.05f, 5.55f, 0f), new Vector3(1.18f, 0.32f, 1.18f), Quaternion.identity, matGold, false);
            }

            // Balok gerbang atas & mahkota kristal emas
            Box(pGo.transform, "Arch_Beam",  new Vector3(0f, 5.95f, 0f), new Vector3(5.8f, 0.58f, 1.25f), Quaternion.identity, matMarbleDark, false);
            Box(pGo.transform, "Arch_Gold",  new Vector3(0f, 6.32f, 0f), new Vector3(6.2f, 0.22f, 1.42f), Quaternion.identity, matGold, false);
            Box(pGo.transform, "Arch_Crown", new Vector3(0f, 6.82f, 0f), new Vector3(0.78f, 0.78f, 0.78f), Quaternion.Euler(45f, 45f, 45f), vortexMat, false);

            // Portal Vortex bercahaya + komponen interaktif [E]
            var portalGate = new GameObject("PortalVortex_Interact");
            portalGate.transform.SetParent(pGo.transform, false);
            portalGate.transform.localPosition = new Vector3(0f, 3.05f, 0f);
            var comp = portalGate.AddComponent<GrandTemplePortal>();
            comp.Initialize(sp.name, sp.destXZ, sp.col, vortexMat, matGold);
        }

        fivePortalsRoot.SetActive(false);
    }

    private void Update()
    {
        if (!didLateSweep)
        {
            didLateSweep = true;
            RemoveOldPurpleSealAltar();
        }
    }

    public int CountPlacedRelics()
    {
        int c = 0;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null && slots[i].IsPlaced) c++;
        return c;
    }

    public void RefreshUnityProgress(bool showCompletionToast)
    {
        int count = CountPlacedRelics();
        bool allDone = count >= AllRelics.Length;

        if (centerLight != null)
            centerLight.intensity = allDone ? 7.5f : (1.2f + count * 0.55f);

        if (centerSkyBeam != null)
            centerSkyBeam.SetActive(allDone);

        // Relic Agung Eldara & 5 Portal Agung di sekeliling kuil HANYA muncul setelah ke-7 Relic Bioma diletakkan!
        if (grandRelicPickup != null)
            grandRelicPickup.gameObject.SetActive(allDone);
        if (fivePortalsRoot != null)
            fivePortalsRoot.SetActive(allDone);

        if (allDone && showCompletionToast)
        {
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 4.5f,
                new Color(1.00f, 0.86f, 0.26f), new Color(0.28f, 0.96f, 1.00f), 72, 8.5f, 0.18f, 1.4f);
            for (int i = 0; i < portalWorldPositions.Length; i++)
                EldaraGameplayFx.SpawnBurst(portalWorldPositions[i] + Vector3.up * 3.0f,
                    new Color(0.32f, 0.96f, 1.00f), new Color(1.00f, 0.84f, 0.26f), 28, 5.2f, 0.14f, 1.0f);
            HotbarHUD.AddExperience(1500f);
            EldaraCinematicCutscenePlayer.PlayGrandTempleAwakening(transform.position + Vector3.up * 4.2f, portalWorldPositions);
            InventoryUI.ShowToast("<color=#FFE066>★ 7 RELIC BERSATU! RELIC AGUNG ELDARA & 5 PORTAL AGUNG MUNCUL DI SEKELILING KUIL! (+1500 XP) ★</color>");
        }
    }

    private void CreateTempleMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        Texture2D marbleTex = MakeMarbleTex(128, new Color(0.84f, 0.83f, 0.80f), new Color(0.96f, 0.95f, 0.92f));
        matMarble        = MakeMat(lit, "M_GrandTemple_Marble",     new Color(0.92f, 0.91f, 0.88f), 0.36f, 0.08f, null, marbleTex);
        matMarbleDark    = MakeMat(lit, "M_GrandTemple_MarbleDark", new Color(0.56f, 0.58f, 0.60f), 0.28f, 0.10f, null, marbleTex);
        matObsidian      = MakeMat(lit, "M_GrandTemple_Obsidian",   new Color(0.18f, 0.19f, 0.24f), 0.48f, 0.28f);
        matGold          = MakeMat(lit, "M_GrandTemple_Gold",       new Color(0.96f, 0.78f, 0.24f), 0.78f, 0.80f);
        matCenterCrystal = MakeMat(lit, "M_GrandTemple_Unity",      new Color(1.00f, 0.90f, 0.45f), 0.95f, 0.20f, new Color(1.00f, 0.82f, 0.28f) * 3.4f);
    }

    private static Texture2D MakeMarbleTex(int sz, Color a, Color b)
    {
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var c = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.10f + 2f, y * 0.10f + 2f);
                float vein = Mathf.Abs(Mathf.Sin((x * 0.08f + n * 3.5f) * Mathf.PI));
                c[y * sz + x] = Color.Lerp(a, b, Mathf.Clamp01(0.35f + vein * 0.65f));
            }
        t.SetPixels(c); t.Apply(true, true);
        return t;
    }

    private static void Box(Transform p, string n, Vector3 lp, Vector3 ls, Quaternion lr, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localRotation = lr; g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!col) Destroy(g.GetComponent<Collider>());
    }

    private static void Cyl(Transform p, string n, Vector3 lp, Vector3 ls, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = m;
        Destroy(g.GetComponent<Collider>());
        if (col) g.AddComponent<MeshCollider>();
    }

    private static Material MakeMat(Shader sh, string n, Color c, float sm, float mt, Color? em = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
        if (tex != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

/// <summary>Slot Altar Interaktif untuk memasang 1 Relic Bioma tertentu di Kuil Agung Relic Eldara.</summary>
public class BiomeRelicSlot : Interactable
{
    public bool IsPlaced { get; private set; }

    private GrandBiomeRelicTempleBuilder temple;
    private string itemId, displayName, biomeHint;
    private Color relicColor;
    private Transform crystalPivot, ringPivot;
    private Light slotLight;
    private float phase;

    private string GetKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id : "default";
        return $"Eldara_GrandTemple_{wid}_{itemId}";
    }

    public void Initialize(GrandBiomeRelicTempleBuilder temple, string itemId, string displayName, string biomeHint,
                           Color color, Material glowMat, Material goldMat)
    {
        this.temple = temple;
        this.itemId = itemId;
        this.displayName = displayName;
        this.biomeHint = biomeHint;
        this.relicColor = color;

        var col = gameObject.AddComponent<BoxCollider>();
        col.size = new Vector3(2.2f, 2.8f, 2.2f);

        crystalPivot = new GameObject("PlacedCrystal").transform;
        crystalPivot.SetParent(transform, false);
        var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
        core.transform.SetParent(crystalPivot, false);
        core.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        core.transform.localScale = new Vector3(0.46f, 0.78f, 0.46f);
        Destroy(core.GetComponent<Collider>());
        core.GetComponent<Renderer>().sharedMaterial = glowMat;

        ringPivot = new GameObject("PlacedRing").transform;
        ringPivot.SetParent(transform, false);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI * 2f / 6f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.transform.SetParent(ringPivot, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.68f, 0f, Mathf.Sin(a) * 0.68f);
            seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = new Vector3(0.05f, 0.05f, 0.44f);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = goldMat;
        }

        var lGo = new GameObject("SlotLight");
        lGo.transform.SetParent(transform, false);
        slotLight = lGo.AddComponent<Light>();
        slotLight.type = LightType.Point;
        slotLight.color = color;
        slotLight.intensity = 3.2f;
        slotLight.range = 10f;
        slotLight.shadows = LightShadows.None;

        IsPlaced = PlayerPrefs.GetInt(GetKey(), 0) == 1;
        ApplyVisualState();
    }

    private void Update()
    {
        if (!IsPlaced) return;
        float dt = Time.deltaTime;
        phase += dt;
        if (crystalPivot != null)
        {
            crystalPivot.localPosition = Vector3.up * (Mathf.Sin(phase * 2.4f) * 0.14f);
            crystalPivot.Rotate(0f, 52f * dt, 0f, Space.Self);
        }
        if (ringPivot != null) ringPivot.Rotate(18f * dt, -44f * dt, 12f * dt, Space.Self);
    }

    private void ApplyVisualState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(IsPlaced);
        if (ringPivot != null) ringPivot.gameObject.SetActive(IsPlaced);
        if (slotLight != null) slotLight.enabled = IsPlaced;
        prompt = IsPlaced
            ? $"Altar {displayName} (Terpasang ✓)"
            : $"Tekan E untuk memasang {displayName}";
    }

    public override void Interact(PlayerController player)
    {
        if (IsPlaced) return;

        if (Inventory.Instance == null || !Inventory.Instance.Has(itemId, 1))
        {
            InventoryUI.ShowToast($"<color=#FFD166>✦ Kamu belum membawa {displayName}!</color> Temukan di {biomeHint}.");
            return;
        }

        Inventory.Instance.Remove(itemId, 1);
        IsPlaced = true;
        PlayerPrefs.SetInt(GetKey(), 1);
        PlayerPrefs.Save();
        ApplyVisualState();

        EldaraGameplayFx.SpawnBurst(transform.position, relicColor, new Color(1f, 0.88f, 0.35f), 36, 5.0f, 0.13f, 0.9f);
        HotbarHUD.AddExperience(150f);

        int total = temple != null ? temple.CountPlacedRelics() : 1;
        InventoryUI.ShowToast($"<color=#66FFAA>★ {displayName} berhasil dipasang di Kuil Agung! ({total}/7 Relic • +150 XP)</color>");
        if (temple != null) temple.RefreshUnityProgress(showCompletionToast: true);
    }
}

/// <summary>
/// Relic Agung Eldara — HANYA muncul di altar pusat Kuil Agung setelah
/// seluruh 7 Relic Bioma berhasil diletakkan di 7 pedestal sekelilingnya.
/// Bersifat abadi (monumen pusat kuil) dan tidak dapat diambil oleh pemain.
/// </summary>
public class GrandEldaraRelicPickup : MonoBehaviour
{
    private Transform starPivot, ringA, ringB, ringC;
    private float phase;

    public void BuildVisuals(Material radiantMat, Material goldMat)
    {
        starPivot = new GameObject("GrandRelic_StarCore").transform;
        starPivot.SetParent(transform, false);

        // Inti bintang kristal emas organik (bukan kotak polos!)
        var coreOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        coreOrb.transform.SetParent(starPivot, false);
        coreOrb.transform.localScale = Vector3.one * 0.62f;
        Destroy(coreOrb.GetComponent<Collider>());
        coreOrb.GetComponent<Renderer>().sharedMaterial = radiantMat;

        // 6 ujung sinar bintang melingkar
        Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        for (int i = 0; i < dirs.Length; i++)
        {
            var spike = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spike.transform.SetParent(starPivot, false);
            spike.transform.localPosition = dirs[i] * 0.42f;
            spike.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dirs[i]);
            spike.transform.localScale = new Vector3(0.14f, 0.34f, 0.14f);
            Destroy(spike.GetComponent<Collider>());
            spike.GetComponent<Renderer>().sharedMaterial = goldMat;
        }

        ringA = BuildHalo("Halo_A", 0.92f, goldMat);
        ringB = BuildHalo("Halo_B", 1.18f, radiantMat);
        ringC = BuildHalo("Halo_C", 1.42f, goldMat);
    }

    private Transform BuildHalo(string name, float radius, Material mat)
    {
        var p = new GameObject(name).transform;
        p.SetParent(transform, false);
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI * 2f / 10f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.transform.SetParent(p, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = new Vector3(0.055f, 0.055f, radius * 0.48f);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = mat;
        }
        return p;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        phase += dt;
        if (starPivot != null)
        {
            starPivot.localPosition = Vector3.up * (Mathf.Sin(phase * 2.4f) * 0.22f);
            starPivot.Rotate(0f, 65f * dt, 0f, Space.Self);
        }
        if (ringA != null) ringA.Rotate(24f * dt, -52f * dt, 16f * dt, Space.Self);
        if (ringB != null) ringB.Rotate(-20f * dt, 44f * dt, -26f * dt, Space.Self);
        if (ringC != null) ringC.Rotate(14f * dt, 36f * dt, 22f * dt, Space.Self);
    }
}

/// <summary>Portal Agung Interaktif yang muncul di sekeliling Kuil Agung setelah semua 7 Relic Bioma diletakkan.</summary>
public class GrandTemplePortal : Interactable
{
    private string portalName;
    private Vector2 destXZ;
    private Color portalColor;
    private Transform ringPivot, innerPane;
    private float phase;

    public void Initialize(string portalName, Vector2 destXZ, Color color, Material vortexMat, Material goldMat)
    {
        this.portalName = portalName;
        this.destXZ = destXZ;
        this.portalColor = color;
        prompt = $"Tekan E untuk masuk {portalName}";

        var col = gameObject.AddComponent<BoxCollider>();
        col.size = new Vector3(3.4f, 4.8f, 1.4f);

        // Tirai energi vortex di tengah gerbang
        var pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pane.name = "VortexPane";
        pane.transform.SetParent(transform, false);
        pane.transform.localScale = new Vector3(3.2f, 4.9f, 0.12f);
        Destroy(pane.GetComponent<Collider>());
        pane.GetComponent<Renderer>().sharedMaterial = vortexMat;
        innerPane = pane.transform;

        // Cincin emas berputar di depan vortex
        ringPivot = new GameObject("VortexRing").transform;
        ringPivot.SetParent(transform, false);
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.transform.SetParent(ringPivot, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * 1.35f, Mathf.Sin(a) * 1.85f, 0f);
            seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            seg.transform.localScale = new Vector3(0.10f, 0.52f, 0.22f);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = goldMat;
        }

        var lGo = new GameObject("PortalLight");
        lGo.transform.SetParent(transform, false);
        var l = lGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = 4.2f;
        l.range = 16f;
        l.shadows = LightShadows.None;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        phase += dt;
        if (ringPivot != null) ringPivot.Rotate(0f, 0f, 42f * dt, Space.Self);
        if (innerPane != null)
        {
            float pulse = 1f + Mathf.Sin(phase * 3.2f) * 0.04f;
            innerPane.localScale = new Vector3(3.2f * pulse, 4.9f, 0.12f);
        }
    }

    public override void Interact(PlayerController player)
    {
        if (player == null) return;
        SmoothMinecraftWorldGenerator.SampleMeshSurface(destXZ.x, destXZ.y, out float gy, out _);
        if (Physics.Raycast(new Vector3(destXZ.x, 140f, destXZ.y), Vector3.down, out RaycastHit hit, 260f, ~0, QueryTriggerInteraction.Ignore))
            gy = hit.point.y;

        Vector3 dest = new Vector3(destXZ.x, gy + 1.2f, destXZ.y);
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = dest;
        if (cc != null) cc.enabled = true;

        EldaraGameplayFx.SpawnBurst(dest + Vector3.up * 1.0f, portalColor, Color.white, 36, 5.2f, 0.13f, 0.9f);
        InventoryUI.ShowToast($"<color=#7CEEFF>✦ Memasuki {portalName}!</color>");
    }
}
