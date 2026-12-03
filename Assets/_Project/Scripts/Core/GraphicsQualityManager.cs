using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Manajer Kualitas Grafis PC 4-Tingkat untuk Legenda Desa Eldara:
/// 0 = Rendah (Ringan)
/// 1 = Sedang
/// 2 = Tinggi (PC) [Default]
/// 3 = Ultra
///
/// Mengatur parameter aman pada URP Asset & QualitySettings TANPA mengkloning UniversalRenderPipelineAsset
/// dan TANPA mengganti keyword varian shader saat masuk Play Mode, sehingga bebas 100% dari warna cyan (#00FFFF)
/// akibat Async Shader Compilation di Unity 6!
/// </summary>
public static class GraphicsQualityManager
{
    public const string PrefsKey = "eldara_pc_quality";
    public const int DefaultTier = 2; // Tinggi (PC)
    public const int TierCount = 4;

    private static int currentTier = -1;
    private static bool quitHooked = false;
    private static float origRenderScale = 1f;
    private static float origShadowDist = 50f;
    private static bool savedOrigUrp = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var urp = GetActiveUrpAsset();
        if (urp != null && !savedOrigUrp)
        {
            origRenderScale = urp.renderScale;
            origShadowDist = urp.shadowDistance;
            savedOrigUrp = true;
        }

        if (!quitHooked)
        {
            quitHooked = true;
            Application.quitting += RestoreOriginalUrpValues;
        }

        int saved = Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, DefaultTier), 0, TierCount - 1);
        ApplyTier(saved, savePrefs: false);

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void RestoreOriginalUrpValues()
    {
        if (!savedOrigUrp) return;
        var urp = GetActiveUrpAsset();
        if (urp != null)
        {
            urp.renderScale = origRenderScale;
            urp.shadowDistance = origShadowDist;
        }
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyCameraPostProcessing(CurrentTier >= 1);
    }

    public static int CurrentTier
    {
        get
        {
            if (currentTier < 0)
                currentTier = Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, DefaultTier), 0, TierCount - 1);
            return currentTier;
        }
    }

    public static int CycleNextTier()
    {
        int next = (CurrentTier + 1) % TierCount;
        ApplyTier(next, savePrefs: true);
        return next;
    }

    public static string GetTierDisplayName(int tier)
    {
        return tier switch
        {
            0 => "Rendah (Ringan)",
            1 => "Sedang",
            2 => "Tinggi (PC)",
            3 => "Ultra",
            _ => "Tinggi (PC)"
        };
    }

    public static string GetCurrentDisplayName() => GetTierDisplayName(CurrentTier);

    public static void ApplyTier(int tier, bool savePrefs = true)
    {
        tier = Mathf.Clamp(tier, 0, TierCount - 1);
        currentTier = tier;

        if (savePrefs)
        {
            PlayerPrefs.SetInt(PrefsKey, tier);
            PlayerPrefs.Save();
        }

        var urp = GetActiveUrpAsset();

        switch (tier)
        {
            case 0: // RENDAH — Fokus FPS tinggi untuk laptop ringan / iGPU
                QualitySettings.globalTextureMipmapLimit = 1;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                QualitySettings.lodBias = 0.85f;
                QualitySettings.skinWeights = SkinWeights.TwoBones;
                QualitySettings.vSyncCount = 0;

                if (urp != null)
                {
                    urp.renderScale = 0.75f;
                    urp.shadowDistance = 22f;
                }
                ApplyCameraPostProcessing(false);
                break;

            case 1: // SEDANG — Seimbang ketajaman & kelancaran FPS
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                QualitySettings.lodBias = 1.35f;
                QualitySettings.skinWeights = SkinWeights.FourBones;
                QualitySettings.vSyncCount = 0;

                if (urp != null)
                {
                    urp.renderScale = 0.90f;
                    urp.shadowDistance = 38f;
                }
                ApplyCameraPostProcessing(true);
                break;

            case 2: // TINGGI (PC) — Resolusi penuh 100%, detail bayangan standar PC
            default:
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.lodBias = 2.0f;
                QualitySettings.skinWeights = SkinWeights.FourBones;
                QualitySettings.vSyncCount = 0;

                if (urp != null)
                {
                    urp.renderScale = 1.00f;
                    urp.shadowDistance = 55f;
                }
                ApplyCameraPostProcessing(true);
                break;

            case 3: // ULTRA — Supersampling 115%, bayangan jarak jauh
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.lodBias = 2.8f;
                QualitySettings.skinWeights = SkinWeights.FourBones;
                QualitySettings.vSyncCount = 0;

                if (urp != null)
                {
                    urp.renderScale = 1.15f;
                    urp.shadowDistance = 95f;
                }
                ApplyCameraPostProcessing(true);
                break;
        }
    }

    private static UniversalRenderPipelineAsset GetActiveUrpAsset()
    {
        return (QualitySettings.renderPipeline as UniversalRenderPipelineAsset)
            ?? (GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset);
    }

    private static void ApplyCameraPostProcessing(bool enabled)
    {
        var cams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        for (int i = 0; i < cams.Length; i++)
        {
            var cam = cams[i];
            if (cam == null) continue;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null)
            {
                data.renderPostProcessing = enabled;
            }
        }
    }
}
