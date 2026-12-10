using System;
using System.Collections.Generic;
using Eldara;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Sistem Peta Dunia &amp; Minimap Interaktif HD untuk Legenda Desa Eldara:
/// - Canvas terpisah: Minimap (sortingOrder 56, setara HUD) &amp; Peta Layar Penuh (sortingOrder 148, modal penuh).
/// - Peta penuh mengisi viewport edge-to-edge tanpa margin hitam kosong, dengan clamping pan pintar.
/// - Label lokasi berbingkai pil kaca gelap agar terbaca tajam di atas semua warna bioma.
/// - Daftar Lokasi Penting padat &amp; rapi (46px per baris), filter dengan indikator lampu status prosedural (tanpa simbol kotak).
/// </summary>
public class EldaraWorldMapUI : MonoBehaviour
{
    public static EldaraWorldMapUI Instance { get; private set; }
    public static bool IsFullMapOpen => Instance != null && Instance.isFullMapOpen;
    public static bool IsMinimapVisible => Instance != null && Instance.showMinimap && Instance.minimapCardGo != null && Instance.minimapCardGo.activeInHierarchy;

    private static int escapeConsumedFrame = -1;
    public static bool ConsumedEscapeThisFrame => Time.frameCount == escapeConsumedFrame;

    // PlayerPrefs Keys
    private const string PrefShowMinimap   = "eldara_map_show_minimap";
    private const string PrefRotateMinimap = "eldara_map_rotate_minimap";
    private const string PrefShowLandmarks = "eldara_map_show_landmarks";
    private const string PrefShowPortals   = "eldara_map_show_portals";
    private const string PrefShowNpcs      = "eldara_map_show_npcs";

    private enum MarkerCategory { Landmark, Portal, Npc }

    private struct MapPoi
    {
        public string id;
        public string label;
        public string subtitle;
        public Vector2 worldXZ;
        public MarkerCategory category;
        public Color color;
        public bool isPrimaryLandmark;
        public Transform dynamicTarget;
    }

    private struct MarkerWidget
    {
        public GameObject root;
        public RectTransform rt;
        public Image icon;
        public GameObject labelPill;
        public TextMeshProUGUI label;
        public Button button;
        public int poiIndex;
    }

    private struct FilterChipRef
    {
        public Image bg;
        public Image dot;
        public TextMeshProUGUI text;
    }

    // Status & Pengaturan
    private bool isFullMapOpen;
    private bool showMinimap = true;
    private bool rotateMinimap = false;
    private bool showLandmarks = true;
    private bool showPortals = true;
    private bool showNpcs = true;

    // Peta & Bounds Dunia Aktif
    private string activeSceneName = "";
    private bool isSampleWorld = true;
    private float worldMinX = -900f, worldMaxX = 900f;
    private float worldMinZ = -900f, worldMaxZ = 900f;
    private Texture2D activeMapTexture;
    private Coroutine hdMapGenCoroutine;

    // Kamera / Zoom Peta Besar & Minimap
    private float fullMapZoom = 1.12f;
    private Vector2 fullMapCenterXZ = Vector2.zero;
    private float minimapViewHalfMeters = 230f;

    // Waypoint & Seleksi
    private bool hasWaypoint;
    private Vector2 waypointXZ;
    private string waypointName = "Penanda Tujuan";

    private bool hasSelectedPoi;
    private string selectedLabel = "Desa Eldara";
    private string selectedSub = "Alun-Alun Utama";
    private Vector2 selectedXZ = new Vector2(0f, -6f);

    // Data POI & Pemain
    private readonly List<MapPoi> pois = new List<MapPoi>();
    private Transform playerTransform;
    private float nextDynamicScanTime;

    // Canvas Terpisah: Minimap (HUD) & Full Map (Modal)
    private GameObject minimapCanvasGo;
    private GameObject fullMapCanvasGo;

    // Minimap UI
    private GameObject minimapCardGo;
    private CanvasGroup minimapGroup;
    private RectTransform minimapViewportRt;
    private RectTransform minimapWorldPivotRt;
    private RectTransform minimapMapImgRt;
    private RawImage minimapRawImg;
    private RectTransform minimapPlayerArrowRt;
    private RectTransform minimapVisionConeRt;
    private RectTransform minimapWaypointRt;
    private readonly RectTransform[] compassLabelRts = new RectTransform[4];
    private TextMeshProUGUI minimapFooterLeft;
    private TextMeshProUGUI minimapFooterRight;
    private readonly List<MarkerWidget> minimapMarkers = new List<MarkerWidget>();

    // Full Map UI
    private GameObject fullMapDimmerGo;
    private GameObject fullMapWindowGo;
    private RectTransform fullMapWindowRt;
    private RectTransform fullViewportRt;
    private RectTransform fullMapContentRt;
    private RawImage fullMapRawImg;
    private RectTransform fullPlayerArrowRt;
    private RectTransform fullVisionConeRt;
    private RectTransform fullWaypointRt;
    private TextMeshProUGUI fullWaypointDistText;
    private TextMeshProUGUI fullHoverCoordText;
    private TextMeshProUGUI fullZoomLabel;
    private TextMeshProUGUI fullHeaderSubtitle;
    private TextMeshProUGUI fullPlayerInfoText;
    private TextMeshProUGUI selectedTitleText;
    private TextMeshProUGUI selectedDetailText;
    private Button waypointToggleBtn;
    private TextMeshProUGUI waypointToggleBtnText;
    private Button teleportBtn;
    private TextMeshProUGUI teleportBtnText;
    private Image teleportBtnBg;
    private Transform poiListContent;
    private readonly List<MarkerWidget> fullMapMarkers = new List<MarkerWidget>();

    // Chip Filter dengan Lampu Status (tanpa Unicode yang hilang!)
    private FilterChipRef chipLandmark, chipPortal, chipNpc, chipMinimap, chipRotate;

    // Drag state di Peta Besar
    private bool isDraggingMap;
    private Vector2 lastDragPointerLocal;

    // Konstanta Tata Letak
    private const float FullWindowW = 1600f;
    private const float FullWindowH = 890f;
    private const float BaseFullMapSize = 1106f; // Mengisi penuh lebar viewport pada 1.0x zoom!
    private const float MinFullZoom = 0.70f;
    private const float MaxFullZoom = 5.50f;
    private const float MinimapViewportSize = 192f;

    private static readonly Color GoldCol       = new Color(0.96f, 0.81f, 0.43f, 1f);
    private static readonly Color DarkPanelCol  = new Color(0.048f, 0.068f, 0.115f, 0.97f);
    private static readonly Color SubCardCol    = new Color(0.078f, 0.108f, 0.176f, 0.94f);
    private static readonly Color ToggleOnBg    = new Color(0.11f, 0.34f, 0.24f, 0.96f);
    private static readonly Color ToggleOffBg   = new Color(0.12f, 0.15f, 0.22f, 0.92f);
    private static readonly Color DotOnCol      = new Color(0.32f, 0.95f, 0.56f, 1f);
    private static readonly Color DotOffCol     = new Color(0.45f, 0.52f, 0.64f, 0.85f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        EnsureExists();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (Instance != null)
            {
                Instance.SetFullMapOpen(false);
                Instance.SetCanvasesActive(false);
            }
            return;
        }

        var ui = EnsureExists();
        if (ui != null)
        {
            ui.OnGameplaySceneLoaded(scene.name);
        }
    }

    public static EldaraWorldMapUI EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraWorldMapUI>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        var go = new GameObject("[EldaraWorldMapUI]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraWorldMapUI>();
        return Instance;
    }

    public static void ToggleFullMapStatic()
    {
        var ui = EnsureExists();
        if (ui != null) ui.ToggleFullMap();
    }

    public static void CloseFullMapStatic()
    {
        if (Instance != null && Instance.isFullMapOpen)
            Instance.SetFullMapOpen(false);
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

        LoadPrefs();
        EnsureEventSystem();
        BuildUI();
        OnGameplaySceneLoaded(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void SetCanvasesActive(bool active)
    {
        if (minimapCanvasGo != null && minimapCanvasGo.activeSelf != active)
            minimapCanvasGo.SetActive(active);
        if (fullMapCanvasGo != null && fullMapCanvasGo.activeSelf != active)
            fullMapCanvasGo.SetActive(active);
    }

    private void LoadPrefs()
    {
        showMinimap   = PlayerPrefs.GetInt(PrefShowMinimap, 1) == 1;
        rotateMinimap = PlayerPrefs.GetInt(PrefRotateMinimap, 0) == 1;
        showLandmarks = PlayerPrefs.GetInt(PrefShowLandmarks, 1) == 1;
        showPortals   = PlayerPrefs.GetInt(PrefShowPortals, 1) == 1;
        showNpcs      = PlayerPrefs.GetInt(PrefShowNpcs, 1) == 1;
    }

    private void SavePrefs()
    {
        PlayerPrefs.SetInt(PrefShowMinimap,   showMinimap ? 1 : 0);
        PlayerPrefs.SetInt(PrefRotateMinimap, rotateMinimap ? 1 : 0);
        PlayerPrefs.SetInt(PrefShowLandmarks, showLandmarks ? 1 : 0);
        PlayerPrefs.SetInt(PrefShowPortals,   showPortals ? 1 : 0);
        PlayerPrefs.SetInt(PrefShowNpcs,      showNpcs ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void OnGameplaySceneLoaded(string sceneName)
    {
        activeSceneName = sceneName;
        isSampleWorld = string.Equals(sceneName, "SampleScene", StringComparison.OrdinalIgnoreCase);
        playerTransform = null;
        hasWaypoint = false;
        isDraggingMap = false;

        SetCanvasesActive(true);
        SetFullMapOpen(false);

        if (isSampleWorld)
        {
            float half = SmoothMinecraftWorldGenerator.WorldHalfSize;
            worldMinX = -half; worldMaxX = half;
            worldMinZ = -half; worldMaxZ = half;
            fullMapCenterXZ = Vector2.zero;
            fullMapZoom = 1.12f;
            minimapViewHalfMeters = 230f;

            activeMapTexture = EldaraWorldMapGenerator.GetOrCreateSamplePreviewTexture();
            ApplyMapTextureToImages(activeMapTexture);

            if (!EldaraWorldMapGenerator.IsSampleMapFullReady)
            {
                if (hdMapGenCoroutine != null) StopCoroutine(hdMapGenCoroutine);
                hdMapGenCoroutine = StartCoroutine(EldaraWorldMapGenerator.GenerateFullSampleMapRoutine(tex =>
                {
                    if (this != null && isSampleWorld && tex != null)
                    {
                        activeMapTexture = tex;
                        ApplyMapTextureToImages(tex);
                    }
                }));
            }
        }
        else
        {
            worldMinX = -320f; worldMaxX = 320f;
            worldMinZ = -320f; worldMaxZ = 320f;
            fullMapCenterXZ = Vector2.zero;
            fullMapZoom = 1.05f;
            minimapViewHalfMeters = 140f;

            activeMapTexture = EldaraWorldMapGenerator.CreateSecondarySceneMapTexture(sceneName);
            ApplyMapTextureToImages(activeMapTexture);
        }

        RebuildPoiDatabase();
        RefreshFilterButtonsUI();
        UpdateHeaderSceneInfo();
    }

    private void ApplyMapTextureToImages(Texture2D tex)
    {
        if (minimapRawImg != null) minimapRawImg.texture = tex;
        if (fullMapRawImg != null) fullMapRawImg.texture = tex;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  UPDATE LOOP
    // ═══════════════════════════════════════════════════════════════════════
    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (isFullMapOpen) SetFullMapOpen(false);
            SetCanvasesActive(false);
            return;
        }

        SetCanvasesActive(true);
        ResolvePlayerTransform();

        if (Time.unscaledTime >= nextDynamicScanTime)
        {
            nextDynamicScanTime = Time.unscaledTime + 3.5f;
            SyncDynamicPoisIfNeeded();
        }

        HandleKeyboardShortcuts();
        UpdateMinimapLive();

        if (isFullMapOpen)
        {
            FitFullMapWindowToCanvas();
            UpdateFullMapLive();
        }
    }

    private void ResolvePlayerTransform()
    {
        if (playerTransform != null) return;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) { playerTransform = pc.transform; return; }
        var pObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (pObj != null) { playerTransform = pObj.transform; return; }
        if (Camera.main != null) playerTransform = Camera.main.transform;
    }

    private void HandleKeyboardShortcuts()
    {
        if (EldaraSettingsPanelUI.IsRebindingKey) return;

        bool blockedByPauseOrDialog =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            EldaraCommandConsoleUI.IsAnyOpen;

        if (blockedByPauseOrDialog)
        {
            if (isFullMapOpen) SetFullMapOpen(false);
            return;
        }

        var kb = Keyboard.current;
        if (kb == null) return;

        if (isFullMapOpen)
        {
            if (kb.escapeKey.wasPressedThisFrame ||
                EldaraInputBindings.WasPressedThisFrame(ControlAction.MenuCancel) ||
                EldaraInputBindings.WasPressedThisFrame(ControlAction.WorldMap))
            {
                if (kb.escapeKey.wasPressedThisFrame) escapeConsumedFrame = Time.frameCount;
                SetFullMapOpen(false);
                return;
            }

            if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame)
                AdjustFullMapZoom(1.22f);
            else if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame)
                AdjustFullMapZoom(1f / 1.22f);

            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            return;
        }

        bool modifierHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
        if (!modifierHeld && EldaraInputBindings.WasPressedThisFrame(ControlAction.WorldMap))
        {
            SetFullMapOpen(true);
        }
    }

    public void ToggleFullMap() => SetFullMapOpen(!isFullMapOpen);
    public void CloseFullMap()  => SetFullMapOpen(false);

    public void SetFullMapOpen(bool open)
    {
        if (open && (SceneManager.GetActiveScene().name == "MainMenu" ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive)))
        {
            open = false;
        }

        isFullMapOpen = open;
        isDraggingMap = false;

        if (open)
        {
            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
                InventoryUI.Instance.Close();
            if (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen)
                EldaraCraftingUI.Instance.Close();
            if (EldaraCommandConsoleUI.Instance != null && EldaraCommandConsoleUI.IsAnyOpen)
                EldaraCommandConsoleUI.Instance.Close();

            if (fullMapZoom < 1.0f) fullMapZoom = 1.12f;
            CenterFullMapOnPlayer();
            RefreshTeleportButtonState();
            RefreshSelectedInfoCard();
            RebuildPoiDirectoryList();
        }

        if (fullMapDimmerGo != null) fullMapDimmerGo.SetActive(open);
        if (fullMapWindowGo != null)
        {
            fullMapWindowGo.SetActive(open);
            if (open) FitFullMapWindowToCanvas();
        }

        var player = FindFirstObjectByType<PlayerController>();
        bool otherUiOpen =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            EldaraCommandConsoleUI.IsAnyOpen;

        if (open)
        {
            if (player != null) player.inputLocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (!otherUiOpen)
        {
            if (player != null) player.inputLocked = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  DATA LOKASI (LANDMARK, PORTAL, NPC)
    // ═══════════════════════════════════════════════════════════════════════
    private void RebuildPoiDatabase()
    {
        pois.Clear();

        if (isSampleWorld)
        {
            AddPoi("desa",       "Desa Eldara",             "Alun-Alun Utama & Rumah Penduduk",  new Vector2(   0f,   -6f), MarkerCategory.Landmark, new Color(0.98f, 0.84f, 0.36f, 1f), isPrimary: true);
            AddPoi("jungle",     "Hutan Rimba & Bambu",     "Bioma Jungle, Bambu HD, Kakao & Semangka", new Vector2( 350f,  282f), MarkerCategory.Landmark, new Color(0.36f, 0.94f, 0.46f, 1f), isPrimary: true);
            AddPoi("cherry",     "Hutan Sakura",            "Bioma Cherry Grove & Teras Sakura", new Vector2(-350f,  440f), MarkerCategory.Landmark, new Color(1.00f, 0.64f, 0.84f, 1f), isPrimary: true);
            AddPoi("desert",     "Gurun Pasir",             "Bioma Desert & Gumuk Barchan",      new Vector2( 360f, -260f), MarkerCategory.Landmark, new Color(0.98f, 0.80f, 0.36f, 1f), isPrimary: true);
            AddPoi("ocean",      "Pantai & Samudra",        "Bioma Ocean, Terumbu & Pulau",      new Vector2(-214f,   18f), MarkerCategory.Landmark, new Color(0.30f, 0.78f, 1.00f, 1f), isPrimary: true);
            AddPoi("palegarden", "Taman Pucat",             "Bioma Pale Garden (Selatan)",       new Vector2(-240f, -320f), MarkerCategory.Landmark, new Color(0.78f, 0.84f, 0.90f, 1f), isPrimary: true);
            AddPoi("goblin",     "Benteng & Rawa Goblin",   "Markas Raja Goblin & Rawa Racun",   new Vector2(-360f, -660f), MarkerCategory.Landmark, new Color(0.32f, 0.98f, 0.52f, 1f), isPrimary: true);
            AddPoi("danau",      "Danau Desa Eldara",       "Dermaga & Spot Memancing",          new Vector2( -62f,    0f), MarkerCategory.Landmark, new Color(0.36f, 0.86f, 0.96f, 1f), isPrimary: false);
            AddPoi("lagoon_j",   "Laguna Rimba",            "Perairan Dalam Hutan Rimba",        new Vector2( 460f,  460f), MarkerCategory.Landmark, new Color(0.30f, 0.84f, 0.74f, 1f), isPrimary: false);
            AddPoi("oasis_in",   "Oasis Gurun Utama",       "Danau Oasis & Pohon Kurma",         new Vector2( 220f, -210f), MarkerCategory.Landmark, new Color(0.34f, 0.90f, 0.82f, 1f), isPrimary: false);
            AddPoi("oasis_west", "Oasis Gurun Barat",       "Danau Oasis & Kawanan Unta",        new Vector2( 130f, -370f), MarkerCategory.Landmark, new Color(0.34f, 0.90f, 0.82f, 1f), isPrimary: false);
            AddPoi("oasis_east", "Oasis Gurun Timur",       "Danau Oasis Gumuk Pasir",           new Vector2( 630f, -215f), MarkerCategory.Landmark, new Color(0.34f, 0.90f, 0.82f, 1f), isPrimary: false);
            AddPoi("oasis",      "Oasis Gurun Dalam",       "Danau Oasis Besar di Tenggara",     new Vector2( 560f, -490f), MarkerCategory.Landmark, new Color(0.34f, 0.90f, 0.82f, 1f), isPrimary: false);
            AddPoi("oasis_s",    "Oasis Gurun Selatan",     "Danau Oasis Selatan & Pohon Kurma", new Vector2( 310f, -645f), MarkerCategory.Landmark, new Color(0.34f, 0.90f, 0.82f, 1f), isPrimary: false);
        }
        else
        {
            string title = activeSceneName.IndexOf("Swamp", StringComparison.OrdinalIgnoreCase) >= 0
                ? "Rawa Gelap Eldara"
                : (activeSceneName.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) >= 0 ? "Dunia Samudra" : activeSceneName);
            AddPoi("origin", title, "Titik Pusat Area", Vector2.zero, MarkerCategory.Landmark, new Color(0.98f, 0.84f, 0.36f, 1f), isPrimary: true);
        }

        AppendDynamicScenePois();
        RebuildMarkerWidgets();
        RebuildPoiDirectoryList();
    }

    private void SyncDynamicPoisIfNeeded()
    {
        for (int i = 0; i < pois.Count; i++)
        {
            if (pois[i].dynamicTarget != null)
            {
                var p = pois[i];
                p.worldXZ = new Vector2(p.dynamicTarget.position.x, p.dynamicTarget.position.z);
                pois[i] = p;
            }
        }
    }

    private void AppendDynamicScenePois()
    {
        var portals = FindObjectsByType<PortalGate>(FindObjectsSortMode.None);
        for (int i = 0; i < portals.Length; i++)
        {
            var pg = portals[i];
            if (pg == null || !pg.gameObject.activeInHierarchy) continue;
            string lbl = string.IsNullOrWhiteSpace(pg.portalLabel) ? pg.gameObject.name : pg.portalLabel;
            string sub = string.IsNullOrWhiteSpace(pg.targetSceneName) ? "Gerbang Portal Lokal" : $"Portal menuju {pg.targetSceneName}";
            AddPoi("portal_" + i, lbl, sub, new Vector2(pg.transform.position.x, pg.transform.position.z),
                MarkerCategory.Portal, new Color(0.78f, 0.50f, 1.00f, 1f), isPrimary: false, pg.transform);
        }

        var npcs = FindObjectsByType<NpcDialogue>(FindObjectsSortMode.None);
        for (int i = 0; i < npcs.Length; i++)
        {
            var npc = npcs[i];
            if (npc == null || !npc.gameObject.activeInHierarchy) continue;
            string rawName = !string.IsNullOrWhiteSpace(npc.gameObject.name) ? npc.gameObject.name : npc.npcId;
            string cleanName = rawName.Replace("NPC_", "").Replace("_", " ").Trim();
            if (string.IsNullOrEmpty(cleanName)) cleanName = "Penduduk";
            AddPoi("npc_" + i, cleanName, "Penduduk / NPC Eldara", new Vector2(npc.transform.position.x, npc.transform.position.z),
                MarkerCategory.Npc, new Color(0.42f, 0.94f, 0.72f, 1f), isPrimary: false, npc.transform);
        }
    }

    private void AddPoi(string id, string label, string sub, Vector2 xz, MarkerCategory cat, Color col, bool isPrimary, Transform dyn = null)
    {
        pois.Add(new MapPoi
        {
            id = id,
            label = label,
            subtitle = sub,
            worldXZ = xz,
            category = cat,
            color = col,
            isPrimaryLandmark = isPrimary,
            dynamicTarget = dyn
        });
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  PEMBARUAN MINIMAP REAL-TIME
    // ═══════════════════════════════════════════════════════════════════════
    private void UpdateMinimapLive()
    {
        if (minimapCardGo == null || minimapGroup == null) return;

        bool hiddenByOverlay =
            !showMinimap ||
            isFullMapOpen ||
            EldaraVideoSettings.HideHud ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraCommandConsoleUI.IsAnyOpen;

        float targetA = hiddenByOverlay ? 0f : EldaraVideoSettings.EffectiveHudAlpha;
        minimapGroup.alpha = Mathf.MoveTowards(minimapGroup.alpha, targetA, Time.unscaledDeltaTime * 11f);
        bool interact = !hiddenByOverlay && minimapGroup.alpha > 0.1f;
        minimapGroup.blocksRaycasts = interact;
        minimapGroup.interactable   = interact;

        if (!showMinimap && minimapGroup.alpha <= 0.01f)
        {
            if (minimapCardGo.activeSelf) minimapCardGo.SetActive(false);
            return;
        }
        if (showMinimap && !minimapCardGo.activeSelf)
            minimapCardGo.SetActive(true);

        if (minimapGroup.alpha <= 0.01f || playerTransform == null) return;

        Vector3 pPos = playerTransform.position;
        Vector2 pXZ  = new Vector2(pPos.x, pPos.z);
        float yaw    = CameraRig.Instance != null ? CameraRig.Instance.AimYaw : playerTransform.eulerAngles.y;

        float worldSpan = Mathf.Max(1f, worldMaxX - worldMinX);
        float pxPerMeter = (MinimapViewportSize * 0.5f) / Mathf.Max(40f, minimapViewHalfMeters);
        float fullImgPx = worldSpan * pxPerMeter;

        if (minimapMapImgRt != null)
        {
            minimapMapImgRt.sizeDelta = new Vector2(fullImgPx, fullImgPx);
            Vector2 uv = WorldToUV(pXZ);
            minimapMapImgRt.anchoredPosition = new Vector2(-(uv.x - 0.5f) * fullImgPx, -(uv.y - 0.5f) * fullImgPx);
        }

        float mapRotDeg = rotateMinimap ? yaw : 0f;
        if (minimapWorldPivotRt != null)
            minimapWorldPivotRt.localRotation = Quaternion.Euler(0f, 0f, mapRotDeg);

        float arrowRotDeg = rotateMinimap ? 0f : -yaw;
        if (minimapPlayerArrowRt != null)
            minimapPlayerArrowRt.localRotation = Quaternion.Euler(0f, 0f, arrowRotDeg);
        if (minimapVisionConeRt != null)
            minimapVisionConeRt.localRotation = Quaternion.Euler(0f, 0f, arrowRotDeg);

        float compassRadius = MinimapViewportSize * 0.5f - 11f;
        float[] baseAngles = { 90f, 0f, 270f, 180f };
        for (int i = 0; i < 4; i++)
        {
            if (compassLabelRts[i] == null) continue;
            float rad = (baseAngles[i] + mapRotDeg) * Mathf.Deg2Rad;
            compassLabelRts[i].anchoredPosition = new Vector2(Mathf.Cos(rad) * compassRadius, Mathf.Sin(rad) * compassRadius);
        }

        float rotRad = mapRotDeg * Mathf.Deg2Rad;
        float cosR = Mathf.Cos(rotRad), sinR = Mathf.Sin(rotRad);
        float clipLim = MinimapViewportSize * 0.5f - 10f;

        for (int i = 0; i < minimapMarkers.Count; i++)
        {
            var mw = minimapMarkers[i];
            if (mw.poiIndex < 0 || mw.poiIndex >= pois.Count) continue;
            var poi = pois[mw.poiIndex];
            bool visible = IsCategoryVisible(poi.category);
            if (!visible)
            {
                if (mw.root.activeSelf) mw.root.SetActive(false);
                continue;
            }

            Vector2 relM = poi.worldXZ - pXZ;
            Vector2 local = new Vector2(relM.x * pxPerMeter, relM.y * pxPerMeter);
            if (rotateMinimap)
                local = new Vector2(local.x * cosR - local.y * sinR, local.x * sinR + local.y * cosR);

            bool inside = Mathf.Abs(local.x) <= clipLim && Mathf.Abs(local.y) <= clipLim;
            if (mw.root.activeSelf != inside) mw.root.SetActive(inside);
            if (inside) mw.rt.anchoredPosition = local;
        }

        if (minimapWaypointRt != null)
        {
            minimapWaypointRt.gameObject.SetActive(hasWaypoint);
            if (hasWaypoint)
            {
                Vector2 relM = waypointXZ - pXZ;
                Vector2 local = new Vector2(relM.x * pxPerMeter, relM.y * pxPerMeter);
                if (rotateMinimap)
                    local = new Vector2(local.x * cosR - local.y * sinR, local.x * sinR + local.y * cosR);

                float edge = MinimapViewportSize * 0.5f - 13f;
                bool clamped = Mathf.Abs(local.x) > edge || Mathf.Abs(local.y) > edge;
                if (clamped)
                {
                    float scale = edge / Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y));
                    local *= scale;
                }
                minimapWaypointRt.anchoredPosition = local;
                float pulse = clamped ? (1.0f + 0.14f * Mathf.Sin(Time.unscaledTime * 6f)) : 1.0f;
                minimapWaypointRt.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        if (minimapFooterLeft != null)
        {
            if (hasWaypoint)
            {
                int distM = Mathf.RoundToInt(Vector2.Distance(pXZ, waypointXZ));
                minimapFooterLeft.text = $"<color=#FFD76A>Tujuan: {distM}m</color>";
            }
            else if (isSampleWorld)
            {
                var b = SmoothMinecraftWorldGenerator.ClassifyBiome(pXZ.x, pXZ.y);
                minimapFooterLeft.text = GetShortBiomeLabel(b);
            }
            else
            {
                minimapFooterLeft.text = activeSceneName;
            }
        }

        if (minimapFooterRight != null)
        {
            string keyTxt = EldaraInputBindings.FormatDisplayName(EldaraInputBindings.GetBinding(ControlAction.WorldMap));
            minimapFooterRight.text = $"[{keyTxt}] Peta";
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  PEMBARUAN PETA DUNIA LAYAR PENUH
    // ═══════════════════════════════════════════════════════════════════════
    private void UpdateFullMapLive()
    {
        if (fullMapContentRt == null || fullViewportRt == null) return;

        float mapPx = BaseFullMapSize * fullMapZoom;
        fullMapContentRt.sizeDelta = new Vector2(mapPx, mapPx);

        // Clamping pintar sesuai ukuran viewport sehingga tidak pernah muncul margin hitam kosong besar!
        ClampFullMapCenter(mapPx);
        Vector2 centerUV = WorldToUV(fullMapCenterXZ);
        fullMapContentRt.anchoredPosition = new Vector2(-(centerUV.x - 0.5f) * mapPx, -(centerUV.y - 0.5f) * mapPx);

        Vector2 pXZ = playerTransform != null ? new Vector2(playerTransform.position.x, playerTransform.position.z) : Vector2.zero;
        float yaw = CameraRig.Instance != null ? CameraRig.Instance.AimYaw : (playerTransform != null ? playerTransform.eulerAngles.y : 0f);

        if (fullPlayerArrowRt != null)
        {
            Vector2 pLocal = WorldToContentLocal(pXZ, mapPx);
            fullPlayerArrowRt.anchoredPosition = pLocal;
            fullPlayerArrowRt.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            if (fullVisionConeRt != null)
            {
                fullVisionConeRt.anchoredPosition = pLocal;
                fullVisionConeRt.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            }
        }

        // Marker POI dengan anti-clutter otomatis berdasarkan zoom
        for (int i = 0; i < fullMapMarkers.Count; i++)
        {
            var mw = fullMapMarkers[i];
            if (mw.poiIndex < 0 || mw.poiIndex >= pois.Count) continue;
            var poi = pois[mw.poiIndex];

            bool vis = IsCategoryVisible(poi.category);
            // Sembunyikan gerombolan titik NPC saat peta dizoom jauh (tampil rapi saat zoom >= 1.85x)
            if (poi.category == MarkerCategory.Npc && fullMapZoom < 1.85f)
                vis = false;

            if (mw.root.activeSelf != vis) mw.root.SetActive(vis);
            if (!vis) continue;

            mw.rt.anchoredPosition = WorldToContentLocal(poi.worldXZ, mapPx);
            if (mw.labelPill != null)
            {
                bool showLbl = poi.category == MarkerCategory.Landmark
                    ? (poi.isPrimaryLandmark || fullMapZoom >= 1.55f)
                    : (poi.category == MarkerCategory.Portal ? fullMapZoom >= 1.45f : fullMapZoom >= 2.6f);
                if (mw.labelPill.activeSelf != showLbl)
                    mw.labelPill.SetActive(showLbl);
            }
        }

        if (fullWaypointRt != null)
        {
            fullWaypointRt.gameObject.SetActive(hasWaypoint);
            if (hasWaypoint)
            {
                fullWaypointRt.anchoredPosition = WorldToContentLocal(waypointXZ, mapPx);
                float bob = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f);
                fullWaypointRt.localScale = new Vector3(bob, bob, 1f);
                if (fullWaypointDistText != null)
                {
                    int dm = Mathf.RoundToInt(Vector2.Distance(pXZ, waypointXZ));
                    fullWaypointDistText.text = $"{waypointName} ({dm}m)";
                }
            }
        }

        if (fullPlayerInfoText != null && playerTransform != null)
        {
            Vector3 pp = playerTransform.position;
            string biomeName = isSampleWorld
                ? SmoothMinecraftWorldGenerator.GetBiomeDisplayNameAt(pp.x, pp.z)
                : activeSceneName;
            fullPlayerInfoText.text =
                $"<color=#FFE184>Ki Wira</color>  <color=#8CA2C0>|</color>  {biomeName}\n" +
                $"<color=#B8C8DE>X {Mathf.RoundToInt(pp.x)}   Y {Mathf.RoundToInt(pp.y)}   Z {Mathf.RoundToInt(pp.z)}</color>";
        }

        if (fullZoomLabel != null)
            fullZoomLabel.text = $"{fullMapZoom:0.0}x";

        UpdateHoverCursorReadout(pXZ);
    }

    private void UpdateHoverCursorReadout(Vector2 playerXZ)
    {
        if (fullHoverCoordText == null || fullViewportRt == null || Mouse.current == null) return;

        Vector2 screenPos = Mouse.current.position.ReadValue();
        if (!RectTransformUtility.RectangleContainsScreenPoint(fullViewportRt, screenPos, null))
        {
            fullHoverCoordText.text = "Seret [Klik Kiri] geser peta   |   [Scroll] Zoom   |   [Klik Kanan] Pasang Waypoint";
            return;
        }

        if (TryScreenToWorldXZ(screenPos, out Vector2 worldXZ))
        {
            int dist = Mathf.RoundToInt(Vector2.Distance(playerXZ, worldXZ));
            if (isSampleWorld)
            {
                float y = SmoothMinecraftWorldGenerator.SampleHeight(worldXZ.x, worldXZ.y);
                string biome = SmoothMinecraftWorldGenerator.GetBiomeDisplayNameAt(worldXZ.x, worldXZ.y);
                fullHoverCoordText.text =
                    $"<color=#FFE184>Kursor:</color> X {Mathf.RoundToInt(worldXZ.x)}, Z {Mathf.RoundToInt(worldXZ.y)} (Y {Mathf.RoundToInt(y)}m)   |   <color=#7CF0A0>{biome}</color>   |   Jarak {dist}m";
            }
            else
            {
                fullHoverCoordText.text =
                    $"<color=#FFE184>Kursor:</color> X {Mathf.RoundToInt(worldXZ.x)}, Z {Mathf.RoundToInt(worldXZ.y)}   |   Jarak {dist}m";
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  INTERAKSI POINTER PETA BESAR (DRAG, ZOOM, KLIK KANAN WAYPOINT)
    // ═══════════════════════════════════════════════════════════════════════
    internal void HandleMapPointerDown(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(fullViewportRt, e.position, e.pressEventCamera, out Vector2 local))
            {
                isDraggingMap = true;
                lastDragPointerLocal = local;
            }
        }
        else if (e.button == PointerEventData.InputButton.Right)
        {
            if (TryScreenToWorldXZ(e.position, out Vector2 worldXZ))
            {
                string label = isSampleWorld
                    ? GetShortBiomeLabel(SmoothMinecraftWorldGenerator.ClassifyBiome(worldXZ.x, worldXZ.y))
                    : "Titik Peta";
                SetWaypoint(worldXZ, label, showToast: true);
                SelectLocation(label, "Titik pilihan manual di peta", worldXZ);
            }
        }
    }

    internal void HandleMapPointerUp(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left)
            isDraggingMap = false;
    }

    internal void HandleMapDrag(PointerEventData e)
    {
        if (!isDraggingMap || e.button != PointerEventData.InputButton.Left) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(fullViewportRt, e.position, e.pressEventCamera, out Vector2 local))
            return;

        Vector2 deltaPx = local - lastDragPointerLocal;
        lastDragPointerLocal = local;

        float mapPx = BaseFullMapSize * fullMapZoom;
        float metersPerPx = (worldMaxX - worldMinX) / Mathf.Max(1f, mapPx);
        fullMapCenterXZ -= deltaPx * metersPerPx;
        ClampFullMapCenter(mapPx);
    }

    internal void HandleMapScroll(PointerEventData e)
    {
        float delta = e.scrollDelta.y;
        if (Mathf.Abs(delta) < 0.01f) return;

        bool hadWorldUnderMouse = TryScreenToWorldXZ(e.position, out Vector2 beforeWorld);
        float factor = delta > 0f ? 1.18f : (1f / 1.18f);
        fullMapZoom = Mathf.Clamp(fullMapZoom * factor, MinFullZoom, MaxFullZoom);

        float mapPx = BaseFullMapSize * fullMapZoom;
        if (hadWorldUnderMouse)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(fullViewportRt, e.position, e.pressEventCamera, out Vector2 localInVp))
            {
                float metersPerPx = (worldMaxX - worldMinX) / Mathf.Max(1f, mapPx);
                fullMapCenterXZ = beforeWorld - localInVp * metersPerPx;
            }
        }
        ClampFullMapCenter(mapPx);
    }

    internal void HandleMapClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left && e.clickCount >= 2)
        {
            if (TryScreenToWorldXZ(e.position, out Vector2 worldXZ))
            {
                string label = isSampleWorld
                    ? GetShortBiomeLabel(SmoothMinecraftWorldGenerator.ClassifyBiome(worldXZ.x, worldXZ.y))
                    : "Titik Peta";
                SelectLocation(label, "Titik pilihan ganda pada peta", worldXZ);
                SetWaypoint(worldXZ, label, showToast: false);
            }
        }
    }

    private void AdjustFullMapZoom(float factor)
    {
        fullMapZoom = Mathf.Clamp(fullMapZoom * factor, MinFullZoom, MaxFullZoom);
        ClampFullMapCenter(BaseFullMapSize * fullMapZoom);
    }

    private void ResetFullMapOverview()
    {
        fullMapZoom = 1.0f;
        fullMapCenterXZ = new Vector2((worldMinX + worldMaxX) * 0.5f, (worldMinZ + worldMaxZ) * 0.5f);
        ClampFullMapCenter(BaseFullMapSize * fullMapZoom);
    }

    private void CenterFullMapOnPlayer()
    {
        ResolvePlayerTransform();
        if (playerTransform != null)
            fullMapCenterXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);
        else
            fullMapCenterXZ = Vector2.zero;
        ClampFullMapCenter(BaseFullMapSize * fullMapZoom);
    }

    /// <summary>
    /// Menjaga peta tetap mengisi viewport secara proporsional:
    /// - Bila peta lebih kecil dari viewport pada satu sumbu, pusatkan rapi di tengah.
    /// - Bila peta lebih besar dari viewport, cegah pengguna menggeser keluar ke ruang hitam kosong!
    /// </summary>
    private void ClampFullMapCenter(float mapPx)
    {
        float midX = (worldMinX + worldMaxX) * 0.5f;
        float midZ = (worldMinZ + worldMaxZ) * 0.5f;
        float spanX = worldMaxX - worldMinX;
        float spanZ = worldMaxZ - worldMinZ;

        float vpW = fullViewportRt != null && fullViewportRt.rect.width > 10f ? fullViewportRt.rect.width : 1106f;
        float vpH = fullViewportRt != null && fullViewportRt.rect.height > 10f ? fullViewportRt.rect.height : 740f;

        if (mapPx <= vpW + 2f)
        {
            fullMapCenterXZ.x = midX;
        }
        else
        {
            float halfViewWorldX = (vpW * 0.5f / mapPx) * spanX;
            float maxOffX = Mathf.Max(0f, spanX * 0.5f - halfViewWorldX);
            fullMapCenterXZ.x = Mathf.Clamp(fullMapCenterXZ.x, midX - maxOffX, midX + maxOffX);
        }

        if (mapPx <= vpH + 2f)
        {
            fullMapCenterXZ.y = midZ;
        }
        else
        {
            float halfViewWorldZ = (vpH * 0.5f / mapPx) * spanZ;
            float maxOffZ = Mathf.Max(0f, spanZ * 0.5f - halfViewWorldZ);
            fullMapCenterXZ.y = Mathf.Clamp(fullMapCenterXZ.y, midZ - maxOffZ, midZ + maxOffZ);
        }
    }

    private void SetWaypoint(Vector2 xz, string name, bool showToast)
    {
        hasWaypoint = true;
        waypointXZ = new Vector2(Mathf.Clamp(xz.x, worldMinX, worldMaxX), Mathf.Clamp(xz.y, worldMinZ, worldMaxZ));
        waypointName = string.IsNullOrWhiteSpace(name) ? "Penanda Tujuan" : name;
        RefreshSelectedInfoCard();
        if (showToast)
            InventoryUI.ShowToast($"<color=#FFD76A>Waypoint dipasang:</color> {waypointName} ({Mathf.RoundToInt(waypointXZ.x)}, {Mathf.RoundToInt(waypointXZ.y)})");
    }

    private void ClearWaypoint()
    {
        hasWaypoint = false;
        RefreshSelectedInfoCard();
        InventoryUI.ShowToast("<color=#B8C6DC>Waypoint peta dihapus.</color>");
    }

    private void SelectLocation(string title, string sub, Vector2 xz)
    {
        hasSelectedPoi = true;
        selectedLabel = title;
        selectedSub = sub;
        selectedXZ = xz;
        RefreshSelectedInfoCard();
    }

    private void FocusOnPoi(MapPoi poi)
    {
        SelectLocation(poi.label, poi.subtitle, poi.worldXZ);
        fullMapCenterXZ = poi.worldXZ;
        fullMapZoom = Mathf.Max(fullMapZoom, 1.85f);
        ClampFullMapCenter(BaseFullMapSize * fullMapZoom);
    }

    private void TeleportToSelected()
    {
        if (!EldaraCommandProcessor.AreCheatsActive)
        {
            InventoryUI.ShowToast("<color=#FF7C7C>Teleport peta memerlukan Cheat AKTIF</color> (ubah di Main Menu -> Edit Dunia).");
            return;
        }

        Vector2 targetXZ = hasSelectedPoi ? selectedXZ : (hasWaypoint ? waypointXZ : Vector2.zero);
        string lbl = hasSelectedPoi ? selectedLabel : waypointName;

        var player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;

        float safeY = SampleSafeGroundY(targetXZ.x, targetXZ.y, player.transform.position.y);
        Vector3 dest = new Vector3(targetXZ.x, safeY, targetXZ.y);

        if (player.IsClimbingLadder) player.DismountLadder(false);
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = dest;
        if (cc != null) cc.enabled = true;

        SetFullMapOpen(false);
        InventoryUI.ShowToast($"<color=#72F5A8>Teleport ke {lbl}</color> ({Mathf.RoundToInt(dest.x)}, {Mathf.RoundToInt(dest.y)}, {Mathf.RoundToInt(dest.z)})");
    }

    private float SampleSafeGroundY(float x, float z, float fallbackY)
    {
        if (Physics.Raycast(new Vector3(x, 220f, z), Vector3.down, out RaycastHit hit, 320f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && hit.collider.GetComponentInParent<PlayerController>() == null)
                return Mathf.Max(hit.point.y + 0.18f, SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.45f);
        }
        if (isSampleWorld)
        {
            float h = SmoothMinecraftWorldGenerator.SampleHeight(x, z);
            return Mathf.Max(h + 0.25f, SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.45f);
        }
        return Mathf.Max(0.25f, fallbackY);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  KONVERSI KOORDINAT DUNIA <-> PETA
    // ═══════════════════════════════════════════════════════════════════════
    private Vector2 WorldToUV(Vector2 xz)
    {
        float u = Mathf.InverseLerp(worldMinX, worldMaxX, xz.x);
        float v = Mathf.InverseLerp(worldMinZ, worldMaxZ, xz.y);
        return new Vector2(u, v);
    }

    private Vector2 WorldToContentLocal(Vector2 xz, float mapPx)
    {
        Vector2 uv = WorldToUV(xz);
        return new Vector2((uv.x - 0.5f) * mapPx, (uv.y - 0.5f) * mapPx);
    }

    private bool TryScreenToWorldXZ(Vector2 screenPos, out Vector2 worldXZ)
    {
        worldXZ = Vector2.zero;
        if (fullMapContentRt == null) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(fullMapContentRt, screenPos, null, out Vector2 localInContent))
            return false;

        float mapPx = Mathf.Max(1f, fullMapContentRt.sizeDelta.x);
        float u = (localInContent.x / mapPx) + 0.5f;
        float v = (localInContent.y / mapPx) + 0.5f;
        if (u < 0f || u > 1f || v < 0f || v > 1f) return false;

        worldXZ = new Vector2(
            Mathf.Lerp(worldMinX, worldMaxX, u),
            Mathf.Lerp(worldMinZ, worldMaxZ, v));
        return true;
    }

    private bool IsCategoryVisible(MarkerCategory cat) => cat switch
    {
        MarkerCategory.Landmark => showLandmarks,
        MarkerCategory.Portal   => showPortals,
        MarkerCategory.Npc      => showNpcs,
        _                       => true
    };

    private static string GetShortBiomeLabel(SmoothMinecraftWorldGenerator.BiomeKind b) => b switch
    {
        SmoothMinecraftWorldGenerator.BiomeKind.Plains      => "Desa Eldara",
        SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden  => "Taman Pucat",
        SmoothMinecraftWorldGenerator.BiomeKind.Desert      => "Gurun Pasir",
        SmoothMinecraftWorldGenerator.BiomeKind.Ocean       => "Samudra Barat",
        SmoothMinecraftWorldGenerator.BiomeKind.Jungle      => "Hutan Rimba",
        SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove => "Hutan Sakura",
        SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome => "Rawa Goblin",
        _                                                   => "Alam Eldara"
    };

    // ═══════════════════════════════════════════════════════════════════════
    //  PEMBANGUNAN UI (2 CANVAS TERPISAH: MINIMAP HUD + PETA MODAL PENUH)
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildUI()
    {
        minimapCanvasGo = CreateCanvasObject("EldaraMinimapCanvas", 56);
        fullMapCanvasGo = CreateCanvasObject("EldaraFullWorldMapCanvas", 148);

        BuildMinimapUI(minimapCanvasGo.transform);
        BuildFullMapUI(fullMapCanvasGo.transform);
    }

    private GameObject CreateCanvasObject(string name, int sortingOrder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();
        return go;
    }

    private void BuildMinimapUI(Transform parent)
    {
        minimapCardGo = new GameObject("MinimapCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button));
        minimapCardGo.transform.SetParent(parent, false);
        var cardRt = minimapCardGo.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(1f, 1f);
        cardRt.anchorMax = new Vector2(1f, 1f);
        cardRt.pivot     = new Vector2(1f, 1f);
        cardRt.anchoredPosition = new Vector2(-22f, -72f);
        cardRt.sizeDelta = new Vector2(212f, 240f);

        var cardBg = minimapCardGo.GetComponent<Image>();
        cardBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.94f, 0.80f, 0.44f, 0.76f));
        cardBg.type = Image.Type.Sliced;
        cardBg.color = new Color(0.045f, 0.065f, 0.115f, 0.90f);

        var cardShadow = minimapCardGo.AddComponent<Shadow>();
        cardShadow.effectColor = new Color(0f, 0f, 0f, 0.52f);
        cardShadow.effectDistance = new Vector2(0f, -4f);

        minimapGroup = minimapCardGo.GetComponent<CanvasGroup>();
        var cardBtn = minimapCardGo.GetComponent<Button>();
        cardBtn.transition = Selectable.Transition.None;
        var nav = cardBtn.navigation; nav.mode = Navigation.Mode.None; cardBtn.navigation = nav;
        cardBtn.onClick.AddListener(ToggleFullMap);

        var vpGo = new GameObject("MinimapViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        vpGo.transform.SetParent(minimapCardGo.transform, false);
        minimapViewportRt = vpGo.GetComponent<RectTransform>();
        minimapViewportRt.anchorMin = new Vector2(0.5f, 1f);
        minimapViewportRt.anchorMax = new Vector2(0.5f, 1f);
        minimapViewportRt.pivot     = new Vector2(0.5f, 1f);
        minimapViewportRt.anchoredPosition = new Vector2(0f, -10f);
        minimapViewportRt.sizeDelta = new Vector2(MinimapViewportSize, MinimapViewportSize);
        var vpImg = vpGo.GetComponent<Image>();
        vpImg.color = new Color(0.04f, 0.07f, 0.12f, 1f);
        vpImg.raycastTarget = false;

        var pivotGo = new GameObject("WorldPivot", typeof(RectTransform));
        pivotGo.transform.SetParent(vpGo.transform, false);
        minimapWorldPivotRt = pivotGo.GetComponent<RectTransform>();
        SetCenter(minimapWorldPivotRt, Vector2.zero, Vector2.zero);

        var mapImgGo = new GameObject("MapTexture", typeof(RectTransform), typeof(RawImage));
        mapImgGo.transform.SetParent(pivotGo.transform, false);
        minimapMapImgRt = mapImgGo.GetComponent<RectTransform>();
        SetCenter(minimapMapImgRt, Vector2.zero, new Vector2(400f, 400f));
        minimapRawImg = mapImgGo.GetComponent<RawImage>();
        minimapRawImg.raycastTarget = false;

        var markerLayerGo = new GameObject("MinimapMarkerLayer", typeof(RectTransform));
        markerLayerGo.transform.SetParent(vpGo.transform, false);
        SetCenter(markerLayerGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero);

        var coneGo = new GameObject("VisionCone", typeof(RectTransform), typeof(Image));
        coneGo.transform.SetParent(vpGo.transform, false);
        minimapVisionConeRt = coneGo.GetComponent<RectTransform>();
        SetCenter(minimapVisionConeRt, Vector2.zero, new Vector2(68f, 68f));
        var coneImg = coneGo.GetComponent<Image>();
        coneImg.sprite = EldaraWorldMapGenerator.GetVisionConeSprite();
        coneImg.raycastTarget = false;

        var arrowGo = new GameObject("PlayerArrow", typeof(RectTransform), typeof(Image));
        arrowGo.transform.SetParent(vpGo.transform, false);
        minimapPlayerArrowRt = arrowGo.GetComponent<RectTransform>();
        SetCenter(minimapPlayerArrowRt, Vector2.zero, new Vector2(18f, 18f));
        var arrowImg = arrowGo.GetComponent<Image>();
        arrowImg.sprite = EldaraWorldMapGenerator.GetPlayerArrowSprite();
        arrowImg.raycastTarget = false;

        var wpGo = new GameObject("MinimapWaypoint", typeof(RectTransform), typeof(Image));
        wpGo.transform.SetParent(vpGo.transform, false);
        minimapWaypointRt = wpGo.GetComponent<RectTransform>();
        SetCenter(minimapWaypointRt, Vector2.zero, new Vector2(22f, 22f));
        var wpImg = wpGo.GetComponent<Image>();
        wpImg.sprite = EldaraWorldMapGenerator.GetWaypointPinSprite();
        wpImg.raycastTarget = false;
        wpGo.SetActive(false);

        string[] dirs = { "U", "T", "S", "B" };
        for (int i = 0; i < 4; i++)
        {
            var cGo = new GameObject("Compass_" + dirs[i], typeof(RectTransform), typeof(TextMeshProUGUI));
            cGo.transform.SetParent(vpGo.transform, false);
            compassLabelRts[i] = cGo.GetComponent<RectTransform>();
            SetCenter(compassLabelRts[i], Vector2.zero, new Vector2(20f, 18f));
            var t = cGo.GetComponent<TextMeshProUGUI>();
            EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: true, useOutline: true);
            t.text = dirs[i];
            t.fontSize = i == 0 ? 13.5f : 12f;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.color = i == 0 ? new Color(1.00f, 0.44f, 0.36f, 1f) : new Color(0.96f, 0.92f, 0.78f, 0.92f);
            t.raycastTarget = false;
        }

        var frameGo = new GameObject("MinimapInnerBorder", typeof(RectTransform), typeof(Image));
        frameGo.transform.SetParent(vpGo.transform, false);
        var fRt = frameGo.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
        fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
        var fImg = frameGo.GetComponent<Image>();
        fImg.sprite = EldaraItemIconFactory.GetSelectionFrameSprite(4);
        fImg.type = Image.Type.Sliced;
        fImg.color = new Color(0.92f, 0.78f, 0.44f, 0.48f);
        fImg.raycastTarget = false;

        minimapFooterLeft = CreateText(minimapCardGo.transform, "MinimapBiomeLabel", "Desa Eldara",
            new Vector2(12f, 10f), new Vector2(124f, 22f), 13.5f, FontStyles.Bold, new Color(0.94f, 0.96f, 0.98f, 0.96f),
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0f), new Vector2(0f, 0f));

        minimapFooterRight = CreateText(minimapCardGo.transform, "MinimapKeyHint", "[M] Peta",
            new Vector2(-12f, 10f), new Vector2(74f, 22f), 12.5f, FontStyles.Bold, GoldCol,
            TextAlignmentOptions.MidlineRight, new Vector2(1f, 0f), new Vector2(1f, 0f));
    }

    private void BuildFullMapUI(Transform parent)
    {
        fullMapDimmerGo = new GameObject("FullMapDimmer", typeof(RectTransform), typeof(Image), typeof(Button));
        fullMapDimmerGo.transform.SetParent(parent, false);
        var dRt = fullMapDimmerGo.GetComponent<RectTransform>();
        dRt.anchorMin = Vector2.zero; dRt.anchorMax = Vector2.one;
        dRt.offsetMin = Vector2.zero; dRt.offsetMax = Vector2.zero;
        fullMapDimmerGo.GetComponent<Image>().color = new Color(0.01f, 0.015f, 0.035f, 0.76f);
        var dBtn = fullMapDimmerGo.GetComponent<Button>();
        dBtn.transition = Selectable.Transition.None;
        var dNav = dBtn.navigation; dNav.mode = Navigation.Mode.None; dBtn.navigation = dNav;
        dBtn.onClick.AddListener(CloseFullMap);
        fullMapDimmerGo.SetActive(false);

        fullMapWindowGo = new GameObject("WorldMapWindow", typeof(RectTransform), typeof(Image));
        fullMapWindowGo.transform.SetParent(parent, false);
        fullMapWindowRt = fullMapWindowGo.GetComponent<RectTransform>();
        SetCenter(fullMapWindowRt, Vector2.zero, new Vector2(FullWindowW, FullWindowH));
        var winBg = fullMapWindowGo.GetComponent<Image>();
        winBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(22, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.94f, 0.79f, 0.44f, 0.86f));
        winBg.type = Image.Type.Sliced;
        winBg.color = DarkPanelCol;

        var winSh = fullMapWindowGo.AddComponent<Shadow>();
        winSh.effectColor = new Color(0f, 0f, 0f, 0.68f);
        winSh.effectDistance = new Vector2(0f, -10f);

        // ── HEADER ATAS ──
        CreateText(fullMapWindowGo.transform, "MapTitle", "PETA DUNIA LEGENDA DESA ELDARA",
            new Vector2(28f, -18f), new Vector2(680f, 34f), 25f, FontStyles.Bold, GoldCol,
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

        fullHeaderSubtitle = CreateText(fullMapWindowGo.transform, "MapSubtitle",
            "Dunia Terbuka 1800m × 1800m   |   Klik Kanan pasang Waypoint   |   Seret & Scroll untuk Navigasi",
            new Vector2(28f, -50f), new Vector2(960f, 22f), 14f, FontStyles.Normal, new Color(0.74f, 0.82f, 0.92f, 0.92f),
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

        CreateStyledButton(fullMapWindowGo.transform, "Btn_CloseMap", "Tutup [ESC]",
            new Vector2(-24f, -22f), new Vector2(142f, 40f),
            new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Color(0.48f, 0.16f, 0.18f, 0.96f), Color.white, 14.5f, CloseFullMap);

        // ── AREA KIRI: VIEWPORT PETA INTERAKTIF (1114 x 744) ──
        var vpFrameGo = new GameObject("FullMapViewportFrame", typeof(RectTransform), typeof(Image));
        vpFrameGo.transform.SetParent(fullMapWindowGo.transform, false);
        var vpFrameRt = vpFrameGo.GetComponent<RectTransform>();
        vpFrameRt.anchorMin = new Vector2(0f, 0f);
        vpFrameRt.anchorMax = new Vector2(0f, 1f);
        vpFrameRt.pivot     = new Vector2(0f, 0.5f);
        vpFrameRt.offsetMin = new Vector2(24f, 58f);
        vpFrameRt.offsetMax = new Vector2(1138f, -84f);
        var vpFrameImg = vpFrameGo.GetComponent<Image>();
        vpFrameImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.92f, 0.78f, 0.44f, 0.72f));
        vpFrameImg.type = Image.Type.Sliced;
        vpFrameImg.color = new Color(0.03f, 0.055f, 0.10f, 1f);

        var vpMaskGo = new GameObject("FullMapViewportMask", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        vpMaskGo.transform.SetParent(vpFrameGo.transform, false);
        fullViewportRt = vpMaskGo.GetComponent<RectTransform>();
        fullViewportRt.anchorMin = Vector2.zero;
        fullViewportRt.anchorMax = Vector2.one;
        fullViewportRt.offsetMin = new Vector2(4f, 4f);
        fullViewportRt.offsetMax = new Vector2(-4f, -4f);
        vpMaskGo.GetComponent<Image>().color = new Color(0.04f, 0.12f, 0.22f, 1f); // Biru samudra gelap rapi bila dizoom out total

        var handler = vpMaskGo.AddComponent<MapViewportInteractHandler>();
        handler.owner = this;

        var contentGo = new GameObject("FullMapContent", typeof(RectTransform), typeof(RawImage));
        contentGo.transform.SetParent(vpMaskGo.transform, false);
        fullMapContentRt = contentGo.GetComponent<RectTransform>();
        SetCenter(fullMapContentRt, Vector2.zero, new Vector2(BaseFullMapSize, BaseFullMapSize));
        fullMapRawImg = contentGo.GetComponent<RawImage>();
        fullMapRawImg.raycastTarget = false;

        var fullMarkerLayer = new GameObject("FullMapMarkerLayer", typeof(RectTransform));
        fullMarkerLayer.transform.SetParent(contentGo.transform, false);
        SetCenter(fullMarkerLayer.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero);

        var fConeGo = new GameObject("FullVisionCone", typeof(RectTransform), typeof(Image));
        fConeGo.transform.SetParent(contentGo.transform, false);
        fullVisionConeRt = fConeGo.GetComponent<RectTransform>();
        SetCenter(fullVisionConeRt, Vector2.zero, new Vector2(76f, 76f));
        var fcImg = fConeGo.GetComponent<Image>();
        fcImg.sprite = EldaraWorldMapGenerator.GetVisionConeSprite();
        fcImg.raycastTarget = false;

        var fArrowGo = new GameObject("FullPlayerArrow", typeof(RectTransform), typeof(Image));
        fArrowGo.transform.SetParent(contentGo.transform, false);
        fullPlayerArrowRt = fArrowGo.GetComponent<RectTransform>();
        SetCenter(fullPlayerArrowRt, Vector2.zero, new Vector2(24f, 24f));
        var faImg = fArrowGo.GetComponent<Image>();
        faImg.sprite = EldaraWorldMapGenerator.GetPlayerArrowSprite();
        faImg.raycastTarget = false;

        // Pin Waypoint Peta Besar + Pil Label Kaca Gelap
        var fWpGo = new GameObject("FullWaypointPin", typeof(RectTransform), typeof(Image));
        fWpGo.transform.SetParent(contentGo.transform, false);
        fullWaypointRt = fWpGo.GetComponent<RectTransform>();
        SetCenter(fullWaypointRt, Vector2.zero, new Vector2(30f, 30f));
        var fwpImg = fWpGo.GetComponent<Image>();
        fwpImg.sprite = EldaraWorldMapGenerator.GetWaypointPinSprite();
        fwpImg.raycastTarget = false;

        var wpPill = CreateLabelPill(fWpGo.transform, "WaypointPill", new Vector2(0f, 28f), new Vector2(174f, 24f),
            new Color(0.98f, 0.76f, 0.30f, 0.85f), out fullWaypointDistText, 12.5f, new Color(1.00f, 0.92f, 0.62f, 1f));
        wpPill.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.04f, 0.88f);
        fWpGo.SetActive(false);

        // Lencana Utara (Pil Kaca Gelap + Panah Merah Prosedural + "UTARA")
        var northPill = new GameObject("NorthBadgePill", typeof(RectTransform), typeof(Image));
        northPill.transform.SetParent(vpMaskGo.transform, false);
        var npRt = northPill.GetComponent<RectTransform>();
        npRt.anchorMin = new Vector2(0f, 1f); npRt.anchorMax = new Vector2(0f, 1f);
        npRt.pivot = new Vector2(0f, 1f);
        npRt.anchoredPosition = new Vector2(14f, -14f);
        npRt.sizeDelta = new Vector2(98f, 32f);
        var npImg = northPill.GetComponent<Image>();
        npImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(10, false, true, new Color(0.95f, 0.80f, 0.44f, 0.55f));
        npImg.type = Image.Type.Sliced;
        npImg.color = new Color(0.05f, 0.075f, 0.13f, 0.86f);
        npImg.raycastTarget = false;

        var nArrowGo = new GameObject("NorthArrowIcon", typeof(RectTransform), typeof(Image));
        nArrowGo.transform.SetParent(northPill.transform, false);
        var naRt = nArrowGo.GetComponent<RectTransform>();
        naRt.anchorMin = new Vector2(0f, 0.5f); naRt.anchorMax = new Vector2(0f, 0.5f);
        naRt.pivot = new Vector2(0.5f, 0.5f);
        naRt.anchoredPosition = new Vector2(18f, 0f);
        naRt.sizeDelta = new Vector2(18f, 18f);
        var naImg = nArrowGo.GetComponent<Image>();
        naImg.sprite = EldaraWorldMapGenerator.GetNorthArrowSprite();
        naImg.raycastTarget = false;

        CreateText(northPill.transform, "NorthText", "UTARA",
            new Vector2(32f, 0f), new Vector2(60f, 26f), 13.5f, FontStyles.Bold, new Color(1.00f, 0.94f, 0.84f, 1f),
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));

        // Toolbar Zoom & Navigasi di pojok kanan atas viewport (berbingkai kaca gelap)
        var tbGo = new GameObject("MapZoomToolbar", typeof(RectTransform), typeof(Image));
        tbGo.transform.SetParent(vpMaskGo.transform, false);
        var tbRt = tbGo.GetComponent<RectTransform>();
        tbRt.anchorMin = new Vector2(1f, 1f); tbRt.anchorMax = new Vector2(1f, 1f);
        tbRt.pivot = new Vector2(1f, 1f);
        tbRt.anchoredPosition = new Vector2(-14f, -14f);
        tbRt.sizeDelta = new Vector2(288f, 44f);
        var tbBg = tbGo.GetComponent<Image>();
        tbBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(12, false, true, new Color(0.92f, 0.78f, 0.44f, 0.55f));
        tbBg.type = Image.Type.Sliced;
        tbBg.color = new Color(0.05f, 0.075f, 0.13f, 0.88f);

        CreateStyledButton(tbGo.transform, "Btn_ZoomOut", "-", new Vector2(6f, -5f), new Vector2(34f, 34f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), SubCardCol, Color.white, 20f, () => AdjustFullMapZoom(1f / 1.22f));

        fullZoomLabel = CreateText(tbGo.transform, "ZoomVal", "1.1x",
            new Vector2(42f, -5f), new Vector2(48f, 34f), 14f, FontStyles.Bold, GoldCol,
            TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(0f, 1f));

        CreateStyledButton(tbGo.transform, "Btn_ZoomIn", "+", new Vector2(92f, -5f), new Vector2(34f, 34f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), SubCardCol, Color.white, 20f, () => AdjustFullMapZoom(1.22f));

        CreateStyledButton(tbGo.transform, "Btn_CenterPlayer", "Ki Wira", new Vector2(134f, -5f), new Vector2(74f, 34f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Color(0.16f, 0.38f, 0.58f, 0.96f), Color.white, 13f, CenterFullMapOnPlayer);

        CreateStyledButton(tbGo.transform, "Btn_ResetMap", "Semua", new Vector2(214f, -5f), new Vector2(68f, 34f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Color(0.20f, 0.24f, 0.34f, 0.96f), new Color(0.92f, 0.94f, 0.98f, 1f), 13f, ResetFullMapOverview);

        // Bar Koordinat Kursor di bawah viewport
        fullHoverCoordText = CreateText(fullMapWindowGo.transform, "HoverCoordBar",
            "Seret [Klik Kiri] geser peta   |   [Scroll] Zoom   |   [Klik Kanan] Pasang Waypoint",
            new Vector2(28f, 16f), new Vector2(1108f, 30f), 14.5f, FontStyles.Bold, new Color(0.88f, 0.92f, 0.98f, 0.95f),
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0f), new Vector2(0f, 0f));

        // ── PANEL SAMPING KANAN (422px) ──
        var sideGo = new GameObject("SidePanel", typeof(RectTransform));
        sideGo.transform.SetParent(fullMapWindowGo.transform, false);
        var sideRt = sideGo.GetComponent<RectTransform>();
        sideRt.anchorMin = new Vector2(1f, 0f);
        sideRt.anchorMax = new Vector2(1f, 1f);
        sideRt.pivot     = new Vector2(1f, 0.5f);
        sideRt.offsetMin = new Vector2(-446f, 18f);
        sideRt.offsetMax = new Vector2(-24f, -84f);

        // 1. Kartu Posisi Ki Wira (62px)
        var playerCard = CreateSubCard(sideGo.transform, "PlayerStatusCard", new Vector2(0f, 0f), new Vector2(422f, 62f));
        fullPlayerInfoText = CreateText(playerCard.transform, "PlayerInfoTxt", "Ki Wira | Desa Eldara",
            new Vector2(14f, -7f), new Vector2(394f, 48f), 14f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        fullPlayerInfoText.textWrappingMode = TextWrappingModes.Normal;

        // 2. Kartu Lokasi Terpilih / Waypoint / Teleport (128px)
        var selCard = CreateSubCard(sideGo.transform, "SelectedTargetCard", new Vector2(0f, -70f), new Vector2(422f, 128f));
        selectedTitleText = CreateText(selCard.transform, "SelectedTitle", "Desa Eldara",
            new Vector2(14f, -10f), new Vector2(394f, 24f), 16.5f, FontStyles.Bold, GoldCol,
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        selectedDetailText = CreateText(selCard.transform, "SelectedDetail", "Alun-Alun Utama  |  (0, -6)",
            new Vector2(14f, -36f), new Vector2(394f, 36f), 13f, FontStyles.Normal, new Color(0.80f, 0.87f, 0.96f, 0.94f),
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        selectedDetailText.textWrappingMode = TextWrappingModes.Normal;

        waypointToggleBtn = CreateStyledButton(selCard.transform, "Btn_SetWaypoint", "Pasang Waypoint",
            new Vector2(14f, -80f), new Vector2(192f, 36f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Color(0.70f, 0.46f, 0.14f, 0.96f), Color.white, 13.5f, OnClickWaypointToggle);
        waypointToggleBtnText = waypointToggleBtn.GetComponentInChildren<TextMeshProUGUI>();

        teleportBtn = CreateStyledButton(selCard.transform, "Btn_Teleport", "Teleport ke Sini",
            new Vector2(216f, -80f), new Vector2(192f, 36f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Color(0.14f, 0.48f, 0.30f, 0.96f), Color.white, 13.5f, TeleportToSelected);
        teleportBtnText = teleportBtn.GetComponentInChildren<TextMeshProUGUI>();
        teleportBtnBg   = teleportBtn.GetComponent<Image>();

        // 3. Daftar Lokasi Penting & Bioma (372px — muat ~6-7 item rapat & rapi!)
        var listCard = CreateSubCard(sideGo.transform, "PoiDirectoryCard", new Vector2(0f, -206f), new Vector2(422f, 372f));
        CreateText(listCard.transform, "DirHeader", "LOKASI PENTING & BIOMA (KLIK UNTUK FOKUS)",
            new Vector2(14f, -10f), new Vector2(394f, 20f), 12.5f, FontStyles.Bold, GoldCol,
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

        var scrollGo = new GameObject("PoiScroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(RectMask2D));
        scrollGo.transform.SetParent(listCard.transform, false);
        var scRt = scrollGo.GetComponent<RectTransform>();
        scRt.anchorMin = Vector2.zero; scRt.anchorMax = Vector2.one;
        scRt.offsetMin = new Vector2(10f, 10f); scRt.offsetMax = new Vector2(-10f, -34f);
        scrollGo.GetComponent<Image>().color = new Color(0.03f, 0.045f, 0.085f, 0.70f);

        var listContentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        listContentGo.transform.SetParent(scrollGo.transform, false);
        var lcRt = listContentGo.GetComponent<RectTransform>();
        lcRt.anchorMin = new Vector2(0f, 1f); lcRt.anchorMax = new Vector2(1f, 1f);
        lcRt.pivot = new Vector2(0.5f, 1f);
        lcRt.anchoredPosition = Vector2.zero;
        lcRt.sizeDelta = new Vector2(0f, 0f);

        var vlg = listContentGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 5f;
        vlg.padding = new RectOffset(6, 6, 6, 6);
        vlg.childControlWidth = true;
        vlg.childControlHeight = true; // Kunci agar tinggi baris mengikuti LayoutElement.preferredHeight (46px)!
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = listContentGo.GetComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.content = lcRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 32f;
        poiListContent = listContentGo.transform;

        // 4. Filter Layer & Pengaturan Minimap (124px)
        var filterCard = CreateSubCard(sideGo.transform, "FilterSettingsCard", new Vector2(0f, -586f), new Vector2(422f, 124f));
        CreateText(filterCard.transform, "FilterHeader", "LAYER PETA & PENGATURAN MINIMAP",
            new Vector2(14f, -10f), new Vector2(394f, 20f), 12.5f, FontStyles.Bold, GoldCol,
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

        chipLandmark = CreateToggleChip(filterCard.transform, "Tgl_Landmark", new Vector2(14f, -36f),  new Vector2(126f, 34f), () => { showLandmarks = !showLandmarks; SavePrefs(); RefreshFilterButtonsUI(); });
        chipPortal   = CreateToggleChip(filterCard.transform, "Tgl_Portal",   new Vector2(148f, -36f), new Vector2(126f, 34f), () => { showPortals = !showPortals;     SavePrefs(); RefreshFilterButtonsUI(); });
        chipNpc      = CreateToggleChip(filterCard.transform, "Tgl_Npc",      new Vector2(282f, -36f), new Vector2(126f, 34f), () => { showNpcs = !showNpcs;           SavePrefs(); RefreshFilterButtonsUI(); });

        chipMinimap  = CreateToggleChip(filterCard.transform, "Tgl_Minimap",  new Vector2(14f, -78f),  new Vector2(192f, 34f), () => { showMinimap = !showMinimap;     SavePrefs(); RefreshFilterButtonsUI(); });
        chipRotate   = CreateToggleChip(filterCard.transform, "Tgl_Rotate",   new Vector2(216f, -78f), new Vector2(192f, 34f), () => { rotateMinimap = !rotateMinimap; SavePrefs(); RefreshFilterButtonsUI(); });

        // 5. Legenda Warna Bioma (64px)
        var legCard = CreateSubCard(sideGo.transform, "BiomeLegendCard", new Vector2(0f, -718f), new Vector2(422f, 64f));
        BuildBiomeLegend(legCard.transform);

        fullMapWindowGo.SetActive(false);
    }

    private void BuildBiomeLegend(Transform parent)
    {
        (string name, Color col)[] items =
        {
            ("Desa",   new Color(0.56f, 0.77f, 0.42f)),
            ("Jungle", new Color(0.22f, 0.62f, 0.26f)),
            ("Sakura", new Color(0.92f, 0.58f, 0.76f)),
            ("Gurun",  new Color(0.92f, 0.78f, 0.45f)),
            ("Ocean",  new Color(0.14f, 0.50f, 0.68f)),
            ("Pucat",  new Color(0.50f, 0.55f, 0.58f)),
        };

        for (int i = 0; i < items.Length; i++)
        {
            int col = i % 3;
            int row = i / 3;
            float x = 16f + col * 134f;
            float y = -12f - row * 23f;

            var sw = new GameObject("Swatch_" + i, typeof(RectTransform), typeof(Image));
            sw.transform.SetParent(parent, false);
            var sRt = sw.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f); sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 1f);
            sRt.anchoredPosition = new Vector2(x, y - 2f);
            sRt.sizeDelta = new Vector2(13f, 13f);
            var img = sw.GetComponent<Image>();
            img.sprite = EldaraItemIconFactory.GetCircleSprite();
            img.color = items[i].col;
            img.raycastTarget = false;

            CreateText(parent, "LegTxt_" + i, items[i].name,
                new Vector2(x + 20f, y), new Vector2(106f, 18f), 13f, FontStyles.Bold, new Color(0.88f, 0.92f, 0.98f, 0.95f),
                TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        }
    }

    private void RebuildMarkerWidgets()
    {
        for (int i = 0; i < minimapMarkers.Count; i++)
            if (minimapMarkers[i].root != null) Destroy(minimapMarkers[i].root);
        minimapMarkers.Clear();

        for (int i = 0; i < fullMapMarkers.Count; i++)
            if (fullMapMarkers[i].root != null) Destroy(fullMapMarkers[i].root);
        fullMapMarkers.Clear();

        Transform miniLayer = minimapViewportRt != null ? minimapViewportRt.Find("MinimapMarkerLayer") : null;
        Transform fullLayer = fullMapContentRt != null ? fullMapContentRt.Find("FullMapMarkerLayer") : null;

        for (int i = 0; i < pois.Count; i++)
        {
            var poi = pois[i];
            Sprite sp = poi.category == MarkerCategory.Portal
                ? EldaraWorldMapGenerator.GetPortalRingSprite()
                : (poi.category == MarkerCategory.Landmark
                    ? EldaraWorldMapGenerator.GetStarMarkerSprite()
                    : EldaraWorldMapGenerator.GetMarkerDotSprite());

            if (miniLayer != null)
            {
                var mGo = new GameObject("MiniMarker_" + poi.id, typeof(RectTransform), typeof(Image));
                mGo.transform.SetParent(miniLayer, false);
                var mRt = mGo.GetComponent<RectTransform>();
                float sz = poi.category == MarkerCategory.Landmark ? 11f : (poi.category == MarkerCategory.Portal ? 12f : 7f);
                SetCenter(mRt, Vector2.zero, new Vector2(sz, sz));
                var img = mGo.GetComponent<Image>();
                img.sprite = sp;
                img.color = poi.category == MarkerCategory.Portal ? Color.white : poi.color;
                img.raycastTarget = false;
                minimapMarkers.Add(new MarkerWidget { root = mGo, rt = mRt, icon = img, poiIndex = i });
            }

            if (fullLayer != null)
            {
                int capturedIdx = i;
                var fGo = new GameObject("FullMarker_" + poi.id, typeof(RectTransform), typeof(Image), typeof(Button));
                fGo.transform.SetParent(fullLayer, false);
                var fRt = fGo.GetComponent<RectTransform>();
                float sz = poi.category == MarkerCategory.Landmark ? 20f : (poi.category == MarkerCategory.Portal ? 20f : 11f);
                SetCenter(fRt, Vector2.zero, new Vector2(sz, sz));
                var img = fGo.GetComponent<Image>();
                img.sprite = sp;
                img.color = poi.category == MarkerCategory.Portal ? Color.white : poi.color;

                var btn = fGo.GetComponent<Button>();
                btn.targetGraphic = img;
                var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
                btn.onClick.AddListener(() =>
                {
                    if (capturedIdx >= 0 && capturedIdx < pois.Count)
                        SelectLocation(pois[capturedIdx].label, pois[capturedIdx].subtitle, pois[capturedIdx].worldXZ);
                });

                // Pil label kaca gelap rapi di bawah ikon agar terbaca super tajam!
                float pillW = Mathf.Clamp(poi.label.Length * 7.6f + 18f, 86f, 168f);
                Color borderCol = new Color(poi.color.r, poi.color.g, poi.color.b, 0.55f);
                var pillGo = CreateLabelPill(fGo.transform, "LblPill", new Vector2(0f, -21f), new Vector2(pillW, 21f),
                    borderCol, out TextMeshProUGUI lbl, poi.category == MarkerCategory.Landmark ? 12f : 11f, Color.white);
                lbl.text = poi.label;

                fullMapMarkers.Add(new MarkerWidget { root = fGo, rt = fRt, icon = img, labelPill = pillGo, label = lbl, button = btn, poiIndex = i });
            }
        }
    }

    private void RebuildPoiDirectoryList()
    {
        if (poiListContent == null) return;
        for (int i = poiListContent.childCount - 1; i >= 0; i--)
            Destroy(poiListContent.GetChild(i).gameObject);

        Vector2 pXZ = playerTransform != null ? new Vector2(playerTransform.position.x, playerTransform.position.z) : Vector2.zero;

        for (int i = 0; i < pois.Count; i++)
        {
            var poi = pois[i];
            if (poi.category == MarkerCategory.Npc) continue;

            var rowGo = new GameObject("PoiRow_" + poi.id, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            rowGo.transform.SetParent(poiListContent, false);
            var rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, 46f);

            var le = rowGo.GetComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 46f;
            le.flexibleHeight = 0f;

            var bg = rowGo.GetComponent<Image>();
            bg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(10, withTopGloss: false, withBorder: true,
                borderCol: new Color(poi.color.r, poi.color.g, poi.color.b, 0.42f));
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.088f, 0.120f, 0.195f, 0.94f);

            var btn = rowGo.GetComponent<Button>();
            btn.targetGraphic = bg;
            ApplyButtonHoverColors(btn, bg.color);
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
            var capturedPoi = poi;
            btn.onClick.AddListener(() => FocusOnPoi(capturedPoi));

            var dotGo = new GameObject("Dot", typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(rowGo.transform, false);
            var dRt = dotGo.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0.5f); dRt.anchorMax = new Vector2(0f, 0.5f);
            dRt.pivot = new Vector2(0.5f, 0.5f);
            dRt.anchoredPosition = new Vector2(18f, 0f);
            dRt.sizeDelta = new Vector2(16f, 16f);
            var dImg = dotGo.GetComponent<Image>();
            dImg.sprite = poi.category == MarkerCategory.Portal ? EldaraWorldMapGenerator.GetPortalRingSprite() : EldaraWorldMapGenerator.GetStarMarkerSprite();
            dImg.color = poi.category == MarkerCategory.Portal ? Color.white : poi.color;
            dImg.raycastTarget = false;

            CreateText(rowGo.transform, "Name", poi.label,
                new Vector2(34f, -5f), new Vector2(268f, 19f), 13.5f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

            CreateText(rowGo.transform, "Coords", $"({Mathf.RoundToInt(poi.worldXZ.x)}, {Mathf.RoundToInt(poi.worldXZ.y)})  |  {poi.subtitle}",
                new Vector2(34f, -24f), new Vector2(276f, 16f), 11.2f, FontStyles.Normal, new Color(0.70f, 0.79f, 0.90f, 0.92f),
                TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

            int dist = Mathf.RoundToInt(Vector2.Distance(pXZ, poi.worldXZ));
            CreateText(rowGo.transform, "Dist", $"{dist}m",
                new Vector2(-12f, 0f), new Vector2(68f, 36f), 13.5f, FontStyles.Bold, GoldCol,
                TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
        }
    }

    private void OnClickWaypointToggle()
    {
        if (hasSelectedPoi)
        {
            bool sameAsWp = hasWaypoint && Vector2.Distance(waypointXZ, selectedXZ) < 4f;
            if (sameAsWp) ClearWaypoint();
            else SetWaypoint(selectedXZ, selectedLabel, showToast: true);
        }
        else if (hasWaypoint)
        {
            ClearWaypoint();
        }
        else
        {
            SetWaypoint(fullMapCenterXZ, "Titik Peta", showToast: true);
        }
    }

    private void RefreshSelectedInfoCard()
    {
        Vector2 pXZ = playerTransform != null ? new Vector2(playerTransform.position.x, playerTransform.position.z) : Vector2.zero;
        Vector2 target = hasSelectedPoi ? selectedXZ : (hasWaypoint ? waypointXZ : new Vector2(0f, -6f));
        string title = hasSelectedPoi ? selectedLabel : (hasWaypoint ? waypointName : "Desa Eldara");
        string sub = hasSelectedPoi ? selectedSub : (hasWaypoint ? "Penanda Tujuan Aktif" : "Alun-Alun Utama");
        int dist = Mathf.RoundToInt(Vector2.Distance(pXZ, target));

        if (selectedTitleText != null) selectedTitleText.text = title;
        if (selectedDetailText != null)
            selectedDetailText.text = $"{sub}\nKoordinat: X {Mathf.RoundToInt(target.x)}, Z {Mathf.RoundToInt(target.y)}   |   Jarak {dist}m";

        if (waypointToggleBtnText != null)
        {
            bool sameAsWp = hasWaypoint && Vector2.Distance(waypointXZ, target) < 4f;
            waypointToggleBtnText.text = sameAsWp ? "Hapus Waypoint" : "Pasang Waypoint";
        }
        RefreshTeleportButtonState();
    }

    private void RefreshTeleportButtonState()
    {
        bool cheatOn = EldaraCommandProcessor.AreCheatsActive;
        if (teleportBtnText != null)
            teleportBtnText.text = cheatOn ? "Teleport ke Sini" : "Teleport (Cheat)";
        if (teleportBtnBg != null)
            teleportBtnBg.color = cheatOn ? new Color(0.14f, 0.48f, 0.30f, 0.96f) : new Color(0.22f, 0.24f, 0.30f, 0.85f);
    }

    private void RefreshFilterButtonsUI()
    {
        ApplyChipVisual(chipLandmark, "Landmark", showLandmarks);
        ApplyChipVisual(chipPortal,   "Portal",   showPortals);
        ApplyChipVisual(chipNpc,      "NPC",      showNpcs);
        ApplyChipVisual(chipMinimap,  showMinimap ? "Minimap: AKTIF" : "Minimap: MATI", showMinimap);
        ApplyChipVisual(chipRotate,   rotateMinimap ? "Arah: IKUTI KAMERA" : "Arah: UTARA TETAP", rotateMinimap);
    }

    private void UpdateHeaderSceneInfo()
    {
        if (fullHeaderSubtitle == null) return;
        fullHeaderSubtitle.text = isSampleWorld
            ? "Dunia Terbuka Desa Eldara (1800m × 1800m)   |   Klik Kanan pasang Waypoint   |   Seret & Scroll untuk Zoom"
            : $"Area {activeSceneName}   |   Klik Kanan pasang Waypoint   |   Seret & Scroll untuk Zoom";
    }

    private void FitFullMapWindowToCanvas()
    {
        if (fullMapWindowRt == null || fullMapCanvasGo == null) return;
        var cRt = fullMapCanvasGo.GetComponent<RectTransform>();
        if (cRt == null || cRt.rect.width <= 10f || cRt.rect.height <= 10f) return;

        float sx = (cRt.rect.width  * 0.95f) / FullWindowW;
        float sy = (cRt.rect.height * 0.93f) / FullWindowH;
        float fit = Mathf.Clamp(Mathf.Min(sx, sy), 0.55f, 1.0f);
        fullMapWindowRt.localScale = new Vector3(fit, fit, 1f);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  HELPER UI
    // ═══════════════════════════════════════════════════════════════════════
    private static void SetCenter(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static GameObject CreateSubCard(Transform parent, string name, Vector2 topLeftPos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = topLeftPos;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.88f, 0.74f, 0.42f, 0.36f));
        img.type = Image.Type.Sliced;
        img.color = SubCardCol;
        return go;
    }

    private static GameObject CreateLabelPill(
        Transform parent, string name, Vector2 pos, Vector2 size, Color borderCol,
        out TextMeshProUGUI txt, float fontSize, Color txtCol)
    {
        var pillGo = new GameObject(name, typeof(RectTransform), typeof(Image));
        pillGo.transform.SetParent(parent, false);
        SetCenter(pillGo.GetComponent<RectTransform>(), pos, size);
        var bg = pillGo.GetComponent<Image>();
        bg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(8, false, true, borderCol);
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.04f, 0.06f, 0.11f, 0.84f);
        bg.raycastTarget = false;

        txt = CreateText(pillGo.transform, "Txt", "", Vector2.zero, size, fontSize, FontStyles.Bold, txtCol,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        txt.rectTransform.anchorMin = Vector2.zero; txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(6f, 1f); txt.rectTransform.offsetMax = new Vector2(-6f, -1f);
        return pillGo;
    }

    private static TextMeshProUGUI CreateText(
        Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color color, TextAlignmentOptions align,
        Vector2 anchor, Vector2 pivot)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: true, useOutline: false);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    private static void ApplyButtonHoverColors(Button btn, Color baseCol)
    {
        var cb = btn.colors;
        cb.normalColor      = Color.white;
        cb.highlightedColor = new Color(1.16f, 1.16f, 1.12f, 1f);
        cb.pressedColor     = new Color(0.82f, 0.84f, 0.88f, 1f);
        cb.selectedColor    = Color.white;
        cb.fadeDuration     = 0.08f;
        btn.colors = cb;
    }

    private static Button CreateStyledButton(
        Transform parent, string name, string label, Vector2 pos, Vector2 size,
        Vector2 anchor, Vector2 pivot, Color bgCol, Color txtCol, float fontSize,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(10, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.94f, 0.80f, 0.44f, 0.48f));
        img.type = Image.Type.Sliced;
        img.color = bgCol;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ApplyButtonHoverColors(btn, bgCol);
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        btn.onClick.AddListener(onClick);

        var t = CreateText(go.transform, "Label", label, Vector2.zero, size, fontSize, FontStyles.Bold, txtCol,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(6f, 2f); t.rectTransform.offsetMax = new Vector2(-6f, -2f);
        return btn;
    }

    private static FilterChipRef CreateToggleChip(
        Transform parent, string name, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var bg = go.GetComponent<Image>();
        bg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(10, false, true, new Color(0.92f, 0.78f, 0.44f, 0.40f));
        bg.type = Image.Type.Sliced;
        bg.color = ToggleOnBg;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = bg;
        ApplyButtonHoverColors(btn, ToggleOnBg);
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        btn.onClick.AddListener(onClick);

        // Titik lampu indikator status (pengganti simbol Unicode yang bisa jadi kotak)
        var dotGo = new GameObject("StatusDot", typeof(RectTransform), typeof(Image));
        dotGo.transform.SetParent(go.transform, false);
        var dRt = dotGo.GetComponent<RectTransform>();
        dRt.anchorMin = new Vector2(0f, 0.5f); dRt.anchorMax = new Vector2(0f, 0.5f);
        dRt.pivot = new Vector2(0.5f, 0.5f);
        dRt.anchoredPosition = new Vector2(14f, 0f);
        dRt.sizeDelta = new Vector2(9f, 9f);
        var dotImg = dotGo.GetComponent<Image>();
        dotImg.sprite = EldaraItemIconFactory.GetCircleSprite();
        dotImg.color = DotOnCol;
        dotImg.raycastTarget = false;

        var txt = CreateText(go.transform, "ChipLabel", "",
            new Vector2(25f, 0f), new Vector2(size.x - 30f, size.y), 12.5f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));

        return new FilterChipRef { bg = bg, dot = dotImg, text = txt };
    }

    private static void ApplyChipVisual(FilterChipRef chip, string label, bool active)
    {
        if (chip.bg   != null) chip.bg.color   = active ? ToggleOnBg : ToggleOffBg;
        if (chip.dot  != null) chip.dot.color  = active ? DotOnCol : DotOffCol;
        if (chip.text != null)
        {
            chip.text.text  = label;
            chip.text.color = active ? Color.white : new Color(0.70f, 0.76f, 0.85f, 0.90f);
        }
    }

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }

    private class MapViewportInteractHandler : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler, IPointerClickHandler
    {
        public EldaraWorldMapUI owner;

        public void OnPointerDown(PointerEventData eventData) => owner?.HandleMapPointerDown(eventData);
        public void OnPointerUp(PointerEventData eventData)   => owner?.HandleMapPointerUp(eventData);
        public void OnDrag(PointerEventData eventData)        => owner?.HandleMapDrag(eventData);
        public void OnScroll(PointerEventData eventData)      => owner?.HandleMapScroll(eventData);
        public void OnPointerClick(PointerEventData eventData)=> owner?.HandleMapClick(eventData);
    }
}
