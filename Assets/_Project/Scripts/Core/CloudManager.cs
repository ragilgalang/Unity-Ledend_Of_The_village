using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sistem Awan Volumetrik HD Realistis di langit Desa Eldara:
/// - Menggunakan shader prosedural 6-oktaf FBM cumulus + cirrus (Eldara/VolumetricCloudsURP)
///   pada kubah langit melengkung (tanpa bola-bola 3D kasar).
/// - Warna, arah cahaya matahari, silver-lining, dan kepadatan awan berubah dinamis
///   mengikuti DayNightCycle (fajar, siang, senja, malam) dan WeatherSystem (cerah -> hujan/badai).
/// </summary>
[DefaultExecutionOrder(200)]
public class CloudManager : MonoBehaviour
{
    public static CloudManager Instance { get; private set; }

    [Header("Pengaturan Awan HD Volumetrik")]
    [SerializeField] float cloudScale = 0.00175f;
    [SerializeField] float cloudAltitude = 460f;
    [SerializeField, Range(0.2f, 0.75f)] float clearCoverage = 0.36f;
    [SerializeField, Range(0.65f, 0.98f)] float stormCoverage = 0.86f;

    [Header("Pergerakan Angin")]
    [SerializeField] Vector3 windDirection = new Vector3(1f, 0f, 0.28f);
    [SerializeField, Range(0.02f, 0.35f)] float skyCloudSpeed = 0.085f;

    [Header("Warna Awan Sesuai Waktu")]
    [SerializeField] Gradient cloudTopGradient;
    [SerializeField] Gradient cloudShadowGradient;
    [SerializeField] Gradient sunRimGradient;

    private GameObject cloudDomeGo;
    private Mesh cloudDomeMesh;
    private Material cloudMaterial;
    private Light cachedSunLight;
    private Vector4 windOffset;
    private float rainCloudFactor;
    private float smoothedRainFactor;

    private static readonly int PropTopColor      = Shader.PropertyToID("_CloudTopColor");
    private static readonly int PropShadowColor   = Shader.PropertyToID("_CloudShadowColor");
    private static readonly int PropRimColor      = Shader.PropertyToID("_SunRimColor");
    private static readonly int PropHorizonColor  = Shader.PropertyToID("_HorizonFogColor");
    private static readonly int PropSunDir        = Shader.PropertyToID("_SunDir");
    private static readonly int PropWindOffset    = Shader.PropertyToID("_WindOffset");
    private static readonly int PropCloudScale    = Shader.PropertyToID("_CloudScale");
    private static readonly int PropCloudAltitude = Shader.PropertyToID("_CloudAltitude");
    private static readonly int PropCoverage      = Shader.PropertyToID("_Coverage");
    private static readonly int PropSoftness      = Shader.PropertyToID("_Softness");
    private static readonly int PropDensity       = Shader.PropertyToID("_Density");
    private static readonly int PropCirrus        = Shader.PropertyToID("_CirrusStrength");
    private static readonly int PropStormDark     = Shader.PropertyToID("_StormDarkness");

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        CleanupLegacyChildClouds();
        EnsureGradients();
        CreateVolumetricCloudDome();
        FindSunLight();
        ApplyShaderState(0f);
    }

    private void OnDestroy()
    {
        if (cloudDomeMesh != null) Destroy(cloudDomeMesh);
        if (cloudMaterial != null) Destroy(cloudMaterial);
        if (Instance == this) Instance = null;
    }

    private void CleanupLegacyChildClouds()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform ch = transform.GetChild(i);
            if (ch != null) Destroy(ch.gameObject);
        }
    }

    private void EnsureGradients()
    {
        if (cloudTopGradient == null || cloudTopGradient.colorKeys.Length == 0)
        {
            cloudTopGradient = new Gradient();
            cloudTopGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.18f, 0.24f, 0.38f), 0.00f), // Tengah malam (perak-indigo)
                    new GradientColorKey(new Color(0.24f, 0.30f, 0.45f), 0.20f), // Menjelang subuh
                    new GradientColorKey(new Color(1.00f, 0.80f, 0.62f), 0.26f), // Fajar hangat
                    new GradientColorKey(new Color(1.00f, 0.99f, 0.97f), 0.36f), // Pagi cerah
                    new GradientColorKey(new Color(1.00f, 1.00f, 0.99f), 0.54f), // Siang terang
                    new GradientColorKey(new Color(1.00f, 0.68f, 0.46f), 0.74f), // Senja keemasan
                    new GradientColorKey(new Color(0.42f, 0.32f, 0.48f), 0.82f), // Maghrib lembayung
                    new GradientColorKey(new Color(0.18f, 0.24f, 0.38f), 1.00f)  // Tengah malam
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
        }

        if (cloudShadowGradient == null || cloudShadowGradient.colorKeys.Length == 0)
        {
            cloudShadowGradient = new Gradient();
            cloudShadowGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.06f, 0.08f, 0.14f), 0.00f),
                    new GradientColorKey(new Color(0.10f, 0.13f, 0.22f), 0.20f),
                    new GradientColorKey(new Color(0.46f, 0.38f, 0.50f), 0.26f),
                    new GradientColorKey(new Color(0.60f, 0.68f, 0.80f), 0.38f),
                    new GradientColorKey(new Color(0.62f, 0.70f, 0.82f), 0.56f),
                    new GradientColorKey(new Color(0.45f, 0.30f, 0.38f), 0.75f),
                    new GradientColorKey(new Color(0.16f, 0.15f, 0.26f), 0.83f),
                    new GradientColorKey(new Color(0.06f, 0.08f, 0.14f), 1.00f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
        }

        if (sunRimGradient == null || sunRimGradient.colorKeys.Length == 0)
        {
            sunRimGradient = new Gradient();
            sunRimGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.32f, 0.42f, 0.65f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.68f, 0.35f), 0.25f),
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.86f), 0.50f),
                    new GradientColorKey(new Color(1.00f, 0.52f, 0.24f), 0.75f),
                    new GradientColorKey(new Color(0.32f, 0.42f, 0.65f), 1.00f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
        }
    }

    private void CreateVolumetricCloudDome()
    {
        Shader shader = Shader.Find("Eldara/VolumetricCloudsURP");
        if (shader == null)
        {
            Debug.LogWarning("[CloudManager] Shader 'Eldara/VolumetricCloudsURP' tidak ditemukan.");
            return;
        }

        cloudMaterial = new Material(shader) { name = "M_VolumetricClouds_HD" };
        cloudDomeMesh = BuildHemisphereDomeMesh(segmentsLon: 48, segmentsLat: 16);

        cloudDomeGo = new GameObject("VolumetricCloudDome_HD");
        cloudDomeGo.transform.SetParent(transform, false);

        var mf = cloudDomeGo.AddComponent<MeshFilter>();
        mf.sharedMesh = cloudDomeMesh;

        var mr = cloudDomeGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = cloudMaterial;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static Mesh BuildHemisphereDomeMesh(int segmentsLon, int segmentsLat)
    {
        var mesh = new Mesh { name = "Mesh_VolumetricCloudHemisphere" };
        int ringVerts = segmentsLon + 1;
        var verts = new Vector3[(segmentsLat + 1) * ringVerts];
        var tris = new int[segmentsLat * segmentsLon * 6];

        int v = 0;
        for (int lat = 0; lat <= segmentsLat; lat++)
        {
            // Mulai sedikit di bawah cakrawala (-4 derajat) sampai puncak zenit (+90 derajat)
            float elev = Mathf.Lerp(-0.07f, Mathf.PI * 0.5f, lat / (float)segmentsLat);
            float y = Mathf.Sin(elev);
            float r = Mathf.Cos(elev);

            for (int lon = 0; lon <= segmentsLon; lon++)
            {
                float az = (lon / (float)segmentsLon) * Mathf.PI * 2f;
                verts[v++] = new Vector3(Mathf.Cos(az) * r, y, Mathf.Sin(az) * r);
            }
        }

        int ti = 0;
        for (int lat = 0; lat < segmentsLat; lat++)
        {
            for (int lon = 0; lon < segmentsLon; lon++)
            {
                int a = lat * ringVerts + lon;
                int b = a + ringVerts;
                int c = a + 1;
                int d = b + 1;

                // Winding menghadap ke dalam kubah langit
                tris[ti++] = a;
                tris[ti++] = c;
                tris[ti++] = b;

                tris[ti++] = c;
                tris[ti++] = d;
                tris[ti++] = b;
            }
        }

        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);
        return mesh;
    }

    private void FindSunLight()
    {
        if (cachedSunLight != null) return;
        if (RenderSettings.sun != null)
        {
            cachedSunLight = RenderSettings.sun;
            return;
        }
        var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                cachedSunLight = lights[i];
                break;
            }
        }
    }

    private void LateUpdate()
    {
        if (cloudDomeGo == null || cloudMaterial == null) return;
        float dt = Time.deltaTime;

        Camera cam = Camera.main;
        if (cam != null)
        {
            // Kubah awan selalu berpusat tepat di kamera (setelah CameraRig.LateUpdate) & berada di belakang seluruh gunung/terrain
            cloudDomeGo.transform.position = cam.transform.position;
            float domeRadius = Mathf.Clamp(cam.farClipPlane * 0.92f, 320f, 1400f);
            cloudDomeGo.transform.localScale = Vector3.one * domeRadius;
        }

        ApplyShaderState(dt);
    }

    private void ApplyShaderState(float dt)
    {
        if (cloudMaterial == null) return;

        smoothedRainFactor = dt > 0f
            ? Mathf.MoveTowards(smoothedRainFactor, rainCloudFactor, dt * 0.35f)
            : rainCloudFactor;

        // Angin mendorong awan cumulus & cirrus (cirrus bergerak sedikit lebih cepat di ketinggian tinggi)
        Vector2 wDir = new Vector2(windDirection.x, windDirection.z);
        if (wDir.sqrMagnitude < 0.001f) wDir = Vector2.right;
        wDir.Normalize();

        float baseSpd = Mathf.Clamp(skyCloudSpeed, 0.02f, 0.35f);
        float spd = baseSpd * Mathf.Lerp(1f, 1.80f, smoothedRainFactor);
        windOffset.x += wDir.x * spd * dt;
        windOffset.y += wDir.y * spd * dt;
        windOffset.z += wDir.x * (spd * 1.40f) * dt;
        windOffset.w += wDir.y * (spd * 1.40f) * dt;

        float t = DayNightCycle.Instance != null ? (DayNightCycle.Instance.Hour / 24f) : 0.45f;
        Color topCol    = cloudTopGradient.Evaluate(t);
        Color shadowCol = cloudShadowGradient.Evaluate(t);
        Color rimCol    = sunRimGradient.Evaluate(t);

        // Gelapkan & tebalkan awan saat hujan/badai petir
        Color stormTop    = new Color(0.24f, 0.27f, 0.33f, 1f);
        Color stormShadow = new Color(0.09f, 0.11f, 0.15f, 1f);
        topCol    = Color.Lerp(topCol, stormTop, smoothedRainFactor * 0.88f);
        shadowCol = Color.Lerp(shadowCol, stormShadow, smoothedRainFactor * 0.92f);

        Color horizonCol = RenderSettings.fogColor.maxColorComponent > 0.05f
            ? RenderSettings.fogColor
            : Color.Lerp(shadowCol, topCol, 0.65f);

        Vector3 sunDir = new Vector3(0.45f, 0.72f, 0.30f).normalized;
        if (cachedSunLight == null) FindSunLight();
        if (cachedSunLight != null)
            sunDir = (-cachedSunLight.transform.forward).normalized;

        float coverage = Mathf.Lerp(clearCoverage, stormCoverage, smoothedRainFactor);
        float softness = Mathf.Lerp(0.24f, 0.16f, smoothedRainFactor);
        float density  = Mathf.Lerp(1.20f, 2.15f, smoothedRainFactor);
        float cirrus   = Mathf.Lerp(0.34f, 0.05f, smoothedRainFactor);

        cloudMaterial.SetColor(PropTopColor, topCol);
        cloudMaterial.SetColor(PropShadowColor, shadowCol);
        cloudMaterial.SetColor(PropRimColor, rimCol);
        cloudMaterial.SetColor(PropHorizonColor, horizonCol);
        cloudMaterial.SetVector(PropSunDir, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
        cloudMaterial.SetVector(PropWindOffset, windOffset);
        cloudMaterial.SetFloat(PropCloudScale, cloudScale);
        cloudMaterial.SetFloat(PropCloudAltitude, cloudAltitude);
        cloudMaterial.SetFloat(PropCoverage, coverage);
        cloudMaterial.SetFloat(PropSoftness, softness);
        cloudMaterial.SetFloat(PropDensity, density);
        cloudMaterial.SetFloat(PropCirrus, cirrus);
        cloudMaterial.SetFloat(PropStormDark, smoothedRainFactor);
    }

    public void SetWeatherCover(float rainFactor)
    {
        rainCloudFactor = Mathf.Clamp01(rainFactor);
    }

    public bool TryGetRainOrigin(Vector3 cameraPosition, out Vector3 origin)
    {
        origin = cameraPosition + new Vector3(Random.Range(-18f, 18f), 68f, Random.Range(-18f, 18f));
        return rainCloudFactor > 0.05f;
    }
}
