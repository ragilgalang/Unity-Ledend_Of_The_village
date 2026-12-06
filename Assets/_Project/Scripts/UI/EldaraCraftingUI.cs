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
/// Menu Kerajinan Cepat (Crafting) bergaya RPG Membulat Modern dengan teks TextMeshPro SDF tajam.
/// - Dibuka dengan tombol [C] atau tombol "Kerajinan [C]" di jendela Tas Petualang.
/// - Menyediakan resep lengkap ala Minecraft: Kapak, Beliung, Cangkul, Pedang, Busur, Anak Panah,
///   Roti Gandum, Obor, dan Beliung Kristal.
/// </summary>
public class EldaraCraftingUI : MonoBehaviour
{
    public static EldaraCraftingUI Instance { get; private set; }

    public bool IsOpen { get; private set; }

    private struct RecipeIngredient
    {
        public string itemId;
        public int count;
        public RecipeIngredient(string id, int qty) { itemId = id; count = qty; }
    }

    private struct CraftRecipe
    {
        public string outputId;
        public int outputQty;
        public string subtitle;
        public RecipeIngredient[] inputs;
    }

    private static readonly CraftRecipe[] Recipes =
    {
        new CraftRecipe
        {
            outputId = "axe_iron", outputQty = 1,
            subtitle = "Menebang pohon 3x lebih cepat",
            inputs = new[] { new RecipeIngredient("wood", 3) }
        },
        new CraftRecipe
        {
            outputId = "pickaxe_iron", outputQty = 1,
            subtitle = "Menambang batu, bijih besi & emas",
            inputs = new[] { new RecipeIngredient("wood", 3) }
        },
        new CraftRecipe
        {
            outputId = "hoe_iron", outputQty = 1,
            subtitle = "Membajak tanah jadi lahan kebun",
            inputs = new[] { new RecipeIngredient("wood", 2), new RecipeIngredient("stone", 1) }
        },
        new CraftRecipe
        {
            outputId = "sword_iron", outputQty = 1,
            subtitle = "Serangan jarak dekat kuat (30 DMG)",
            inputs = new[] { new RecipeIngredient("wood", 2), new RecipeIngredient("stone", 2) }
        },
        new CraftRecipe
        {
            outputId = "bow_hunter", outputQty = 1,
            subtitle = "Tahan klik untuk memanah jarak jauh",
            inputs = new[] { new RecipeIngredient("wood", 3) }
        },
        new CraftRecipe
        {
            outputId = "arrow", outputQty = 8,
            subtitle = "Amunisi Busur Pemburu (isi 8 buah)",
            inputs = new[] { new RecipeIngredient("wood", 1), new RecipeIngredient("stone", 1) }
        },
        new CraftRecipe
        {
            outputId = "bread", outputQty = 1,
            subtitle = "Memulihkan +35 Kenyang & +15 HP",
            inputs = new[] { new RecipeIngredient("wheat", 3) }
        },
        new CraftRecipe
        {
            outputId = "torch", outputQty = 4,
            subtitle = "Penerangan malam hari (isi 4 buah)",
            inputs = new[] { new RecipeIngredient("wood", 1), new RecipeIngredient("stone", 1) }
        },
        new CraftRecipe
        {
            outputId = "pickaxe_crystal", outputQty = 1,
            subtitle = "Beliung cepat & peluang bijih tinggi",
            inputs = new[] { new RecipeIngredient("wood", 2), new RecipeIngredient("iron_ore", 3) }
        }
    };

    private class RecipeRowVisual
    {
        public CraftRecipe recipe;
        public TextMeshProUGUI reqText;
        public Button craftBtn;
        public Image craftBtnBg;
        public TextMeshProUGUI craftBtnLabel;
    }

    private GameObject canvasGo;
    private GameObject dimmer;
    private GameObject windowRoot;
    private readonly List<RecipeRowVisual> rowVisuals = new List<RecipeRowVisual>();

    private readonly Color goldColor = new Color(0.96f, 0.81f, 0.42f, 1f);
    private readonly Color cardColor = new Color(0.055f, 0.075f, 0.125f, 0.96f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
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
                Instance.SetOpen(false);
                if (Instance.canvasGo != null) Instance.canvasGo.SetActive(false);
            }
            return;
        }
        EnsureExists();
    }

    public static EldaraCraftingUI EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraCraftingUI>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[EldaraCraftingUI]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraCraftingUI>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
        SetOpen(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (IsOpen) SetOpen(false);
            return;
        }

        if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused)
        {
            if (IsOpen) SetOpen(false);
            return;
        }

        if (DialogueManager.Instance != null && DialogueManager.Instance.IsActive)
        {
            if (IsOpen) SetOpen(false);
            return;
        }

        var kb = Keyboard.current;
        if (kb != null)
        {
            bool chordHeld = (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)
                          && (kb.leftAltKey.isPressed  || kb.rightAltKey.isPressed);
            if (!chordHeld && EldaraInputBindings.WasPressedThisFrame(ControlAction.Crafting))
            {
                SetOpen(!IsOpen);
            }
            else if ((kb.escapeKey.wasPressedThisFrame || EldaraInputBindings.WasPressedThisFrame(ControlAction.MenuCancel)) && IsOpen)
            {
                SetOpen(false);
            }
        }

        if (IsOpen) FitWindowToCanvas();
    }

    public void Toggle() => SetOpen(!IsOpen);
    public void Close() => SetOpen(false);

    public void SetOpen(bool open)
    {
        // Tutup Tas jika sedang terbuka agar tidak bertumpuk
        if (open && InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
            InventoryUI.Instance.SetOpen(false);

        IsOpen = open;
        if (canvasGo != null)
        {
            if (open && !canvasGo.activeSelf) canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }
        if (windowRoot != null) windowRoot.SetActive(open);
        if (dimmer != null) dimmer.SetActive(open);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        bool pausedByMenu = PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused;
        bool openByInv = InventoryUI.Instance != null && InventoryUI.Instance.IsOpen;
        if (!pausedByMenu && !openByInv)
        {
            Time.timeScale = open ? 0f : 1f;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;

            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) player.inputLocked = open;
        }

        if (open)
        {
            EldaraWorldDrop.FlushPendingDrops();
            FitWindowToCanvas();
            RefreshRecipes();
        }
    }

    private void FitWindowToCanvas()
    {
        if (windowRoot == null || canvasGo == null) return;
        var cRt = canvasGo.GetComponent<RectTransform>();
        if (cRt == null || cRt.rect.width <= 10f || cRt.rect.height <= 10f) return;

        float sx = (cRt.rect.width  * 0.94f) / 1180f;
        float sy = (cRt.rect.height * 0.92f) / 800f;
        float fit = Mathf.Clamp(Mathf.Min(sx, sy), 0.55f, 1.0f);
        windowRoot.transform.localScale = new Vector3(fit, fit, 1f);
    }

    private void BuildUI()
    {
        canvasGo = new GameObject("EldaraCraftingCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 96;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // Dimmer layar
        dimmer = new GameObject("Dimmer", typeof(RectTransform), typeof(Image), typeof(Button));
        dimmer.transform.SetParent(canvasGo.transform, false);
        var dRt = dimmer.GetComponent<RectTransform>();
        dRt.anchorMin = Vector2.zero; dRt.anchorMax = Vector2.one;
        dRt.offsetMin = Vector2.zero; dRt.offsetMax = Vector2.zero;
        dimmer.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.05f, 0.64f);
        var dBtn = dimmer.GetComponent<Button>();
        dBtn.transition = Selectable.Transition.None;
        DisableNav(dBtn);
        dBtn.onClick.AddListener(Close);

        Sprite cardSp    = EldaraItemIconFactory.GetRoundedPanelSprite(24, true,  true, new Color(0.92f, 0.78f, 0.45f, 0.88f));
        Sprite headerSp  = EldaraItemIconFactory.GetRoundedPanelSprite(16, true,  true, new Color(0.90f, 0.76f, 0.44f, 0.62f));
        Sprite rowSp     = EldaraItemIconFactory.GetRoundedPanelSprite(16, false, true, new Color(0.52f, 0.58f, 0.72f, 0.36f));
        Sprite iconBoxSp = EldaraItemIconFactory.GetRoundedPanelSprite(13, false, true, new Color(0.88f, 0.74f, 0.42f, 0.52f));
        Sprite btnSp     = EldaraItemIconFactory.GetRoundedPanelSprite(12, true,  true, new Color(0.55f, 0.94f, 0.64f, 0.68f));
        Sprite closeSp   = EldaraItemIconFactory.GetRoundedPanelSprite(12, true,  true, new Color(1.00f, 0.58f, 0.58f, 0.72f));
        Sprite tasSp     = EldaraItemIconFactory.GetRoundedPanelSprite(12, true,  true, new Color(0.92f, 0.78f, 0.45f, 0.68f));

        // Kartu Utama (1180 x 800)
        windowRoot = MakeRoundedPanel(canvasGo.transform, "CraftingWindowCard", Vector2.zero, new Vector2(1180f, 800f), cardColor, cardSp);
        var cardShadow = windowRoot.AddComponent<Shadow>();
        cardShadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        cardShadow.effectDistance = new Vector2(0f, -10f);

        // Header Bar (Y: +334)
        var header = MakeRoundedPanel(windowRoot.transform, "HeaderBar", new Vector2(0f, 334f), new Vector2(1116f, 74f),
            new Color(0.09f, 0.125f, 0.205f, 0.96f), headerSp);

        MakeCrispText(header.transform, "Title", "MEJA KERAJINAN ELDARA",
            new Vector2(-240f, 0f), new Vector2(580f, 44f), 28f, FontStyles.Bold, goldColor, TextAlignmentOptions.MidlineLeft);

        // Tombol cepat pindah ke Tas [I]
        var toBagGo = MakeRoundedPanel(header.transform, "OpenBagBtn", new Vector2(342f, 0f), new Vector2(190f, 44f),
            new Color(0.14f, 0.19f, 0.30f, 0.96f), tasSp);
        var toBagBtn = toBagGo.AddComponent<Button>();
        DisableNav(toBagBtn);
        toBagBtn.onClick.AddListener(() =>
        {
            SetOpen(false);
            if (InventoryUI.Instance != null) InventoryUI.Instance.SetOpen(true);
        });
        MakeCrispText(toBagGo.transform, "Label", "Buka Tas [I]",
            Vector2.zero, new Vector2(180f, 36f), 17f, FontStyles.Bold, goldColor, TextAlignmentOptions.Center, useShadow: false);

        var closeGo = MakeRoundedPanel(header.transform, "CloseBtn", new Vector2(516f, 0f), new Vector2(48f, 48f),
            new Color(0.76f, 0.20f, 0.24f, 0.96f), closeSp);
        var closeBtn = closeGo.AddComponent<Button>();
        DisableNav(closeBtn);
        closeBtn.onClick.AddListener(Close);
        MakeCrispText(closeGo.transform, "X", "X",
            Vector2.zero, new Vector2(44f, 44f), 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

        // Petunjuk alur survival singkat
        MakeCrispText(windowRoot.transform, "TipBar",
            "Tebang pohon (Klik Kiri) untuk Kayu  •  Tambang batu untuk Batu/Bijih  •  Tebas semak untuk Benih Gandum  •  [C] Tutup",
            new Vector2(0f, 272f), new Vector2(1110f, 28f), 16f, FontStyles.Italic, new Color(0.78f, 0.84f, 0.94f, 0.90f), TextAlignmentOptions.Center);

        // Grid 3 kolom x 3 baris (9 resep lengkap!)
        rowVisuals.Clear();
        const int cols = 3;
        const float cellW = 358f;
        const float cellH = 186f;
        const float gapX  = 21f;
        const float gapY  = 18f;
        float startX = -((cols - 1) * (cellW + gapX)) * 0.5f;
        float startY = 148f;

        for (int i = 0; i < Recipes.Length; i++)
        {
            int r = i / cols;
            int c = i % cols;
            float cx = startX + c * (cellW + gapX);
            float cy = startY - r * (cellH + gapY);

            var recipe = Recipes[i];
            var def = ItemDatabase.Get(recipe.outputId);
            string titleStr = recipe.outputQty > 1 ? $"{def.name} (x{recipe.outputQty})" : def.name;

            var card = MakeRoundedPanel(windowRoot.transform, $"Recipe_{recipe.outputId}", new Vector2(cx, cy), new Vector2(cellW, cellH),
                new Color(0.08f, 0.11f, 0.18f, 0.95f), rowSp);

            // Ikon item 128x128 di kiri atas kartu resep
            var iBox = MakeRoundedPanel(card.transform, "IconBox", new Vector2(-124f, 34f), new Vector2(74f, 74f),
                new Color(0.11f, 0.15f, 0.24f, 0.98f), iconBoxSp);
            var imgGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(iBox.transform, false);
            var iRt = imgGo.GetComponent<RectTransform>();
            iRt.anchorMin = iRt.anchorMax = iRt.pivot = new Vector2(0.5f, 0.5f);
            iRt.sizeDelta = new Vector2(58f, 58f);
            var icImg = imgGo.GetComponent<Image>();
            icImg.sprite = def.GetSprite();
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // Nama & kegunaan singkat
            MakeCrispText(card.transform, "Name", titleStr,
                new Vector2(44f, 50f), new Vector2(236f, 30f), 17f, FontStyles.Bold, goldColor, TextAlignmentOptions.MidlineLeft);

            MakeCrispText(card.transform, "Desc", recipe.subtitle,
                new Vector2(44f, 18f), new Vector2(236f, 34f), 13.5f, FontStyles.Italic, new Color(0.80f, 0.85f, 0.93f, 0.92f), TextAlignmentOptions.TopLeft, wrap: true);

            // Daftar bahan (diperbarui dinamis hijau/merah)
            var reqTxt = MakeCrispText(card.transform, "Req", "",
                new Vector2(0f, -24f), new Vector2(326f, 28f), 14.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);

            // Tombol Buat
            var btnGo = MakeRoundedPanel(card.transform, "CraftBtn", new Vector2(0f, -64f), new Vector2(326f, 40f),
                new Color(0.14f, 0.48f, 0.26f, 0.96f), btnSp);
            var btn = btnGo.AddComponent<Button>();
            DisableNav(btn);
            var btnLabel = MakeCrispText(btnGo.transform, "BtnTxt", "Buat",
                Vector2.zero, new Vector2(300f, 32f), 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

            int capturedIndex = i;
            btn.onClick.AddListener(() => TryCraft(capturedIndex));

            rowVisuals.Add(new RecipeRowVisual
            {
                recipe = recipe,
                reqText = reqTxt,
                craftBtn = btn,
                craftBtnBg = btnGo.GetComponent<Image>(),
                craftBtnLabel = btnLabel
            });
        }
    }

    private void RefreshRecipes()
    {
        for (int i = 0; i < rowVisuals.Count; i++)
        {
            var rv = rowVisuals[i];
            bool canCraft = true;
            string reqLine = "Bahan: ";

            for (int j = 0; j < rv.recipe.inputs.Length; j++)
            {
                var ing = rv.recipe.inputs[j];
                int have = Inventory.Instance != null ? Inventory.Instance.Count(ing.itemId) : 0;
                bool ok = have >= ing.count;
                if (!ok) canCraft = false;

                var ingDef = ItemDatabase.Get(ing.itemId);
                string shortName = ingDef != null ? ShortIngredientName(ing.itemId, ingDef.name) : ing.itemId;
                string colHex = ok ? "#58F287" : "#FF7070";
                if (j > 0) reqLine += "  +  ";
                reqLine += $"<color={colHex}>{have}/{ing.count} {shortName}</color>";
            }

            rv.reqText.text = reqLine;
            rv.craftBtn.interactable = canCraft;
            rv.craftBtnBg.color = canCraft
                ? new Color(0.15f, 0.52f, 0.28f, 0.98f)
                : new Color(0.16f, 0.19f, 0.26f, 0.85f);
            rv.craftBtnLabel.text = canCraft ? "Buat Sekarang" : "Bahan Belum Cukup";
            rv.craftBtnLabel.color = canCraft ? Color.white : new Color(0.65f, 0.70f, 0.78f, 0.75f);
        }
    }

    private void TryCraft(int index)
    {
        if (Inventory.Instance == null || index < 0 || index >= Recipes.Length) return;
        var recipe = Recipes[index];

        foreach (var ing in recipe.inputs)
        {
            if (!Inventory.Instance.Has(ing.itemId, ing.count))
            {
                RefreshRecipes();
                return;
            }
        }

        foreach (var ing in recipe.inputs)
            Inventory.Instance.Remove(ing.itemId, ing.count);

        Inventory.Instance.Add(recipe.outputId, recipe.outputQty);
        HotbarHUD.AddExperience(10f);
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.68f);

        RefreshRecipes();
    }

    private static string ShortIngredientName(string id, string fullName) => id switch
    {
        "wood"     => "Kayu",
        "stone"    => "Batu",
        "iron_ore" => "Bijih Besi",
        "wheat"    => "Gandum",
        _          => fullName
    };

    private static GameObject MakeRoundedPanel(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sp)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sp;
        img.type = Image.Type.Sliced;
        img.color = color;
        return go;
    }

    private static TextMeshProUGUI MakeCrispText(Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color color, TextAlignmentOptions align, bool useShadow = true, bool wrap = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: useShadow);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.richText = true;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = wrap ? TextOverflowModes.Truncate : TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void DisableNav(Selectable sel)
    {
        if (sel == null) return;
        var nav = sel.navigation;
        nav.mode = Navigation.Mode.None;
        sel.navigation = nav;
    }
}
