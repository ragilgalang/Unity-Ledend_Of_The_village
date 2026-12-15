using UnityEngine;
using UnityEngine.Rendering;

/// Mengubah kabut, latar, dan cahaya sesuai kedalaman kamera.
public class OceanAtmosphere : MonoBehaviour
{
    public Light sun;
    public Material skybox;

    void LateUpdate() => Apply(Camera.main);

    public void Apply(Camera cam)
    {
        if (cam == null) return;
        float y = cam.transform.position.y;
        RenderSettings.fog = true;
        RenderSettings.ambientMode = AmbientMode.Trilight;

        if (y > 0f)
        {
            cam.clearFlags = skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.92f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.66f, 0.78f, 0.90f);
            RenderSettings.fogDensity = 0.004f;
            Ambient(new Color(0.55f, 0.66f, 0.85f), 1f);
            if (sun != null) sun.intensity = 1.3f;
            return;
        }

        float depth = Mathf.Clamp01(-y / 65f);
        Color water = depth < 0.4f
            ? Color.Lerp(new Color(0.06f, 0.36f, 0.48f), new Color(0.015f, 0.13f, 0.28f), depth / 0.4f)
            : Color.Lerp(new Color(0.015f, 0.13f, 0.28f), new Color(0.001f, 0.008f, 0.03f), (depth - 0.4f) / 0.6f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = water;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = water;
        RenderSettings.fogDensity = Mathf.Lerp(0.017f, 0.026f, depth);
        Ambient(new Color(0.34f, 0.62f, 0.75f), Mathf.Lerp(1f, 0.18f, depth));
        if (sun != null) sun.intensity = Mathf.Lerp(1.5f, 0.35f, depth);
    }

    static void Ambient(Color sky, float k)
    {
        RenderSettings.ambientSkyColor = sky * k;
        RenderSettings.ambientEquatorColor = sky * (0.65f * k);
        RenderSettings.ambientGroundColor = sky * (0.3f * k);
    }
}
