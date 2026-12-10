using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Layar pemilihan dunia ("MAIN" -> Dunia / Realms / Server) dan pembuatan/pengeditan dunia
/// ("BUAT DUNIA BARU" / "EDIT DUNIA") sebelum memasuki scene gameplay Desa Eldara.
/// Desain 100% membulat, modern, tanpa sudut kotak tajam, selaras dengan EldaraSettingsPanelUI.
/// </summary>
public class EldaraWorldHubUI : MonoBehaviour
{
    enum HubTab { Worlds, Realms, Servers }
    enum CreateTab { General, Advanced, Multiplayer, Cheats, ResourcePacks, BehaviorPacks, Experiments }

    // Palet modern konsisten dengan EldaraSettingsPanelUI
    static readonly Color ColBackdrop       = new Color(0.02f, 0.03f, 0.06f, 0.80f);
    static readonly Color ColShellBg        = new Color(0.14f, 0.15f, 0.18f, 0.99f);
    static readonly Color ColHeaderBg       = new Color(0.93f, 0.94f, 0.96f, 1.00f);
    static readonly Color ColHeaderInk      = new Color(0.13f, 0.14f, 0.18f, 1.00f);
    static readonly Color ColSidebarBg      = new Color(0.145f, 0.155f, 0.185f, 1.00f);
    static readonly Color ColContentBg      = new Color(0.185f, 0.195f, 0.230f, 1.00f);
    static readonly Color ColCardBg         = new Color(0.228f, 0.240f, 0.285f, 1.00f);
    static readonly Color ColCardHover      = new Color(0.258f, 0.274f, 0.330f, 1.00f);
    static readonly Color ColInputBg        = new Color(0.135f, 0.145f, 0.180f, 1.00f);
    static readonly Color ColDivider        = new Color(1.00f, 1.00f, 1.00f, 0.08f);
    static readonly Color ColTextPrimary    = new Color(0.96f, 0.97f, 0.99f, 1.00f);
    static readonly Color ColTextSecondary  = new Color(0.70f, 0.73f, 0.80f, 1.00f);
    static readonly Color ColTextMuted      = new Color(0.55f, 0.58f, 0.66f, 1.00f);
    static readonly Color ColAccentGreen    = new Color(0.22f, 0.65f, 0.28f, 1.00f);
    static readonly Color ColAccentGreenHi  = new Color(0.28f, 0.74f, 0.34f, 1.00f);
    static readonly Color ColAccentPurple   = new Color(0.47f, 0.34f, 0.90f, 1.00f);
    static readonly Color ColAccentDanger   = new Color(0.76f, 0.24f, 0.26f, 1.00f);
    static readonly Color ColAccentGold     = new Color(0.94f, 0.78f, 0.36f, 1.00f);
    static readonly Color ColTrackOff       = new Color(0.32f, 0.34f, 0.40f, 1.00f);
    static readonly Color ColTabActive      = new Color(0.27f, 0.30f, 0.37f, 1.00f);
    static readonly Color ColTabIdle        = new Color(0.20f, 0.21f, 0.26f, 0.25f);
    static readonly Color ColPillTray       = new Color(0.14f, 0.15f, 0.19f, 1.00f);
    static readonly Color ColSoftBtnBg      = new Color(0.91f, 0.92f, 0.95f, 1.00f);

    // Callbacks
    Action onBackToMainMenu;
    Action<EldaraWorldProfile> onLaunchWorld;

    // Root screen views
    GameObject hubScreen;
    GameObject createScreen;

    // Hub Screen refs
    HubTab activeHubTab = HubTab.Worlds;
    Image[] hubTabBgs = new Image[3];
    TextMeshProUGUI[] hubTabLabels = new TextMeshProUGUI[3];
    GameObject hubWorldsView;
    GameObject hubRealmsView;
    GameObject hubServersView;
    GameObject infoBannerGo;
    TextMeshProUGUI infoBannerText;
    Transform worldsGridParent;
    TextMeshProUGUI worldsCountSubLabel;
    Image storagePillBg;
    TextMeshProUGUI storagePillLabel;
    GameObject hubToastGo;
    TextMeshProUGUI hubToastText;
    float hubToastTimer;

    // Create / Edit Screen refs
    bool isEditingExisting;
    bool pendingDeleteConfirm;
    EldaraWorldProfile workingProfile;
    CreateTab activeCreateTab = CreateTab.General;

    TextMeshProUGUI createHeaderTitle;
    RawImage previewRawImg;
    TextMeshProUGUI previewBadgeText;
    TextMeshProUGUI primaryActionBtnLabel;
    GameObject realmsBtnGo;
    GameObject deleteBtnGo;
    TextMeshProUGUI deleteBtnLabel;
    Image deleteBtnBg;

    ScrollRect createScrollRect;
    RectTransform createContentRt;
    GameObject[] createTabSections = new GameObject[7];

    class SidebarTabEntry
    {
        public CreateTab tab;
        public Image bg;
        public Image accentBar;
        public TextMeshProUGUI label;
    }
    readonly List<SidebarTabEntry> createSidebarTabs = new List<SidebarTabEntry>();

    // Animated smooth pill toggles
    class PillToggleCtrl
    {
        public bool isOn;
        public float animT;
        public Image trackImg;
        public RectTransform knobRt;
        public TextMeshProUGUI onGlyph;
        public TextMeshProUGUI offGlyph;
        public Action<bool> onChanged;

        public void SetWithoutNotify(bool value, bool instant = false)
        {
            isOn = value;
            if (instant)
            {
                animT = value ? 1f : 0f;
                ApplyVisual();
            }
        }

        public void ApplyVisual()
        {
            if (trackImg != null)
                trackImg.color = Color.Lerp(ColTrackOff, ColAccentGreen, animT);
            if (knobRt != null)
                knobRt.anchoredPosition = new Vector2(Mathf.Lerp(-20f, 20f, animT), 0f);
            if (onGlyph != null)
                onGlyph.color = new Color(1f, 1f, 1f, animT * 0.94f);
            if (offGlyph != null)
                offGlyph.color = new Color(0.84f, 0.87f, 0.92f, (1f - animT) * 0.80f);
        }
    }
    readonly List<PillToggleCtrl> pillToggles = new List<PillToggleCtrl>();

    class SegmentedSelectorCtrl
    {
        public Image[] pillBgs;
        public TextMeshProUGUI[] pillLabels;
        public int selectedIndex;
        public Action<int> onSelected;

        public void SetSelectedWithoutNotify(int index)
        {
            selectedIndex = Mathf.Clamp(index, 0, pillBgs.Length - 1);
            for (int i = 0; i < pillBgs.Length; i++)
            {
                bool active = i == selectedIndex;
                if (pillBgs[i] != null)
                    pillBgs[i].color = active ? ColAccentGreen : new Color(0.20f, 0.21f, 0.26f, 0.0f);
                if (pillLabels[i] != null)
                {
                    pillLabels[i].color = active ? Color.white : ColTextSecondary;
                    pillLabels[i].fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                }
            }
        }
    }

    // Form control handles (Create / Edit World)
    TMP_InputField worldNameInput;
    SegmentedSelectorCtrl gameModeSelector;
    TextMeshProUGUI gameModeDescLabel;
    SegmentedSelectorCtrl difficultySelector;
    TextMeshProUGUI difficultyDescLabel;
    PillToggleCtrl hardcoreToggle;

    TMP_InputField seedInput;
    PillToggleCtrl flatWorldToggle;
    PillToggleCtrl startingMapToggle;
    PillToggleCtrl bonusChestToggle;
    PillToggleCtrl showCoordsToggle;
    PillToggleCtrl showDaysToggle;
    PillToggleCtrl unlockRecipesToggle;
    PillToggleCtrl fireSpreadsToggle;
    PillToggleCtrl tntExplodesToggle;
    PillToggleCtrl mobLootToggle;
    PillToggleCtrl naturalRegenToggle;
    PillToggleCtrl tileDropsToggle;
    PillToggleCtrl skipNightToggle;
    Slider sleepPctSlider;
    TextMeshProUGUI sleepPctValLabel;
    PillToggleCtrl immediateRespawnToggle;
    PillToggleCtrl respawnBlocksToggle;
    TMP_InputField respawnRadiusInput;
    SegmentedSelectorCtrl simDistSelector;
    TextMeshProUGUI simDistDescLabel;

    PillToggleCtrl cheatsMasterToggle;
    CanvasGroup cheatOptionsGroup;
    SegmentedSelectorCtrl daylightSelector;
    TextMeshProUGUI daylightDescLabel;
    PillToggleCtrl keepInventoryToggle;
    PillToggleCtrl mobSpawningToggle;
    PillToggleCtrl mobGriefingToggle;
    PillToggleCtrl entityDropsToggle;
    PillToggleCtrl weatherCycleToggle;
    PillToggleCtrl commandBlocksToggle;
    PillToggleCtrl educationToggle;
    TMP_InputField randomTickInput;

    // Runtime texture cache (cleaned up cleanly in OnDestroy)
    readonly Dictionary<string, Texture2D> thumbCache = new Dictionary<string, Texture2D>();

    public bool IsOpen => gameObject.activeSelf;

    public static EldaraWorldHubUI Create(
        Transform parent,
        Action onBackToMainMenu,
        Action<EldaraWorldProfile> onLaunchWorld)
    {
        var go = new GameObject("WorldHubOverlay", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>());

        var ui = go.AddComponent<EldaraWorldHubUI>();
        ui.onBackToMainMenu = onBackToMainMenu;
        ui.onLaunchWorld = onLaunchWorld;
        ui.BuildLayout();
        EldaraLocalStorage.OnStorageLocationChanged += ui.HandleStorageLocationChanged;
        ui.RefreshStorageIndicator();
        return ui;
    }

    public void OpenHub()
    {
        gameObject.SetActive(true);
        if (createScreen != null) createScreen.SetActive(false);
        if (hubScreen != null) hubScreen.SetActive(true);
        pendingDeleteConfirm = false;
        SelectHubTab(HubTab.Worlds);
        RefreshStorageIndicator();
        RebuildWorldCards();
    }

    public void HandleEscape()
    {
        // Jika pemain sedang mengetik di kolom teks, ESC cukup melepas fokus kolom dulu
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            return;
        }

        if (createScreen != null && createScreen.activeSelf)
        {
            OpenHub();
            return;
        }

        onBackToMainMenu?.Invoke();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime * 15f;
        for (int i = 0; i < pillToggles.Count; i++)
        {
            var t = pillToggles[i];
            float target = t.isOn ? 1f : 0f;
            if (!Mathf.Approximately(t.animT, target))
            {
                t.animT = Mathf.MoveTowards(t.animT, target, dt);
                t.ApplyVisual();
            }
        }

        if (hubToastTimer > 0f)
        {
            hubToastTimer -= Time.unscaledDeltaTime;
            if (hubToastTimer <= 0f && hubToastGo != null)
                hubToastGo.SetActive(false);
        }
    }

    void OnDestroy()
    {
        EldaraLocalStorage.OnStorageLocationChanged -= HandleStorageLocationChanged;
        foreach (var kv in thumbCache)
        {
            if (kv.Value != null) Destroy(kv.Value);
        }
        thumbCache.Clear();
    }

    void HandleStorageLocationChanged(EldaraStorageLocation next)
    {
        if (this == null) return;
        RefreshStorageIndicator();
        if (gameObject.activeInHierarchy)
            RebuildWorldCards();
    }

    void RefreshStorageIndicator()
    {
        var loc = EldaraLocalStorage.Location;
        bool isExternal = loc == EldaraStorageLocation.DeviceExternal;

        if (infoBannerText != null)
        {
            infoBannerText.text = isExternal
                ? "Penyimpanan: Internal HP / Laptop (Eksternal)  •  Data dunia tersimpan di folder perangkat dan TIDAK hilang meski game dihapus."
                : "Penyimpanan: Internal Game (Aplikasi)  •  Jika game dihapus / di-uninstall, semua data dunia di lokasi ini akan ikut hilang.";
        }

        if (storagePillBg != null && storagePillLabel != null)
        {
            if (isExternal)
            {
                storagePillBg.color = new Color(0.15f, 0.42f, 0.25f, 0.94f);
                storagePillLabel.text = "Simpan: Internal HP / Laptop  ⇄";
                storagePillLabel.color = new Color(0.76f, 0.99f, 0.82f, 1f);
            }
            else
            {
                storagePillBg.color = new Color(0.34f, 0.28f, 0.17f, 0.94f);
                storagePillLabel.text = "Simpan: Internal Game  ⇄";
                storagePillLabel.color = ColAccentGold;
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  BANGUN STRUKTUR UTAMA (HUB + CREATE WORLD)
    // ═══════════════════════════════════════════════════════════════════════
    void BuildLayout()
    {
        var backdrop = MakeImage("Backdrop", transform, ColBackdrop, null);
        Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;

        var shellSprite = EldaraItemIconFactory.GetRoundedPanelSprite(
            26, withTopGloss: false, withBorder: true, borderCol: new Color(1f, 1f, 1f, 0.12f));
        var shell = MakeImage("WorldHubWindow", transform, ColShellBg, shellSprite, Image.Type.Sliced);
        Center(shell.rectTransform, new Vector2(1560f, 900f), Vector2.zero);
        var shadow = shell.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.62f);
        shadow.effectDistance = new Vector2(0f, -10f);

        BuildHubScreen(shell.transform);
        BuildCreateScreen(shell.transform);

        // Toast mengambang halus di bagian bawah jendela
        BuildFloatingToast(shell.transform);

        if (createScreen != null) createScreen.SetActive(false);
    }

    void BuildFloatingToast(Transform parent)
    {
        var pill = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var bg = MakeImage("ToastPill", parent, new Color(0.11f, 0.13f, 0.18f, 0.96f), pill, Image.Type.Sliced);
        var rt = bg.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 22f);
        rt.sizeDelta = new Vector2(640f, 46f);
        bg.raycastTarget = false;

        hubToastText = MakeTMP("ToastText", bg.transform, "", 17f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(hubToastText.rectTransform, 18f, 4f);
        hubToastText.raycastTarget = false;

        hubToastGo = bg.gameObject;
        hubToastGo.SetActive(false);
    }

    void ShowInlineToast(string msg, float seconds = 2.8f)
    {
        if (hubToastGo == null || hubToastText == null) return;
        hubToastText.text = msg;
        hubToastGo.SetActive(true);
        hubToastTimer = seconds;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  LAYAR 1: "MAIN" (WORLD HUB — DUNIA / REALMS / SERVER)
    // ═══════════════════════════════════════════════════════════════════════
    void BuildHubScreen(Transform shellParent)
    {
        hubScreen = new GameObject("HubScreen", typeof(RectTransform));
        hubScreen.transform.SetParent(shellParent, false);
        Stretch(hubScreen.GetComponent<RectTransform>());

        // Header terang membulat di atas (< Kembali | MAIN | Sosial (0))
        BuildTopHeader(hubScreen.transform, "MAIN", () => onBackToMainMenu?.Invoke(), out _);

        // Body utama
        var body = new GameObject("HubBody", typeof(RectTransform));
        body.transform.SetParent(hubScreen.transform, false);
        var bodyRt = body.GetComponent<RectTransform>();
        bodyRt.anchorMin = Vector2.zero;
        bodyRt.anchorMax = Vector2.one;
        bodyRt.offsetMin = new Vector2(2f, 2f);
        bodyRt.offsetMax = new Vector2(-2f, -84f);

        var bodyBg = body.AddComponent<Image>();
        bodyBg.sprite = EldaraItemIconFactory.GetSelectiveRoundedSprite(24, false, false, true, true);
        bodyBg.type = Image.Type.Sliced;
        bodyBg.color = ColContentBg;
        bodyBg.raycastTarget = false;

        // ── Strip 3 Tab Atas (Dunia (N) | Realms | Server) ──
        var tabTraySprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var tabTray = MakeImage("HubTabTray", body.transform, ColPillTray, tabTraySprite, Image.Type.Sliced);
        var ttRt = tabTray.rectTransform;
        ttRt.anchorMin = new Vector2(0f, 1f);
        ttRt.anchorMax = new Vector2(1f, 1f);
        ttRt.pivot = new Vector2(0.5f, 1f);
        ttRt.anchoredPosition = new Vector2(0f, -18f);
        ttRt.sizeDelta = new Vector2(-56f, 56f);

        var tabRow = tabTray.gameObject.AddComponent<HorizontalLayoutGroup>();
        tabRow.padding = new RectOffset(6, 6, 6, 6);
        tabRow.spacing = 8f;
        tabRow.childControlWidth = true;
        tabRow.childControlHeight = true;
        tabRow.childForceExpandWidth = true;
        tabRow.childForceExpandHeight = true;

        string[] tabTitles = { "Dunia (1)", "Realms", "Server" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var btnImg = MakeImage($"HubTab_{i}", tabTray.transform, ColTabIdle, tabTraySprite, Image.Type.Sliced);
            var btn = btnImg.gameObject.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(() => SelectHubTab((HubTab)idx));

            var lbl = MakeTMP("Label", btnImg.transform, tabTitles[i], 20f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(lbl.rectTransform, 10f, 0f);
            lbl.raycastTarget = false;

            hubTabBgs[i] = btnImg;
            hubTabLabels[i] = lbl;
        }

        // Container isi tab (di bawah tab strip)
        var tabContentRoot = new GameObject("HubTabContent", typeof(RectTransform));
        tabContentRoot.transform.SetParent(body.transform, false);
        var tcRt = tabContentRoot.GetComponent<RectTransform>();
        tcRt.anchorMin = Vector2.zero;
        tcRt.anchorMax = Vector2.one;
        tcRt.offsetMin = new Vector2(28f, 20f);
        tcRt.offsetMax = new Vector2(-28f, -88f);

        BuildHubWorldsTab(tabContentRoot.transform);
        BuildHubInfoTab(tabContentRoot.transform, "RealmsView",
            "REALMS DESA ELDARA",
            "Server pribadi awan untuk bermain bersama teman kapan saja tanpa perlu host lokal.\nFitur Realms belum diaktifkan pada build offline ini — jelajahi atau buat dunia lokal di tab Dunia.",
            "Kembali ke Tab Dunia", () => SelectHubTab(HubTab.Worlds), out hubRealmsView);
        BuildHubInfoTab(tabContentRoot.transform, "ServersView",
            "SERVER KOMUNITAS",
            "Mode petualangan multipemain lintas server sedang dalam tahap pengembangan.\nSaat ini seluruh petualangan Legenda Desa Eldara tersimpan aman di perangkatmu pada tab Dunia.",
            "+ Buat Dunia Baru", () => OpenCreateOrEdit(null, isNew: true), out hubServersView);
    }

    void BuildHubWorldsTab(Transform parent)
    {
        hubWorldsView = new GameObject("WorldsView", typeof(RectTransform));
        hubWorldsView.transform.SetParent(parent, false);
        Stretch(hubWorldsView.GetComponent<RectTransform>());

        var vlg = hubWorldsView.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 16f;
        vlg.padding = new RectOffset(0, 0, 4, 0);
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // 1. Banner info membulat yang dapat ditutup
        var bannerSprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, false, true, new Color(1f, 1f, 1f, 0.08f));
        var banner = MakeImage("InfoBanner", hubWorldsView.transform, new Color(0.14f, 0.15f, 0.20f, 0.96f), bannerSprite, Image.Type.Sliced);
        var bLe = banner.gameObject.AddComponent<LayoutElement>();
        bLe.minHeight = 62f;
        bLe.preferredHeight = 62f;
        infoBannerGo = banner.gameObject;

        infoBannerText = MakeTMP("BannerMsg", banner.transform,
            EldaraLocalStorage.GetBehaviorSummary(EldaraLocalStorage.Location),
            16.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.Center);
        var btRt = infoBannerText.rectTransform;
        btRt.anchorMin = Vector2.zero;
        btRt.anchorMax = Vector2.one;
        btRt.offsetMin = new Vector2(46f, 6f);
        btRt.offsetMax = new Vector2(-56f, -6f);
        infoBannerText.raycastTarget = false;

        var closeBtnImg = MakeImage("DismissBannerBtn", banner.transform, new Color(1f, 1f, 1f, 0.09f), EldaraItemIconFactory.GetCircleSprite(), Image.Type.Simple);
        var cbRt = closeBtnImg.rectTransform;
        cbRt.anchorMin = cbRt.anchorMax = new Vector2(1f, 0.5f);
        cbRt.pivot = new Vector2(1f, 0.5f);
        cbRt.anchoredPosition = new Vector2(-14f, 0f);
        cbRt.sizeDelta = new Vector2(34f, 34f);
        var cbBtn = closeBtnImg.gameObject.AddComponent<Button>();
        cbBtn.targetGraphic = closeBtnImg;
        cbBtn.onClick.AddListener(() => { if (infoBannerGo != null) infoBannerGo.SetActive(false); });
        var cbX = MakeTMP("X", closeBtnImg.transform, "✕", 16f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(cbX.rectTransform);
        cbX.raycastTarget = false;

        // 2. Baris Aksi (Info ringkas di kiri + Tombol hijau "+ Buat dunia baru" di kanan)
        var actionRow = new GameObject("ActionRow", typeof(RectTransform));
        actionRow.transform.SetParent(hubWorldsView.transform, false);
        var arLe = actionRow.AddComponent<LayoutElement>();
        arLe.minHeight = 56f;
        arLe.preferredHeight = 56f;

        var badgePill = MakeImage("CountPill", actionRow.transform, ColCardBg, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var bpRt = badgePill.rectTransform;
        bpRt.anchorMin = bpRt.anchorMax = new Vector2(0f, 0.5f);
        bpRt.pivot = new Vector2(0f, 0.5f);
        bpRt.anchoredPosition = Vector2.zero;
        bpRt.sizeDelta = new Vector2(360f, 46f);
        badgePill.raycastTarget = false;

        worldsCountSubLabel = MakeTMP("CountLabel", badgePill.transform, "Klik kartu dunia untuk langsung bermain", 16f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.Center);
        Stretch(worldsCountSubLabel.rectTransform, 14f, 0f);
        worldsCountSubLabel.raycastTarget = false;

        // Pill lokasi penyimpanan lokal ala Minecraft (klik untuk beralih Internal Game <-> Internal HP/Laptop)
        storagePillBg = MakeImage("StorageLocationPill", actionRow.transform, ColCardBg, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var cpRt = storagePillBg.rectTransform;
        cpRt.anchorMin = cpRt.anchorMax = new Vector2(0f, 0.5f);
        cpRt.pivot = new Vector2(0f, 0.5f);
        cpRt.anchoredPosition = new Vector2(374f, 0f);
        cpRt.sizeDelta = new Vector2(328f, 46f);
        var cpBtn = storagePillBg.gameObject.AddComponent<Button>();
        cpBtn.targetGraphic = storagePillBg;
        cpBtn.onClick.AddListener(() =>
        {
            var next = EldaraLocalStorage.IsDeviceExternal
                ? EldaraStorageLocation.AppInternal
                : EldaraStorageLocation.DeviceExternal;
            if (EldaraLocalStorage.TrySetLocation(next, out string msg))
            {
                RefreshStorageIndicator();
                RebuildWorldCards();
                if (infoBannerGo != null) infoBannerGo.SetActive(true);
            }
            ShowInlineToast(msg);
        });

        storagePillLabel = MakeTMP("StorageLabel", storagePillBg.transform, "Simpan: Internal Game  ⇄", 15f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(storagePillLabel.rectTransform, 14f, 0f);
        storagePillLabel.raycastTarget = false;

        // Tombol hijau besar membulat: "+ Buat dunia baru"
        var createBtn = MakeRoundedPillButton("CreateNewWorldBtn", actionRow.transform, "+  Buat dunia baru",
            ColAccentGreen, Color.white, 20f, () => OpenCreateOrEdit(null, isNew: true));
        var crRt = createBtn.GetComponent<RectTransform>();
        crRt.anchorMin = crRt.anchorMax = new Vector2(1f, 0.5f);
        crRt.pivot = new Vector2(1f, 0.5f);
        crRt.anchoredPosition = Vector2.zero;
        crRt.sizeDelta = new Vector2(310f, 52f);

        // 3. ScrollRect berisi Grid kartu dunia (3 kolom membulat elegan)
        var scrollGo = new GameObject("WorldsScroll", typeof(RectTransform));
        scrollGo.transform.SetParent(hubWorldsView.transform, false);
        var scLe = scrollGo.AddComponent<LayoutElement>();
        scLe.flexibleHeight = 1f;
        scLe.minHeight = 320f;

        var sr = scrollGo.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 36f;

        var vp = new GameObject("Viewport", typeof(RectTransform));
        vp.transform.SetParent(scrollGo.transform, false);
        var vpRt = vp.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = Vector2.zero;
        vpRt.offsetMax = new Vector2(-18f, 0f);
        vp.AddComponent<RectMask2D>();
        var vpImg = vp.AddComponent<Image>();
        vpImg.color = Color.clear;

        var gridGo = new GameObject("WorldGrid", typeof(RectTransform));
        gridGo.transform.SetParent(vp.transform, false);
        var gRt = gridGo.GetComponent<RectTransform>();
        gRt.anchorMin = new Vector2(0f, 1f);
        gRt.anchorMax = new Vector2(1f, 1f);
        gRt.pivot = new Vector2(0.5f, 1f);
        gRt.anchoredPosition = Vector2.zero;
        gRt.sizeDelta = new Vector2(0f, 0f);

        var grid = gridGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(468f, 290f);
        grid.spacing = new Vector2(20f, 20f);
        grid.padding = new RectOffset(4, 4, 4, 16);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;

        var csf = gridGo.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        sr.viewport = vpRt;
        sr.content = gRt;
        AttachSlimScrollbar(scrollGo.transform, sr);

        worldsGridParent = gridGo.transform;
    }

    void BuildHubInfoTab(Transform parent, string name, string heading, string bodyMsg, string ctaLabel, Action ctaAction, out GameObject outGo)
    {
        var panel = new GameObject(name, typeof(RectTransform));
        panel.transform.SetParent(parent, false);
        Stretch(panel.GetComponent<RectTransform>());
        outGo = panel;

        var cardSprite = EldaraItemIconFactory.GetRoundedPanelSprite(22, false, true, new Color(1f, 1f, 1f, 0.09f));
        var card = MakeImage("InfoCard", panel.transform, ColCardBg, cardSprite, Image.Type.Sliced);
        Center(card.rectTransform, new Vector2(820f, 320f), new Vector2(0f, 20f));

        var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(42, 42, 40, 36);
        vlg.spacing = 18f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var titleTmp = MakeTMP("Title", card.transform, heading, 26f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.Center);
        AddFixedHeight(titleTmp.gameObject, 36f);

        var descTmp = MakeTMP("Desc", card.transform, bodyMsg, 18f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.Center);
        descTmp.textWrappingMode = TextWrappingModes.Normal;
        AddFixedHeight(descTmp.gameObject, 88f);

        var btnHolder = new GameObject("BtnRow", typeof(RectTransform));
        btnHolder.transform.SetParent(card.transform, false);
        AddFixedHeight(btnHolder, 54f);

        var ctaBtn = MakeRoundedPillButton("CtaBtn", btnHolder.transform, ctaLabel, ColAccentGreen, Color.white, 19f, ctaAction);
        Center(ctaBtn.GetComponent<RectTransform>(), new Vector2(280f, 50f), Vector2.zero);
    }

    void SelectHubTab(HubTab tab)
    {
        activeHubTab = tab;
        for (int i = 0; i < 3; i++)
        {
            bool active = (int)tab == i;
            if (hubTabBgs[i] != null)
                hubTabBgs[i].color = active ? ColAccentGreen : new Color(0.20f, 0.21f, 0.26f, 0.0f);
            if (hubTabLabels[i] != null)
                hubTabLabels[i].color = active ? Color.white : ColTextSecondary;
        }
        if (hubWorldsView != null) hubWorldsView.SetActive(tab == HubTab.Worlds);
        if (hubRealmsView != null) hubRealmsView.SetActive(tab == HubTab.Realms);
        if (hubServersView != null) hubServersView.SetActive(tab == HubTab.Servers);
    }

    void RebuildWorldCards()
    {
        if (worldsGridParent == null) return;
        for (int i = worldsGridParent.childCount - 1; i >= 0; i--)
            Destroy(worldsGridParent.GetChild(i).gameObject);

        var worlds = EldaraWorldStore.GetAllWorlds();
        string locShort = EldaraLocalStorage.GetShortDisplayName(EldaraLocalStorage.Location);
        if (hubTabLabels[0] != null)
            hubTabLabels[0].text = $"Dunia ({worlds.Count})";
        if (worldsCountSubLabel != null)
            worldsCountSubLabel.text = worlds.Count > 0
                ? $"{worlds.Count} dunia di {locShort}  •  Klik untuk main"
                : $"0 dunia di {locShort}  •  Buat baru atau salin";

        if (worlds.Count == 0)
        {
            BuildEmptyStorageHelperCard(worldsGridParent);
            return;
        }

        for (int i = 0; i < worlds.Count; i++)
        {
            BuildWorldCard(worldsGridParent, worlds[i]);
        }
    }

    void BuildEmptyStorageHelperCard(Transform parent)
    {
        var loc = EldaraLocalStorage.Location;
        var otherLoc = loc == EldaraStorageLocation.DeviceExternal
            ? EldaraStorageLocation.AppInternal
            : EldaraStorageLocation.DeviceExternal;
        int otherCount = EldaraLocalStorage.CountWorldsInLocation(otherLoc);

        var cardSprite = EldaraItemIconFactory.GetRoundedPanelSprite(20, false, true, new Color(1f, 1f, 1f, 0.14f));
        var cardImg = MakeImage("EmptyStorageCard", parent, ColCardBg, cardSprite, Image.Type.Sliced);

        var vlg = cardImg.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 28, 24);
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var title = MakeTMP("Title", cardImg.transform,
            $"Belum ada dunia di {EldaraLocalStorage.GetShortDisplayName(loc)}",
            19.5f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.Center);
        title.textWrappingMode = TextWrappingModes.Normal;
        AddFixedHeight(title.gameObject, 52f);

        string descStr = otherCount > 0
            ? $"Terdapat {otherCount} dunia di {EldaraLocalStorage.GetShortDisplayName(otherLoc)}. Salin ke lokasi ini atau buat dunia baru."
            : "Klik '+ Buat dunia baru' di kanan atas untuk memulai petualangan di lokasi penyimpanan ini.";
        var desc = MakeTMP("Desc", cardImg.transform, descStr, 15f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.Center);
        desc.textWrappingMode = TextWrappingModes.Normal;
        AddFixedHeight(desc.gameObject, 74f);

        var btnRow = new GameObject("BtnRow", typeof(RectTransform));
        btnRow.transform.SetParent(cardImg.transform, false);
        AddFixedHeight(btnRow, 48f);

        if (otherCount > 0)
        {
            var copyBtn = MakeRoundedPillButton("CopyFromOtherBtn", btnRow.transform,
                $"Salin {otherCount} Dunia ke Sini", ColAccentGreen, Color.white, 16f, () =>
                {
                    EldaraLocalStorage.CopyWorldsBetween(otherLoc, loc, out _, out string msg);
                    RebuildWorldCards();
                    ShowInlineToast(msg);
                });
            Center(copyBtn.GetComponent<RectTransform>(), new Vector2(260f, 44f), Vector2.zero);
        }
        else
        {
            var newBtn = MakeRoundedPillButton("CreateFirstBtn", btnRow.transform,
                "+  Buat Dunia Baru", ColAccentGreen, Color.white, 16f, () => OpenCreateOrEdit(null, isNew: true));
            Center(newBtn.GetComponent<RectTransform>(), new Vector2(230f, 44f), Vector2.zero);
        }
    }

    void BuildWorldCard(Transform parent, EldaraWorldProfile world)
    {
        var cardSprite = EldaraItemIconFactory.GetRoundedPanelSprite(20, false, true, new Color(1f, 1f, 1f, 0.11f));
        var cardImg = MakeImage($"WorldCard_{world.id}", parent, ColCardBg, cardSprite, Image.Type.Sliced);

        var cardBtn = cardImg.gameObject.AddComponent<Button>();
        cardBtn.targetGraphic = cardImg;
        var cb = cardBtn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.07f, 1.07f, 1.09f, 1f);
        cb.pressedColor = new Color(0.92f, 0.92f, 0.95f, 1f);
        cardBtn.colors = cb;
        cardBtn.onClick.AddListener(() => LaunchSelectedWorld(world));

        // Area pratinjau pemandangan di bagian atas kartu (membulat atas via Mask)
        var thumbFrame = MakeImage("ThumbFrame", cardImg.transform, Color.white,
            EldaraItemIconFactory.GetSelectiveRoundedSprite(18, true, true, false, false), Image.Type.Sliced);
        var tfRt = thumbFrame.rectTransform;
        tfRt.anchorMin = new Vector2(0f, 1f);
        tfRt.anchorMax = new Vector2(1f, 1f);
        tfRt.pivot = new Vector2(0.5f, 1f);
        tfRt.anchoredPosition = new Vector2(0f, -6f);
        tfRt.sizeDelta = new Vector2(-12f, 184f);
        var mask = thumbFrame.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;
        thumbFrame.raycastTarget = false;

        var rawGo = new GameObject("ScenicRaw", typeof(RectTransform));
        rawGo.transform.SetParent(thumbFrame.transform, false);
        var raw = rawGo.AddComponent<RawImage>();
        Stretch(raw.rectTransform);
        raw.texture = GetOrCreateWorldThumbnail(world.seed, world.flatWorld);
        raw.raycastTarget = false;

        // Gradien gelap tipis di bawah thumbnail agar badge mode selalu jelas terbaca
        var grad = MakeImage("ThumbFooterShade", thumbFrame.transform, new Color(0.03f, 0.04f, 0.08f, 0.42f), null);
        var grRt = grad.rectTransform;
        grRt.anchorMin = new Vector2(0f, 0f);
        grRt.anchorMax = new Vector2(1f, 0f);
        grRt.pivot = new Vector2(0.5f, 0f);
        grRt.anchoredPosition = Vector2.zero;
        grRt.sizeDelta = new Vector2(0f, 44f);
        grad.raycastTarget = false;

        // Pill badge Mode Permainan di pojok kiri bawah thumbnail
        Color modeCol = world.hardcore
            ? new Color(0.76f, 0.22f, 0.24f, 0.94f)
            : (world.gameMode == 1 ? new Color(0.24f, 0.56f, 0.88f, 0.94f) : new Color(0.14f, 0.16f, 0.21f, 0.88f));
        var modePill = MakeImage("ModeBadge", thumbFrame.transform, modeCol, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var mpRt = modePill.rectTransform;
        mpRt.anchorMin = mpRt.anchorMax = new Vector2(0f, 0f);
        mpRt.pivot = new Vector2(0f, 0f);
        mpRt.anchoredPosition = new Vector2(12f, 10f);
        mpRt.sizeDelta = new Vector2(154f, 30f);
        modePill.raycastTarget = false;

        var modeTxt = MakeTMP("ModeTxt", modePill.transform, world.GetModeBadgeText(), 14f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(modeTxt.rectTransform, 8f, 0f);
        modeTxt.raycastTarget = false;

        bool hasSavedProgress = EldaraWorldStore.HasSaveFile(world.id);

        // Label kecil "▶ Lanjut" / "▶ Mulai" di pojok kanan atas thumbnail
        Color playBadgeCol = hasSavedProgress
            ? new Color(0.18f, 0.62f, 0.26f, 0.94f)
            : new Color(0.22f, 0.48f, 0.80f, 0.92f);
        var playHint = MakeImage("PlayHint", thumbFrame.transform, playBadgeCol, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var phRt = playHint.rectTransform;
        phRt.anchorMin = phRt.anchorMax = new Vector2(1f, 1f);
        phRt.pivot = new Vector2(1f, 1f);
        phRt.anchoredPosition = new Vector2(-12f, -12f);
        phRt.sizeDelta = new Vector2(108f, 28f);
        playHint.raycastTarget = false;

        var phTxt = MakeTMP("PlayTxt", playHint.transform, hasSavedProgress ? "▶ Lanjut" : "▶ Mulai", 13.5f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(phTxt.rectTransform);
        phTxt.raycastTarget = false;

        // Footer kartu: Nama dunia + hari/tanggal/kesulitan di kiri, tombol Edit membulat di kanan
        var footer = new GameObject("CardFooter", typeof(RectTransform));
        footer.transform.SetParent(cardImg.transform, false);
        var ftRt = footer.GetComponent<RectTransform>();
        ftRt.anchorMin = new Vector2(0f, 0f);
        ftRt.anchorMax = new Vector2(1f, 0f);
        ftRt.pivot = new Vector2(0.5f, 0f);
        ftRt.anchoredPosition = new Vector2(0f, 6f);
        ftRt.sizeDelta = new Vector2(-24f, 88f);

        var nameTxt = MakeTMP("WorldName", footer.transform, world.worldName, 21f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        var nRt = nameTxt.rectTransform;
        nRt.anchorMin = new Vector2(0f, 1f);
        nRt.anchorMax = new Vector2(1f, 1f);
        nRt.pivot = new Vector2(0f, 1f);
        nRt.anchoredPosition = new Vector2(4f, -10f);
        nRt.sizeDelta = new Vector2(-118f, 34f);
        nameTxt.overflowMode = TextOverflowModes.Ellipsis;
        nameTxt.raycastTarget = false;

        string sub = hasSavedProgress
            ? $"Hari {Mathf.Max(1, world.savedDay)}  •  {world.GetDifficultyText()}  •  {world.lastPlayed}"
            : $"Dunia Baru  •  {world.GetDifficultyText()}";
        var subTxt = MakeTMP("WorldSub", footer.transform, sub, 14.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        var sRt = subTxt.rectTransform;
        sRt.anchorMin = new Vector2(0f, 1f);
        sRt.anchorMax = new Vector2(1f, 1f);
        sRt.pivot = new Vector2(0f, 1f);
        sRt.anchoredPosition = new Vector2(4f, -46f);
        sRt.sizeDelta = new Vector2(-118f, 28f);
        subTxt.overflowMode = TextOverflowModes.Ellipsis;
        subTxt.raycastTarget = false;

        // Tombol Edit membulat elegan di kanan bawah kartu
        var editBtn = MakeRoundedPillButton("EditBtn", footer.transform, "✎ Edit",
            new Color(0.32f, 0.35f, 0.43f, 1f), ColTextPrimary, 15.5f, () => OpenCreateOrEdit(world, isNew: false));
        var ebRt = editBtn.GetComponent<RectTransform>();
        ebRt.anchorMin = ebRt.anchorMax = new Vector2(1f, 0.5f);
        ebRt.pivot = new Vector2(1f, 0.5f);
        ebRt.anchoredPosition = new Vector2(0f, 0f);
        ebRt.sizeDelta = new Vector2(96f, 42f);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  LAYAR 2: "BUAT DUNIA BARU" / "EDIT DUNIA"
    // ═══════════════════════════════════════════════════════════════════════
    void BuildCreateScreen(Transform shellParent)
    {
        createScreen = new GameObject("CreateWorldScreen", typeof(RectTransform));
        createScreen.transform.SetParent(shellParent, false);
        Stretch(createScreen.GetComponent<RectTransform>());

        BuildTopHeader(createScreen.transform, "BUAT DUNIA BARU", OpenHub, out createHeaderTitle);

        var body = new GameObject("CreateBody", typeof(RectTransform));
        body.transform.SetParent(createScreen.transform, false);
        var bodyRt = body.GetComponent<RectTransform>();
        bodyRt.anchorMin = Vector2.zero;
        bodyRt.anchorMax = Vector2.one;
        bodyRt.offsetMin = new Vector2(2f, 2f);
        bodyRt.offsetMax = new Vector2(-2f, -84f);

        BuildCreateSidebar(body.transform);
        BuildCreateContent(body.transform);

        var vDiv = MakeImage("VerticalDivider", body.transform, ColDivider, null);
        vDiv.rectTransform.anchorMin = new Vector2(0f, 0f);
        vDiv.rectTransform.anchorMax = new Vector2(0f, 1f);
        vDiv.rectTransform.pivot = new Vector2(0f, 0.5f);
        vDiv.rectTransform.anchoredPosition = new Vector2(382f, 0f);
        vDiv.rectTransform.sizeDelta = new Vector2(1.5f, 0f);
        vDiv.raycastTarget = false;
    }

    void BuildCreateSidebar(Transform bodyParent)
    {
        var sbSprite = EldaraItemIconFactory.GetSelectiveRoundedSprite(24, false, false, true, false);
        var sidebar = MakeImage("CreateSidebar", bodyParent, ColSidebarBg, sbSprite, Image.Type.Sliced);
        var sRt = sidebar.rectTransform;
        sRt.anchorMin = new Vector2(0f, 0f);
        sRt.anchorMax = new Vector2(0f, 1f);
        sRt.pivot = new Vector2(0f, 0.5f);
        sRt.anchoredPosition = Vector2.zero;
        sRt.sizeDelta = new Vector2(382f, 0f);

        // ScrollRect ringan agar jika tinggi layar berubah seluruh tab tetap bisa digulir mulus
        var scrollGo = new GameObject("SidebarScroll", typeof(RectTransform));
        scrollGo.transform.SetParent(sidebar.transform, false);
        Stretch(scrollGo.GetComponent<RectTransform>(), 0f, 0f);

        var sr = scrollGo.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 28f;

        var vp = new GameObject("Viewport", typeof(RectTransform));
        vp.transform.SetParent(scrollGo.transform, false);
        Stretch(vp.GetComponent<RectTransform>());
        vp.AddComponent<RectMask2D>();
        vp.AddComponent<Image>().color = Color.clear;

        var inner = new GameObject("SidebarInner", typeof(RectTransform));
        inner.transform.SetParent(vp.transform, false);
        var inRt = inner.GetComponent<RectTransform>();
        inRt.anchorMin = new Vector2(0f, 1f);
        inRt.anchorMax = new Vector2(1f, 1f);
        inRt.pivot = new Vector2(0.5f, 1f);
        inRt.anchoredPosition = Vector2.zero;

        var vlg = inner.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(18, 18, 16, 18);
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = inner.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        sr.viewport = vp.GetComponent<RectTransform>();
        sr.content = inRt;

        // 1. Pratinjau pemandangan dunia membulat
        var prevFrame = MakeImage("PreviewFrame", inner.transform, Color.white,
            EldaraItemIconFactory.GetRoundedPanelSprite(16, false, true, new Color(1f, 1f, 1f, 0.14f)), Image.Type.Sliced);
        AddFixedHeight(prevFrame.gameObject, 152f);
        var mask = prevFrame.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;
        prevFrame.raycastTarget = false;

        var rawGo = new GameObject("PreviewRaw", typeof(RectTransform));
        rawGo.transform.SetParent(prevFrame.transform, false);
        previewRawImg = rawGo.AddComponent<RawImage>();
        Stretch(previewRawImg.rectTransform);
        previewRawImg.raycastTarget = false;

        var badgeBg = MakeImage("PreviewBadge", prevFrame.transform, new Color(0.10f, 0.12f, 0.17f, 0.84f),
            EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var pbRt = badgeBg.rectTransform;
        pbRt.anchorMin = pbRt.anchorMax = new Vector2(0f, 0f);
        pbRt.pivot = new Vector2(0f, 0f);
        pbRt.anchoredPosition = new Vector2(10f, 10f);
        pbRt.sizeDelta = new Vector2(150f, 26f);
        badgeBg.raycastTarget = false;

        previewBadgeText = MakeTMP("BadgeTxt", badgeBg.transform, "Bertahan Hidup", 13f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(previewBadgeText.rectTransform, 6f, 0f);
        previewBadgeText.raycastTarget = false;

        // 2. Tombol Hijau Utama ("BUAT" / "SIMPAN & MAIN")
        var createBtn = MakeRoundedPillButton("PrimaryCreateBtn", inner.transform, "BUAT",
            ColAccentGreen, Color.white, 21f, OnPrimaryConfirmWorld);
        AddFixedHeight(createBtn.gameObject, 50f);
        primaryActionBtnLabel = createBtn.GetComponentInChildren<TextMeshProUGUI>();

        // 3a. Tombol Ungu Sekunder ("Buat di Realms" — saat buat baru)
        var realmsBtn = MakeRoundedPillButton("RealmsSecondaryBtn", inner.transform, "Buat di Realms",
            ColAccentPurple, Color.white, 17.5f, () =>
            {
                ShowInlineToast("Mode Realms belum aktif di versi lokal — klik BUAT untuk langsung bermain.");
            });
        AddFixedHeight(realmsBtn.gameObject, 42f);
        realmsBtnGo = realmsBtn.gameObject;

        // 3b. Tombol Hapus Dunia (saat Edit dunia yang sudah ada, 2-klik aman)
        var delBtn = MakeRoundedPillButton("DeleteWorldBtn", inner.transform, "Hapus Dunia",
            new Color(0.45f, 0.18f, 0.20f, 0.95f), Color.white, 17f, OnDeleteWorldClicked);
        AddFixedHeight(delBtn.gameObject, 42f);
        deleteBtnGo = delBtn.gameObject;
        deleteBtnBg = delBtn.GetComponent<Image>();
        deleteBtnLabel = delBtn.GetComponentInChildren<TextMeshProUGUI>();
        deleteBtnGo.SetActive(false);

        // Garis tipis pemisah sebelum daftar tab
        var div = MakeImage("SidebarDiv", inner.transform, ColDivider, null);
        AddFixedHeight(div.gameObject, 2f);
        div.raycastTarget = false;

        // 4. 7 Tab Kategori Sidebar
        (CreateTab tab, string title, string glyph, Color badgeCol)[] tabs =
        {
            (CreateTab.General,       "Umum",               "⚙", new Color(0.84f, 0.56f, 0.22f, 1f)),
            (CreateTab.Advanced,      "Tingkat Lanjut",     "▲", new Color(0.32f, 0.62f, 0.90f, 1f)),
            (CreateTab.Multiplayer,   "Multipemain",        "☺", new Color(0.28f, 0.72f, 0.56f, 1f)),
            (CreateTab.Cheats,        "Cheat",              "✦", new Color(0.84f, 0.34f, 0.42f, 1f)),
            (CreateTab.ResourcePacks, "Paket sumber daya",  "▣", new Color(0.76f, 0.52f, 0.28f, 1f)),
            (CreateTab.BehaviorPacks, "Paket perilaku",     "❖", new Color(0.58f, 0.40f, 0.86f, 1f)),
            (CreateTab.Experiments,   "Eksperimen",         "◈", new Color(0.90f, 0.62f, 0.20f, 1f))
        };

        var tabBgSprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, false, false, Color.clear);
        var badgeSprite = EldaraItemIconFactory.GetRoundedPanelSprite(10, false, false, Color.clear);
        var accentSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();

        for (int i = 0; i < tabs.Length; i++)
        {
            var entry = tabs[i];
            var tabGo = MakeImage($"CreateTab_{entry.tab}", inner.transform, ColTabIdle, tabBgSprite, Image.Type.Sliced);
            AddFixedHeight(tabGo.gameObject, 48f);

            var btn = tabGo.gameObject.AddComponent<Button>();
            btn.targetGraphic = tabGo;
            btn.onClick.AddListener(() => SelectCreateTab(entry.tab));

            var bar = MakeImage("AccentBar", tabGo.transform, ColAccentGreen, accentSprite, Image.Type.Sliced);
            bar.pixelsPerUnitMultiplier = 4.0f;
            var bRt = bar.rectTransform;
            bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 0.5f);
            bRt.pivot = new Vector2(0f, 0.5f);
            bRt.anchoredPosition = new Vector2(8f, 0f);
            bRt.sizeDelta = new Vector2(5f, 26f);
            bar.raycastTarget = false;

            var iconBg = MakeImage("IconPill", tabGo.transform, entry.badgeCol, badgeSprite, Image.Type.Sliced);
            var iRt = iconBg.rectTransform;
            iRt.anchorMin = iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(20f, 0f);
            iRt.sizeDelta = new Vector2(30f, 30f);
            iconBg.raycastTarget = false;

            var iconGlyph = MakeTMP("Glyph", iconBg.transform, entry.glyph, 16f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(iconGlyph.rectTransform);
            iconGlyph.raycastTarget = false;

            var lbl = MakeTMP("Label", tabGo.transform, entry.title, 18f, ColTextPrimary, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            var lRt = lbl.rectTransform;
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(62f, 0f);
            lRt.offsetMax = new Vector2(-12f, 0f);
            lbl.raycastTarget = false;

            createSidebarTabs.Add(new SidebarTabEntry
            {
                tab = entry.tab,
                bg = tabGo,
                accentBar = bar,
                label = lbl
            });
        }
    }

    void BuildCreateContent(Transform bodyParent)
    {
        var rightSprite = EldaraItemIconFactory.GetSelectiveRoundedSprite(24, false, false, false, true);
        var panel = MakeImage("CreateContentBg", bodyParent, ColContentBg, rightSprite, Image.Type.Sliced);
        var pRt = panel.rectTransform;
        pRt.anchorMin = Vector2.zero;
        pRt.anchorMax = Vector2.one;
        pRt.offsetMin = new Vector2(382f, 0f);
        pRt.offsetMax = Vector2.zero;

        var scrollGo = new GameObject("CreateScroll", typeof(RectTransform));
        scrollGo.transform.SetParent(panel.transform, false);
        Stretch(scrollGo.GetComponent<RectTransform>());

        createScrollRect = scrollGo.AddComponent<ScrollRect>();
        createScrollRect.horizontal = false;
        createScrollRect.vertical = true;
        createScrollRect.movementType = ScrollRect.MovementType.Clamped;
        createScrollRect.scrollSensitivity = 38f;

        var vp = new GameObject("Viewport", typeof(RectTransform));
        vp.transform.SetParent(scrollGo.transform, false);
        var vpRt = vp.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = new Vector2(0f, 0f);
        vpRt.offsetMax = new Vector2(-18f, 0f);
        vp.AddComponent<RectMask2D>();
        vp.AddComponent<Image>().color = Color.clear;

        var content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(vp.transform, false);
        createContentRt = content.GetComponent<RectTransform>();
        createContentRt.anchorMin = new Vector2(0f, 1f);
        createContentRt.anchorMax = new Vector2(1f, 1f);
        createContentRt.pivot = new Vector2(0.5f, 1f);
        createContentRt.anchoredPosition = Vector2.zero;

        var cVlg = content.AddComponent<VerticalLayoutGroup>();
        cVlg.padding = new RectOffset(28, 24, 22, 32);
        cVlg.spacing = 14f;
        cVlg.childAlignment = TextAnchor.UpperCenter;
        cVlg.childControlWidth = true;
        cVlg.childControlHeight = true;
        cVlg.childForceExpandWidth = true;
        cVlg.childForceExpandHeight = false;

        var csf = content.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        createScrollRect.viewport = vpRt;
        createScrollRect.content = createContentRt;
        AttachSlimScrollbar(scrollGo.transform, createScrollRect);

        // Bangun 7 section container
        for (int i = 0; i < 7; i++)
        {
            var sec = new GameObject($"Section_{(CreateTab)i}", typeof(RectTransform));
            sec.transform.SetParent(content.transform, false);
            var sVlg = sec.AddComponent<VerticalLayoutGroup>();
            sVlg.spacing = 12f;
            sVlg.childAlignment = TextAnchor.UpperCenter;
            sVlg.childControlWidth = true;
            sVlg.childControlHeight = true;
            sVlg.childForceExpandWidth = true;
            sVlg.childForceExpandHeight = false;
            createTabSections[i] = sec;
        }

        BuildSectionGeneral(createTabSections[(int)CreateTab.General].transform);
        BuildSectionAdvanced(createTabSections[(int)CreateTab.Advanced].transform);
        BuildSectionSimpleInfo(createTabSections[(int)CreateTab.Multiplayer].transform,
            "MULTIPEMAIN",
            "Permainan Lokal (Pemain Tunggal)",
            "Saat ini Legenda Desa Eldara berjalan dalam mode petualangan lokal offline agar progres duniamu stabil tanpa koneksi internet.\nPengaturan LAN / Party akan terbuka pada pembaruan mendatang.",
            "Status: Mode Lokal Aktif");
        BuildSectionCheats(createTabSections[(int)CreateTab.Cheats].transform);
        BuildSectionSimpleInfo(createTabSections[(int)CreateTab.ResourcePacks].transform,
            "PAKET SUMBER DAYA",
            "Tekstur Halus Desa Eldara (Bawaan)",
            "Paket visual organik 3D tanpa kotak-kotak (medan mulus, dedaunan bergerak, gua alami, air sungai jernih, dan ikon tajam) sudah aktif secara otomatis.",
            "1 Paket Sumber Daya Aktif");
        BuildSectionSimpleInfo(createTabSections[(int)CreateTab.BehaviorPacks].transform,
            "PAKET PERILAKU",
            "Perilaku Inti Desa Eldara (Bawaan)",
            "Mencakup siklus siang-malam, cuaca dinamis, sistem bertani & menambang, kerajinan, kelaparan, serta perilaku NPC & monster Desa Eldara.",
            "1 Paket Perilaku Aktif");
        BuildSectionSimpleInfo(createTabSections[(int)CreateTab.Experiments].transform,
            "EKSPERIMEN",
            "Fitur Eksperimental Dunia",
            "Fitur uji coba yang berpotensi mengubah generasi dunia atau performa dimatikan secara bawaan agar duniamu tetap aman dari kerusakan data.",
            "Stabil (Direkomendasikan)");
    }

    // ── TAB 1: UMUM ─────────────────────────────────────────────────────────
    void BuildSectionGeneral(Transform parent)
    {
        AddSectionLabel(parent, "UMUM");

        // Nama dunia
        worldNameInput = AddInputCard(parent, "Nama dunia", "Dunia Saya",
            "Nama yang tampil pada daftar dunia di layar MAIN.", null, null,
            val =>
            {
                if (workingProfile != null)
                    workingProfile.worldName = string.IsNullOrWhiteSpace(val) ? "Dunia Saya" : val.Trim();
            });

        // Mode permainan
        gameModeSelector = AddSegmentedCard(parent, "Mode permainan",
            new[] { "Bertahan Hidup", "Kreatif" },
            "Jelajahi dunia misterius di mana kamu membangun, mengumpulkan, membuat, dan melawan monster.",
            out gameModeDescLabel,
            idx =>
            {
                if (workingProfile == null) return;
                workingProfile.gameMode = idx;
                if (idx == 1 && workingProfile.hardcore)
                {
                    workingProfile.hardcore = false;
                    hardcoreToggle?.SetWithoutNotify(false);
                }
                UpdateDynamicDescriptions();
                RefreshPreviewThumbnail();
            });

        // Tingkat Kesulitan
        difficultySelector = AddSegmentedCard(parent, "Tingkat Kesulitan",
            new[] { "Damai", "Mudah", "Normal", "Sulit" },
            "Mob jahat muncul dan menimbulkan kerusakan standar. Bar Kelaparan habis dan menguras kesehatan hingga tinggal setengah hati.",
            out difficultyDescLabel,
            idx =>
            {
                if (workingProfile == null) return;
                workingProfile.difficulty = idx;
                if (idx != 3 && workingProfile.hardcore)
                {
                    workingProfile.hardcore = false;
                    hardcoreToggle?.SetWithoutNotify(false);
                }
                UpdateDynamicDescriptions();
            });

        // Tersulit (Hardcore)
        hardcoreToggle = AddToggleCard(parent, "Tersulit",
            "Kamu tidak bisa muncul lagi kalau mati. Semoga sukses! Kamu butuh itu.",
            on =>
            {
                if (workingProfile == null) return;
                workingProfile.hardcore = on;
                if (on)
                {
                    workingProfile.gameMode = 0;
                    workingProfile.difficulty = 3;
                    gameModeSelector?.SetSelectedWithoutNotify(0);
                    difficultySelector?.SetSelectedWithoutNotify(3);
                }
                UpdateDynamicDescriptions();
                RefreshPreviewThumbnail();
            });
    }

    // ── TAB 2: TINGKAT LANJUT ───────────────────────────────────────────────
    void BuildSectionAdvanced(Transform parent)
    {
        AddSectionLabel(parent, "TINGKAT LANJUT");

        // Benih dunia + tombol Template/Acak
        seedInput = AddInputCard(parent, "Benih dunia", "3257840388504953787",
            "Memandu algoritma yang secara ajaib membuat duniamu",
            "Template", () =>
            {
                if (workingProfile == null) return;
                var rng = new System.Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
                long a = rng.Next(100000000, 999999999);
                long b = rng.Next(100000000, 999999999);
                workingProfile.seed = $"{a}{b}";
                if (seedInput != null) seedInput.SetTextWithoutNotify(workingProfile.seed);
                RefreshPreviewThumbnail();
                ShowInlineToast($"Benih baru diterapkan: {workingProfile.seed}");
            },
            val =>
            {
                if (workingProfile == null) return;
                workingProfile.seed = string.IsNullOrWhiteSpace(val) ? "3257840388504953787" : val.Trim();
                RefreshPreviewThumbnail();
            });

        flatWorldToggle = AddToggleCard(parent, "Dunia datar",
            "Dunia datar untuk membangun atau menambang di dalamnya",
            on => { if (workingProfile != null) { workingProfile.flatWorld = on; RefreshPreviewThumbnail(); } });

        startingMapToggle = AddToggleCard(parent, "Peta awal",
            "Munculkan dengan peta kosong untuk menjelajahi duniamu",
            on => { if (workingProfile != null) workingProfile.startingMap = on; });

        bonusChestToggle = AddToggleCard(parent, "Peti bonus",
            "Munculkan di dekat peti berisi item untuk membantumu memulai",
            on => { if (workingProfile != null) workingProfile.bonusChest = on; });

        showCoordsToggle = AddToggleCard(parent, "Tampilkan koordinat",
            "Menampilkan posisimu saat ini",
            on => { if (workingProfile != null) workingProfile.showCoordinates = on; });

        showDaysToggle = AddToggleCard(parent, "Tampilkan hari bermain",
            "Tampilkan jumlah hari dalam permainan yang dimainkan",
            on => { if (workingProfile != null) workingProfile.showDaysPlayed = on; });

        unlockRecipesToggle = AddToggleCard(parent, "Membuka Resep",
            "Kumpulkan bahan untuk membuka resep di buku resepmu",
            on => { if (workingProfile != null) workingProfile.unlockRecipes = on; });

        fireSpreadsToggle = AddToggleCard(parent, "Api menjalar",
            "Api bisa menjalar di antara entitas",
            on => { if (workingProfile != null) workingProfile.fireSpreads = on; });

        tntExplodesToggle = AddToggleCard(parent, "Ledakan Dinamit",
            "Kotak merah meledak",
            on => { if (workingProfile != null) workingProfile.tntExplodes = on; });

        mobLootToggle = AddToggleCard(parent, "Jarahan mob",
            "Mob menjatuhkan item ketika dibunuh",
            on => { if (workingProfile != null) workingProfile.mobLoot = on; });

        naturalRegenToggle = AddToggleCard(parent, "Regenerasi alami",
            "Mendapatkan atau kehilangan kesehatan berdasarkan tingkat kelaparan",
            on => { if (workingProfile != null) workingProfile.naturalRegeneration = on; });

        tileDropsToggle = AddToggleCard(parent, "Jatuhan ubin",
            "Blok jatuh ketika rusak",
            on => { if (workingProfile != null) workingProfile.tileDrops = on; });

        skipNightToggle = AddToggleCard(parent, "Lewati malam dengan tidur",
            "Tidur di tempat tidur pada malam hari akan mempercepat waktu hingga pagi",
            on => { if (workingProfile != null) workingProfile.skipNightSleep = on; });

        sleepPctSlider = AddSliderCard(parent, "Pemain Tidur yang Diperlukan",
            "Berapa banyak pemain harus berada di tempat tidur supaya bisa melewatkan malam?",
            0f, 100f, wholeNumbers: true, out sleepPctValLabel,
            val =>
            {
                int pct = Mathf.RoundToInt(val);
                if (workingProfile != null) workingProfile.playersSleepingPercent = pct;
                if (sleepPctValLabel != null) sleepPctValLabel.text = FormatSleepPercent(pct);
            });

        immediateRespawnToggle = AddToggleCard(parent, "Kemunculan ulang seketika",
            "Lewati menu Kamu tewas! dan langsung muncul kembali",
            on => { if (workingProfile != null) workingProfile.immediateRespawn = on; });

        respawnBlocksToggle = AddToggleCard(parent, "Blok Muncul Kembali meledak",
            "Munculkan kembali jangkar dan tempat tidur bisa meledak",
            on => { if (workingProfile != null) workingProfile.respawnBlocksExplode = on; });

        respawnRadiusInput = AddInputCard(parent, "Radius kemunculan ulang", "10",
            "Muncul kembali dalam radius blok ini ketika kamu mati dan tidak ada titik kemunculan kustom yang diatur (maks. 128)",
            null, null,
            val =>
            {
                if (workingProfile == null) return;
                if (int.TryParse(val, out int parsed))
                    workingProfile.respawnRadius = Mathf.Clamp(parsed, 0, 128);
                else
                    workingProfile.respawnRadius = 10;
            },
            numericOnly: true);

        simDistSelector = AddSegmentedCard(parent, "Jarak simulasi",
            new[] { "4 bongkah", "6 bongkah", "8 bongkah" },
            "Permainan ini memuat dan menerapkan perubahan dalam rentang 64x64 blok dari pemain",
            out simDistDescLabel,
            idx =>
            {
                if (workingProfile == null) return;
                workingProfile.simulationDistanceChunks = idx == 0 ? 4 : (idx == 1 ? 6 : 8);
                UpdateDynamicDescriptions();
            });
    }

    // ── TAB 4: CHEAT ────────────────────────────────────────────────────────
    void BuildSectionCheats(Transform parent)
    {
        AddSectionLabel(parent, "CHEAT");

        cheatsMasterToggle = AddToggleCard(parent, "Cheat",
            "Sesuaikan permainan dengan pengaturan cheat",
            on =>
            {
                if (workingProfile != null) workingProfile.cheatsEnabled = on;
                RefreshCheatInteractivity();
            });

        AddSectionLabel(parent, "PENGATURAN CHEAT");

        // Wadah seluruh opsi cheat yang diredupkan & dikunci ketika master Cheat = OFF
        var groupGo = new GameObject("CheatOptionsGroup", typeof(RectTransform));
        groupGo.transform.SetParent(parent, false);
        var gVlg = groupGo.AddComponent<VerticalLayoutGroup>();
        gVlg.spacing = 12f;
        gVlg.childAlignment = TextAnchor.UpperCenter;
        gVlg.childControlWidth = true;
        gVlg.childControlHeight = true;
        gVlg.childForceExpandWidth = true;
        gVlg.childForceExpandHeight = false;
        cheatOptionsGroup = groupGo.AddComponent<CanvasGroup>();

        daylightSelector = AddSegmentedCard(groupGo.transform, "Siklus siang hari",
            new[] { "Normal", "Selalu siang" },
            "Waktu dalam permainan berlalu secara normal, dari siang hingga malam",
            out daylightDescLabel,
            idx =>
            {
                if (workingProfile == null) return;
                workingProfile.daylightCycleMode = idx;
                UpdateDynamicDescriptions();
            });

        keepInventoryToggle = AddToggleCard(groupGo.transform, "Simpan persediaan",
            "Simpan semua item di persediaan saat kamu mati",
            on => { if (workingProfile != null) workingProfile.keepInventory = on; });

        mobSpawningToggle = AddToggleCard(groupGo.transform, "Kemunculan mob",
            "Mob muncul secara alami",
            on => { if (workingProfile != null) workingProfile.mobSpawning = on; });

        mobGriefingToggle = AddToggleCard(groupGo.transform, "Kesedihan mob",
            "Mob bisa bergerak dan menghancurkan blok di duniamu",
            on => { if (workingProfile != null) workingProfile.mobGriefing = on; });

        entityDropsToggle = AddToggleCard(groupGo.transform, "Entitas menjatuhkan jarahan",
            "Entitas yang bukan mob, seperti lukisan, menjatuhkan item saat dihancurkan",
            on => { if (workingProfile != null) workingProfile.entityDrops = on; });

        weatherCycleToggle = AddToggleCard(groupGo.transform, "Siklus cuaca",
            "Kemungkinan untuk mendapatkan hujan, salju, dan hujan badai",
            on => { if (workingProfile != null) workingProfile.weatherCycle = on; });

        commandBlocksToggle = AddToggleCard(groupGo.transform, "Blok perintah",
            "Gunakan perintah untuk memprogram blok ini",
            on => { if (workingProfile != null) workingProfile.commandBlocks = on; });

        educationToggle = AddToggleCard(groupGo.transform, "Fitur Edukasi",
            "Mengaktifkan item pendidikan dan panduan belajar tambahan",
            on => { if (workingProfile != null) workingProfile.educationFeatures = on; });

        randomTickInput = AddInputCard(groupGo.transform, "Kecepatan tick acak", "1",
            "Memengaruhi perilaku blok tertentu, seperti kecepatan pertumbuhan dan pembusukan vegetasi (maks 4096)",
            "Atur Ulang", () =>
            {
                if (workingProfile != null) workingProfile.randomTickSpeed = 1;
                if (randomTickInput != null) randomTickInput.SetTextWithoutNotify("1");
            },
            val =>
            {
                if (workingProfile == null) return;
                if (int.TryParse(val, out int parsed))
                    workingProfile.randomTickSpeed = Mathf.Clamp(parsed, 1, 4096);
                else
                    workingProfile.randomTickSpeed = 1;
            },
            numericOnly: true);
    }

    void BuildSectionSimpleInfo(Transform parent, string sectionTitle, string cardTitle, string desc, string statusPillText)
    {
        AddSectionLabel(parent, sectionTitle);

        var card = MakeCardBox(parent, "InfoSectionCard", 190f);
        var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(26, 26, 22, 22);
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var titleTmp = MakeTMP("Title", card.transform, cardTitle, 21f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        AddFixedHeight(titleTmp.gameObject, 32f);

        var descTmp = MakeTMP("Desc", card.transform, desc, 16.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        descTmp.textWrappingMode = TextWrappingModes.Normal;
        AddFixedHeight(descTmp.gameObject, 72f);

        var pillRow = new GameObject("StatusRow", typeof(RectTransform));
        pillRow.transform.SetParent(card.transform, false);
        AddFixedHeight(pillRow, 34f);

        var badge = MakeImage("StatusBadge", pillRow.transform, new Color(0.22f, 0.65f, 0.28f, 0.22f),
            EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var bRt = badge.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 0.5f);
        bRt.pivot = new Vector2(0f, 0.5f);
        bRt.anchoredPosition = Vector2.zero;
        bRt.sizeDelta = new Vector2(280f, 32f);
        badge.raycastTarget = false;

        var bTxt = MakeTMP("BadgeTxt", badge.transform, statusPillText, 14.5f, new Color(0.58f, 0.96f, 0.64f, 1f), FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(bTxt.rectTransform, 10f, 0f);
        bTxt.raycastTarget = false;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  AKSI BUKA FORM / SIMPAN / HAPUS / LUNCURKAN DUNIA
    // ═══════════════════════════════════════════════════════════════════════
    void OpenCreateOrEdit(EldaraWorldProfile source, bool isNew)
    {
        isEditingExisting = !isNew && source != null;
        pendingDeleteConfirm = false;
        workingProfile = isEditingExisting
            ? source.Clone()
            : EldaraWorldProfile.CreateDefault(NextDefaultWorldName());

        if (hubScreen != null) hubScreen.SetActive(false);
        if (createScreen != null) createScreen.SetActive(true);

        if (createHeaderTitle != null)
            createHeaderTitle.text = isEditingExisting ? "EDIT DUNIA" : "BUAT DUNIA BARU";
        if (primaryActionBtnLabel != null)
            primaryActionBtnLabel.text = isEditingExisting ? "SIMPAN & MAIN" : "BUAT";

        if (realmsBtnGo != null) realmsBtnGo.SetActive(!isEditingExisting);
        if (deleteBtnGo != null)
        {
            deleteBtnGo.SetActive(isEditingExisting);
            if (deleteBtnLabel != null) deleteBtnLabel.text = "Hapus Dunia";
            if (deleteBtnBg != null) deleteBtnBg.color = new Color(0.45f, 0.18f, 0.20f, 0.95f);
        }

        PopulateFormFromWorkingProfile();
        SelectCreateTab(CreateTab.General);
    }

    string NextDefaultWorldName()
    {
        var worlds = EldaraWorldStore.GetAllWorlds();
        int n = worlds.Count + 1;
        return n <= 1 ? "Dunia Saya" : $"Dunia Saya {n}";
    }

    void PopulateFormFromWorkingProfile()
    {
        var w = workingProfile;
        if (w == null) return;

        worldNameInput?.SetTextWithoutNotify(w.worldName);
        gameModeSelector?.SetSelectedWithoutNotify(w.gameMode);
        difficultySelector?.SetSelectedWithoutNotify(w.difficulty);
        hardcoreToggle?.SetWithoutNotify(w.hardcore, instant: true);

        seedInput?.SetTextWithoutNotify(w.seed);
        flatWorldToggle?.SetWithoutNotify(w.flatWorld, instant: true);
        startingMapToggle?.SetWithoutNotify(w.startingMap, instant: true);
        bonusChestToggle?.SetWithoutNotify(w.bonusChest, instant: true);
        showCoordsToggle?.SetWithoutNotify(w.showCoordinates, instant: true);
        showDaysToggle?.SetWithoutNotify(w.showDaysPlayed, instant: true);
        unlockRecipesToggle?.SetWithoutNotify(w.unlockRecipes, instant: true);
        fireSpreadsToggle?.SetWithoutNotify(w.fireSpreads, instant: true);
        tntExplodesToggle?.SetWithoutNotify(w.tntExplodes, instant: true);
        mobLootToggle?.SetWithoutNotify(w.mobLoot, instant: true);
        naturalRegenToggle?.SetWithoutNotify(w.naturalRegeneration, instant: true);
        tileDropsToggle?.SetWithoutNotify(w.tileDrops, instant: true);
        skipNightToggle?.SetWithoutNotify(w.skipNightSleep, instant: true);

        if (sleepPctSlider != null) sleepPctSlider.SetValueWithoutNotify(w.playersSleepingPercent);
        if (sleepPctValLabel != null) sleepPctValLabel.text = FormatSleepPercent(w.playersSleepingPercent);

        immediateRespawnToggle?.SetWithoutNotify(w.immediateRespawn, instant: true);
        respawnBlocksToggle?.SetWithoutNotify(w.respawnBlocksExplode, instant: true);
        respawnRadiusInput?.SetTextWithoutNotify(Mathf.Clamp(w.respawnRadius, 0, 128).ToString());

        int simIdx = w.simulationDistanceChunks <= 4 ? 0 : (w.simulationDistanceChunks <= 6 ? 1 : 2);
        simDistSelector?.SetSelectedWithoutNotify(simIdx);

        cheatsMasterToggle?.SetWithoutNotify(w.cheatsEnabled, instant: true);
        daylightSelector?.SetSelectedWithoutNotify(w.daylightCycleMode);
        keepInventoryToggle?.SetWithoutNotify(w.keepInventory, instant: true);
        mobSpawningToggle?.SetWithoutNotify(w.mobSpawning, instant: true);
        mobGriefingToggle?.SetWithoutNotify(w.mobGriefing, instant: true);
        entityDropsToggle?.SetWithoutNotify(w.entityDrops, instant: true);
        weatherCycleToggle?.SetWithoutNotify(w.weatherCycle, instant: true);
        commandBlocksToggle?.SetWithoutNotify(w.commandBlocks, instant: true);
        educationToggle?.SetWithoutNotify(w.educationFeatures, instant: true);
        randomTickInput?.SetTextWithoutNotify(Mathf.Clamp(w.randomTickSpeed, 1, 4096).ToString());

        RefreshCheatInteractivity();
        UpdateDynamicDescriptions();
        RefreshPreviewThumbnail();
    }

    void SelectCreateTab(CreateTab tab)
    {
        activeCreateTab = tab;
        for (int i = 0; i < createTabSections.Length; i++)
        {
            if (createTabSections[i] != null)
                createTabSections[i].SetActive(i == (int)tab);
        }
        for (int i = 0; i < createSidebarTabs.Count; i++)
        {
            var entry = createSidebarTabs[i];
            bool active = entry.tab == tab;
            if (entry.bg != null) entry.bg.color = active ? ColTabActive : ColTabIdle;
            if (entry.accentBar != null) entry.accentBar.enabled = active;
            if (entry.label != null)
            {
                entry.label.color = active ? Color.white : ColTextSecondary;
                entry.label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
            }
        }
        if (createContentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(createContentRt);
        if (createScrollRect != null) createScrollRect.verticalNormalizedPosition = 1f;
    }

    void RefreshCheatInteractivity()
    {
        if (cheatOptionsGroup == null || workingProfile == null) return;
        bool on = workingProfile.cheatsEnabled;
        cheatOptionsGroup.alpha = on ? 1f : 0.42f;
        cheatOptionsGroup.interactable = on;
        cheatOptionsGroup.blocksRaycasts = on;
    }

    void UpdateDynamicDescriptions()
    {
        if (workingProfile == null) return;

        if (gameModeDescLabel != null)
        {
            gameModeDescLabel.text = workingProfile.gameMode == 1
                ? "Sumber daya tak terbatas, bebas menjelajah, dan kebal dari bahaya untuk membangun sesuka hati."
                : "Jelajahi dunia misterius di mana kamu membangun, mengumpulkan, membuat, dan melawan monster.";
        }

        if (difficultyDescLabel != null)
        {
            difficultyDescLabel.text = workingProfile.difficulty switch
            {
                0 => "Tidak ada mob jahat yang muncul atau menyerang (tersisa mob jinak). Kesehatan pulih otomatis dan kelaparan tidak berkurang.",
                1 => "Mob jahat muncul dengan kerusakan ringan. Bar kelaparan berkurang perlahan.",
                2 => "Mob jahat muncul dan menimbulkan kerusakan standar. Bar Kelaparan habis dan menguras kesehatan hingga tinggal setengah hati.",
                _ => "Mob jahat lebih berbahaya dan menimbulkan kerusakan tinggi. Kelaparan dapat menguras kesehatan hingga batas kritis."
            };
        }

        if (simDistDescLabel != null)
        {
            int span = workingProfile.simulationDistanceChunks * 16;
            simDistDescLabel.text = $"Permainan ini memuat dan menerapkan perubahan dalam rentang {span}x{span} blok dari pemain";
        }

        if (daylightDescLabel != null)
        {
            daylightDescLabel.text = workingProfile.daylightCycleMode == 1
                ? "Matahari selalu berada di puncak siang hari tanpa berganti malam."
                : "Waktu dalam permainan berlalu secara normal, dari siang hingga malam";
        }
    }

    void RefreshPreviewThumbnail()
    {
        if (workingProfile == null) return;
        if (previewRawImg != null)
            previewRawImg.texture = GetOrCreateWorldThumbnail(workingProfile.seed, workingProfile.flatWorld);
        if (previewBadgeText != null)
            previewBadgeText.text = workingProfile.GetModeBadgeText();
    }

    void OnPrimaryConfirmWorld()
    {
        if (workingProfile == null) return;
        if (worldNameInput != null && !string.IsNullOrWhiteSpace(worldNameInput.text))
            workingProfile.worldName = worldNameInput.text.Trim();
        if (seedInput != null && !string.IsNullOrWhiteSpace(seedInput.text))
            workingProfile.seed = seedInput.text.Trim();
        if (respawnRadiusInput != null && int.TryParse(respawnRadiusInput.text, out int rad))
            workingProfile.respawnRadius = Mathf.Clamp(rad, 0, 128);
        if (randomTickInput != null && int.TryParse(randomTickInput.text, out int tick))
            workingProfile.randomTickSpeed = Mathf.Clamp(tick, 1, 4096);

        EldaraWorldStore.SaveWorld(workingProfile);
        LaunchSelectedWorld(workingProfile);
    }

    void OnDeleteWorldClicked()
    {
        if (!isEditingExisting || workingProfile == null) return;
        if (!pendingDeleteConfirm)
        {
            pendingDeleteConfirm = true;
            if (deleteBtnLabel != null) deleteBtnLabel.text = "Klik lagi untuk Hapus";
            if (deleteBtnBg != null) deleteBtnBg.color = ColAccentDanger;
            ShowInlineToast("Klik sekali lagi untuk menghapus dunia secara permanen.");
            return;
        }

        EldaraWorldStore.DeleteWorld(workingProfile.id);
        pendingDeleteConfirm = false;
        OpenHub();
        ShowInlineToast("Dunia berhasil dihapus.");
    }

    void LaunchSelectedWorld(EldaraWorldProfile world)
    {
        if (world == null) return;
        EldaraWorldStore.SetActiveWorld(world);
        onLaunchWorld?.Invoke(world);
    }

    static string FormatSleepPercent(int pct)
    {
        if (pct >= 100) return "Semua (100%)";
        if (pct <= 0) return "1 Pemain (0%)";
        return $"{pct}%";
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  KOMPONEN UI MEMBULAT (HEADER, KARTU, INPUT, TOGGLE, SEGMENTED, SLIDER)
    // ═══════════════════════════════════════════════════════════════════════
    void BuildTopHeader(Transform parent, string titleText, Action onBack, out TextMeshProUGUI outTitle)
    {
        var topSprite = EldaraItemIconFactory.GetSelectiveRoundedSprite(24, true, true, false, false);
        var header = MakeImage("HeaderBar", parent, ColHeaderBg, topSprite, Image.Type.Sliced);
        var hRt = header.rectTransform;
        hRt.anchorMin = new Vector2(0f, 1f);
        hRt.anchorMax = new Vector2(1f, 1f);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = new Vector2(0f, -2f);
        hRt.sizeDelta = new Vector2(-4f, 82f);

        var pillSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();

        // Kiri: < Kembali
        var backImg = MakeImage("BackButton", header.transform, new Color(0.84f, 0.86f, 0.90f, 0.90f), pillSprite, Image.Type.Sliced);
        var bRt = backImg.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 0.5f);
        bRt.pivot = new Vector2(0f, 0.5f);
        bRt.anchoredPosition = new Vector2(22f, 0f);
        bRt.sizeDelta = new Vector2(148f, 44f);
        var backBtn = backImg.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = backImg;
        backBtn.onClick.AddListener(() => onBack?.Invoke());

        var backTxt = MakeTMP("BackLabel", backImg.transform, "<  Kembali", 18f, ColHeaderInk, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(backTxt.rectTransform, 8f, 0f);
        backTxt.raycastTarget = false;

        // Tengah: Judul Header
        outTitle = MakeTMP("HeaderTitle", header.transform, titleText, 27f, ColHeaderInk, FontStyles.Bold, TextAlignmentOptions.Center);
        Center(outTitle.rectTransform, new Vector2(560f, 52f), Vector2.zero);
        outTitle.characterSpacing = 3.5f;
        outTitle.raycastTarget = false;

        // Kanan: Pill Sosial (0)
        var socialPill = MakeImage("SocialPill", header.transform, new Color(0.84f, 0.86f, 0.90f, 0.85f), pillSprite, Image.Type.Sliced);
        var sRt = socialPill.rectTransform;
        sRt.anchorMin = sRt.anchorMax = new Vector2(1f, 0.5f);
        sRt.pivot = new Vector2(1f, 0.5f);
        sRt.anchoredPosition = new Vector2(-22f, 0f);
        sRt.sizeDelta = new Vector2(158f, 42f);
        var socialBtn = socialPill.gameObject.AddComponent<Button>();
        socialBtn.targetGraphic = socialPill;
        socialBtn.onClick.AddListener(() => ShowInlineToast("Sosial (0): Belum ada teman daring pada mode lokal."));

        var socialTxt = MakeTMP("SocialLabel", socialPill.transform, "☺  Sosial (0)", 16.5f, ColHeaderInk, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(socialTxt.rectTransform, 8f, 0f);
        socialTxt.raycastTarget = false;
    }

    void AddSectionLabel(Transform parent, string text)
    {
        var lbl = MakeTMP($"Sec_{text}", parent, text, 15.5f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        lbl.characterSpacing = 2.2f;
        lbl.raycastTarget = false;
        AddFixedHeight(lbl.gameObject, 30f);
    }

    Image MakeCardBox(Transform parent, string name, float height)
    {
        var cardSprite = EldaraItemIconFactory.GetRoundedPanelSprite(18, false, true, new Color(1f, 1f, 1f, 0.08f));
        var card = MakeImage(name, parent, ColCardBg, cardSprite, Image.Type.Sliced);
        AddFixedHeight(card.gameObject, height);
        return card;
    }

    TMP_InputField AddInputCard(
        Transform parent, string title, string placeholderText, string desc,
        string rightBtnLabel, Action onRightBtnClick, Action<string> onChanged,
        bool numericOnly = false)
    {
        bool hasDesc = !string.IsNullOrEmpty(desc);
        var card = MakeCardBox(parent, $"InputCard_{title}", hasDesc ? 132f : 108f);

        var titleTmp = MakeTMP("Title", card.transform, title, 19f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        var tRt = titleTmp.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0f, 1f);
        tRt.anchoredPosition = new Vector2(22f, -14f);
        tRt.sizeDelta = new Vector2(-44f, 28f);
        titleTmp.raycastTarget = false;

        bool hasActionBtn = !string.IsNullOrEmpty(rightBtnLabel);
        float rightInset = hasActionBtn ? 186f : 22f;

        // Kolom input membulat modern
        var fieldSprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, false, true, new Color(1f, 1f, 1f, 0.14f));
        var fieldBg = MakeImage("InputBg", card.transform, ColInputBg, fieldSprite, Image.Type.Sliced);
        var fRt = fieldBg.rectTransform;
        fRt.anchorMin = new Vector2(0f, 1f);
        fRt.anchorMax = new Vector2(1f, 1f);
        fRt.pivot = new Vector2(0f, 1f);
        fRt.anchoredPosition = new Vector2(22f, -46f);
        fRt.sizeDelta = new Vector2(-(22f + rightInset), 46f);

        var textArea = new GameObject("TextArea", typeof(RectTransform));
        textArea.transform.SetParent(fieldBg.transform, false);
        var taRt = textArea.GetComponent<RectTransform>();
        taRt.anchorMin = Vector2.zero;
        taRt.anchorMax = Vector2.one;
        taRt.offsetMin = new Vector2(16f, 4f);
        taRt.offsetMax = new Vector2(-16f, -4f);
        textArea.AddComponent<RectMask2D>();

        var phTmp = MakeTMP("Placeholder", textArea.transform, placeholderText, 18.5f, ColTextMuted, FontStyles.Italic, TextAlignmentOptions.MidlineLeft);
        Stretch(phTmp.rectTransform);
        phTmp.raycastTarget = false;

        var valTmp = MakeTMP("Text", textArea.transform, "", 18.5f, ColTextPrimary, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        Stretch(valTmp.rectTransform);
        valTmp.raycastTarget = false;

        var input = fieldBg.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = fieldBg;
        input.textViewport = taRt;
        input.textComponent = valTmp;
        input.placeholder = phTmp;
        input.fontAsset = EldaraItemIconFactory.GetCrispFont();
        input.pointSize = 18.5f;
        input.customCaretColor = true;
        input.caretColor = Color.white;
        input.caretWidth = 2;
        input.selectionColor = new Color(0.22f, 0.65f, 0.28f, 0.45f);
        input.contentType = numericOnly ? TMP_InputField.ContentType.IntegerNumber : TMP_InputField.ContentType.Standard;
        input.onValueChanged.AddListener(v => onChanged?.Invoke(v));

        if (hasActionBtn)
        {
            var btn = MakeRoundedPillButton("RightActionBtn", card.transform, rightBtnLabel,
                ColSoftBtnBg, ColHeaderInk, 16.5f, onRightBtnClick);
            var bRt = btn.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(1f, 1f);
            bRt.anchoredPosition = new Vector2(-22f, -46f);
            bRt.sizeDelta = new Vector2(150f, 46f);
        }

        if (hasDesc)
        {
            var descTmp = MakeTMP("Desc", card.transform, desc, 14.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.BottomLeft);
            var dRt = descTmp.rectTransform;
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 0f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.anchoredPosition = new Vector2(22f, 10f);
            dRt.sizeDelta = new Vector2(-44f, 24f);
            descTmp.textWrappingMode = TextWrappingModes.Normal;
            descTmp.raycastTarget = false;
        }

        return input;
    }

    SegmentedSelectorCtrl AddSegmentedCard(
        Transform parent, string title, string[] options, string initialDesc,
        out TextMeshProUGUI descLabel, Action<int> onSelected)
    {
        var card = MakeCardBox(parent, $"SegCard_{title}", 146f);

        var titleTmp = MakeTMP("Title", card.transform, title, 19f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        var tRt = titleTmp.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0f, 1f);
        tRt.anchoredPosition = new Vector2(22f, -14f);
        tRt.sizeDelta = new Vector2(-44f, 28f);
        titleTmp.raycastTarget = false;

        var pillSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var tray = MakeImage("SegTray", card.transform, ColPillTray, pillSprite, Image.Type.Sliced);
        var trRt = tray.rectTransform;
        trRt.anchorMin = new Vector2(0f, 1f);
        trRt.anchorMax = new Vector2(1f, 1f);
        trRt.pivot = new Vector2(0f, 1f);
        trRt.anchoredPosition = new Vector2(22f, -46f);
        trRt.sizeDelta = new Vector2(-44f, 48f);

        var hlg = tray.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(5, 5, 5, 5);
        hlg.spacing = 6f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var ctrl = new SegmentedSelectorCtrl
        {
            pillBgs = new Image[options.Length],
            pillLabels = new TextMeshProUGUI[options.Length],
            onSelected = onSelected
        };

        for (int i = 0; i < options.Length; i++)
        {
            int idx = i;
            var optImg = MakeImage($"Opt_{i}", tray.transform, Color.clear, pillSprite, Image.Type.Sliced);
            var btn = optImg.gameObject.AddComponent<Button>();
            btn.targetGraphic = optImg;
            btn.onClick.AddListener(() =>
            {
                ctrl.SetSelectedWithoutNotify(idx);
                ctrl.onSelected?.Invoke(idx);
            });

            var lbl = MakeTMP("Label", optImg.transform, options[i], 17.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.Center);
            Stretch(lbl.rectTransform, 6f, 0f);
            lbl.raycastTarget = false;

            ctrl.pillBgs[i] = optImg;
            ctrl.pillLabels[i] = lbl;
        }

        descLabel = MakeTMP("Desc", card.transform, initialDesc, 14.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        var dRt = descLabel.rectTransform;
        dRt.anchorMin = new Vector2(0f, 0f);
        dRt.anchorMax = new Vector2(1f, 0f);
        dRt.pivot = new Vector2(0f, 0f);
        dRt.anchoredPosition = new Vector2(22f, 10f);
        dRt.sizeDelta = new Vector2(-44f, 36f);
        descLabel.textWrappingMode = TextWrappingModes.Normal;
        descLabel.raycastTarget = false;

        ctrl.SetSelectedWithoutNotify(0);
        return ctrl;
    }

    PillToggleCtrl AddToggleCard(Transform parent, string title, string desc, Action<bool> onChanged)
    {
        var card = MakeCardBox(parent, $"ToggleCard_{title}", 86f);

        var titleTmp = MakeTMP("Title", card.transform, title, 19f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        var tRt = titleTmp.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0f, 1f);
        tRt.anchoredPosition = new Vector2(22f, -15f);
        tRt.sizeDelta = new Vector2(-132f, 28f);
        titleTmp.raycastTarget = false;

        var descTmp = MakeTMP("Desc", card.transform, desc, 14.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        var dRt = descTmp.rectTransform;
        dRt.anchorMin = new Vector2(0f, 1f);
        dRt.anchorMax = new Vector2(1f, 1f);
        dRt.pivot = new Vector2(0f, 1f);
        dRt.anchoredPosition = new Vector2(22f, -45f);
        dRt.sizeDelta = new Vector2(-132f, 34f);
        descTmp.textWrappingMode = TextWrappingModes.Normal;
        descTmp.raycastTarget = false;

        // Pill toggle halus membulat identik dengan EldaraSettingsPanelUI
        var track = MakeImage("ToggleTrack", card.transform, ColTrackOff, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var trRt = track.rectTransform;
        trRt.anchorMin = trRt.anchorMax = new Vector2(1f, 0.5f);
        trRt.pivot = new Vector2(1f, 0.5f);
        trRt.anchoredPosition = new Vector2(-22f, 0f);
        trRt.sizeDelta = new Vector2(76f, 38f);

        var onGlyph = MakeTMP("OnGlyph", track.transform, "I", 15f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
        Center(onGlyph.rectTransform, new Vector2(22f, 24f), new Vector2(-17f, 0f));
        onGlyph.raycastTarget = false;

        var offGlyph = MakeTMP("OffGlyph", track.transform, "O", 14f, ColTextSecondary, FontStyles.Bold, TextAlignmentOptions.Center);
        Center(offGlyph.rectTransform, new Vector2(22f, 24f), new Vector2(17f, 0f));
        offGlyph.raycastTarget = false;

        var knob = MakeImage("Knob", track.transform, Color.white, EldaraItemIconFactory.GetCircleSprite(), Image.Type.Simple);
        Center(knob.rectTransform, new Vector2(30f, 30f), new Vector2(-20f, 0f));
        knob.raycastTarget = false;

        var ctrl = new PillToggleCtrl
        {
            trackImg = track,
            knobRt = knob.rectTransform,
            onGlyph = onGlyph,
            offGlyph = offGlyph,
            onChanged = onChanged
        };

        var btn = track.gameObject.AddComponent<Button>();
        btn.targetGraphic = track;
        btn.onClick.AddListener(() =>
        {
            ctrl.isOn = !ctrl.isOn;
            ctrl.onChanged?.Invoke(ctrl.isOn);
        });

        pillToggles.Add(ctrl);
        ctrl.SetWithoutNotify(false, instant: true);
        return ctrl;
    }

    Slider AddSliderCard(
        Transform parent, string title, string desc,
        float minVal, float maxVal, bool wholeNumbers,
        out TextMeshProUGUI valueBadgeLabel, Action<float> onChanged)
    {
        var card = MakeCardBox(parent, $"SliderCard_{title}", 122f);

        var titleTmp = MakeTMP("Title", card.transform, title, 19f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        var tRt = titleTmp.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0f, 1f);
        tRt.anchoredPosition = new Vector2(22f, -14f);
        tRt.sizeDelta = new Vector2(-220f, 28f);
        titleTmp.raycastTarget = false;

        // Pill badge nilai di kanan atas
        var badge = MakeImage("ValBadge", card.transform, ColPillTray, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var bRt = badge.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 1f);
        bRt.pivot = new Vector2(1f, 1f);
        bRt.anchoredPosition = new Vector2(-22f, -14f);
        bRt.sizeDelta = new Vector2(162f, 32f);
        badge.raycastTarget = false;

        valueBadgeLabel = MakeTMP("ValTxt", badge.transform, "Semua (100%)", 15f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(valueBadgeLabel.rectTransform, 8f, 0f);
        valueBadgeLabel.raycastTarget = false;

        var descTmp = MakeTMP("Desc", card.transform, desc, 14.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        var dRt = descTmp.rectTransform;
        dRt.anchorMin = new Vector2(0f, 1f);
        dRt.anchorMax = new Vector2(1f, 1f);
        dRt.pivot = new Vector2(0f, 1f);
        dRt.anchoredPosition = new Vector2(22f, -44f);
        dRt.sizeDelta = new Vector2(-44f, 26f);
        descTmp.raycastTarget = false;

        // Slider halus dengan gagang bundar 26x26 presisi (tidak gepeng / memanjang)
        var slGo = new GameObject("Slider", typeof(RectTransform));
        slGo.transform.SetParent(card.transform, false);
        var slRt = slGo.GetComponent<RectTransform>();
        slRt.anchorMin = new Vector2(0f, 0f);
        slRt.anchorMax = new Vector2(1f, 0f);
        slRt.pivot = new Vector2(0.5f, 0f);
        slRt.anchoredPosition = new Vector2(0f, 18f);
        slRt.sizeDelta = new Vector2(-44f, 28f);

        var pillSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var bg = MakeImage("TrackBg", slGo.transform, ColPillTray, pillSprite, Image.Type.Sliced);
        bg.pixelsPerUnitMultiplier = 3.2f;
        var bgRt = bg.rectTransform;
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.pivot = new Vector2(0.5f, 0.5f);
        bgRt.anchoredPosition = Vector2.zero;
        bgRt.sizeDelta = new Vector2(0f, 12f);

        var fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(slGo.transform, false);
        var faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.5f);
        faRt.anchorMax = new Vector2(1f, 0.5f);
        faRt.sizeDelta = new Vector2(-12f, 12f);

        var fill = MakeImage("Fill", fillArea.transform, ColAccentGreen, pillSprite, Image.Type.Sliced);
        fill.pixelsPerUnitMultiplier = 3.2f;
        Stretch(fill.rectTransform);

        var handleArea = new GameObject("HandleArea", typeof(RectTransform));
        handleArea.transform.SetParent(slGo.transform, false);
        var haRt = handleArea.GetComponent<RectTransform>();
        haRt.anchorMin = new Vector2(0f, 0.5f);
        haRt.anchorMax = new Vector2(1f, 0.5f);
        haRt.sizeDelta = new Vector2(-24f, 26f);

        var handle = MakeImage("Handle", handleArea.transform, Color.white, EldaraItemIconFactory.GetCircleSprite(), Image.Type.Simple);
        handle.rectTransform.sizeDelta = new Vector2(26f, 0f);

        var slider = slGo.AddComponent<Slider>();
        slider.minValue = minVal;
        slider.maxValue = maxVal;
        slider.wholeNumbers = wholeNumbers;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
        return slider;
    }

    Button MakeRoundedPillButton(string name, Transform parent, string label, Color bgCol, Color txtCol, float fontSize, Action onClick)
    {
        var img = MakeImage(name, parent, bgCol, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        cb.pressedColor = new Color(0.88f, 0.88f, 0.90f, 1f);
        btn.colors = cb;
        if (onClick != null) btn.onClick.AddListener(() => onClick());

        var tmp = MakeTMP("Label", img.transform, label, fontSize, txtCol, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(tmp.rectTransform, 14f, 0f);
        tmp.raycastTarget = false;
        return btn;
    }

    void AttachSlimScrollbar(Transform scrollParent, ScrollRect sr)
    {
        var pillSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var sbGo = MakeImage("Scrollbar", scrollParent, new Color(1f, 1f, 1f, 0.06f), pillSprite, Image.Type.Sliced);
        sbGo.pixelsPerUnitMultiplier = 4.0f;
        var sbRt = sbGo.rectTransform;
        sbRt.anchorMin = new Vector2(1f, 0f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.anchoredPosition = new Vector2(-4f, 0f);
        sbRt.sizeDelta = new Vector2(8f, -12f);

        var sliding = new GameObject("SlidingArea", typeof(RectTransform));
        sliding.transform.SetParent(sbGo.transform, false);
        Stretch(sliding.GetComponent<RectTransform>());

        var handle = MakeImage("Handle", sliding.transform, new Color(1f, 1f, 1f, 0.28f), pillSprite, Image.Type.Sliced);
        handle.pixelsPerUnitMultiplier = 4.0f;
        Stretch(handle.rectTransform);

        var sb = sbGo.gameObject.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;
        sb.handleRect = handle.rectTransform;
        sb.targetGraphic = handle;
        sr.verticalScrollbar = sb;
        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        sr.verticalScrollbarSpacing = 6f;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  GENERATOR THUMBNAIL PEMANDANGAN DUNIA PROSEDURAL (PER BENIH & FLAT)
    // ═══════════════════════════════════════════════════════════════════════
    Texture2D GetOrCreateWorldThumbnail(string seed, bool flatWorld)
    {
        string key = $"{seed ?? "0"}_{(flatWorld ? "flat" : "hills")}";
        if (thumbCache.TryGetValue(key, out Texture2D existing) && existing != null)
            return existing;

        var tex = GenerateScenicWorldTexture(key.GetHashCode(), flatWorld, 320, 160);
        thumbCache[key] = tex;
        return tex;
    }

    static Texture2D GenerateScenicWorldTexture(int seedHash, bool flatWorld, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var rng = new System.Random(seedHash);
        float phaseA = (float)rng.NextDouble() * 6.28f;
        float phaseB = (float)rng.NextDouble() * 6.28f;
        float sunX = Mathf.Lerp(0.18f, 0.82f, (float)rng.NextDouble());
        float sunY = Mathf.Lerp(0.74f, 0.86f, (float)rng.NextDouble());
        float skyWarmth = (float)rng.NextDouble() * 0.25f;

        Color skyTop    = Color.Lerp(new Color(0.28f, 0.56f, 0.90f), new Color(0.22f, 0.48f, 0.86f), skyWarmth);
        Color skyHorizon = Color.Lerp(new Color(0.68f, 0.86f, 0.98f), new Color(0.92f, 0.84f, 0.72f), skyWarmth);
        Color farHill   = new Color(0.28f, 0.50f, 0.38f);
        Color midHill   = new Color(0.24f, 0.54f, 0.26f);
        Color nearGrass = new Color(0.30f, 0.62f, 0.25f);
        Color riverCol  = new Color(0.18f, 0.52f, 0.76f);

        var pixels = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            float ny = y / (float)(h - 1);
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);

                // Langit cerah + matahari lembut
                Color col = Color.Lerp(skyHorizon, skyTop, Mathf.Pow(ny, 0.75f));
                float dxSun = (nx - sunX) * (w / (float)h);
                float dySun = ny - sunY;
                float dSun = Mathf.Sqrt(dxSun * dxSun + dySun * dySun);
                if (dSun < 0.24f)
                {
                    float glow = Mathf.Clamp01(1f - dSun / 0.24f);
                    col = Color.Lerp(col, new Color(1.00f, 0.96f, 0.76f), glow * glow * 0.75f);
                }

                // Awan lembut
                float cloudWave = Mathf.Sin(nx * 11f + phaseA) * 0.5f + Mathf.Sin(nx * 23f + phaseB) * 0.5f;
                if (ny > 0.68f && ny < 0.86f && cloudWave > 0.35f)
                {
                    float edge = Mathf.SmoothStep(0.35f, 0.75f, cloudWave) *
                                 Mathf.SmoothStep(0.68f, 0.75f, ny) *
                                 Mathf.SmoothStep(0.86f, 0.79f, ny);
                    col = Color.Lerp(col, new Color(0.97f, 0.98f, 1.00f), edge * 0.65f);
                }

                // Kontur bukit (atau padang rata bila Dunia Datar aktif)
                float farH = flatWorld
                    ? 0.44f
                    : 0.46f + 0.13f * Mathf.Sin(nx * 5.2f + phaseA) + 0.06f * Mathf.Sin(nx * 11.4f + phaseB);
                float midH = flatWorld
                    ? 0.38f
                    : 0.36f + 0.09f * Mathf.Sin(nx * 7.0f + phaseB) + 0.04f * Mathf.Cos(nx * 14f + phaseA);
                float nearH = flatWorld
                    ? 0.30f
                    : 0.26f + 0.05f * Mathf.Sin(nx * 8.5f + phaseA * 1.4f);

                if (ny < farH)
                    col = Color.Lerp(farHill * 0.90f, farHill * 1.12f, ny / Mathf.Max(0.01f, farH));
                if (ny < midH)
                    col = Color.Lerp(midHill * 0.85f, midHill * 1.12f, ny / Mathf.Max(0.01f, midH));

                // Sungai melengkung di lembah tengah
                float riverCenter = 0.52f + 0.14f * Mathf.Sin(ny * 10f + phaseA);
                float riverHalfW = Mathf.Lerp(0.14f, 0.03f, Mathf.Clamp01(ny / Mathf.Max(0.01f, midH)));
                if (ny < midH * 0.92f && Mathf.Abs(nx - riverCenter) < riverHalfW)
                {
                    float ripple = 0.94f + 0.08f * Mathf.Sin(nx * 50f + ny * 35f);
                    col = riverCol * ripple;
                }
                else if (ny < nearH)
                {
                    float shade = 0.88f + 0.18f * (ny / Mathf.Max(0.01f, nearH));
                    col = nearGrass * shade;
                }

                pixels[y * w + x] = col;
            }
        }

        // Tambahkan 4-5 pohon bulat halus & siluet pondok desa di tepi lembah
        int treeCount = flatWorld ? 4 : 7;
        for (int i = 0; i < treeCount; i++)
        {
            float tx = Mathf.Lerp(0.08f, 0.92f, (float)rng.NextDouble());
            if (Mathf.Abs(tx - 0.52f) < 0.14f) continue; // hindari menumpuk di sungai
            float baseY = flatWorld ? 0.33f : 0.28f + 0.05f * Mathf.Sin(tx * 8.5f + phaseA * 1.4f);
            DrawTreeBlob(pixels, w, h, tx, baseY, 0.042f + (float)rng.NextDouble() * 0.022f);
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }

    static void DrawTreeBlob(Color[] pixels, int w, int h, float cx, float baseY, float radius)
    {
        int px0 = Mathf.Clamp(Mathf.RoundToInt((cx - 0.012f) * w), 0, w - 1);
        int px1 = Mathf.Clamp(Mathf.RoundToInt((cx + 0.012f) * w), 0, w - 1);
        int py0 = Mathf.Clamp(Mathf.RoundToInt(baseY * h), 0, h - 1);
        int py1 = Mathf.Clamp(Mathf.RoundToInt((baseY + radius * 1.4f) * h), 0, h - 1);
        Color trunk = new Color(0.32f, 0.21f, 0.13f);
        for (int y = py0; y <= py1; y++)
            for (int x = px0; x <= px1; x++)
                pixels[y * w + x] = trunk;

        float cy = baseY + radius * 1.65f;
        float aspect = w / (float)h;
        int rx = Mathf.CeilToInt(radius * w);
        int ry = Mathf.CeilToInt(radius * aspect * h);
        int icx = Mathf.RoundToInt(cx * w);
        int icy = Mathf.RoundToInt(cy * h);
        Color leafDark = new Color(0.14f, 0.40f, 0.16f);
        Color leafLit  = new Color(0.24f, 0.56f, 0.20f);

        for (int y = Mathf.Max(0, icy - ry); y <= Mathf.Min(h - 1, icy + ry); y++)
        {
            for (int x = Mathf.Max(0, icx - rx); x <= Mathf.Min(w - 1, icx + rx); x++)
            {
                float dx = (x - icx) / (float)Mathf.Max(1, rx);
                float dy = (y - icy) / (float)Mathf.Max(1, ry);
                float d2 = dx * dx + dy * dy;
                if (d2 <= 1f)
                {
                    float lit = Mathf.Clamp01(0.55f + dy * 0.45f - dx * 0.2f);
                    pixels[y * w + x] = Color.Lerp(leafDark, leafLit, lit);
                }
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  HELPER PRIMITIF UI
    // ═══════════════════════════════════════════════════════════════════════
    static void AddFixedHeight(GameObject go, float h)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.minHeight = h;
        le.preferredHeight = h;
    }

    static Image MakeImage(string name, Transform parent, Color col, Sprite sprite, Image.Type imgType = Image.Type.Simple)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = col;
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = imgType;
        }
        return img;
    }

    static TextMeshProUGUI MakeTMP(string name, Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        EldaraItemIconFactory.ApplyCrispStyle(tmp, useShadow: false, useOutline: false);
        return tmp;
    }

    static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    static void Center(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }
}
