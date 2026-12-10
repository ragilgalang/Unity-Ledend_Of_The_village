using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

/// <summary>
/// HUD Info Petualang di sudut kiri atas layar (tepat di bawah deretan 10 Hati HP):
/// - Baris 1 (opsional): Posisi: X, Y, Z | Arah Mata Angin (PlayerPrefs "eldara_show_coordinates", pintasan F3).
/// - Baris 2 (opsional): Jumlah hari bermain: N (PlayerPrefs "eldara_show_days_played").
/// Keduanya dapat dinyalakan atau dimatikan secara terpisah melalui Pengaturan (Main Menu & Pause Menu).
/// </summary>
public class CoordinatesHUD : MonoBehaviour
{
    public const string PrefsKey     = "eldara_show_coordinates";
    public const string DaysPrefsKey = "eldara_show_days_played";

    private static CoordinatesHUD instance;
    private static bool initialized;
    private static bool isEnabled;
    private static bool isDaysPlayedEnabled;

    public static event Action<bool> OnChanged;
    public static event Action<bool> OnDaysPlayedChanged;

    public static bool IsEnabled
    {
        get
        {
            if (!initialized) LoadFromPrefs();
            return isEnabled;
        }
    }

    public static bool IsDaysPlayedEnabled
    {
        get
        {
            if (!initialized) LoadFromPrefs();
            return isDaysPlayedEnabled;
        }
    }

    public static bool ShouldDisplayAny => IsEnabled || IsDaysPlayedEnabled;

    /// <summary>
    /// Jarak tepi bawah kotak Koordinat/Hari Bermain dari tepi atas kanvas 1920x1080
    /// agar widget Jam (ClockUI) selalu menempel rapi tepat di bawahnya tanpa pernah tumpang tindih.
    /// </summary>
    public static float GetBottomEdgeFromTop()
    {
        bool c = IsEnabled;
        bool d = IsDaysPlayedEnabled;
        if (c && d) return 142f; // -66 - 76
        if (c || d) return 110f; // -66 - 44
        return 54f;              // langsung di bawah bar 10 Hati (-18 - 36)
    }

    private static readonly string[] CompassNames =
    {
        "Utara", "Timur Laut", "Timur", "Tenggara",
        "Selatan", "Barat Daya", "Barat", "Barat Laut"
    };

    private GameObject canvasGo;
    private GameObject pillGo;
    private RectTransform pillRt;
    private CanvasGroup pillGroup;
    private TextMeshProUGUI infoText;
    private Transform playerTransform;

    private int lastX = int.MinValue;
    private int lastY = int.MinValue;
    private int lastZ = int.MinValue;
    private int lastDirIdx = -1;
    private int lastDayCount = -1;
    private bool lastShowCoord;
    private bool lastShowDays;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        LoadFromPrefs();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        var hud = EnsureInstance();
        if (hud != null) hud.RefreshVisibility();
    }

    private static void LoadFromPrefs()
    {
        isEnabled           = PlayerPrefs.GetInt(PrefsKey, 0) == 1;
        isDaysPlayedEnabled = PlayerPrefs.GetInt(DaysPrefsKey, 0) == 1;
        initialized = true;
    }

    public static void SetEnabled(bool enabled)
    {
        isEnabled = enabled;
        initialized = true;
        PlayerPrefs.SetInt(PrefsKey, enabled ? 1 : 0);
        PlayerPrefs.Save();

        ApplyVisibilityChange();
        OnChanged?.Invoke(enabled);
    }

    public static void SetDaysPlayedEnabled(bool enabled)
    {
        isDaysPlayedEnabled = enabled;
        initialized = true;
        PlayerPrefs.SetInt(DaysPrefsKey, enabled ? 1 : 0);
        PlayerPrefs.Save();

        ApplyVisibilityChange();
        OnDaysPlayedChanged?.Invoke(enabled);
    }

    private static void ApplyVisibilityChange()
    {
        if (Application.isPlaying && SceneManager.GetActiveScene().name != "MainMenu")
        {
            var hud = EnsureInstance();
            if (hud != null)
            {
                hud.RefreshVisibility();
                if (ShouldDisplayAny) hud.ForceRefreshText();
            }
        }
        else if (instance != null)
        {
            instance.RefreshVisibility();
        }
    }

    public static CoordinatesHUD EnsureInstance()
    {
        if (!Application.isPlaying) return instance;
        if (instance != null) return instance;

        var existing = FindFirstObjectByType<CoordinatesHUD>();
        if (existing != null)
        {
            instance = existing;
            return instance;
        }

        var go = new GameObject("[CoordinatesHUD]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CoordinatesHUD>();
        return instance;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        LoadFromPrefs();
        if (scene.name == "MainMenu")
        {
            if (instance != null) instance.RefreshVisibility();
            return;
        }

        var hud = EnsureInstance();
        if (hud != null)
        {
            hud.playerTransform = null;
            hud.ResetCache();
            hud.RefreshVisibility();
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        LoadFromPrefs();
        BuildUI();
        RefreshVisibility();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void BuildUI()
    {
        if (canvasGo != null) return;

        canvasGo = new GameObject("CoordinatesHUDCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 54;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Kaca gelap membulat halus tepat di bawah 10 Hati HP di pojok kiri atas (seperti referensi!)
        pillGo = new GameObject("CoordinatesPill", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        pillGo.transform.SetParent(canvasGo.transform, false);

        var bg = pillGo.GetComponent<Image>();
        bg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(12, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.90f, 0.76f, 0.44f, 0.48f));
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.05f, 0.07f, 0.12f, 0.78f);
        bg.raycastTarget = false;

        pillGroup = pillGo.GetComponent<CanvasGroup>();
        pillGroup.blocksRaycasts = false;
        pillGroup.interactable = false;

        pillRt = pillGo.GetComponent<RectTransform>();
        pillRt.anchorMin = new Vector2(0f, 1f);
        pillRt.anchorMax = new Vector2(0f, 1f);
        pillRt.pivot     = new Vector2(0f, 1f);
        pillRt.anchoredPosition = new Vector2(22f, -66f); // 12px di bawah deretan Hati (-18..-54)
        pillRt.sizeDelta = new Vector2(410f, 44f);

        var txtGo = new GameObject("CoordinatesText", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(pillGo.transform, false);

        infoText = txtGo.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(infoText, useShadow: true);
        infoText.fontSize = 21f;
        infoText.fontStyle = FontStyles.Bold;
        infoText.lineSpacing = 8f;
        infoText.color = new Color(0.98f, 0.98f, 0.96f, 1f);
        infoText.alignment = TextAlignmentOptions.MidlineLeft;
        infoText.textWrappingMode = TextWrappingModes.NoWrap;
        infoText.overflowMode = TextOverflowModes.Overflow;
        infoText.raycastTarget = false;
        infoText.text = "";

        var txtRt = infoText.rectTransform;
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(14f, 4f);
        txtRt.offsetMax = new Vector2(-14f, -4f);
    }

    public void RefreshVisibility()
    {
        if (canvasGo == null) BuildUI();
        bool show = ShouldDisplayAny && SceneManager.GetActiveScene().name != "MainMenu";
        if (canvasGo != null)
        {
            canvasGo.SetActive(show);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv != null) cv.enabled = show;
        }
        if (pillGo != null) pillGo.SetActive(show);
        if (show) ForceRefreshText();
    }

    private void ResetCache()
    {
        lastX = int.MinValue;
        lastY = int.MinValue;
        lastZ = int.MinValue;
        lastDirIdx = -1;
        lastDayCount = -1;
    }

    private void ForceRefreshText()
    {
        ResetCache();
        UpdateHudContent(force: true);
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (canvasGo != null && canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        // Pintasan Tampilkan Koordinat (default F3) sesuai pemetaan Keyboard & Mouse
        if (!EldaraSettingsPanelUI.IsRebindingKey && EldaraInputBindings.WasPressedThisFrame(ControlAction.ToggleCoordinates))
        {
            if (DialogueManager.Instance == null || !DialogueManager.Instance.IsActive)
            {
                SetEnabled(!IsEnabled);
            }
        }

        if (!ShouldDisplayAny) return;

        // Redupkan mulus saat Dialog, Pause Menu, atau Tas Penuh aktif agar layar tetap bersih
        bool hiddenByOverlay =
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (pillGroup != null)
        {
            float targetA = hiddenByOverlay ? 0f : EldaraVideoSettings.EffectiveHudAlpha;
            pillGroup.alpha = Mathf.MoveTowards(pillGroup.alpha, targetA, Time.unscaledDeltaTime * 10f);
        }

        UpdateHudContent(force: false);
    }

    private void UpdateHudContent(bool force)
    {
        if (infoText == null) return;

        bool showCoord = IsEnabled;
        bool showDays  = IsDaysPlayedEnabled;

        int ix = 0, iy = 0, iz = 0, dirIdx = 0;
        if (showCoord)
        {
            if (playerTransform == null)
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
                else
                {
                    var pObj = GameObject.FindWithTag("Player");
                    if (pObj != null) playerTransform = pObj.transform;
                    else if (Camera.main != null) playerTransform = Camera.main.transform;
                }
            }

            if (playerTransform != null)
            {
                Vector3 pos = playerTransform.position;
                ix = Mathf.FloorToInt(pos.x);
                iy = Mathf.FloorToInt(pos.y);
                iz = Mathf.FloorToInt(pos.z);

                float yaw = CameraRig.Instance != null ? CameraRig.Instance.AimYaw : playerTransform.eulerAngles.y;
                yaw = Mathf.Repeat(yaw, 360f);
                dirIdx = Mathf.FloorToInt((yaw + 22.5f) / 45f) & 7;
            }
        }

        int dayCount = DayNightCycle.Instance != null ? Mathf.Max(1, DayNightCycle.Instance.DayCount) : 1;

        bool unchanged = !force
            && showCoord == lastShowCoord
            && showDays  == lastShowDays
            && (!showCoord || (ix == lastX && iy == lastY && iz == lastZ && dirIdx == lastDirIdx))
            && (!showDays  || dayCount == lastDayCount);

        if (unchanged) return;

        lastShowCoord = showCoord;
        lastShowDays  = showDays;
        lastX = ix;
        lastY = iy;
        lastZ = iz;
        lastDirIdx = dirIdx;
        lastDayCount = dayCount;

        string biomeLabel = SceneManager.GetActiveScene().name == "SampleScene" && playerTransform != null
            ? Eldara.SmoothMinecraftWorldGenerator.GetBiomeDisplayNameAt(playerTransform.position.x, playerTransform.position.z)
            : "";

        if (showCoord && showDays)
        {
            infoText.text = string.IsNullOrEmpty(biomeLabel)
                ? $"Posisi: {ix}, {iy}, {iz}  |  {CompassNames[dirIdx]}\nJumlah hari bermain: {dayCount}"
                : $"Posisi: {ix}, {iy}, {iz}  |  {CompassNames[dirIdx]}  •  {biomeLabel}\nJumlah hari bermain: {dayCount}";
            if (pillRt != null) pillRt.sizeDelta = new Vector2(string.IsNullOrEmpty(biomeLabel) ? 416f : 630f, 76f);
        }
        else if (showCoord)
        {
            infoText.text = string.IsNullOrEmpty(biomeLabel)
                ? $"Posisi: {ix}, {iy}, {iz}  |  {CompassNames[dirIdx]}"
                : $"Posisi: {ix}, {iy}, {iz}  |  {CompassNames[dirIdx]}  •  {biomeLabel}";
            if (pillRt != null) pillRt.sizeDelta = new Vector2(string.IsNullOrEmpty(biomeLabel) ? 416f : 630f, 44f);
        }
        else if (showDays)
        {
            infoText.text = $"Jumlah hari bermain: {dayCount}";
            if (pillRt != null) pillRt.sizeDelta = new Vector2(332f, 44f);
        }
    }
}
