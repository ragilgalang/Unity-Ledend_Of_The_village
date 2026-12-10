using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// HUD Bidikan Tengah (Crosshair Dinamis), Bilah Progres Tebang/Tambang/Panah,
/// Info Target (Pohon / Batu / Semak / Lahan Kebun), dan Hitmarker Serangan.
/// - Menggunakan TextMeshPro SDF tajam dan sprite membulat halus dari EldaraItemIconFactory.
/// - Otomatis terpasang di semua scene gameplay & bersembunyi saat menu/dialog aktif.
/// </summary>
public class EldaraGameplayHUD : MonoBehaviour
{
    public static EldaraGameplayHUD Instance { get; private set; }

    private GameObject canvasGo;
    private CanvasGroup rootGroup;

    // Crosshair Dinamis (4 garis tipis + titik tengah)
    private Image dotImg;
    private readonly RectTransform[] tickRts = new RectTransform[4];
    private readonly Image[] tickImgs = new Image[4];

    // Hitmarker X & Vignette Luka Merah
    private CanvasGroup hitmarkerGroup;
    private readonly Image[] hitLines = new Image[4];
    private float hitmarkerTimer;
    private Image hurtVignetteImg;
    private Sprite hurtVignetteSprite;
    private float hurtFlashAlpha;
    private Health trackedPlayerHealth;
    private bool hasTrackedHp;
    private float lastTrackedHp;

    // Info Target & Bar Progres di bawah crosshair
    private GameObject infoPillGo;
    private CanvasGroup infoPillGroup;
    private RectTransform infoPillRt;
    private TextMeshProUGUI targetTitleText;
    private TextMeshProUGUI targetHintText;
    private GameObject progTrackGo;
    private RectTransform progFillRt;
    private Image progFillImg;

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
            if (Instance != null && Instance.canvasGo != null)
                Instance.canvasGo.SetActive(false);
            return;
        }
        var hud = EnsureExists();
        if (hud != null && hud.canvasGo != null)
        {
            hud.canvasGo.SetActive(true);
            var cv = hud.canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
            hud.trackedPlayerHealth = null;
            hud.hasTrackedHp = false;
            hud.hurtFlashAlpha = 0f;
        }
    }

    public static EldaraGameplayHUD EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraGameplayHUD>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[EldaraGameplayHUD]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraGameplayHUD>();
        return Instance;
    }

    public static void FlashHitmarker(bool isCrit)
    {
        var hud = EnsureExists();
        if (hud == null) return;
        hud.hitmarkerTimer = isCrit ? 0.24f : 0.16f;
        Color col = isCrit ? new Color(1.00f, 0.86f, 0.26f, 1f) : new Color(1.00f, 0.96f, 0.94f, 1f);
        for (int i = 0; i < hud.hitLines.Length; i++)
        {
            if (hud.hitLines[i] != null) hud.hitLines[i].color = col;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void BuildUI()
    {
        canvasGo = new GameObject("EldaraGameplayHUDCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 51;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // ── 0. VIGNETTE MERAH SAAT KI WIRA TERKENA SERANGAN ──
        var hurtGo = new GameObject("HurtVignette", typeof(RectTransform), typeof(Image));
        hurtGo.transform.SetParent(canvasGo.transform, false);
        var hurtRt = hurtGo.GetComponent<RectTransform>();
        hurtRt.anchorMin = Vector2.zero; hurtRt.anchorMax = Vector2.one;
        hurtRt.offsetMin = Vector2.zero; hurtRt.offsetMax = Vector2.zero;
        hurtVignetteImg = hurtGo.GetComponent<Image>();
        hurtVignetteImg.sprite = GetOrCreateHurtVignetteSprite();
        hurtVignetteImg.color = new Color(0.88f, 0.08f, 0.08f, 0f);
        hurtVignetteImg.raycastTarget = false;

        var rootGo = new GameObject("CrosshairRoot", typeof(RectTransform), typeof(CanvasGroup));
        rootGo.transform.SetParent(canvasGo.transform, false);
        var rRt = rootGo.GetComponent<RectTransform>();
        rRt.anchorMin = Vector2.zero; rRt.anchorMax = Vector2.one;
        rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
        rootGroup = rootGo.GetComponent<CanvasGroup>();
        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;

        Sprite circleSp  = EldaraItemIconFactory.GetCircleSprite();
        Sprite capsuleSp = EldaraItemIconFactory.GetCapsuleSprite();

        // ── 1. TITIK & 4 GARIS BIDIKAN TENGAH (CROSSHAIR) ──
        var dotGo = new GameObject("CenterDot", typeof(RectTransform), typeof(Image));
        dotGo.transform.SetParent(rootGo.transform, false);
        SetCenter(dotGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(5f, 5f));
        dotImg = dotGo.GetComponent<Image>();
        dotImg.sprite = circleSp;
        dotImg.color = new Color(1f, 1f, 1f, 0.90f);
        dotImg.raycastTarget = false;

        Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        for (int i = 0; i < 4; i++)
        {
            var tGo = new GameObject("Tick_" + i, typeof(RectTransform), typeof(Image));
            tGo.transform.SetParent(rootGo.transform, false);
            var tRt = tGo.GetComponent<RectTransform>();
            bool vertical = i < 2;
            SetCenter(tRt, dirs[i] * 10f, vertical ? new Vector2(2.2f, 8f) : new Vector2(8f, 2.2f));
            var img = tGo.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.78f);
            img.raycastTarget = false;
            var sh = tGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(1f, -1f);
            tickRts[i] = tRt;
            tickImgs[i] = img;
        }

        // ── 2. HITMARKER (X SINGKAT SAAT SERANGAN MENGENAI MUSUH) ──
        var hmGo = new GameObject("Hitmarker", typeof(RectTransform), typeof(CanvasGroup));
        hmGo.transform.SetParent(rootGo.transform, false);
        SetCenter(hmGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(36f, 36f));
        hitmarkerGroup = hmGo.GetComponent<CanvasGroup>();
        hitmarkerGroup.alpha = 0f;

        float[] hmAngles = { 45f, 135f, 225f, 315f };
        for (int i = 0; i < 4; i++)
        {
            var lGo = new GameObject("HitLine_" + i, typeof(RectTransform), typeof(Image));
            lGo.transform.SetParent(hmGo.transform, false);
            var lRt = lGo.GetComponent<RectTransform>();
            Vector2 dir = Quaternion.Euler(0f, 0f, hmAngles[i]) * Vector2.right;
            SetCenter(lRt, dir * 10f, new Vector2(10f, 2.6f));
            lRt.localRotation = Quaternion.Euler(0f, 0f, hmAngles[i]);
            var img = lGo.GetComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            hitLines[i] = img;
        }

        // ── 3. KARTU INFO TARGET & BILAH PROGRES (TEPAT DI BAWAH CROSSHAIR) ──
        infoPillGo = new GameObject("TargetProgressPill", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        infoPillGo.transform.SetParent(rootGo.transform, false);
        infoPillRt = infoPillGo.GetComponent<RectTransform>();
        SetCenter(infoPillRt, new Vector2(0f, -72f), new Vector2(380f, 70f));

        var pillBg = infoPillGo.GetComponent<Image>();
        pillBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.92f, 0.78f, 0.44f, 0.55f));
        pillBg.type = Image.Type.Sliced;
        pillBg.color = new Color(0.05f, 0.07f, 0.12f, 0.84f);
        pillBg.raycastTarget = false;

        infoPillGroup = infoPillGo.GetComponent<CanvasGroup>();
        infoPillGroup.alpha = 0f;

        targetTitleText = MakeCrispText(infoPillGo.transform, "TargetTitle", "",
            new Vector2(0f, 15f), new Vector2(356f, 24f), 17f, FontStyles.Bold, new Color(0.98f, 0.86f, 0.48f, 1f));

        targetHintText = MakeCrispText(infoPillGo.transform, "TargetHint", "",
            new Vector2(0f, -6f), new Vector2(356f, 20f), 13.5f, FontStyles.Normal, new Color(0.86f, 0.90f, 0.96f, 0.95f));

        // Track bilah progres membulat halus
        progTrackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
        progTrackGo.transform.SetParent(infoPillGo.transform, false);
        SetCenter(progTrackGo.GetComponent<RectTransform>(), new Vector2(0f, -24f), new Vector2(332f, 8f));
        var ptImg = progTrackGo.GetComponent<Image>();
        ptImg.sprite = capsuleSp;
        ptImg.type = Image.Type.Sliced;
        ptImg.pixelsPerUnitMultiplier = 2.8f;
        ptImg.color = new Color(0.03f, 0.04f, 0.07f, 0.92f);
        ptImg.raycastTarget = false;

        var fillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(progTrackGo.transform, false);
        progFillRt = fillGo.GetComponent<RectTransform>();
        progFillRt.anchorMin = Vector2.zero;
        progFillRt.anchorMax = new Vector2(0f, 1f);
        progFillRt.offsetMin = Vector2.zero;
        progFillRt.offsetMax = Vector2.zero;
        progFillImg = fillGo.GetComponent<Image>();
        progFillImg.sprite = capsuleSp;
        progFillImg.type = Image.Type.Sliced;
        progFillImg.pixelsPerUnitMultiplier = 2.8f;
        progFillImg.color = new Color(0.96f, 0.80f, 0.34f, 1f);
        progFillImg.raycastTarget = false;
        progTrackGo.SetActive(false);
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (canvasGo != null && canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        float dt = Time.unscaledDeltaTime;

        UpdatePlayerHurtFeedback(dt);

        bool hidden =
            Time.timeScale <= 0.001f ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraCommandConsoleUI.IsAnyOpen ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (rootGroup != null)
        {
            float targetAlpha = hidden ? 0f : EldaraVideoSettings.EffectiveHudAlpha;
            rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, targetAlpha, dt * 12f);
        }

        if (hidden) return;

        // 1. Animasi hitmarker
        if (hitmarkerGroup != null)
        {
            if (hitmarkerTimer > 0f)
            {
                hitmarkerTimer = Mathf.Max(0f, hitmarkerTimer - dt);
                hitmarkerGroup.alpha = Mathf.Clamp01(hitmarkerTimer / 0.14f);
            }
            else if (hitmarkerGroup.alpha > 0f)
            {
                hitmarkerGroup.alpha = 0f;
            }
        }

        // 2. Kumpulkan status dari Bow / Harvest / Farming
        var combat = PlayerCombat.Instance;
        var harvest = HarvestableWorldSystem.Instance;
        var farm = EldaraFarmingSystem.Instance;

        bool drawingBow = combat != null && combat.IsDrawingBow;
        float bowCharge = drawingBow ? combat.BowCharge01 : 0f;

        // Dinamika crosshair (merapat & berkilau emas saat menarik busur!)
        float targetSpread = drawingBow ? Mathf.Lerp(16f, 6f, bowCharge) : (harvest != null && harvest.HasTarget ? 11.5f : 10f);
        Color crossCol = drawingBow && bowCharge >= 0.90f
            ? new Color(1.00f, 0.86f, 0.30f, 0.98f)
            : new Color(1f, 1f, 1f, 0.84f);

        Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        for (int i = 0; i < 4; i++)
        {
            if (tickRts[i] != null)
                tickRts[i].anchoredPosition = Vector2.Lerp(tickRts[i].anchoredPosition, dirs[i] * targetSpread, dt * 20f);
            if (tickImgs[i] != null)
                tickImgs[i].color = Color.Lerp(tickImgs[i].color, crossCol, dt * 16f);
        }
        if (dotImg != null) dotImg.color = crossCol;

        // 3. Tentukan isi kartu info & bilah progres di bawah crosshair
        string title = null;
        string hint = null;
        bool showBar = false;
        float barVal = 0f;
        Color barCol = new Color(0.96f, 0.80f, 0.34f, 1f);

        if (drawingBow)
        {
            int arrows = Inventory.Instance != null ? Inventory.Instance.Count("arrow") : 0;
            bool full = bowCharge >= 0.90f;
            title = full ? "Busur Penuh (KRITIS!)" : "Menarik Busur Pemburu";
            hint  = $"Lepas tombol untuk menembak  •  Anak Panah: {arrows}";
            showBar = true;
            barVal = bowCharge;
            barCol = full ? new Color(1.00f, 0.84f, 0.24f, 1f) : new Color(0.45f, 0.92f, 0.42f, 1f);
        }
        else if (harvest != null && harvest.HasTarget)
        {
            title = harvest.CurrentTargetName;
            hint  = harvest.CurrentActionHint;
            showBar = harvest.IsActivelyHarvesting && harvest.Progress01 > 0.01f;
            barVal = harvest.Progress01;
            barCol = harvest.CurrentKind == HarvestableWorldSystem.HarvestKind.Tree
                ? new Color(0.95f, 0.72f, 0.30f, 1f)
                : (harvest.CurrentKind == HarvestableWorldSystem.HarvestKind.Rock
                    ? new Color(0.55f, 0.82f, 1.00f, 1f)
                    : (harvest.CurrentKind == HarvestableWorldSystem.HarvestKind.Watermelon
                        ? new Color(0.95f, 0.34f, 0.36f, 1f)
                        : new Color(0.48f, 0.94f, 0.44f, 1f)));
        }
        else if (farm != null && !string.IsNullOrEmpty(farm.CurrentFarmLabel))
        {
            title = farm.CurrentFarmLabel;
            hint  = farm.CurrentFarmHint;
            showBar = false;
        }
        else if (HotbarHUD.Instance != null && HotbarHUD.Instance.SelectedItemId == "bow_hunter")
        {
            int arrows = Inventory.Instance != null ? Inventory.Instance.Count("arrow") : 0;
            title = $"Busur Pemburu  •  Panah: {arrows}";
            hint  = arrows > 0 ? "[Tahan Klik Kanan / Kiri] Tarik & Lepas untuk Memanah" : "Panah habis! Tekan [C] untuk membuat Anak Panah";
            showBar = false;
        }

        bool showPill = !string.IsNullOrEmpty(title);
        if (infoPillGroup != null)
            infoPillGroup.alpha = Mathf.MoveTowards(infoPillGroup.alpha, showPill ? 1f : 0f, dt * 14f);

        if (showPill)
        {
            if (targetTitleText != null) targetTitleText.text = title;
            if (targetHintText != null)  targetHintText.text  = hint ?? "";
            if (progTrackGo != null)     progTrackGo.SetActive(showBar);
            if (infoPillRt != null)      infoPillRt.sizeDelta = new Vector2(400f, showBar ? 74f : 56f);

            if (targetTitleText != null) targetTitleText.rectTransform.anchoredPosition = new Vector2(0f, showBar ? 18f : 11f);
            if (targetHintText != null)  targetHintText.rectTransform.anchoredPosition  = new Vector2(0f, showBar ? -3f : -11f);

            if (showBar && progFillRt != null && progFillImg != null)
            {
                progFillRt.anchorMax = new Vector2(Mathf.Clamp(barVal, 0.04f, 1f), 1f);
                progFillImg.color = barCol;
            }
        }
    }

    private static void SetCenter(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static TextMeshProUGUI MakeCrispText(Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        SetCenter(go.GetComponent<RectTransform>(), pos, size);

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: true);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private void UpdatePlayerHurtFeedback(float dt)
    {
        if (trackedPlayerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                trackedPlayerHealth = pc.GetComponent<Health>()
                    ?? pc.GetComponentInChildren<Health>()
                    ?? pc.GetComponentInParent<Health>();
                hasTrackedHp = false;
            }
        }

        if (trackedPlayerHealth != null)
        {
            float cur = trackedPlayerHealth.Current;
            if (!hasTrackedHp)
            {
                lastTrackedHp = cur;
                hasTrackedHp = true;
            }
            else if (cur < lastTrackedHp - 0.01f)
            {
                if (Time.timeSinceLevelLoad > 0.5f)
                {
                    hurtFlashAlpha = Mathf.Max(hurtFlashAlpha, 0.62f);
                    EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlayerHurt, 0.72f, 0.10f);
                }
                lastTrackedHp = cur;
            }
            else
            {
                lastTrackedHp = cur;
            }
        }

        if (hurtVignetteImg != null)
        {
            if (hurtFlashAlpha > 0.001f)
            {
                hurtFlashAlpha = Mathf.MoveTowards(hurtFlashAlpha, 0f, dt * 1.9f);
                hurtVignetteImg.color = new Color(0.88f, 0.08f, 0.08f, hurtFlashAlpha);
            }
            else if (hurtVignetteImg.color.a > 0f)
            {
                hurtVignetteImg.color = new Color(0.88f, 0.08f, 0.08f, 0f);
            }
        }
    }

    private Sprite GetOrCreateHurtVignetteSprite()
    {
        if (hurtVignetteSprite != null) return hurtVignetteSprite;
        const int sz = 64;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x - half) / half;
                float ny = (y - half) / half;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01((r - 0.52f) / 0.68f);
                a = a * a;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        hurtVignetteSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        return hurtVignetteSprite;
    }
}
