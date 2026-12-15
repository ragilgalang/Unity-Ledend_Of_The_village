using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Eldara;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Sistem Relic Samudra &amp; Mob Jahat Khusus Lautan HD ("Penjaga Samudra / Abyssal Guardian"):
/// 1. Memasang Altar Relic Samudra interaktif ("relic_ocean") di puncak Reruntuhan Samudra Prismarin (Ocean_PrismarineRuins_HD).
/// 2. Memunculkan 4 Penjaga Relic Laut (1 Tetua Penjaga Samudra Mini-Boss + 3 Penjaga Samudra) saat pemain mendekati Reruntuhan (&lt;= 34m).
/// 3. Memunculkan hingga 8 Penjaga Samudra berkeliaran bebas di seluruh perairan Bioma Ocean (tidak hanya di reruntuhan!).
/// 4. Seluruh mob berenang bebas 3D di bawah air menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), HostileMobBase, &amp; IDamageable.
/// </summary>
public class OceanRelicAndGuardianSystem : MonoBehaviour
{
    public const string RootName = "--- OCEAN RELIC & GUARDIAN SYSTEM ---";
    private static OceanRelicAndGuardianSystem instance;

    private Transform ruinsTransform;
    private bool relicAttached;
    private bool shrineGuardiansSpawned;
    private PlayerController cachedPlayer;

    private readonly List<OceanAbyssalGuardianAI> roamingMobs = new List<OceanAbyssalGuardianAI>(10);
    private float roamTimer = 2.0f;
    private int roamCounter;
    private const int MaxRoamingMobs = 8;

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
        if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        instance = go.AddComponent<OceanRelicAndGuardianSystem>();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (!relicAttached)
        {
            var ruinsGo = GameObject.Find("Ocean_PrismarineRuins_HD");
            if (ruinsGo != null)
            {
                ruinsTransform = ruinsGo.transform;
                AttachRelicToRuins(ruinsTransform);
                relicAttached = true;
            }
        }

        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();
        if (cachedPlayer == null) return;

        // 1. Trigger 4 Penjaga Relic Samudra saat pemain mendekati Reruntuhan Prismarin (<= 34m)
        if (!shrineGuardiansSpawned && ruinsTransform != null)
        {
            if ((cachedPlayer.transform.position - ruinsTransform.position).sqrMagnitude <= 34f * 34f)
            {
                shrineGuardiansSpawned = true;
                SpawnRuinsGuardians();
            }
        }

        // 2. Spawner mob jahat laut berkeliaran di seluruh Bioma Ocean
        roamTimer -= Time.deltaTime;
        if (roamTimer <= 0f)
        {
            roamTimer = 4.2f;
            MaintainRoamingOceanMobs(cachedPlayer.transform.position);
        }
    }

    private void AttachRelicToRuins(Transform ruins)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        var aquaGlow = MakeMat(lit, "M_OceanRelic_Aqua", new Color(0.18f, 0.92f, 1.00f), 0.92f, 0.18f, new Color(0.14f, 0.88f, 1.00f) * 3.4f);
        var goldMat  = MakeMat(lit, "M_OceanRelic_Gold", new Color(0.96f, 0.78f, 0.24f), 0.78f, 0.78f);

        var relicGo = new GameObject("OceanRelic_Pickup");
        relicGo.transform.SetParent(ruins, false);
        relicGo.transform.localPosition = new Vector3(0f, 9.6f, 0f);
        var pickup = relicGo.AddComponent<OceanRelicPickup>();
        pickup.BuildVisuals(aquaGlow, goldMat);

        Debug.Log("<color=#3AE8FF>[OceanRelic] Altar Relic Samudra (relic_ocean) terpasang di puncak Reruntuhan Samudra Prismarin!</color>");
    }

    private void SpawnRuinsGuardians()
    {
        Vector3 center = ruinsTransform.position;
        float seaLevel = SmoothMinecraftWorldGenerator.OceanSeaLevel;
        // 2 Elder Guardian Putih HD (1 menjaga tepat di atas puncak Altar Relic + 1 di gerbang depan) + 3 Penjaga Samudra!
        Vector3[] offsets =
        {
            new Vector3(  0f, 13.5f,   0f), // Elder Guardian Putih #1 (Puncak Altar Relic)
            new Vector3(  0f,  9.5f, -13f), // Elder Guardian Putih #2 (Gerbang Depan Kuil)
            new Vector3(-13f,  7.5f,   2f), // Penjaga Samudra #1
            new Vector3( 13f,  7.5f,   2f), // Penjaga Samudra #2
            new Vector3(  0f,  8.0f,  13f), // Penjaga Samudra #3
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            bool elder = (i < 2);
            Vector3 p = center + offsets[i];
            p.y = Mathf.Min(p.y, seaLevel - (elder ? 2.8f : 2.0f));
            OceanAbyssalGuardianAI.Spawn(isElder: elder, idx: i, worldPos: p, homeAnchor: center + Vector3.up * 8.5f, parent: transform);
            EldaraGameplayFx.SpawnBurst(p,
                elder ? new Color(0.92f, 0.94f, 1.00f) : new Color(0.16f, 0.92f, 1.00f),
                elder ? new Color(0.36f, 0.30f, 0.72f) : new Color(1.00f, 0.56f, 0.22f),
                elder ? 28 : 18, 4.5f, 0.13f, 0.8f);
        }

        InventoryUI.ShowToast("<color=#DCE8FF>🔱 2 ELDER GUARDIAN PUTIH & PENJAGA SAMUDRA MUNCUL MELINDUNGI RELIC!</color>");
    }

    private void MaintainRoamingOceanMobs(Vector3 playerPos)
    {
        for (int i = roamingMobs.Count - 1; i >= 0; i--)
        {
            var m = roamingMobs[i];
            if (m == null || m.IsMobDead)
            {
                roamingMobs.RemoveAt(i);
                continue;
            }
            if ((m.transform.position - playerPos).sqrMagnitude > 115f * 115f)
            {
                Destroy(m.gameObject);
                roamingMobs.RemoveAt(i);
            }
        }

        if (SmoothMinecraftWorldGenerator.ClassifyBiome(playerPos.x, playerPos.z) != SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
            return;

        if (roamingMobs.Count >= MaxRoamingMobs) return;

        float seaLevel = SmoothMinecraftWorldGenerator.OceanSeaLevel;
        int toSpawn = Mathf.Min(2, MaxRoamingMobs - roamingMobs.Count);
        for (int s = 0; s < toSpawn; s++)
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(22f, 52f);
                float sx = playerPos.x + Mathf.Cos(ang) * dist;
                float sz = playerPos.z + Mathf.Sin(ang) * dist;

                if (!SmoothMinecraftWorldGenerator.IsInsideOceanWater(sx, sz, 4f)) continue;
                SmoothMinecraftWorldGenerator.SampleMeshSurface(sx, sz, out float seabedY, out _);
                if (seaLevel - seabedY < 4.0f) continue;

                float sy = Random.Range(seabedY + 2.0f, seaLevel - 1.8f);
                Vector3 spawnPos = new Vector3(sx, sy, sz);
                bool elder = (roamCounter % 6 == 5);
                roamCounter++;

                var mob = OceanAbyssalGuardianAI.Spawn(isElder: elder, idx: 100 + roamCounter, worldPos: spawnPos, homeAnchor: spawnPos, parent: transform);
                roamingMobs.Add(mob);
                break;
            }
        }
    }

    private static Material MakeMat(Shader sh, string n, Color c, float sm, float mt, Color? em = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
        if (tex != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

/// <summary>Altar Relic Samudra Interaktif di puncak Reruntuhan Prismarin ([E] Ambil Relic Samudra).</summary>
public class OceanRelicPickup : Interactable
{
    private Transform crystalPivot, ringA, ringB;
    private Light glowLight;
    private bool collected;
    private float phase;

    private static string GetKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id : "default";
        return $"Eldara_RelicOcean_{wid}_Collected";
    }

    public void BuildVisuals(Material aquaGlow, Material goldMat)
    {
        var box = gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(3.2f, 3.6f, 3.2f);

        crystalPivot = new GameObject("OceanRelic_Core").transform;
        crystalPivot.SetParent(transform, false);

        // Kristal Trisula / Inti Samudra bercahaya
        var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
        core.transform.SetParent(crystalPivot, false);
        core.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        core.transform.localScale = new Vector3(0.68f, 1.05f, 0.68f);
        Destroy(core.GetComponent<Collider>());
        core.GetComponent<Renderer>().sharedMaterial = aquaGlow;

        ringA = BuildRing("OceanRing_A", 1.05f, goldMat);
        ringB = BuildRing("OceanRing_B", 1.35f, aquaGlow);

        var lGo = new GameObject("OceanRelic_Light");
        lGo.transform.SetParent(transform, false);
        glowLight = lGo.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(0.18f, 0.92f, 1.00f);
        glowLight.intensity = 5.0f;
        glowLight.range = 20f;
        glowLight.shadows = LightShadows.None;

        collected = PlayerPrefs.GetInt(GetKey(), 0) == 1;
        ApplyState();
    }

    private Transform BuildRing(string name, float radius, Material mat)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(transform, false);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.transform.SetParent(pivot, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = new Vector3(0.08f, 0.08f, radius * 0.62f);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = mat;
        }
        return pivot;
    }

    private void Update()
    {
        if (collected) return;
        float dt = Time.deltaTime;
        phase += dt;
        if (crystalPivot != null)
        {
            crystalPivot.localPosition = Vector3.up * (Mathf.Sin(phase * 2.2f) * 0.22f);
            crystalPivot.Rotate(0f, 48f * dt, 0f, Space.Self);
        }
        if (ringA != null) ringA.Rotate(20f * dt, -44f * dt, 12f * dt, Space.Self);
        if (ringB != null) ringB.Rotate(-16f * dt, 36f * dt, -22f * dt, Space.Self);
    }

    private void ApplyState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(!collected);
        if (ringA != null) ringA.gameObject.SetActive(!collected);
        if (ringB != null) ringB.gameObject.SetActive(!collected);
        if (glowLight != null) glowLight.enabled = !collected;
        prompt = collected ? "Altar Relic Samudra (Sudah Diambil)" : "Tekan E untuk mengambil Relic Samudra";
    }

    public override void Interact(PlayerController player)
    {
        if (collected) return;

        // Kunci Relic Samudra sebelum Boss Kraken Penguasa Samudra dikalahkan!
        if (OceanKrakenBossAI.ActiveBoss != null && !OceanKrakenBossAI.ActiveBoss.IsMobDead)
        {
            EldaraGameplayFx.SpawnBurst(transform.position,
                new Color(1.00f, 0.24f, 0.32f), new Color(0.22f, 0.88f, 1.00f), 18, 4.0f, 0.12f, 0.6f);
            InventoryUI.ShowToast("<color=#FF5C6C>☠ SEGEL SAMUDRA TERKUNCI!</color> Kalahkan Boss Kraken Penguasa Samudra terlebih dahulu untuk mengambil Relic ini!");
            return;
        }

        collected = true;
        PlayerPrefs.SetInt(GetKey(), 1);
        PlayerPrefs.Save();
        ApplyState();

        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(0.18f, 0.92f, 1.00f), new Color(1.00f, 0.84f, 0.24f), 48, 5.8f, 0.15f, 1.05f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("relic_ocean", 1, showToast: false);
            Inventory.Instance.Add("gold_ingot", 5, showToast: false);
            Inventory.Instance.Add("iron_ingot", 4, showToast: false);
        }
        HotbarHUD.AddExperience(300f);
        InventoryUI.ShowToast("<color=#3AE8FF>❖ RELIC SAMUDRA BERHASIL DIAMBIL!</color> (+1 Relic Samudra, +5 Emas, +4 Besi, +300 XP)");
    }
}

/// <summary>
/// Mob Jahat Khusus Lautan HD: Penjaga Samudra (Abyssal Guardian) &amp; Tetua Penjaga Samudra (Elder Guardian Mini-Boss).
/// - Berenang bebas 3D di bawah permukaan laut dengan ekor bersegmen mengibas lembut, 12 duri prismarin berujung emas,
///   zirah sisik teal-obsidian, &amp; mata Cyclops laser menyala.
/// - Menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), HostileMobBase, &amp; IDamageable.
/// </summary>
public class OceanAbyssalGuardianAI : HostileMobBase, IDamageable
{
    public bool isElder;
    public float maxHealth = 92f;
    public float swimSpeed = 4.8f;
    public float attackRange = 3.6f;
    public float attackDamage = 12f;
    public float attackCooldown = 1.45f;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "PatrolOcean";

    private enum AIState { Patrol, Chase, Attack, Returning, Dead }
    private AIState state = AIState.Patrol;
    public override bool IsMobDead => state == AIState.Dead;

    private BTNode rootBT;
    private Vector3 homePos;
    private Vector3 patrolTarget;
    private float patrolWait;
    private Transform playerTr;
    private Health playerHealth;
    private SphereCollider bodyCol;
    private Transform modelRoot, tailSeg1, tailSeg2, tailFin, hpBarRoot, hpBarFill;

    private float currentHealth, attackTimer, boltCooldown, deathTimer, swimCycle;
    private float frameDt, frameDist, frameHomeDist;
    private bool frameCanTarget;

    private static Material matTealScale, matElderPearl, matDarkPlate, matElderIndigo, matOrangeSpike, matElderSpike, matEyeSclera, matEyeLaser, matBoltGlow, matElderBoltGlow;
    private static Mesh meshOrganicBody, meshTaperedSpike, meshCurvedFin, meshTailSeg, meshTailFin, meshBrowCrest;

    public static OceanAbyssalGuardianAI Spawn(bool isElder, int idx, Vector3 worldPos, Vector3 homeAnchor, Transform parent)
    {
        var go = new GameObject(isElder ? $"Ocean_ElderGuardian_WhiteHD_{idx}" : $"Ocean_AbyssalGuardian_HD_{idx}");
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        var ai = go.AddComponent<OceanAbyssalGuardianAI>();
        ai.isElder = isElder;
        ai.homePos = homeAnchor;
        ai.maxHealth = isElder ? 260f : 92f;
        ai.swimSpeed = isElder ? 4.3f : 5.0f;
        ai.attackDamage = isElder ? 19f : 12f;
        ai.attackRange = isElder ? 4.8f : 3.5f;
        ai.Init();
        return ai;
    }

    private void Init()
    {
        currentHealth = maxHealth;
        if (homePos == Vector3.zero) homePos = transform.position;
        patrolTarget = transform.position;
        stuckAnchor = transform.position;
        steerSideSign = Random.value < 0.5f ? 1 : -1;
        boltCooldown = Random.Range(2.0f, 3.8f);

        float s = isElder ? 1.92f : 1.08f;
        bodyCol = gameObject.AddComponent<SphereCollider>();
        bodyCol.radius = 0.86f * s;

        BuildGuardianModel(s);
        BuildHpBar(s);
        BuildBehaviourTree();
    }

    private void BuildBehaviourTree()
    {
        rootBT = new BTSelector(
            // 1. Serangan Duri Jarak Dekat
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= attackRange),
                new BTAction(() =>
                {
                    currentActiveBranch = "MeleeSpikeRam";
                    state = AIState.Attack;
                    Face3D(playerTr.position + Vector3.up * 0.9f, frameDt, 9f);
                    if (attackTimer <= 0f)
                    {
                        PerformSpikeRam();
                        attackTimer = attackCooldown;
                    }
                    return NodeState.SUCCESS;
                })),

            // 2. Tembakan Sinar / Bola Energi Prismarin Bawah Air (Jarak 5m - 22m)
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist >= 5.0f && frameDist <= 22.0f && boltCooldown <= 0f),
                new BTAction(() =>
                {
                    currentActiveBranch = "RangedPrismarineBolt";
                    state = AIState.Attack;
                    Face3D(playerTr.position + Vector3.up * 0.9f, frameDt, 10f);
                    FirePrismarineBolt();
                    boltCooldown = isElder ? 3.2f : 4.4f;
                    return NodeState.SUCCESS;
                })),

            // 3. Berenang Mengejar Pemain di Dalam Laut
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= 32f && frameHomeDist <= 46f),
                new BTAction(() =>
                {
                    currentActiveBranch = "ChaseSwimmer";
                    state = AIState.Chase;
                    SwimToward(playerTr.position + Vector3.up * 0.9f, swimSpeed, frameDt);
                    return NodeState.RUNNING;
                })),

            // 4. Kembali ke Wilayah Patroli / Reruntuhan
            new BTSequence(
                new BTCondition(() => frameHomeDist > 22f),
                new BTAction(() =>
                {
                    currentActiveBranch = "ReturnToTerritory";
                    state = AIState.Returning;
                    SwimToward(homePos, swimSpeed * 0.82f, frameDt);
                    return NodeState.RUNNING;
                })),

            // 5. Patroli Berenang 3D di Bawah Laut
            new BTAction(() =>
            {
                currentActiveBranch = "PatrolOcean";
                state = AIState.Patrol;
                UpdatePatrol(frameDt);
                return NodeState.RUNNING;
            })
        );
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (state == AIState.Dead)
        {
            deathTimer += dt;
            transform.position += Vector3.up * (0.8f * dt);
            if (modelRoot != null)
                modelRoot.localRotation = Quaternion.Slerp(modelRoot.localRotation, Quaternion.Euler(0f, 0f, 180f), dt * 4f);
            if (deathTimer >= 2.2f) Destroy(gameObject);
            return;
        }

        if (playerTr == null || playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTr = pc.transform;
                playerHealth = pc.GetComponent<Health>();
            }
        }

        if (attackTimer > 0f) attackTimer -= dt;
        if (boltCooldown > 0f) boltCooldown -= dt;

        frameDt = dt;
        // Hanya menargetkan pemain yang berada di dalam/dekat perairan Samudra
        bool playerInOcean = playerTr != null && SmoothMinecraftWorldGenerator.IsInsideOceanWater(playerTr.position.x, playerTr.position.z, 12f);
        frameCanTarget = playerInOcean && playerHealth != null && playerHealth.Current > 0f
                         && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        frameDist = playerTr != null ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        frameHomeDist = Vector3.Distance(transform.position, homePos);

        rootBT?.Evaluate();
        ClampInsideOceanWater();
        UpdateSwimAnim(dt);
        UpdateHpBar();
    }

    private float patrolStuckTimer;
    private Vector3 lastPatrolCheckPos;

    private void UpdatePatrol(float dt)
    {
        patrolStuckTimer += dt;
        bool stuck = false;
        if (patrolStuckTimer >= 1.5f)
        {
            patrolStuckTimer = 0f;
            if ((transform.position - lastPatrolCheckPos).sqrMagnitude < 0.8f * 0.8f)
                stuck = true;
            lastPatrolCheckPos = transform.position;
        }

        if (stuck || Vector3.Distance(transform.position, patrolTarget) < 2.6f)
        {
            patrolWait -= dt;
            if (stuck || patrolWait <= 0f)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                // Patroli di perairan terbuka mengelilingi bangunan Relic (radius 16-28m agar tidak terjebak di atap/pilar!)
                float rad = Random.Range(16f, 28f);
                float seaLevel = SmoothMinecraftWorldGenerator.OceanSeaLevel;
                float tx = homePos.x + Mathf.Cos(ang) * rad;
                float tz = homePos.z + Mathf.Sin(ang) * rad;
                SmoothMinecraftWorldGenerator.SampleMeshSurface(tx, tz, out float sb, out _);
                float minTy = Mathf.Max(sb + 2.6f, seaLevel - 22f);
                float maxTy = Mathf.Max(minTy + 1.0f, seaLevel - 2.6f);
                float ty = Random.Range(minTy, maxTy);
                patrolTarget = new Vector3(tx, ty, tz);
                patrolWait = Random.Range(0.9f, 2.2f);
            }
        }
        else
        {
            SwimToward(patrolTarget, swimSpeed * 0.58f, dt);
        }
    }

    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();

    private void SwimToward(Vector3 target, float spd, float dt)
    {
        Vector3 toTarget = target - transform.position;
        if (toTarget.sqrMagnitude < 0.04f) return;

        float radius = isElder ? 1.55f : 1.05f;
        float seaLevel = SmoothMinecraftWorldGenerator.OceanSeaLevel;
        SmoothMinecraftWorldGenerator.SampleMeshSurface(transform.position.x, transform.position.z, out float seabedY, out _);
        float minY = seabedY + (isElder ? 2.0f : 1.4f);
        float maxY = seaLevel - (isElder ? 2.2f : 1.5f);

        Vector3 actualDir = EldaraSmartMobSteering.StepAquatic3D(
            transform, smartSteer, toTarget.normalized, spd, dt,
            radius, minY, Mathf.Max(minY + 0.5f, maxY), -250f, playerTr);

        if (actualDir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(actualDir, Vector3.up), Mathf.Clamp01(dt * 6.5f));
    }

    // Legacy buffer fields kept minimal for compatibility
    private Vector3 detourDir3D;
    private float detourTimer;
    private float stuckTimer;
    private Vector3 stuckAnchor;
    private int steerSideSign = 1;
    private static readonly RaycastHit[] swimHits = new RaycastHit[16];
    private static readonly Collider[] swimCols = new Collider[16];

    private void LegacySwimUnused(Vector3 target, float spd, float dt)
    {
        Vector3 toTarget = target - transform.position;
        if (toTarget.sqrMagnitude < 0.04f) return;
        Vector3 desiredDir = toTarget.normalized;

        float step = spd * dt;
        float radius = isElder ? 1.50f : 0.96f;
        float lookAhead = isElder ? 5.2f : 4.0f;

        // Deteksi stuck: jika gagal berpindah >= 0.45m dalam 0.65 detik, naik & memutar lebar melewati tebing/dinding!
        stuckTimer += dt;
        if (stuckTimer >= 0.65f)
        {
            if ((transform.position - stuckAnchor).sqrMagnitude < 0.45f * 0.45f)
            {
                steerSideSign = -steerSideSign;
                Vector3 esc = FindClearest3DSwimDir(desiredDir, radius, lookAhead + 1.5f, forceClimb: true);
                if (esc.sqrMagnitude > 0.01f)
                {
                    detourDir3D = esc;
                    detourTimer = 1.35f;
                }
                if (state == AIState.Patrol)
                    patrolWait = 0f;
            }
            stuckTimer = 0f;
            stuckAnchor = transform.position;
        }

        Vector3 swimDir = desiredDir;
        if (detourTimer > 0f && detourDir3D.sqrMagnitude > 0.01f)
        {
            if (!TryFindUnderwaterObstacle(desiredDir, radius * 1.05f, lookAhead + 0.8f, out _))
            {
                detourTimer = 0f;
                swimDir = desiredDir;
            }
            else if (!TryFindUnderwaterObstacle(detourDir3D, radius, step + 1.15f, out _))
            {
                swimDir = detourDir3D;
            }
            else
            {
                Vector3 alt = FindClearest3DSwimDir(desiredDir, radius, lookAhead + 0.8f, forceClimb: false);
                if (alt.sqrMagnitude > 0.01f)
                {
                    detourDir3D = alt;
                    detourTimer = 1.05f;
                    swimDir = alt;
                }
                else
                {
                    steerSideSign = -steerSideSign;
                    detourTimer = 0f;
                }
            }
        }
        else if (TryFindUnderwaterObstacle(desiredDir, radius, lookAhead, out RaycastHit aheadHit))
        {
            // Terlihat tebing karang / tembok reruntuhan di depan -> pilih jalur 3D terbuka (naik atau memutar)!
            Vector3 smart = FindClearest3DSwimDir(desiredDir, radius, lookAhead + 1.0f, forceClimb: false);
            if (smart.sqrMagnitude > 0.01f)
            {
                detourDir3D = smart;
                detourTimer = aheadHit.distance < 2.2f ? 1.25f : 0.85f;
                swimDir = smart;
            }
        }

        // Pengaman jarak dekat: meluncur sepanjang normal dinding/tebing bila masih bersinggungan
        if (TryFindUnderwaterObstacle(swimDir, radius, step + 0.45f, out RaycastHit closeHit))
        {
            Vector3 slide = Vector3.ProjectOnPlane(swimDir, closeHit.normal);
            if (slide.sqrMagnitude < 0.06f)
                slide = Vector3.up * 0.75f + Vector3.Cross(Vector3.up, closeHit.normal) * (steerSideSign * 0.65f);
            slide.Normalize();
            if (!TryFindUnderwaterObstacle(slide, radius, step + 0.35f, out _))
            {
                transform.position += slide * (step * 0.90f);
                detourDir3D = slide;
                detourTimer = Mathf.Max(detourTimer, 0.85f);
                FaceDir3D(slide, dt, 7.5f);
                return;
            }
            // Dorong menjauh sedikit dari permukaan tebing
            transform.position += closeHit.normal * (step * 0.55f);
            FaceDir3D(closeHit.normal, dt, 6.5f);
            return;
        }

        transform.position += swimDir * step;
        FaceDir3D(swimDir, dt, 6.8f);
    }

    private Vector3 FindClearest3DSwimDir(Vector3 desiredDir, float radius, float checkDist, bool forceClimb)
    {
        float seaLevel = SmoothMinecraftWorldGenerator.OceanSeaLevel;
        bool nearSurface = transform.position.y > seaLevel - 3.2f;

        // 14 kandidat arah 3D: menyamping kiri/kanan, menanjak naik melewati tebing, diagonal naik, & menyelam turun
        Vector3 flatFwd = new Vector3(desiredDir.x, 0f, desiredDir.z);
        if (flatFwd.sqrMagnitude < 0.001f) flatFwd = transform.forward;
        flatFwd.y = 0f; flatFwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, flatFwd).normalized;

        Vector3[] candidates =
        {
            (flatFwd * 0.78f + right * (steerSideSign * 0.62f)).normalized,
            (flatFwd * 0.78f - right * (steerSideSign * 0.62f)).normalized,
            (flatFwd * 0.45f + right * (steerSideSign * 0.89f)).normalized,
            (flatFwd * 0.45f - right * (steerSideSign * 0.89f)).normalized,
            (flatFwd * 0.60f + Vector3.up * 0.80f).normalized,
            (flatFwd * 0.40f + Vector3.up * 0.70f + right * (steerSideSign * 0.58f)).normalized,
            (flatFwd * 0.40f + Vector3.up * 0.70f - right * (steerSideSign * 0.58f)).normalized,
            (right * (steerSideSign * 0.95f) + Vector3.up * 0.30f).normalized,
            (-right * (steerSideSign * 0.95f) + Vector3.up * 0.30f).normalized,
            (flatFwd * 0.65f - Vector3.up * 0.76f).normalized,
            (-flatFwd * 0.35f + right * (steerSideSign * 0.88f) + Vector3.up * 0.32f).normalized,
            (-flatFwd * 0.35f - right * (steerSideSign * 0.88f) + Vector3.up * 0.32f).normalized,
            Vector3.up,
            (-flatFwd * 0.75f + Vector3.up * 0.65f).normalized
        };

        Vector3 best = Vector3.zero;
        float bestScore = -999f;

        for (int i = 0; i < candidates.Length; i++)
        {
            Vector3 cand = candidates[i];
            if (nearSurface && cand.y > 0.35f) continue;

            bool hit = TryFindUnderwaterObstacle(cand, radius, checkDist, out RaycastHit rh);
            float clear = hit ? rh.distance : checkDist + 2.2f;
            if (clear < 1.35f) continue;

            float align = Vector3.Dot(cand, desiredDir);
            float climbBonus = forceClimb ? cand.y * 1.4f : (cand.y > 0.25f ? 0.35f : 0f);
            float score = clear * 1.40f + align * 1.15f + climbBonus;
            if (score > bestScore)
            {
                bestScore = score;
                best = cand;
            }
        }
        return best;
    }

    private bool TryFindUnderwaterObstacle(Vector3 dir, float radius, float dist, out RaycastHit closest)
    {
        closest = default;
        int cnt = Physics.SphereCastNonAlloc(transform.position, radius, dir, swimHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < cnt; i++)
        {
            var h = swimHits[i];
            if (h.collider == null || h.collider.transform.root == transform.root) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.collider.GetComponentInParent<OceanAbyssalGuardianAI>() != null) continue;
            if (h.collider.GetComponentInParent<OceanKrakenBossAI>() != null) continue;
            if (h.distance < best)
            {
                best = h.distance;
                closest = h;
                found = true;
            }
        }
        return found;
    }

    private void Resolve3DObstaclePenetration()
    {
        if (bodyCol == null) return;
        float r = bodyCol.radius + 0.15f;
        int cnt = Physics.OverlapSphereNonAlloc(transform.position, r, swimCols, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cnt; i++)
        {
            var c = swimCols[i];
            if (c == null || c.transform.root == transform.root) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<OceanAbyssalGuardianAI>() != null) continue;
            if (c.GetComponentInParent<OceanKrakenBossAI>() != null) continue;

            if (Physics.ComputePenetration(
                bodyCol, transform.position, transform.rotation,
                c, c.transform.position, c.transform.rotation,
                out Vector3 pushDir, out float pushDist))
            {
                if (pushDir.sqrMagnitude > 0.0001f)
                    transform.position += pushDir.normalized * (pushDist + 0.08f);
            }
        }
    }

    private void FaceDir3D(Vector3 dir, float dt, float rotSpd)
    {
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), dt * rotSpd);
    }

    private void Face3D(Vector3 target, float dt, float rotSpd)
    {
        Vector3 dir = target - transform.position;
        FaceDir3D(dir, dt, rotSpd);
    }

    private void ClampInsideOceanWater()
    {
        Vector3 p = transform.position;
        float seaLevel = SmoothMinecraftWorldGenerator.OceanSeaLevel;
        SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float seabedY, out _);
        float minY = seabedY + 1.4f;
        float maxY = seaLevel - 1.25f;
        if (maxY < minY) p.y = minY;
        else p.y = Mathf.Clamp(p.y, minY, maxY);
        transform.position = p;
    }

    private void PerformSpikeRam()
    {
        EldaraGameplayFx.SpawnBurst(transform.position + transform.forward * 1.1f,
            new Color(0.18f, 0.92f, 1.00f), new Color(1.00f, 0.72f, 0.22f), 12, 3.6f, 0.10f, 0.4f);
        if (playerHealth != null && frameDist <= attackRange + 1.0f)
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 0.9f, attackDamage, isPoison: false);
    }

    private void FirePrismarineBolt()
    {
        if (playerTr == null) return;
        Vector3 origin = transform.position + transform.forward * (isElder ? 1.6f : 1.1f);
        Vector3 dir = (playerTr.position + Vector3.up * 0.9f - origin).normalized;
        Material boltMat = isElder ? matElderBoltGlow : matBoltGlow;
        OceanGuardianBolt.Spawn(origin, dir, attackDamage * 0.85f, boltMat);
        if (isElder)
        {
            OceanGuardianBolt.Spawn(origin, Quaternion.Euler(0f, -15f, 0f) * dir, attackDamage * 0.78f, boltMat);
            OceanGuardianBolt.Spawn(origin, Quaternion.Euler(0f,  15f, 0f) * dir, attackDamage * 0.78f, boltMat);
        }
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;
        currentHealth -= amount;
        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(0.18f, 0.92f, 1.00f), new Color(0.95f, 0.42f, 0.22f), 12, 3.2f, 0.10f, 0.45f);
        if (currentHealth <= 0f) Die();
    }

    private void Die()
    {
        state = AIState.Dead;
        if (bodyCol != null) bodyCol.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(0.18f, 0.94f, 1.00f), new Color(1.00f, 0.84f, 0.24f), isElder ? 36 : 18, 4.6f, 0.12f, 0.8f);

        if (Inventory.Instance != null)
        {
            if (isElder)
            {
                Inventory.Instance.Add("gold_ingot", 4, showToast: false);
                Inventory.Instance.Add("fish", 3, showToast: false);
                HotbarHUD.AddExperience(160f);
                InventoryUI.ShowToast("<color=#3AE8FF>🔱 Tetua Penjaga Samudra dikalahkan!</color> (+4 Emas, +3 Ikan, +160 XP)");
            }
            else
            {
                Inventory.Instance.Add("fish", 2, showToast: false);
                HotbarHUD.AddExperience(55f);
            }
        }
    }

    private void UpdateSwimAnim(float dt)
    {
        swimCycle += dt * (state == AIState.Chase || state == AIState.Attack ? 8.5f : 4.2f);
        float sw = Mathf.Sin(swimCycle);
        if (tailSeg1 != null) tailSeg1.localRotation = Quaternion.Euler(0f, sw * 18f, 0f);
        if (tailSeg2 != null) tailSeg2.localRotation = Quaternion.Euler(0f, sw * 24f, 0f);
        if (tailFin != null)  tailFin.localRotation  = Quaternion.Euler(0f, sw * 28f, 0f);
        if (modelRoot != null)
            modelRoot.localPosition = Vector3.up * (Mathf.Sin(swimCycle * 0.5f) * 0.10f);
    }

    private void BuildGuardianModel(float s)
    {
        EnsureGuardianMaterials();
        EnsureOrganicGuardianMeshes();

        modelRoot = new GameObject(isElder ? "ElderGuardian_WhiteOrganicHD" : "AbyssalGuardian_OrganicHD").transform;
        modelRoot.SetParent(transform, false);
        modelRoot.localScale = Vector3.one * s;

        Material bodyMat  = isElder ? matElderPearl  : matTealScale;
        Material trimMat  = isElder ? matElderIndigo : matDarkPlate;
        Material spikeMat = isElder ? matElderSpike  : matOrangeSpike;

        // 1. Tubuh organik berlekuk halus (bukan kotak!) — berbentuk ikan/leviathan bulat meruncing ke belakang
        MeshPart(modelRoot, "OrganicBody", meshOrganicBody, Vector3.zero, Quaternion.identity, Vector3.one, bodyMat);

        // 2. Mahkota pelindung & alis melengkung di atas mata Cyclops (khas Elder Guardian organik!)
        MeshPart(modelRoot, "BrowCrest", meshBrowCrest, new Vector3(0f, 0.28f, 0.42f), Quaternion.identity, Vector3.one, trimMat);

        // 3. Sirip Punggung (Dorsal) & Sirip Dada (Pectoral) melengkung anggun
        MeshPart(modelRoot, "DorsalFin", meshCurvedFin, new Vector3(0f, 0.56f, -0.10f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.9f, 1.15f, 1.25f), trimMat);
        MeshPart(modelRoot, "VentralFin", meshCurvedFin, new Vector3(0f, -0.54f, -0.12f), Quaternion.Euler(192f, 0f, 0f), new Vector3(0.8f, 0.85f, 1.0f), trimMat);
        MeshPart(modelRoot, "PectoralFin_L", meshCurvedFin, new Vector3(-0.62f, -0.08f, 0.08f), Quaternion.Euler(15f, -35f, 108f), new Vector3(0.8f, 0.95f, 0.95f), trimMat);
        MeshPart(modelRoot, "PectoralFin_R", meshCurvedFin, new Vector3( 0.62f, -0.08f, 0.08f), Quaternion.Euler(15f,  35f,-108f), new Vector3(0.8f, 0.95f, 0.95f), trimMat);

        // 4. Mata Cyclops Raksasa di depan (+Z) dengan kelopak cekung & pupil laser menyala
        Part(modelRoot, "EyeSocket", PrimitiveType.Sphere, new Vector3(0f, 0.04f, 0.66f), new Vector3(0.64f, 0.48f, 0.24f), trimMat);
        Part(modelRoot, "EyeSclera", PrimitiveType.Sphere, new Vector3(0f, 0.04f, 0.74f), new Vector3(0.50f, 0.36f, 0.16f), matEyeSclera);
        Part(modelRoot, "EyePupil",  PrimitiveType.Sphere, new Vector3(0f, 0.04f, 0.80f), new Vector3(0.22f, 0.25f, 0.11f), matEyeLaser);

        if (isElder)
        {
            var eyeLight = new GameObject("ElderEyeGlow").AddComponent<Light>();
            eyeLight.transform.SetParent(modelRoot, false);
            eyeLight.transform.localPosition = new Vector3(0f, 0.06f, 1.05f);
            eyeLight.type = LightType.Point;
            eyeLight.color = new Color(0.85f, 0.88f, 1.00f);
            eyeLight.range = 14f;
            eyeLight.intensity = 3.2f;
            eyeLight.shadows = LightShadows.None;
        }

        // 5. 12 Duri Runcing Kerucut Organik (bukan silinder/kotak!) menjulur radial dari tubuh
        Vector3[] spikeDirs =
        {
            new Vector3( 1,  1,  0), new Vector3(-1,  1,  0), new Vector3( 1, -1,  0), new Vector3(-1, -1,  0),
            new Vector3( 0,  1,  1), new Vector3( 0,  1, -1), new Vector3( 0, -1,  1), new Vector3( 0, -1, -1),
            new Vector3( 1,  0,  1), new Vector3(-1,  0,  1), new Vector3( 1,  0, -1), new Vector3(-1,  0, -1),
        };
        for (int i = 0; i < spikeDirs.Length; i++)
        {
            Vector3 d = spikeDirs[i].normalized;
            float spLen = isElder ? 1.18f : 0.95f;
            MeshPart(modelRoot, $"OrganicSpike_{i:D2}", meshTaperedSpike, d * 0.66f,
                Quaternion.FromToRotation(Vector3.up, d), new Vector3(0.16f, spLen, 0.16f), spikeMat);
        }

        // 6. Ekor Organik Bersegmen Halus + Sirip Ekor Bulan Sabit (Caudal Fin)
        tailSeg1 = MakePivot(modelRoot, "TailSeg1", new Vector3(0f, 0f, -0.78f));
        MeshPart(tailSeg1, "Tail1", meshTailSeg, Vector3.zero, Quaternion.identity, new Vector3(0.54f, 0.50f, 0.62f), bodyMat);

        tailSeg2 = MakePivot(tailSeg1, "TailSeg2", new Vector3(0f, 0f, -0.54f));
        MeshPart(tailSeg2, "Tail2", meshTailSeg, Vector3.zero, Quaternion.identity, new Vector3(0.36f, 0.34f, 0.56f), bodyMat);

        tailFin = MakePivot(tailSeg2, "TailFin", new Vector3(0f, 0f, -0.48f));
        MeshPart(tailFin, "CaudalFin", meshTailFin, Vector3.zero, Quaternion.identity, Vector3.one, trimMat);
    }

    private static void EnsureOrganicGuardianMeshes()
    {
        if (meshOrganicBody != null) return;

        // 1. Tubuh Organik Bulat-Lonjong Berlekuk Halus (24x18 segmen)
        meshOrganicBody = BuildSmoothLatheBody();

        // 2. Duri Kerucut Meruncing Halus (12 sisi)
        meshTaperedSpike = BuildTaperedCone(12, 0.65f, 0.72f);

        // 3. Alis & Mahkota Melengkung di atas mata
        meshBrowCrest = BuildOrganicBrowCrest();

        // 4. Sirip Punggung / Dada Melengkung
        meshCurvedFin = BuildCurvedFinMesh(0.08f, 0.62f, 0.78f);

        // 5. Segmen Ekor Meruncing Halus
        meshTailSeg = BuildSmoothTailSegment();

        // 6. Sirip Ekor Bulan Sabit (Caudal Fin)
        meshTailFin = BuildCrescentTailFin();
    }

    private static Mesh BuildSmoothLatheBody()
    {
        const int lon = 24, lat = 16;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int y = 0; y <= lat; y++)
        {
            float v = y / (float)lat;
            float phi = v * Mathf.PI;
            float sinP = Mathf.Sin(phi), cosP = Mathf.Cos(phi);
            for (int x = 0; x <= lon; x++)
            {
                float u = x / (float)lon;
                float theta = u * Mathf.PI * 2f;
                float sx = sinP * Mathf.Cos(theta);
                float sy = cosP;
                float sz = sinP * Mathf.Sin(theta);

                // Bentuk organik sedikit pipih vertikal, sedikit meruncing ke ekor (-Z), dengan lekukan sisik halus
                float taper = sz < 0f ? Mathf.Lerp(1f, 0.78f, -sz) : 1f;
                float ridge = 1f + 0.045f * Mathf.Cos(theta * 6f) * sinP;
                Vector3 p = new Vector3(sx * 0.78f * taper * ridge, sy * 0.72f * taper * ridge, sz * 0.90f);
                verts.Add(p);
                uvs.Add(new Vector2(u * 2f, v * 2f));
            }
        }
        int row = lon + 1;
        for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i = y * row + x;
                tris.Add(i); tris.Add(i + 1); tris.Add(i + row);
                tris.Add(i + 1); tris.Add(i + row + 1); tris.Add(i + row);
            }

        var m = new Mesh { name = "GuardianOrganicBody" };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildTaperedCone(int sides, float radius, float height)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        const int rings = 5;
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            float rad = radius * Mathf.Pow(1f - t, 1.15f);
            float y = t * height;
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                uvs.Add(new Vector2(s / (float)sides, t));
            }
        }
        int row = sides + 1;
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i = r * row + s;
                tris.Add(i); tris.Add(i + row); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + row); tris.Add(i + row + 1);
            }
        var m = new Mesh { name = "GuardianTaperedSpike" };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildOrganicBrowCrest()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int segs = 12;
        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs; // 0..1 kiri ke kanan
            float a = Mathf.Lerp(-1.05f, 1.05f, t);
            float arch = Mathf.Cos(a);
            Vector3 c = new Vector3(Mathf.Sin(a) * 0.50f, arch * 0.16f, arch * 0.36f);
            float w = Mathf.Lerp(0.06f, 0.14f, arch);
            verts.Add(c + new Vector3(0f, w, -w));
            verts.Add(c + new Vector3(0f, w * 0.5f, w));
            verts.Add(c + new Vector3(0f, -w * 0.6f, w * 0.8f));
            verts.Add(c + new Vector3(0f, -w * 0.5f, -w));
        }
        for (int i = 0; i < segs; i++)
        {
            int b = i * 4, n = (i + 1) * 4;
            for (int k = 0; k < 4; k++)
            {
                int k2 = (k + 1) % 4;
                tris.Add(b + k); tris.Add(n + k); tris.Add(n + k2);
                tris.Add(b + k); tris.Add(n + k2); tris.Add(b + k2);
            }
        }
        var m = new Mesh { name = "GuardianBrowCrest" };
        m.SetVertices(verts); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildCurvedFinMesh(float thick, float height, float length)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int segs = 8;
        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs;
            float y = t * height;
            float zFront = -t * t * length * 0.55f + 0.18f * (1f - t);
            float zBack = -length * (0.45f + 0.55f * Mathf.Sin(t * Mathf.PI * 0.72f));
            float w = thick * (1f - t * 0.78f);
            verts.Add(new Vector3(-w, y, zFront));
            verts.Add(new Vector3( w, y, zFront));
            verts.Add(new Vector3( w, y, zBack));
            verts.Add(new Vector3(-w, y, zBack));
        }
        for (int i = 0; i < segs; i++)
        {
            int b = i * 4, n = (i + 1) * 4;
            for (int k = 0; k < 4; k++)
            {
                int k2 = (k + 1) % 4;
                tris.Add(b + k); tris.Add(n + k); tris.Add(n + k2);
                tris.Add(b + k); tris.Add(n + k2); tris.Add(b + k2);
            }
        }
        var m = new Mesh { name = "GuardianCurvedFin" };
        m.SetVertices(verts); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildSmoothTailSegment()
    {
        const int sides = 14, rings = 5;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            float rad = Mathf.Lerp(0.55f, 0.34f, t);
            float z = -t * 1.0f;
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad * 0.92f, z));
            }
        }
        int row = sides + 1;
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i = r * row + s;
                tris.Add(i); tris.Add(i + 1); tris.Add(i + row);
                tris.Add(i + 1); tris.Add(i + row + 1); tris.Add(i + row);
            }
        var m = new Mesh { name = "GuardianTailSeg" };
        m.SetVertices(verts); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildCrescentTailFin()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int segs = 10;
        for (int i = 0; i <= segs; i++)
        {
            float t = (i / (float)segs) * 2f - 1f; // -1 (bawah) .. +1 (atas)
            float absT = Mathf.Abs(t);
            float y = t * 0.78f;
            float zFront = -0.04f - absT * 0.22f;
            float zBack = -0.34f - absT * absT * 0.56f;
            float w = 0.055f * (1f - absT * 0.7f);
            verts.Add(new Vector3(-w, y, zFront));
            verts.Add(new Vector3( w, y, zFront));
            verts.Add(new Vector3( w, y, zBack));
            verts.Add(new Vector3(-w, y, zBack));
        }
        for (int i = 0; i < segs; i++)
        {
            int b = i * 4, n = (i + 1) * 4;
            for (int k = 0; k < 4; k++)
            {
                int k2 = (k + 1) % 4;
                tris.Add(b + k); tris.Add(n + k); tris.Add(n + k2);
                tris.Add(b + k); tris.Add(n + k2); tris.Add(b + k2);
            }
        }
        var m = new Mesh { name = "GuardianCrescentTailFin" };
        m.SetVertices(verts); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static void MeshPart(Transform p, string n, Mesh mesh, Vector3 lp, Quaternion lr, Vector3 ls, Material m)
    {
        var g = new GameObject(n);
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = lr;
        g.transform.localScale = ls;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
    }

    private static Texture2D MakeScaleTex(int sz, Color a, Color b)
    {
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var c = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz * 10f, v = y / (float)sz * 10f;
                float rowOff = (Mathf.FloorToInt(v) % 2) * 0.5f;
                float fx = Mathf.Repeat(u + rowOff, 1f) - 0.5f;
                float fy = Mathf.Repeat(v, 1f) - 0.5f;
                float sc = Mathf.Clamp01(1f - Mathf.Sqrt(fx * fx + fy * fy) * 1.65f);
                float n = Mathf.PerlinNoise(u * 0.9f + 3f, v * 0.9f + 3f) * 0.25f;
                c[y * sz + x] = Color.Lerp(a, b, Mathf.Clamp01(sc * 0.75f + n));
            }
        t.SetPixels(c); t.Apply(true, true);
        return t;
    }

    private static void EnsureGuardianMaterials()
    {
        if (matTealScale != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        Texture2D pearlTex = MakeScaleTex(128, new Color(0.80f, 0.80f, 0.84f), new Color(0.98f, 0.97f, 0.94f));
        Texture2D tealTex  = MakeScaleTex(128, new Color(0.14f, 0.44f, 0.44f), new Color(0.32f, 0.72f, 0.66f));

        matTealScale     = MakeMat(lit, "M_Guardian_Teal",       new Color(0.24f, 0.64f, 0.58f), 0.56f, 0.22f, null, tealTex);
        matElderPearl    = MakeMat(lit, "M_ElderGuardian_Pearl", new Color(0.95f, 0.94f, 0.90f), 0.64f, 0.18f, new Color(0.24f, 0.25f, 0.30f), pearlTex);
        matDarkPlate     = MakeMat(lit, "M_Guardian_Plate",      new Color(0.12f, 0.28f, 0.32f), 0.62f, 0.44f);
        matElderIndigo   = MakeMat(lit, "M_ElderGuardian_Indigo",new Color(0.24f, 0.22f, 0.46f), 0.66f, 0.38f);
        matOrangeSpike   = MakeMat(lit, "M_Guardian_OrangeSpike",new Color(0.96f, 0.52f, 0.18f), 0.70f, 0.45f);
        matElderSpike    = MakeMat(lit, "M_ElderGuardian_Spike", new Color(0.34f, 0.30f, 0.62f), 0.74f, 0.50f, new Color(0.18f, 0.16f, 0.42f));
        matEyeSclera     = MakeMat(lit, "M_Guardian_Sclera",     new Color(0.96f, 0.98f, 1.00f), 0.85f, 0.00f);
        matEyeLaser      = MakeMat(lit, "M_Guardian_Eye",        new Color(1.00f, 0.26f, 0.16f), 0.95f, 0.00f, new Color(1.00f, 0.24f, 0.14f) * 4.0f);
        matBoltGlow      = MakeMat(lit, "M_Guardian_Bolt",       new Color(0.20f, 0.96f, 1.00f), 0.95f, 0.10f, new Color(0.18f, 0.94f, 1.00f) * 3.8f);
        matElderBoltGlow = MakeMat(lit, "M_ElderGuardian_Bolt",  new Color(0.86f, 0.82f, 1.00f), 0.95f, 0.15f, new Color(0.68f, 0.58f, 1.00f) * 4.2f);
    }

    private void BuildHpBar(float s)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;
        hpBarRoot = new GameObject("HpBarRoot").transform;
        hpBarRoot.SetParent(transform, false);
        hpBarRoot.localPosition = new Vector3(0f, 1.45f * s, 0f);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(1.25f, 0.13f, 1f);
        Destroy(bg.GetComponent<Collider>());
        var bgM = new Material(unlit); bgM.color = new Color(0.04f, 0.09f, 0.12f, 0.86f);
        if (bgM.HasProperty("_BaseColor")) bgM.SetColor("_BaseColor", bgM.color);
        bg.GetComponent<Renderer>().sharedMaterial = bgM;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fill.transform.localScale = new Vector3(1.16f, 0.09f, 1f);
        Destroy(fill.GetComponent<Collider>());
        var fM = new Material(unlit); fM.color = new Color(0.20f, 0.92f, 1.00f);
        if (fM.HasProperty("_BaseColor")) fM.SetColor("_BaseColor", fM.color);
        fill.GetComponent<Renderer>().sharedMaterial = fM;
        hpBarFill = fill.transform;
        hpBarRoot.gameObject.SetActive(false);
    }

    private void UpdateHpBar()
    {
        if (hpBarRoot == null || hpBarFill == null) return;
        bool show = state != AIState.Dead && currentHealth < maxHealth - 0.5f;
        if (hpBarRoot.gameObject.activeSelf != show) hpBarRoot.gameObject.SetActive(show);
        if (!show) return;
        var cam = Camera.main;
        if (cam != null) hpBarRoot.rotation = cam.transform.rotation;
        float r = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        hpBarFill.localScale = new Vector3(1.16f * r, 0.09f, 1f);
        hpBarFill.localPosition = new Vector3(-0.58f * (1f - r), 0f, -0.01f);
    }

    private static Transform MakePivot(Transform p, string n, Vector3 lp)
    {
        var g = new GameObject(n).transform; g.SetParent(p, false); g.localPosition = lp; return g;
    }

    private static void Part(Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Material m)
    {
        var g = GameObject.CreatePrimitive(t); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = ls;
        Destroy(g.GetComponent<Collider>()); g.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static Material MakeMat(Shader sh, string n, Color c, float sm, float mt, Color? em = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
        if (tex != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

/// <summary>Proyektil Sinar/Bola Energi Prismarin dari Penjaga Samudra.</summary>
public class OceanGuardianBolt : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private float life = 2.6f;

    public static void Spawn(Vector3 origin, Vector3 dir, float dmg, Material mat)
    {
        var go = new GameObject("OceanGuardianBolt");
        go.transform.position = origin;
        go.transform.rotation = Quaternion.LookRotation(dir);

        var beam = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        beam.transform.SetParent(go.transform, false);
        beam.transform.localScale = new Vector3(0.32f, 0.32f, 1.15f);
        Destroy(beam.GetComponent<Collider>());
        beam.GetComponent<Renderer>().sharedMaterial = mat;

        var b = go.AddComponent<OceanGuardianBolt>();
        b.velocity = dir.normalized * 15.0f;
        b.damage = dmg;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        transform.position += velocity * dt;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null && !EldaraWorldStore.IsCreativeMode)
        {
            Vector3 pPos = pc.transform.position + Vector3.up * 0.95f;
            if ((pPos - transform.position).sqrMagnitude <= 1.35f * 1.35f)
            {
                var hp = pc.GetComponent<Health>();
                if (hp != null && hp.Current > 0f)
                    GoblinWildAI.ApplyDamageToPlayer(hp, pPos, damage, isPoison: false);
                EldaraGameplayFx.SpawnBurst(transform.position,
                    new Color(0.18f, 0.94f, 1.00f), new Color(1.00f, 0.78f, 0.24f), 14, 3.8f, 0.10f, 0.4f);
                Destroy(gameObject);
            }
        }
    }
}
