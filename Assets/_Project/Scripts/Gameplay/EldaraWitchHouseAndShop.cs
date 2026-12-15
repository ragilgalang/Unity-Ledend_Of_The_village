using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Eldara;

/// <summary>
/// Rumah Penyihir HD + NPC Penyihir Desa ("Nyi Laras") &amp; Toko Ramuan/Buku Sihir Positif di Desa Eldara.
/// - Lokasi di Desa Eldara: (-44, 0, -38), tidak tumpang tindih dengan rumah warga lain.
/// - Klik atau tekan [E] pada Nyi Laras:
///     * Interaksi pertama: dialog perkenalan singkat lalu masuk toko.
///     * Interaksi selanjutnya: langsung membuka toko jual barang!
/// - Menjual Ramuan Positif &amp; Buku Sihir referensi Minecraft (TANPA efek negatif apa pun).
/// - Harga: 10-15 Emerald ATAU 5-10 Bijih Mythril Langka (tergantung item).
/// - Restok otomatis setiap 2 hari (DayNightCycle.DayCount) dengan pilihan barang acak!
/// </summary>
public class EldaraWitchHouseAndShop : MonoBehaviour
{
    public const string RootName = "Eldara_WitchHouse_HD";
    public static readonly Vector2 WitchHousePosXZ = new Vector2(-44f, -38f);

    public static EldaraWitchHouseAndShop Instance { get; private set; }
    public static bool IsShopOpen => Instance != null && Instance.isUiOpen;

    public static void CloseShopIfOpen()
    {
        if (Instance != null && Instance.isUiOpen)
            Instance.CloseUI();
    }

    private struct MagicCatalogEntry
    {
        public string itemId;
        public bool isBook;
        public int emeraldCost;   // 10 - 15 Emerald
        public int rareOreCost;   // 5 - 10 Ore Langka (mythril_ore)
        public Color accentColor;
    }

    private class ShopOffer
    {
        public MagicCatalogEntry entry;
        public int stockLeft;
    }

    // Katalog Lengkap Ramuan Positif & Buku Sihir Referensi Minecraft (ZERO efek negatif!)
    private static readonly MagicCatalogEntry[] FullCatalog = new[]
    {
        // Ramuan Positif (10 item)
        new MagicCatalogEntry { itemId = "potion_healing",         isBook = false, emeraldCost = 10, rareOreCost = 5,  accentColor = new Color(1.00f, 0.32f, 0.46f) },
        new MagicCatalogEntry { itemId = "potion_swiftness",       isBook = false, emeraldCost = 10, rareOreCost = 5,  accentColor = new Color(0.45f, 0.88f, 1.00f) },
        new MagicCatalogEntry { itemId = "potion_leaping",         isBook = false, emeraldCost = 10, rareOreCost = 5,  accentColor = new Color(0.44f, 0.98f, 0.46f) },
        new MagicCatalogEntry { itemId = "potion_night_vision",    isBook = false, emeraldCost = 11, rareOreCost = 6,  accentColor = new Color(0.46f, 0.64f, 1.00f) },
        new MagicCatalogEntry { itemId = "potion_water_breathing", isBook = false, emeraldCost = 12, rareOreCost = 6,  accentColor = new Color(0.24f, 0.84f, 1.00f) },
        new MagicCatalogEntry { itemId = "potion_fire_resistance", isBook = false, emeraldCost = 12, rareOreCost = 6,  accentColor = new Color(1.00f, 0.66f, 0.20f) },
        new MagicCatalogEntry { itemId = "potion_regeneration",    isBook = false, emeraldCost = 13, rareOreCost = 7,  accentColor = new Color(1.00f, 0.50f, 0.80f) },
        new MagicCatalogEntry { itemId = "potion_strength",        isBook = false, emeraldCost = 13, rareOreCost = 7,  accentColor = new Color(1.00f, 0.44f, 0.26f) },
        new MagicCatalogEntry { itemId = "potion_resistance",      isBook = false, emeraldCost = 14, rareOreCost = 8,  accentColor = new Color(0.74f, 0.56f, 1.00f) },
        new MagicCatalogEntry { itemId = "potion_health_boost",    isBook = false, emeraldCost = 15, rareOreCost = 9,  accentColor = new Color(1.00f, 0.84f, 0.26f) },

        // Buku Sihir Positif (8 item)
        new MagicCatalogEntry { itemId = "book_feather_falling",   isBook = true,  emeraldCost = 11, rareOreCost = 6,  accentColor = new Color(0.84f, 0.92f, 1.00f) },
        new MagicCatalogEntry { itemId = "book_depth_strider",     isBook = true,  emeraldCost = 12, rareOreCost = 6,  accentColor = new Color(0.28f, 0.90f, 1.00f) },
        new MagicCatalogEntry { itemId = "book_efficiency",        isBook = true,  emeraldCost = 13, rareOreCost = 7,  accentColor = new Color(1.00f, 0.84f, 0.34f) },
        new MagicCatalogEntry { itemId = "book_looting",           isBook = true,  emeraldCost = 13, rareOreCost = 7,  accentColor = new Color(1.00f, 0.72f, 0.32f) },
        new MagicCatalogEntry { itemId = "book_protection",        isBook = true,  emeraldCost = 14, rareOreCost = 8,  accentColor = new Color(0.54f, 0.76f, 1.00f) },
        new MagicCatalogEntry { itemId = "book_sharpness",         isBook = true,  emeraldCost = 14, rareOreCost = 8,  accentColor = new Color(0.86f, 0.42f, 1.00f) },
        new MagicCatalogEntry { itemId = "book_fortune",           isBook = true,  emeraldCost = 15, rareOreCost = 9,  accentColor = new Color(0.32f, 0.98f, 0.56f) },
        new MagicCatalogEntry { itemId = "book_mending",           isBook = true,  emeraldCost = 15, rareOreCost = 10, accentColor = new Color(0.46f, 1.00f, 0.62f) },
    };

    private readonly List<ShopOffer> currentOffers = new List<ShopOffer>();
    private int lastRestockCycle = -1;
    private bool isUiOpen;
    private bool showingIntroDialogue;

    private Transform witchNpcTr;
    private Transform witchStaffOrb;
    private Transform cauldronLiquid;
    private GameObject uiCanvasGo;
    private GameObject introPanelGo;
    private GameObject shopPanelGo;
    private TextMeshProUGUI balanceText;
    private TextMeshProUGUI restockInfoText;
    private Transform offerListContent;

    private static Material matDarkWood, matMossStone, matPurpleRoof, matVioletGlow, matBrewGreen, matRobePurple, matSkin, matGoldTrim;
    private static bool sMatsBuilt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => TrySpawnInVillage();

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && (scene.name == "SampleScene" || scene.name == "MainWorld"))
            TrySpawnInVillage();
    }

    public static void TrySpawnInVillage()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene != "SampleScene" && scene != "MainWorld") return;
        if (GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        var comp = go.AddComponent<EldaraWitchHouseAndShop>();
        comp.BuildHouseAndNpc();
    }

    private void OnEnable() => Instance = this;

    private void OnDisable()
    {
        if (isUiOpen) CloseUI();
        if (Instance == this) Instance = null;
        if (uiCanvasGo != null) Destroy(uiCanvasGo);
    }

    private void BuildHouseAndNpc()
    {
        EnsureMaterials();
        float gy = SmoothMinecraftWorldGenerator.SampleHeight(WitchHousePosXZ.x, WitchHousePosXZ.y);
        transform.position = new Vector3(WitchHousePosXZ.x, gy, WitchHousePosXZ.y);
        transform.rotation = Quaternion.Euler(0f, 38f, 0f); // Menghadap arah alun-alun & jalan desa

        // 1. Bangun Pondok Penyihir HD (Fondasi batu lumut, dinding kayu gelap, atap kerucut ungu, kuali ramuan)
        BuildWitchCottageVisuals();

        // 2. Bangun NPC Penyihir HD ("Nyi Laras — Penyihir Eldara") di depan teras samping kuali
        BuildWitchNpc();

        // 3. Siapkan UI Dialog Awal + UI Toko Sihir
        BuildShopUI();
        EnsureRestockedForCurrentDay();
    }

    private void BuildWitchCottageVisuals()
    {
        // Fondasi & teras batu lumut
        Box(transform, "Foundation", new Vector3(0f, 0.35f, 0f), new Vector3(7.6f, 0.8f, 7.6f), matMossStone, true);
        Box(transform, "Porch",      new Vector3(0f, 0.30f, 4.6f), new Vector3(5.2f, 0.6f, 2.2f), matDarkWood, true);

        // Dinding pondok kayu gelap
        Box(transform, "WallBack",   new Vector3(0f, 2.4f, -3.2f), new Vector3(6.8f, 3.6f, 0.36f), matDarkWood, true);
        Box(transform, "WallLeft",   new Vector3(-3.2f, 2.4f, 0f), new Vector3(0.36f, 3.6f, 6.6f), matDarkWood, true);
        Box(transform, "WallRight",  new Vector3( 3.2f, 2.4f, 0f), new Vector3(0.36f, 3.6f, 6.6f), matDarkWood, true);
        Box(transform, "WallFrontL", new Vector3(-2.1f, 2.4f, 3.2f), new Vector3(2.4f, 3.6f, 0.36f), matDarkWood, true);
        Box(transform, "WallFrontR", new Vector3( 2.1f, 2.4f, 3.2f), new Vector3(2.4f, 3.6f, 0.36f), matDarkWood, true);
        Box(transform, "DoorHeader", new Vector3(0f, 3.7f, 3.2f), new Vector3(2.0f, 1.0f, 0.36f), matDarkWood, true);

        // Jendela kaca ungu bercahaya di kiri, kanan, & depan
        Box(transform, "WinFrontL", new Vector3(-2.1f, 2.4f, 3.40f), new Vector3(1.1f, 1.1f, 0.08f), matVioletGlow, false);
        Box(transform, "WinFrontR", new Vector3( 2.1f, 2.4f, 3.40f), new Vector3(1.1f, 1.1f, 0.08f), matVioletGlow, false);
        Box(transform, "WinLeft",   new Vector3(-3.40f, 2.4f, 0f),   new Vector3(0.08f, 1.2f, 1.4f), matVioletGlow, false);
        Box(transform, "WinRight",  new Vector3( 3.40f, 2.4f, 0f),   new Vector3(0.08f, 1.2f, 1.4f), matVioletGlow, false);

        // Atap runcing bertingkat khas topi penyihir (warna ungu gelap)
        for (int tier = 0; tier < 5; tier++)
        {
            float frac = tier / 4f;
            float sz = Mathf.Lerp(8.8f, 1.4f, frac);
            float y = 4.5f + tier * 0.95f;
            float tiltZ = tier >= 3 ? (tier - 2) * 8f : 0f;
            var rf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rf.name = $"WitchRoofTier_{tier}";
            rf.transform.SetParent(transform, false);
            rf.transform.localPosition = new Vector3(tier >= 3 ? 0.35f : 0f, y, 0f);
            rf.transform.localRotation = Quaternion.Euler(0f, 45f, tiltZ);
            rf.transform.localScale = new Vector3(sz, 1.05f, sz);
            rf.GetComponent<Renderer>().sharedMaterial = matPurpleRoof;
        }

        // Cerobong batu + lentera gantung violet di depan pintu
        Box(transform, "Chimney", new Vector3(2.2f, 5.2f, -1.8f), new Vector3(1.1f, 4.2f, 1.1f), matMossStone, true);
        var lantern = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lantern.name = "WitchPorchLantern";
        lantern.transform.SetParent(transform, false);
        lantern.transform.localPosition = new Vector3(0f, 3.8f, 4.4f);
        lantern.transform.localScale = Vector3.one * 0.45f;
        Destroy(lantern.GetComponent<Collider>());
        lantern.GetComponent<Renderer>().sharedMaterial = matVioletGlow;

        var ltGo = new GameObject("WitchHouseLight");
        ltGo.transform.SetParent(transform, false);
        ltGo.transform.localPosition = new Vector3(0f, 3.6f, 4.8f);
        var lt = ltGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(0.74f, 0.42f, 1.00f);
        lt.range = 16f;
        lt.intensity = 2.0f;
        lt.shadows = LightShadows.None;

        // Kuali ramuan mendidih bercahaya hijau-neon di teras kanan
        var pot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pot.name = "WitchCauldron";
        pot.transform.SetParent(transform, false);
        pot.transform.localPosition = new Vector3(2.0f, 1.05f, 4.7f);
        pot.transform.localScale = new Vector3(1.15f, 0.55f, 1.15f);
        pot.GetComponent<Renderer>().sharedMaterial = matMossStone;

        var brew = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        brew.name = "CauldronBrew";
        brew.transform.SetParent(transform, false);
        brew.transform.localPosition = new Vector3(2.0f, 1.56f, 4.7f);
        brew.transform.localScale = new Vector3(0.95f, 0.08f, 0.95f);
        Destroy(brew.GetComponent<Collider>());
        brew.GetComponent<Renderer>().sharedMaterial = matBrewGreen;
        cauldronLiquid = brew.transform;

        // Meja pajangan ramuan di teras kiri
        Box(transform, "PotionShelf", new Vector3(-2.0f, 1.1f, 4.7f), new Vector3(1.5f, 0.9f, 0.8f), matDarkWood, true);
        Color[] bottleCols = { new Color(1f, 0.3f, 0.45f), new Color(0.25f, 0.85f, 1f), new Color(0.4f, 1f, 0.5f), new Color(0.85f, 0.4f, 1f) };
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        for (int i = 0; i < bottleCols.Length; i++)
        {
            var bt = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bt.transform.SetParent(transform, false);
            bt.transform.localPosition = new Vector3(-2.45f + i * 0.30f, 1.72f, 4.7f);
            bt.transform.localScale = new Vector3(0.16f, 0.18f, 0.16f);
            Destroy(bt.GetComponent<Collider>());
            var bm = new Material(sh);
            if (bm.HasProperty("_BaseColor")) bm.SetColor("_BaseColor", bottleCols[i]);
            bm.EnableKeyword("_EMISSION");
            if (bm.HasProperty("_EmissionColor")) bm.SetColor("_EmissionColor", bottleCols[i] * 1.6f);
            bt.GetComponent<Renderer>().sharedMaterial = bm;
        }
    }

    private void BuildWitchNpc()
    {
        var npcGo = new GameObject("NPC_NyiLaras_Penyihir");
        npcGo.transform.SetParent(transform, false);
        npcGo.transform.localPosition = new Vector3(0.2f, 0.62f, 5.15f);
        witchNpcTr = npcGo.transform;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material matHair    = MakeM(sh, "M_Witch_Hair",    new Color(0.10f, 0.08f, 0.14f), 0.42f);
        Material matEye     = MakeM(sh, "M_Witch_Eye",     new Color(0.72f, 0.44f, 1.00f), 0.90f, new Color(0.62f, 0.34f, 1.00f) * 1.6f);
        Material matEmerald = MakeM(sh, "M_Witch_Gem",     new Color(0.18f, 0.92f, 0.48f), 0.90f, new Color(0.14f, 0.85f, 0.42f) * 1.8f);
        Material matCape    = MakeM(sh, "M_Witch_Cape",    new Color(0.20f, 0.09f, 0.32f), 0.25f);
        Material matBook    = MakeM(sh, "M_Witch_Book",    new Color(0.46f, 0.16f, 0.20f), 0.30f);

        void P(PrimitiveType pt, Vector3 lp, Vector3 rot, Vector3 sc, Material m)
        {
            var g = GameObject.CreatePrimitive(pt);
            g.transform.SetParent(witchNpcTr, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = Quaternion.Euler(rot);
            g.transform.localScale = sc;
            Destroy(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        // 1. Rok jubah melebar bertingkat + badan atas ramping + mantel bahu elegan
        P(PrimitiveType.Cylinder, new Vector3(0f, 0.34f, 0f),     Vector3.zero, new Vector3(0.76f, 0.34f, 0.72f), matRobePurple);
        P(PrimitiveType.Cylinder, new Vector3(0f, 0.72f, 0f),     Vector3.zero, new Vector3(0.56f, 0.28f, 0.50f), matRobePurple);
        P(PrimitiveType.Capsule,  new Vector3(0f, 1.12f, 0f),     Vector3.zero, new Vector3(0.44f, 0.34f, 0.34f), matRobePurple);
        P(PrimitiveType.Sphere,   new Vector3(0f, 1.30f, -0.04f), Vector3.zero, new Vector3(0.64f, 0.22f, 0.44f), matCape);
        // Jubah belakang (cape) menjuntai
        P(PrimitiveType.Cube,     new Vector3(0f, 0.80f, -0.24f), new Vector3(10f, 0f, 0f), new Vector3(0.66f, 1.12f, 0.08f), matCape);

        // Sabuk emas + permata zamrud di tengah pinggang + lis emas bahu
        P(PrimitiveType.Cylinder, new Vector3(0f, 0.92f, 0f),     Vector3.zero, new Vector3(0.50f, 0.06f, 0.42f), matGoldTrim);
        P(PrimitiveType.Sphere,   new Vector3(0f, 0.92f, 0.22f),  Vector3.zero, new Vector3(0.11f, 0.13f, 0.07f), matEmerald);
        P(PrimitiveType.Cylinder, new Vector3(0f, 1.38f, 0f),     Vector3.zero, new Vector3(0.32f, 0.05f, 0.32f), matGoldTrim);

        // 2. Leher, Kepala proporsional, Wajah (mata, alis, hidung), & Rambut panjang tergerai!
        P(PrimitiveType.Cylinder, new Vector3(0f, 1.44f, 0f),     Vector3.zero, new Vector3(0.14f, 0.08f, 0.14f), matSkin);
        P(PrimitiveType.Sphere,   new Vector3(0f, 1.62f, 0f),     Vector3.zero, new Vector3(0.36f, 0.40f, 0.36f), matSkin);
        // Mata bercahaya + hidung halus
        P(PrimitiveType.Sphere,   new Vector3(-0.08f, 1.64f, 0.16f), Vector3.zero, new Vector3(0.055f, 0.055f, 0.04f), matEye);
        P(PrimitiveType.Sphere,   new Vector3( 0.08f, 1.64f, 0.16f), Vector3.zero, new Vector3(0.055f, 0.055f, 0.04f), matEye);
        P(PrimitiveType.Sphere,   new Vector3( 0.00f, 1.59f, 0.19f), Vector3.zero, new Vector3(0.045f, 0.050f, 0.05f), matSkin);
        // Rambut panjang bergelombang di belakang & kedua sisi wajah
        P(PrimitiveType.Sphere,   new Vector3(0f, 1.66f, -0.06f), Vector3.zero, new Vector3(0.40f, 0.40f, 0.36f), matHair);
        P(PrimitiveType.Capsule,  new Vector3(-0.18f, 1.42f, -0.04f), new Vector3(0f, 0f, 8f),  new Vector3(0.14f, 0.30f, 0.16f), matHair);
        P(PrimitiveType.Capsule,  new Vector3( 0.18f, 1.42f, -0.04f), new Vector3(0f, 0f, -8f), new Vector3(0.14f, 0.30f, 0.16f), matHair);
        P(PrimitiveType.Capsule,  new Vector3( 0.00f, 1.32f, -0.18f), new Vector3(12f, 0f, 0f), new Vector3(0.30f, 0.38f, 0.16f), matHair);

        // 3. Topi Penyihir Runcing 3-Segmen Melengkung + Pita & Gesper Emas!
        P(PrimitiveType.Cylinder, new Vector3(0f, 1.80f, 0f),        Vector3.zero,             new Vector3(0.92f, 0.03f, 0.92f), matPurpleRoof);
        P(PrimitiveType.Cylinder, new Vector3(0f, 1.86f, 0f),        Vector3.zero,             new Vector3(0.42f, 0.06f, 0.42f), matGoldTrim);
        P(PrimitiveType.Cube,     new Vector3(0f, 1.86f, 0.21f),     Vector3.zero,             new Vector3(0.11f, 0.11f, 0.04f), matEmerald);
        P(PrimitiveType.Cylinder, new Vector3(0f, 2.02f, -0.02f),    new Vector3(-8f, 0f, 0f), new Vector3(0.36f, 0.14f, 0.36f), matPurpleRoof);
        P(PrimitiveType.Cylinder, new Vector3(0.04f, 2.22f, -0.08f), new Vector3(-20f, 0f, -14f), new Vector3(0.22f, 0.14f, 0.22f), matPurpleRoof);
        P(PrimitiveType.Capsule,  new Vector3(0.12f, 2.38f, -0.16f), new Vector3(-36f, 0f, -26f), new Vector3(0.12f, 0.14f, 0.12f), matPurpleRoof);

        // 4. Lengan kiri memegang Buku Mantra + Lengan kanan memegang Tongkat Sihir Kristal!
        P(PrimitiveType.Capsule,  new Vector3(-0.32f, 1.12f, 0.12f), new Vector3(-42f, 14f, 12f), new Vector3(0.15f, 0.26f, 0.15f), matRobePurple);
        P(PrimitiveType.Sphere,   new Vector3(-0.28f, 0.96f, 0.30f), Vector3.zero, Vector3.one * 0.11f, matSkin);
        P(PrimitiveType.Cube,     new Vector3(-0.24f, 1.00f, 0.38f), new Vector3(24f, -16f, 8f), new Vector3(0.26f, 0.06f, 0.32f), matBook);
        P(PrimitiveType.Cube,     new Vector3(-0.24f, 1.04f, 0.38f), new Vector3(24f, -16f, 8f), new Vector3(0.14f, 0.02f, 0.18f), matGoldTrim);

        P(PrimitiveType.Capsule,  new Vector3( 0.34f, 1.12f, 0.14f), new Vector3(-36f, -10f, -14f), new Vector3(0.15f, 0.26f, 0.15f), matRobePurple);
        P(PrimitiveType.Sphere,   new Vector3( 0.40f, 1.02f, 0.28f), Vector3.zero, Vector3.one * 0.11f, matSkin);

        // Tongkat sihir berukir + cincin emas + kristal bintang melayang
        P(PrimitiveType.Cylinder, new Vector3(0.42f, 1.00f, 0.30f), Vector3.zero, new Vector3(0.055f, 0.95f, 0.055f), matDarkWood);
        P(PrimitiveType.Cylinder, new Vector3(0.42f, 1.92f, 0.30f), Vector3.zero, new Vector3(0.14f, 0.05f, 0.14f), matGoldTrim);

        var orb = GameObject.CreatePrimitive(PrimitiveType.Cube);
        orb.transform.SetParent(witchNpcTr, false);
        orb.transform.localPosition = new Vector3(0.42f, 2.12f, 0.30f);
        orb.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
        orb.transform.localScale = Vector3.one * 0.22f;
        Destroy(orb.GetComponent<Collider>());
        orb.GetComponent<Renderer>().sharedMaterial = matVioletGlow;
        witchStaffOrb = orb.transform;

        // Collider interaksi + komponen Interactable (bisa [E] ATAU diklik langsung!)
        var col = npcGo.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.05f, 0f);
        col.radius = 0.72f;
        col.height = 2.25f;

        var interactable = npcGo.AddComponent<WitchMerchantInteractable>();
        interactable.owner = this;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        // Animasi halus kristal tongkat berputar & kuali ramuan
        if (witchStaffOrb != null)
        {
            Vector3 lp = witchStaffOrb.localPosition;
            lp.y = 2.12f + Mathf.Sin(Time.time * 2.8f) * 0.06f;
            witchStaffOrb.localPosition = lp;
            witchStaffOrb.Rotate(0f, 85f * Time.deltaTime, 0f, Space.World);
        }
        if (cauldronLiquid != null)
        {
            float s = 0.95f + Mathf.Sin(Time.time * 4.2f) * 0.04f;
            cauldronLiquid.localScale = new Vector3(s, 0.08f, s);
        }

        // Cek klik kiri/kanan langsung ke NPC Penyihir saat kursor terkunci (main normal)
        if (!isUiOpen && Cursor.lockState == CursorLockMode.Locked)
        {
            var ms = Mouse.current;
            if (ms != null && (ms.leftButton.wasPressedThisFrame || ms.rightButton.wasPressedThisFrame))
            {
                Camera cam = Camera.main;
                if (cam != null && Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out RaycastHit hit, 6.2f))
                {
                    if (hit.collider.GetComponentInParent<WitchMerchantInteractable>() != null)
                    {
                        OpenWitchInteraction();
                    }
                }
            }
        }

        if (isUiOpen)
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                CloseUI();
        }
    }

    public void OpenWitchInteraction()
    {
        EnsureRestockedForCurrentDay();

        string wid = EldaraWorldStore.ActiveWorld != null ? EldaraWorldStore.ActiveWorld.id : "default";
        string introKey = $"Eldara_WitchIntroDone_{wid}";
        bool hasMetBefore = PlayerPrefs.GetInt(introKey, 0) == 1;

        isUiOpen = true;
        showingIntroDialogue = !hasMetBefore;

        if (!hasMetBefore)
        {
            PlayerPrefs.SetInt(introKey, 1);
            PlayerPrefs.Save();
        }

        if (uiCanvasGo != null) uiCanvasGo.SetActive(true);
        if (introPanelGo != null) introPanelGo.SetActive(showingIntroDialogue);
        if (shopPanelGo != null) shopPanelGo.SetActive(!showingIntroDialogue);

        if (!showingIntroDialogue)
            RebuildOfferRows();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ProceedFromIntroToShop()
    {
        showingIntroDialogue = false;
        if (introPanelGo != null) introPanelGo.SetActive(false);
        if (shopPanelGo != null) shopPanelGo.SetActive(true);
        RebuildOfferRows();
    }

    public void CloseUI()
    {
        isUiOpen = false;
        showingIntroDialogue = false;
        if (uiCanvasGo != null) uiCanvasGo.SetActive(false);

        bool otherModalOpen =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen ||
            MissionDirectionGuideHUD.IsJournalOpen;

        if (!otherModalOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    /// <summary>Restok otomatis setiap 2 hari dengan pilihan acak 4 Ramuan Positif + 3 Buku Sihir Positif.</summary>
    private void EnsureRestockedForCurrentDay()
    {
        int curDay = DayNightCycle.Instance != null ? Mathf.Max(1, DayNightCycle.Instance.DayCount) : 1;
        int cycle = (curDay - 1) / 2; // Hari 1-2 = cycle 0, Hari 3-4 = cycle 1, Hari 5-6 = cycle 2, dst!
        if (cycle == lastRestockCycle && currentOffers.Count > 0) return;

        lastRestockCycle = cycle;
        currentOffers.Clear();

        string wid = EldaraWorldStore.ActiveWorld != null ? EldaraWorldStore.ActiveWorld.id : "default";
        int seed = (wid.GetHashCode() * 31) ^ (cycle * 7919 + 1337);
        var rng = new System.Random(seed);

        var potions = new List<MagicCatalogEntry>();
        var books   = new List<MagicCatalogEntry>();
        for (int i = 0; i < FullCatalog.Length; i++)
        {
            if (FullCatalog[i].isBook) books.Add(FullCatalog[i]);
            else potions.Add(FullCatalog[i]);
        }

        Shuffle(potions, rng);
        Shuffle(books, rng);

        // Ambil 4 Ramuan Positif acak + 3 Buku Sihir Positif acak (total 7 barang tiap restok 2 hari)
        for (int i = 0; i < Mathf.Min(4, potions.Count); i++)
            currentOffers.Add(new ShopOffer { entry = potions[i], stockLeft = rng.Next(2, 5) });
        for (int i = 0; i < Mathf.Min(3, books.Count); i++)
            currentOffers.Add(new ShopOffer { entry = books[i], stockLeft = rng.Next(1, 4) });
    }

    private static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void TryBuyOffer(ShopOffer offer, bool useRareOre)
    {
        if (offer == null || offer.stockLeft <= 0 || Inventory.Instance == null) return;

        string payId = useRareOre ? "mythril_ore" : "emerald";
        int cost     = useRareOre ? offer.entry.rareOreCost : offer.entry.emeraldCost;
        string payName = useRareOre ? "Bijih Mythril Langka" : "Emerald";

        // Wajib memiliki Emerald atau Bijih Mythril Langka yang cukup di Inventory (berlaku di semua mode!)
        if (!Inventory.Instance.Has(payId, cost))
        {
            InventoryUI.ShowToast($"<color=#FF7070>✗ {payName} tidak cukup! Butuh {cost} {payName} di tas.</color>");
            return;
        }

        Inventory.Instance.Remove(payId, cost);

        offer.stockLeft--;
        Inventory.Instance.Add(offer.entry.itemId, 1, showToast: false);

        var def = ItemDatabase.Get(offer.entry.itemId);
        string itemName = def != null ? def.name : offer.entry.itemId;
        InventoryUI.ShowToast($"<color=#9EFFA8>✦ Berhasil membeli {itemName}!</color> Klik Kanan / [F] di hotbar untuk menggunakannya.");
        RebuildOfferRows();
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  UI DIALOG AWAL & TOKO PENYIHIR HD
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildShopUI()
    {
        uiCanvasGo = new GameObject("WitchShop_Canvas");
        uiCanvasGo.transform.SetParent(transform, false);
        var canvas = uiCanvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 62;
        var scaler = uiCanvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        uiCanvasGo.AddComponent<GraphicRaycaster>();

        // Backdrop gelap transparan
        var dim = new GameObject("DimBackdrop", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(uiCanvasGo.transform, false);
        var drt = dim.GetComponent<RectTransform>();
        drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
        drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.07f, 0.72f);

        // ── A. Panel Dialog Perkenalan Pertama Kali ──
        introPanelGo = new GameObject("WitchIntroPanel", typeof(RectTransform), typeof(Image));
        introPanelGo.transform.SetParent(uiCanvasGo.transform, false);
        var irt = introPanelGo.GetComponent<RectTransform>();
        irt.anchorMin = new Vector2(0.5f, 0.5f); irt.anchorMax = new Vector2(0.5f, 0.5f);
        irt.pivot = new Vector2(0.5f, 0.5f);
        irt.sizeDelta = new Vector2(720f, 310f);
        introPanelGo.GetComponent<Image>().color = new Color(0.10f, 0.07f, 0.18f, 0.96f);

        MakeText(introPanelGo.transform, "IntroTitle", "✦ NYI LARAS — PENYIHIR DESA ELDARA ✦", 24f, FontStyles.Bold,
            new Color(0.86f, 0.68f, 1.00f), new Vector2(0f, 0.76f), new Vector2(1f, 0.96f), TextAlignmentOptions.Center);

        MakeText(introPanelGo.transform, "IntroBody",
            "\"Selamat datang di pondok ramuanku, Pengelana! Aku meracik berbagai Ramuan Positif dan Buku Sihir kuno untuk membantumu bertahan hidup di Bumi Eldara.\n\n" +
            "Bawakan aku <b>10–15 Emerald</b> atau <b>5–10 Bijih Mythril Langka</b> dari Goa Pegunungan Timur. Daganganku selalu di-restok acak setiap <b>2 hari sekali</b>!\"",
            18f, FontStyles.Normal, new Color(0.94f, 0.92f, 0.98f), new Vector2(0.06f, 0.28f), new Vector2(0.94f, 0.74f), TextAlignmentOptions.Center);

        MakeButton(introPanelGo.transform, "BtnOpenShop", "Buka Toko Sihir →", new Color(0.52f, 0.24f, 0.86f),
            new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(260f, 48f), ProceedFromIntroToShop);

        // ── B. Panel Toko Penyihir Utama ──
        shopPanelGo = new GameObject("WitchShopPanel", typeof(RectTransform), typeof(Image));
        shopPanelGo.transform.SetParent(uiCanvasGo.transform, false);
        var srt = shopPanelGo.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0.5f, 0.5f); srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.sizeDelta = new Vector2(960f, 650f);
        shopPanelGo.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.14f, 0.96f);

        MakeText(shopPanelGo.transform, "ShopTitle", "✦ TOKO RAMUAN & BUKU SIHIR — NYI LARAS ✦", 24f, FontStyles.Bold,
            new Color(0.88f, 0.72f, 1.00f), new Vector2(0.03f, 0.90f), new Vector2(0.84f, 0.98f), TextAlignmentOptions.MidlineLeft);

        MakeButton(shopPanelGo.transform, "BtnClose", "Tutup [ESC]", new Color(0.68f, 0.18f, 0.26f),
            new Vector2(1f, 1f), new Vector2(-78f, -34f), new Vector2(126f, 38f), CloseUI);

        balanceText = MakeText(shopPanelGo.transform, "BalanceText", "", 16f, FontStyles.Bold,
            new Color(0.46f, 1.00f, 0.68f), new Vector2(0.03f, 0.83f), new Vector2(0.55f, 0.90f), TextAlignmentOptions.MidlineLeft);

        restockInfoText = MakeText(shopPanelGo.transform, "RestockInfo", "", 14f, FontStyles.Italic,
            new Color(1.00f, 0.84f, 0.42f), new Vector2(0.52f, 0.83f), new Vector2(0.97f, 0.90f), TextAlignmentOptions.MidlineRight);

        // Area daftar barang (VerticalLayoutGroup)
        var listGo = new GameObject("OfferList", typeof(RectTransform), typeof(VerticalLayoutGroup));
        listGo.transform.SetParent(shopPanelGo.transform, false);
        var lrt = listGo.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0.03f, 0.04f); lrt.anchorMax = new Vector2(0.97f, 0.81f);
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
        var vlg = listGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        offerListContent = listGo.transform;

        uiCanvasGo.SetActive(false);
    }

    private void RebuildOfferRows()
    {
        EnsureRestockedForCurrentDay();

        int emCount   = Inventory.Instance != null ? Inventory.Instance.Count("emerald") : 0;
        int rareCount = Inventory.Instance != null ? Inventory.Instance.Count("mythril_ore") : 0;
        int curDay    = DayNightCycle.Instance != null ? Mathf.Max(1, DayNightCycle.Instance.DayCount) : 1;
        int nextRestockDay = ((curDay - 1) / 2 + 1) * 2 + 1;

        if (balanceText != null)
            balanceText.text = $"Milikmu:  <color=#4DFF88>{emCount} Emerald</color>   •   <color=#DF88FF>{rareCount} Bijih Mythril Langka</color>";
        if (restockInfoText != null)
            restockInfoText.text = $"Hari ke-{curDay} • Restok acak setiap 2 hari (Berikutnya: Hari ke-{nextRestockDay})";

        if (offerListContent == null) return;
        for (int i = offerListContent.childCount - 1; i >= 0; i--)
            Destroy(offerListContent.GetChild(i).gameObject);

        for (int i = 0; i < currentOffers.Count; i++)
        {
            var offer = currentOffers[i];
            var def = ItemDatabase.Get(offer.entry.itemId);
            string title = def != null ? def.name : offer.entry.itemId;
            string desc  = def != null ? def.description : "";

            var row = new GameObject($"OfferRow_{i}", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(offerListContent, false);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 64f);
            row.GetComponent<Image>().color = new Color(0.14f, 0.11f, 0.22f, 0.94f);

            // Garis aksen warna di sisi kiri
            var bar = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(row.transform, false);
            var brt = bar.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.sizeDelta = new Vector2(7f, 0f);
            bar.GetComponent<Image>().color = offer.entry.accentColor;

            string tag = offer.entry.isBook ? "[BUKU SIHIR]" : "[RAMUAN]";
            string stockColor = offer.stockLeft > 0 ? "#FFE066" : "#FF6B6B";
            MakeText(row.transform, "ItemTitle", $"{tag} <b>{title}</b>   <color={stockColor}>(Stok: {offer.stockLeft})</color>",
                16f, FontStyles.Normal, Color.white, new Vector2(0.02f, 0.48f), new Vector2(0.62f, 0.95f), TextAlignmentOptions.MidlineLeft);

            MakeText(row.transform, "ItemDesc", desc,
                12.5f, FontStyles.Normal, new Color(0.76f, 0.78f, 0.86f), new Vector2(0.02f, 0.06f), new Vector2(0.62f, 0.50f), TextAlignmentOptions.MidlineLeft);

            bool soldOut = offer.stockLeft <= 0;
            bool canEm   = !soldOut && emCount >= offer.entry.emeraldCost;
            bool canRare = !soldOut && rareCount >= offer.entry.rareOreCost;

            // Tombol Beli pakai Emerald (10-15)
            MakeButton(row.transform, "BtnEmerald",
                soldOut ? "HABIS" : $"{offer.entry.emeraldCost} Emerald",
                canEm ? new Color(0.14f, 0.62f, 0.34f) : new Color(0.24f, 0.26f, 0.30f),
                new Vector2(1f, 0.5f), new Vector2(-248f, 0f), new Vector2(146f, 40f),
                () => TryBuyOffer(offer, useRareOre: false), interactable: canEm);

            // Tombol Beli pakai Ore Langka Mythril (5-10)
            MakeButton(row.transform, "BtnRareOre",
                soldOut ? "HABIS" : $"{offer.entry.rareOreCost} Mythril",
                canRare ? new Color(0.54f, 0.22f, 0.82f) : new Color(0.24f, 0.26f, 0.30f),
                new Vector2(1f, 0.5f), new Vector2(-88f, 0f), new Vector2(146f, 40f),
                () => TryBuyOffer(offer, useRareOre: true), interactable: canRare);
        }
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, string content, float size, FontStyles style, Color col, Vector2 aMin, Vector2 aMax, TextAlignmentOptions align)
    {
        var g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        var rt = g.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var tmp = g.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = col;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void MakeButton(Transform parent, string name, string label, Color bgCol, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, bool interactable = true)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        g.transform.SetParent(parent, false);
        var rt = g.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        g.GetComponent<Image>().color = bgCol;
        var btn = g.GetComponent<Button>();
        btn.interactable = interactable;
        btn.onClick.AddListener(onClick);
        MakeText(g.transform, "Lbl", label, 14f, FontStyles.Bold, interactable ? Color.white : new Color(0.62f, 0.64f, 0.68f), Vector2.zero, Vector2.one, TextAlignmentOptions.Center);
    }

    private static void Box(Transform p, string n, Vector3 lp, Vector3 sc, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp;
        g.transform.localScale = sc;
        if (!col) Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static void EnsureMaterials()
    {
        if (sMatsBuilt && matDarkWood != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        matDarkWood   = MakeM(sh, "M_Witch_DarkWood",   new Color(0.24f, 0.16f, 0.12f), 0.20f);
        matMossStone  = MakeM(sh, "M_Witch_MossStone",  new Color(0.32f, 0.38f, 0.32f), 0.18f);
        matPurpleRoof = MakeM(sh, "M_Witch_PurpleRoof", new Color(0.24f, 0.12f, 0.36f), 0.32f);
        matRobePurple = MakeM(sh, "M_Witch_Robe",       new Color(0.32f, 0.14f, 0.48f), 0.28f);
        matSkin       = MakeM(sh, "M_Witch_Skin",       new Color(0.88f, 0.74f, 0.64f), 0.25f);
        matGoldTrim   = MakeM(sh, "M_Witch_Gold",       new Color(0.95f, 0.78f, 0.22f), 0.75f);
        matVioletGlow = MakeM(sh, "M_Witch_VioletGlow", new Color(0.76f, 0.40f, 1.00f), 0.85f, new Color(0.70f, 0.32f, 1.00f) * 2.4f);
        matBrewGreen  = MakeM(sh, "M_Witch_BrewGreen",  new Color(0.24f, 0.96f, 0.48f), 0.90f, new Color(0.20f, 0.92f, 0.42f) * 2.2f);
        sMatsBuilt = true;
    }

    private static Material MakeM(Shader sh, string n, Color c, float sm, Color? em = null)
    {
        var m = new Material(sh) { name = n, enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

/// <summary>Komponen interaksi pada NPC Nyi Laras (Penyihir Desa) agar bisa ditekan [E] atau diklik.</summary>
public class WitchMerchantInteractable : Interactable
{
    public EldaraWitchHouseAndShop owner;

    private void Awake()
    {
        prompt = "Tekan E / Klik — Nyi Laras (Penyihir Toko Sihir)";
    }

    public override void Interact(PlayerController player)
    {
        if (owner != null) owner.OpenWitchInteraction();
    }
}
