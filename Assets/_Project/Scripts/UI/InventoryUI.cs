using System.Collections.Generic;
using TMPro;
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
    private TextMeshProUGUI capacityText;

    // Panel Detail & Aksi
    private GameObject detailPanel;
    private Image detailIcon;
    private TextMeshProUGUI detailIconSymbol;
    private TextMeshProUGUI detailNameText;
    private TextMeshProUGUI detailCategoryText;
    private TextMeshProUGUI detailCountText;
    private TextMeshProUGUI detailDescText;
    private TextMeshProUGUI detailEffectText;
    private Button useBtn;
    private TextMeshProUGUI useBtnText;
    private Button dropBtn;

    // Filter Tab Buttons
    private readonly List<(ItemCategory category, Button btn, TextMeshProUGUI text)> tabButtons = new();

    // 24 Slot UI Cache + Drag & Drop Ghost
    private readonly List<InventorySlotUI> slots = new();
    private GameObject dragGhostGo;
    private Image dragGhostIcon;
    private RectTransform dragGhostRt;
    private int draggingFromSlot = -1;
    public bool CanDragSlots => currentCategory == ItemCategory.Semua;

    // Floating Toast Notification
    private GameObject toastRoot;
    private TextMeshProUGUI toastText;
    private CanvasGroup toastGroup;
    private float toastTimer = 0f;

    // Styling (serasi dengan HotbarHUD bergaya kaca gelap membulat + aksen emas)
    private Font uiFont;
    private readonly Color goldColor    = new Color(0.96f, 0.81f, 0.42f, 1f);
    private readonly Color cardColor    = new Color(0.055f, 0.075f, 0.125f, 0.96f);
    private readonly Color slotBgColor  = new Color(0.11f, 0.14f, 0.22f, 0.94f);
    private readonly Color activeTabCol = new Color(0.95f, 0.78f, 0.36f, 0.98f);
    private readonly Color inactTabCol  = new Color(0.11f, 0.15f, 0.24f, 0.94f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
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

        // Jangan izinkan buka inventory saat Pause Menu atau Konsol Command aktif
        if ((PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) || EldaraCommandConsoleUI.IsAnyOpen)
        {
            if (isOpen) SetOpen(false);
            return;
        }

        var kb = Keyboard.current;
        bool togglePressed = false;
        bool closePressed = false;

        if (kb != null)
        {
            var invBind = EldaraInputBindings.GetBinding(ControlAction.Inventory);
            bool secondaryTab = invBind.kind == InputBindingKind.Key && invBind.key == Key.I && kb.tabKey.wasPressedThisFrame;
            togglePressed = EldaraInputBindings.WasPressedThisFrame(ControlAction.Inventory) || secondaryTab;
            closePressed  = kb.escapeKey.wasPressedThisFrame || EldaraInputBindings.WasPressedThisFrame(ControlAction.MenuCancel);
        }
#if !ENABLE_INPUT_SYSTEM
        else
        {
            togglePressed = Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab);
            closePressed  = Input.GetKeyDown(KeyCode.Escape);
        }
#endif

        if (togglePressed)
        {
            SetOpen(!isOpen);
        }
        else if (closePressed && isOpen)
        {
            SetOpen(false);
        }

        if (isOpen)
        {
            FitWindowToCanvas();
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
        if (open && EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen)
            EldaraCraftingUI.Instance.SetOpen(false);
        if (open && EldaraWorldMapUI.IsFullMapOpen)
            EldaraWorldMapUI.CloseFullMapStatic();

        isOpen = open;
        if (canvasGo != null)
        {
            if (!canvasGo.activeSelf) canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv && !cv.enabled) cv.enabled = true;
        }
        if (windowRoot != null) windowRoot.SetActive(isOpen);
        if (dimmer != null) dimmer.SetActive(isOpen);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        bool pausedByMenu = PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused;
        if (!pausedByMenu)
        {
            Time.timeScale = isOpen ? 0f : 1f;
            Cursor.lockState = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible   = isOpen;

            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) player.inputLocked = isOpen;
        }

        if (isOpen)
        {
            EldaraWorldDrop.FlushPendingDrops();
            FitWindowToCanvas();
            RefreshUI();
        }
    }

    private void FitWindowToCanvas()
    {
        if (windowRoot == null || canvasGo == null) return;
        var cRt = canvasGo.GetComponent<RectTransform>();
        if (cRt == null || cRt.rect.width <= 10f || cRt.rect.height <= 10f) return;

        float sx = (cRt.rect.width  * 0.94f) / 1240f;
        float sy = (cRt.rect.height * 0.92f) / 820f;
        float fit = Mathf.Clamp(Mathf.Min(sx, sy), 0.55f, 1.0f);
        windowRoot.transform.localScale = new Vector3(fit, fit, 1f);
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

        Inventory.Instance.SyncSlotOrder();
        var snapshot = Inventory.Instance.Snapshot();

        // Perbarui teks kapasitas
        if (capacityText != null)
        {
            capacityText.text = $"Kapasitas: <color=#FFD700>{snapshot.Count}</color> / 24 Slot";
        }

        string firstValidId = null;

        if (currentCategory == ItemCategory.Semua)
        {
            // Mode Semua: tampilkan sesuai posisi 24 slot tetap (mendukung Drag & Drop ke slot terisi maupun kosong!)
            for (int i = 0; i < slots.Count; i++)
            {
                string id = Inventory.Instance.GetSlotItem(i);
                int cnt = !string.IsNullOrEmpty(id) ? Inventory.Instance.Count(id) : 0;
                var def = !string.IsNullOrEmpty(id) ? ItemDatabase.Get(id) : null;
                if (def != null && cnt > 0)
                {
                    if (firstValidId == null) firstValidId = def.id;
                    slots[i].SetItem(def, cnt, def.id == selectedItemId);
                }
                else
                {
                    slots[i].SetEmpty();
                }
            }
        }
        else
        {
            var displayItems = new List<(ItemData def, int count)>();
            for (int i = 0; i < Inventory.TotalSlots; i++)
            {
                string id = Inventory.Instance.GetSlotItem(i);
                if (string.IsNullOrEmpty(id)) continue;
                int cnt = Inventory.Instance.Count(id);
                if (cnt <= 0) continue;
                var def = ItemDatabase.Get(id);
                if (def != null && def.category == currentCategory)
                    displayItems.Add((def, cnt));
            }
            for (int i = 0; i < slots.Count; i++)
            {
                if (i < displayItems.Count)
                {
                    if (firstValidId == null) firstValidId = displayItems[i].def.id;
                    slots[i].SetItem(displayItems[i].def, displayItems[i].count, displayItems[i].def.id == selectedItemId);
                }
                else
                {
                    slots[i].SetEmpty();
                }
            }
        }

        // Jika item yang dipilih sudah tidak ada, pilih item pertama jika tersedia
        if (!string.IsNullOrEmpty(selectedItemId) && !Inventory.Instance.Has(selectedItemId, 1))
        {
            selectedItemId = null;
        }

        if (string.IsNullOrEmpty(selectedItemId) && !string.IsNullOrEmpty(firstValidId))
        {
            selectedItemId = firstValidId;
        }

        UpdateDetailInspector();
        RefreshSlotSelectionHighlight();
    }

    public void BeginSlotDrag(int fromIndex, ItemData item, Vector2 screenPos)
    {
        if (!CanDragSlots || item == null) return;
        draggingFromSlot = fromIndex;
        SelectItem(item.id);
        EnsureDragGhost();
        if (dragGhostIcon != null) dragGhostIcon.sprite = item.GetSprite();
        if (dragGhostGo != null)
        {
            dragGhostGo.SetActive(true);
            dragGhostGo.transform.SetAsLastSibling();
        }
        UpdateSlotDrag(screenPos);
    }

    public void UpdateSlotDrag(Vector2 screenPos)
    {
        if (draggingFromSlot < 0 || dragGhostRt == null) return;
        dragGhostRt.position = screenPos;
    }

    public void DropOnSlot(int toIndex)
    {
        if (!CanDragSlots || draggingFromSlot < 0 || Inventory.Instance == null) return;
        if (draggingFromSlot != toIndex)
        {
            Inventory.Instance.SwapOrMoveSlots(draggingFromSlot, toIndex);
        }
        EndSlotDrag();
    }

    public void EndSlotDrag()
    {
        draggingFromSlot = -1;
        if (dragGhostGo != null) dragGhostGo.SetActive(false);
        for (int i = 0; i < slots.Count; i++)
            slots[i].SetDragDimmed(false);
    }

    private void EnsureDragGhost()
    {
        if (dragGhostGo != null || canvasGo == null) return;
        dragGhostGo = new GameObject("DragGhostIcon", typeof(RectTransform), typeof(Image));
        dragGhostGo.transform.SetParent(canvasGo.transform, false);
        dragGhostRt = dragGhostGo.GetComponent<RectTransform>();
        dragGhostRt.sizeDelta = new Vector2(78f, 78f);
        dragGhostIcon = dragGhostGo.GetComponent<Image>();
        dragGhostIcon.preserveAspect = true;
        dragGhostIcon.color = new Color(1f, 1f, 1f, 0.90f);
        dragGhostIcon.raycastTarget = false;
        dragGhostGo.SetActive(false);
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
            if (detailIcon != null)
            {
                detailIcon.sprite = null;
                detailIcon.color = Color.clear;
            }
            if (detailIconSymbol != null) detailIconSymbol.text = "";
            if (detailNameText != null) detailNameText.text = "Pilih Item";
            if (detailCategoryText != null) detailCategoryText.text = "<color=#7E8AA0>[ SLOT KOSONG ]</color>";
            if (detailCountText != null) detailCountText.text = "";
            if (detailDescText != null) detailDescText.text = "Klik salah satu slot berisi item di tas untuk melihat informasi, khasiat, dan tindakan.";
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
        if (detailIconSymbol != null) detailIconSymbol.text = "";
        if (detailNameText != null) detailNameText.text = def.name;
        if (detailCategoryText != null)
        {
            string catLabel = def.category switch
            {
                ItemCategory.Bahan => "<color=#66DDFF>[ BAHAN BANGUNAN ]</color>",
                ItemCategory.Konsumsi => "<color=#58F287>[ KONSUMSI / OBAT ]</color>",
                ItemCategory.Peralatan => "<color=#FFBE55>[ PERALATAN / SENJATA ]</color>",
                ItemCategory.Khusus => "<color=#DC8CFF>[ ITEM MISI KHUSUS ]</color>",
                _ => "[ UMUM ]"
            };
            detailCategoryText.text = catLabel;
        }
        if (detailCountText != null)
        {
            detailCountText.text = $"Tersimpan: <color=#FFD76A>{count}</color> buah (Maks {def.maxStack})";
        }
        if (detailDescText != null)
        {
            detailDescText.text = def.description;
        }
        if (detailEffectText != null)
        {
            if (def.isUsable && (def.healAmount > 0f || def.hungerAmount > 0f))
            {
                if (def.healAmount > 0f && def.hungerAmount > 0f)
                    detailEffectText.text = $"♥ Khasiat: <color=#58F287>+{def.healAmount:F0} HP</color>  •  <color=#FFBE55>+{def.hungerAmount:F0} Kenyang</color>";
                else if (def.hungerAmount > 0f)
                    detailEffectText.text = $"• Khasiat: Mengisi <color=#FFBE55>+{def.hungerAmount:F0} Kenyang</color>.";
                else
                    detailEffectText.text = $"♥ Khasiat: Memulihkan <color=#58F287>+{def.healAmount:F0} HP</color> pemain.";
            }
            else if (def.category == ItemCategory.Peralatan)
            {
                if (def.hasDurability)
                {
                    int pct = Mathf.RoundToInt(Inventory.Instance.GetDurability(selectedItemId) * 100f);
                    detailEffectText.text = $"• Ketahanan: <color=#FFBE55>{pct}%</color> — Pilih di Hotbar (1–9).";
                }
                else
                {
                    detailEffectText.text = "• Kegunaan: Perlengkapan petualang, pilih lewat Hotbar (1–9).";
                }
            }
            else if (def.category == ItemCategory.Bahan)
            {
                detailEffectText.text = "• Kegunaan: Bahan konstruksi benteng, kerajinan, dan perbaikan desa.";
            }
            else if (def.category == ItemCategory.Khusus)
            {
                detailEffectText.text = "• Kegunaan: Dibutuhkan untuk penyelesaian misi utama desa.";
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
            useBtnText.text = def.isUsable ? "Gunakan (Makan / Minum)" : "Tidak Dapat Dikonsumsi";
        }
        if (dropBtn != null)
        {
            dropBtn.interactable = true;
        }
    }

    private void UpdateTabButtonsUI()
    {
        Color darkLabel = new Color(0.08f, 0.10f, 0.16f, 1f);
        Color softGold  = new Color(0.94f, 0.83f, 0.56f, 0.96f);
        foreach (var (cat, btn, txt) in tabButtons)
        {
            bool active = cat == currentCategory;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? activeTabCol : inactTabCol;
            if (txt != null) txt.color = active ? darkLabel : softGold;
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  PEMBUATAN HIERARKI UI PROSEDURAL (CANVAS & PANELS MEMBULAT)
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

        // 2. Dimmer Background (stretch penuh layar)
        dimmer = new GameObject("Dimmer", typeof(RectTransform), typeof(Image));
        dimmer.transform.SetParent(canvasGo.transform, false);
        var dimRt = dimmer.GetComponent<RectTransform>();
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = Vector2.zero;
        dimRt.offsetMax = Vector2.zero;
        dimmer.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.05f, 0.62f);
        var dimBtn = dimmer.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        DisableNav(dimBtn);
        dimBtn.onClick.AddListener(Close);

        // Sprite 9-slice membulat halus (serasi dengan HotbarHUD)
        Sprite cardSprite      = EldaraItemIconFactory.GetRoundedPanelSprite(24, withTopGloss: true,  withBorder: true, borderCol: new Color(0.92f, 0.78f, 0.45f, 0.88f));
        Sprite headerSprite    = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: true,  withBorder: true, borderCol: new Color(0.90f, 0.76f, 0.44f, 0.62f));
        Sprite tabSprite       = EldaraItemIconFactory.GetRoundedPanelSprite(13, withTopGloss: true,  withBorder: true, borderCol: new Color(0.90f, 0.76f, 0.44f, 0.60f));
        Sprite subLeftSprite   = EldaraItemIconFactory.GetRoundedPanelSprite(18, withTopGloss: false, withBorder: true, borderCol: new Color(0.56f, 0.62f, 0.76f, 0.38f));
        Sprite subRightSprite  = EldaraItemIconFactory.GetRoundedPanelSprite(18, withTopGloss: true,  withBorder: true, borderCol: new Color(0.92f, 0.78f, 0.45f, 0.58f));
        Sprite previewSprite   = EldaraItemIconFactory.GetRoundedPanelSprite(18, withTopGloss: true,  withBorder: true, borderCol: new Color(0.94f, 0.80f, 0.46f, 0.78f));
        Sprite slotSprite      = EldaraItemIconFactory.GetRoundedPanelSprite(15, withTopGloss: false, withBorder: true, borderCol: new Color(0.50f, 0.56f, 0.68f, 0.48f));
        Sprite closeBtnSprite  = EldaraItemIconFactory.GetRoundedPanelSprite(12, withTopGloss: true,  withBorder: true, borderCol: new Color(1.00f, 0.58f, 0.58f, 0.72f));
        Sprite useBtnSprite    = EldaraItemIconFactory.GetRoundedPanelSprite(13, withTopGloss: true,  withBorder: true, borderCol: new Color(0.55f, 0.94f, 0.64f, 0.70f));
        Sprite dropBtnSprite   = EldaraItemIconFactory.GetRoundedPanelSprite(13, withTopGloss: true,  withBorder: true, borderCol: new Color(0.92f, 0.48f, 0.48f, 0.62f));
        Sprite toastSprite     = EldaraItemIconFactory.GetRoundedPanelSprite(18, withTopGloss: true,  withBorder: true, borderCol: new Color(0.92f, 0.78f, 0.44f, 0.78f));

        // 3. Main Window Card (1240 x 820 — besar, proporsional, tajam di 1080p maupun Game View Editor)
        windowRoot = MakeRoundedPanel(canvasGo, "InventoryWindowCard", Vector2.zero, new Vector2(1240f, 820f), cardColor, cardSprite);
        var cardShadow = windowRoot.AddComponent<Shadow>();
        cardShadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        cardShadow.effectDistance = new Vector2(0f, -10f);

        // A. Header Bar (Y: +306 .. +382)
        var headerBar = MakeRoundedPanel(windowRoot, "HeaderBar", new Vector2(0f, 344f), new Vector2(1176f, 76f),
            new Color(0.09f, 0.125f, 0.205f, 0.96f), headerSprite);

        MakeBoxText(headerBar, "TitleText", "TAS PETUALANG ELDARA",
            new Vector2(-260f, 0f), new Vector2(600f, 48f), 30, FontStyle.Bold, goldColor, TextAnchor.MiddleLeft);

        // Tombol cepat buka Meja Kerajinan [C]
        var craftBtnGo = MakeRoundedPanel(headerBar, "OpenCraftingBtn", new Vector2(195f, 0f), new Vector2(210f, 44f),
            new Color(0.14f, 0.22f, 0.34f, 0.96f), tabSprite);
        var craftBtn = craftBtnGo.AddComponent<Button>();
        DisableNav(craftBtn);
        craftBtn.onClick.AddListener(() =>
        {
            SetOpen(false);
            var craft = EldaraCraftingUI.EnsureExists();
            if (craft != null) craft.SetOpen(true);
        });
        MakeText(craftBtnGo, "CraftLabel", "Kerajinan [C]", 17, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);

        MakeBoxText(headerBar, "SubText", "[I / TAB] Tutup",
            new Vector2(416f, 0f), new Vector2(180f, 36f), 18, FontStyle.Italic, new Color(0.80f, 0.84f, 0.92f, 0.85f), TextAnchor.MiddleRight);

        var closeBtnGo = MakeRoundedPanel(headerBar, "CloseBtn", new Vector2(546f, 0f), new Vector2(48f, 48f),
            new Color(0.76f, 0.20f, 0.24f, 0.96f), closeBtnSprite);
        var closeBtn = closeBtnGo.AddComponent<Button>();
        DisableNav(closeBtn);
        closeBtn.onClick.AddListener(Close);
        MakeText(closeBtnGo, "X", "X", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

        // B. Tab Kategori (5 Tab: Semua, Bahan, Konsumsi, Peralatan, Khusus — Y: +237 .. +291)
        var tabRow = MakePanel(windowRoot, "CategoryTabRow", new Vector2(0.5f, 0.5f), new Vector2(0f, 264f), new Vector2(1176f, 54f), Color.clear);
        tabRow.GetComponent<Image>().raycastTarget = false;

        tabButtons.Clear();
        ItemCategory[] cats = { ItemCategory.Semua, ItemCategory.Bahan, ItemCategory.Konsumsi, ItemCategory.Peralatan, ItemCategory.Khusus };
        string[] catNames   = { "Semua", "Bahan", "Konsumsi", "Peralatan", "Khusus" };

        const float tabGap = 14f;
        float tabW = (1176f - tabGap * (cats.Length - 1)) / cats.Length;
        for (int i = 0; i < cats.Length; i++)
        {
            var cat = cats[i];
            float posX = -588f + (tabW * 0.5f) + i * (tabW + tabGap);
            var tabBtnGo = MakeRoundedPanel(tabRow, $"Tab_{cat}", new Vector2(posX, 0f), new Vector2(tabW, 48f), inactTabCol, tabSprite);
            var tabBtn = tabBtnGo.AddComponent<Button>();
            DisableNav(tabBtn);
            var tabTxt = MakeText(tabBtnGo, "Label", catNames[i], 19, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);
            tabBtn.onClick.AddListener(() => SelectCategory(cat));
            tabButtons.Add((cat, tabBtn, tabTxt));
        }
        UpdateTabButtonsUI();

        // C. Left Pane: Grid 24 Slot (X: -588 .. +128, Y: -382 .. +220)
        var leftPane = MakeRoundedPanel(windowRoot, "LeftSlotPane", new Vector2(-230f, -81f), new Vector2(716f, 602f),
            new Color(0.075f, 0.10f, 0.165f, 0.92f), subLeftSprite);

        capacityText = MakeBoxText(leftPane, "CapText", "Kapasitas: 0 / 24 Slot",
            new Vector2(-158f, 264f), new Vector2(350f, 34f), 19, FontStyle.Bold, goldColor, TextAnchor.MiddleLeft);
        MakeBoxText(leftPane, "SlotHintText", "Klik slot untuk melihat detail",
            new Vector2(176f, 264f), new Vector2(314f, 34f), 16, FontStyle.Italic, new Color(0.74f, 0.79f, 0.88f, 0.82f), TextAnchor.MiddleRight);

        var leftDiv = MakePanel(leftPane, "LeftDiv", new Vector2(0.5f, 0.5f), new Vector2(0f, 239f), new Vector2(666f, 1.5f),
            new Color(0.90f, 0.76f, 0.44f, 0.28f));
        leftDiv.GetComponent<Image>().raycastTarget = false;

        slotContainer = MakePanel(leftPane, "GridContainer", new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(668f, 444f), Color.clear);
        slotContainer.GetComponent<Image>().raycastTarget = false;

        // 24 Slot Membulat (4 baris x 6 kolom, 100x100, jarak 12px)
        slots.Clear();
        const int cols = 6;
        const int rows = 4;
        const float slotSize = 100f;
        const float gap = 12f;
        float startX = -((cols - 1) * (slotSize + gap)) * 0.5f;
        float startY = ((rows - 1) * (slotSize + gap)) * 0.5f;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                int index = r * cols + c;
                float sx = startX + c * (slotSize + gap);
                float sy = startY - r * (slotSize + gap);

                var slotGo = MakeRoundedPanel(slotContainer, $"Slot_{index}", new Vector2(sx, sy), new Vector2(slotSize, slotSize), slotBgColor, slotSprite);
                var slotComp = slotGo.AddComponent<InventorySlotUI>();
                slotComp.Initialize(this, index, uiFont);
                slots.Add(slotComp);
            }
        }

        MakeBoxText(leftPane, "HotbarSyncTip", "9 item pertama otomatis tampil di Hotbar bawah layar (tombol 1–9)",
            new Vector2(0f, -268f), new Vector2(666f, 28f), 16, FontStyle.Italic, new Color(0.72f, 0.78f, 0.88f, 0.80f), TextAnchor.MiddleCenter);

        // D. Right Pane: Detail & Action Inspector Card (X: +152 .. +588, Y: -382 .. +220)
        detailPanel = MakeRoundedPanel(windowRoot, "RightDetailPane", new Vector2(370f, -81f), new Vector2(436f, 602f),
            new Color(0.08f, 0.11f, 0.18f, 0.96f), subRightSprite);

        // Preview Icon Frame (124x124) + Dedicated Child Image (96x96) agar bingkai selalu rapi
        var iconBox = MakeRoundedPanel(detailPanel, "PreviewIconBox", new Vector2(0f, 208f), new Vector2(124f, 124f),
            new Color(0.11f, 0.15f, 0.24f, 0.98f), previewSprite);

        var previewImgGo = new GameObject("PreviewIconImage", typeof(RectTransform), typeof(Image));
        previewImgGo.transform.SetParent(iconBox.transform, false);
        var pRt = previewImgGo.GetComponent<RectTransform>();
        pRt.anchorMin = new Vector2(0.5f, 0.5f);
        pRt.anchorMax = new Vector2(0.5f, 0.5f);
        pRt.pivot     = new Vector2(0.5f, 0.5f);
        pRt.anchoredPosition = Vector2.zero;
        pRt.sizeDelta = new Vector2(96f, 96f);
        detailIcon = previewImgGo.GetComponent<Image>();
        detailIcon.preserveAspect = true;
        detailIcon.color = Color.clear;
        detailIcon.raycastTarget = false;

        detailIconSymbol = MakeText(iconBox, "Symbol", "", 36, FontStyle.Normal, new Color(0.55f, 0.62f, 0.76f, 0.32f), TextAnchor.MiddleCenter);

        detailNameText = MakeBoxText(detailPanel, "DetailName", "Pilih Item",
            new Vector2(0f, 116f), new Vector2(388f, 38f), 25, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);

        detailCategoryText = MakeBoxText(detailPanel, "DetailCategory", "<color=#7E8AA0>[ SLOT KOSONG ]</color>",
            new Vector2(0f, 80f), new Vector2(388f, 28f), 16, FontStyle.Bold, new Color(0.45f, 0.85f, 1f), TextAnchor.MiddleCenter);

        detailCountText = MakeBoxText(detailPanel, "DetailCount", "",
            new Vector2(0f, 50f), new Vector2(388f, 28f), 17, FontStyle.Italic, new Color(0.88f, 0.91f, 0.96f, 0.94f), TextAnchor.MiddleCenter);

        // Divider Emas Halus
        var div = MakePanel(detailPanel, "Div", new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(372f, 2f),
            new Color(0.92f, 0.78f, 0.44f, 0.38f));
        div.GetComponent<Image>().raycastTarget = false;

        // Deskripsi (terbatas rapi, wrap otomatis)
        detailDescText = MakeBoxText(detailPanel, "DetailDesc", "",
            new Vector2(0f, -38f), new Vector2(380f, 108f), 17, FontStyle.Normal, new Color(0.86f, 0.89f, 0.95f, 0.96f), TextAnchor.UpperLeft);

        // Efek / Khasiat
        detailEffectText = MakeBoxText(detailPanel, "DetailEffect", "",
            new Vector2(0f, -124f), new Vector2(380f, 50f), 17, FontStyle.Bold, new Color(0.45f, 0.96f, 0.58f, 1f), TextAnchor.MiddleLeft);

        // Tombol Gunakan & Buang (membulat elegan di dasar panel detail)
        var useBtnGo = MakeRoundedPanel(detailPanel, "UseBtn", new Vector2(0f, -194f), new Vector2(380f, 54f),
            new Color(0.14f, 0.48f, 0.26f, 0.96f), useBtnSprite);
        useBtn = useBtnGo.AddComponent<Button>();
        DisableNav(useBtn);
        var useCols = useBtn.colors;
        useCols.disabledColor = new Color(0.42f, 0.45f, 0.52f, 0.52f);
        useBtn.colors = useCols;
        useBtnText = MakeText(useBtnGo, "UseTxt", "Gunakan", 19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        useBtn.onClick.AddListener(UseSelectedItem);

        var dropBtnGo = MakeRoundedPanel(detailPanel, "DropBtn", new Vector2(0f, -256f), new Vector2(380f, 48f),
            new Color(0.44f, 0.14f, 0.16f, 0.96f), dropBtnSprite);
        dropBtn = dropBtnGo.AddComponent<Button>();
        DisableNav(dropBtn);
        var dropCols = dropBtn.colors;
        dropCols.disabledColor = new Color(0.42f, 0.45f, 0.52f, 0.48f);
        dropBtn.colors = dropCols;
        MakeText(dropBtnGo, "DropTxt", "Buang 1x ke Tanah", 17, FontStyle.Bold, new Color(1f, 0.92f, 0.92f, 0.96f), TextAnchor.MiddleCenter);
        dropBtn.onClick.AddListener(DropSelectedItem);

        // 4. Floating Toast Notification (Bawah Tengah — tepat di atas Hotbar & XP Bar agar tidak saling tumpang tindih!)
        toastRoot = MakePanel(canvasGo, "FloatingToastNotification", new Vector2(0.5f, 0f), new Vector2(0f, 192f), new Vector2(540f, 52f),
            new Color(0.055f, 0.08f, 0.14f, 0.94f));
        var toastImg = toastRoot.GetComponent<Image>();
        toastImg.sprite = toastSprite;
        toastImg.type = Image.Type.Sliced;
        toastImg.raycastTarget = false;
        var toastShadow = toastRoot.AddComponent<Shadow>();
        toastShadow.effectColor = new Color(0f, 0f, 0f, 0.58f);
        toastShadow.effectDistance = new Vector2(0f, -3f);
        toastGroup = toastRoot.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastText = MakeText(toastRoot, "ToastText", "", 18, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);
        toastRoot.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  UI HELPER UTILITIES
    // ─────────────────────────────────────────────────────────────────────

    private GameObject MakeRoundedPanel(GameObject parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sprite)
    {
        var go = MakePanel(parent, name, new Vector2(0.5f, 0.5f), pos, size, color);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        return go;
    }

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

    private TextMeshProUGUI MakeBoxText(GameObject parent, string name, string content, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent.transform, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var txt = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(txt, useShadow: true);
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = ToTmpStyle(style);
        txt.color = color;
        txt.alignment = ToTmpAlign(align);
        txt.richText = true;
        txt.textWrappingMode = TextWrappingModes.Normal;
        txt.overflowMode = TextOverflowModes.Truncate;
        txt.raycastTarget = false;
        return txt;
    }

    private TextMeshProUGUI MakeText(GameObject parent, string name, string content, int fontSize, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent.transform, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var txt = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(txt, useShadow: false);
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = ToTmpStyle(style);
        txt.color = color;
        txt.alignment = ToTmpAlign(align);
        txt.richText = true;
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.overflowMode = TextOverflowModes.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    private static FontStyles ToTmpStyle(FontStyle style) => style switch
    {
        FontStyle.Bold => FontStyles.Bold,
        FontStyle.Italic => FontStyles.Italic,
        FontStyle.BoldAndItalic => FontStyles.Bold | FontStyles.Italic,
        _ => FontStyles.Normal
    };

    private static TextAlignmentOptions ToTmpAlign(TextAnchor align) => align switch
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

    private static void DisableNav(Selectable sel)
    {
        if (sel == null) return;
        var nav = sel.navigation;
        nav.mode = Navigation.Mode.None;
        sel.navigation = nav;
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
/// Komponen Slot Tunggal Membulat di dalam Grid Tas (serasi dengan HotbarHUD + mendukung Drag &amp; Drop).
/// </summary>
public class InventorySlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    private InventoryUI ui;
    private int slotIndex;

    private ItemData currentItem;
    public ItemData CurrentItem => currentItem;

    private Image bgImage;
    private Image selectionRing;
    private Image iconImage;
    private TextMeshProUGUI countText;
    private GameObject durabilityRoot;
    private Image durabilityFill;
    private Button slotBtn;

    private readonly Color normalBg = new Color(0.11f, 0.14f, 0.22f, 0.94f);
    private readonly Color selectBg = new Color(0.18f, 0.23f, 0.34f, 0.98f);

    public void Initialize(InventoryUI parentUI, int index, Font font)
    {
        ui = parentUI;
        slotIndex = index;

        bgImage = GetComponent<Image>();

        slotBtn = gameObject.AddComponent<Button>();
        slotBtn.transition = Selectable.Transition.None;
        var nav = slotBtn.navigation;
        nav.mode = Navigation.Mode.None;
        slotBtn.navigation = nav;
        slotBtn.onClick.AddListener(OnClick);

        // Ikon Item 128x128 anti-aliased
        var iconGo = new GameObject("SlotIcon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(transform, false);
        var iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.pivot     = new Vector2(0.5f, 0.5f);
        iconRt.sizeDelta = new Vector2(76f, 76f);
        iconRt.anchoredPosition = new Vector2(0f, 2f);
        iconImage = iconGo.GetComponent<Image>();
        iconImage.preserveAspect = true;
        iconImage.color = Color.clear;
        iconImage.raycastTarget = false;

        // Bar Ketahanan Alat (Durability Bar kapsul halus di dasar slot)
        Sprite capsuleSprite = EldaraItemIconFactory.GetCapsuleSprite();
        durabilityRoot = new GameObject("DurabilityTrack", typeof(RectTransform), typeof(Image));
        durabilityRoot.transform.SetParent(transform, false);
        var durRt = durabilityRoot.GetComponent<RectTransform>();
        durRt.anchorMin = new Vector2(0.5f, 0f);
        durRt.anchorMax = new Vector2(0.5f, 0f);
        durRt.pivot     = new Vector2(0.5f, 0f);
        durRt.anchoredPosition = new Vector2(0f, 8f);
        durRt.sizeDelta = new Vector2(68f, 7f);
        var durBg = durabilityRoot.GetComponent<Image>();
        durBg.sprite = capsuleSprite;
        durBg.type = Image.Type.Sliced;
        durBg.color = new Color(0.03f, 0.04f, 0.07f, 0.90f);
        durBg.raycastTarget = false;

        var durFillGo = new GameObject("DurabilityFill", typeof(RectTransform), typeof(Image));
        durFillGo.transform.SetParent(durabilityRoot.transform, false);
        var dfRt = durFillGo.GetComponent<RectTransform>();
        dfRt.anchorMin = Vector2.zero;
        dfRt.anchorMax = Vector2.one;
        dfRt.offsetMin = Vector2.zero;
        dfRt.offsetMax = Vector2.zero;
        durabilityFill = durFillGo.GetComponent<Image>();
        durabilityFill.sprite = capsuleSprite;
        durabilityFill.type = Image.Type.Sliced;
        durabilityFill.color = new Color(0.28f, 0.94f, 0.34f, 1f);
        durabilityFill.raycastTarget = false;
        durabilityRoot.SetActive(false);

        // Count Text (Pojok Kanan Bawah — SDF Outline tajam)
        var countGo = new GameObject("CountText", typeof(RectTransform), typeof(TextMeshProUGUI));
        countGo.transform.SetParent(transform, false);
        var countRt = countGo.GetComponent<RectTransform>();
        countRt.anchorMin = new Vector2(0.35f, 0f);
        countRt.anchorMax = new Vector2(1f, 0.45f);
        countRt.offsetMin = new Vector2(0f, 6f);
        countRt.offsetMax = new Vector2(-9f, 0f);
        countText = countGo.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(countText, useShadow: false, useOutline: true);
        countText.fontSize = 18f;
        countText.fontStyle = FontStyles.Bold;
        countText.alignment = TextAlignmentOptions.BottomRight;
        countText.color = Color.white;
        countText.textWrappingMode = TextWrappingModes.NoWrap;
        countText.overflowMode = TextOverflowModes.Overflow;
        countText.raycastTarget = false;

        // Bingkai Seleksi Emas Membulat Berkilau (di paling atas)
        var ringGo = new GameObject("SelectionRing", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(transform, false);
        var ringRt = ringGo.GetComponent<RectTransform>();
        ringRt.anchorMin = Vector2.zero;
        ringRt.anchorMax = Vector2.one;
        ringRt.offsetMin = new Vector2(-5f, -5f);
        ringRt.offsetMax = new Vector2(5f, 5f);
        selectionRing = ringGo.GetComponent<Image>();
        selectionRing.sprite = EldaraItemIconFactory.GetSelectionFrameSprite(16);
        selectionRing.type = Image.Type.Sliced;
        selectionRing.color = Color.white;
        selectionRing.raycastTarget = false;
        selectionRing.enabled = false;

        SetEmpty();
    }

    public void SetItem(ItemData item, int count, bool selected)
    {
        currentItem = item;
        iconImage.sprite = item.GetSprite();
        iconImage.color = Color.white;
        countText.text = count > 1 ? count.ToString() : "";

        bool showDur = item.hasDurability && Inventory.Instance != null;
        if (durabilityRoot != null)
        {
            durabilityRoot.SetActive(showDur);
            if (showDur && durabilityFill != null)
            {
                float dur = Inventory.Instance.GetDurability(item.id);
                durabilityFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(dur, 0.08f, 1f), 1f);
                durabilityFill.color = dur > 0.55f
                    ? new Color(0.28f, 0.94f, 0.34f, 1f)
                    : (dur > 0.28f ? new Color(0.98f, 0.84f, 0.20f, 1f) : new Color(0.96f, 0.24f, 0.24f, 1f));
            }
        }
        iconImage.rectTransform.anchoredPosition = showDur ? new Vector2(0f, 5f) : new Vector2(0f, 2f);

        SetSelected(selected);
    }

    public void SetEmpty()
    {
        currentItem = null;
        iconImage.sprite = null;
        iconImage.color = Color.clear;
        countText.text = "";
        if (durabilityRoot != null) durabilityRoot.SetActive(false);
        SetSelected(false);
    }

    public void SetSelected(bool selected)
    {
        if (bgImage != null) bgImage.color = selected ? selectBg : normalBg;
        if (selectionRing != null) selectionRing.enabled = selected;
    }

    public void SetDragDimmed(bool dimmed)
    {
        if (iconImage != null && currentItem != null)
            iconImage.color = dimmed ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (currentItem == null || ui == null || !ui.CanDragSlots) return;
        SetDragDimmed(true);
        ui.BeginSlotDrag(slotIndex, currentItem, eventData.position);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (ui != null) ui.UpdateSlotDrag(eventData.position);
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (ui != null) ui.DropOnSlot(slotIndex);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        SetDragDimmed(false);
        if (ui != null) ui.EndSlotDrag();
    }

    private void OnClick()
    {
        if (currentItem != null && ui != null)
        {
            ui.SelectItem(currentItem.id);
        }
    }
}
