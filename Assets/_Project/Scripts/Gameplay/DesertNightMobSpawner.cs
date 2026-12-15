using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem spawn otomatis Zombie Gurun (Desert Husk HD) di bioma Padang Pasir saat malam hari:
/// - Hanya aktif saat malam (TimePhase.Night / jam 19:00–05:30) ketika pemain berada di bioma Desert.
/// - Mengikuti aturan Mode Damai (tidak muncul) &amp; Mode Kreatif (tetap bisa terlihat tetapi tidak menyerang).
/// - Dibatasi maksimal 8 mob liar sekaligus agar performa tetap 60+ FPS.
/// - Saat fajar tiba, Zombie Gurun liar di permukaan pasir otomatis menghilang kembali ke dalam pasir
///   (tidak memengaruhi penjaga bawah tanah Desert Temple).
/// </summary>
public class DesertNightMobSpawner : MonoBehaviour
{
    public const int MaxNightHusks = 8;
    private const float SpawnInterval = 3.6f;
    private const float MinSpawnDist = 18f;
    private const float MaxSpawnDist = 42f;
    private const float DespawnDist = 78f;

    private static DesertNightMobSpawner instance;

    private readonly List<DesertHuskAI> activeNightMobs = new List<DesertHuskAI>(MaxNightHusks + 2);
    private Transform playerTr;
    private Transform templeTr;
    private float spawnTimer = 2.0f;
    private float dawnDespawnTimer;
    private int lastNotifiedDay = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureSpawnerInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureSpawnerInActiveScene();
    }

    private static void EnsureSpawnerInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (instance != null) return;

        var existing = FindFirstObjectByType<DesertNightMobSpawner>();
        if (existing != null)
        {
            instance = existing;
            return;
        }

        var go = new GameObject("DesertNightMobSpawner");
        instance = go.AddComponent<DesertNightMobSpawner>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        PruneNullOrDeadMobs();

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }
        if (playerTr == null) return;

        if (templeTr == null)
        {
            var templeGo = GameObject.Find("Desert_Temple_HD");
            if (templeGo != null) templeTr = templeGo.transform;
        }

        // Hapus mob liar yang terlalu jauh dari pemain agar slot spawn selalu segar di sekitar pemain
        for (int i = activeNightMobs.Count - 1; i >= 0; i--)
        {
            var mob = activeNightMobs[i];
            if (mob == null) continue;
            Vector3 d = mob.transform.position - playerTr.position;
            d.y = 0f;
            if (d.sqrMagnitude > DespawnDist * DespawnDist)
            {
                Destroy(mob.gameObject);
                activeNightMobs.RemoveAt(i);
            }
        }

        bool isNight = IsDesertNightTime();

        // Saat pagi/siang tiba, Zombie Gurun liar di permukaan pasir larut kembali ke dalam pasir secara bertahap
        if (!isNight)
        {
            if (activeNightMobs.Count > 0)
            {
                dawnDespawnTimer -= dt;
                if (dawnDespawnTimer <= 0f)
                {
                    dawnDespawnTimer = 0.75f;
                    int lastIdx = activeNightMobs.Count - 1;
                    var mob = activeNightMobs[lastIdx];
                    activeNightMobs.RemoveAt(lastIdx);
                    if (mob != null && !mob.IsMobDead)
                    {
                        EldaraGameplayFx.SpawnBurst(mob.transform.position + Vector3.up * 1.0f,
                            new Color(0.95f, 0.78f, 0.42f), new Color(0.60f, 0.44f, 0.22f), 16, 3.0f, 0.09f, 0.55f);
                        Destroy(mob.gameObject);
                    }
                }
            }
            return;
        }

        // Mode Damai: tidak memunculkan mob jahat baru
        if (EldaraWorldStore.IsPeacefulMode) return;

        // Jangan spawn mob permukaan jika pemain sedang berada jauh di dalam ruang bawah tanah
        if (playerTr.position.y < -2.0f) return;

        // Cek apakah pemain berada di bioma Padang Pasir
        var biome = Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(playerTr.position.x, playerTr.position.z);
        if (biome != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert) return;

        if (activeNightMobs.Count >= MaxNightHusks) return;

        spawnTimer -= dt;
        if (spawnTimer > 0f) return;
        spawnTimer = SpawnInterval;

        int batch = Mathf.Min(Random.Range(1, 3), MaxNightHusks - activeNightMobs.Count);
        int spawnedCount = 0;

        for (int b = 0; b < batch; b++)
        {
            if (TryFindDesertSpawnPoint(out Vector3 spawnPos))
            {
                DesertHuskRole role = PickNightRole();
                string mobName = role == DesertHuskRole.Pharaoh
                    ? "Firaun Zombie Gurun"
                    : (role == DesertHuskRole.Guardian ? "Pengawal Zombie Gurun" : "Zombie Gurun");

                Vector3 toPlayer = playerTr.position - spawnPos;
                toPlayer.y = 0f;
                float yaw = toPlayer.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(toPlayer).eulerAngles.y
                    : Random.Range(0f, 360f);

                var husk = DesertHuskAI.SpawnSingle(role, spawnPos, yaw, null, mobName);
                if (husk != null)
                {
                    husk.detectRadius = 26f;
                    husk.maxChaseDistanceFromPlayer = 36f;
                    husk.leashRadius = 40f;
                    activeNightMobs.Add(husk);
                    spawnedCount++;

                    EldaraGameplayFx.SpawnBurst(spawnPos + Vector3.up * 0.6f,
                        new Color(0.92f, 0.76f, 0.44f), new Color(0.55f, 0.40f, 0.20f), 14, 2.8f, 0.09f, 0.55f);
                }
            }
        }

        if (spawnedCount > 0)
        {
            int curDay = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 0;
            if (curDay != lastNotifiedDay)
            {
                lastNotifiedDay = curDay;
                InventoryUI.ShowToast(
                    "<color=#FFD166>🌙 Malam tiba di Gurun Pasir...</color> Zombie Gurun mulai bangkit dari balik bukit pasir!");
            }
        }
    }

    private bool TryFindDesertSpawnPoint(out Vector3 result)
    {
        result = Vector3.zero;
        for (int attempt = 0; attempt < 14; attempt++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(MinSpawnDist, MaxSpawnDist);
            float wx = playerTr.position.x + Mathf.Cos(ang) * dist;
            float wz = playerTr.position.z + Mathf.Sin(ang) * dist;

            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert)
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 5f))
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 5f))
                continue;

            // Hindari spawn tepat di dalam bangunan Desert Temple
            if (templeTr != null)
            {
                Vector2 toTemple = new Vector2(wx - templeTr.position.x, wz - templeTr.position.z);
                if (toTemple.sqrMagnitude < 32f * 32f)
                    continue;
            }

            float wy = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(wx, wz);
            if (wy < 1.5f) continue;

            // Pastikan tidak terlalu dekat dengan Zombie Gurun lain
            bool tooClose = false;
            for (int i = 0; i < activeNightMobs.Count; i++)
            {
                var m = activeNightMobs[i];
                if (m == null) continue;
                Vector2 dm = new Vector2(wx - m.transform.position.x, wz - m.transform.position.z);
                if (dm.sqrMagnitude < 7f * 7f)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            result = new Vector3(wx, wy + 0.08f, wz);
            return true;
        }
        return false;
    }

    private static DesertHuskRole PickNightRole()
    {
        float r = Random.value;
        if (r < 0.08f) return DesertHuskRole.Pharaoh;
        if (r < 0.40f) return DesertHuskRole.Guardian;
        return DesertHuskRole.Stalker;
    }

    private static bool IsDesertNightTime()
    {
        var cycle = DayNightCycle.Instance;
        if (cycle == null) return false;
        return cycle.Phase == TimePhase.Night || cycle.Hour >= 19.0f || cycle.Hour < 5.5f;
    }

    private void PruneNullOrDeadMobs()
    {
        for (int i = activeNightMobs.Count - 1; i >= 0; i--)
        {
            if (activeNightMobs[i] == null || activeNightMobs[i].IsMobDead)
                activeNightMobs.RemoveAt(i);
        }
    }
}
