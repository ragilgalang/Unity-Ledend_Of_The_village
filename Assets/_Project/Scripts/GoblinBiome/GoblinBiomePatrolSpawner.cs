using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spawner otomatis pasukan patroli Goblin tambahan di sekeliling Bioma Goblin (SampleScene):
/// - Memunculkan 10 regu patroli (32 prajurit: Pengintai, Prajurit, &amp; Dukun Goblin) yang tersebar
///   mengelilingi seluruh wilayah Bioma Goblin (pinggiran rawa, bukit batu, dan jalur menuju Benteng Goblin).
/// - Menggunakan GoblinWildAI (otomatis patuh pada Mode Damai &amp; mengabaikan pemain di Mode Kreatif).
/// - Regu yang sudah dikalahkan akan respawn bertahap saat pemain berada cukup jauh (&gt;35m) agar
///   Bioma Goblin selalu terasa hidup &amp; dijaga ketat tanpa menyebabkan lag.
/// </summary>
public class GoblinBiomePatrolSpawner : MonoBehaviour
{
    public const string RootName = "--- GOBLIN BIOME PATROL SQUADS ---";
    private static GoblinBiomePatrolSpawner instance;

    private struct PatrolSlot
    {
        public Vector3 homePos;
        public GoblinRole role;
        public int variant;
        public GoblinWildAI liveMob;
        public float respawnAt;
    }

    private readonly List<PatrolSlot> slots = new List<PatrolSlot>(40);
    private float nextCheckTime;
    private Transform playerTr;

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
        if (GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        instance = go.AddComponent<GoblinBiomePatrolSpawner>();
        instance.InitializePatrolSquads();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void InitializePatrolSquads()
    {
        // 10 titik regu patroli mengelilingi seluruh Bioma Goblin (Benteng utama di sekitar -360, -605)
        Vector2[] squadAnchors =
        {
            new Vector2(-240f, -535f), // Jalur masuk Timur Laut Bioma Goblin
            new Vector2(-465f, -525f), // Perbatasan Utara-Barat Bioma Goblin
            new Vector2(-565f, -595f), // Rawa Barat Bioma Goblin
            new Vector2(-535f, -705f), // Rawa Barat Daya Jauh
            new Vector2(-385f, -735f), // Belakang Selatan Benteng Goblin
            new Vector2(-215f, -695f), // Rawa Tenggara Bioma Goblin
            new Vector2(-120f, -610f), // Perbatasan Timur Bioma Goblin
            new Vector2(-315f, -515f), // Jalur Utama Utara Menuju Benteng
            new Vector2(-435f, -665f), // Lingkar Dalam Barat Daya Benteng
            new Vector2(-270f, -635f)  // Lingkar Dalam Timur Benteng
        };

        var rng = new System.Random(260811);
        int slotIdx = 0;

        for (int s = 0; s < squadAnchors.Length; s++)
        {
            Vector2 anchor = squadAnchors[s];
            // Setiap regu berisi 3–4 prajurit: 1 Pengintai, 1-2 Prajurit, 1 Dukun (di regu genap)
            int squadSize = (s % 5 == 0) ? 4 : 3;
            for (int m = 0; m < squadSize; m++)
            {
                float ang = (m / (float)squadSize) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float rad = 3.5f + (float)rng.NextDouble() * 5.5f;
                float wx = anchor.x + Mathf.Cos(ang) * rad;
                float wz = anchor.y + Mathf.Sin(ang) * rad;

                if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 12f)) continue;
                Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(wx, wz, out float wy, out _);
                if (wy < 0.8f) continue;

                // Setiap regu kini selalu punya Pemanah Goblin (range attack busur) + Prajurit + Pengintai/Dukun!
                GoblinRole role = m == 0
                    ? GoblinRole.Archer
                    : (m == 1 ? GoblinRole.Warrior
                        : (m == squadSize - 1 && s % 2 == 0 ? GoblinRole.Shaman : GoblinRole.Scout));

                var slot = new PatrolSlot
                {
                    homePos = new Vector3(wx, wy + 0.05f, wz),
                    role = role,
                    variant = slotIdx % 5,
                    liveMob = null,
                    respawnAt = 0f
                };

                if (!EldaraWorldStore.IsPeacefulMode)
                    slot.liveMob = SpawnPatrolTroop(slot, slotIdx);

                slots.Add(slot);
                slotIdx++;
            }
        }

        Debug.Log($"<color=#82F296>[GoblinBiomePatrol] {slots.Count} pasukan patroli Goblin tambahan aktif mengelilingi seluruh Bioma Goblin!</color>");
    }

    private GoblinWildAI SpawnPatrolTroop(PatrolSlot slot, int idx)
    {
        float yaw = (idx * 73f) % 360f;
        string customName = $"GoblinBiome_Patrol_{slot.role}_{idx:D2}";
        var mob = GoblinWildAI.SpawnSingle(slot.role, slot.variant, slot.homePos, yaw, transform, customName);
        if (mob != null)
        {
            mob.detectRadius = 22f;
            mob.maxChaseDistanceFromPlayer = 32f;
            mob.leashRadius = 38f;
        }
        return mob;
    }

    private void Update()
    {
        if (Time.time < nextCheckTime) return;
        nextCheckTime = Time.time + 3.5f;

        if (EldaraWorldStore.IsPeacefulMode) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }

        float now = Time.time;
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot.liveMob != null && !slot.liveMob.IsMobDead) continue;

            if (slot.respawnAt <= 0f)
            {
                slot.respawnAt = now + 95f;
                slots[i] = slot;
                continue;
            }

            if (now >= slot.respawnAt)
            {
                // Respawn hanya ketika pemain tidak berada terlalu dekat agar tidak muncul mendadak di depan mata
                if (playerTr != null && Vector3.Distance(playerTr.position, slot.homePos) < 34f)
                    continue;

                slot.liveMob = SpawnPatrolTroop(slot, i);
                slot.respawnAt = 0f;
                slots[i] = slot;
            }
        }
    }
}
