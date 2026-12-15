using UnityEngine;
using UnityEngine.Rendering;

/// Siang berkabut dan malam berbulan. Malam hari bunga mata mekar dan lentera menyala.
public class PaleCycle : MonoBehaviour
{
    public bool night = true;
    public Light sun;
    public GameObject openFlowers;
    public GameObject closedFlowers;
    public Vector3[] lightPositions = new Vector3[0];
    public Color[] lightColors = new Color[0];
    public float[] lightRanges = new float[0];

    float blend = -1f;

    void Update()
    {
        if (PaleFlyCamera.TogglePressed()) night = !night;
        float target = night ? 1f : 0f;
        blend = blend < 0f ? target : Mathf.MoveTowards(blend, target, Time.deltaTime * 0.35f);
        Apply(blend);
    }

    public void Apply(float t)
    {
        Color fog = Color.Lerp(new Color(0.56f, 0.59f, 0.58f), new Color(0.045f, 0.065f, 0.095f), t);
        Color zenith = Color.Lerp(new Color(0.38f, 0.42f, 0.45f), new Color(0.006f, 0.012f, 0.03f), t);
        var rotation = Quaternion.Euler(Mathf.Lerp(48f, 32f, t), -20f, 0f);

        Shader.SetGlobalColor("_PaleFogColor", fog);
        Shader.SetGlobalColor("_PaleZenith", zenith);
        Shader.SetGlobalVector("_PaleFog", new Vector4(Mathf.Lerp(0.011f, 0.014f, t), 1.6f, 0f, 0f));
        Shader.SetGlobalVector("_PaleMoonDir", rotation * new Vector3(0f, 0f, -1f));
        Shader.SetGlobalFloat("_PaleNight", t);

        if (sun != null)
        {
            sun.transform.rotation = rotation;
            sun.color = Color.Lerp(new Color(0.92f, 0.93f, 0.90f), new Color(0.50f, 0.64f, 1f), t);
            sun.intensity = Mathf.Lerp(0.95f, 0.55f, t);
        }

        RenderSettings.fog = false; // kabut dihitung di shader
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.62f, 0.66f, 0.68f), new Color(0.10f, 0.14f, 0.24f), t);
        RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.46f, 0.48f, 0.47f), new Color(0.07f, 0.09f, 0.14f), t);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.24f, 0.24f, 0.22f), new Color(0.03f, 0.035f, 0.045f), t);

        var positions = new Vector4[16];
        var colors = new Vector4[16];
        float flicker = 0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 3f, 0.3f);
        for (int i = 0; i < 16 && i < lightPositions.Length; i++)
        {
            Vector3 p = lightPositions[i];
            positions[i] = new Vector4(p.x, p.y, p.z, lightRanges[i]);
            float k = Mathf.Lerp(0.3f, 2.2f, t) * flicker;
            colors[i] = new Vector4(lightColors[i].r * k, lightColors[i].g * k, lightColors[i].b * k, 1f);
        }
        Shader.SetGlobalVectorArray("_PaleLightPos", positions);
        Shader.SetGlobalVectorArray("_PaleLightColor", colors);

        if (openFlowers != null) openFlowers.SetActive(t > 0.5f);
        if (closedFlowers != null) closedFlowers.SetActive(t <= 0.5f);
    }
}
