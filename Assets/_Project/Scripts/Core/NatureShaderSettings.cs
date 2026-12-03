using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pengendali terpusat untuk Pengaturan Shader Realistis & Animasi Gerak Alam
/// (Pohon, Rumput, Bunga, dan Air Sungai/Rawa) serta manajer grid spasial pohon.
/// - Jika AKTIF (default): shader dedaunan, rumput, bunga, dan gelombang sungai bergerak realistis,
///   namun dioptimalkan dengan grid jarak (< 42m) agar putaran kamera tetap mulus bebas lag.
/// - Jika MATI: seluruh pohon, semak, rumput, bunga, dan permukaan air sungai/sumur/rawa
///   berhenti bergerak sepenuhnya (100% diam) dan memakai jalur shader statis super ringan.
/// </summary>
public class NatureShaderSettings : MonoBehaviour
{
    public const string PrefsKey = "eldara_nature_motion";
    public const string StaticKeyword = "_ELDARA_STATIC_NATURE";

    private static readonly int MotionFloatId = Shader.PropertyToID("_EldaraNatureMotion");

    private static NatureShaderSettings instance;
    private static bool initialized;
    private static bool isMotionEnabled = true;

    public static event Action<bool> OnMotionChanged;

    public static bool IsMotionEnabled
    {
        get
        {
            if (!initialized) LoadFromPrefs();
            return isMotionEnabled;
        }
    }

    // ── Grid Spasial Pohon & Semak (menggantikan ribuan Update() per-pohon) ──
    private const float TreeCellSize = 20f;
    private const float TreeActiveRadius = 42f;
    private const float TreeActiveRadiusSqr = TreeActiveRadius * TreeActiveRadius;

    private static readonly Dictionary<Vector2Int, List<TreeWindSway>> treeGrid =
        new Dictionary<Vector2Int, List<TreeWindSway>>();
    private static readonly HashSet<TreeWindSway> activeTrees =
        new HashSet<TreeWindSway>();
    private static readonly List<TreeWindSway> treesToReset =
        new List<TreeWindSway>(64);

    private Transform viewerTransform;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        LoadFromPrefs();
        ApplyShaderState(isMotionEnabled);

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void LoadFromPrefs()
    {
        isMotionEnabled = PlayerPrefs.GetInt(PrefsKey, 1) == 1;
        initialized = true;
    }

    public static void SetMotionEnabled(bool enabled)
    {
        isMotionEnabled = enabled;
        initialized = true;
        PlayerPrefs.SetInt(PrefsKey, enabled ? 1 : 0);
        PlayerPrefs.Save();

        ApplyShaderState(enabled);

        if (!enabled)
        {
            ResetAllActiveTrees();
        }

        EnsureInstance();
        OnMotionChanged?.Invoke(enabled);
    }

    private static void ApplyShaderState(bool motionEnabled)
    {
        if (motionEnabled)
        {
            Shader.DisableKeyword(StaticKeyword);
            Shader.SetGlobalFloat(MotionFloatId, 1f);
        }
        else
        {
            Shader.EnableKeyword(StaticKeyword);
            Shader.SetGlobalFloat(MotionFloatId, 0f);
        }
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        LoadFromPrefs();
        ApplyShaderState(isMotionEnabled);

        if (scene.name != "MainMenu")
        {
            EnsureInstance();
            if (instance != null) instance.viewerTransform = null;
        }

        OnMotionChanged?.Invoke(isMotionEnabled);
    }

    public static NatureShaderSettings EnsureInstance()
    {
        if (!Application.isPlaying) return instance;
        if (instance != null) return instance;

        var existing = FindFirstObjectByType<NatureShaderSettings>();
        if (existing != null)
        {
            instance = existing;
            return instance;
        }

        var go = new GameObject("[NatureShaderSettings]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<NatureShaderSettings>();
        return instance;
    }

    public static void RegisterTree(TreeWindSway tree)
    {
        if (tree == null) return;
        Vector2Int cell = GetTreeCell(tree.WorldPos);
        if (!treeGrid.TryGetValue(cell, out var list))
        {
            list = new List<TreeWindSway>(16);
            treeGrid[cell] = list;
        }
        if (!list.Contains(tree))
        {
            list.Add(tree);
        }

        if (Application.isPlaying && instance == null)
        {
            EnsureInstance();
        }
    }

    public static void UnregisterTree(TreeWindSway tree)
    {
        if (tree == null) return;
        Vector2Int cell = GetTreeCell(tree.WorldPos);
        if (treeGrid.TryGetValue(cell, out var list))
        {
            list.Remove(tree);
        }
        activeTrees.Remove(tree);
    }

    private static Vector2Int GetTreeCell(Vector3 pos)
    {
        return new Vector2Int(
            Mathf.FloorToInt(pos.x / TreeCellSize),
            Mathf.FloorToInt(pos.z / TreeCellSize)
        );
    }

    private static void ResetAllActiveTrees()
    {
        foreach (var t in activeTrees)
        {
            if (t != null) t.ResetRotation();
        }
        activeTrees.Clear();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        LoadFromPrefs();
        ApplyShaderState(isMotionEnabled);
    }

    private void Update()
    {
        if (!isMotionEnabled)
        {
            if (activeTrees.Count > 0) ResetAllActiveTrees();
            return;
        }

        if (treeGrid.Count == 0) return;

        if (viewerTransform == null)
        {
            var cam = Camera.main;
            if (cam != null) viewerTransform = cam.transform;
            else
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) viewerTransform = p.transform;
            }
            if (viewerTransform == null) return;
        }

        Vector3 viewerPos = viewerTransform.position;
        int cx = Mathf.FloorToInt(viewerPos.x / TreeCellSize);
        int cz = Mathf.FloorToInt(viewerPos.z / TreeCellSize);
        float now = Time.time;

        // Reset pohon yang sudah keluar dari radius aktif 42m
        treesToReset.Clear();
        foreach (var t in activeTrees)
        {
            if (t == null) continue;
            float dx = t.WorldPos.x - viewerPos.x;
            float dz = t.WorldPos.z - viewerPos.z;
            if (dx * dx + dz * dz > TreeActiveRadiusSqr)
            {
                treesToReset.Add(t);
            }
        }
        for (int i = 0; i < treesToReset.Count; i++)
        {
            var t = treesToReset[i];
            if (t != null)
            {
                t.ResetRotation();
                activeTrees.Remove(t);
            }
        }

        // Hanya update pohon di petak 5x5 sekitar kamera (radius <= 42m)
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                var cell = new Vector2Int(cx + dx, cz + dz);
                if (!treeGrid.TryGetValue(cell, out var list)) continue;

                for (int i = 0; i < list.Count; i++)
                {
                    var item = list[i];
                    if (item == null) continue;

                    float ddx = item.WorldPos.x - viewerPos.x;
                    float ddz = item.WorldPos.z - viewerPos.z;
                    if (ddx * ddx + ddz * ddz <= TreeActiveRadiusSqr)
                    {
                        item.ApplySway(now);
                        activeTrees.Add(item);
                    }
                    else if (item.IsSwaying)
                    {
                        item.ResetRotation();
                        activeTrees.Remove(item);
                    }
                }
            }
        }
    }
}
