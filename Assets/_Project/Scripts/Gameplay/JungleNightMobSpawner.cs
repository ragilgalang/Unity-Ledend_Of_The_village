using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem spawn otomatis Mob Jahat Rimba (Prajurit Suku Rimba HD — JungleAmbushMobAI) di Bioma Jungle saat malam hari:
/// - Aktif saat malam (TimePhase.Night) ketika pemain berada di Bioma Jungle (SampleScene).
/// - Mengikuti aturan Mode Damai (tidak muncul) &amp; Mode Kreatif (tetap terlihat tapi tidak menyerang).
/// - Maksimal 8 mob liar sekaligus agar performa tetap lancar 60+ FPS.
/// - Saat pagi tiba, mob malam liar otomatis menghilang kembali ke dalam rimba
///   (tidak memengaruhi penjaga ambush Altar Relic Rimba).
/// </summary>
public class JungleNightMobSpawner : MonoBehaviour
{
    public const int MaxNightMobs = 8;
    private const float SpawnInterval = 3.5f;
    private const float MinSpawnDist = 18f;
    private const float MaxSpawnDist = 44f;
    private const float DespawnDist = 78f;

    private static JungleNightMobSpawner instance;

    private readonly List<JungleAmbushMobAI> activeNightMobs = new List<JungleAmbushMobAI>(MaxNightMobs + 2);
    private Transform playerTr;
    private float spawnTimer = 2.0f;
    private int lastNotifiedDay = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInActiveScene();
    }

    private static void EnsureInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (instance != null) return;

        var existing = FindFirstObjectByType<JungleNightMobSpawner>();
        if (existing != null) { instance = existing; return; }

        var go = new GameObject("JungleNightMobSpawner");
        instance = go.AddComponent<JungleNightMobSpawner>();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        PruneNullOrDead();

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }
        if (playerTr == null) return;

        // Bersihkan mob yang terlalu jauh dari pemain
        for (int i = activeNightMobs.Count - 1; i >= 0; i--)
        {
            var mob = activeNightMobs[i];
            if (mob != null && Vector3.Distance(mob.transform.position, playerTr.position) > DespawnDist)
            {
                Destroy(mob.gameObject);
                activeNightMobs.RemoveAt(i);
            }
        }

        bool isPeaceful = EldaraWorldStore.IsPeacefulMode;
        bool allowSpawning = EldaraWorldStore.ActiveWorld == null || EldaraWorldStore.ActiveWorld.mobSpawning;
        bool isNight = IsJungleNightTime();

        if (isPeaceful || !allowSpawning || !isNight)
        {
            // Saat fajar/siang atau mode damai, hilangkan mob malam liar secara bertahap
            if (activeNightMobs.Count > 0)
            {
                var mob = activeNightMobs[activeNightMobs.Count - 1];
                activeNightMobs.RemoveAt(activeNightMobs.Count - 1);
                if (mob != null)
                {
                    EldaraGameplayFx.SpawnBurst(mob.transform.position + Vector3.up * 1.0f,
                        new Color(0.24f, 0.85f, 0.36f), new Color(0.12f, 0.32f, 0.14f), 10, 2.4f, 0.08f, 0.45f);
                    Destroy(mob.gameObject);
                }
            }
            return;
        }

        // Hanya spawn jika pemain berada di Bioma Jungle
        var biome = Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(playerTr.position.x, playerTr.position.z);
        if (biome != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle) return;

        int curDay = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 1;
        if (curDay != lastNotifiedDay)
        {
            lastNotifiedDay = curDay;
            InventoryUI.ShowToast("<color=#72F296>Malam tiba di Hutan Rimba...</color> Penjaga Rimba mulai berkeliaran di kegelapan!");
        }

        if (activeNightMobs.Count >= MaxNightMobs) return;

        spawnTimer -= dt;
        if (spawnTimer > 0f) return;
        spawnTimer = SpawnInterval;

        TrySpawnNightJungleMob();
    }

    private static bool IsJungleNightTime()
    {
        if (DayNightCycle.Instance == null) return false;
        return DayNightCycle.Instance.Phase == TimePhase.Night;
    }

    private void TrySpawnNightJungleMob()
    {
        for (int tries = 0; tries < 14; tries++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(MinSpawnDist, MaxSpawnDist);
            float wx = playerTr.position.x + Mathf.Cos(ang) * dist;
            float wz = playerTr.position.z + Mathf.Sin(ang) * dist;

            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle)
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 8f))
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 12f))
                continue;
            // Jangan spawn tepat di tengah Desa Rimba (348, 290)
            if (Vector2.Distance(new Vector2(wx, wz), new Vector2(348f, 290f)) < 22f)
                continue;

            float wy;
            if (Physics.Raycast(new Vector3(wx, 120f, wz), Vector3.down, out RaycastHit hit, 220f))
                wy = hit.point.y;
            else
            {
                Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(wx, wz, out wy, out _);
            }
            if (wy < 0.8f) continue;

            bool isChief = Random.value < 0.22f;
            var mob = JungleAmbushMobAI.Spawn(isChief, activeNightMobs.Count, new Vector3(wx, wy, wz), transform);
            if (mob != null)
            {
                activeNightMobs.Add(mob);
                EldaraGameplayFx.SpawnBurst(new Vector3(wx, wy + 1.0f, wz),
                    new Color(0.28f, 0.96f, 0.42f), new Color(0.14f, 0.42f, 0.16f), 12, 2.8f, 0.08f, 0.5f);
                return;
            }
        }
    }

    private void PruneNullOrDead()
    {
        for (int i = activeNightMobs.Count - 1; i >= 0; i--)
        {
            if (activeNightMobs[i] == null || activeNightMobs[i].IsMobDead)
                activeNightMobs.RemoveAt(i);
        }
    }
}
