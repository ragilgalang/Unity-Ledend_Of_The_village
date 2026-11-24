using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Sistem Antarmuka Tas Petualang (Backpack & Inventory UI) Legenda Desa Eldara.
/// - Terbuka / tertutup dengan tombol [I] atau [TAB].
/// - Mendukung 24 slot penyimpanan dengan filter kategori (Semua, Bahan, Konsumsi, Khusus).
/// - Inspektur detail item dengan tombol [Gunakan] (pemulihan HP) dan [Buang] (drop ke dunia 3D).
/// - Notifikasi mengambang (Floating Toast) saat memanen/mengambil dan mengonsumsi item.
/// - Otomatis terpasang di semua scene gameplay.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    [Header("Status")]
    [SerializeField] private bool isOpen = false;
    public bool IsOpen => isOpen;

    private ItemCategory currentCategory = ItemCategory.Semua;
    private string selectedItemId = null;

    // Komponen UI Utama
    private GameObject canvasGo;
    private GameObject windowRoot;
    private GameObject dimmer;
    private GameObject slotContainer;
    private Text capacityText;

    // Panel Detail & Aksi
    private GameObject detailPanel;
    private Image detailIcon;
    private Text detailIconSymbol;
    private Text detailNameText;
    private Text detailCategoryText;
    private Text detailCountText;
    private Text detailDescText;
    private Text detailEffectText;
    private Button useBtn;
    private Text useBtnText;
    private Button dropBtn;

    // Filter Tab Buttons
    private readonly List<(ItemCategory category, Button btn, Text text)> tabButtons = new();

    // 24 Slot UI Cache
    private readonly List<InventorySlotUI> slots = new();

    // Floating Toast Notification
    private GameObject toastRoot;
    private Text toastText;
    private CanvasGroup toastGroup;
    private float toastTimer = 0f;

    // Styling
    private Font uiFont;
    private readonly Color goldColor    = new Color(0.96f, 0.80f, 0.40f, 1f);
    private readonly Color cardColor    = new Color(0.05f, 0.07f, 0.12f, 0.96f);
    private readonly Color slotBgColor  = new Color(0.08f, 0.11f, 0.18f, 0.95f);
    private readonly Color activeTabCol = new Color(0.96f, 0.80f, 0.40f, 0.95f);
    private readonly Color inactTabCol  = new Color(0.10f, 0.14f, 0.22f, 0.95f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "MainMenu")
            {
                if (Instance != null)
                {
                    Instance.SetOpen(false);
                    if (Instance.canvasGo != null)
                    {
                        var cv = Instance.canvasGo.GetComponent<Canvas>();
                        if (cv) cv.enabled = false;
                        Instance.canvasGo.SetActive(false);
                    }
                }
            }
            else
            {
                var ui = EnsureExists();
                if (ui != null)
                {
                    ui.OnGameplaySceneLoaded();
                }
            }
        };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "MainMenu") return;

        var ui = EnsureExists();
        if (ui != null)
        {
            ui.OnGameplaySceneLoaded();
        }
    }

    public static InventoryUI EnsureExists()
    {
        if (Instance != null) return Instance;

        var existing = FindFirstObjectByType<InventoryUI>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var go = new GameObject("InventoryUIController");
        DontDestroyOnLoad(go);
        var comp = go.AddComponent<InventoryUI>();
        return comp;
    }

    public void OnGameplaySceneLoaded()
    {
        SetOpen(false);
        if (canvasGo != null)
        {
            canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }
        else
        {
            BuildUI();
        }
        EnsureEventSystem();
        if (Inventory.Instance != null)
        {
            Inventory.Instance.OnChanged -= RefreshUI;
            Inventory.Instance.OnChanged += RefreshUI;
            RefreshUI();
        }
    }

    public static void ShowToast(string message)
    {
        var ui = EnsureExists();
        if (ui != null)
        {
            ui.TriggerToast(message);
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

        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!uiFont) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        EnsureEventSystem();
        BuildUI();
    }

    private void Start()
    {
        if (Inventory.Instance != null)
        {
            Inventory.Instance.OnChanged += RefreshUI;
        }
        SetOpen(false);
    }

    private void OnDestroy()
    {
        if (Inventory.Instance != null)
        {
            Inventory.Instance.OnChanged -= RefreshUI;
        }
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (isOpen) SetOpen(false);
            if (canvasGo != null && canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        // Jangan izinkan buka inventory saat Pause Menu aktif
        if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused)
        {
            if (isOpen) SetOpen(false);
            return;
        }

        var kb = Keyboard.current;
        bool togglePressed = false;
        bool closePressed = false;

        if (kb != null)
        {
            togglePressed = kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame;
            closePressed  = kb.escapeKey.wasPressedThisFrame;
        }
        else
        {
            togglePressed = Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab);
            closePressed  = Input.GetKeyDown(KeyCode.Escape);
        }

        if (togglePressed)
        {
            SetOpen(!isOpen);
        }
        else if (closePressed && isOpen)
        {
            SetOpen(false);
        }

        // Animasi fade out untuk Floating Toast Notification
        if (toastTimer > 0f)
        {
            toastTimer -= Time.unscaledDeltaTime;
            if (toastGroup != null)
            {
                toastGroup.alpha = Mathf.Clamp01(toastTimer / 0.5f);
                if (toastTimer <= 0f) toastRoot.SetActive(false);
            }
        }
    }

    public void Toggle() => SetOpen(!isOpen);

    public void Close() => SetOpen(false);

    public void SetOpen(bool open)
    {
        isOpen = open;
        if (canvasGo != null)
        {
            if (!canvasGo.activeSelf) canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv && !cv.enabled) cv.enabled = true;
        }
        if (windowRoot != null) windowRoot.SetActive(isOpen);
        if (dimmer != null) dimmer.SetActive(isOpen);

        Time.timeScale = isOpen ? 0f : 1f;

        Cursor.lockState = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible   = isOpen;

        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) player.inputLocked = isOpen;

        if (isOpen)
        {
            RefreshUI();
        }
    }

    public void TriggerToast(string msg)
    {
        if (toastRoot == null || toastText == null) return;
        toastText.text = msg;
        toastRoot.SetActive(true);
        if (toastGroup != null) toastGroup.alpha = 1f;
        toastTimer = 2.8f;
    }

    public void SelectCategory(ItemCategory cat)
    {
        currentCategory = cat;
        UpdateTabButtonsUI();
        RefreshUI();
    }

    public void SelectItem(string itemId)
    {
        selectedItemId = itemId;
        UpdateDetailInspector();
        RefreshSlotSelectionHighlight();
    }

    public void UseSelectedItem()
    {
        if (string.IsNullOrEmpty(selectedItemId) || Inventory.Instance == null) return;

        bool used = Inventory.Instance.UseItem(selectedItemId);
        if (used)
        {
            if (!Inventory.Instance.Has(selectedItemId, 1))
            {
                selectedItemId = null;
            }
            RefreshUI();
        }
    }

    public void DropSelectedItem()
    {
        if (string.IsNullOrEmpty(selectedItemId) || Inventory.Instance == null) return;

        bool dropped = Inventory.Instance.DropItem(selectedItemId, 1);
        if (dropped)
        {
            if (!Inventory.Instance.Has(selectedItemId, 1))
            {
                selectedItemId = null;
            }
            RefreshUI();
        }
    }

    public void RefreshUI()
    {
        if (Inventory.Instance == null) return;

        var snapshot = Inventory.Instance.Snapshot();
        var displayItems = new List<(ItemData def, int count)>();

        foreach (var kv in snapshot)
        {
            if (kv.Value <= 0) continue;
            var def = ItemDatabase.Get(kv.Key);
            if (def == null) continue;

            if (currentCategory == ItemCategory.Semua || def.category == currentCategory)
            {
                displayItems.Add((def, kv.Value));
            }
        }

        // Perbarui teks kapasitas
        if (capacityText != null)
        {
            capacityText.text = $"Kapasitas: <color=#FFD700>{snapshot.Count}</color> / 24 Slot";
        }

        // Tampilkan ke 24 slot grid
        for (int i = 0; i < slots.Count; i++)
        {
            if (i < displayItems.Count)
            {
                slots[i].SetItem(displayItems[i].def, displayItems[i].count, displayItems[i].def.id == selectedItemId);
            }
            else
            {
                slots[i].SetEmpty();
            }
        }

        // Jika item yang dipilih sudah tidak ada, pilih item pertama jika tersedia
        if (!string.IsNullOrEmpty(selectedItemId) && !Inventory.Instance.Has(selectedItemId, 1))
        {
            selectedItemId = null;
        }

        if (string.IsNullOrEmpty(selectedItemId) && displayItems.Count > 0)
        {
            selectedItemId = displayItems[0].def.id;
        }

        UpdateDetailInspector();
        RefreshSlotSelectionHighlight();
    }

    private void RefreshSlotSelectionHighlight()
    {
        foreach (var s in slots)
        {
            s.SetSelected(s.CurrentItem != null && s.CurrentItem.id == selectedItemId);
        }
    }

    private void UpdateDetailInspector()
    {
        if (string.IsNullOrEmpty(selectedItemId) || Inventory.Instance == null || !Inventory.Instance.Has(selectedItemId, 1))
        {
            // Tidak ada item yang dipilih
            if (detailIcon != null) detailIcon.color = Color.clear;
            if (detailIconSymbol != null) detailIconSymbol.text = "";
            if (detailNameText != null) detailNameText.text = "Pilih Item";
            if (detailCategoryText != null) detailCategoryText.text = "-";
            if (detailCountText != null) detailCountText.text = "";
            if (detailDescText != null) detailDescText.text = "Klik salah satu slot di tas untuk melihat informasi, khasiat, dan tindakan.";
            if (detailEffectText != null) detailEffectText.text = "";
            if (useBtn != null) useBtn.interactable = false;
            if (useBtnText != null) useBtnText.text = "Gunakan";
            if (dropBtn != null) dropBtn.interactable = false;
            return;
        }

        var def = ItemDatabase.Get(selectedItemId);
        int count = Inventory.Instance.Count(selectedItemId);

        if (detailIcon != null)
        {
            detailIcon.sprite = def.GetSprite();
            detailIcon.color = Color.white;
        }
        if (detailIconSymbol != null) detailIconSymbol.text = def.iconSymbol;
        if (detailNameText != null) detailNameText.text = def.name;
        if (detailCategoryText != null)
        {
            string catLabel = def.category switch
            {
                ItemCategory.Bahan => "<color=#55DDFF>[ BAHAN BANGUNAN ]</color>",
                ItemCategory.Konsumsi => "<color=#00FF88>[ KONSUMSI / OBAT ]</color>",
                ItemCategory.Peralatan => "<color=#FFB844>[ PERALATAN / SENJATA ]</color>",
                ItemCategory.Khusus => "<color=#DD77FF>[ ITEM MISI KHUSUS ]</color>",
                _ => "[ UMUM ]"
            };
            detailCategoryText.text = catLabel;
        }
        if (detailCountText != null)
        {
            detailCountText.text = $"Tersimpan: <color=#FFD700>{count}</color> buah (Maks {def.maxStack})";
        }
        if (detailDescText != null)
        {
            detailDescText.text = def.description;
        }
        if (detailEffectText != null)
        {
            if (def.isUsable && def.healAmount > 0f)
            {
                detailEffectText.text = $"❤️ Khasiat: Memulihkan <color=#00FF88>+{def.healAmount:F0} HP</color> Darah Pemain.";
            }
            else if (def.category == ItemCategory.Bahan)
            {
                detailEffectText.text = "🔨 Kegunaan: Bahan konstruksi benteng, kerajinan, dan perbaikan desa.";
            }
            else if (def.category == ItemCategory.Khusus)
            {
                detailEffectText.text = "⭐ Kegunaan: Dibutuhkan untuk penyelesaian misi utama desa.";
            }
            else
            {
                detailEffectText.text = "";
            }
        }

        if (useBtn != null)
        {
            useBtn.interactable = def.isUsable;
        }
        if (useBtnText != null)
        {
            useBtnText.text = def.isUsable ? "Gunakan (Makan/Minum)" : "Tidak Dapat Dikonsumsi";
        }
        if (dropBtn != null)
        {
            dropBtn.interactable = true;
        }
    }

    private void UpdateTabButtonsUI()
    {
        foreach (var (cat, btn, txt) in tabButtons)
        {
            bool active = cat == currentCategory;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? activeTabCol : inactTabCol;
            if (txt != null) txt.color = active ? Color.black : goldColor;
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  PEMBUATAN HIERARKI UI PROSEDURAL (CANVAS & PANELS)
    // ─────────────────────────────────────────────────────────────────────

    private void BuildUI()
    {
        // 1. Root Canvas
        canvasGo = new GameObject("InventoryCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95; // Tepat di bawah PauseMenu (100)

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 2. Dimmer Background
        dimmer = MakePanel(canvasGo, "Dimmer", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2500, 1500), new Color(0, 0, 0, 0.55f));
        var dimBtn = dimmer.AddComponent<Button>();
        dimBtn.onClick.AddListener(Close);

        // 3. Main Window Card (760 x 510)
        windowRoot = MakePanel(canvasGo, "InventoryWindowCard", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 510), cardColor);
        AddOutline(windowRoot, goldColor, 2);

        // A. Header Bar
        var headerBar = MakePanel(windowRoot, "HeaderBar", new Vector2(0.5f, 1f), new Vector2(0, -32), new Vector2(720, 48), new Color(0.08f, 0.12f, 0.20f, 0.95f));
        AddOutline(headerBar, goldColor, 1);

        var titleTxt = MakeText(headerBar, "TitleText", "TAS PETUALANG ELDARA", 20, FontStyle.Bold, goldColor, TextAnchor.MiddleLeft);
        titleTxt.rectTransform.anchoredPosition = new Vector2(18, 0);

        var subTxt = MakeText(headerBar, "SubText", "[I / TAB] Tutup", 13, FontStyle.Italic, new Color(0.8f, 0.8f, 0.8f, 0.8f), TextAnchor.MiddleRight);
        subTxt.rectTransform.anchoredPosition = new Vector2(-54, 0);

        var closeBtnGo = MakePanel(headerBar, "CloseBtn", new Vector2(1f, 0.5f), new Vector2(-18, 0), new Vector2(30, 30), new Color(0.85f, 0.25f, 0.25f, 0.95f));
        var closeBtn = closeBtnGo.AddComponent<Button>();
        closeBtn.onClick.AddListener(Close);
        var closeX = MakeText(closeBtnGo, "X", "X", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

        // B. Tab Kategori
        var tabRow = MakePanel(windowRoot, "CategoryTabRow", new Vector2(0.5f, 1f), new Vector2(0, -82), new Vector2(720, 36), Color.clear);
        ItemCategory[] cats = { ItemCategory.Semua, ItemCategory.Bahan, ItemCategory.Konsumsi, ItemCategory.Khusus };
        string[] catNames = { "Semua Item", "Bahan & Material", "Makanan & Ramuan", "Item Misi Khusus" };

        float tabW = 720f / cats.Length - 6f;
        for (int i = 0; i < cats.Length; i++)
        {
            var cat = cats[i];
            float posX = -360f + (tabW * 0.5f) + i * (tabW + 6f) + 3f;
            var tabBtnGo = MakePanel(tabRow, $"Tab_{cat}", new Vector2(0.5f, 0.5f), new Vector2(posX, 0), new Vector2(tabW, 32), inactTabCol);
            AddOutline(tabBtnGo, goldColor, 1);
            var tabBtn = tabBtnGo.AddComponent<Button>();
            var tabTxt = MakeText(tabBtnGo, "Label", catNames[i], 13, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);
            tabBtn.onClick.AddListener(() => SelectCategory(cat));
            tabButtons.Add((cat, tabBtn, tabTxt));
        }
        UpdateTabButtonsUI();

        // C. Left Pane: Slot Grid (24 Slots)
        var leftPane = MakePanel(windowRoot, "LeftSlotPane", new Vector2(0f, 0f), new Vector2(235, 185), new Vector2(430, 330), Color.clear);

        var capGo = MakePanel(leftPane, "CapPanel", new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(420, 24), Color.clear);
        capacityText = MakeText(capGo, "CapText", "Kapasitas: 0 / 24 Slot", 13, FontStyle.Normal, goldColor, TextAnchor.MiddleLeft);

        slotContainer = MakePanel(leftPane, "GridContainer", new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(420, 280), Color.clear);

        // 24 Slot (4 baris x 6 kolom)
        slots.Clear();
        int cols = 6;
        int rows = 4;
        float slotSize = 62f;
        float gap = 8f;
        float startX = -((cols - 1) * (slotSize + gap)) * 0.5f;
        float startY = ((rows - 1) * (slotSize + gap)) * 0.5f;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                int index = r * cols + c;
                float sx = startX + c * (slotSize + gap);
                float sy = startY - r * (slotSize + gap);

                var slotGo = MakePanel(slotContainer, $"Slot_{index}", new Vector2(0.5f, 0.5f), new Vector2(sx, sy), new Vector2(slotSize, slotSize), slotBgColor);
                var slotComp = slotGo.AddComponent<InventorySlotUI>();
                slotComp.Initialize(this, index, uiFont);
                slots.Add(slotComp);
            }
        }

        // D. Right Pane: Detail & Action Inspector Card
        detailPanel = MakePanel(windowRoot, "RightDetailPane", new Vector2(1f, 0f), new Vector2(-155, 185), new Vector2(270, 330), new Color(0.07f, 0.10f, 0.17f, 0.95f));
        AddOutline(detailPanel, goldColor, 1);

        // Preview Icon Besar (72x72)
        var iconBox = MakePanel(detailPanel, "PreviewIconBox", new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(68, 68), new Color(0.12f, 0.16f, 0.25f, 1f));
        AddOutline(iconBox, goldColor, 1);
        detailIcon = iconBox.GetComponent<Image>();
        detailIconSymbol = MakeText(iconBox, "Symbol", "", 32, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);

        detailNameText = MakeText(detailPanel, "DetailName", "Pilih Item", 16, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);
        detailNameText.rectTransform.anchoredPosition = new Vector2(0, -96);

        detailCategoryText = MakeText(detailPanel, "DetailCategory", "-", 11, FontStyle.Bold, new Color(0.4f, 0.8f, 1f), TextAnchor.MiddleCenter);
        detailCategoryText.rectTransform.anchoredPosition = new Vector2(0, -114);

        detailCountText = MakeText(detailPanel, "DetailCount", "", 12, FontStyle.Italic, new Color(0.9f, 0.9f, 0.9f), TextAnchor.MiddleCenter);
        detailCountText.rectTransform.anchoredPosition = new Vector2(0, -132);

        // Divider
        var div = MakePanel(detailPanel, "Div", new Vector2(0.5f, 1f), new Vector2(0, -148), new Vector2(230, 1), goldColor * 0.5f);

        // Deskripsi
        detailDescText = MakeText(detailPanel, "DetailDesc", "", 12, FontStyle.Normal, new Color(0.85f, 0.85f, 0.85f), TextAnchor.UpperLeft);
        detailDescText.rectTransform.sizeDelta = new Vector2(236, 65);
        detailDescText.rectTransform.anchoredPosition = new Vector2(0, -188);

        // Efek
        detailEffectText = MakeText(detailPanel, "DetailEffect", "", 12, FontStyle.Bold, new Color(0.4f, 1f, 0.5f), TextAnchor.MiddleLeft);
        detailEffectText.rectTransform.sizeDelta = new Vector2(236, 26);
        detailEffectText.rectTransform.anchoredPosition = new Vector2(0, -238);

        // Tombol Gunakan & Buang
        var useBtnGo = MakePanel(detailPanel, "UseBtn", new Vector2(0.5f, 0f), new Vector2(0, 52), new Vector2(236, 34), new Color(0.18f, 0.55f, 0.25f, 0.95f));
        AddOutline(useBtnGo, goldColor, 1);
        useBtn = useBtnGo.AddComponent<Button>();
        useBtnText = MakeText(useBtnGo, "UseTxt", "Gunakan (Makan/Minum)", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        useBtn.onClick.AddListener(UseSelectedItem);

        var dropBtnGo = MakePanel(detailPanel, "DropBtn", new Vector2(0.5f, 0f), new Vector2(0, 18), new Vector2(236, 26), new Color(0.40f, 0.15f, 0.15f, 0.95f));
        AddOutline(dropBtnGo, new Color(0.8f, 0.4f, 0.4f), 1);
        dropBtn = dropBtnGo.AddComponent<Button>();
        var dropTxt = MakeText(dropBtnGo, "DropTxt", "Buang 1x ke Tanah", 12, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
        dropBtn.onClick.AddListener(DropSelectedItem);

        // 4. Floating Toast Notification (Bawah Tengah)
        toastRoot = MakePanel(canvasGo, "FloatingToastNotification", new Vector2(0.5f, 0f), new Vector2(0, 95), new Vector2(460, 44), new Color(0.04f, 0.06f, 0.12f, 0.95f));
        AddOutline(toastRoot, goldColor, 1);
        toastGroup = toastRoot.AddComponent<CanvasGroup>();
        toastText = MakeText(toastRoot, "ToastText", "", 14, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);
        toastRoot.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  UI HELPER UTILITIES
    // ─────────────────────────────────────────────────────────────────────

    private GameObject MakePanel(GameObject parent, string name, Vector2 pivotAndAnchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);

        var rt = go.AddComponent<RectTransform>();
        rt.pivot = pivotAndAnchor;
        rt.anchorMin = pivotAndAnchor;
        rt.anchorMax = pivotAndAnchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    private Text MakeText(GameObject parent, string name, string content, int fontSize, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);

        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var txt = go.AddComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = align;
        txt.raycastTarget = false;
        return txt;
    }

    private void AddOutline(GameObject go, Color color, int dist)
    {
        var outline = go.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(dist, -dist);
    }

    private void EnsureEventSystem()
    {
        var es = FindFirstObjectByType<EventSystem>();
        if (!es)
        {
            var esGo = new GameObject("EventSystem");
            es = esGo.AddComponent<EventSystem>();
        }

#if ENABLE_INPUT_SYSTEM
        var oldMod = es.GetComponent<StandaloneInputModule>();
        if (oldMod != null)
        {
            oldMod.enabled = false;
            if (Application.isPlaying) Destroy(oldMod); else DestroyImmediate(oldMod);
        }

        var inputMod = es.GetComponent<InputSystemUIInputModule>();
        if (!inputMod) inputMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
        if (inputMod.actionsAsset == null) inputMod.AssignDefaultActions();
#else
        if (!es.GetComponent<StandaloneInputModule>())
            es.gameObject.AddComponent<StandaloneInputModule>();
#endif
    }
}

/// <summary>
/// Komponen Slot Tunggal di dalam Grid Tas.
/// </summary>
public class InventorySlotUI : MonoBehaviour
{
    private InventoryUI ui;
    private int slotIndex;

    private ItemData currentItem;
    public ItemData CurrentItem => currentItem;

    private Image bgImage;
    private Outline outline;
    private Image iconImage;
    private Text symbolText;
    private Text countText;
    private Button slotBtn;

    private readonly Color emptyBg = new Color(0.08f, 0.11f, 0.18f, 0.95f);
    private readonly Color normalOutline = new Color(0.35f, 0.40f, 0.50f, 0.5f);
    private readonly Color selectOutline = new Color(0.96f, 0.80f, 0.40f, 1f);

    public void Initialize(InventoryUI parentUI, int index, Font font)
    {
        ui = parentUI;
        slotIndex = index;

        bgImage = GetComponent<Image>();
        outline = gameObject.AddComponent<Outline>();
        outline.effectColor = normalOutline;
        outline.effectDistance = new Vector2(1, -1);

        slotBtn = gameObject.AddComponent<Button>();
        slotBtn.onClick.AddListener(OnClick);

        // Icon Image
        var iconGo = new GameObject("SlotIcon");
        iconGo.transform.SetParent(transform, false);
        var iconRt = iconGo.AddComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.1f, 0.1f);
        iconRt.anchorMax = new Vector2(0.9f, 0.9f);
        iconRt.offsetMin = Vector2.zero;
        iconRt.offsetMax = Vector2.zero;
        iconImage = iconGo.AddComponent<Image>();
        iconImage.color = Color.clear;
        iconImage.raycastTarget = false;

        // Symbol Text
        var symGo = new GameObject("SymbolText");
        symGo.transform.SetParent(transform, false);
        var symRt = symGo.AddComponent<RectTransform>();
        symRt.anchorMin = Vector2.zero;
        symRt.anchorMax = Vector2.one;
        symRt.offsetMin = Vector2.zero;
        symRt.offsetMax = Vector2.zero;
        symbolText = symGo.AddComponent<Text>();
        symbolText.font = font;
        symbolText.fontSize = 24;
        symbolText.alignment = TextAnchor.MiddleCenter;
        symbolText.color = Color.white;
        symbolText.raycastTarget = false;

        // Count Text (Pojok Kanan Bawah)
        var countGo = new GameObject("CountText");
        countGo.transform.SetParent(transform, false);
        var countRt = countGo.AddComponent<RectTransform>();
        countRt.anchorMin = new Vector2(0.5f, 0f);
        countRt.anchorMax = new Vector2(1f, 0.45f);
        countRt.offsetMin = Vector2.zero;
        countRt.offsetMax = new Vector2(-4, 0);
        countText = countGo.AddComponent<Text>();
        countText.font = font;
        countText.fontSize = 12;
        countText.fontStyle = FontStyle.Bold;
        countText.alignment = TextAnchor.LowerRight;
        countText.color = Color.white;
        countText.raycastTarget = false;

        var countOutline = countGo.AddComponent<Outline>();
        countOutline.effectColor = Color.black;
        countOutline.effectDistance = new Vector2(1, -1);

        SetEmpty();
    }

    public void SetItem(ItemData item, int count, bool selected)
    {
        currentItem = item;
        iconImage.sprite = item.GetSprite();
        iconImage.color = Color.white;
        symbolText.text = item.iconSymbol;
        countText.text = count > 1 ? $"x{count}" : "";
        SetSelected(selected);
    }

    public void SetEmpty()
    {
        currentItem = null;
        iconImage.color = Color.clear;
        symbolText.text = "";
        countText.text = "";
        SetSelected(false);
    }

    public void SetSelected(bool selected)
    {
        if (outline != null)
        {
            outline.effectColor = selected ? selectOutline : normalOutline;
            outline.effectDistance = selected ? new Vector2(2, -2) : new Vector2(1, -1);
        }
    }

    private void OnClick()
    {
        if (currentItem != null && ui != null)
        {
            ui.SelectItem(currentItem.id);
        }
    }
}
