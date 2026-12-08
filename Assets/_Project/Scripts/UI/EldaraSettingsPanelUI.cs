using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel Pengaturan modern bergaya sidebar + daftar gulir (100% membulat, halus, tanpa kotak-kotak)
/// yang dipakai bersama oleh Main Menu (EldaraMainMenu) dan Menu Pause (PauseMenuUI).
/// Seluruh pengaturan lama, PlayerPrefs key, dan efek runtime dijaga 100% identik tanpa mengubah logika permainan.
/// </summary>
public class EldaraSettingsPanelUI : MonoBehaviour
{
    public enum Category
    {
        All,
        Controls,
        Video,
        Hud,
        Audio,
        Storage
    }

    // Palet modern kontras lembut (Header terang + Sidebar gelap + Kartu membulat elegan)
    static readonly Color ColBackdrop      = new Color(0.02f, 0.03f, 0.06f, 0.78f);
    static readonly Color ColShellBg       = new Color(0.14f, 0.15f, 0.18f, 0.99f);
    static readonly Color ColHeaderBg      = new Color(0.93f, 0.94f, 0.96f, 1.00f);
    static readonly Color ColHeaderInk     = new Color(0.13f, 0.14f, 0.18f, 1.00f);
    static readonly Color ColSidebarBg     = new Color(0.145f, 0.155f, 0.185f, 1.00f);
    static readonly Color ColContentBg     = new Color(0.185f, 0.195f, 0.230f, 1.00f);
    static readonly Color ColCardBg        = new Color(0.228f, 0.240f, 0.285f, 1.00f);
    static readonly Color ColCardBorder    = new Color(1.00f, 1.00f, 1.00f, 0.08f);
    static readonly Color ColDivider       = new Color(1.00f, 1.00f, 1.00f, 0.08f);
    static readonly Color ColTextPrimary   = new Color(0.96f, 0.97f, 0.99f, 1.00f);
    static readonly Color ColTextSecondary = new Color(0.69f, 0.72f, 0.78f, 1.00f);
    static readonly Color ColTextSection   = new Color(0.60f, 0.64f, 0.72f, 1.00f);
    static readonly Color ColAccentGreen   = new Color(0.24f, 0.65f, 0.29f, 1.00f);
    static readonly Color ColAccentGold    = new Color(0.94f, 0.78f, 0.36f, 1.00f);
    static readonly Color ColTrackOff      = new Color(0.32f, 0.34f, 0.40f, 1.00f);
    static readonly Color ColTabActive     = new Color(0.27f, 0.30f, 0.37f, 1.00f);
    static readonly Color ColTabIdle       = new Color(0.20f, 0.21f, 0.26f, 0.24f);
    static readonly Color ColPillTray      = new Color(0.14f, 0.15f, 0.19f, 1.00f);
    static readonly Color ColResetBtnBg    = new Color(0.92f, 0.93f, 0.95f, 1.00f);

    // State & callbacks
    Action onCloseCallback;
    Category activeCategory = Category.All;

    // UI References
    ScrollRect scrollRect;
    RectTransform contentRt;
    TextMeshProUGUI activeBadgeText;

    // Sidebar tabs
    class SidebarTabEntry
    {
        public Category category;
        public string title;
        public Image bg;
        public Image accentBar;
        public TextMeshProUGUI label;
    }
    readonly List<SidebarTabEntry> sidebarTabs = new List<SidebarTabEntry>();

    // Grouped items by category so switching tabs instantly shows/hides sections
    class CategorizedItem
    {
        public Category category;
        public GameObject go;
        public bool isHeader;
        public bool onlyWhenCategoryDirect; // hanya muncul saat tab kategorinya dibuka langsung (bukan di Semua Pengaturan)
        public bool onlyInAllTab;           // kartu pintasan khusus di tab Semua Pengaturan
    }
    readonly List<CategorizedItem> categorizedItems = new List<CategorizedItem>();

    // Keybind row controls
    class KeybindRowCtrl
    {
        public ControlAction action;
        public Image pillBg;
        public TextMeshProUGUI pillLabel;
    }
    readonly List<KeybindRowCtrl> keybindRows = new List<KeybindRowCtrl>();

    public static bool IsRebindingKey { get; private set; }
    static int rebindConsumedEscFrame = -1;
    public static bool ShouldBlockEscapeClose => IsRebindingKey || Time.frameCount == rebindConsumedEscFrame;

    KeybindRowCtrl listeningRow;
    int listeningStartFrame = -1;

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
                onGlyph.color = new Color(1f, 1f, 1f, animT * 0.92f);
            if (offGlyph != null)
                offGlyph.color = new Color(0.82f, 0.85f, 0.90f, (1f - animT) * 0.80f);
        }
    }
    readonly List<PillToggleCtrl> pillToggles = new List<PillToggleCtrl>();

    // Segmented rounded pill selectors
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

    // Live control handles for RefreshFromPrefs()
    Slider volumeSlider;
    TextMeshProUGUI volumeValText;
    Slider sensSlider;
    TextMeshProUGUI sensValText;
    Slider chunkSlider;
    TextMeshProUGUI chunkValText;
    SegmentedSelectorCtrl camModeSelector;
    SegmentedSelectorCtrl qualitySelector;
    PillToggleCtrl natureToggle;
    PillToggleCtrl fullscreenToggle;
    PillToggleCtrl coordsToggle;
    PillToggleCtrl daysToggle;

    // Kontrol tambahan Video & Penyesuaian Tampilan
    Slider brightnessSlider;
    TextMeshProUGUI brightnessValText;
    Slider fpsCapSlider;
    TextMeshProUGUI fpsCapValText;
    PillToggleCtrl smoothLightingToggle;
    PillToggleCtrl beautifulSkiesToggle;
    PillToggleCtrl renderCloudsToggle;
    PillToggleCtrl fancyBubblesToggle;
    PillToggleCtrl framePacingToggle;
    SegmentedSelectorCtrl uiProfileSelector;
    PillToggleCtrl hideHandToggle;
    PillToggleCtrl hidePaperDollToggle;
    PillToggleCtrl hideHudToggle;
    Slider hudOpacitySlider;
    TextMeshProUGUI hudOpacityValText;
    TextMeshProUGUI safeAreaBtnText;
    PillToggleCtrl dynamicFovToggle;
    PillToggleCtrl showPlayerNamesToggle;
    PillToggleCtrl showAutosaveIconToggle;

    // Kontrol Penyimpanan Lokal (Internal Game vs Internal HP / Laptop ala Minecraft)
    SegmentedSelectorCtrl storageLocationSelector;
    TextMeshProUGUI storageStatusTitleText;
    TextMeshProUGUI storageStatusDetailText;
    TextMeshProUGUI storageCopyBtnText;
    TextMeshProUGUI storageOpenFolderBtnText;
    string lastStorageFeedbackMsg;

    /// <summary>Membuat panel Pengaturan modern di bawah parent Canvas dan mengembalikan komponennya.</summary>
    public static EldaraSettingsPanelUI Create(Transform parent, Action onClose)
    {
        var go = new GameObject("EldaraSettingsPanel", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>());

        var ui = go.AddComponent<EldaraSettingsPanelUI>();
        ui.onCloseCallback = onClose;
        ui.BuildLayout();
        ui.RefreshFromPrefs(instantToggles: true);
        return ui;
    }

    void OnDisable()
    {
        CancelListening();
        lastStorageFeedbackMsg = null;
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

        // Tangkap tombol baru saat mode rebind sedang menunggu input
        if (listeningRow != null)
        {
            if (Time.frameCount > listeningStartFrame &&
                EldaraInputBindings.TryCaptureAnyInput(out InputBinding captured, out bool cancelled, out bool cleared))
            {
                if (cancelled)
                {
                    rebindConsumedEscFrame = Time.frameCount;
                }
                else
                {
                    EldaraInputBindings.SetBinding(listeningRow.action, cleared ? InputBinding.None : captured, savePrefs: true);
                }
                CancelListening();
                RefreshKeybindLabels();
            }
            return;
        }

        // Pintasan navigasi tab menu ([ / ]) & tombol batal mouse (Tombol 5)
        if (EldaraInputBindings.WasPressedThisFrame(ControlAction.MenuTabLeft))
            CycleSidebarTab(-1);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.MenuTabRight))
            CycleSidebarTab(1);
        else if (EldaraInputBindings.WasPressedThisFrame(ControlAction.MenuCancel))
            ClosePanel();
    }

    /// <summary>Sinkronkan semua kontrol UI dengan nilai PlayerPrefs / manajer runtime terbaru.</summary>
    public void RefreshFromPrefs(bool instantToggles = false)
    {
        CancelListening();

        float vol = PlayerPrefs.GetFloat("eldara_volume", AudioListener.volume);
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(vol);
        if (volumeValText != null) volumeValText.text = $"{Mathf.RoundToInt(vol * 100f)}%";

        float sens = Mathf.Clamp(PlayerPrefs.GetFloat("eldara_cam_sensitivity", 0.12f), 0.03f, 0.36f);
        if (sensSlider != null) sensSlider.SetValueWithoutNotify(sens);
        if (sensValText != null) sensValText.text = $"{Mathf.RoundToInt((sens / 0.12f) * 100f)}%";

        int camMode = Mathf.Clamp(PlayerPrefs.GetInt("eldara_cam_mode", 1), 0, 2);
        camModeSelector?.SetSelectedWithoutNotify(camMode);

        qualitySelector?.SetSelectedWithoutNotify(GraphicsQualityManager.CurrentTier);

        int chunks = NormalizeChunkStep(PlayerPrefs.GetInt("eldara_chunk_distance", 4));
        if (chunkSlider != null) chunkSlider.SetValueWithoutNotify(chunks / 2);
        if (chunkValText != null) chunkValText.text = FormatChunkShort(chunks);

        natureToggle?.SetWithoutNotify(NatureShaderSettings.IsMotionEnabled, instantToggles);
        coordsToggle?.SetWithoutNotify(CoordinatesHUD.IsEnabled, instantToggles);
        daysToggle?.SetWithoutNotify(CoordinatesHUD.IsDaysPlayedEnabled, instantToggles);
        fullscreenToggle?.SetWithoutNotify(GetCurrentFullscreenState(), instantToggles);

        // Sinkronisasi pengaturan Video & Penyesuaian Tampilan
        EldaraVideoSettings.EnsureLoaded();
        if (brightnessSlider != null) brightnessSlider.SetValueWithoutNotify(EldaraVideoSettings.Brightness);
        if (brightnessValText != null) brightnessValText.text = $"{Mathf.RoundToInt(EldaraVideoSettings.Brightness * 100f)}%";

        if (fpsCapSlider != null) fpsCapSlider.SetValueWithoutNotify(EldaraVideoSettings.FpsStep);
        if (fpsCapValText != null) fpsCapValText.text = EldaraVideoSettings.FormatFpsLabel(EldaraVideoSettings.FpsStep);

        smoothLightingToggle?.SetWithoutNotify(EldaraVideoSettings.SmoothLighting, instantToggles);
        beautifulSkiesToggle?.SetWithoutNotify(EldaraVideoSettings.BeautifulSkies, instantToggles);
        renderCloudsToggle?.SetWithoutNotify(EldaraVideoSettings.RenderClouds, instantToggles);
        fancyBubblesToggle?.SetWithoutNotify(EldaraVideoSettings.FancyBubbles, instantToggles);
        framePacingToggle?.SetWithoutNotify(EldaraVideoSettings.FramePacing, instantToggles);
        uiProfileSelector?.SetSelectedWithoutNotify(EldaraVideoSettings.UiProfile);

        hideHandToggle?.SetWithoutNotify(EldaraVideoSettings.HideHand, instantToggles);
        hidePaperDollToggle?.SetWithoutNotify(EldaraVideoSettings.HidePaperDoll, instantToggles);
        hideHudToggle?.SetWithoutNotify(EldaraVideoSettings.HideHud, instantToggles);
        if (hudOpacitySlider != null) hudOpacitySlider.SetValueWithoutNotify(EldaraVideoSettings.HudOpacity);
        if (hudOpacityValText != null) hudOpacityValText.text = $"{Mathf.RoundToInt(EldaraVideoSettings.HudOpacity * 100f)}%";
        if (safeAreaBtnText != null) safeAreaBtnText.text = EldaraVideoSettings.FormatSafeAreaLabel(EldaraVideoSettings.SafeAreaMode);
        dynamicFovToggle?.SetWithoutNotify(EldaraVideoSettings.DynamicFov, instantToggles);
        showPlayerNamesToggle?.SetWithoutNotify(EldaraVideoSettings.ShowPlayerNames, instantToggles);
        showAutosaveIconToggle?.SetWithoutNotify(EldaraVideoSettings.ShowAutosaveIcon, instantToggles);

        RefreshStorageControls();
        RefreshKeybindLabels();
    }

    void RefreshStorageControls()
    {
        var loc = EldaraLocalStorage.Location;

        storageLocationSelector?.SetSelectedWithoutNotify((int)loc);

        int appCount = EldaraLocalStorage.CountWorldsInLocation(EldaraStorageLocation.AppInternal);
        int extCount = EldaraLocalStorage.CountWorldsInLocation(EldaraStorageLocation.DeviceExternal);
        string activePath = EldaraLocalStorage.GetActiveSaveDirectory();
        bool canSwitch = EldaraLocalStorage.CanChangeLocationNow;

        if (storageStatusTitleText != null)
        {
            storageStatusTitleText.text = loc == EldaraStorageLocation.DeviceExternal
                ? "Aktif: Internal HP / Laptop (Aman saat game dihapus)"
                : "Aktif: Internal Game (Ikut hilang jika game dihapus)";
            storageStatusTitleText.color = loc == EldaraStorageLocation.DeviceExternal
                ? new Color(0.56f, 0.96f, 0.68f, 1f)
                : ColAccentGold;
        }

        if (storageStatusDetailText != null)
        {
            string lockNote = canSwitch
                ? ""
                : "\n<color=#FFD275>• Kembali ke Menu Utama untuk mengubah lokasi penyimpanan.</color>";
            string feedbackLine = string.IsNullOrEmpty(lastStorageFeedbackMsg)
                ? ""
                : $"\n<color=#8AE8FF>• {lastStorageFeedbackMsg}</color>";
            storageStatusDetailText.text =
                $"Folder aktif: {activePath}\n" +
                $"Terdeteksi: {appCount} dunia di Internal Game  •  {extCount} dunia di Internal HP / Laptop" +
                lockNote + feedbackLine;
        }

        if (storageCopyBtnText != null)
        {
            storageCopyBtnText.text = loc == EldaraStorageLocation.DeviceExternal
                ? "Salin ke Internal Game"
                : "Salin ke HP / Laptop";
        }

        if (storageOpenFolderBtnText != null)
        {
#if UNITY_ANDROID || UNITY_IOS
            storageOpenFolderBtnText.text = "Lihat Jalur";
#else
            storageOpenFolderBtnText.text = "Buka Folder";
#endif
        }
    }

    void BuildLayout()
    {
        // 1. Backdrop redup halus menangkap klik
        var backdrop = MakeImage("Backdrop", transform, ColBackdrop, null);
        Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;

        // 2. Cangkang utama membulat halus (1540x890 di kanvas 1920x1080)
        var shellSprite = EldaraItemIconFactory.GetRoundedPanelSprite(26, withTopGloss: false, withBorder: true, borderCol: new Color(1f, 1f, 1f, 0.12f));
        var shell = MakeImage("SettingsWindow", transform, ColShellBg, shellSprite, Image.Type.Sliced);
        Center(shell.rectTransform, new Vector2(1540f, 890f), Vector2.zero);
        var shadow = shell.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.62f);
        shadow.effectDistance = new Vector2(0f, -10f);

        // 3. Header atas terang membulat di sudut atas (serupa referensi, 100% non-kotak)
        BuildHeader(shell.transform);

        // 4. Area Isi 2 Kolom (di bawah header 82px)
        var body = new GameObject("Body", typeof(RectTransform));
        body.transform.SetParent(shell.transform, false);
        var bodyRt = body.GetComponent<RectTransform>();
        bodyRt.anchorMin = Vector2.zero;
        bodyRt.anchorMax = Vector2.one;
        bodyRt.offsetMin = new Vector2(2f, 2f);
        bodyRt.offsetMax = new Vector2(-2f, -84f);

        BuildSidebar(body.transform);
        BuildContentArea(body.transform);

        // Garis pemisah tipis antara sidebar & konten
        var vDiv = MakeImage("VerticalDivider", body.transform, ColDivider, null);
        vDiv.rectTransform.anchorMin = new Vector2(0f, 0f);
        vDiv.rectTransform.anchorMax = new Vector2(0f, 1f);
        vDiv.rectTransform.pivot = new Vector2(0f, 0.5f);
        vDiv.rectTransform.anchoredPosition = new Vector2(382f, 0f);
        vDiv.rectTransform.sizeDelta = new Vector2(1.5f, 0f);
        vDiv.raycastTarget = false;

        SelectCategory(Category.All);
    }

    void BuildHeader(Transform shellParent)
    {
        var topSprite = EldaraItemIconFactory.GetSelectiveRoundedSprite(24, roundTL: true, roundTR: true, roundBL: false, roundBR: false);
        var header = MakeImage("HeaderBar", shellParent, ColHeaderBg, topSprite, Image.Type.Sliced);
        var hRt = header.rectTransform;
        hRt.anchorMin = new Vector2(0f, 1f);
        hRt.anchorMax = new Vector2(1f, 1f);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = new Vector2(0f, -2f);
        hRt.sizeDelta = new Vector2(-4f, 82f);

        // Tombol Kembali membulat di kiri atas (< Kembali)
        var backPillSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var backImg = MakeImage("BackButton", header.transform, new Color(0.84f, 0.86f, 0.90f, 0.85f), backPillSprite, Image.Type.Sliced);
        var bRt = backImg.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 0.5f);
        bRt.pivot = new Vector2(0f, 0.5f);
        bRt.anchoredPosition = new Vector2(24f, 0f);
        bRt.sizeDelta = new Vector2(148f, 46f);

        var backBtn = backImg.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = backImg;
        var nav = backBtn.navigation; nav.mode = Navigation.Mode.None; backBtn.navigation = nav;
        var cb = backBtn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.92f, 0.94f, 0.98f, 1f);
        cb.pressedColor = new Color(0.76f, 0.79f, 0.85f, 1f);
        cb.fadeDuration = 0.08f;
        backBtn.colors = cb;
        backBtn.onClick.AddListener(ClosePanel);

        var backIcon = MakeImage("BackIcon", backImg.transform, ColHeaderInk, EldaraItemIconFactory.GetSettingsCategoryIcon("back"));
        var biRt = backIcon.rectTransform;
        biRt.anchorMin = biRt.anchorMax = new Vector2(0f, 0.5f);
        biRt.pivot = new Vector2(0.5f, 0.5f);
        biRt.anchoredPosition = new Vector2(28f, 0f);
        biRt.sizeDelta = new Vector2(20f, 20f);
        backIcon.raycastTarget = false;

        var backTxt = MakeTMP("BackLabel", backImg.transform, "Kembali", 18, ColHeaderInk, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, useShadow: false);
        backTxt.rectTransform.anchorMin = Vector2.zero;
        backTxt.rectTransform.anchorMax = Vector2.one;
        backTxt.rectTransform.offsetMin = new Vector2(46f, 0f);
        backTxt.rectTransform.offsetMax = new Vector2(-12f, 0f);

        // Judul tengah "PENGATURAN"
        var title = MakeTMP("HeaderTitle", header.transform, "PENGATURAN", 30, ColHeaderInk, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        title.characterSpacing = 5f;
        Center(title.rectTransform, new Vector2(480f, 52f), Vector2.zero);

        // Lencana kategori aktif di kanan atas
        var badgeBg = MakeImage("CategoryBadge", header.transform, new Color(0.84f, 0.86f, 0.91f, 0.9f), backPillSprite, Image.Type.Sliced);
        var abRt = badgeBg.rectTransform;
        abRt.anchorMin = abRt.anchorMax = new Vector2(1f, 0.5f);
        abRt.pivot = new Vector2(1f, 0.5f);
        abRt.anchoredPosition = new Vector2(-24f, 0f);
        abRt.sizeDelta = new Vector2(236f, 38f);
        badgeBg.raycastTarget = false;

        activeBadgeText = MakeTMP("BadgeText", badgeBg.transform, "Semua Pengaturan", 15, new Color(0.24f, 0.27f, 0.34f, 1f), FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Stretch(activeBadgeText.rectTransform);
    }

    void BuildSidebar(Transform bodyParent)
    {
        var sideSprite = EldaraItemIconFactory.GetSelectiveRoundedSprite(24, roundTL: false, roundTR: false, roundBL: true, roundBR: false);
        var sidebar = MakeImage("Sidebar", bodyParent, ColSidebarBg, sideSprite, Image.Type.Sliced);
        var sRt = sidebar.rectTransform;
        sRt.anchorMin = new Vector2(0f, 0f);
        sRt.anchorMax = new Vector2(0f, 1f);
        sRt.pivot = new Vector2(0f, 0.5f);
        sRt.anchoredPosition = Vector2.zero;
        sRt.sizeDelta = new Vector2(382f, 0f);

        var vlg = sidebar.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(18, 18, 20, 20);
        vlg.spacing = 5f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        AddSidebarGroupHeader(sidebar.transform, "UMUM");
        AddSidebarTab(sidebar.transform, Category.All, "Semua Pengaturan", "all", new Color(0.22f, 0.54f, 0.88f, 1f));

        AddSidebarSpacer(sidebar.transform, 10f);
        AddSidebarGroupHeader(sidebar.transform, "KONTROL");
        AddSidebarTab(sidebar.transform, Category.Controls, "Keyboard & Mouse", "camera", new Color(0.36f, 0.45f, 0.88f, 1f));

        AddSidebarSpacer(sidebar.transform, 10f);
        AddSidebarGroupHeader(sidebar.transform, "TAMPILAN");
        AddSidebarTab(sidebar.transform, Category.Video, "Video & Grafis", "video", new Color(0.21f, 0.62f, 0.36f, 1f));
        AddSidebarTab(sidebar.transform, Category.Hud, "Antarmuka (HUD)", "hud", new Color(0.84f, 0.58f, 0.16f, 1f));

        AddSidebarSpacer(sidebar.transform, 10f);
        AddSidebarGroupHeader(sidebar.transform, "SUARA");
        AddSidebarTab(sidebar.transform, Category.Audio, "Audio", "audio", new Color(0.56f, 0.36f, 0.88f, 1f));

        AddSidebarSpacer(sidebar.transform, 10f);
        AddSidebarGroupHeader(sidebar.transform, "PENYIMPANAN");
        AddSidebarTab(sidebar.transform, Category.Storage, "Penyimpanan", "storage", new Color(0.16f, 0.62f, 0.56f, 1f));

        // Petunjuk singkat di bagian bawah sidebar
        var spacer = new GameObject("FlexSpacer", typeof(RectTransform), typeof(LayoutElement));
        spacer.transform.SetParent(sidebar.transform, false);
        var spLe = spacer.GetComponent<LayoutElement>();
        spLe.minHeight = 0f;
        spLe.preferredHeight = 0f;
        spLe.flexibleHeight = 1f;

        var tipCard = MakeImage("SidebarHint", sidebar.transform, new Color(0.19f, 0.21f, 0.26f, 0.85f),
            EldaraItemIconFactory.GetRoundedPanelSprite(14, false, true, new Color(1f, 1f, 1f, 0.06f)), Image.Type.Sliced);
        var tipLe = tipCard.gameObject.AddComponent<LayoutElement>();
        tipLe.minHeight = 64f;
        tipLe.preferredHeight = 64f;
        tipCard.raycastTarget = false;

        var tipTxt = MakeTMP("TipText", tipCard.transform,
            "Semua perubahan langsung tersimpan otomatis. Tekan ESC untuk menutup.",
            13.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, useShadow: false);
        tipTxt.textWrappingMode = TextWrappingModes.Normal;
        Stretch(tipTxt.rectTransform);
        tipTxt.rectTransform.offsetMin = new Vector2(16f, 8f);
        tipTxt.rectTransform.offsetMax = new Vector2(-16f, -8f);
    }

    void AddSidebarGroupHeader(Transform parent, string label)
    {
        var row = new GameObject("Group_" + label, typeof(RectTransform), typeof(LayoutElement));
        row.transform.SetParent(parent, false);
        var le = row.GetComponent<LayoutElement>();
        le.minHeight = 24f;
        le.preferredHeight = 24f;

        var txt = MakeTMP("Label", row.transform, label, 13f, ColTextSection, FontStyles.Bold, TextAlignmentOptions.BottomLeft, useShadow: false);
        txt.characterSpacing = 3f;
        Stretch(txt.rectTransform);
        txt.rectTransform.offsetMin = new Vector2(12f, 2f);
        txt.rectTransform.offsetMax = new Vector2(-8f, 0f);
    }

    void AddSidebarSpacer(Transform parent, float h)
    {
        var sp = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
        sp.transform.SetParent(parent, false);
        var le = sp.GetComponent<LayoutElement>();
        le.minHeight = h;
        le.preferredHeight = h;

        var line = MakeImage("Line", sp.transform, ColDivider, null);
        line.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        line.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        line.rectTransform.offsetMin = new Vector2(8f, -0.5f);
        line.rectTransform.offsetMax = new Vector2(-8f, 0.5f);
        line.raycastTarget = false;
    }

    void AddSidebarTab(Transform parent, Category category, string title, string iconKey, Color badgeColor)
    {
        var tabSprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: false, withBorder: false);
        var bg = MakeImage("Tab_" + category, parent, ColTabIdle, tabSprite, Image.Type.Sliced);
        var le = bg.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 52f;
        le.preferredHeight = 52f;

        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.14f, 1.18f, 1f);
        cb.pressedColor = new Color(0.90f, 0.92f, 0.96f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(() => SelectCategory(category));

        // Indikator aksen kapsul lembut di kiri saat aktif
        var accentBar = MakeImage("Accent", bg.transform, ColAccentGreen, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        accentBar.pixelsPerUnitMultiplier = 4.0f;
        var aRt = accentBar.rectTransform;
        aRt.anchorMin = aRt.anchorMax = new Vector2(0f, 0.5f);
        aRt.pivot = new Vector2(0f, 0.5f);
        aRt.anchoredPosition = new Vector2(6f, 0f);
        aRt.sizeDelta = new Vector2(5f, 30f);
        accentBar.raycastTarget = false;

        // Lencana bulat membulat untuk ikon kategori
        var iconBg = MakeImage("IconBadge", bg.transform, badgeColor, EldaraItemIconFactory.GetRoundedPanelSprite(11, false, false), Image.Type.Sliced);
        var ibRt = iconBg.rectTransform;
        ibRt.anchorMin = ibRt.anchorMax = new Vector2(0f, 0.5f);
        ibRt.pivot = new Vector2(0f, 0.5f);
        ibRt.anchoredPosition = new Vector2(20f, 0f);
        ibRt.sizeDelta = new Vector2(36f, 36f);
        iconBg.raycastTarget = false;

        var icon = MakeImage("Icon", iconBg.transform, Color.white, EldaraItemIconFactory.GetSettingsCategoryIcon(iconKey));
        Center(icon.rectTransform, new Vector2(22f, 22f), Vector2.zero);
        icon.raycastTarget = false;

        // Teks judul kategori
        var label = MakeTMP("Label", bg.transform, title, 18.5f, ColTextPrimary, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, useShadow: false);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(68f, 0f);
        label.rectTransform.offsetMax = new Vector2(-14f, 0f);

        sidebarTabs.Add(new SidebarTabEntry
        {
            category = category,
            title = title,
            bg = bg,
            accentBar = accentBar,
            label = label
        });
    }

    void BuildContentArea(Transform bodyParent)
    {
        var rightSprite = EldaraItemIconFactory.GetSelectiveRoundedSprite(24, roundTL: false, roundTR: false, roundBL: false, roundBR: true);
        var rightBg = MakeImage("ContentPanel", bodyParent, ColContentBg, rightSprite, Image.Type.Sliced);
        var rRt = rightBg.rectTransform;
        rRt.anchorMin = Vector2.zero;
        rRt.anchorMax = Vector2.one;
        rRt.offsetMin = new Vector2(384f, 0f);
        rRt.offsetMax = Vector2.zero;

        // ScrollRect modern dengan viewport RectMask2D
        var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(rightBg.transform, false);
        var svRt = scrollGo.GetComponent<RectTransform>();
        svRt.anchorMin = Vector2.zero;
        svRt.anchorMax = Vector2.one;
        svRt.offsetMin = new Vector2(0f, 4f);
        svRt.offsetMax = new Vector2(-22f, -4f);

        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        viewport.transform.SetParent(scrollGo.transform, false);
        var vpRt = viewport.GetComponent<RectTransform>();
        Stretch(vpRt);
        viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

        var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = Vector2.zero;

        var cVlg = content.GetComponent<VerticalLayoutGroup>();
        cVlg.padding = new RectOffset(34, 24, 26, 36);
        cVlg.spacing = 12f;
        cVlg.childControlWidth = true;
        cVlg.childControlHeight = true;
        cVlg.childForceExpandWidth = true;
        cVlg.childForceExpandHeight = false;

        var fitter = content.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Scrollbar tipis membulat di kanan
        var sbGo = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        sbGo.transform.SetParent(rightBg.transform, false);
        var sbRt = sbGo.GetComponent<RectTransform>();
        sbRt.anchorMin = new Vector2(1f, 0f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.anchoredPosition = new Vector2(-8f, 0f);
        sbRt.sizeDelta = new Vector2(8f, -24f);
        var sbBg = sbGo.GetComponent<Image>();
        sbBg.sprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        sbBg.type = Image.Type.Sliced;
        sbBg.pixelsPerUnitMultiplier = 4.0f;
        sbBg.color = new Color(0.11f, 0.12f, 0.15f, 0.65f);

        var slideArea = new GameObject("SlidingArea", typeof(RectTransform));
        slideArea.transform.SetParent(sbGo.transform, false);
        Stretch(slideArea.GetComponent<RectTransform>());

        var sbHandle = MakeImage("Handle", slideArea.transform, new Color(0.46f, 0.50f, 0.58f, 0.85f), EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        sbHandle.pixelsPerUnitMultiplier = 4.0f;
        Stretch(sbHandle.rectTransform);

        var scrollbar = sbGo.GetComponent<Scrollbar>();
        scrollbar.handleRect = sbHandle.rectTransform;
        scrollbar.targetGraphic = sbHandle;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;

        scrollRect = scrollGo.GetComponent<ScrollRect>();
        scrollRect.viewport = vpRt;
        scrollRect.content = contentRt;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = true;
        scrollRect.decelerationRate = 0.10f;
        scrollRect.scrollSensitivity = 42f;
        scrollRect.verticalScrollbar = scrollbar;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        // ═══════════════════════════════════════════════════════════════════
        //  1. KONTROL & KAMERA
        // ═══════════════════════════════════════════════════════════════════
        AddSectionHeading(Category.Controls, "KEYBOARD & MOUSE");

        // Sensitivitas Mouse / Kamera
        AddSliderRow(
            Category.Controls,
            "Sensitivitas Kamera & Mouse",
            "Mengatur kecepatan putaran kamera saat menggerakkan mouse di dunia Eldara.",
            0.03f, 0.36f, false,
            out sensSlider, out sensValText,
            s =>
            {
                PlayerPrefs.SetFloat("eldara_cam_sensitivity", s);
                sensValText.text = $"{Mathf.RoundToInt((s / 0.12f) * 100f)}%";
                if (CameraRig.Instance != null) CameraRig.Instance.Sensitivity = s;
            });

        // Kartu pintasan ringkas di tab "Semua Pengaturan" menuju daftar lengkap pemetaan tombol
        AddKeybindShortcutCard();

        // Pemetaan Lengkap Keyboard & Mouse (tampil saat membuka tab Keyboard & Mouse)
        AddSectionHeadingWithSub(
            Category.Controls,
            "PEMETAAN KEYBOARD & MOUSE",
            "Klik tombol untuk mengganti pintasan • Backspace untuk mengosongkan • ESC untuk batal",
            onlyWhenCategoryDirect: true);

        for (int i = 0; i < EldaraInputBindings.AllActions.Length; i++)
        {
            var meta = EldaraInputBindings.AllActions[i];
            if (!meta.isChord)
                AddKeybindRow(Category.Controls, meta);
        }

        // Bagian AKORD (Tombol yang digunakan dengan 'CTRL + ALT')
        AddSectionHeadingWithSub(
            Category.Controls,
            "AKORD",
            "Tombol yang digunakan dengan 'CTRL + ALT'",
            onlyWhenCategoryDirect: true);

        for (int i = 0; i < EldaraInputBindings.AllActions.Length; i++)
        {
            var meta = EldaraInputBindings.AllActions[i];
            if (meta.isChord)
                AddKeybindRow(Category.Controls, meta);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  2. VIDEO & GRAFIS
        // ═══════════════════════════════════════════════════════════════════
        AddSectionHeading(Category.Video, "VIDEO & GRAFIS");

        // Mode Kamera (3 pilihan membulat)
        camModeSelector = AddSegmentedRow(
            Category.Video,
            "Mode Kamera",
            "Pilih sudut pandang Orang Pertama (FPV) atau Orang Ketiga (bisa juga tekan V).",
            new[] { "Orang Pertama", "Belakang", "Depan" },
            456f,
            mode =>
            {
                PlayerPrefs.SetInt("eldara_cam_mode", mode);
                if (CameraRig.Instance != null) CameraRig.Instance.SetMode((CameraMode)mode);
            });

        // Kualitas Grafis PC 4-Tingkat
        qualitySelector = AddSegmentedRow(
            Category.Video,
            "Kualitas Grafis",
            "Menyesuaikan resolusi render, jarak bayangan, dan efek pasca-proses untuk performa PC.",
            new[] { "Rendah", "Sedang", "Tinggi", "Ultra" },
            430f,
            tier => GraphicsQualityManager.ApplyTier(tier, savePrefs: true));

        // Jarak Render Chunk (2, 4, 6, 8, 10 Chunk)
        AddSliderRow(
            Category.Video,
            "Jarak Render Chunk",
            "Jarak muat petak pepohonan & padang rumput sekitar pemain (25 meter per chunk).",
            1f, 5f, true,
            out chunkSlider, out chunkValText,
            step =>
            {
                int chunks = Mathf.Clamp(Mathf.RoundToInt(step) * 2, 2, 10);
                PlayerPrefs.SetInt("eldara_chunk_distance", chunks);
                chunkValText.text = FormatChunkShort(chunks);
                if (ChunkRenderDistance.Instance != null) ChunkRenderDistance.Instance.SetRenderDistance(chunks);
            });

        // Shader & Gerak Alam
        natureToggle = AddToggleRow(
            Category.Video,
            "Shader & Gerak Alam",
            "Menggerakkan daun pohon, rumput, bunga & arus sungai. Matikan untuk mode diam bebas lag.",
            on => NatureShaderSettings.SetMotionEnabled(on));

        // Mode Layar Penuh
        string fsDesc =
#if UNITY_EDITOR
            "Di Editor: memaksimalkan jendela Game View. Pada build game: layar penuh monitor.";
#else
            "Menampilkan permainan dalam mode layar penuh monitor tanpa bingkai jendela.";
#endif
        fullscreenToggle = AddToggleRow(
            Category.Video,
            "Layar Penuh",
            fsDesc,
            on => EldaraMainMenu.SetFullscreen(on));

        // Kartu pintasan ringkas di tab "Semua Pengaturan" menuju opsi Video & Penyesuaian Tampilan lengkap
        AddCategoryShortcutCard(
            Category.Video,
            "Kecerahan, Framerate & Penyesuaian Tampilan",
            "Atur kecerahan, batas FPS, pencahayaan halus, langit, awan, sembunyikan tangan/HUD, & keburaman HUD.",
            "Buka Video  ›");

        // ── OPSI VIDEO & PERFORMA LANJUTAN (tampil langsung di tab Video & Grafis) ──
        AddSectionHeadingWithSub(
            Category.Video,
            "KUALITAS & PERFORMA VISUAL",
            "Atur kecerahan layar, kestabilan framerate, serta efek atmosfer langit",
            onlyWhenCategoryDirect: true);

        AddSliderRow(
            Category.Video,
            "Kecerahan",
            "Jika layar masih terlalu gelap, ubah pengaturan kecerahan ini atau pada monitor perangkatmu.",
            0f, 1f, false,
            out brightnessSlider, out brightnessValText,
            v =>
            {
                EldaraVideoSettings.SetBrightness(v);
                brightnessValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            },
            onlyWhenCategoryDirect: true);

        AddSliderRow(
            Category.Video,
            "Batas Framerate",
            "Batasi frame maksimum per detik untuk mempertahankan frame rate stabil atau mencegah perangkat panas.",
            0f, EldaraVideoSettings.FpsStepValues.Length - 1, true,
            out fpsCapSlider, out fpsCapValText,
            v =>
            {
                int step = Mathf.RoundToInt(v);
                EldaraVideoSettings.SetFpsStep(step);
                fpsCapValText.text = EldaraVideoSettings.FormatFpsLabel(step);
            },
            onlyWhenCategoryDirect: true);

        smoothLightingToggle = AddToggleRow(
            Category.Video,
            "Pencahayaan Halus",
            "Transisi lebih baik untuk bayangan dan kecerahan yang tampak lebih alami.",
            on => EldaraVideoSettings.SetSmoothLighting(on),
            onlyWhenCategoryDirect: true);

        beautifulSkiesToggle = AddToggleRow(
            Category.Video,
            "Langit Indah",
            "Tampilkan matahari, bulan, bintang, dan efek atmosfer langit.",
            on => EldaraVideoSettings.SetBeautifulSkies(on),
            onlyWhenCategoryDirect: true);

        renderCloudsToggle = AddToggleRow(
            Category.Video,
            "Render Awan",
            "Awan kecil bahagia di langit.",
            on => EldaraVideoSettings.SetRenderClouds(on),
            onlyWhenCategoryDirect: true);

        fancyBubblesToggle = AddToggleRow(
            Category.Video,
            "Gelembung Indah",
            "Gelembung air dengan tampilan lebih detail dan bergaya.",
            on => EldaraVideoSettings.SetFancyBubbles(on),
            onlyWhenCategoryDirect: true);

        framePacingToggle = AddToggleRow(
            Category.Video,
            "Atur tempo frame",
            "Aktifkan ini untuk pengalaman lebih mulus dan stabil (VSync). Dapat menurunkan kecepatan frame puncak.",
            on => EldaraVideoSettings.SetFramePacing(on),
            onlyWhenCategoryDirect: true);

        uiProfileSelector = AddSegmentedRow(
            Category.Video,
            "Profil UI",
            "Pilih tata letak antarmuka bergaya Klasik PC atau Saku.",
            new[] { "Klasik", "Saku" },
            260f,
            p => EldaraVideoSettings.SetUiProfile(p),
            onlyWhenCategoryDirect: true);

        // ── PENYESUAIAN TAMPILAN ──
        AddSectionHeadingWithSub(
            Category.Video,
            "PENYESUAIAN TAMPILAN",
            "Bangun, streaming, atau ambil cuplikan layar tanpa gangguan",
            onlyWhenCategoryDirect: true);

        hideHandToggle = AddToggleRow(
            Category.Video,
            "Sembunyikan Tangan",
            "Sembunyikan tangan dan alat kamu di sudut pandang orang pertama.",
            on => EldaraVideoSettings.SetHideHand(on),
            onlyWhenCategoryDirect: true);

        hidePaperDollToggle = AddToggleRow(
            Category.Video,
            "Sembunyikan Boneka Kertas",
            "Sembunyikan pratinjau karakter saat berenang, menyelinap, terbang, atau menunggang.",
            on => EldaraVideoSettings.SetHidePaperDoll(on),
            onlyWhenCategoryDirect: true);

        hideHudToggle = AddToggleRow(
            Category.Video,
            "Sembunyikan HUD",
            "Sembunyikan tampilan layar utama, termasuk kesehatan, kelaparan, jam, dan barisan item.",
            on => EldaraVideoSettings.SetHideHud(on),
            onlyWhenCategoryDirect: true);

        AddSliderRow(
            Category.Video,
            "Keburaman HUD",
            "Sesuaikan seberapa besar kamu dapat melihat menembus tampilan HUD.",
            0.1f, 1f, false,
            out hudOpacitySlider, out hudOpacityValText,
            v =>
            {
                EldaraVideoSettings.SetHudOpacity(v);
                hudOpacityValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            },
            onlyWhenCategoryDirect: true);

        safeAreaBtnText = AddActionButtonRow(
            Category.Video,
            "Ganti Area Aman Layar",
            "Pastikan game terlihat rapi dan nyaman di seluruh tepi layar perangkatmu.",
            EldaraVideoSettings.FormatSafeAreaLabel(EldaraVideoSettings.SafeAreaMode),
            248f,
            () =>
            {
                int next = EldaraVideoSettings.CycleSafeAreaMode();
                if (safeAreaBtnText != null)
                    safeAreaBtnText.text = EldaraVideoSettings.FormatSafeAreaLabel(next);
            },
            onlyWhenCategoryDirect: true);

        dynamicFovToggle = AddToggleRow(
            Category.Video,
            "Bidang tampilan dapat diubah saat bermain",
            "Izinkan efek saat bermain seperti berlari cepat atau membidik busur untuk mengubah Bidang Pandang sementara.",
            on => EldaraVideoSettings.SetDynamicFov(on),
            onlyWhenCategoryDirect: true);

        showPlayerNamesToggle = AddToggleRow(
            Category.Video,
            "Tampilkan nama pemain",
            "Tampilkan nama-nama di atas kepala karakter dan warga desa.",
            on => EldaraVideoSettings.SetShowPlayerNames(on),
            onlyWhenCategoryDirect: true);

        showAutosaveIconToggle = AddToggleRow(
            Category.Video,
            "Tampilkan ikon simpan otomatis",
            "Tampilkan indikator ikon di sudut layar saat game menyimpan progres otomatis.",
            on => EldaraVideoSettings.SetShowAutosaveIcon(on),
            onlyWhenCategoryDirect: true);

        // ═══════════════════════════════════════════════════════════════════
        //  3. ANTARMUKA (HUD)
        // ═══════════════════════════════════════════════════════════════════
        AddSectionHeading(Category.Hud, "ANTARMUKA & HUD");

        coordsToggle = AddToggleRow(
            Category.Hud,
            "Tampilkan Koordinat Posisi (X, Y, Z)",
            "Menampilkan koordinat posisi & arah mata angin di bawah bar hati (pintasan F3).",
            on => CoordinatesHUD.SetEnabled(on));

        daysToggle = AddToggleRow(
            Category.Hud,
            "Tampilkan Jumlah Hari Bermain",
            "Menampilkan penghitung jumlah hari petualangan yang telah dilewati di sudut kiri atas.",
            on => CoordinatesHUD.SetDaysPlayedEnabled(on));

        // ═══════════════════════════════════════════════════════════════════
        //  4. AUDIO
        // ═══════════════════════════════════════════════════════════════════
        AddSectionHeading(Category.Audio, "AUDIO & SUARA");

        AddSliderRow(
            Category.Audio,
            "Volume Suara Utama",
            "Mengatur tingkat kekerasan seluruh musik latar, efek lingkungan, dan suara permainan.",
            0f, 1f, false,
            out volumeSlider, out volumeValText,
            v =>
            {
                AudioListener.volume = v;
                PlayerPrefs.SetFloat("eldara_volume", v);
                volumeValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            });

        // ═══════════════════════════════════════════════════════════════════
        //  5. PENYIMPANAN LOKAL (ALA MINECRAFT: INTERNAL GAME vs HP / LAPTOP)
        // ═══════════════════════════════════════════════════════════════════
        AddSectionHeading(Category.Storage, "PENYIMPANAN & DATA DUNIA");

        storageLocationSelector = AddSegmentedRow(
            Category.Storage,
            "Lokasi Penyimpanan File",
            "Internal Game ikut terhapus jika game dihapus. Internal HP / Laptop tetap aman meski game dihapus.",
            new[] { "Internal Game", "Internal HP / Laptop" },
            396f,
            idx =>
            {
                var targetLoc = idx == 1
                    ? EldaraStorageLocation.DeviceExternal
                    : EldaraStorageLocation.AppInternal;
                EldaraLocalStorage.TrySetLocation(targetLoc, out string msg);
                lastStorageFeedbackMsg = msg;
                RefreshStorageControls();
            });

        // Kartu informasi live lokasi folder aktif + jumlah dunia di kedua lokasi
        AddStorageInfoCard();

        storageCopyBtnText = AddActionButtonRow(
            Category.Storage,
            "Salin Cadangan Dunia ke Lokasi Lain",
            "Salin seluruh profil dunia & progres tersimpan dari lokasi aktif ke lokasi penyimpanan satunya.",
            "Salin ke HP / Laptop",
            220f,
            () =>
            {
                var src = EldaraLocalStorage.Location;
                var dst = src == EldaraStorageLocation.DeviceExternal
                    ? EldaraStorageLocation.AppInternal
                    : EldaraStorageLocation.DeviceExternal;
                EldaraLocalStorage.CopyWorldsBetween(src, dst, out _, out string msg);
                lastStorageFeedbackMsg = msg;
                RefreshStorageControls();
            },
            onlyWhenCategoryDirect: true);

        storageOpenFolderBtnText = AddActionButtonRow(
            Category.Storage,
            "Folder Penyimpanan Lokal Aktif",
            "Buka folder lokasi file JSON save dunia aktif di perangkat (Explorer / Finder di Laptop/PC).",
            "Buka Folder",
            176f,
            () =>
            {
                EldaraLocalStorage.OpenActiveFolderInExplorer(out string msg);
                lastStorageFeedbackMsg = msg;
                RefreshStorageControls();
            },
            onlyWhenCategoryDirect: true);

        // ═══════════════════════════════════════════════════════════════════
        //  6. ATUR ULANG KE DEFAULT (muncul di semua tab, mereset kategori aktif)
        // ═══════════════════════════════════════════════════════════════════
        AddResetRow();
    }

    void AddStorageInfoCard()
    {
        var cardSprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: false, withBorder: true, borderCol: ColCardBorder);
        var card = MakeImage("Row_StorageInfo", contentRt, new Color(0.16f, 0.175f, 0.22f, 1f), cardSprite, Image.Type.Sliced);
        card.gameObject.AddComponent<LayoutElement>().preferredHeight = 148f;

        var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 16, 16);
        vlg.spacing = 6f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        storageStatusTitleText = MakeTMP("StorageTitle", card.transform,
            "Aktif: Internal Game", 17.5f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, useShadow: false);
        storageStatusTitleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

        storageStatusDetailText = MakeTMP("StorageDetail", card.transform,
            "", 14f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft, useShadow: false);
        storageStatusDetailText.textWrappingMode = TextWrappingModes.Normal;
        storageStatusDetailText.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;

        categorizedItems.Add(new CategorizedItem
        {
            category = Category.Storage,
            go = card.gameObject,
            isHeader = false
        });
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PEMBANGUN BARIS PENGATURAN MEMBULAT (NON-KOTAK)
    // ─────────────────────────────────────────────────────────────────────────

    void AddSectionHeading(Category cat, string title)
    {
        var go = new GameObject("Heading_" + cat, typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(contentRt, false);
        go.GetComponent<LayoutElement>().preferredHeight = 32f;

        var txt = MakeTMP("Label", go.transform, title, 15f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.BottomLeft, useShadow: false);
        txt.characterSpacing = 3.5f;
        Stretch(txt.rectTransform);
        txt.rectTransform.offsetMin = new Vector2(8f, 4f);
        txt.rectTransform.offsetMax = new Vector2(-8f, 0f);

        categorizedItems.Add(new CategorizedItem { category = cat, go = go, isHeader = true });
    }

    void AddSectionHeadingWithSub(Category cat, string title, string subtitle, bool onlyWhenCategoryDirect)
    {
        var go = new GameObject("SubHeading_" + title, typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(contentRt, false);
        go.GetComponent<LayoutElement>().preferredHeight = 56f;

        var titleTxt = MakeTMP("Title", go.transform, title, 16f, ColAccentGold, FontStyles.Bold, TextAlignmentOptions.BottomLeft, useShadow: false);
        titleTxt.characterSpacing = 3.2f;
        titleTxt.rectTransform.anchorMin = new Vector2(0f, 0.44f);
        titleTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
        titleTxt.rectTransform.offsetMin = new Vector2(8f, 0f);
        titleTxt.rectTransform.offsetMax = new Vector2(-8f, 0f);

        var subTxt = MakeTMP("Subtitle", go.transform, subtitle, 14f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft, useShadow: false);
        subTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
        subTxt.rectTransform.anchorMax = new Vector2(1f, 0.44f);
        subTxt.rectTransform.offsetMin = new Vector2(8f, 0f);
        subTxt.rectTransform.offsetMax = new Vector2(-8f, 0f);

        categorizedItems.Add(new CategorizedItem
        {
            category = cat,
            go = go,
            isHeader = true,
            onlyWhenCategoryDirect = onlyWhenCategoryDirect
        });
    }

    void AddKeybindShortcutCard()
    {
        AddCategoryShortcutCard(
            Category.Controls,
            "Pemetaan Tombol Keyboard & Mouse",
            "Ubah pintasan pergerakan, aksi, slot hotbar 1–9, cuplikan layar, hingga akord salin koordinat.",
            "Atur Tombol  ›");
    }

    void AddCategoryShortcutCard(Category targetCategory, string title, string description, string buttonLabel)
    {
        var card = CreateRowCard(
            targetCategory,
            title,
            description,
            96f, 224f, trackCategory: false);

        var jumpBg = MakeImage("OpenCatBtn_" + targetCategory, card.transform, ColTabActive, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var jRt = jumpBg.rectTransform;
        jRt.anchorMin = jRt.anchorMax = new Vector2(1f, 0.5f);
        jRt.pivot = new Vector2(1f, 0.5f);
        jRt.anchoredPosition = new Vector2(-24f, 0f);
        jRt.sizeDelta = new Vector2(194f, 44f);

        var btn = jumpBg.gameObject.AddComponent<Button>();
        btn.targetGraphic = jumpBg;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.16f, 1.18f, 1.24f, 1f);
        cb.pressedColor = new Color(0.88f, 0.90f, 0.96f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(() => SelectCategory(targetCategory));

        var lbl = MakeTMP("Label", jumpBg.transform, buttonLabel, 16.5f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Stretch(lbl.rectTransform);

        categorizedItems.Add(new CategorizedItem
        {
            category = targetCategory,
            go = card,
            isHeader = false,
            onlyInAllTab = true
        });
    }

    void AddKeybindRow(Category cat, EldaraInputBindings.ActionMeta meta)
    {
        var cardSprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: false, withBorder: true, borderCol: ColCardBorder);
        var card = MakeImage("KeyRow_" + meta.action, contentRt, ColCardBg, cardSprite, Image.Type.Sliced);
        card.gameObject.AddComponent<LayoutElement>().preferredHeight = 68f;

        var label = MakeTMP("Label", card.transform, meta.label, 18.5f, ColTextPrimary, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, useShadow: false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(24f, 0f);
        label.rectTransform.offsetMax = new Vector2(-300f, 0f);

        var pillSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var pillBg = MakeImage("BindPill", card.transform, ColPillTray, pillSprite, Image.Type.Sliced);
        var pRt = pillBg.rectTransform;
        pRt.anchorMin = pRt.anchorMax = new Vector2(1f, 0.5f);
        pRt.pivot = new Vector2(1f, 0.5f);
        pRt.anchoredPosition = new Vector2(-24f, 0f);
        pRt.sizeDelta = new Vector2(256f, 42f);

        var pillLbl = MakeTMP("KeyText", pillBg.transform, "", 16.5f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Stretch(pillLbl.rectTransform);

        var rowCtrl = new KeybindRowCtrl
        {
            action = meta.action,
            pillBg = pillBg,
            pillLabel = pillLbl
        };
        keybindRows.Add(rowCtrl);

        var btn = pillBg.gameObject.AddComponent<Button>();
        btn.targetGraphic = pillBg;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.18f, 1.20f, 1.26f, 1f);
        cb.pressedColor = new Color(0.88f, 0.90f, 0.95f, 1f);
        cb.fadeDuration = 0.06f;
        btn.colors = cb;
        btn.onClick.AddListener(() => StartListening(rowCtrl));

        categorizedItems.Add(new CategorizedItem
        {
            category = cat,
            go = card.gameObject,
            isHeader = false,
            onlyWhenCategoryDirect = true
        });
    }

    void StartListening(KeybindRowCtrl row)
    {
        if (listeningRow == row)
        {
            CancelListening();
            RefreshKeybindLabels();
            return;
        }
        CancelListening();
        listeningRow = row;
        listeningStartFrame = Time.frameCount;
        IsRebindingKey = true;
        RefreshKeybindLabels();
    }

    void CancelListening()
    {
        listeningRow = null;
        listeningStartFrame = -1;
        IsRebindingKey = false;
    }

    void RefreshKeybindLabels()
    {
        for (int i = 0; i < keybindRows.Count; i++)
        {
            var row = keybindRows[i];
            if (row.pillBg == null || row.pillLabel == null) continue;

            if (listeningRow == row)
            {
                row.pillBg.color = new Color(0.86f, 0.58f, 0.14f, 1f);
                row.pillLabel.text = "Tekan tombol...";
                row.pillLabel.color = new Color(0.10f, 0.10f, 0.12f, 1f);
            }
            else
            {
                var binding = EldaraInputBindings.GetBinding(row.action);
                row.pillBg.color = binding.IsNone ? new Color(0.16f, 0.17f, 0.21f, 0.95f) : ColPillTray;
                row.pillLabel.text = EldaraInputBindings.FormatDisplayName(binding);
                row.pillLabel.color = binding.IsNone ? ColTextSecondary : ColTextPrimary;
            }
        }
    }

    void CycleSidebarTab(int delta)
    {
        if (sidebarTabs.Count == 0) return;
        int curIdx = 0;
        for (int i = 0; i < sidebarTabs.Count; i++)
        {
            if (sidebarTabs[i].category == activeCategory) { curIdx = i; break; }
        }
        int nextIdx = (curIdx + delta + sidebarTabs.Count) % sidebarTabs.Count;
        SelectCategory(sidebarTabs[nextIdx].category);
    }

    GameObject CreateRowCard(
        Category cat, string title, string description, float height, float rightReservedWidth,
        bool trackCategory = true, bool onlyWhenCategoryDirect = false)
    {
        var cardSprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: false, withBorder: true, borderCol: ColCardBorder);
        var card = MakeImage("Row_" + title, contentRt, ColCardBg, cardSprite, Image.Type.Sliced);
        card.gameObject.AddComponent<LayoutElement>().preferredHeight = height;

        var textCol = new GameObject("TextColumn", typeof(RectTransform));
        textCol.transform.SetParent(card.transform, false);
        var tcRt = textCol.GetComponent<RectTransform>();
        tcRt.anchorMin = Vector2.zero;
        tcRt.anchorMax = Vector2.one;
        tcRt.offsetMin = new Vector2(24f, 14f);
        tcRt.offsetMax = new Vector2(-rightReservedWidth - 28f, -14f);

        var titleTxt = MakeTMP("Title", textCol.transform, title, 20f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.TopLeft, useShadow: false);
        titleTxt.rectTransform.anchorMin = new Vector2(0f, 0.56f);
        titleTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
        titleTxt.rectTransform.offsetMin = Vector2.zero;
        titleTxt.rectTransform.offsetMax = Vector2.zero;

        var descTxt = MakeTMP("Desc", textCol.transform, description, 14.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.TopLeft, useShadow: false);
        descTxt.textWrappingMode = TextWrappingModes.Normal;
        descTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
        descTxt.rectTransform.anchorMax = new Vector2(1f, 0.54f);
        descTxt.rectTransform.offsetMin = Vector2.zero;
        descTxt.rectTransform.offsetMax = Vector2.zero;

        if (trackCategory)
        {
            categorizedItems.Add(new CategorizedItem
            {
                category = cat,
                go = card.gameObject,
                isHeader = false,
                onlyWhenCategoryDirect = onlyWhenCategoryDirect
            });
        }
        return card.gameObject;
    }

    TextMeshProUGUI AddActionButtonRow(
        Category cat, string title, string description, string buttonLabel, float btnWidth, Action onClick,
        bool onlyWhenCategoryDirect = false)
    {
        var card = CreateRowCard(cat, title, description, 98f, btnWidth + 16f, trackCategory: true, onlyWhenCategoryDirect: onlyWhenCategoryDirect);

        var btnBg = MakeImage("ActionBtn", card.transform, ColResetBtnBg, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var bRt = btnBg.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 0.5f);
        bRt.pivot = new Vector2(1f, 0.5f);
        bRt.anchoredPosition = new Vector2(-24f, 0f);
        bRt.sizeDelta = new Vector2(btnWidth, 44f);

        var btn = btnBg.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnBg;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.94f, 0.96f, 1.00f, 1f);
        cb.pressedColor = new Color(0.80f, 0.83f, 0.88f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var lbl = MakeTMP("Label", btnBg.transform, buttonLabel, 15.5f, ColHeaderInk, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Stretch(lbl.rectTransform);
        return lbl;
    }

    PillToggleCtrl AddToggleRow(
        Category cat, string title, string description, Action<bool> onChanged,
        bool onlyWhenCategoryDirect = false)
    {
        var card = CreateRowCard(cat, title, description, 98f, 110f, trackCategory: true, onlyWhenCategoryDirect: onlyWhenCategoryDirect);

        var trackSprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        var trackImg = MakeImage("PillToggle", card.transform, ColTrackOff, trackSprite, Image.Type.Sliced);
        var tRt = trackImg.rectTransform;
        tRt.anchorMin = tRt.anchorMax = new Vector2(1f, 0.5f);
        tRt.pivot = new Vector2(1f, 0.5f);
        tRt.anchoredPosition = new Vector2(-24f, 0f);
        tRt.sizeDelta = new Vector2(82f, 42f);

        // Simbol halus I / O di dalam lintasan kapsul (inspirasi referensi, versi membulat elegan)
        var onGlyph = MakeTMP("OnGlyph", trackImg.transform, "I", 16f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Center(onGlyph.rectTransform, new Vector2(26f, 26f), new Vector2(-20f, 0f));

        var offGlyph = MakeTMP("OffGlyph", trackImg.transform, "O", 14.5f, ColTextSecondary, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Center(offGlyph.rectTransform, new Vector2(26f, 26f), new Vector2(20f, 0f));

        // Kenop bundar putih mulus (anti-aliased SDF circle)
        var knob = MakeImage("Knob", trackImg.transform, Color.white, EldaraItemIconFactory.GetCircleSprite());
        Center(knob.rectTransform, new Vector2(34f, 34f), new Vector2(-20f, 0f));
        knob.raycastTarget = false;
        var kSh = knob.gameObject.AddComponent<Shadow>();
        kSh.effectColor = new Color(0f, 0f, 0f, 0.35f);
        kSh.effectDistance = new Vector2(0f, -2f);

        var ctrl = new PillToggleCtrl
        {
            trackImg = trackImg,
            knobRt = knob.rectTransform,
            onGlyph = onGlyph,
            offGlyph = offGlyph,
            onChanged = onChanged
        };

        var btn = trackImg.gameObject.AddComponent<Button>();
        btn.targetGraphic = trackImg;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        cb.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        cb.fadeDuration = 0.06f;
        btn.colors = cb;
        btn.onClick.AddListener(() =>
        {
            ctrl.isOn = !ctrl.isOn;
            ctrl.onChanged?.Invoke(ctrl.isOn);
        });

        pillToggles.Add(ctrl);
        return ctrl;
    }

    void AddSliderRow(
        Category cat, string title, string description,
        float min, float max, bool wholeNumbers,
        out Slider sliderOut, out TextMeshProUGUI valueBadgeOut,
        Action<float> onValueChanged,
        bool onlyWhenCategoryDirect = false)
    {
        var card = CreateRowCard(cat, title, description, 104f, 430f, trackCategory: true, onlyWhenCategoryDirect: onlyWhenCategoryDirect);

        // Lencana nilai kapsul di paling kanan
        var badge = MakeImage("ValueBadge", card.transform, ColPillTray, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        badge.pixelsPerUnitMultiplier = 1.15f;
        var bRt = badge.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 0.5f);
        bRt.pivot = new Vector2(1f, 0.5f);
        bRt.anchoredPosition = new Vector2(-24f, 0f);
        bRt.sizeDelta = new Vector2(154f, 38f);
        badge.raycastTarget = false;

        valueBadgeOut = MakeTMP("ValueText", badge.transform, "100%", 15.5f, ColTextPrimary, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Stretch(valueBadgeOut.rectTransform);

        // Slider kapsul mulus di sebelah kiri lencana nilai
        var sGo = new GameObject("SmoothSlider", typeof(RectTransform), typeof(Slider));
        sGo.transform.SetParent(card.transform, false);
        var sRt = sGo.GetComponent<RectTransform>();
        sRt.anchorMin = sRt.anchorMax = new Vector2(1f, 0.5f);
        sRt.pivot = new Vector2(1f, 0.5f);
        sRt.anchoredPosition = new Vector2(-194f, 0f);
        sRt.sizeDelta = new Vector2(238f, 34f);

        var trackBg = MakeImage("TrackBg", sGo.transform, ColPillTray, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        trackBg.pixelsPerUnitMultiplier = 3.2f;
        var tbRt = trackBg.rectTransform;
        tbRt.anchorMin = new Vector2(0f, 0.5f);
        tbRt.anchorMax = new Vector2(1f, 0.5f);
        tbRt.sizeDelta = new Vector2(0f, 12f);

        var fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(sGo.transform, false);
        var faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.5f);
        faRt.anchorMax = new Vector2(1f, 0.5f);
        faRt.sizeDelta = new Vector2(-12f, 12f);

        var fill = MakeImage("Fill", fillArea.transform, ColAccentGreen, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        fill.pixelsPerUnitMultiplier = 3.2f;
        Stretch(fill.rectTransform);

        var handleArea = new GameObject("HandleArea", typeof(RectTransform));
        handleArea.transform.SetParent(sGo.transform, false);
        var haRt = handleArea.GetComponent<RectTransform>();
        haRt.anchorMin = new Vector2(0f, 0.5f);
        haRt.anchorMax = new Vector2(1f, 0.5f);
        haRt.sizeDelta = new Vector2(-24f, 26f);

        var handle = MakeImage("Handle", handleArea.transform, Color.white, EldaraItemIconFactory.GetCircleSprite());
        handle.rectTransform.sizeDelta = new Vector2(26f, 0f);
        var hSh = handle.gameObject.AddComponent<Shadow>();
        hSh.effectColor = new Color(0f, 0f, 0f, 0.42f);
        hSh.effectDistance = new Vector2(0f, -2f);

        sliderOut = sGo.GetComponent<Slider>();
        var nav = sliderOut.navigation; nav.mode = Navigation.Mode.None; sliderOut.navigation = nav;
        sliderOut.fillRect = fill.rectTransform;
        sliderOut.handleRect = handle.rectTransform;
        sliderOut.targetGraphic = handle;
        sliderOut.direction = Slider.Direction.LeftToRight;
        sliderOut.minValue = min;
        sliderOut.maxValue = max;
        sliderOut.wholeNumbers = wholeNumbers;
        sliderOut.onValueChanged.AddListener(v => onValueChanged?.Invoke(v));
    }

    SegmentedSelectorCtrl AddSegmentedRow(
        Category cat, string title, string description,
        string[] options, float trayWidth, Action<int> onSelected,
        bool onlyWhenCategoryDirect = false)
    {
        var card = CreateRowCard(cat, title, description, 104f, trayWidth + 14f, trackCategory: true, onlyWhenCategoryDirect: onlyWhenCategoryDirect);

        var tray = MakeImage("SegmentedTray", card.transform, ColPillTray, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var tRt = tray.rectTransform;
        tRt.anchorMin = tRt.anchorMax = new Vector2(1f, 0.5f);
        tRt.pivot = new Vector2(1f, 0.5f);
        tRt.anchoredPosition = new Vector2(-24f, 0f);
        tRt.sizeDelta = new Vector2(trayWidth, 44f);

        var hlg = tray.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(4, 4, 4, 4);
        hlg.spacing = 4f;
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
            var pImg = MakeImage("Opt_" + options[i], tray.transform, Color.clear, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
            var btn = pImg.gameObject.AddComponent<Button>();
            btn.targetGraphic = pImg;
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.16f, 1f);
            cb.pressedColor = new Color(0.90f, 0.90f, 0.94f, 1f);
            cb.fadeDuration = 0.06f;
            btn.colors = cb;

            var lbl = MakeTMP("Label", pImg.transform, options[i], options.Length >= 4 ? 15f : 15.5f, ColTextSecondary, FontStyles.Normal, TextAlignmentOptions.Center, useShadow: false);
            Stretch(lbl.rectTransform);

            ctrl.pillBgs[i] = pImg;
            ctrl.pillLabels[i] = lbl;

            btn.onClick.AddListener(() =>
            {
                ctrl.SetSelectedWithoutNotify(idx);
                ctrl.onSelected?.Invoke(idx);
            });
        }

        return ctrl;
    }

    void AddResetRow()
    {
        var card = CreateRowCard(
            Category.All,
            "Atur ulang pengaturan ke default",
            "Kembalikan seluruh opsi pada kategori ini ke nilai bawaan awal Desa Eldara.",
            98f, 200f, trackCategory: false);

        var resetBg = MakeImage("ResetBtn", card.transform, ColResetBtnBg, EldaraItemIconFactory.GetFlatCapsuleSprite(), Image.Type.Sliced);
        var rRt = resetBg.rectTransform;
        rRt.anchorMin = rRt.anchorMax = new Vector2(1f, 0.5f);
        rRt.pivot = new Vector2(1f, 0.5f);
        rRt.anchoredPosition = new Vector2(-24f, 0f);
        rRt.sizeDelta = new Vector2(168f, 44f);

        var btn = resetBg.gameObject.AddComponent<Button>();
        btn.targetGraphic = resetBg;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.94f, 0.96f, 1.00f, 1f);
        cb.pressedColor = new Color(0.80f, 0.83f, 0.88f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(ResetActiveCategoryToDefaults);

        var lbl = MakeTMP("Label", resetBg.transform, "Atur Ulang", 17f, ColHeaderInk, FontStyles.Bold, TextAlignmentOptions.Center, useShadow: false);
        Stretch(lbl.rectTransform);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  NAVIGASI KATEGORI & AKSI RESET / TUTUP
    // ─────────────────────────────────────────────────────────────────────────

    void SelectCategory(Category cat)
    {
        CancelListening();
        activeCategory = cat;

        for (int i = 0; i < sidebarTabs.Count; i++)
        {
            var tab = sidebarTabs[i];
            bool active = tab.category == cat;
            tab.bg.color = active ? ColTabActive : ColTabIdle;
            tab.accentBar.enabled = active;
            tab.label.color = active ? Color.white : ColTextSecondary;
            tab.label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
            if (active && activeBadgeText != null)
                activeBadgeText.text = tab.title;
        }

        for (int i = 0; i < categorizedItems.Count; i++)
        {
            var item = categorizedItems[i];
            bool visible;
            if (item.onlyInAllTab)
                visible = cat == Category.All;
            else if (item.onlyWhenCategoryDirect)
                visible = cat == item.category;
            else
                visible = cat == Category.All || item.category == cat;

            if (item.go != null) item.go.SetActive(visible);
        }

        RefreshKeybindLabels();
        if (contentRt != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    void ResetActiveCategoryToDefaults()
    {
        CancelListening();

        if (activeCategory == Category.All || activeCategory == Category.Controls)
        {
            PlayerPrefs.SetFloat("eldara_cam_sensitivity", 0.12f);
            if (CameraRig.Instance != null) CameraRig.Instance.Sensitivity = 0.12f;

            EldaraInputBindings.ResetAllToDefaults();
        }

        if (activeCategory == Category.All || activeCategory == Category.Video)
        {
            PlayerPrefs.SetInt("eldara_cam_mode", 1);
            if (CameraRig.Instance != null) CameraRig.Instance.SetMode(CameraMode.ThirdBack);

            GraphicsQualityManager.ApplyTier(GraphicsQualityManager.DefaultTier, savePrefs: true);

            PlayerPrefs.SetInt("eldara_chunk_distance", 4);
            if (ChunkRenderDistance.Instance != null) ChunkRenderDistance.Instance.SetRenderDistance(4);

            NatureShaderSettings.SetMotionEnabled(true);
            EldaraVideoSettings.ResetAllToDefaults();
        }

        if (activeCategory == Category.All || activeCategory == Category.Hud)
        {
            CoordinatesHUD.SetEnabled(false);
            CoordinatesHUD.SetDaysPlayedEnabled(false);
        }

        if (activeCategory == Category.All || activeCategory == Category.Audio)
        {
            AudioListener.volume = 1f;
            PlayerPrefs.SetFloat("eldara_volume", 1f);
        }

        if (activeCategory == Category.Storage && EldaraLocalStorage.CanChangeLocationNow)
        {
            EldaraLocalStorage.TrySetLocation(EldaraStorageLocation.AppInternal, out string msg);
            lastStorageFeedbackMsg = msg;
        }

        PlayerPrefs.Save();
        RefreshFromPrefs(instantToggles: false);
    }

    void ClosePanel()
    {
        CancelListening();
        PlayerPrefs.Save();
        onCloseCallback?.Invoke();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UTILITAS FORMAT & PRIMITIF UI
    // ─────────────────────────────────────────────────────────────────────────

    static bool GetCurrentFullscreenState()
    {
        bool fs = PlayerPrefs.GetInt("eldara_fullscreen", Screen.fullScreen ? 1 : 0) == 1;
#if UNITY_EDITOR
        try
        {
            var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gvType != null)
            {
                var gv = UnityEditor.EditorWindow.GetWindow(gvType);
                if (gv != null) fs = gv.maximized;
            }
        }
        catch { }
#endif
        return fs;
    }

    static int NormalizeChunkStep(int c)
    {
        int clamped = Mathf.Clamp(c, 2, 10);
        if (clamped % 2 != 0) clamped = Mathf.Min(10, clamped + 1);
        return clamped;
    }

    static string FormatChunkShort(int chunks)
    {
        int meter = chunks * 25;
        return $"{chunks} Chunk ({meter}m)";
    }

    static Image MakeImage(string name, Transform parent, Color color, Sprite sprite, Image.Type imgType = Image.Type.Simple)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = imgType;
        }
        return img;
    }

    static TextMeshProUGUI MakeTMP(
        string name, Transform parent, string text, float fontSize, Color color,
        FontStyles style, TextAlignmentOptions align, bool useShadow = true)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(tmp, useShadow: useShadow, useOutline: false);
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Center(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }
}
