using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Widget Jam & Siklus Hari/Malam bergaya RPG Modern Membulat untuk Legenda Desa Eldara.
/// - Otomatis menggantikan teks jam polos lama di tengah atas dan memindahkannya ke sudut kiri atas
///   tepat di bawah kotak Koordinat / Hari Bermain (atau tepat di bawah 10 Hati jika keduanya mati).
/// - Menggunakan TextMeshPro SDF vektor sehingga seluruh teks tetap tajam di segala resolusi/skala.
/// - Menampilkan medali ikon Matahari/Fajar/Senja/Bulan 128x128 anti-aliased, jam digital tajam,
///   lencana fase waktu membulat halus, penghitung hari, dan bilah progres 24 jam.
/// - Tetap mempertahankan field serialized (timeText, dial) agar kompatibel 100% dengan SceneSetupTool.
/// </summary>
public class ClockUI : MonoBehaviour
{
    [SerializeField] TMP_Text timeText;
    [SerializeField] RectTransform dial;   // opsional: kompatibilitas prefab/scene lama

    private static ClockUI globalHud;
    private bool isGlobalHud;

    // UI References (khusus instance globalHud)
    private GameObject canvasGo;
    private CanvasGroup rootGroup;
    private RectTransform cardRt;
    private Image cardBg;
    private Image medallionRingImg;
    private Image medallionSkyImg;
    private Image phaseIconImg;
    private RectTransform phaseIconRt;
    private TextMeshProUGUI clockTimeText;
    private Image phaseBadgeBg;
    private TextMeshProUGUI phaseBadgeText;
    private TextMeshProUGUI dayLabelText;
    private TextMeshProUGUI subPeriodText;
    private RectTransform cycleFillRt;
    private Image cycleFillImg;
    private RectTransform cyclePipRt;
    private Image cyclePipImg;

    private TimePhase lastPhase = (TimePhase)(-1);
    private WeatherSystem.WeatherType lastWeather = (WeatherSystem.WeatherType)(-1);
    private int lastDay = -1;
    private int lastMinute = -1;
    private float currentCardY = -64f;
    private bool cardYSnapped = false;

    private Color curSkyColor;
    private Color curAccentColor;
    private Color curBadgeBgColor;

    private const float CardWidth  = 332f;
    private const float CardHeight = 80f;
    private const float CycleTrackWidth = 232f;
    private const float CycleTrackLeftX = -82f;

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
        EnsureGlobalHud();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (globalHud != null && globalHud.canvasGo != null)
            {
                var cv = globalHud.canvasGo.GetComponent<Canvas>();
                if (cv) cv.enabled = false;
                globalHud.canvasGo.SetActive(false);
            }
            return;
        }

        var hud = EnsureGlobalHud();
        if (hud != null) hud.OnGameplaySceneReady();
    }

    public static ClockUI EnsureGlobalHud()
    {
        if (!Application.isPlaying) return globalHud;
        if (globalHud != null && globalHud.gameObject != null) return globalHud;

        var go = new GameObject("[EldaraClockHUD]");
        DontDestroyOnLoad(go);
        globalHud = go.AddComponent<ClockUI>();
        globalHud.isGlobalHud = true;
        globalHud.InitializeGlobalHud();
        return globalHud;
    }

    private void Awake()
    {
        if (timeText != null) timeText.enabled = false;
    }

    private void Start()
    {
        if (!isGlobalHud)
        {
            HideLegacyClockText();
            if (SceneManager.GetActiveScene().name != "MainMenu")
                EnsureGlobalHud();
        }
    }

    private void OnDestroy()
    {
        if (globalHud == this) globalHud = null;
    }

    private void HideLegacyClockText()
    {
        if (timeText != null) timeText.enabled = false;
        var legacy = GameObject.Find("ClockText");
        if (legacy != null)
        {
            var tmp = legacy.GetComponent<TMP_Text>();
            if (tmp != null) tmp.enabled = false;
        }
    }

    private void InitializeGlobalHud()
    {
        BuildUI();
        OnGameplaySceneReady();
    }

    private void OnGameplaySceneReady()
    {
        HideLegacyClockText();
        if (canvasGo == null) BuildUI();
        if (canvasGo != null)
        {
            canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }

        lastPhase = (TimePhase)(-1);
        lastDay = -1;
        lastMinute = -1;
        cardYSnapped = false;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PEMBANGUNAN WIDGET JAM FANTASI MEMBULAT (POJOK KIRI ATAS DI BAWAH KOORDINAT)
    // ─────────────────────────────────────────────────────────────────────────
    private void BuildUI()
    {
        if (canvasGo != null) return;

        canvasGo = new GameObject("EldaraClockHUDCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 53;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Kartu kaca gelap membulat elegan di kiri atas (tepat di bawah Koordinat / Hati)
        var cardGo = new GameObject("EldaraClockCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        cardGo.transform.SetParent(canvasGo.transform, false);
        cardRt = cardGo.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0f, 1f);
        cardRt.anchorMax = new Vector2(0f, 1f);
        cardRt.pivot     = new Vector2(0f, 1f);
        currentCardY = -(CoordinatesHUD.GetBottomEdgeFromTop() + 10f);
        cardRt.anchoredPosition = new Vector2(22f, currentCardY);
        cardRt.sizeDelta = new Vector2(CardWidth, CardHeight);

        cardBg = cardGo.GetComponent<Image>();
        cardBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.94f, 0.80f, 0.44f, 0.65f));
        cardBg.type = Image.Type.Sliced;
        cardBg.color = new Color(0.055f, 0.08f, 0.14f, 0.88f);
        cardBg.raycastTarget = false;

        var cardShadow = cardGo.AddComponent<Shadow>();
        cardShadow.effectColor = new Color(0f, 0f, 0f, 0.58f);
        cardShadow.effectDistance = new Vector2(0f, -4f);

        rootGroup = cardGo.GetComponent<CanvasGroup>();
        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;

        Sprite circleSp  = EldaraItemIconFactory.GetCircleSprite();
        Sprite capsuleSp = EldaraItemIconFactory.GetCapsuleSprite();

        // ── 1. MEDALI LANGIT KIRI (MATAHARI / FAJAR / SENJA / BULAN SABIT) ──
        var ringGo = new GameObject("MedallionRing", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(cardGo.transform, false);
        var ringRt = ringGo.GetComponent<RectTransform>();
        SetCenterRect(ringRt, new Vector2(-124f, 0f), new Vector2(58f, 58f));
        medallionRingImg = ringGo.GetComponent<Image>();
        medallionRingImg.sprite = circleSp;
        medallionRingImg.color = new Color(0.94f, 0.80f, 0.44f, 0.82f);
        medallionRingImg.raycastTarget = false;

        var skyGo = new GameObject("MedallionSky", typeof(RectTransform), typeof(Image));
        skyGo.transform.SetParent(ringGo.transform, false);
        var skyRt = skyGo.GetComponent<RectTransform>();
        SetCenterRect(skyRt, Vector2.zero, new Vector2(52f, 52f));
        medallionSkyImg = skyGo.GetComponent<Image>();
        medallionSkyImg.sprite = circleSp;
        medallionSkyImg.color = new Color(0.11f, 0.34f, 0.56f, 1f);
        medallionSkyImg.raycastTarget = false;

        var iconGo = new GameObject("PhaseIcon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(skyGo.transform, false);
        phaseIconRt = iconGo.GetComponent<RectTransform>();
        SetCenterRect(phaseIconRt, Vector2.zero, new Vector2(44f, 44f));
        phaseIconImg = iconGo.GetComponent<Image>();
        phaseIconImg.sprite = EldaraItemIconFactory.GetTimePhaseIcon(TimePhase.Day);
        phaseIconImg.preserveAspect = true;
        phaseIconImg.raycastTarget = false;

        // ── 2. BARIS ATAS: JAM DIGITAL VEKTOR TAJAM + LENCANA FASE PIL MEMBULAT HALUS ──
        clockTimeText = MakeCrispText(cardGo.transform, "ClockTimeText", "07:00",
            new Vector2(-26f, 16f), new Vector2(112f, 34f), 28f, FontStyles.Bold,
            new Color(1f, 0.99f, 0.96f, 1f), TextAlignmentOptions.MidlineLeft, useShadow: true);

        var badgeGo = new GameObject("PhaseBadge", typeof(RectTransform), typeof(Image));
        badgeGo.transform.SetParent(cardGo.transform, false);
        var badgeRt = badgeGo.GetComponent<RectTransform>();
        SetCenterRect(badgeRt, new Vector2(100f, 16f), new Vector2(100f, 26f));
        phaseBadgeBg = badgeGo.GetComponent<Image>();
        phaseBadgeBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.96f, 0.80f, 0.36f, 0.55f));
        phaseBadgeBg.type = Image.Type.Sliced;
        phaseBadgeBg.pixelsPerUnitMultiplier = 2.0f;
        phaseBadgeBg.color = new Color(0.42f, 0.32f, 0.09f, 0.92f);
        phaseBadgeBg.raycastTarget = false;

        phaseBadgeText = MakeCrispText(badgeGo.transform, "PhaseBadgeText", "SIANG",
            Vector2.zero, new Vector2(92f, 24f), 13.5f, FontStyles.Bold,
            new Color(1f, 0.96f, 0.78f, 1f), TextAlignmentOptions.Center, useShadow: false);
        phaseBadgeText.characterSpacing = 1.6f;

        // ── 3. BARIS TENGAH: HARI KE-N + PERIODE WAKTU ──
        dayLabelText = MakeCrispText(cardGo.transform, "DayLabelText", "Hari ke-1",
            new Vector2(-26f, -8f), new Vector2(112f, 22f), 16f, FontStyles.Bold,
            new Color(0.97f, 0.83f, 0.45f, 1f), TextAlignmentOptions.MidlineLeft, useShadow: true);

        subPeriodText = MakeCrispText(cardGo.transform, "SubPeriodText", "Pagi Cerah",
            new Vector2(92f, -8f), new Vector2(116f, 22f), 14.5f, FontStyles.Italic,
            new Color(0.79f, 0.85f, 0.94f, 0.96f), TextAlignmentOptions.MidlineRight, useShadow: true);

        // ── 4. BARIS BAWAH: BILAH PROGRES SIKLUS 24 JAM + TITIK CAHAYA ──
        var trackGo = new GameObject("CycleTrack", typeof(RectTransform), typeof(Image));
        trackGo.transform.SetParent(cardGo.transform, false);
        var trackRt = trackGo.GetComponent<RectTransform>();
        SetCenterRect(trackRt, new Vector2(34f, -26f), new Vector2(CycleTrackWidth, 6f));
        var trackImg = trackGo.GetComponent<Image>();
        trackImg.sprite = capsuleSp;
        trackImg.type = Image.Type.Sliced;
        trackImg.pixelsPerUnitMultiplier = 3.2f;
        trackImg.color = new Color(0.03f, 0.05f, 0.09f, 0.92f);
        trackImg.raycastTarget = false;

        var fillGo = new GameObject("CycleFill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(trackGo.transform, false);
        cycleFillRt = fillGo.GetComponent<RectTransform>();
        cycleFillRt.anchorMin = Vector2.zero;
        cycleFillRt.anchorMax = new Vector2(0.3f, 1f);
        cycleFillRt.offsetMin = Vector2.zero;
        cycleFillRt.offsetMax = Vector2.zero;
        cycleFillImg = fillGo.GetComponent<Image>();
        cycleFillImg.sprite = capsuleSp;
        cycleFillImg.type = Image.Type.Sliced;
        cycleFillImg.pixelsPerUnitMultiplier = 3.2f;
        cycleFillImg.color = new Color(0.96f, 0.80f, 0.34f, 1f);
        cycleFillImg.raycastTarget = false;

        var pipGo = new GameObject("CyclePip", typeof(RectTransform), typeof(Image));
        pipGo.transform.SetParent(cardGo.transform, false);
        cyclePipRt = pipGo.GetComponent<RectTransform>();
        SetCenterRect(cyclePipRt, new Vector2(CycleTrackLeftX, -26f), new Vector2(10f, 10f));
        cyclePipImg = pipGo.GetComponent<Image>();
        cyclePipImg.sprite = circleSp;
        cyclePipImg.color = new Color(1f, 0.97f, 0.82f, 1f);
        cyclePipImg.raycastTarget = false;

        curSkyColor = new Color(0.11f, 0.34f, 0.56f, 1f);
        curAccentColor = new Color(0.96f, 0.80f, 0.36f, 1f);
        curBadgeBgColor = new Color(0.42f, 0.32f, 0.09f, 0.92f);
    }

    private void Update()
    {
        if (!isGlobalHud)
        {
            if (timeText != null && timeText.enabled) timeText.enabled = false;
            return;
        }

        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (canvasGo != null && canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        var c = DayNightCycle.Instance;
        if (c == null)
        {
            if (rootGroup != null) rootGroup.alpha = 0f;
            return;
        }

        if (canvasGo != null && !canvasGo.activeSelf)
        {
            canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }

        float dt = Time.unscaledDeltaTime;

        // 1. Posisikan mulus tepat di bawah Koordinat / Hari Bermain (atau tepat di bawah 10 Hati)
        if (cardRt != null)
        {
            float targetY = -(CoordinatesHUD.GetBottomEdgeFromTop() + 10f);
            if (!cardYSnapped)
            {
                currentCardY = targetY;
                cardYSnapped = true;
            }
            else
            {
                currentCardY = Mathf.Lerp(currentCardY, targetY, dt * 14f);
            }
            cardRt.anchoredPosition = new Vector2(22f, currentCardY);
        }

        // 2. Redupkan mulus saat Dialog, Pause Menu, atau Tas Penuh terbuka
        bool hiddenByOverlay =
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (rootGroup != null)
        {
            float targetAlpha = hiddenByOverlay ? 0f : EldaraVideoSettings.EffectiveHudAlpha;
            rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, targetAlpha, dt * 10f);
        }

        // 3. Perbarui jam digital, hari, dan periode waktu + cuaca aktif
        int h = Mathf.FloorToInt(c.Hour);
        int m = Mathf.FloorToInt((c.Hour - h) * 60f);
        int totalMin = h * 60 + m;
        var curWeather = WeatherSystem.Instance != null ? WeatherSystem.Instance.Current : WeatherSystem.WeatherType.Clear;

        if (totalMin != lastMinute || curWeather != lastWeather)
        {
            lastMinute = totalMin;
            lastWeather = curWeather;
            if (clockTimeText != null) clockTimeText.text = $"{h:00}:{m:00}";
            if (subPeriodText != null) subPeriodText.text = FormatPeriodWithWeather(GetSubPeriodLabel(c.Hour), curWeather);
        }

        if (c.DayCount != lastDay)
        {
            lastDay = c.DayCount;
            if (dayLabelText != null) dayLabelText.text = $"Hari ke-{c.DayCount}";
        }

        // 4. Perbarui ikon & tema warna fase waktu (Fajar / Siang / Senja / Malam)
        GetPhasePalette(c.Phase, out string badgeLabel, out Color targetSky, out Color targetAccent, out Color targetBadgeBg, out Color targetBadgeText);
        if (c.Phase != lastPhase)
        {
            lastPhase = c.Phase;
            if (phaseIconImg != null)
                phaseIconImg.sprite = EldaraItemIconFactory.GetTimePhaseIcon(c.Phase);
            if (phaseBadgeText != null)
            {
                phaseBadgeText.text = badgeLabel;
                phaseBadgeText.color = targetBadgeText;
            }
            if (cardBg != null)
            {
                cardBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: true, withBorder: true,
                    borderCol: new Color(targetAccent.r, targetAccent.g, targetAccent.b, 0.68f));
            }
            if (phaseBadgeBg != null)
            {
                phaseBadgeBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: true, withBorder: true,
                    borderCol: new Color(targetAccent.r, targetAccent.g, targetAccent.b, 0.55f));
            }
        }

        curSkyColor     = Color.Lerp(curSkyColor, targetSky, dt * 4f);
        curAccentColor  = Color.Lerp(curAccentColor, targetAccent, dt * 4f);
        curBadgeBgColor = Color.Lerp(curBadgeBgColor, targetBadgeBg, dt * 4f);

        if (medallionSkyImg != null)  medallionSkyImg.color  = curSkyColor;
        if (medallionRingImg != null) medallionRingImg.color = new Color(curAccentColor.r, curAccentColor.g, curAccentColor.b, 0.82f);
        if (phaseBadgeBg != null)     phaseBadgeBg.color     = curBadgeBgColor;
        if (cycleFillImg != null)     cycleFillImg.color     = curAccentColor;
        if (cyclePipImg != null)      cyclePipImg.color      = Color.Lerp(curAccentColor, Color.white, 0.58f);

        // 5. Animasi halus ikon medali (matahari berputar pelan, bulan bergoyang lembut)
        if (phaseIconRt != null)
        {
            if (c.Phase == TimePhase.Day)
            {
                phaseIconRt.Rotate(0f, 0f, -8f * dt);
                phaseIconRt.localScale = Vector3.one;
            }
            else if (c.Phase == TimePhase.Night)
            {
                float sway = Mathf.Sin(Time.unscaledTime * 1.35f) * 5.5f;
                phaseIconRt.localRotation = Quaternion.Euler(0f, 0f, sway);
                phaseIconRt.localScale = Vector3.one;
            }
            else
            {
                phaseIconRt.localRotation = Quaternion.identity;
                float breathe = 1f + Mathf.Sin(Time.unscaledTime * 1.8f) * 0.035f;
                phaseIconRt.localScale = Vector3.one * breathe;
            }
        }

        // 6. Progres siklus 24 jam + titik cahaya meluncur halus
        float norm = Mathf.Clamp01(c.NormalizedTime);
        if (cycleFillRt != null)
            cycleFillRt.anchorMax = new Vector2(Mathf.Clamp(norm, 0.03f, 1f), 1f);
        if (cyclePipRt != null)
            cyclePipRt.anchoredPosition = new Vector2(CycleTrackLeftX + norm * CycleTrackWidth, -26f);
    }

    private static string GetSubPeriodLabel(float h)
    {
        if (h >= 5f  && h < 6f)  return "Menjelang Fajar";
        if (h >= 6f  && h < 10f) return "Pagi Cerah";
        if (h >= 10f && h < 14f) return "Tengah Hari";
        if (h >= 14f && h < 17f) return "Sore Hangat";
        if (h >= 17f && h < 19f) return "Matahari Terbenam";
        if (h >= 19f && h < 23f) return "Malam Berbintang";
        if (h >= 23f || h < 3f)  return "Tengah Malam";
        return "Dini Hari";
    }

    private static string FormatPeriodWithWeather(string period, WeatherSystem.WeatherType w)
    {
        return w switch
        {
            WeatherSystem.WeatherType.Cloudy   => $"{period} • Mendung",
            WeatherSystem.WeatherType.Rain     => $"{period} • Hujan",
            WeatherSystem.WeatherType.Storm    => $"{period} • Hujan Petir",
            WeatherSystem.WeatherType.HeavyFog => $"{period} • Berkabut",
            WeatherSystem.WeatherType.Snow     => $"{period} • Salju",
            _                                  => period
        };
    }

    private static void GetPhasePalette(TimePhase phase, out string label, out Color sky, out Color accent, out Color badgeBg, out Color badgeTxt)
    {
        switch (phase)
        {
            case TimePhase.Dawn:
                label    = "FAJAR";
                sky      = new Color(0.27f, 0.17f, 0.34f, 1f);
                accent   = new Color(1.00f, 0.72f, 0.42f, 1f);
                badgeBg  = new Color(0.46f, 0.25f, 0.14f, 0.92f);
                badgeTxt = new Color(1.00f, 0.92f, 0.78f, 1f);
                break;

            case TimePhase.Dusk:
                label    = "SENJA";
                sky      = new Color(0.36f, 0.14f, 0.22f, 1f);
                accent   = new Color(1.00f, 0.48f, 0.30f, 1f);
                badgeBg  = new Color(0.48f, 0.18f, 0.13f, 0.92f);
                badgeTxt = new Color(1.00f, 0.88f, 0.78f, 1f);
                break;

            case TimePhase.Night:
                label    = "MALAM";
                sky      = new Color(0.06f, 0.11f, 0.24f, 1f);
                accent   = new Color(0.48f, 0.72f, 1.00f, 1f);
                badgeBg  = new Color(0.11f, 0.21f, 0.38f, 0.94f);
                badgeTxt = new Color(0.84f, 0.93f, 1.00f, 1f);
                break;

            default: // Day
                label    = "SIANG";
                sky      = new Color(0.11f, 0.34f, 0.56f, 1f);
                accent   = new Color(0.96f, 0.80f, 0.36f, 1f);
                badgeBg  = new Color(0.42f, 0.32f, 0.09f, 0.92f);
                badgeTxt = new Color(1.00f, 0.96f, 0.78f, 1f);
                break;
        }
    }

    private static void SetCenterRect(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static TextMeshProUGUI MakeCrispText(Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color color, TextAlignmentOptions align, bool useShadow)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        SetCenterRect(rt, pos, size);

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: useShadow);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
