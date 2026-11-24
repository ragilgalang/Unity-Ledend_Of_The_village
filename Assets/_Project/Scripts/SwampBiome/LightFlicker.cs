using UnityEngine;

/// <summary>
/// Membuat intensitas Light berkedip pelan. Dipakai untuk cahaya jamur dan api unggun goblin.
/// </summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [Range(0f, 0.5f)] public float amplitude = 0.12f;
    public float speed = 2f;

    Light lightComp;
    float baseIntensity;
    float phase;

    void Start()
    {
        lightComp = GetComponent<Light>();
        baseIntensity = lightComp.intensity;
        phase = Random.value * 10f;
    }

    void Update()
    {
        if (lightComp == null) return;
        float t = Time.time * speed + phase;
        lightComp.intensity = baseIntensity * (1f - amplitude + amplitude * Mathf.Sin(t) + 0.04f * Mathf.Sin(t * 6.5f));
    }
}
