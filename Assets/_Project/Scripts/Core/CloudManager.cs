using UnityEngine;

/// <summary>
/// Sistem Awan Dinamis 3D yang melayang dan bergerak ditiup angin di langit Desa Eldara.
/// Warna awan berubah secara dinamis mengikuti waktu siang, senja, dan malam.
/// </summary>
public class CloudManager : MonoBehaviour
{
    public static CloudManager Instance { get; private set; }

    [Header("Jumlah & Ketinggian Awan")]
    [SerializeField] int cloudCount = 12;
    [SerializeField] float minHeight = 75f;
    [SerializeField] float maxHeight = 115f;
    [SerializeField] float mapBounds = 220f;

    [Header("Pergerakan Angin")]
    [SerializeField] Vector3 windDirection = new Vector3(1f, 0f, 0.25f);
    [SerializeField] float windSpeed = 3.5f;

    [Header("Warna Awan Sesuai Waktu")]
    [SerializeField] Gradient cloudColorGradient;

    private GameObject[] clouds;
    private Material cloudMaterial;
    private Material cloudUndersideMaterial;
    float rainCloudFactor;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        CreateCloudMaterial();
        SpawnClouds();
    }

    void CreateCloudMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        cloudMaterial = new Material(shader);
        cloudMaterial.name = "M_Dynamic_Cloud";
        cloudMaterial.SetFloat("_Smoothness", 0.12f);
        cloudMaterial.SetFloat("_Metallic", 0f);
        cloudMaterial.EnableKeyword("_ALPHAPREMULTIPLY_ON");

        cloudUndersideMaterial = new Material(cloudMaterial);
        cloudUndersideMaterial.name = "M_Dynamic_Storm_Underside";

        // Gradient warna awan default jika belum diset
        if (cloudColorGradient == null || cloudColorGradient.colorKeys.Length == 0)
        {
            cloudColorGradient = new Gradient();
            cloudColorGradient.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.25f, 0.32f, 0.45f), 0.0f),  // Tengah Malam (Biru gelap keperakan)
                    new GradientColorKey(new Color(1.0f, 0.75f, 0.60f), 0.25f),  // Fajar (Oranye lembut)
                    new GradientColorKey(new Color(1.0f, 1.0f, 1.0f), 0.50f),    // Siang Terik (Putih bersih)
                    new GradientColorKey(new Color(1.0f, 0.55f, 0.40f), 0.75f),  // Senja (Merah tembaga / lembayung)
                    new GradientColorKey(new Color(0.25f, 0.32f, 0.45f), 1.0f)   // Tengah Malam
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.9f, 0f),
                    new GradientAlphaKey(0.9f, 1f)
                }
            );
        }
    }

    void SpawnClouds()
    {
        clouds = new GameObject[cloudCount];
        float baseY = Camera.main != null ? Camera.main.transform.position.y : 0f;
        float lo = Mathf.Max(minHeight, baseY + 55f);
        float hi = Mathf.Max(maxHeight, lo + 35f);
        Vector3 center = Camera.main != null ? Camera.main.transform.position : Vector3.zero;

        for (int i = 0; i < cloudCount; i++)
        {
            var cloudObj = new GameObject($"Cloud_{i + 1}");
            cloudObj.transform.SetParent(transform);

            // Posisi acak tinggi di langit sekitar area pemain
            float x = center.x + Random.Range(-mapBounds, mapBounds);
            float y = Random.Range(lo, hi);
            float z = center.z + Random.Range(-mapBounds, mapBounds);
            cloudObj.transform.position = new Vector3(x, y, z);

            // Bangun gumpalan awan 3D organik (5 sampai 8 bola tumpang tindih)
            BuildCloudCluster(cloudObj.transform);

            clouds[i] = cloudObj;
        }
    }

    void BuildCloudCluster(Transform parent)
    {
        int puffCount = Random.Range(13, 18);
        float baseScale = Random.Range(2.2f, 3.4f);

        for (int p = 0; p < puffCount; p++)
        {
            var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puff.name = $"Puff_{p}";
            puff.transform.SetParent(parent, false);

            // Hapus collider agar tidak membebani physics
            var col = puff.GetComponent<Collider>();
            if (col) DestroyImmediate(col);

            // Offset gumpalan awan dari pusat
            Vector3 offset = new Vector3(
                Random.Range(-8f, 8f),
                p < 5 ? Random.Range(-3f, -1f) : Random.Range(-0.5f, 4f),
                Random.Range(-5f, 5f)
            );
            puff.transform.localPosition = offset;

            // Skala elips/gepeng pipih khas awan
            Vector3 scale = new Vector3(
                Random.Range(5f, 8f) * baseScale,
                Random.Range(2.2f, 4f) * baseScale,
                Random.Range(4f, 7f) * baseScale
            );
            puff.transform.localScale = scale;

            // Beri material awan bersama
            var renderer = puff.GetComponent<MeshRenderer>();
            if (renderer)
            {
                renderer.sharedMaterial = p < 5 ? cloudUndersideMaterial : cloudMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Opsional: matikan shadow awan agar ringan
                renderer.receiveShadows = false;
            }
        }
    }

    void Update()
    {
        if (clouds == null) return;

        Vector3 moveStep = windDirection.normalized * (windSpeed * Time.deltaTime);
        Vector3 center = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        float lo = Mathf.Max(minHeight, center.y + 55f);
        float hi = Mathf.Max(maxHeight, lo + 35f);

        // Gerakkan setiap awan ditiup angin
        for (int i = 0; i < clouds.Length; i++)
        {
            if (!clouds[i]) continue;

            clouds[i].transform.position += moveStep;

            Vector3 pos = clouds[i].transform.position;

            // Jika awan keluar dari batas area di sekitar kamera/pemain, putar balik ke sisi seberang
            if (pos.x - center.x > mapBounds)
            {
                pos.x = center.x - mapBounds;
                pos.z = center.z + Random.Range(-mapBounds, mapBounds);
                pos.y = Random.Range(lo, hi);
                clouds[i].transform.position = pos;
            }
            else if (pos.x - center.x < -mapBounds)
            {
                pos.x = center.x + mapBounds;
                pos.z = center.z + Random.Range(-mapBounds, mapBounds);
                pos.y = Random.Range(lo, hi);
                clouds[i].transform.position = pos;
            }

            if (pos.z - center.z > mapBounds) pos.z = center.z - mapBounds;
            else if (pos.z - center.z < -mapBounds) pos.z = center.z + mapBounds;
        }

        // Sinkronisasi warna awan dengan siklus waktu (DayNightCycle)
        if (DayNightCycle.Instance && cloudMaterial && cloudColorGradient != null)
        {
            float t = DayNightCycle.Instance.Hour / 24f;
            Color currentColor = cloudColorGradient.Evaluate(t);
            Color stormColor = new Color(0.16f, 0.19f, 0.24f, 1f);
            Color weatherColor = Color.Lerp(currentColor, stormColor, rainCloudFactor);
            Color undersideColor = Color.Lerp(weatherColor, new Color(0.08f, 0.10f, 0.13f), rainCloudFactor * 0.75f);
            cloudMaterial.SetColor("_BaseColor", weatherColor);
            cloudMaterial.color = weatherColor;
            cloudUndersideMaterial.SetColor("_BaseColor", undersideColor);
            cloudUndersideMaterial.color = undersideColor;
        }
    }

    public void SetWeatherCover(float rainFactor)
    {
        rainCloudFactor = Mathf.Clamp01(rainFactor);
    }

    public bool TryGetRainOrigin(Vector3 cameraPosition, out Vector3 origin)
    {
        origin = cameraPosition + Vector3.up * 55f;
        if (rainCloudFactor <= 0.05f || clouds == null) return false;

        float bestScore = float.MaxValue;
        bool found = false;
        for (int i = 0; i < clouds.Length; i++)
        {
            if (!clouds[i]) continue;
            Vector3 cloudPosition = clouds[i].transform.position;
            if (cloudPosition.y <= cameraPosition.y) continue;

            float planarDistance = new Vector2(cloudPosition.x - cameraPosition.x, cloudPosition.z - cameraPosition.z).sqrMagnitude;
            float score = planarDistance + Mathf.Abs(cloudPosition.y - (cameraPosition.y + 45f)) * 8f;
            if (score < bestScore)
            {
                bestScore = score;
                origin = cloudPosition + Vector3.down * 7f;
                found = true;
            }
        }
        return found;
    }
}

