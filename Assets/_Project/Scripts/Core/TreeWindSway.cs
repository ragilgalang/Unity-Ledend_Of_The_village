using UnityEngine;

/// <summary>
/// Sistem Animasi Angin Organik untuk Pepohonan dan Semak Desa Eldara.
/// Dikelola terpusat melalui NatureShaderSettings (grid spasial < 42m, 0% overhead untuk pohon jauh)
/// dan otomatis berhenti diam 100% ketika opsi Shader & Gerak Alam dimatikan di Pengaturan.
/// </summary>
public class TreeWindSway : MonoBehaviour
{
    [Header("Parameter Angin")]
    [Tooltip("Arah hembusan angin utama")]
    public Vector3 windDirection = new Vector3(1f, 0f, 0.25f);

    [Tooltip("Kekuatan ayunan angin (derajat kemiringan)")]
    [Range(0.5f, 6.0f)]
    public float swayIntensity = 2.4f;

    [Tooltip("Kecepatan ayunan angin")]
    [Range(0.2f, 3.0f)]
    public float swaySpeed = 1.1f;

    [HideInInspector]
    public bool enableFallingLeaves = false;

    public Vector3 WorldPos { get; private set; }
    public bool IsSwaying { get; private set; }

    private Quaternion baseRotation;
    private Vector3 windNorm;
    private Vector3 tiltAxis;
    private float spatialPhase;
    private float gustPhase;
    private Transform[] childBranches;
    private Quaternion[] initialChildRotations;
    private bool isUnifiedTree;

    void Awake()
    {
        CacheInitialState();
    }

    void OnEnable()
    {
        WorldPos = transform.position;
        if (windNorm.sqrMagnitude < 0.001f) CacheInitialState();
        NatureShaderSettings.RegisterTree(this);
    }

    void OnDisable()
    {
        NatureShaderSettings.UnregisterTree(this);
        ResetRotation();
    }

    private void CacheInitialState()
    {
        baseRotation = transform.localRotation;
        WorldPos = transform.position;

        windNorm = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : Vector3.right;
        tiltAxis = Vector3.Cross(windNorm, Vector3.up);

        spatialPhase = WorldPos.x * 0.173f + WorldPos.z * 0.269f;
        gustPhase = Random.Range(0f, 100f);

        Transform trunkT = transform.Find("Trunk");
        Transform canopyT = transform.Find("Canopy_Foliage");
        isUnifiedTree = (trunkT != null && canopyT != null);

        if (!isUnifiedTree)
        {
            int childCount = transform.childCount;
            if (childCount > 0)
            {
                childBranches = new Transform[childCount];
                initialChildRotations = new Quaternion[childCount];
                for (int i = 0; i < childCount; i++)
                {
                    childBranches[i] = transform.GetChild(i);
                    initialChildRotations[i] = childBranches[i].localRotation;
                }
            }
        }
    }

    public void ApplySway(float globalTime)
    {
        float time = globalTime * swaySpeed;

        float gust = Mathf.Sin(time * 0.35f + gustPhase) * 0.5f + 0.5f;
        gust *= gust;

        float primaryWave = Mathf.Sin(time * 1.2f + spatialPhase);
        float secondaryWave = Mathf.Sin(time * 2.1f + spatialPhase * 1.5f) * 0.35f;
        float currentAngle = (primaryWave + secondaryWave + gust * 0.8f) * swayIntensity;
        float torsionAngle = Mathf.Cos(time * 0.8f + spatialPhase) * (swayIntensity * 0.25f);

        Quaternion swayRotation = Quaternion.AngleAxis(currentAngle, tiltAxis)
                                * Quaternion.AngleAxis(torsionAngle, windNorm);

        transform.localRotation = baseRotation * swayRotation;
        IsSwaying = true;

        if (isUnifiedTree || childBranches == null) return;

        for (int i = 0; i < childBranches.Length; i++)
        {
            var br = childBranches[i];
            if (!br) continue;

            float branchPhase = spatialPhase + (i * 1.35f);
            float flutterAngle = Mathf.Sin(time * 3.2f + branchPhase) * (swayIntensity * 0.45f);
            float flutterTilt = Mathf.Cos(time * 2.7f + branchPhase) * (swayIntensity * 0.3f);
            br.localRotation = initialChildRotations[i] * Quaternion.Euler(flutterAngle, 0f, flutterTilt);
        }
    }

    public void ResetRotation()
    {
        if (!IsSwaying) return;

        transform.localRotation = baseRotation;
        if (!isUnifiedTree && childBranches != null)
        {
            for (int i = 0; i < childBranches.Length; i++)
            {
                if (childBranches[i] != null)
                    childBranches[i].localRotation = initialChildRotations[i];
            }
        }
        IsSwaying = false;
    }
}
