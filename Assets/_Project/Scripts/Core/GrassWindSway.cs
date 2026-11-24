using UnityEngine;

/// <summary>
/// Komponen riak angin dinamis untuk rumpun rumput 3D dan bunga Desa Eldara.
/// Terdaftar secara otomatis ke GrassWindManager.
/// Tidak memiliki Update() loop mandiri -> 0% CPU overhead untuk ribuan objek di scene!
/// </summary>
public class GrassWindSway : MonoBehaviour
{
    [Header("Parameter Angin")]
    public Vector3 windDirection = new Vector3(1f, 0f, 0.25f);
    public float swayIntensity = 3.5f;
    public float swaySpeed = 1.8f;

    [HideInInspector] public Quaternion baseRotation;
    [HideInInspector] public float phaseOffset;
    [HideInInspector] public float gustPhase;
    [HideInInspector] public Vector3 worldPos;
    [HideInInspector] public bool isSwaying = false;

    void Awake()
    {
        baseRotation = transform.localRotation;
        worldPos = transform.position;
        phaseOffset = worldPos.x * 0.35f + worldPos.z * 0.42f;
        gustPhase = Random.Range(0f, 50f);
    }

    void OnEnable()
    {
        worldPos = transform.position;
        GrassWindManager.Register(this);
    }

    void OnDisable()
    {
        GrassWindManager.Unregister(this);
        transform.localRotation = baseRotation;
        isSwaying = false;
    }

    public void ApplySway(float time, Vector3 tiltAxis)
    {
        float t = time * (swaySpeed / 1.8f);

        // Gelombang angin utama + hembusan
        float gust = Mathf.Sin(t * 0.4f + gustPhase);
        gust = (gust > 0.4f) ? (gust - 0.4f) * 1.5f : 0f;

        float wave1 = Mathf.Sin(t * 1.5f + phaseOffset);
        float wave2 = Mathf.Sin(t * 2.8f + phaseOffset * 1.3f) * 0.35f;

        float currentAngle = (wave1 + wave2 + gust) * swayIntensity;
        transform.localRotation = baseRotation * Quaternion.AngleAxis(currentAngle, tiltAxis);
        isSwaying = true;
    }

    public void ResetRotation()
    {
        if (isSwaying)
        {
            transform.localRotation = baseRotation;
            isSwaying = false;
        }
    }
}
