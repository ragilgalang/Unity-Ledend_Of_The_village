using UnityEngine;

/// Gerak berenang melingkar untuk ikan, penyu, paus, dan ubur-ubur.
public class OceanSwimmer : MonoBehaviour
{
    public Vector3 center;
    public float radius = 8f;
    public float speed = 2f;
    public float phase;
    public float bob = 0.5f;
    public bool jellyfish;

    void Update() => Step(Time.time);

    public void Step(float time)
    {
        float angle = phase + time * speed / Mathf.Max(radius, 0.1f);
        float y = Mathf.Sin(time * 0.7f + phase * 3f) * bob;
        transform.localPosition = center + new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
        if (jellyfish)
        {
            float pulse = Mathf.Sin(time * 2.4f + phase) * 0.12f;
            transform.localScale = new Vector3(1f - pulse, 1f + pulse, 1f - pulse);
        }
        else
        {
            var tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Sign(speed);
            transform.localRotation = Quaternion.LookRotation(tangent);
        }
    }
}
