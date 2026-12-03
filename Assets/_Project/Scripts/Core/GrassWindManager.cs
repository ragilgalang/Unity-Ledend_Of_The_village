using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manajer pusat ayunan angin rumpun rumput 3D & bunga Desa Eldara.
/// Membagi objek rumput ke dalam grid spasial 15m x 15m.
/// Hanya petak-petak di dekat kamera/pemain (< 25m) yang di-update rotasinya.
/// Menghilangkan ribuan panggilan Update() MonoBehaviour per frame -> Performa CPU naik drastis,
/// bebas lag saat menggeser atau memutar kamera!
/// </summary>
public class GrassWindManager : MonoBehaviour
{
    private static GrassWindManager instance;
    public static GrassWindManager Instance
    {
        get
        {
            if (instance == null && Application.isPlaying)
            {
                var existing = Object.FindFirstObjectByType<GrassWindManager>();
                if (existing != null)
                {
                    instance = existing;
                }
                else
                {
                    var go = new GameObject("[GrassWindManager]");
                    instance = go.AddComponent<GrassWindManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    private const float CellSize = 15f;
    private const float ActiveRadius = 24f;
    private const float ActiveRadiusSqr = ActiveRadius * ActiveRadius;

    private static readonly Dictionary<Vector2Int, List<GrassWindSway>> grid = new Dictionary<Vector2Int, List<GrassWindSway>>();
    private static readonly HashSet<GrassWindSway> activeSwaying = new HashSet<GrassWindSway>();
    private static readonly List<GrassWindSway> toReset = new List<GrassWindSway>();

    private Transform viewerTransform;
    private Vector3 windDirection = new Vector3(1f, 0f, 0.25f);
    private Vector3 tiltAxis;

    public static void Register(GrassWindSway sway)
    {
        if (sway == null) return;
        Vector2Int cell = GetCell(sway.worldPos);
        if (!grid.TryGetValue(cell, out var list))
        {
            list = new List<GrassWindSway>(32);
            grid[cell] = list;
        }
        if (!list.Contains(sway))
        {
            list.Add(sway);
        }

        // Pancing inisialisasi manager saat runtime
        if (Application.isPlaying && instance == null)
        {
            var _ = Instance;
        }
    }

    public static void Unregister(GrassWindSway sway)
    {
        if (sway == null) return;
        Vector2Int cell = GetCell(sway.worldPos);
        if (grid.TryGetValue(cell, out var list))
        {
            list.Remove(sway);
        }
        activeSwaying.Remove(sway);
    }

    private static Vector2Int GetCell(Vector3 pos)
    {
        return new Vector2Int(Mathf.FloorToInt(pos.x / CellSize), Mathf.FloorToInt(pos.z / CellSize));
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        Vector3 windNorm = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : Vector3.right;
        tiltAxis = Vector3.Cross(windNorm, Vector3.up);
    }

    void Update()
    {
        if (!NatureShaderSettings.IsMotionEnabled)
        {
            if (activeSwaying.Count > 0)
            {
                foreach (var s in activeSwaying)
                {
                    if (s != null) s.ResetRotation();
                }
                activeSwaying.Clear();
            }
            return;
        }

        if (grid.Count == 0) return;

        if (viewerTransform == null)
        {
            if (Camera.main != null) viewerTransform = Camera.main.transform;
            else
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) viewerTransform = p.transform;
            }
            if (viewerTransform == null) return;
        }

        Vector3 viewerPos = viewerTransform.position;
        int centerCellX = Mathf.FloorToInt(viewerPos.x / CellSize);
        int centerCellZ = Mathf.FloorToInt(viewerPos.z / CellSize);

        float time = Time.time * 1.8f;

        // Reset rumput yang sekarang berada di luar jangkauan radius aktif
        toReset.Clear();
        foreach (var s in activeSwaying)
        {
            if (s == null) continue;
            float dx = s.worldPos.x - viewerPos.x;
            float dz = s.worldPos.z - viewerPos.z;
            if (dx * dx + dz * dz > ActiveRadiusSqr)
            {
                toReset.Add(s);
            }
        }

        for (int i = 0; i < toReset.Count; i++)
        {
            var s = toReset[i];
            if (s != null)
            {
                s.ResetRotation();
                activeSwaying.Remove(s);
            }
        }

        // Cek sel grid dalam radius 3x3 (area 45m x 45m di sekitar pemain)
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                var cell = new Vector2Int(centerCellX + dx, centerCellZ + dz);
                if (!grid.TryGetValue(cell, out var list)) continue;

                for (int i = 0; i < list.Count; i++)
                {
                    var item = list[i];
                    if (item == null) continue;

                    float distDx = item.worldPos.x - viewerPos.x;
                    float distDz = item.worldPos.z - viewerPos.z;
                    float distSqr = distDx * distDx + distDz * distDz;

                    if (distSqr <= ActiveRadiusSqr)
                    {
                        item.ApplySway(time, tiltAxis);
                        activeSwaying.Add(item);
                    }
                    else if (item.isSwaying)
                    {
                        item.ResetRotation();
                        activeSwaying.Remove(item);
                    }
                }
            }
        }
    }
}
