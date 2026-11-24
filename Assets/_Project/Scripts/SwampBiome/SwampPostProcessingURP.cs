using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// OPSIONAL, hanya untuk project URP.
/// Menambah Global Volume berisi Bloom, Vignette, Color Adjustments, dan Tonemapping ACES
/// supaya jamur tampak menyala dan suasana lebih sinematik.
/// Pasang di GameObject yang sama dengan SwampBiomeGenerator (atau objek kosong lain).
/// </summary>
public class SwampPostProcessingURP : MonoBehaviour
{
    public float bloomIntensity = 1.2f;
    public float bloomThreshold = 0.9f;
    public float vignetteIntensity = 0.35f;
    public float contrast = 15f;
    public float saturation = -10f;

    void Start()
    {
        var volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(bloomIntensity);
        bloom.threshold.Override(bloomThreshold);
        bloom.scatter.Override(0.7f);

        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(vignetteIntensity);
        vig.smoothness.Override(0.4f);

        var ca = profile.Add<ColorAdjustments>(true);
        ca.contrast.Override(contrast);
        ca.saturation.Override(saturation);

        var tm = profile.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.ACES);

        volume.profile = profile;

        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }
    }
}
