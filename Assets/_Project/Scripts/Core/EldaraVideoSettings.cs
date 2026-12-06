using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manajer terpusat untuk pengaturan Video & Penyesuaian Tampilan Desa Eldara:
/// - Kecerahan, Batas Framerate, Pencahayaan Halus, Langit Indah, Render Awan, Gelembung Indah,
///   Atur Tempo Frame (VSync), Profil UI, Sembunyikan Tangan, Sembunyikan Boneka Kertas,
///   Sembunyikan HUD, Keburaman HUD, Area Aman Layar, Bidang Tampilan Dinamis (FOV),
///   Tampilkan Nama Pemain, dan Tampilkan Ikon Simpan Otomatis.
/// - Seluruh nilai tersimpan otomatis di PlayerPrefs dan diterapkan langsung saat Play Mode.
/// </summary>
public static class EldaraVideoSettings
{
    public const string KeyBrightness        = "eldara_vid_brightness";
    public const string KeyFpsStep           = "eldara_vid_fps_step";
    public const string KeySmoothLighting    = "eldara_vid_smooth_lighting";
    public const string KeyBeautifulSkies    = "eldara_vid_beautiful_skies";
    public const string KeyRenderClouds      = "eldara_vid_render_clouds";
    public const string KeyFancyBubbles      = "eldara_vid_fancy_bubbles";
    public const string KeyFramePacing       = "eldara_vid_frame_pacing";
    public const string KeyUiProfile         = "eldara_vid_ui_profile";
    public const string KeyHideHand          = "eldara_vid_hide_hand";
    public const string KeyHidePaperDoll     = "eldara_vid_hide_paper_doll";
    public const string KeyHideHud           = "eldara_vid_hide_hud";
    public const string KeyHudOpacity        = "eldara_vid_hud_opacity";
    public const string KeySafeAreaMode      = "eldara_vid_safe_area";
    public const string KeyDynamicFov        = "eldara_vid_dynamic_fov";
    public const string KeyShowPlayerNames   = "eldara_vid_show_names";
    public const string KeyShowAutosaveIcon  = "eldara_vid_show_autosave";

    // Step Batas Framerate: 0=30, 1=45, 2=60, 3=90, 4=120, 5=Tak Terbatas
    public static readonly int[] FpsStepValues = { 30, 45, 60, 90, 120, -1 };

    static bool initialized;
    static bool origFogCaptured;
    static bool origFogEnabled = true;

    public static float Brightness       { get; private set; } = 1.0f;
    public static int   FpsStep          { get; private set; } = 2;     // 60 FPS
    public static bool  SmoothLighting   { get; private set; } = true;
    public static bool  BeautifulSkies   { get; private set; } = true;
    public static bool  RenderClouds     { get; private set; } = true;
    public static bool  FancyBubbles     { get; private set; } = false;
    public static bool  FramePacing      { get; private set; } = true;
    public static int   UiProfile        { get; private set; } = 0;     // 0=Klasik, 1=Saku
    public static bool  HideHand         { get; private set; } = false;
    public static bool  HidePaperDoll    { get; private set; } = true;
    public static bool  HideHud          { get; private set; } = false;
    public static float HudOpacity       { get; private set; } = 1.0f;
    public static int   SafeAreaMode     { get; private set; } = 0;     // 0=100%, 1=96%, 2=92%
    public static bool  DynamicFov       { get; private set; } = true;
    public static bool  ShowPlayerNames  { get; private set; } = true;
    public static bool  ShowAutosaveIcon { get; private set; } = false;

    public static event Action OnChanged;

    /// <summary>Alpha efektif HUD gameplay (0 bila Sembunyikan HUD aktif, selain itu 0.1..1.0 sesuai Keburaman HUD).</summary>
    public static float EffectiveHudAlpha
    {
        get
        {
            EnsureLoaded();
            return HideHud ? 0f : Mathf.Clamp(HudOpacity, 0.1f, 1f);
        }
    }

    public static float SafeAreaInsetPx
    {
        get
        {
            EnsureLoaded();
            return SafeAreaMode switch
            {
                1 => 26f,
                2 => 52f,
                _ => 0f
            };
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        EnsureLoaded();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        origFogCaptured = false;
        ApplyAllRuntimeEffects();
    }

    public static void EnsureLoaded()
    {
        if (initialized) return;
        initialized = true;

        Brightness       = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyBrightness, 1.0f));
        FpsStep          = Mathf.Clamp(PlayerPrefs.GetInt(KeyFpsStep, 2), 0, FpsStepValues.Length - 1);
        SmoothLighting   = PlayerPrefs.GetInt(KeySmoothLighting, 1) == 1;
        BeautifulSkies   = PlayerPrefs.GetInt(KeyBeautifulSkies, 1) == 1;
        RenderClouds     = PlayerPrefs.GetInt(KeyRenderClouds, 1) == 1;
        FancyBubbles     = PlayerPrefs.GetInt(KeyFancyBubbles, 0) == 1;
        FramePacing      = PlayerPrefs.GetInt(KeyFramePacing, 1) == 1;
        UiProfile        = Mathf.Clamp(PlayerPrefs.GetInt(KeyUiProfile, 0), 0, 1);
        HideHand         = PlayerPrefs.GetInt(KeyHideHand, 0) == 1;
        HidePaperDoll    = PlayerPrefs.GetInt(KeyHidePaperDoll, 1) == 1;
        HideHud          = PlayerPrefs.GetInt(KeyHideHud, 0) == 1;
        HudOpacity       = Mathf.Clamp(PlayerPrefs.GetFloat(KeyHudOpacity, 1.0f), 0.1f, 1.0f);
        SafeAreaMode     = Mathf.Clamp(PlayerPrefs.GetInt(KeySafeAreaMode, 0), 0, 2);
        DynamicFov       = PlayerPrefs.GetInt(KeyDynamicFov, 1) == 1;
        ShowPlayerNames  = PlayerPrefs.GetInt(KeyShowPlayerNames, 1) == 1;
        ShowAutosaveIcon = PlayerPrefs.GetInt(KeyShowAutosaveIcon, 0) == 1;
    }

    public static void ApplyAllRuntimeEffects()
    {
        EnsureLoaded();
        ApplyBrightness();
        ApplyFramerateAndPacing();
        ApplySmoothLighting();
        ApplySkyAndClouds();
    }

    public static void SetBrightness(float v)
    {
        EnsureLoaded();
        Brightness = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeyBrightness, Brightness);
        ApplyBrightness();
        OnChanged?.Invoke();
    }

    public static void SetFpsStep(int step)
    {
        EnsureLoaded();
        FpsStep = Mathf.Clamp(step, 0, FpsStepValues.Length - 1);
        PlayerPrefs.SetInt(KeyFpsStep, FpsStep);
        ApplyFramerateAndPacing();
        OnChanged?.Invoke();
    }

    public static void SetSmoothLighting(bool on)
    {
        EnsureLoaded();
        SmoothLighting = on;
        PlayerPrefs.SetInt(KeySmoothLighting, on ? 1 : 0);
        ApplySmoothLighting();
        OnChanged?.Invoke();
    }

    public static void SetBeautifulSkies(bool on)
    {
        EnsureLoaded();
        BeautifulSkies = on;
        PlayerPrefs.SetInt(KeyBeautifulSkies, on ? 1 : 0);
        ApplySkyAndClouds();
        OnChanged?.Invoke();
    }

    public static void SetRenderClouds(bool on)
    {
        EnsureLoaded();
        RenderClouds = on;
        PlayerPrefs.SetInt(KeyRenderClouds, on ? 1 : 0);
        ApplySkyAndClouds();
        OnChanged?.Invoke();
    }

    public static void SetFancyBubbles(bool on)
    {
        EnsureLoaded();
        FancyBubbles = on;
        PlayerPrefs.SetInt(KeyFancyBubbles, on ? 1 : 0);
        OnChanged?.Invoke();
    }

    public static void SetFramePacing(bool on)
    {
        EnsureLoaded();
        FramePacing = on;
        PlayerPrefs.SetInt(KeyFramePacing, on ? 1 : 0);
        ApplyFramerateAndPacing();
        OnChanged?.Invoke();
    }

    public static void SetUiProfile(int profile)
    {
        EnsureLoaded();
        UiProfile = Mathf.Clamp(profile, 0, 1);
        PlayerPrefs.SetInt(KeyUiProfile, UiProfile);
        OnChanged?.Invoke();
    }

    public static void SetHideHand(bool on)
    {
        EnsureLoaded();
        HideHand = on;
        PlayerPrefs.SetInt(KeyHideHand, on ? 1 : 0);
        OnChanged?.Invoke();
    }

    public static void SetHidePaperDoll(bool on)
    {
        EnsureLoaded();
        HidePaperDoll = on;
        PlayerPrefs.SetInt(KeyHidePaperDoll, on ? 1 : 0);
        OnChanged?.Invoke();
    }

    public static void SetHideHud(bool on)
    {
        EnsureLoaded();
        HideHud = on;
        PlayerPrefs.SetInt(KeyHideHud, on ? 1 : 0);
        OnChanged?.Invoke();
    }

    public static void SetHudOpacity(float opacity)
    {
        EnsureLoaded();
        HudOpacity = Mathf.Clamp(opacity, 0.1f, 1.0f);
        PlayerPrefs.SetFloat(KeyHudOpacity, HudOpacity);
        OnChanged?.Invoke();
    }

    public static int CycleSafeAreaMode()
    {
        EnsureLoaded();
        SafeAreaMode = (SafeAreaMode + 1) % 3;
        PlayerPrefs.SetInt(KeySafeAreaMode, SafeAreaMode);
        OnChanged?.Invoke();
        return SafeAreaMode;
    }

    public static void SetDynamicFov(bool on)
    {
        EnsureLoaded();
        DynamicFov = on;
        PlayerPrefs.SetInt(KeyDynamicFov, on ? 1 : 0);
        OnChanged?.Invoke();
    }

    public static void SetShowPlayerNames(bool on)
    {
        EnsureLoaded();
        ShowPlayerNames = on;
        PlayerPrefs.SetInt(KeyShowPlayerNames, on ? 1 : 0);
        OnChanged?.Invoke();
    }

    public static void SetShowAutosaveIcon(bool on)
    {
        EnsureLoaded();
        ShowAutosaveIcon = on;
        PlayerPrefs.SetInt(KeyShowAutosaveIcon, on ? 1 : 0);
        OnChanged?.Invoke();
    }

    public static void ResetAllToDefaults()
    {
        EnsureLoaded();
        Brightness       = 1.0f;
        FpsStep          = 2;
        SmoothLighting   = true;
        BeautifulSkies   = true;
        RenderClouds     = true;
        FancyBubbles     = false;
        FramePacing      = true;
        UiProfile        = 0;
        HideHand         = false;
        HidePaperDoll    = true;
        HideHud          = false;
        HudOpacity       = 1.0f;
        SafeAreaMode     = 0;
        DynamicFov       = true;
        ShowPlayerNames  = true;
        ShowAutosaveIcon = false;

        PlayerPrefs.SetFloat(KeyBrightness, Brightness);
        PlayerPrefs.SetInt(KeyFpsStep, FpsStep);
        PlayerPrefs.SetInt(KeySmoothLighting, 1);
        PlayerPrefs.SetInt(KeyBeautifulSkies, 1);
        PlayerPrefs.SetInt(KeyRenderClouds, 1);
        PlayerPrefs.SetInt(KeyFancyBubbles, 0);
        PlayerPrefs.SetInt(KeyFramePacing, 1);
        PlayerPrefs.SetInt(KeyUiProfile, 0);
        PlayerPrefs.SetInt(KeyHideHand, 0);
        PlayerPrefs.SetInt(KeyHidePaperDoll, 1);
        PlayerPrefs.SetInt(KeyHideHud, 0);
        PlayerPrefs.SetFloat(KeyHudOpacity, HudOpacity);
        PlayerPrefs.SetInt(KeySafeAreaMode, 0);
        PlayerPrefs.SetInt(KeyDynamicFov, 1);
        PlayerPrefs.SetInt(KeyShowPlayerNames, 1);
        PlayerPrefs.SetInt(KeyShowAutosaveIcon, 0);

        ApplyAllRuntimeEffects();
        OnChanged?.Invoke();
    }

    public static string FormatFpsLabel(int step)
    {
        int idx = Mathf.Clamp(step, 0, FpsStepValues.Length - 1);
        int fps = FpsStepValues[idx];
        return fps <= 0 ? "Tak Terbatas" : $"{fps} FPS";
    }

    public static string FormatSafeAreaLabel(int mode)
    {
        return mode switch
        {
            1 => "Area Aman: 96% (Sedang)",
            2 => "Area Aman: 92% (Lebar)",
            _ => "Area Aman: 100% (Penuh)"
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PENERAPAN EFEK RUNTIME
    // ─────────────────────────────────────────────────────────────────────────

    static void ApplyBrightness()
    {
        // Skala pencahayaan lingkungan yang mulus (0% = redup alami, 100% = cerah penuh)
        RenderSettings.ambientIntensity = Mathf.Lerp(0.45f, 1.15f, Brightness);
    }

    static void ApplyFramerateAndPacing()
    {
        int fps = FpsStepValues[Mathf.Clamp(FpsStep, 0, FpsStepValues.Length - 1)];
        QualitySettings.vSyncCount = FramePacing ? 1 : 0;
        Application.targetFrameRate = fps;
    }

    static void ApplySmoothLighting()
    {
        QualitySettings.shadows = SmoothLighting ? ShadowQuality.All : ShadowQuality.HardOnly;
    }

    static void ApplySkyAndClouds()
    {
        if (!origFogCaptured)
        {
            origFogEnabled = RenderSettings.fog;
            origFogCaptured = true;
        }
        RenderSettings.fog = BeautifulSkies && origFogEnabled;

        // Tampilkan / sembunyikan objek awan di scene (jika tersedia)
        var allRends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allRends.Length; i++)
        {
            var r = allRends[i];
            if (r == null) continue;
            string n = r.gameObject.name;
            if (n.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Awan", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                r.enabled = RenderClouds && BeautifulSkies;
            }
        }
    }
}
