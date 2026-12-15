using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manajer otomatis Penjaga Desa (konsep Iron Golem Minecraft) untuk Desa Eldara (SampleScene).
/// Menjaga maksimal 2 Golem Penjaga yang berpatroli di desa dan langsung menyergap Goblin liar
/// maupun pasukan Raid Goblin Hari ke-8 di dalam wilayah desa.
/// </summary>
public class VillageGuardianManager : MonoBehaviour
{
    public static VillageGuardianManager Instance { get; private set; }

    public const int MaxGuardians = 2;

    public static readonly Vector3[] DefaultGuardPosts =
    {
        new Vector3(  7.8f, 0f,  -6.2f), // Alun-Alun & Sisi Timur Desa (ruang terbuka jauh dari tiang lampu)
        new Vector3( -8.2f, 0f, -18.5f)  // Gerbang Selatan & Pemukiman Barat
    };

    private static readonly string[] GuardTitles =
    {
        "Golem Penjaga Alun-Alun",
        "Golem Penjaga Selatan"
    };

    private readonly VillageGuardianGolem[] guardians = new VillageGuardianGolem[MaxGuardians];
    private readonly float[] respawnTimers = new float[MaxGuardians];
    private readonly List<GoblinWildAI> cachedGoblins = new List<GoblinWildAI>(32);
    private float nextGoblinCacheTime = -10f;
    private int lastSyncFrame = -1;

    public IReadOnlyList<VillageGuardianGolem> Guardians => guardians;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot()
    {
        if (SceneManager.GetActiveScene().name == "SampleScene")
            EnsureGuardiansReady(restoreDead: false);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.IsValid() || scene.name != "SampleScene") return;
        EnsureGuardiansReady(restoreDead: false);
    }

    public static VillageGuardianManager EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<VillageGuardianManager>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[VillageGuardianManager]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<VillageGuardianManager>();
        return Instance;
    }

    public static void EnsureGuardiansReady(bool restoreDead = false)
    {
        if (!Application.isPlaying) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;

        var mgr = EnsureExists();
        if (mgr != null) mgr.SyncGuardians(restoreDead);
    }

    public static int GetActiveGuardianCount()
    {
        if (Instance == null) return 0;
        int c = 0;
        for (int i = 0; i < Instance.guardians.Length; i++)
        {
            if (Instance.guardians[i] != null && Instance.guardians[i].IsAlive)
                c++;
        }
        return c;
    }

    /// <summary>
    /// Cache bersama daftar Goblin aktif agar seluruh Golem tidak memindai scene berulang-ulang tiap frame.
    /// </summary>
    public IReadOnlyList<GoblinWildAI> GetCachedActiveGoblins()
    {
        if (Time.unscaledTime >= nextGoblinCacheTime)
        {
            nextGoblinCacheTime = Time.unscaledTime + 0.85f;
            cachedGoblins.Clear();
            var all = FindObjectsByType<GoblinWildAI>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].IsMobDead && all[i].gameObject.activeInHierarchy)
                    cachedGoblins.Add(all[i]);
            }
        }
        return cachedGoblins;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = 0; i < MaxGuardians; i++)
        {
            if (guardians[i] == null || !guardians[i].IsAlive)
            {
                respawnTimers[i] -= dt;
                if (respawnTimers[i] <= 0f)
                {
                    respawnTimers[i] = 45f; // set timer duluan agar tidak pernah spam-spawn bila terjadi error
                    SpawnGuardAtSlot(i);
                }
            }
            else
            {
                respawnTimers[i] = 45f;
            }
        }
    }

    public void SyncGuardians(bool restoreDead)
    {
        if (!restoreDead && lastSyncFrame == Time.frameCount) return;
        lastSyncFrame = Time.frameCount;

        // Bersihkan duplikat Golem yang mungkin sudah ada di scene & ikat kembali ke slot resmi
        var existingInScene = FindObjectsByType<VillageGuardianGolem>(FindObjectsSortMode.None);
        for (int s = 0; s < existingInScene.Length; s++)
        {
            var eg = existingInScene[s];
            if (eg == null) continue;

            int slotIdx = eg.SlotIndex;
            if (slotIdx >= 0 && slotIdx < MaxGuardians &&
                (guardians[slotIdx] == null || guardians[slotIdx] == eg))
            {
                if (eg.IsAlive)
                {
                    guardians[slotIdx] = eg;
                    continue;
                }
            }

            // Hapus Golem berlebih / duplikat di luar batas MaxGuardians
            Destroy(eg.gameObject);
        }

        for (int i = 0; i < MaxGuardians; i++)
        {
            var g = guardians[i];
            if (g == null || !g.gameObject)
            {
                if (restoreDead || respawnTimers[i] <= 0.1f)
                {
                    respawnTimers[i] = 45f;
                    SpawnGuardAtSlot(i);
                }
            }
            else if (restoreDead)
            {
                if (!g.IsAlive)
                {
                    Destroy(g.gameObject);
                    guardians[i] = null;
                    respawnTimers[i] = 45f;
                    SpawnGuardAtSlot(i);
                }
                else
                {
                    g.RestoreFullHealth();
                }
            }
        }
    }

    private void SpawnGuardAtSlot(int slot)
    {
        if (slot < 0 || slot >= MaxGuardians) return;

        try
        {
            Vector3 approx = DefaultGuardPosts[slot];
            Vector3 dirOut = approx - EldaraGoblinRaidDirector.VillagePlazaPos;
            dirOut.y = 0f;
            if (dirOut.sqrMagnitude < 0.01f) dirOut = Vector3.forward;

            Vector3 spawnPos = EldaraGoblinRaidDirector.FindClearSpotAround(
                approx, dirOut.normalized, 1.4f, null, null);
            spawnPos.y = EldaraGoblinRaidDirector.SampleSafeGroundY(spawnPos.x, spawnPos.z);

            var go = new GameObject($"VillageGuardian_Golem_{slot + 1}");
            go.transform.position = spawnPos;
            go.transform.rotation = Quaternion.LookRotation(dirOut.normalized, Vector3.up);

            var g = go.AddComponent<VillageGuardianGolem>();
            guardians[slot] = g;
            respawnTimers[slot] = 45f;
            g.Initialize(GuardTitles[slot], spawnPos, slot);
        }
        catch (Exception ex)
        {
            respawnTimers[slot] = 15f;
            Debug.LogWarning($"[VillageGuardianManager] Gagal spawn Golem slot {slot}: {ex.Message}");
        }
    }
}

/// <summary>
/// Penjaga Desa Eldara bergaya Iron Golem Minecraft (versi HD Realistis & ringan 60 FPS):
/// - Tinggi kokoh berlapis baja & batu berukir rune bercahaya serta rambatan sulur daun khas Golem Desa.
/// - Berpatroli tenang di desa, tidak pernah menyerang Ki Wira / warga / hewan ternak.
/// - Langsung mendeteksi & menargetkan Goblin liar maupun seluruh pasukan Raid Goblin di dalam desa
///   dengan hantaman keras + efek terpental gaya Iron Golem.
/// - Dapat disembuhkan memakai Batangan Besi (iron_ingot) via interaksi [E] persis seperti Iron Golem!
/// </summary>
public class VillageGuardianGolem : Interactable
{
    public string guardianTitle = "Golem Penjaga Desa";
    public float maxHealth = 240f;
    public float walkSpeed = 1.95f;
    public float chaseSpeed = 5.05f;
    public float attackRange = 2.95f;
    public float attackDamage = 28f;
    public float attackCooldown = 1.32f;
    public float normalDetectRadius = 26f;
    public float villageDefenseRadius = 74f;
    public float raidDefenseRadius = 112f;

    public int SlotIndex { get; private set; } = -1;
    public bool IsAlive => state != GuardianState.Dead;
    public float CurrentHealth => currentHealth;

    private enum GuardianState { Patrol, Chase, Attack, Dead }
    private GuardianState state = GuardianState.Patrol;

    private float currentHealth;
    private Vector3 homePos;
    private Vector3 patrolTarget;
    private float patrolWaitTimer;
    private float currentSpeed;
    private float gaitPhase;
    private float breathPhase;
    private float swingTimer;
    private float nextAttackTime;
    private float hitFlashTimer;
    private float regenDelayTimer;
    private float deathTimer;
    private float scanTimer;
    private float groundRefreshTimer;
    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();
    private int steerSideSign = 1;
    private float steerLockTimer;
    private Vector3 detourDir;
    private float detourTimer;
    private float stuckTimer;
    private Vector3 stuckAnchorPos;

    private GoblinWildAI targetGoblin;
    private GoblinRavagerAI targetRavager;
    private CapsuleCollider bodyCol;
    private MaterialPropertyBlock flashMpb;
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly RaycastHit[] sharedHits = new RaycastHit[16];
    private static readonly Collider[] sharedCols = new Collider[16];

    private Transform visualRoot;
    private Transform torsoPivot;
    private Transform headPivot;
    private Transform armLPivot;
    private Transform armRPivot;
    private Transform legLPivot;
    private Transform legRPivot;
    private Renderer[] bodyRenderers;

    private static AudioClip clangClip;
    private static AudioClip slamClip;
    private AudioSource fxSource;

    public void Initialize(string title, Vector3 postPos, int slotIdx)
    {
        SlotIndex = slotIdx;
        guardianTitle = title;
        prompt = $"Tekan E untuk periksa / perbaiki {title}";
        homePos = postPos;
        patrolTarget = postPos;
        currentHealth = maxHealth;
        steerSideSign = (slotIdx % 2 == 0) ? 1 : -1;
        prompt = $"[E] Periksa {guardianTitle}";
        BuildVisualModel();
        SnapToWalkableGround(instant: true);
    }

    public void RestoreFullHealth()
    {
        if (state == GuardianState.Dead) return;
        currentHealth = maxHealth;
    }

    private void Awake()
    {
        flashMpb = new MaterialPropertyBlock();
        if (currentHealth <= 0f) currentHealth = maxHealth;
        fxSource = gameObject.AddComponent<AudioSource>();
        fxSource.playOnAwake = false;
        fxSource.spatialBlend = 0.85f;
        fxSource.minDistance = 4f;
        fxSource.maxDistance = 36f;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (hitFlashTimer > 0f)
        {
            hitFlashTimer -= dt;
            if (hitFlashTimer <= 0f) ClearFlashTint();
        }
        if (swingTimer > 0f) swingTimer = Mathf.Max(0f, swingTimer - dt);
        if (steerLockTimer > 0f) steerLockTimer -= dt;
        if (regenDelayTimer > 0f) regenDelayTimer -= dt;
        if (groundRefreshTimer > 0f) groundRefreshTimer -= dt;

        if (state == GuardianState.Dead)
        {
            deathTimer += dt;
            float t = Mathf.Clamp01(deathTimer / 0.55f);
            if (visualRoot != null)
                visualRoot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 88f, t * t), 0f, 0f);
            if (deathTimer >= 2.1f)
                Destroy(gameObject);
            return;
        }

        if (regenDelayTimer <= 0f && currentHealth < maxHealth && targetGoblin == null)
            currentHealth = Mathf.Min(maxHealth, currentHealth + 2.8f * dt);

        bool holdingIron = HotbarHUD.Instance != null && HotbarHUD.Instance.SelectedItemId == "iron_ingot";
        if (currentHealth < maxHealth - 2f && (holdingIron || (Inventory.Instance != null && Inventory.Instance.Has("iron_ingot", 1))))
            prompt = $"[E] Perbaiki {guardianTitle} (+65 HP dengan 1 Batangan Besi) [{Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(maxHealth)}]";
        else
            prompt = $"[E] {guardianTitle} (HP {Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(maxHealth)})";

        scanTimer -= dt;
        if (scanTimer <= 0f || (targetGoblin != null && targetGoblin.IsMobDead) || (targetRavager != null && targetRavager.IsMobDead))
        {
            scanTimer = 0.45f;
            AcquireBestGoblinTarget();
        }

        Vector3 desiredDir = Vector3.zero;
        float desiredSpeed = 0f;

        if (targetRavager != null && !targetRavager.IsMobDead)
        {
            Vector3 toTarget = targetRavager.transform.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist > 0.05f)
            {
                Quaternion goal = Quaternion.LookRotation(toTarget / dist, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 300f * dt);
            }

            if (dist <= attackRange + 0.75f)
            {
                state = GuardianState.Attack;
                desiredSpeed = 0f;
                if (Time.time >= nextAttackTime)
                {
                    nextAttackTime = Time.time + attackCooldown;
                    swingTimer = 0.44f;
                    targetRavager.TakeDamage(attackDamage * 1.15f);
                    EldaraGameplayFx.SpawnBurst(targetRavager.transform.position + Vector3.up * 1.35f,
                        new Color(1.00f, 0.84f, 0.32f), new Color(0.55f, 0.85f, 1.00f), 14, 3.8f, 0.11f, 0.45f);
                    PlaySpatialClip(GetOrCreateSlamClip(), 0.82f);
                }
            }
            else
            {
                state = GuardianState.Chase;
                desiredDir = dist > 0.01f ? (toTarget / dist) : transform.forward;
                desiredSpeed = chaseSpeed;
            }
        }
        else if (targetGoblin != null && !targetGoblin.IsMobDead)
        {
            Vector3 toTarget = targetGoblin.transform.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist > 0.05f)
            {
                Quaternion goal = Quaternion.LookRotation(toTarget / dist, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 300f * dt);
            }

            if (dist <= attackRange)
            {
                state = GuardianState.Attack;
                desiredSpeed = 0f;
                if (Time.time >= nextAttackTime)
                    PerformGolemSlam(targetGoblin);
            }
            else
            {
                state = GuardianState.Chase;
                desiredDir = dist > 0.01f ? (toTarget / dist) : transform.forward;
                desiredSpeed = chaseSpeed;
            }
        }
        else
        {
            state = GuardianState.Patrol;
            Vector3 toPatrol = patrolTarget - transform.position;
            toPatrol.y = 0f;
            float dist = toPatrol.magnitude;
            if (dist < 1.25f)
            {
                patrolWaitTimer -= dt;
                if (patrolWaitTimer <= 0f) PickNextPatrolPoint();
            }
            else
            {
                desiredDir = toPatrol / dist;
                desiredSpeed = walkSpeed;
                Quaternion goal = Quaternion.LookRotation(desiredDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 165f * dt);
            }
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, dt * 11f);
        if (currentSpeed > 0.04f && desiredDir.sqrMagnitude > 0.01f)
        {
            Vector3 actualMove = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, desiredDir, currentSpeed, dt, 0.92f, 1.25f);
            if (actualMove.sqrMagnitude > 0.01f)
            {
                Quaternion goalRot = Quaternion.LookRotation(actualMove.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goalRot, 260f * dt);
            }
            SnapToWalkableGround(instant: false);
        }
        else if (groundRefreshTimer <= 0f)
        {
            groundRefreshTimer = 0.35f;
            SnapToWalkableGround(instant: false);
        }

        UpdateAnimation(dt);
    }

    private void AcquireBestGoblinTarget()
    {
        bool raidActive = EldaraGoblinRaidDirector.Instance != null && EldaraGoblinRaidDirector.Instance.IsRaidActive;
        Vector3 plaza = EldaraGoblinRaidDirector.VillagePlazaPos;
        float maxVillageSq = raidActive ? raidDefenseRadius : villageDefenseRadius;
        maxVillageSq *= maxVillageSq;

        GoblinWildAI best = null;
        float bestScore = float.MaxValue;

        if (raidActive && EldaraGoblinRaidDirector.Instance.ActiveRaiders != null)
        {
            var raiders = EldaraGoblinRaidDirector.Instance.ActiveRaiders;
            for (int i = 0; i < raiders.Count; i++)
            {
                var g = raiders[i];
                if (g == null || g.IsMobDead || !g.gameObject.activeInHierarchy) continue;

                float dPlazaSq = SqrDistXZ(g.transform.position, plaza);
                float dSelf = DistXZ(g.transform.position, transform.position);
                if (dPlazaSq <= maxVillageSq || dSelf <= 52f)
                {
                    float score = dSelf + Mathf.Sqrt(dPlazaSq) * 0.45f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = g;
                    }
                }
            }
        }

        var goblins = VillageGuardianManager.Instance != null
            ? VillageGuardianManager.Instance.GetCachedActiveGoblins()
            : null;
        if (goblins != null)
        {
            float selfDetectSq = raidActive ? 60f : normalDetectRadius;
            selfDetectSq *= selfDetectSq;

            for (int i = 0; i < goblins.Count; i++)
            {
                var g = goblins[i];
                if (g == null || g.IsMobDead || !g.gameObject.activeInHierarchy) continue;

                float dPlazaSq = SqrDistXZ(g.transform.position, plaza);
                float dSelfSq = SqrDistXZ(g.transform.position, transform.position);
                if (dPlazaSq <= maxVillageSq || dSelfSq <= selfDetectSq)
                {
                    float score = Mathf.Sqrt(dSelfSq) + Mathf.Sqrt(dPlazaSq) * 0.35f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = g;
                    }
                }
            }
        }

        targetGoblin = best;

        // Cek juga Ravager Penyerbu yang sedang aktif di desa
        GoblinRavagerAI bestRav = null;
        float bestRavScore = bestScore;
        var ravList = GoblinRavagerAI.ActiveRavagers;
        for (int i = 0; i < ravList.Count; i++)
        {
            var rv = ravList[i];
            if (rv == null || rv.IsMobDead || !rv.gameObject.activeInHierarchy) continue;
            float dPlazaSq = SqrDistXZ(rv.transform.position, plaza);
            float dSelf = DistXZ(rv.transform.position, transform.position);
            if (dPlazaSq <= maxVillageSq || dSelf <= 55f)
            {
                float score = dSelf * 0.90f + Mathf.Sqrt(dPlazaSq) * 0.35f;
                if (score < bestRavScore)
                {
                    bestRavScore = score;
                    bestRav = rv;
                }
            }
        }
        targetRavager = bestRav;
        if (targetRavager != null) targetGoblin = null;
    }

    private void PerformGolemSlam(GoblinWildAI goblin)
    {
        if (goblin == null || goblin.IsMobDead) return;
        nextAttackTime = Time.time + attackCooldown;
        swingTimer = 0.44f;

        Vector3 dir = goblin.transform.position - transform.position;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;

        float dmg = goblin.role == GoblinRole.King ? attackDamage * 1.18f : attackDamage;
        goblin.TakeDamage(dmg, transform.position, this);

        float knockSpeed = goblin.role == GoblinRole.King ? 5.2f : 9.4f;
        goblin.ApplyExternalKnockback(dir * knockSpeed, visualPopHeight: goblin.role == GoblinRole.King ? 0.65f : 1.45f);

        Vector3 impactPos = goblin.transform.position + Vector3.up * 0.95f;
        EldaraGameplayFx.SpawnBurst(impactPos,
            new Color(1.00f, 0.84f, 0.32f), new Color(0.55f, 0.85f, 1.00f), 12, 3.4f, 0.10f, 0.45f);
        PlaySpatialClip(GetOrCreateSlamClip(), 0.78f);
    }

    public void TakeGoblinDamage(float amount, Vector3 attackerPos)
    {
        if (state == GuardianState.Dead || amount <= 0f) return;

        currentHealth -= amount;
        regenDelayTimer = 8f;
        hitFlashTimer = 0.16f;
        ApplyFlashTint(new Color(1.0f, 0.55f, 0.48f, 1f));

        if (targetGoblin == null || targetGoblin.IsMobDead)
            AcquireBestGoblinTarget();

        if (currentHealth <= 0f)
        {
            currentHealth = 0f;
            state = GuardianState.Dead;
            deathTimer = 0f;
            currentSpeed = 0f;
            if (bodyCol != null) bodyCol.enabled = false;
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.25f,
                new Color(0.75f, 0.78f, 0.84f), new Color(0.32f, 0.82f, 1.00f), 20, 3.6f, 0.11f, 0.65f);
            InventoryUI.ShowToast($"<color=#FF9F43>{guardianTitle} tumbang mempertahankan desa!</color> Desa akan menempa penjaga baru.");
        }
    }

    public override void Interact(PlayerController player)
    {
        if (state == GuardianState.Dead) return;

        if (currentHealth < maxHealth - 1f && Inventory.Instance != null && Inventory.Instance.Has("iron_ingot", 1))
        {
            if (Inventory.Instance.Remove("iron_ingot", 1))
            {
                currentHealth = Mathf.Min(maxHealth, currentHealth + 65f);
                hitFlashTimer = 0.18f;
                ApplyFlashTint(new Color(0.45f, 1.0f, 0.75f, 1f));
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.45f,
                    new Color(0.38f, 1.00f, 0.65f), new Color(1.00f, 0.86f, 0.35f), 14, 2.8f, 0.08f, 0.5f);
                PlaySpatialClip(GetOrCreateClangClip(), 0.75f);
                InventoryUI.ShowToast($"<color=#72F5A8>{guardianTitle} diperbaiki!</color> HP sekarang {Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(maxHealth)}.");
                return;
            }
        }

        string status = targetGoblin != null && !targetGoblin.IsMobDead
            ? $"Sedang menyergap {targetGoblin.displayName}!"
            : "Siaga berpatroli menjaga Desa Eldara.";
        InventoryUI.ShowToast($"<color=#9AE6FF>{guardianTitle}:</color> {status} (HP {Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(maxHealth)})");
        PlaySpatialClip(GetOrCreateClangClip(), 0.45f);
    }

    private void PickNextPatrolPoint()
    {
        float r = UnityEngine.Random.Range(4.0f, 13.5f);
        float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        Vector3 cand = homePos + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        cand.y = EldaraGoblinRaidDirector.SampleSafeGroundY(cand.x, cand.z);
        patrolTarget = cand;
        patrolWaitTimer = UnityEngine.Random.Range(2.2f, 4.8f);
    }

    private Vector3 MoveSmoothWithAvoidance(Vector3 desiredDir, float speed, float dt)
    {
        desiredDir.y = 0f;
        if (desiredDir.sqrMagnitude < 0.0001f) return Vector3.zero;
        desiredDir.Normalize();

        float step = speed * dt;
        float radius = 0.74f;
        Vector3 probeOrigin = transform.position + Vector3.up * 0.95f;

        // Deteksi stuck: jika Golem tidak maju >= 0.30m selama 0.60 detik, putar arah & cari jalan keluar lebar!
        stuckTimer += dt;
        if (stuckTimer >= 0.60f)
        {
            Vector3 delta = transform.position - stuckAnchorPos;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.30f * 0.30f)
            {
                steerSideSign = -steerSideSign;
                Vector3 esc = FindClearestDetourDirection(probeOrigin, radius, desiredDir, 2.8f, forceWide: true);
                if (esc.sqrMagnitude > 0.01f)
                {
                    detourDir = esc;
                    detourTimer = 1.15f;
                }
                if (state == GuardianState.Patrol)
                    PickNextPatrolPoint();
            }
            stuckTimer = 0f;
            stuckAnchorPos = transform.position;
        }

        const float lookAhead = 2.45f;
        Vector3 moveDir = desiredDir;

        if (detourTimer > 0f && detourDir.sqrMagnitude > 0.01f)
        {
            if (!TryFindBlockingHit(probeOrigin, radius * 1.05f, desiredDir, lookAhead + 0.65f, out _))
            {
                detourTimer = 0f;
                moveDir = desiredDir;
            }
            else if (!TryFindBlockingHit(probeOrigin, radius, detourDir, step + 0.72f, out _))
            {
                moveDir = detourDir;
            }
            else
            {
                Vector3 alt = FindClearestDetourDirection(probeOrigin, radius, desiredDir, lookAhead + 0.40f, forceWide: false);
                if (alt.sqrMagnitude > 0.01f)
                {
                    detourDir = alt;
                    detourTimer = 0.95f;
                    moveDir = alt;
                }
                else
                {
                    steerSideSign = -steerSideSign;
                    detourTimer = 0f;
                }
            }
        }
        else if (TryFindBlockingHit(probeOrigin, radius, desiredDir, lookAhead, out RaycastHit aheadHit))
        {
            Vector3 smartDir = FindClearestDetourDirection(probeOrigin, radius, desiredDir, lookAhead + 0.45f, forceWide: false);
            if (smartDir.sqrMagnitude > 0.01f)
            {
                detourDir = smartDir;
                detourTimer = aheadHit.distance < 1.3f ? 1.05f : 0.72f;
                moveDir = smartDir;
            }
        }

        if (TryFindBlockingHit(probeOrigin, radius, moveDir, step + 0.34f, out RaycastHit hit))
        {
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (n.sqrMagnitude > 0.001f) n.Normalize();

            float safeAdvance = Mathf.Max(0f, hit.distance - 0.14f);
            Vector3 moved = Vector3.zero;
            if (safeAdvance > 0.005f)
            {
                moved = moveDir * safeAdvance;
                transform.position += moved;
            }

            if (n.sqrMagnitude > 0.001f)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(moveDir, n);
                tangent.y = 0f;
                if (tangent.sqrMagnitude < 0.08f)
                    tangent = Vector3.Cross(Vector3.up, n) * steerSideSign;
                tangent.Normalize();

                float slideStep = step * 0.90f;
                if (!TryFindBlockingHit(transform.position + Vector3.up * 0.95f, radius, tangent, slideStep + 0.28f, out _))
                {
                    Vector3 slideVec = tangent * slideStep;
                    transform.position += slideVec;
                    detourDir = tangent;
                    detourTimer = Mathf.Max(detourTimer, 0.75f);
                    return (moved + slideVec).normalized;
                }
            }

            steerSideSign = -steerSideSign;
            if (state == GuardianState.Patrol) PickNextPatrolPoint();
            return moved.sqrMagnitude > 0.0001f ? moved.normalized : Vector3.zero;
        }

        transform.position += moveDir * step;
        return moveDir;
    }

    private Vector3 FindClearestDetourDirection(Vector3 origin, float radius, Vector3 desiredDir, float checkDist, bool forceWide)
    {
        float[] baseAngles = forceWide
            ? new[] { 68f, 96f, 126f, 42f, 152f }
            : new[] { 32f, 60f, 88f, 116f, 144f };

        Vector3 bestDir = Vector3.zero;
        float bestScore = -999f;

        for (int i = 0; i < baseAngles.Length; i++)
        {
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                int sign = (sideIdx == 0) ? steerSideSign : -steerSideSign;
                float ang = baseAngles[i] * sign;
                Vector3 cand = Quaternion.Euler(0f, ang, 0f) * desiredDir;
                cand.y = 0f;
                cand.Normalize();

                bool hit = TryFindBlockingHit(origin, radius, cand, checkDist, out RaycastHit rh);
                float clearance = hit ? rh.distance : checkDist + 1.5f;
                if (clearance < 0.85f) continue;

                float align = Vector3.Dot(cand, desiredDir);
                float sideBias = (sign == steerSideSign) ? 0.24f : 0f;
                float score = clearance * 1.35f + align * 1.10f + sideBias;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = cand;
                }
            }
        }
        return bestDir;
    }

    private bool TryFindBlockingHit(Vector3 origin, float radius, Vector3 dir, float dist, out RaycastHit closestHit)
    {
        closestHit = default;
        int count = Physics.SphereCastNonAlloc(origin, radius, dir, sharedHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            var h = sharedHits[i];
            if (h.collider == null) continue;
            if (h.collider.transform.root == transform.root) continue;
            if (h.collider.GetComponentInParent<GoblinWildAI>() != null) continue;
            if (h.collider.GetComponentInParent<VillageGuardianGolem>() != null) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.normal.y >= 0.68f && GoblinWildAI.IsWalkableGroundCollider(h.collider)) continue;

            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                closestHit = h;
                found = true;
            }
        }
        return found;
    }

    private void ResolveObstaclePenetration()
    {
        if (bodyCol == null) return;
        Vector3 center = transform.position + Vector3.up * 1.15f;
        int count = Physics.OverlapSphereNonAlloc(center, 0.78f, sharedCols, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var c = sharedCols[i];
            if (c == null || c.transform.root == transform.root) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<GoblinWildAI>() != null) continue;
            if (c.GetComponentInParent<GoblinRavagerAI>() != null) continue;
            if (c.GetComponentInParent<VillageGuardianGolem>() != null) continue;
            if (GoblinWildAI.IsWalkableGroundCollider(c)) continue;

            if (Physics.ComputePenetration(
                bodyCol, transform.position, transform.rotation,
                c, c.transform.position, c.transform.rotation,
                out Vector3 pushDir, out float pushDist))
            {
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude > 0.0001f)
                {
                    transform.position += pushDir.normalized * (pushDist + 0.04f);
                    if (state == GuardianState.Patrol && pushDist > 0.12f)
                        PickNextPatrolPoint();
                }
            }
        }
    }

    private void SnapToWalkableGround(bool instant)
    {
        float gy = EldaraGoblinRaidDirector.SampleSafeGroundY(transform.position.x, transform.position.z);
        Vector3 p = transform.position;
        p.y = instant ? gy : Mathf.Lerp(p.y, gy, Mathf.Clamp01(Time.deltaTime * 14f));
        transform.position = p;
    }

    private void UpdateAnimation(float dt)
    {
        breathPhase += dt * 2.2f;
        if (currentSpeed > 0.05f) gaitPhase += dt * currentSpeed * 2.4f;

        float speedNorm = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, walkSpeed));
        float legSwing = Mathf.Sin(gaitPhase) * 28f * Mathf.Min(1.3f, speedNorm);
        if (legLPivot != null) legLPivot.localRotation = Quaternion.Euler( legSwing, 0f, 0f);
        if (legRPivot != null) legRPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);

        float armSwing = Mathf.Sin(gaitPhase) * 20f * Mathf.Min(1.2f, speedNorm);
        float attackAngle = 0f;
        if (swingTimer > 0f)
        {
            float u = 1f - (swingTimer / 0.44f);
            attackAngle = u < 0.35f ? Mathf.Lerp(0f, -115f, u / 0.35f) : Mathf.Lerp(-115f, 35f, (u - 0.35f) / 0.65f);
        }

        if (armLPivot != null)
            armLPivot.localRotation = Quaternion.Euler(swingTimer > 0f ? attackAngle : -armSwing, 0f, 5f);
        if (armRPivot != null)
            armRPivot.localRotation = Quaternion.Euler(swingTimer > 0f ? attackAngle : armSwing, 0f, -5f);

        if (torsoPivot != null)
        {
            float bob = Mathf.Abs(Mathf.Sin(gaitPhase)) * 0.045f * Mathf.Min(1.2f, speedNorm);
            torsoPivot.localPosition = new Vector3(0f, 1.38f + bob, 0f);
        }
        if (headPivot != null)
            headPivot.localRotation = Quaternion.Euler(Mathf.Sin(breathPhase) * 2.5f, Mathf.Sin(breathPhase * 0.45f) * 5f, 0f);
    }

    private void ApplyFlashTint(Color col)
    {
        if (bodyRenderers == null || flashMpb == null) return;
        flashMpb.SetColor(PropBaseColor, col);
        for (int i = 0; i < bodyRenderers.Length; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].SetPropertyBlock(flashMpb);
    }

    private void ClearFlashTint()
    {
        if (bodyRenderers == null) return;
        for (int i = 0; i < bodyRenderers.Length; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].SetPropertyBlock(null);
    }

    private void BuildVisualModel()
    {
        var vr = new GameObject("Visual");
        vr.transform.SetParent(transform, false);
        visualRoot = vr.transform;

        Material ironMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.76f, 0.78f, 0.80f), 0.56f, 0.62f);
        Material plateMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.46f, 0.50f, 0.56f), 0.64f, 0.72f);
        Material goldMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.84f, 0.66f, 0.24f), 0.70f, 0.78f);
        Material vineMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.20f, 0.54f, 0.22f), 0.18f, 0.0f);
        Material stoneMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.32f, 0.34f, 0.38f), 0.22f, 0.15f);

        Material runeMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.86f, 1.00f), 0.85f, 0.2f);
        runeMat.EnableKeyword("_EMISSION");
        if (runeMat.HasProperty("_EmissionColor"))
            runeMat.SetColor("_EmissionColor", new Color(0.24f, 0.86f, 1.00f) * 2.2f);

        Material eyeMat = EldaraGameplayFx.CreateLitMaterial(new Color(1.00f, 0.76f, 0.22f), 0.85f, 0.1f);
        eyeMat.EnableKeyword("_EMISSION");
        if (eyeMat.HasProperty("_EmissionColor"))
            eyeMat.SetColor("_EmissionColor", new Color(1.00f, 0.72f, 0.18f) * 2.4f);

        var rList = new List<Renderer>(22);

        Transform Part(string n, PrimitiveType t, Transform p, Vector3 lp, Vector3 ls, Material m, Vector3 le = default, bool castShadow = true)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = n;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = Quaternion.Euler(le);
            g.transform.localScale = ls;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = castShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            rList.Add(r);
            return g.transform;
        }

        // 1. Torso & Pinggang Baja Kokoh
        var tGo = new GameObject("TorsoPivot");
        tGo.transform.SetParent(visualRoot, false);
        tGo.transform.localPosition = new Vector3(0f, 1.38f, 0f);
        torsoPivot = tGo.transform;

        Part("Pelvis", PrimitiveType.Cube, torsoPivot, new Vector3(0f, -0.34f, 0f), new Vector3(0.56f, 0.28f, 0.34f), plateMat);
        Part("WaistBelt", PrimitiveType.Cube, torsoPivot, new Vector3(0f, -0.18f, 0f), new Vector3(0.60f, 0.12f, 0.38f), goldMat, castShadow: false);
        Part("ChestMain", PrimitiveType.Cube, torsoPivot, new Vector3(0f, 0.22f, 0f), new Vector3(1.04f, 0.68f, 0.56f), ironMat);
        Part("ChestArmorPlate", PrimitiveType.Cube, torsoPivot, new Vector3(0f, 0.24f, 0.04f), new Vector3(0.88f, 0.50f, 0.56f), plateMat, castShadow: false);
        Part("CoreRuneRim", PrimitiveType.Cylinder, torsoPivot, new Vector3(0f, 0.24f, 0.31f), new Vector3(0.24f, 0.03f, 0.24f), goldMat, new Vector3(90f, 0f, 0f), castShadow: false);
        Part("CoreRuneOrb", PrimitiveType.Sphere, torsoPivot, new Vector3(0f, 0.24f, 0.33f), new Vector3(0.16f, 0.16f, 0.08f), runeMat, castShadow: false);

        // Pelindung Bahu + Sulur Tanaman Khas Iron Golem
        Part("PauldronL", PrimitiveType.Cube, torsoPivot, new Vector3(-0.60f, 0.45f, 0f), new Vector3(0.36f, 0.30f, 0.46f), plateMat, new Vector3(0f, 0f, 12f));
        Part("PauldronR", PrimitiveType.Cube, torsoPivot, new Vector3( 0.60f, 0.45f, 0f), new Vector3(0.36f, 0.30f, 0.46f), plateMat, new Vector3(0f, 0f, -12f));
        Part("VineChest", PrimitiveType.Cube, torsoPivot, new Vector3(-0.22f, 0.24f, 0.30f), new Vector3(0.16f, 0.44f, 0.06f), vineMat, new Vector3(0f, 0f, 22f), castShadow: false);
        Part("VineShoulderL", PrimitiveType.Sphere, torsoPivot, new Vector3(-0.62f, 0.56f, 0.10f), new Vector3(0.24f, 0.16f, 0.24f), vineMat, castShadow: false);

        // 2. Kepala & Hidung Ikonik Iron Golem
        var hGo = new GameObject("HeadPivot");
        hGo.transform.SetParent(torsoPivot, false);
        hGo.transform.localPosition = new Vector3(0f, 0.62f, 0.04f);
        headPivot = hGo.transform;

        Part("HeadBlock", PrimitiveType.Cube, headPivot, new Vector3(0f, 0.22f, 0f), new Vector3(0.46f, 0.50f, 0.44f), ironMat);
        Part("BrowRidge", PrimitiveType.Cube, headPivot, new Vector3(0f, 0.36f, 0.03f), new Vector3(0.50f, 0.14f, 0.46f), plateMat, castShadow: false);
        Part("CrestGold", PrimitiveType.Cube, headPivot, new Vector3(0f, 0.49f, -0.02f), new Vector3(0.14f, 0.12f, 0.44f), goldMat, castShadow: false);
        Part("GolemNose", PrimitiveType.Cube, headPivot, new Vector3(0f, 0.16f, 0.25f), new Vector3(0.13f, 0.20f, 0.11f), stoneMat, castShadow: false);
        Part("EyeL", PrimitiveType.Cube, headPivot, new Vector3(-0.12f, 0.27f, 0.225f), new Vector3(0.09f, 0.065f, 0.03f), eyeMat, castShadow: false);
        Part("EyeR", PrimitiveType.Cube, headPivot, new Vector3( 0.12f, 0.27f, 0.225f), new Vector3(0.09f, 0.065f, 0.03f), eyeMat, castShadow: false);

        // 3. Lengan Kekar
        Transform BuildArm(string name, float side)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(torsoPivot, false);
            pivot.localPosition = new Vector3(side * 0.65f, 0.44f, 0f);
            Part("UpperArm", PrimitiveType.Cube, pivot, new Vector3(side * 0.04f, -0.34f, 0f), new Vector3(0.26f, 0.64f, 0.28f), ironMat);
            Part("ForearmGauntlet", PrimitiveType.Cube, pivot, new Vector3(side * 0.04f, -0.88f, 0.03f), new Vector3(0.32f, 0.60f, 0.34f), plateMat);
            Part("FistGoldBand", PrimitiveType.Cube, pivot, new Vector3(side * 0.04f, -1.08f, 0.03f), new Vector3(0.34f, 0.12f, 0.36f), goldMat, castShadow: false);
            return pivot;
        }
        armLPivot = BuildArm("ArmL", -1f);
        armRPivot = BuildArm("ArmR",  1f);

        // 4. Kaki Kokoh
        Transform BuildLeg(string name, float side)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(visualRoot, false);
            pivot.localPosition = new Vector3(side * 0.22f, 0.96f, 0f);
            Part("Thigh", PrimitiveType.Cube, pivot, new Vector3(0f, -0.26f, 0f), new Vector3(0.28f, 0.52f, 0.30f), ironMat);
            Part("Greave", PrimitiveType.Cube, pivot, new Vector3(0f, -0.72f, 0.02f), new Vector3(0.32f, 0.44f, 0.34f), plateMat);
            return pivot;
        }
        legLPivot = BuildLeg("LegL", -1f);
        legRPivot = BuildLeg("LegR",  1f);

        bodyRenderers = rList.ToArray();

        bodyCol = GetComponent<CapsuleCollider>();
        if (bodyCol == null) bodyCol = gameObject.AddComponent<CapsuleCollider>();
        bodyCol.center = new Vector3(0f, 1.22f, 0f);
        bodyCol.radius = 0.58f;
        bodyCol.height = 2.45f;
        bodyCol.direction = 1;
    }

    private void PlaySpatialClip(AudioClip clip, float vol)
    {
        if (fxSource != null && clip != null)
            fxSource.PlayOneShot(clip, vol);
    }

    private static AudioClip GetOrCreateSlamClip()
    {
        if (slamClip != null) return slamClip;
        const int sr = 22050;
        float dur = 0.42f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 38f, u) * t) * Mathf.Exp(-u * 6.5f);
            float clang = Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Exp(-u * 10f) * 0.35f;
            buf[i] = Mathf.Clamp((thud + clang) * 0.80f, -0.95f, 0.95f);
        }
        slamClip = AudioClip.Create("Eldara_GolemSlam", n, 1, sr, false);
        slamClip.SetData(buf, 0);
        return slamClip;
    }

    private static AudioClip GetOrCreateClangClip()
    {
        if (clangClip != null) return clangClip;
        const int sr = 22050;
        float dur = 0.55f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float ring = (Mathf.Sin(2f * Mathf.PI * 620f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 930f * t) * 0.35f) * Mathf.Exp(-u * 5.2f);
            buf[i] = Mathf.Clamp(ring * 0.65f, -0.95f, 0.95f);
        }
        clangClip = AudioClip.Create("Eldara_GolemClang", n, 1, sr, false);
        clangClip.SetData(buf, 0);
        return clangClip;
    }

    private static float SqrDistXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static float DistXZ(Vector3 a, Vector3 b) => Mathf.Sqrt(SqrDistXZ(a, b));
}
