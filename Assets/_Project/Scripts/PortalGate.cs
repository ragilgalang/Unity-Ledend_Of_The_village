using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gerbang portal berkinerja tinggi untuk Legenda Desa Eldara:
/// - Teleport dalam scene (Desa <-> Jungle)
/// - Teleport antar-scene (Desa Eldara <-> SwampBiome / Goblin Biome)
/// - Menghilangkan jeda/freeze dengan Asynchronous Scene Loading & Portal Warp Transition UI
/// - Penyesuaian trigger otomatis agar pemain langsung diteleportasi tanpa harus menunggu
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class PortalGate : MonoBehaviour
{
    [Header("Tujuan (Dalam Scene)")]
    public Transform destination;
    public string portalLabel = "Portal";

    [Header("Tujuan (Pindah Scene)")]
    [Tooltip("Nama scene tujuan jika ingin berpindah scene (mis. SwampBiome atau SampleScene). Kosongkan jika teleport di scene yang sama.")]
    public string targetSceneName;
    [Tooltip("Nama GameObject titik tiba (spawn point) di scene tujuan.")]
    public string targetSpawnPointName;

    public static string s_pendingSpawnTarget;
    public static Color s_pendingPortalColor = new Color(0.6f, 0.2f, 0.9f);
    public static string s_pendingPortalLabel = "Portal";
    public static bool s_isTeleporting = false;

    [Header("Perilaku")]
    public float cooldown = 1.2f;
    public float flashDuration = 0.6f;
    public Color flashColor = new Color(0.6f, 0.2f, 0.9f, 1f);

    [Header("Visual")]
    public Renderer[] energyRenderers;   // lapisan energi (tekstur digulirkan)
    public Vector2[] scrollSpeeds;       // kecepatan gulir tiap lapisan (UV per detik)
    public Light glowLight;
    public float lightBase = 2.5f;
    public float lightPulse = 0.7f;
    public Transform orbitPivot;         // pivot bola cahaya yang berputar
    public float orbitSpeed = 45f;

    // Cooldown dibagi antar semua portal agar tidak bolak-balik saat baru tiba
    static float s_nextAllowedTime;

    Material[] _mats;
    string[] _texProp;
    float _flash;

    void Reset()
    {
        var box = GetComponent<BoxCollider>();
        if (box)
        {
            box.isTrigger = true;
            var s = box.size;
            if (s.z < 1.6f) s.z = 1.6f;
            box.size = s;
        }
    }

    void Awake()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "SampleScene" &&
            (!string.IsNullOrEmpty(targetSceneName) && targetSceneName == "OceanWorld"))
        {
            Destroy(transform.root.gameObject);
            return;
        }

        // Pastikan BoxCollider selalu isTrigger dan memiliki ketebalan memadai (minimal 1.6m)
        // agar pemain langsung terdeteksi seketika saat menyentuh tirai portal!
        var box = GetComponent<BoxCollider>();
        if (box)
        {
            box.isTrigger = true;
            if (box.size.z < 1.6f)
            {
                var s = box.size;
                s.z = 1.6f;
                box.size = s;
            }
        }

        int n = energyRenderers != null ? energyRenderers.Length : 0;
        _mats = new Material[n];
        _texProp = new string[n];
        for (int i = 0; i < n; i++)
        {
            if (!energyRenderers[i]) continue;
            _mats[i] = Application.isPlaying ? energyRenderers[i].material : energyRenderers[i].sharedMaterial;
            if (_mats[i] != null)
                _texProp[i] = _mats[i].HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        }

        // Jika destination null dan bukan portal cross-scene, cari Arrival_Jungle / Arrival_Village
        if (!destination && string.IsNullOrEmpty(targetSceneName))
        {
            string arrivalName = portalLabel.Contains("Desa") ? "Arrival_Village" : "Arrival_Jungle";
            destination = FindTransformIncludingInactive(arrivalName);
        }
    }

    public static Transform FindTransformIncludingInactive(string targetName)
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded) return null;
        var roots = scene.GetRootGameObjects();
        foreach (var root in roots)
        {
            if (root.name == targetName) return root.transform;
            var found = FindInChildren(root.transform, targetName);
            if (found != null) return found;
        }
        return null;
    }

    static Transform FindInChildren(Transform parent, string targetName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            var child = parent.GetChild(i);
            if (child.name == targetName) return child;
            var res = FindInChildren(child, targetName);
            if (res != null) return res;
        }
        return null;
    }

    void OnDestroy()
    {
        if (_mats == null) return;
        foreach (var m in _mats) if (m) Destroy(m);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (_mats != null && scrollSpeeds != null)
        {
            for (int i = 0; i < _mats.Length && i < scrollSpeeds.Length; i++)
            {
                if (!_mats[i]) continue;
                Vector2 o = _mats[i].GetTextureOffset(_texProp[i]) + scrollSpeeds[i] * dt;
                o.x = Mathf.Repeat(o.x, 1f);
                o.y = Mathf.Repeat(o.y, 1f);
                _mats[i].SetTextureOffset(_texProp[i], o);
            }
        }

        if (glowLight) glowLight.intensity = lightBase + Mathf.Sin(Time.time * 2.2f) * lightPulse;
        if (orbitPivot) orbitPivot.Rotate(0f, 0f, orbitSpeed * dt, Space.Self);
        if (_flash > 0f) _flash -= dt;
    }

    void OnTriggerEnter(Collider other)
    {
        if (s_isTeleporting) return;
        if (Time.time < s_nextAllowedTime) return;

        // Cari CharacterController di object itu sendiri atau parent-nya
        var cc = other.GetComponent<CharacterController>()
                 ?? other.GetComponentInParent<CharacterController>();

        if (!cc) return;

        // ── 1. PINDAH SCENE (CROSS-SCENE TELEPORT DENGAN ASYNC LOADING) ──
        if (!string.IsNullOrEmpty(targetSceneName))
        {
            // Kunci Portal Rawa sebelum pemain mengalahkan Raja Goblin di Biome Goblin!
            if (string.Equals(targetSceneName, "SwampBiome", System.StringComparison.OrdinalIgnoreCase) &&
                !GoblinWildAI.IsGoblinKingDefeated())
            {
                s_nextAllowedTime = Time.time + 1.8f;
                EldaraGameplayFx.SpawnBurst(cc.transform.position + Vector3.up * 1.15f,
                    new Color(1.00f, 0.34f, 0.28f), new Color(0.68f, 0.20f, 0.92f), 18, 3.2f, 0.09f, 0.48f);
                InventoryUI.ShowToast("<color=#FF6B6B>🔒 Portal Rawa Terkunci!</color> Kalahkan <color=#FFD166>Raja Goblin</color> di <color=#7CFF88>Biome Goblin</color> terlebih dahulu untuk membuka segel portal ini!");
                return;
            }

            Debug.Log($"[PortalGate] '{portalLabel}': Memulai Teleport Cross-Scene ke '{targetSceneName}'...");
            s_isTeleporting = true;
            s_nextAllowedTime = Time.time + 100f; // Kunci sampai tiba di scene tujuan
            s_pendingSpawnTarget = targetSpawnPointName;
            s_pendingPortalColor = flashColor;
            s_pendingPortalLabel = portalLabel;

            // Kunci input gerak pemain seketika agar tidak meluncur atau memicu dialog NPC saat transisi
            var pc = cc.GetComponent<PlayerController>();
            if (pc) pc.inputLocked = true;

            StartCoroutine(CrossSceneTeleportRoutine(targetSceneName, flashColor, portalLabel));
            return;
        }

        // ── 2. TELEPORT DALAM SCENE (INSTANT POSITION SNAP) ──
        if (!destination)
        {
            string arrivalName = portalLabel.Contains("Desa") ? "Arrival_Village" : "Arrival_Jungle";
            destination = FindTransformIncludingInactive(arrivalName);
        }

        if (!destination)
        {
            Debug.LogError($"[PortalGate] '{portalLabel}': destination NULL — teleport dibatalkan!");
            return;
        }

        // Pastikan hierarki tujuan dan semua parent/root aktif
        Transform cur = destination;
        while (cur != null)
        {
            if (!cur.gameObject.activeSelf) cur.gameObject.SetActive(true);
            cur = cur.parent;
        }

        s_nextAllowedTime = Time.time + cooldown;

        bool wasEnabled = cc.enabled;
        cc.enabled = false;
        cc.transform.SetPositionAndRotation(destination.position, destination.rotation);
        cc.enabled = wasEnabled;
        Physics.SyncTransforms();

        var rig = CameraRig.Instance ?? Object.FindFirstObjectByType<CameraRig>();
        if (rig)
        {
            rig.SetYaw(destination.eulerAngles.y);
        }

        var crd = ChunkRenderDistance.Instance ?? Object.FindFirstObjectByType<ChunkRenderDistance>();
        if (crd != null) crd.UpdateAll(true);

        _flash = flashDuration;
    }

    IEnumerator CrossSceneTeleportRoutine(string sceneName, Color col, string label)
    {
        // 1. Tampilkan layar transisi warp seketika (respons 0 milidetik ke pemain!)
        try
        {
            PortalWarpOverlay.ShowWarp(col, label);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[PortalGate] Gagal menampilkan warp overlay: {ex.Message}");
        }

        // Tunggu 0.2 detik agar animasi pendaran portal terlihat memukau
        yield return new WaitForSecondsRealtime(0.20f);

        // Simpan progres dunia aktif sebelum berpindah biome agar tas, HP, lapar, XP & quest terbawa utuh
        SaveSystem.TrySaveActiveWorld(showToast: false);
        EldaraWorldStore.MarkPendingWorldLoad();

        // 2. Load scene baru secara Asynchronous di latar belakang (tidak membekukan OS)
        AsyncOperation op = null;
        try
        {
            op = SceneManager.LoadSceneAsync(sceneName);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[PortalGate] Gagal memuat scene '{sceneName}': {ex.Message}");
            s_isTeleporting = false;
            s_nextAllowedTime = Time.time + 1f;
            var playerObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (playerObj)
            {
                var pc = playerObj.GetComponent<PlayerController>();
                if (pc) pc.inputLocked = false;
            }
            yield break;
        }

        if (op != null)
        {
            while (!op.isDone)
            {
                yield return null;
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RegisterSceneLoadHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (string.IsNullOrEmpty(s_pendingSpawnTarget)) return;

        string targetName = s_pendingSpawnTarget;
        Color portalCol = s_pendingPortalColor;
        string portalLbl = s_pendingPortalLabel;
        s_pendingSpawnTarget = null;

        var runner = new GameObject("PortalArrivalRunner");
        runner.AddComponent<ArrivalRunner>().Begin(targetName, portalCol, portalLbl);
    }

    /// <summary>Menaruh Player di tanah titik tiba di scene baru, lalu membuka efek portal secara mulus.</summary>
    class ArrivalRunner : MonoBehaviour
    {
        public void Begin(string targetName, Color col, string label)
        {
            StartCoroutine(Run(targetName, col, label));
        }

        IEnumerator Run(string targetName, Color col, string label)
        {
            // Tunggu frame pertama selesai
            yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            var dest = FindTransformIncludingInactive(targetName);
            var playerObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");

            if (dest && playerObj)
            {
                var cc = playerObj.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;

                Vector3 pos = SnapToGround(dest.position);
                playerObj.transform.SetPositionAndRotation(pos, dest.rotation);
                Physics.SyncTransforms();
                if (cc) cc.enabled = true;

                var rig = CameraRig.Instance ?? Object.FindFirstObjectByType<CameraRig>();
                if (rig)
                {
                    rig.SetYaw(dest.eulerAngles.y);
                }

                var pc = playerObj.GetComponent<PlayerController>();
                if (pc) pc.inputLocked = false;

                Debug.Log($"[PortalGate] Player berhasil diposisikan di '{targetName}' ({pos}).");
            }
            else
            {
                Debug.LogWarning($"[PortalGate] Target spawn '{targetName}' atau Player tidak ditemukan di scene baru!");
            }

            // Segera perbarui ChunkRenderDistance di scene baru jika ada
            var crd = ChunkRenderDistance.Instance ?? Object.FindFirstObjectByType<ChunkRenderDistance>();
            if (crd != null) crd.UpdateAll(true);

            // Transisi fade out visual portal dengan lembut
            if (PortalWarpOverlay.Instance != null)
            {
                yield return PortalWarpOverlay.Instance.FadeOutRoutine(0.40f);
            }

            s_nextAllowedTime = Time.time + 1.2f; // cooldown singkat 1.2 detik
            s_isTeleporting = false;
            Destroy(gameObject);
        }
    }

    static Vector3 SnapToGround(Vector3 p)
    {
        var hits = Physics.RaycastAll(p + Vector3.up * 40f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.NegativeInfinity;
        bool found = false;
        foreach (var h in hits)
        {
            if (h.point.y > p.y + 2.0f) continue;
            if (h.point.y > bestY) { bestY = h.point.y; found = true; }
        }
        if (found) return new Vector3(p.x, bestY + 0.35f, p.z);

        var t = Terrain.activeTerrain;
        if (t) return new Vector3(p.x, t.SampleHeight(p) + t.transform.position.y + 0.5f, p.z);
        return p + Vector3.up * 0.5f;
    }

    void OnGUI()
    {
        if (_flash <= 0f || Event.current.type != EventType.Repaint) return;
        var c = flashColor;
        c.a = Mathf.Clamp01(_flash / Mathf.Max(0.01f, flashDuration));
        GUI.color = c;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void OnDrawGizmos()
    {
        if (!destination) return;
        Gizmos.color = new Color(0.3f, 1f, 0.6f);
        Gizmos.DrawLine(transform.position + Vector3.up * 2f, destination.position);
        Gizmos.DrawWireSphere(destination.position, 0.6f);
    }
}
