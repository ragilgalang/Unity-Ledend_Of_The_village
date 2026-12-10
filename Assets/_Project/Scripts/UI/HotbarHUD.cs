using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

/// <summary>
/// Hotbar RPG Modern Membulat (9 Slot Item + Tombol Tas ••• + XP/Level Bar Berkilau + HP Bar Kapsul)
/// terinspirasi tata letak hotbar Minecraft namun bergaya fantasi realistis yang halus dan tidak kotak-kotak.
/// - Sinkron 100% langsung dengan Inventory, InventoryUI, Health, dan sistem XP petualang.
/// - Kontrol: Tombol 1-9 atau Scroll Mouse untuk memilih slot; Klik Kanan / F untuk memakai makanan/ramuan;
///   klik tombol ••• atau tekan I / Tab untuk membuka Tas penuh.
/// - Otomatis bersembunyi saat di MainMenu, Dialog NPC, Pause Menu, atau saat Tas penuh terbuka.
/// </summary>
public class HotbarHUD : MonoBehaviour
{
    public static HotbarHUD Instance { get; private set; }

    public const int SlotCount = 9;
    public const int StatusIconCount = 10;
    private const string LevelPrefsKey = "eldara_player_level";
    private const string XpPrefsKey    = "eldara_player_xp";

    private static int playerLevel = 0;
    private static float playerXp = 0f;
    private static bool xpLoaded;

    public int SelectedSlotIndex { get; private set; } = 0;
    public string SelectedItemId => (SelectedSlotIndex >= 0 && SelectedSlotIndex < SlotCount) ? slotItemIds[SelectedSlotIndex] : null;

    // UI References
    private GameObject canvasGo;
    private CanvasGroup rootGroup;
    private RectTransform trayRt;
    private RectTransform selectionFrameRt;
    private readonly SlotVisual[] slotVisuals = new SlotVisual[SlotCount];
    private readonly string[] slotItemIds = new string[SlotCount];

    // XP & Level UI
    private GameObject xpTrackGo;
    private Image xpFillImg;
    private RectTransform xpFillRt;
    private TextMeshProUGUI levelText;
    private float displayedXpFill = 0f;
    private float levelPopTimer = 0f;

    // Top-Left Hearts (HP) & Top-Right Drumsticks (Hunger)
    private GameObject heartsRootGo;
    private GameObject hungerRootGo;
    private readonly Image[] heartIcons = new Image[StatusIconCount];
    private readonly RectTransform[] heartRts = new RectTransform[StatusIconCount];
    private readonly int[] heartStates = new int[StatusIconCount];
    private readonly Image[] hungerIcons = new Image[StatusIconCount];
    private readonly RectTransform[] hungerRts = new RectTransform[StatusIconCount];
    private readonly int[] hungerStates = new int[StatusIconCount];
    private Health playerHealth;
    private PlayerHunger playerHunger;
    private int lastHpUnits = -1;
    private int lastHungerUnits = -1;
    private float hpPulseTimer = 0f;
    private float hungerPulseTimer = 0f;

    // Selected Item Banner
    private CanvasGroup itemBannerGroup;
    private TextMeshProUGUI itemBannerText;
    private float itemBannerTimer = 0f;

    private Font uiFont;
    private Inventory boundInventory;

    private class SlotVisual
    {
        public RectTransform root;
        public Image bg;
        public Image icon;
        public TextMeshProUGUI countText;
        public TextMeshProUGUI keyNumText;
        public GameObject durabilityRoot;
        public Image durabilityFill;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        LoadXp();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        var hud = EnsureExists();
        if (hud != null) hud.OnGameplaySceneReady();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (Instance != null && Instance.canvasGo != null)
            {
                var cv = Instance.canvasGo.GetComponent<Canvas>();
                if (cv) cv.enabled = false;
                Instance.canvasGo.SetActive(false);
            }
            return;
        }

        var hud = EnsureExists();
        if (hud != null) hud.OnGameplaySceneReady();
    }

    public static HotbarHUD EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null) return Instance;

        var existing = FindFirstObjectByType<HotbarHUD>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var go = new GameObject("[HotbarHUD]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<HotbarHUD>();
        return Instance;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  SISTEM LEVEL & PENGALAMAN (XP BAR)
    // ─────────────────────────────────────────────────────────────────────────
    public static int PlayerLevel { get { LoadXp(); return playerLevel; } }
    public static float PlayerXp  { get { LoadXp(); return playerXp; } }
    public static float XpRequiredForLevel(int lv) => 80f + Mathf.Max(0, lv) * 35f;

    private static void LoadXp()
    {
        if (xpLoaded) return;
        playerLevel = Mathf.Max(0, PlayerPrefs.GetInt(LevelPrefsKey, 0));
        playerXp    = Mathf.Max(0f, PlayerPrefs.GetFloat(XpPrefsKey, 0f));
        xpLoaded = true;
    }

    public static void ResetExperience()
    {
        playerLevel = 0;
        playerXp = 0f;
        xpLoaded = true;
        PlayerPrefs.SetInt(LevelPrefsKey, 0);
        PlayerPrefs.SetFloat(XpPrefsKey, 0f);
        PlayerPrefs.Save();
        if (Instance != null)
        {
            Instance.displayedXpFill = 0f;
            Instance.RefreshXpImmediate(false);
        }
    }

    public static void SetExperience(int level, float xp)
    {
        playerLevel = Mathf.Max(0, level);
        playerXp = Mathf.Max(0f, xp);
        xpLoaded = true;
        PlayerPrefs.SetInt(LevelPrefsKey, playerLevel);
        PlayerPrefs.SetFloat(XpPrefsKey, playerXp);
        PlayerPrefs.Save();
        if (Instance != null) Instance.RefreshXpImmediate(false);
    }

    public static void AddExperience(float amount)
    {
        if (amount <= 0f) return;
        LoadXp();
        playerXp += amount;
        bool leveledUp = false;
        while (playerXp >= XpRequiredForLevel(playerLevel))
        {
            playerXp -= XpRequiredForLevel(playerLevel);
            playerLevel++;
            leveledUp = true;
        }
        PlayerPrefs.SetInt(LevelPrefsKey, playerLevel);
        PlayerPrefs.SetFloat(XpPrefsKey, playerXp);
        PlayerPrefs.Save();

        if (Instance != null)
        {
            Instance.RefreshXpImmediate(leveledUp);
            if (leveledUp)
            {
                InventoryUI.ShowToast($"<color=#96FF68>✦ Naik ke Level {playerLevel}!</color>");
            }
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadXp();
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!uiFont) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        BuildUI();
    }

    private void OnDestroy()
    {
        UnbindInventory();
        if (Instance == this) Instance = null;
    }

    private void OnGameplaySceneReady()
    {
        if (canvasGo == null) BuildUI();
        if (canvasGo != null)
        {
            canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }

        HideLegacyPlainHealthText();
        PositionLegacyQuestHudBelowHunger();
        BindPlayerHealth();
        BindPlayerHunger();
        BindInventory();
        RefreshSlotsFromInventory();
        RefreshXpImmediate(false);
        SelectSlot(SelectedSlotIndex, showBanner: false);
    }

    private void HideLegacyPlainHealthText()
    {
        // Sembunyikan teks polos merah "HealthText" lama di bawah tengah agar tidak bertabrakan dengan Hotbar
        var oldHp = GameObject.Find("HealthText");
        if (oldHp != null)
        {
            var tmp = oldHp.GetComponent<TMPro.TMP_Text>();
            if (tmp != null) tmp.enabled = false;
        }
    }

    private void PositionLegacyQuestHudBelowHunger()
    {
        // Geser teks Quest di pojok kanan atas turun sedikit agar tidak menabrak bar kelaparan (Hunger)
        var qHud = FindFirstObjectByType<QuestHUD>();
        RectTransform rt = qHud != null ? qHud.GetComponent<RectTransform>() : null;
        if (rt == null)
        {
            var qGo = GameObject.Find("QuestText");
            if (qGo != null) rt = qGo.GetComponent<RectTransform>();
        }
        if (rt != null && rt.anchoredPosition.y > -72f)
        {
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -74f);
        }
    }

    private void BindPlayerHealth()
    {
        playerHealth = null;
        var pObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (pObj != null) playerHealth = pObj.GetComponent<Health>();
        if (playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerHealth = pc.GetComponent<Health>();
        }
        lastHpUnits = -1;
        RefreshStatusIcons();
    }

    private void BindPlayerHunger()
    {
        playerHunger = PlayerHunger.EnsureOnPlayer();
        lastHungerUnits = -1;
        RefreshStatusIcons();
    }

    private void BindInventory()
    {
        if (Inventory.Instance == boundInventory && boundInventory != null) return;
        UnbindInventory();
        if (Inventory.Instance != null)
        {
            boundInventory = Inventory.Instance;
            boundInventory.OnChanged += RefreshSlotsFromInventory;
        }
    }

    private void UnbindInventory()
    {
        if (boundInventory != null)
        {
            boundInventory.OnChanged -= RefreshSlotsFromInventory;
            boundInventory = null;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PEMBANGUNAN UI HOTBAR MEMBULAT HALUS & XP/HP BAR
    // ─────────────────────────────────────────────────────────────────────────
    private void BuildUI()
    {
        if (canvasGo != null) return;

        canvasGo = new GameObject("HotbarHUDCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 52;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        var rootGo = new GameObject("HotbarRoot", typeof(RectTransform), typeof(CanvasGroup));
        rootGo.transform.SetParent(canvasGo.transform, false);
        var rootRt = rootGo.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;
        rootGroup = rootGo.GetComponent<CanvasGroup>();

        // ── 1. WADAH UTAMA HOTBAR (KACA GELAP MEMBULAT BERLIS EMAS HALUS) ──
        const float slotSize = 70f;
        const float slotGap  = 6f;
        const float bagGap   = 10f;
        const float padX     = 14f;
        const float trayW    = padX * 2f + SlotCount * slotSize + (SlotCount - 1) * slotGap + bagGap + slotSize; // 786px
        const float trayH    = 92f;

        var trayGo = new GameObject("HotbarTray", typeof(RectTransform), typeof(Image));
        trayGo.transform.SetParent(rootGo.transform, false);
        trayRt = trayGo.GetComponent<RectTransform>();
        trayRt.anchorMin = new Vector2(0.5f, 0f);
        trayRt.anchorMax = new Vector2(0.5f, 0f);
        trayRt.pivot     = new Vector2(0.5f, 0f);
        trayRt.anchoredPosition = new Vector2(0f, 18f);
        trayRt.sizeDelta = new Vector2(trayW, trayH);

        var trayImg = trayGo.GetComponent<Image>();
        trayImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(20, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.88f, 0.74f, 0.42f, 0.78f));
        trayImg.type = Image.Type.Sliced;
        trayImg.color = new Color(0.06f, 0.08f, 0.13f, 0.88f);

        var trayShadow = trayGo.AddComponent<Shadow>();
        trayShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
        trayShadow.effectDistance = new Vector2(0f, -5f);

        Sprite slotSprite = EldaraItemIconFactory.GetRoundedPanelSprite(13, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.45f, 0.50f, 0.62f, 0.40f));
        Sprite capsuleSprite = EldaraItemIconFactory.GetCapsuleSprite();

        float startX = -trayW * 0.5f + padX + slotSize * 0.5f;

        // ── 2. 9 SLOT ITEM MEMBULAT ──
        for (int i = 0; i < SlotCount; i++)
        {
            int idx = i;
            float sx = startX + i * (slotSize + slotGap);

            var sGo = new GameObject($"HotbarSlot_{i + 1}", typeof(RectTransform), typeof(Image), typeof(Button));
            sGo.transform.SetParent(trayGo.transform, false);
            var sRt = sGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.5f, 0.5f);
            sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.pivot     = new Vector2(0.5f, 0.5f);
            sRt.anchoredPosition = new Vector2(sx, 0f);
            sRt.sizeDelta = new Vector2(slotSize, slotSize);

            var sBg = sGo.GetComponent<Image>();
            sBg.sprite = slotSprite;
            sBg.type = Image.Type.Sliced;
            sBg.color = new Color(0.11f, 0.14f, 0.21f, 0.92f);

            var sBtn = sGo.GetComponent<Button>();
            sBtn.transition = Selectable.Transition.None;
            sBtn.onClick.AddListener(() => SelectSlot(idx, showBanner: true));

            // Nomor pintasan kecil (1..9) di pojok kiri atas
            var numTxt = MakeText("SlotNum", sGo.transform, (i + 1).ToString(), 12, FontStyle.Bold,
                new Color(0.92f, 0.84f, 0.58f, 0.58f), TextAnchor.UpperLeft);
            numTxt.rectTransform.offsetMin = new Vector2(7f, 0f);
            numTxt.rectTransform.offsetMax = new Vector2(0f, -5f);

            // Ikon item 128x128 anti-aliased
            var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(sGo.transform, false);
            var icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 0.5f);
            icRt.anchorMax = new Vector2(0.5f, 0.5f);
            icRt.sizeDelta = new Vector2(54f, 54f);
            icRt.anchoredPosition = new Vector2(0f, 1f);
            var icImg = icGo.GetComponent<Image>();
            icImg.preserveAspect = true;
            icImg.color = Color.clear;
            icImg.raycastTarget = false;

            // Bar ketahanan alat (Durability Bar kapsul halus di dasar slot)
            var durGo = new GameObject("DurabilityTrack", typeof(RectTransform), typeof(Image));
            durGo.transform.SetParent(sGo.transform, false);
            var durRt = durGo.GetComponent<RectTransform>();
            durRt.anchorMin = new Vector2(0.5f, 0f);
            durRt.anchorMax = new Vector2(0.5f, 0f);
            durRt.pivot     = new Vector2(0.5f, 0f);
            durRt.anchoredPosition = new Vector2(0f, 6f);
            durRt.sizeDelta = new Vector2(50f, 6f);
            var durBg = durGo.GetComponent<Image>();
            durBg.sprite = capsuleSprite;
            durBg.type = Image.Type.Sliced;
            durBg.color = new Color(0.03f, 0.04f, 0.06f, 0.92f);
            durBg.raycastTarget = false;

            var durFillGo = new GameObject("DurabilityFill", typeof(RectTransform), typeof(Image));
            durFillGo.transform.SetParent(durGo.transform, false);
            var dfRt = durFillGo.GetComponent<RectTransform>();
            dfRt.anchorMin = Vector2.zero;
            dfRt.anchorMax = Vector2.one;
            dfRt.offsetMin = new Vector2(1f, 1f);
            dfRt.offsetMax = new Vector2(-1f, -1f);
            var durFill = durFillGo.GetComponent<Image>();
            durFill.sprite = capsuleSprite;
            durFill.type = Image.Type.Sliced;
            durFill.color = new Color(0.30f, 0.92f, 0.36f, 1f);
            durFill.raycastTarget = false;
            durGo.SetActive(false);

            // Jumlah stack di pojok kanan bawah
            var cntTxt = MakeText("Count", sGo.transform, "", 18, FontStyle.Bold, Color.white, TextAnchor.LowerRight, useOutline: true);
            cntTxt.rectTransform.offsetMin = new Vector2(0f, 5f);
            cntTxt.rectTransform.offsetMax = new Vector2(-7f, 0f);

            slotVisuals[i] = new SlotVisual
            {
                root = sRt,
                bg = sBg,
                icon = icImg,
                countText = cntTxt,
                keyNumText = numTxt,
                durabilityRoot = durGo,
                durabilityFill = durFill
            };
        }

        // ── 3. TOMBOL TAS (•••) DI SLOT PALING KANAN (SEPERTI REFERENSI, MEMBULAT HALUS) ──
        float bagX = startX + SlotCount * (slotSize + slotGap) - slotGap + bagGap;
        var bagGo = new GameObject("HotbarBagBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        bagGo.transform.SetParent(trayGo.transform, false);
        var bagRt = bagGo.GetComponent<RectTransform>();
        bagRt.anchorMin = new Vector2(0.5f, 0.5f);
        bagRt.anchorMax = new Vector2(0.5f, 0.5f);
        bagRt.anchoredPosition = new Vector2(bagX, 0f);
        bagRt.sizeDelta = new Vector2(slotSize, slotSize);

        var bagImg = bagGo.GetComponent<Image>();
        bagImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(13, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.92f, 0.78f, 0.44f, 0.65f));
        bagImg.type = Image.Type.Sliced;
        bagImg.color = new Color(0.14f, 0.17f, 0.25f, 0.94f);

        var bagBtn = bagGo.GetComponent<Button>();
        bagBtn.onClick.AddListener(() =>
        {
            if (InventoryUI.Instance != null) InventoryUI.Instance.Toggle();
        });

        // 3 titik bulat bercahaya (• • •) + label kecil [I]
        Sprite dotSprite = EldaraItemIconFactory.GetCircleSprite();
        for (int d = -1; d <= 1; d++)
        {
            var dotGo = new GameObject("Dot_" + d, typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(bagGo.transform, false);
            var dRt = dotGo.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.5f, 0.5f);
            dRt.anchorMax = new Vector2(0.5f, 0.5f);
            dRt.anchoredPosition = new Vector2(d * 14f, 4f);
            dRt.sizeDelta = new Vector2(9.5f, 9.5f);
            var dImg = dotGo.GetComponent<Image>();
            dImg.sprite = dotSprite;
            dImg.color = new Color(0.98f, 0.93f, 0.76f, 0.95f);
            dImg.raycastTarget = false;
        }
        var bagKeyTxt = MakeText("BagKeyHint", bagGo.transform, "[I] Tas", 11, FontStyle.Bold,
            new Color(0.92f, 0.80f, 0.46f, 0.82f), TextAnchor.LowerCenter);
        bagKeyTxt.rectTransform.offsetMin = new Vector2(0f, 6f);

        // ── 4. BINGKAI SELEKSI BERCAHAYA (GLOWING ROUNDED GOLD-IVORY FRAME) ──
        var selGo = new GameObject("SelectionFrame", typeof(RectTransform), typeof(Image));
        selGo.transform.SetParent(trayGo.transform, false);
        selectionFrameRt = selGo.GetComponent<RectTransform>();
        selectionFrameRt.anchorMin = new Vector2(0.5f, 0.5f);
        selectionFrameRt.anchorMax = new Vector2(0.5f, 0.5f);
        selectionFrameRt.sizeDelta = new Vector2(slotSize + 10f, slotSize + 10f);
        selectionFrameRt.anchoredPosition = new Vector2(startX, 0f);
        var selImg = selGo.GetComponent<Image>();
        selImg.sprite = EldaraItemIconFactory.GetSelectionFrameSprite(16);
        selImg.type = Image.Type.Sliced;
        selImg.color = Color.white;
        selImg.raycastTarget = false;

        // ── 5. BAR PENGALAMAN (XP BAR KAPSUL BERSEGMEN HALUS + ANGKA LEVEL ZAMRUD) ──
        const float xpW = 762f;
        const float xpH = 15f;
        xpTrackGo = new GameObject("XpBarTrack", typeof(RectTransform), typeof(Image));
        xpTrackGo.transform.SetParent(rootGo.transform, false);
        var xpTrackRt = xpTrackGo.GetComponent<RectTransform>();
        xpTrackRt.anchorMin = new Vector2(0.5f, 0f);
        xpTrackRt.anchorMax = new Vector2(0.5f, 0f);
        xpTrackRt.pivot     = new Vector2(0.5f, 0f);
        xpTrackRt.anchoredPosition = new Vector2(0f, 118f);
        xpTrackRt.sizeDelta = new Vector2(xpW, xpH);

        var xpTrackImg = xpTrackGo.GetComponent<Image>();
        xpTrackImg.sprite = capsuleSprite;
        xpTrackImg.type = Image.Type.Sliced;
        xpTrackImg.color = new Color(0.05f, 0.08f, 0.07f, 0.88f);
        xpTrackImg.raycastTarget = false;

        var xpOutl = xpTrackGo.AddComponent<Outline>();
        xpOutl.effectColor = new Color(0.02f, 0.04f, 0.03f, 0.90f);
        xpOutl.effectDistance = new Vector2(1.2f, -1.2f);

        // Isi bar XP hijau zamrud menyala halus (9-slice capsule agar ujung kanan & kiri selalu membulat sempurna!)
        var xpFillGo = new GameObject("XpBarFill", typeof(RectTransform), typeof(Image));
        xpFillGo.transform.SetParent(xpTrackGo.transform, false);
        xpFillRt = xpFillGo.GetComponent<RectTransform>();
        xpFillRt.anchorMin = Vector2.zero;
        xpFillRt.anchorMax = new Vector2(displayedXpFill, 1f);
        xpFillRt.offsetMin = new Vector2(2f, 2f);
        xpFillRt.offsetMax = new Vector2(-2f, -2f);
        xpFillImg = xpFillGo.GetComponent<Image>();
        xpFillImg.sprite = capsuleSprite;
        xpFillImg.type = Image.Type.Sliced;
        xpFillImg.color = new Color(0.38f, 0.94f, 0.32f, 1f);
        xpFillImg.raycastTarget = false;

        // 17 garis pemisah kaca tipis transparan (ritme bar XP khas Minecraft tanpa terlihat kotak-kotak!)
        for (int s = 1; s < 18; s++)
        {
            float frac = s / 18f;
            var tickGo = new GameObject("XpTick_" + s, typeof(RectTransform), typeof(Image));
            tickGo.transform.SetParent(xpTrackGo.transform, false);
            var tRt = tickGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(frac, 0.14f);
            tRt.anchorMax = new Vector2(frac, 0.86f);
            tRt.sizeDelta = new Vector2(1.6f, 0f);
            tRt.anchoredPosition = Vector2.zero;
            var tImg = tickGo.GetComponent<Image>();
            tImg.color = new Color(0.03f, 0.06f, 0.04f, 0.42f);
            tImg.raycastTarget = false;
        }

        // Angka Level bercahaya tepat di tengah atas XP Bar
        levelText = MakeText("LevelNumber", rootGo.transform, "1", 28, FontStyle.Bold,
            new Color(0.56f, 1.00f, 0.36f, 1f), TextAnchor.MiddleCenter, useOutline: true);
        var lvRt = levelText.rectTransform;
        lvRt.anchorMin = new Vector2(0.5f, 0f);
        lvRt.anchorMax = new Vector2(0.5f, 0f);
        lvRt.pivot     = new Vector2(0.5f, 0f);
        lvRt.anchoredPosition = new Vector2(0f, 134f);
        lvRt.sizeDelta = new Vector2(120f, 34f);

        // ── 6. BAR DARAH 10 HATI RUBI HALUS DI POJOK KIRI ATAS (SEPERTI REFERENSI) ──
        const float statusIconSize = 36f;
        const float statusIconGap  = 3f;
        const float statusStride   = statusIconSize + statusIconGap;
        const float statusBarW     = StatusIconCount * statusIconSize + (StatusIconCount - 1) * statusIconGap;

        heartsRootGo = new GameObject("HeartsBarRoot", typeof(RectTransform));
        heartsRootGo.transform.SetParent(rootGo.transform, false);
        var heartsRootRt = heartsRootGo.GetComponent<RectTransform>();
        heartsRootRt.anchorMin = new Vector2(0f, 1f);
        heartsRootRt.anchorMax = new Vector2(0f, 1f);
        heartsRootRt.pivot     = new Vector2(0f, 1f);
        heartsRootRt.anchoredPosition = new Vector2(22f, -18f);
        heartsRootRt.sizeDelta = new Vector2(statusBarW, statusIconSize);

        Sprite fullHeartSp = EldaraItemIconFactory.GetHeartIcon(2);
        for (int i = 0; i < StatusIconCount; i++)
        {
            var hGo = new GameObject($"Heart_{i + 1}", typeof(RectTransform), typeof(Image));
            hGo.transform.SetParent(heartsRootGo.transform, false);
            var hRt = hGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0.5f);
            hRt.anchorMax = new Vector2(0f, 0.5f);
            hRt.pivot     = new Vector2(0.5f, 0.5f);
            hRt.sizeDelta = new Vector2(statusIconSize, statusIconSize);
            hRt.anchoredPosition = new Vector2(statusIconSize * 0.5f + i * statusStride, 0f);

            var hImg = hGo.GetComponent<Image>();
            hImg.sprite = fullHeartSp;
            hImg.preserveAspect = true;
            hImg.raycastTarget = false;

            heartIcons[i] = hImg;
            heartRts[i] = hRt;
            heartStates[i] = 2;
        }

        // ── 6B. BAR KELAPARAN 10 PAHA PANGGANG HALUS DI POJOK KANAN ATAS (SIMETRIS DENGAN HATI) ──
        hungerRootGo = new GameObject("HungerBarRoot", typeof(RectTransform));
        hungerRootGo.transform.SetParent(rootGo.transform, false);
        var hungerRootRt = hungerRootGo.GetComponent<RectTransform>();
        hungerRootRt.anchorMin = new Vector2(1f, 1f);
        hungerRootRt.anchorMax = new Vector2(1f, 1f);
        hungerRootRt.pivot     = new Vector2(1f, 1f);
        hungerRootRt.anchoredPosition = new Vector2(-22f, -18f);
        hungerRootRt.sizeDelta = new Vector2(statusBarW, statusIconSize);

        Sprite fullHungerSp = EldaraItemIconFactory.GetHungerIcon(2);
        for (int i = 0; i < StatusIconCount; i++)
        {
            // Indeks 0 = paling kanan (dekat tepi layar), indeks 9 = paling kiri (arah tengah)
            // sehingga bar kelaparan mengosong dari sisi kiri ke kanan, simetris dengan bar hati!
            var fGo = new GameObject($"Hunger_{i + 1}", typeof(RectTransform), typeof(Image));
            fGo.transform.SetParent(hungerRootGo.transform, false);
            var fRt = fGo.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(1f, 0.5f);
            fRt.anchorMax = new Vector2(1f, 0.5f);
            fRt.pivot     = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(statusIconSize, statusIconSize);
            fRt.anchoredPosition = new Vector2(-(statusIconSize * 0.5f + i * statusStride), 0f);

            var fImg = fGo.GetComponent<Image>();
            fImg.sprite = fullHungerSp;
            fImg.preserveAspect = true;
            fImg.raycastTarget = false;

            hungerIcons[i] = fImg;
            hungerRts[i] = fRt;
            hungerStates[i] = 2;
        }

        // ── 7. POPUP NAMA ITEM TERPILIH (MUNCUL SAAT GANTI SLOT) ──
        var bannerGo = new GameObject("ItemNameBanner", typeof(RectTransform), typeof(CanvasGroup));
        bannerGo.transform.SetParent(rootGo.transform, false);
        var bRt = bannerGo.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0f);
        bRt.anchorMax = new Vector2(0.5f, 0f);
        bRt.pivot     = new Vector2(0.5f, 0f);
        bRt.anchoredPosition = new Vector2(0f, 166f);
        bRt.sizeDelta = new Vector2(620f, 30f);
        itemBannerGroup = bannerGo.GetComponent<CanvasGroup>();
        itemBannerGroup.alpha = 0f;

        itemBannerText = MakeText("BannerText", bannerGo.transform, "", 19, FontStyle.Bold,
            new Color(1f, 0.95f, 0.80f, 1f), TextAnchor.MiddleCenter, useOutline: true);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UPDATE: INPUT 1-9, SCROLL MOUSE, PAKAI ITEM (KLIK KANAN / F), & ANIMASI
    // ─────────────────────────────────────────────────────────────────────────
    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (canvasGo != null && canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        if (boundInventory == null && Inventory.Instance != null)
        {
            BindInventory();
            RefreshSlotsFromInventory();
        }
        if (playerHealth == null) BindPlayerHealth();
        if (playerHunger == null) BindPlayerHunger();

        // Sembunyikan Hotbar dengan mulus saat Dialog, Pause Menu, Tas, Kerajinan, atau Konsol Command terbuka
        bool hiddenByOverlay =
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraCommandConsoleUI.IsAnyOpen ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (rootGroup != null)
        {
            float targetAlpha = hiddenByOverlay ? 0f : EldaraVideoSettings.EffectiveHudAlpha;
            rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 10f);
            bool visible = !hiddenByOverlay && !EldaraVideoSettings.HideHud;
            rootGroup.blocksRaycasts = visible;
            rootGroup.interactable   = visible;
        }

        RefreshStatusIcons();
        AnimateSelectionAndBars();

        if (hiddenByOverlay) return;

        var kb = Keyboard.current;
        var ms = Mouse.current;

        // 1. Pilih slot lewat pemetaan tombol Slot Panel Pilihan 1..9
        if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar1)) SelectSlot(0, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar2)) SelectSlot(1, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar3)) SelectSlot(2, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar4)) SelectSlot(3, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar5)) SelectSlot(4, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar6)) SelectSlot(5, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar7)) SelectSlot(6, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar8)) SelectSlot(7, true);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Hotbar9)) SelectSlot(8, true);

        // 2. Gulir roda mouse untuk berpindah slot (seperti Minecraft!)
        if (ms != null)
        {
            float scrollY = ms.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.1f)
            {
                int dir = scrollY > 0f ? -1 : 1;
                int next = (SelectedSlotIndex + dir + SlotCount) % SlotCount;
                SelectSlot(next, true);
            }
        }

        // 3. Pakai item konsumsi di slot aktif lewat pemetaan Gunakan Item atau tombol F
        //    (Hanya saat kursor terkunci gameplay & tidak baru dipakai menanam/menyiram/membajak di EldaraFarmingSystem!)
        bool gameplayLocked = Cursor.lockState == CursorLockMode.Locked;
        bool usePressed = (gameplayLocked && EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem)) ||
                          (kb != null && kb.fKey.wasPressedThisFrame);
        if (usePressed && !EldaraFarmingSystem.ConsumedUseThisFrame &&
            !string.IsNullOrEmpty(SelectedItemId) && Inventory.Instance != null)
        {
            var def = ItemDatabase.Get(SelectedItemId);
            if (def != null && def.isUsable)
            {
                Inventory.Instance.UseItem(SelectedItemId);
            }
        }

        // 4. Jatuhkan 1 item di slot aktif lewat pemetaan Jatuhkan Item (default Q — dilarang keras dipicu oleh Klik Kanan!)
        bool rightClickedThisFrame = ms != null && ms.rightButton.wasPressedThisFrame;
        if (gameplayLocked && !rightClickedThisFrame && !EldaraFarmingSystem.ConsumedUseThisFrame &&
            EldaraInputBindings.WasPressedThisFrame(ControlAction.DropItem) &&
            !string.IsNullOrEmpty(SelectedItemId) && Inventory.Instance != null)
        {
            Inventory.Instance.DropItem(SelectedItemId, 1);
        }
    }

    public void SelectSlot(int idx, bool showBanner)
    {
        SelectedSlotIndex = Mathf.Clamp(idx, 0, SlotCount - 1);
        for (int i = 0; i < SlotCount; i++)
        {
            if (slotVisuals[i] == null) continue;
            bool sel = (i == SelectedSlotIndex);
            slotVisuals[i].bg.color = sel
                ? new Color(0.18f, 0.22f, 0.32f, 0.96f)
                : new Color(0.10f, 0.13f, 0.20f, 0.88f);
        }

        if (showBanner)
        {
            string itemId = SelectedItemId;
            if (!string.IsNullOrEmpty(itemId) && itemBannerText != null)
            {
                var def = ItemDatabase.Get(itemId);
                string label = def != null ? def.name : itemId;
                if (def != null && def.isUsable)
                {
                    if (def.healAmount > 0f && def.hungerAmount > 0f)
                        label += $"   <color=#7CFF88>[Klik Kanan / F] +{def.healAmount:F0} HP • +{def.hungerAmount:F0} Kenyang</color>";
                    else if (def.hungerAmount > 0f)
                        label += $"   <color=#FFB866>[Klik Kanan / F] +{def.hungerAmount:F0} Kenyang</color>";
                    else if (def.healAmount > 0f)
                        label += $"   <color=#7CFF88>[Klik Kanan / F] +{def.healAmount:F0} HP</color>";
                }
                itemBannerText.text = label;
                itemBannerTimer = 2.4f;
                if (itemBannerGroup != null) itemBannerGroup.alpha = 1f;
            }
        }
    }

    public void RefreshSlotsFromInventory()
    {
        for (int i = 0; i < SlotCount; i++) slotItemIds[i] = null;

        if (Inventory.Instance != null)
        {
            var snap = Inventory.Instance.Snapshot();
            // Urutkan konsisten: Peralatan dulu, lalu Konsumsi, lalu Bahan, lalu Khusus (rapi & stabil!)
            var ordered = new List<(string id, int count, int priority)>();
            foreach (var kv in snap)
            {
                if (kv.Value <= 0) continue;
                var def = ItemDatabase.Get(kv.Key);
                int prio = def != null ? GetCategoryOrder(def.category) : 3;
                ordered.Add((kv.Key, kv.Value, prio));
            }
            ordered.Sort((a, b) =>
            {
                int c = a.priority.CompareTo(b.priority);
                return c != 0 ? c : string.CompareOrdinal(a.id, b.id);
            });

            int fill = Mathf.Min(SlotCount, ordered.Count);
            for (int i = 0; i < fill; i++)
            {
                slotItemIds[i] = ordered[i].id;
                ApplySlotVisual(i, ordered[i].id, ordered[i].count);
            }
            for (int i = fill; i < SlotCount; i++)
            {
                ApplySlotVisual(i, null, 0);
            }
        }
        else
        {
            for (int i = 0; i < SlotCount; i++) ApplySlotVisual(i, null, 0);
        }
    }

    private static int GetCategoryOrder(ItemCategory cat)
    {
        switch (cat)
        {
            case ItemCategory.Bahan:     return 0;
            case ItemCategory.Konsumsi:  return 1;
            case ItemCategory.Peralatan: return 2;
            case ItemCategory.Khusus:    return 3;
            default:                     return 4;
        }
    }

    private void ApplySlotVisual(int idx, string itemId, int count)
    {
        var sv = slotVisuals[idx];
        if (sv == null) return;

        if (string.IsNullOrEmpty(itemId) || count <= 0)
        {
            sv.icon.sprite = null;
            sv.icon.color = Color.clear;
            sv.countText.text = "";
            sv.durabilityRoot.SetActive(false);
            return;
        }

        var def = ItemDatabase.Get(itemId);
        sv.icon.sprite = def != null ? def.GetSprite() : EldaraItemIconFactory.GetItemIcon(itemId, Color.gray);
        sv.icon.color = Color.white;
        sv.countText.text = count > 1 ? count.ToString() : "";

        bool showDur = def != null && def.hasDurability && Inventory.Instance != null;
        sv.durabilityRoot.SetActive(showDur);
        if (showDur)
        {
            float dur = Inventory.Instance.GetDurability(itemId);
            sv.durabilityFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(dur, 0.08f, 1f), 1f);
            sv.durabilityFill.color = dur > 0.55f
                ? new Color(0.28f, 0.94f, 0.34f, 1f)
                : (dur > 0.28f ? new Color(0.98f, 0.84f, 0.20f, 1f) : new Color(0.96f, 0.24f, 0.24f, 1f));
            sv.icon.rectTransform.anchoredPosition = new Vector2(0f, 4f);
        }
        else
        {
            sv.icon.rectTransform.anchoredPosition = new Vector2(0f, 1f);
        }
    }

    private void RefreshXpImmediate(bool pop)
    {
        LoadXp();
        if (levelText != null)
            levelText.text = playerLevel > 0 ? playerLevel.ToString() : "";
        if (pop) levelPopTimer = 0.45f;
    }

    private void RefreshStatusIcons()
    {
        bool isCreative = EldaraWorldStore.IsCreativeMode;
        if (heartsRootGo != null && heartsRootGo.activeSelf == isCreative) heartsRootGo.SetActive(!isCreative);
        if (hungerRootGo != null && hungerRootGo.activeSelf == isCreative) hungerRootGo.SetActive(!isCreative);
        if (xpTrackGo != null && xpTrackGo.activeSelf == isCreative)       xpTrackGo.SetActive(!isCreative);
        if (levelText != null && levelText.gameObject.activeSelf == isCreative) levelText.gameObject.SetActive(!isCreative);

        if (isCreative) return;

        float dt = Time.unscaledDeltaTime;
        if (hpPulseTimer > 0f) hpPulseTimer = Mathf.Max(0f, hpPulseTimer - dt);
        if (hungerPulseTimer > 0f) hungerPulseTimer = Mathf.Max(0f, hungerPulseTimer - dt);

        // 1. Perbarui 10 Hati HP (Kiri Atas)
        if (playerHealth != null && heartIcons[0] != null)
        {
            float maxHp = Mathf.Max(1f, playerHealth.max);
            float curHp = Mathf.Clamp(playerHealth.Current, 0f, maxHp);
            int hpUnits = curHp <= 0.01f ? 0 : Mathf.Clamp(Mathf.CeilToInt((curHp / maxHp) * (StatusIconCount * 2)), 1, StatusIconCount * 2);

            if (lastHpUnits >= 0 && hpUnits != lastHpUnits) hpPulseTimer = 0.35f;
            lastHpUnits = hpUnits;

            bool lowHp = (curHp / maxHp) <= 0.25f && curHp > 0f;
            float tNow = Time.unscaledTime;

            for (int i = 0; i < StatusIconCount; i++)
            {
                int state = Mathf.Clamp(hpUnits - i * 2, 0, 2);
                if (heartStates[i] != state)
                {
                    heartStates[i] = state;
                    heartIcons[i].sprite = EldaraItemIconFactory.GetHeartIcon(state);
                }

                if (heartRts[i] != null)
                {
                    float yOff = lowHp ? Mathf.Sin(tNow * 12f + i * 1.15f) * 2.6f : 0f;
                    var p = heartRts[i].anchoredPosition;
                    heartRts[i].anchoredPosition = new Vector2(p.x, yOff);

                    float pulse = (hpPulseTimer > 0f && state > 0)
                        ? 1f + Mathf.Sin((hpPulseTimer / 0.35f) * Mathf.PI) * 0.16f
                        : 1f;
                    heartRts[i].localScale = Vector3.one * pulse;
                }
            }
        }

        // 2. Perbarui 10 Ikon Kelaparan (Kanan Atas)
        if (playerHunger != null && hungerIcons[0] != null)
        {
            float maxH = Mathf.Max(1f, playerHunger.max);
            float curH = Mathf.Clamp(playerHunger.Current, 0f, maxH);
            int hUnits = curH <= 0.01f ? 0 : Mathf.Clamp(Mathf.CeilToInt((curH / maxH) * (StatusIconCount * 2)), 1, StatusIconCount * 2);

            if (lastHungerUnits >= 0 && hUnits != lastHungerUnits) hungerPulseTimer = 0.35f;
            lastHungerUnits = hUnits;

            bool lowHunger = (curH / maxH) <= 0.25f;
            float tNow = Time.unscaledTime;

            for (int i = 0; i < StatusIconCount; i++)
            {
                int state = Mathf.Clamp(hUnits - i * 2, 0, 2);
                if (hungerStates[i] != state)
                {
                    hungerStates[i] = state;
                    hungerIcons[i].sprite = EldaraItemIconFactory.GetHungerIcon(state);
                }

                if (hungerRts[i] != null)
                {
                    float yOff = lowHunger ? Mathf.Sin(tNow * 11f + i * 1.25f) * 2.4f : 0f;
                    var p = hungerRts[i].anchoredPosition;
                    hungerRts[i].anchoredPosition = new Vector2(p.x, yOff);

                    float pulse = (hungerPulseTimer > 0f && state > 0)
                        ? 1f + Mathf.Sin((hungerPulseTimer / 0.35f) * Mathf.PI) * 0.16f
                        : 1f;
                    hungerRts[i].localScale = Vector3.one * pulse;
                }
            }
        }
    }

    private void AnimateSelectionAndBars()
    {
        float dt = Time.unscaledDeltaTime;

        // 1. Geser mulus bingkai seleksi & perbesar tipis slot aktif
        if (selectionFrameRt != null && slotVisuals[SelectedSlotIndex] != null)
        {
            Vector2 targetPos = slotVisuals[SelectedSlotIndex].root.anchoredPosition;
            selectionFrameRt.anchoredPosition = Vector2.Lerp(selectionFrameRt.anchoredPosition, targetPos, dt * 22f);
        }
        for (int i = 0; i < SlotCount; i++)
        {
            if (slotVisuals[i] == null) continue;
            float targetScale = (i == SelectedSlotIndex) ? 1.07f : 1.0f;
            slotVisuals[i].root.localScale = Vector3.Lerp(slotVisuals[i].root.localScale, Vector3.one * targetScale, dt * 18f);
        }

        // 2. Animasi mulus XP Bar & pop angka Level
        if (xpFillImg != null && xpFillRt != null)
        {
            float targetXpFill = Mathf.Clamp01(playerXp / XpRequiredForLevel(playerLevel));
            displayedXpFill = Mathf.Lerp(displayedXpFill, targetXpFill, dt * 8f);
            xpFillImg.enabled = displayedXpFill > 0.012f;
            xpFillRt.anchorMax = new Vector2(Mathf.Clamp(displayedXpFill, 0.025f, 1f), 1f);
        }
        if (levelText != null)
        {
            if (levelPopTimer > 0f)
            {
                levelPopTimer -= dt;
                float s = 1f + Mathf.Sin(Mathf.Clamp01(levelPopTimer / 0.45f) * Mathf.PI) * 0.35f;
                levelText.rectTransform.localScale = Vector3.one * s;
            }
            else
            {
                levelText.rectTransform.localScale = Vector3.one;
            }
        }

        // 3. Fade out halus nama item terpilih
        if (itemBannerGroup != null)
        {
            if (itemBannerTimer > 0f)
            {
                itemBannerTimer -= dt;
                itemBannerGroup.alpha = Mathf.Clamp01(itemBannerTimer / 0.45f);
            }
            else if (itemBannerGroup.alpha > 0f)
            {
                itemBannerGroup.alpha = 0f;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HELPER TEKS SDF TEXTMESHPRO TAJAM
    // ─────────────────────────────────────────────────────────────────────────
    private TextMeshProUGUI MakeText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color, TextAnchor align, bool useOutline = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: !useOutline, useOutline: useOutline);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style switch
        {
            FontStyle.Bold => FontStyles.Bold,
            FontStyle.Italic => FontStyles.Italic,
            FontStyle.BoldAndItalic => FontStyles.Bold | FontStyles.Italic,
            _ => FontStyles.Normal
        };
        t.color = color;
        t.alignment = align switch
        {
            TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
            TextAnchor.UpperCenter => TextAlignmentOptions.Top,
            TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
            TextAnchor.MiddleLeft => TextAlignmentOptions.MidlineLeft,
            TextAnchor.MiddleRight => TextAlignmentOptions.MidlineRight,
            TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
            TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
            TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
            _ => TextAlignmentOptions.Center
        };
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
