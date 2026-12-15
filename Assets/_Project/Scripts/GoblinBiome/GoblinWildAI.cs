using UnityEngine;
using UnityEngine.SceneManagement;
using Eldara.AI.BehaviourTree;

/// <summary>
/// AI Tempur Open-World Goblin HD (bekerja 100% tanpa bergantung NavMesh!) untuk Bioma Goblin:
/// - Mendukung 4 peran: Warrior (jarak dekat), Scout (pengintai + panggil sekutu), Shaman (lempar bola racun jarak jauh), &amp; Raja Goblin (Boss 2 fase).
/// - Mengimplementasikan IDamageable sehingga Pedang, Kapak, Tombak, &amp; Panah Ki Wira dapat melukai &amp; memicu hitmarker + knockback.
/// - Otomatis tidur saat jauh (&gt; 135m) agar tetap 60+ FPS di seluruh dunia 1800m.
/// </summary>
public class GoblinWildAI : HostileMobBase, IDamageable
{
    public GoblinRole role = GoblinRole.Warrior;
    public int variantIndex = 0;
    public string displayName = "Prajurit Goblin";

    public float maxHealth = 55f;
    public float walkSpeed = 2.0f;
    public float chaseSpeed = 4.6f;
    public float attackRange = 2.2f;
    public float attackDamage = 9f;
    public float attackCooldown = 1.25f;
    public float detectRadius = 17f;
    public float maxChaseDistanceFromPlayer = 26f;
    public float leashRadius = 32f;

    private enum AIState { Patrol, Chase, Attack, Returning, Dead }
    private AIState state = AIState.Patrol;

    public override bool IsMobDead => state == AIState.Dead;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "PatrolCamp";
    private BTNode rootBT;
    private float frameDt;
    private Transform frameActiveTarget;
    private VillageGuardianGolem frameGuardianTarget;
    private bool frameTargetingGuardian;
    private Vector3 frameMoveDir;
    private float frameDesiredSpeed;

    public override void OnRestoredFromPeaceful()
    {
        if (state == AIState.Dead) return;
        state = AIState.Patrol;
        currentSpeed = 0f;
        knockbackVel = Vector3.zero;
        retreatIgnoreTimer = 0f;
        PickPatrolTarget();
    }

    private GoblinRigRefs rig;
    private Transform visualRigTr;
    private CapsuleCollider bodyCol;
    private Transform playerTr;
    private Health playerHealth;
    private MaterialPropertyBlock flashMpb;

    private float currentHealth;
    private Vector3 homePos;
    private Vector3 patrolTarget;
    private float stateTimer;
    private float nextAttackTime;
    private float hitFlashTimer;
    private float swingAnimTimer;
    private float deathTimer;
    private float gaitPhase;
    private float breathPhase;
    private bool enragedBoss;
    private bool isDormant;
    private float dormantCheckTimer;
    private float currentSpeed;
    private float retreatIgnoreTimer;
    private Vector3 knockbackVel;
    private bool isVillageRaider;
    private Vector3 raidTargetCenter;
    private VillageGuardianGolem targetGuardian;
    private float guardianAggroTimer;
    private int steerSideSign = 1;
    private float steerLockTimer;
    private Vector3 detourDir;
    private float detourTimer;
    private float stuckTimer;
    private Vector3 stuckAnchorPos;
    private Vector3 lastMoveDir;
    private float visualPopY;
    private float visualPopVel;
    private float groundRefreshTimer;
    private bool hitObstacleRecently;
    private static float lastCreativeHitToastTime = -20f;

    public static string GetGoblinKingDefeatedKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id : "default";
        return $"Eldara_GoblinKingDefeated_{wid}";
    }

    public static bool IsGoblinKingDefeated() => PlayerPrefs.GetInt(GetGoblinKingDefeatedKey(), 0) == 1;

    public static void MarkGoblinKingDefeated()
    {
        PlayerPrefs.SetInt(GetGoblinKingDefeatedKey(), 1);
        PlayerPrefs.Save();
    }

    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly RaycastHit[] sharedHits = new RaycastHit[16];
    private static readonly Collider[] sharedCols = new Collider[16];

    public void Configure(GoblinRole r, int variant, string customName = null)
    {
        role = r;
        variantIndex = Mathf.Abs(variant);
        ApplyRoleDefaults(customName);
        RebuildVisualRig();
    }

    private void ApplyRoleDefaults(string customName)
    {
        switch (role)
        {
            case GoblinRole.King:
                displayName = string.IsNullOrEmpty(customName) ? "Raja Goblin" : customName;
                maxHealth = 280f; walkSpeed = 1.9f; chaseSpeed = 4.2f; attackRange = 3.2f; attackDamage = 18f; attackCooldown = 1.45f; detectRadius = 22f; maxChaseDistanceFromPlayer = 32f; leashRadius = 42f;
                break;
            case GoblinRole.Shaman:
                displayName = string.IsNullOrEmpty(customName) ? "Dukun Racun Goblin" : customName;
                maxHealth = 48f; walkSpeed = 1.9f; chaseSpeed = 3.8f; attackRange = 13.5f; attackDamage = 10f; attackCooldown = 2.15f; detectRadius = 19f; maxChaseDistanceFromPlayer = 26f; leashRadius = 32f;
                break;
            case GoblinRole.Archer:
                displayName = string.IsNullOrEmpty(customName) ? "Pemanah Goblin" : customName;
                maxHealth = 46f; walkSpeed = 2.2f; chaseSpeed = 4.5f; attackRange = 17.5f; attackDamage = 9f; attackCooldown = 1.85f; detectRadius = 22f; maxChaseDistanceFromPlayer = 30f; leashRadius = 36f;
                break;
            case GoblinRole.Scout:
                displayName = string.IsNullOrEmpty(customName) ? "Pengintai Goblin" : customName;
                maxHealth = 42f; walkSpeed = 2.4f; chaseSpeed = 5.2f; attackRange = 2.3f; attackDamage = 7f; attackCooldown = 1.05f; detectRadius = 20f; maxChaseDistanceFromPlayer = 26f; leashRadius = 32f;
                break;
            default:
                displayName = string.IsNullOrEmpty(customName) ? "Prajurit Goblin" : customName;
                maxHealth = 60f; walkSpeed = 2.0f; chaseSpeed = 4.6f; attackRange = 2.3f; attackDamage = 10f; attackCooldown = 1.25f; detectRadius = 17f; maxChaseDistanceFromPlayer = 25f; leashRadius = 32f;
                break;
        }
        currentHealth = maxHealth;
    }

    private void Awake()
    {
        if (currentHealth <= 0f) ApplyRoleDefaults(displayName);
        flashMpb = new MaterialPropertyBlock();
        breathPhase = Random.Range(0f, Mathf.PI * 2f);
        EnsureVisualRig();
    }

    private void Start()
    {
        homePos = transform.position;
        SnapToGround(instant: true);
        homePos = transform.position;
        steerSideSign = (variantIndex % 2 == 0) ? 1 : -1;
        PickPatrolTarget();
        FindPlayer();
    }

    public void RebuildVisualRig()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i);
            if (ch.name == "VisualRig")
            {
                if (Application.isPlaying) Destroy(ch.gameObject);
                else DestroyImmediate(ch.gameObject);
            }
        }
        rig = null;
        EnsureVisualRig();
    }

    private void EnsureVisualRig()
    {
        if (rig != null) return;
        var existing = transform.Find("VisualRig");
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }

        var rigGo = new GameObject("VisualRig");
        rigGo.transform.SetParent(transform, false);
        visualRigTr = rigGo.transform;
        rig = GoblinMeshBuilder.BuildGoblinRig(role, variantIndex, rigGo.transform);

        bodyCol = GetComponent<CapsuleCollider>();
        if (bodyCol == null) bodyCol = gameObject.AddComponent<CapsuleCollider>();
        bodyCol.center = rig.colliderCenter;
        bodyCol.radius = rig.colliderRadius;
        bodyCol.height = rig.colliderHeight;
        bodyCol.direction = 1;
    }

    private void FindPlayer()
    {
        if (playerTr != null && playerHealth != null) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTr = pc.transform;
            }
            else
            {
                var pObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pObj != null) playerTr = pObj.transform;
            }
        }

        if (playerTr != null && playerHealth == null)
        {
            playerHealth = playerTr.GetComponent<Health>()
                ?? playerTr.GetComponentInChildren<Health>()
                ?? playerTr.GetComponentInParent<Health>()
                ?? FindFirstObjectByType<Health>();
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerTr == null || playerHealth == null) FindPlayer();

        // Tidur jarak jauh agar ratusan objek tetap 60+ FPS
        if (playerTr != null && state != AIState.Dead)
        {
            dormantCheckTimer -= dt;
            if (isDormant)
            {
                if (dormantCheckTimer > 0f) return;
                dormantCheckTimer = 0.65f;
                if ((transform.position - playerTr.position).sqrMagnitude > 120f * 120f) return;
                isDormant = false;
                if (visualRigTr != null) visualRigTr.gameObject.SetActive(true);
                SnapToGround(instant: true);
            }
            else if (dormantCheckTimer <= 0f)
            {
                dormantCheckTimer = 0.75f;
                if ((transform.position - playerTr.position).sqrMagnitude > 138f * 138f)
                {
                    isDormant = true;
                    currentSpeed = 0f;
                    if (visualRigTr != null) visualRigTr.gameObject.SetActive(false);
                    return;
                }
            }
        }

        UpdateHitFlash(dt);
        if (swingAnimTimer > 0f) swingAnimTimer = Mathf.Max(0f, swingAnimTimer - dt);
        if (retreatIgnoreTimer > 0f) retreatIgnoreTimer = Mathf.Max(0f, retreatIgnoreTimer - dt);
        if (steerLockTimer > 0f) steerLockTimer = Mathf.Max(0f, steerLockTimer - dt);
        if (detourTimer > 0f) detourTimer = Mathf.Max(0f, detourTimer - dt);
        if (guardianAggroTimer > 0f) guardianAggroTimer = Mathf.Max(0f, guardianAggroTimer - dt);
        if (groundRefreshTimer > 0f) groundRefreshTimer = Mathf.Max(0f, groundRefreshTimer - dt);
        UpdateVisualPop(dt);

        if (state == AIState.Dead)
        {
            deathTimer += dt;
            float t = Mathf.Clamp01(deathTimer / 0.48f);
            if (visualRigTr != null)
                visualRigTr.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -88f, t * t), 0f, 0f);
            if (deathTimer >= 2.2f) Destroy(gameObject);
            return;
        }

        // Terapkan knockback halus & aman terhadap tembok/pohon (tidak menembus obstacle)
        if (knockbackVel.sqrMagnitude > 0.01f)
        {
            Vector3 kbHoriz = new Vector3(knockbackVel.x, 0f, knockbackVel.z);
            float kbSpeed = kbHoriz.magnitude;
            if (kbSpeed > 0.01f)
                MoveSmoothWithAvoidance(kbHoriz / kbSpeed, kbSpeed, dt, allowWallSlide: true);
            knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, dt * 8f);
        }

        if (targetGuardian != null && (!targetGuardian.IsAlive || guardianAggroTimer <= 0f))
            targetGuardian = null;

        bool ignorePlayer = ShouldIgnorePlayer;
        float distPlayer = playerTr != null ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        float distHome   = Vector3.Distance(transform.position, homePos);
        float playerDistFromHome = playerTr != null ? Vector3.Distance(playerTr.position, homePos) : 999f;
        bool playerAlive = playerTr != null && (playerHealth == null || playerHealth.Current > 0f) && !ignorePlayer;

        // Pilih target aktif: pemain atau Golem Penjaga Desa (bila memukul Goblin atau lebih dekat saat Raid)
        Transform activeTarget = null;
        float activeDist = 999f;
        bool targetingGuardian = false;

        if (targetGuardian != null && targetGuardian.IsAlive)
        {
            float dG = Vector3.Distance(transform.position, targetGuardian.transform.position);
            if (!playerAlive || dG <= distPlayer + 3.5f)
            {
                activeTarget = targetGuardian.transform;
                activeDist = dG;
                targetingGuardian = true;
            }
        }

        if (activeTarget == null && playerAlive)
        {
            activeTarget = playerTr;
            activeDist = distPlayer;
        }

        // Jika dalam mode Raid & tidak menyerang pemain (mis. Creative), cari Golem terdekat agar tetap terjadi pertahanan desa
        if (isVillageRaider && activeTarget == null && !EldaraWorldStore.IsPeacefulMode)
        {
            var g = FindNearestGuardian(24f);
            if (g != null)
            {
                targetGuardian = g;
                guardianAggroTimer = 6f;
                activeTarget = g.transform;
                activeDist = Vector3.Distance(transform.position, g.transform.position);
                targetingGuardian = true;
            }
        }

        Vector3 moveDir = Vector3.zero;
        float desiredSpeed = 0f;

        if (isVillageRaider)
        {
            if (EldaraWorldStore.IsPeacefulMode)
            {
                state = AIState.Patrol;
                Vector3 toCamp = homePos - transform.position;
                toCamp.y = 0f;
                if (toCamp.sqrMagnitude > 4f)
                {
                    moveDir = toCamp.normalized;
                    desiredSpeed = walkSpeed;
                }
            }
            else if (activeTarget != null && activeDist <= detectRadius)
            {
                state = AIState.Chase;
            }
            else
            {
                // Pasukan penyerbu Hari ke-8 selalu merangsek masuk ke Alun-Alun Desa!
                state = AIState.Patrol;
                Vector3 toPlaza = raidTargetCenter - transform.position;
                toPlaza.y = 0f;
                if (toPlaza.sqrMagnitude > 6.5f)
                {
                    moveDir = toPlaza.normalized;
                    desiredSpeed = chaseSpeed * 0.88f;
                }
            }
        }
        // Status Returning: Goblin sudah melewati batas jarak kejar -> lari balik ke pos asal tanpa mengejar pemain!
        else if (state == AIState.Returning)
        {
            Vector3 toHome = homePos - transform.position;
            toHome.y = 0f;
            if (toHome.sqrMagnitude < 3.2f * 3.2f)
            {
                state = AIState.Patrol;
                PickPatrolTarget();
                // Pulihkan sedikit HP jika kembali ke markas dengan selamat
                currentHealth = Mathf.Min(maxHealth, currentHealth + maxHealth * 0.20f);
            }
            else
            {
                moveDir = toHome.normalized;
                desiredSpeed = chaseSpeed * 0.92f;
            }
        }
        else
        {
            bool targetWithinLeash = targetingGuardian || (playerDistFromHome <= leashRadius + 10f);
            bool exceededLeash = distHome > leashRadius || !targetWithinLeash;
            bool escapedTarget = activeDist > maxChaseDistanceFromPlayer;

            if (state == AIState.Chase || state == AIState.Attack)
            {
                if (activeTarget == null || exceededLeash || escapedTarget)
                {
                    BeginReturnToPost();
                }
            }
            else if (state == AIState.Patrol)
            {
                if (activeTarget != null && retreatIgnoreTimer <= 0f &&
                    activeDist <= detectRadius && distHome <= leashRadius && targetWithinLeash)
                {
                    state = AIState.Chase;
                    if (!targetingGuardian && (role == GoblinRole.Scout || role == GoblinRole.King))
                        AlertNearbyGoblins(activeTarget.position);
                }
            }
        }

        frameDt = dt;
        frameActiveTarget = activeTarget;
        frameGuardianTarget = targetingGuardian ? targetGuardian : null;
        frameTargetingGuardian = targetingGuardian;
        frameMoveDir = moveDir;
        frameDesiredSpeed = desiredSpeed;

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        moveDir = frameMoveDir;
        desiredSpeed = frameDesiredSpeed;

        bool movedThisFrame = knockbackVel.sqrMagnitude > 0.05f;
        currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, dt * 10f);
        if (currentSpeed > 0.04f && moveDir.sqrMagnitude > 0.01f)
        {
            movedThisFrame = true;
            Vector3 actualDir = MoveSmoothWithAvoidance(moveDir, currentSpeed, dt, allowWallSlide: true);
            if (actualDir.sqrMagnitude > 0.01f && (state == AIState.Patrol || state == AIState.Returning || detourTimer > 0.05f))
            {
                lastMoveDir = Vector3.Slerp(lastMoveDir.sqrMagnitude > 0.01f ? lastMoveDir : actualDir, actualDir, dt * 8f);
                if (lastMoveDir.sqrMagnitude > 0.01f)
                {
                    Quaternion goal = Quaternion.LookRotation(lastMoveDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 260f * dt);
                }
            }
            else if (actualDir.sqrMagnitude < 0.001f && !isVillageRaider && state == AIState.Patrol)
            {
                PickPatrolTarget();
            }
        }

        if (hitObstacleRecently || knockbackVel.sqrMagnitude > 0.25f)
        {
            ResolveObstaclePenetration();
            hitObstacleRecently = false;
        }

        if (movedThisFrame || groundRefreshTimer <= 0f)
        {
            if (!movedThisFrame) groundRefreshTimer = 0.45f;
            SnapToGround(instant: false);
        }
        UpdateAnimation(dt);
    }

    /// <summary>
    /// Membangun Behaviour Tree untuk Pasukan Goblin &amp; Raja Goblin (Level 3 - Bioma Goblin &amp; Raid Desa):
    /// Prioritas 1: Kembali ke markas saat state Returning
    /// Prioritas 2: Serangan Sihir Tongkat Raja Goblin (saat berada di Bioma Goblin)
    /// Prioritas 3: Serangan Racun Jarak Jauh Dukun Goblin (Shaman)
    /// Prioritas 4: Pengejaran &amp; Serangan Jarak Dekat (Warrior / Scout / Raid)
    /// Prioritas 5: Patroli mengelilingi markas / Bioma Goblin
    /// </summary>
    private void BuildBehaviourTree()
    {
        var returningSeq = new BTSequence(
            new BTCondition(() => state == AIState.Returning),
            new BTAction(() =>
            {
                currentActiveBranch = "ReturnToCamp";
                return NodeState.RUNNING;
            })
        );

        var kingMagicSeq = new BTSequence(
            new BTCondition(() => (state == AIState.Chase || state == AIState.Attack) && frameActiveTarget != null && IsKingMagicMode()),
            new BTAction(() =>
            {
                currentActiveBranch = enragedBoss ? "KingMagic_Phase2FanSpread" : "KingMagic_StaffBolt";
                ExecuteRangedCombat(18.5f, 5.8f);
                return NodeState.RUNNING;
            })
        );

        var shamanRangedSeq = new BTSequence(
            new BTCondition(() => (state == AIState.Chase || state == AIState.Attack) && frameActiveTarget != null && role == GoblinRole.Shaman),
            new BTAction(() =>
            {
                currentActiveBranch = "Shaman_PoisonBolt";
                ExecuteRangedCombat(attackRange, 6.2f);
                return NodeState.RUNNING;
            })
        );

        var meleeCombatSeq = new BTSequence(
            new BTCondition(() => (state == AIState.Chase || state == AIState.Attack) && frameActiveTarget != null),
            new BTAction(() =>
            {
                currentActiveBranch = isVillageRaider ? "VillageRaid_Melee" : "MeleeChaseAndStrike";
                Vector3 toP = frameActiveTarget.position - transform.position;
                toP.y = 0f;
                float dist = toP.magnitude;
                if (dist > 0.05f)
                {
                    Quaternion goal = Quaternion.LookRotation(toP / dist, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 320f * frameDt);
                }
                if (dist > attackRange * 0.72f)
                {
                    frameMoveDir = toP / Mathf.Max(0.1f, dist);
                    frameDesiredSpeed = chaseSpeed;
                }
                if (dist <= attackRange + 0.25f && Time.time >= nextAttackTime)
                    PerformAttack(frameActiveTarget, frameGuardianTarget);
                return NodeState.RUNNING;
            })
        );

        var patrolAct = new BTAction(() =>
        {
            currentActiveBranch = "PatrolCamp";
            if (!isVillageRaider && state == AIState.Patrol)
            {
                Vector3 toP = patrolTarget - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude < 1.2f)
                {
                    stateTimer -= frameDt;
                    if (stateTimer <= 0f) PickPatrolTarget();
                }
                else
                {
                    frameMoveDir = toP.normalized;
                    frameDesiredSpeed = walkSpeed;
                }
            }
            return NodeState.RUNNING;
        });

        rootBT = new BTSelector(returningSeq, kingMagicSeq, shamanRangedSeq, meleeCombatSeq, patrolAct);
    }

    private void ExecuteRangedCombat(float effectiveRange, float minKeepDist)
    {
        Vector3 toP = frameActiveTarget.position - transform.position;
        toP.y = 0f;
        float dist = toP.magnitude;
        if (dist > 0.05f)
        {
            Quaternion goal = Quaternion.LookRotation(toP / dist, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 320f * frameDt);
        }
        if (dist < minKeepDist)
        {
            frameMoveDir = -(toP / Mathf.Max(0.1f, dist));
            frameDesiredSpeed = chaseSpeed * 0.85f;
        }
        else if (dist > effectiveRange * 0.82f)
        {
            frameMoveDir = toP / Mathf.Max(0.1f, dist);
            frameDesiredSpeed = chaseSpeed;
        }
        if (dist <= effectiveRange && Time.time >= nextAttackTime)
            PerformAttack(frameActiveTarget, frameGuardianTarget);
    }

    private bool IsKingMagicMode()
    {
        if (role != GoblinRole.King || isVillageRaider) return false;
        return Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(transform.position.x, transform.position.z)
               == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome;
    }

    private Vector3 GetKingStaffOrigin()
    {
        if (rig != null && rig.armR != null)
        {
            Transform tip = rig.armR.Find("KingStaffTip");
            if (tip != null) return tip.position;
            return rig.armR.position + transform.forward * 0.85f + Vector3.up * 0.35f;
        }
        return transform.position + Vector3.up * 2.15f + transform.forward * 0.95f;
    }

    private void CastKingStaffMagic(Vector3 targetPt)
    {
        Vector3 origin = GetKingStaffOrigin();
        Vector3 baseDir = (targetPt - origin).normalized;
        float dmg = enragedBoss ? attackDamage * 1.22f : attackDamage;

        // Efek ledakan sihir ungu-merah di ujung tongkat Raja Goblin
        EldaraGameplayFx.SpawnBurst(origin,
            new Color(0.96f, 0.22f, 0.88f), new Color(1.00f, 0.45f, 0.20f), 14, 3.0f, 0.09f, 0.48f);

        if (enragedBoss)
        {
            // Fase 2 (HP <= 50%): 3 proyektil sihir menyebar seperti kipas dari ujung tongkat!
            float[] spreads = { -14f, 0f, 14f };
            for (int i = 0; i < spreads.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, spreads[i], 0f) * baseDir;
                GoblinKingMagicBolt.Spawn(origin, d, dmg * 0.85f, transform);
            }
        }
        else
        {
            GoblinKingMagicBolt.Spawn(origin, baseDir, dmg, transform);
        }
    }

    private void PerformAttack(Transform activeTarget, VillageGuardianGolem guardianTarget)
    {
        nextAttackTime = Time.time + (enragedBoss ? attackCooldown * 0.72f : attackCooldown);
        swingAnimTimer = 0.36f;

        if (guardianTarget != null && guardianTarget.IsAlive)
        {
            if (IsKingMagicMode())
            {
                CastKingStaffMagic(guardianTarget.transform.position + Vector3.up * 1.35f);
                return;
            }
            if (role == GoblinRole.Shaman)
            {
                Vector3 origin = transform.position + Vector3.up * 1.25f + transform.forward * 0.45f;
                Vector3 targetPt = guardianTarget.transform.position + Vector3.up * 1.35f;
                GoblinPoisonBolt.Spawn(origin, (targetPt - origin).normalized, attackDamage, transform);
                EldaraGameplayFx.SpawnBurst(origin, new Color(0.22f, 1.00f, 0.48f), new Color(0.10f, 0.55f, 0.22f), 8, 2.2f, 0.07f, 0.4f);
                return;
            }
            if (role == GoblinRole.Archer)
            {
                Vector3 origin = transform.position + Vector3.up * 1.22f + transform.forward * 0.48f;
                Vector3 targetPt = guardianTarget.transform.position + Vector3.up * 1.40f;
                GoblinArrowProjectile.Spawn(origin, targetPt, attackDamage, transform);
                return;
            }

            Vector3 deltaG = guardianTarget.transform.position - transform.position;
            float dyG = Mathf.Abs(deltaG.y);
            deltaG.y = 0f;
            if (deltaG.magnitude <= attackRange + 1.25f && dyG <= 2.8f)
            {
                float dmg = enragedBoss ? attackDamage * 1.25f : attackDamage;
                guardianTarget.TakeGoblinDamage(dmg, transform.position);
                EldaraGameplayFx.SpawnBurst(guardianTarget.transform.position + Vector3.up * 1.25f,
                    new Color(0.95f, 0.35f, 0.22f), new Color(0.85f, 0.85f, 0.90f), 7, 2.2f, 0.07f, 0.35f);
            }
            return;
        }

        if (ShouldIgnorePlayer) return;

        if (IsKingMagicMode() && playerTr != null)
        {
            CastKingStaffMagic(playerTr.position + Vector3.up * 1.0f);
            return;
        }

        if (role == GoblinRole.Shaman && playerTr != null)
        {
            Vector3 origin = transform.position + Vector3.up * 1.25f + transform.forward * 0.45f;
            Vector3 targetPt = playerTr.position + Vector3.up * 1.0f;
            Vector3 dir = (targetPt - origin).normalized;
            GoblinPoisonBolt.Spawn(origin, dir, attackDamage, transform);
            EldaraGameplayFx.SpawnBurst(origin, new Color(0.22f, 1.00f, 0.48f), new Color(0.10f, 0.55f, 0.22f), 8, 2.2f, 0.07f, 0.4f);
            return;
        }
        if (role == GoblinRole.Archer && playerTr != null)
        {
            Vector3 origin = transform.position + Vector3.up * 1.22f + transform.forward * 0.48f;
            Vector3 targetPt = playerTr.position + Vector3.up * 1.08f;
            GoblinArrowProjectile.Spawn(origin, targetPt, attackDamage, transform);
            return;
        }

        if (playerTr == null || playerHealth == null) FindPlayer();
        if (playerHealth != null && playerTr != null)
        {
            Vector3 delta = playerTr.position - transform.position;
            float dy = Mathf.Abs(delta.y);
            delta.y = 0f;
            float horizDist = delta.magnitude;
            if (horizDist <= attackRange + 1.05f && dy <= 2.6f)
            {
                float dmg = enragedBoss ? attackDamage * 1.25f : attackDamage;
                ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 1.0f, dmg, isPoison: false);
            }
        }
    }

    public static void ApplyDamageToPlayer(Health targetHealth, Vector3 hitPos, float dmg, bool isPoison)
    {
        if (targetHealth == null || targetHealth.IsDead || dmg <= 0f) return;

        if (EldaraWorldStore.IsCreativeMode && targetHealth.GetComponentInParent<PlayerController>() != null)
        {
            if (Time.unscaledTime - lastCreativeHitToastTime > 10f)
            {
                lastCreativeHitToastTime = Time.unscaledTime;
                InventoryUI.ShowToast("<color=#FFD166>Mode Kreatif aktif (HP kebal serangan)!</color> Ketik <color=#9AE6FF>/gamemode survival</color> agar HP berkurang.");
            }
            EldaraGameplayFx.SpawnBurst(hitPos,
                new Color(0.55f, 0.85f, 1.00f), new Color(1.00f, 0.88f, 0.45f), 6, 2.0f, 0.06f, 0.25f);
            return;
        }

        targetHealth.Damage(dmg);
        if (isPoison)
        {
            EldaraGameplayFx.SpawnBurst(hitPos,
                new Color(0.24f, 1.00f, 0.45f), new Color(0.10f, 0.45f, 0.18f), 10, 2.5f, 0.08f, 0.5f);
        }
        else
        {
            EldaraGameplayFx.SpawnBurst(hitPos,
                new Color(0.95f, 0.24f, 0.20f), new Color(1.00f, 0.72f, 0.24f), 8, 2.6f, 0.07f, 0.4f);
        }
    }

    private void BeginReturnToPost()
    {
        state = AIState.Returning;
        retreatIgnoreTimer = 4.5f;
        patrolTarget = homePos;
    }

    public void AlertFromAlly(Vector3 targetPos)
    {
        if (ShouldIgnorePlayer) return;
        if (state == AIState.Dead || state == AIState.Chase || state == AIState.Returning || retreatIgnoreTimer > 0f) return;
        if (Vector3.Distance(targetPos, homePos) > leashRadius) return;
        state = AIState.Chase;
        patrolTarget = targetPos;
    }

    private void AlertNearbyGoblins(Vector3 playerPos)
    {
        var all = FindObjectsByType<GoblinWildAI>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null || all[i] == this) continue;
            if ((all[i].transform.position - transform.position).sqrMagnitude <= 34f * 34f)
                all[i].AlertFromAlly(playerPos);
        }

        var bells = FindObjectsByType<AlarmBell>(FindObjectsSortMode.None);
        for (int i = 0; i < bells.Length; i++)
        {
            if (bells[i] != null && (bells[i].transform.position - transform.position).sqrMagnitude <= 28f * 28f)
                bells[i].Ring();
        }
    }

    public void TakeDamage(float amount) => TakeDamage(amount, null, null);

    public void TakeDamage(float amount, Vector3? attackerPos, VillageGuardianGolem attackerGuardian = null)
    {
        if (state == AIState.Dead || amount <= 0f) return;

        currentHealth -= amount;
        hitFlashTimer = 0.18f;
        ApplyFlashTint(new Color(1.0f, 0.36f, 0.32f, 1f));

        if (attackerGuardian != null && attackerGuardian.IsAlive)
        {
            targetGuardian = attackerGuardian;
            guardianAggroTimer = 7.5f;
            retreatIgnoreTimer = 0f;
            state = AIState.Chase;
        }
        else if (attackerPos.HasValue)
        {
            Vector3 away = transform.position - attackerPos.Value;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f)
                knockbackVel = away.normalized * (role == GoblinRole.King ? 2.4f : 5.2f);
        }
        else if (playerTr != null)
        {
            Vector3 away = transform.position - playerTr.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f)
                knockbackVel = away.normalized * (role == GoblinRole.King ? 2.4f : 5.2f);
            if (!ShouldIgnorePlayer && (isVillageRaider || Vector3.Distance(transform.position, homePos) <= leashRadius))
            {
                retreatIgnoreTimer = 0f;
                state = AIState.Chase;
            }
        }

        if (role == GoblinRole.King && !enragedBoss && currentHealth > 0f && currentHealth <= maxHealth * 0.50f)
        {
            enragedBoss = true;
            chaseSpeed *= 1.24f;
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.4f,
                new Color(1.00f, 0.24f, 0.18f), new Color(1.00f, 0.84f, 0.22f), 26, 4.4f, 0.12f, 0.8f);
            InventoryUI.ShowToast("<color=#FF6B5C>Raja Goblin murka!</color> Serangannya makin cepat dan ganas!");
            if (!ShouldIgnorePlayer && playerTr != null) AlertNearbyGoblins(playerTr.position);
        }

        if (currentHealth <= 0f) BeginDeath();
    }

    public void ApplyExternalKnockback(Vector3 horizontalImpulse, float visualPopHeight = 0f)
    {
        if (state == AIState.Dead) return;
        knockbackVel = new Vector3(horizontalImpulse.x, 0f, horizontalImpulse.z);
        if (visualPopHeight > 0.05f)
            visualPopVel = Mathf.Max(visualPopVel, Mathf.Sqrt(2f * 20f * visualPopHeight));
    }

    private void BeginDeath()
    {
        state = AIState.Dead;
        deathTimer = 0f;
        currentSpeed = 0f;
        if (bodyCol != null) bodyCol.enabled = false;

        float xp = role switch
        {
            GoblinRole.King   => 150f,
            GoblinRole.Shaman => 32f,
            GoblinRole.Archer => 28f,
            _                 => 24f
        };
        HotbarHUD.AddExperience(xp);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.9f,
            new Color(0.32f, 1.00f, 0.44f), new Color(0.96f, 0.90f, 0.34f), role == GoblinRole.King ? 28 : 12, 3.2f, 0.09f, 0.6f);

        if (role == GoblinRole.King && !isVillageRaider)
        {
            MarkGoblinKingDefeated();
            if (GameManager.Instance != null) GameManager.Instance.BossDefeated = true;
            QuestManager.Instance?.Report(QuestObjective.Type.Kill, "raja_goblin");
            InventoryUI.ShowToast("<color=#68FF8A>★ Raja Goblin Dikalahkan! Portal Rawa kini TERBUKA! ★</color> (+150 XP)");
        }

        bool allowLoot = EldaraWorldStore.ActiveWorld == null || EldaraWorldStore.ActiveWorld.mobLoot;
        if (allowLoot)
        {
            Vector3 dropPos = transform.position + Vector3.up * 0.65f;
            if (role == GoblinRole.King)
            {
                EldaraWorldDrop.Spawn("goblin_tooth", Random.Range(4, 7), dropPos, Random.insideUnitSphere);
                EldaraWorldDrop.Spawn("gold_ingot", Random.Range(2, 5), dropPos, Random.insideUnitSphere);
                EldaraWorldDrop.Spawn("relic_shard", Random.Range(2, 4), dropPos, Random.insideUnitSphere);
                if (isVillageRaider)
                    InventoryUI.ShowToast("<color=#68FF8A>Panglima Goblin Dikalahkan!</color> +150 XP & Harta Rampasan!");
            }
            else if (role == GoblinRole.Archer)
            {
                EldaraWorldDrop.Spawn("arrow", Random.Range(2, 5), dropPos, Random.insideUnitSphere);
                EldaraWorldDrop.Spawn("goblin_tooth", Random.Range(1, 3), dropPos, Random.insideUnitSphere);
                QuestManager.Instance?.Report(QuestObjective.Type.Kill, "goblin");
            }
            else if (role == GoblinRole.Shaman)
            {
                EldaraWorldDrop.Spawn("goblin_tooth", Random.Range(1, 3), dropPos, Random.insideUnitSphere);
                EldaraWorldDrop.Spawn(Random.value < 0.55f ? "rare_herb" : "crystal_ore", 1, dropPos, Random.insideUnitSphere);
                QuestManager.Instance?.Report(QuestObjective.Type.Kill, "goblin");
            }
            else
            {
                EldaraWorldDrop.Spawn("goblin_tooth", Random.Range(1, 3), dropPos, Random.insideUnitSphere);
                if (Random.value < 0.45f)
                    EldaraWorldDrop.Spawn(Random.value < 0.5f ? "iron_nugget" : "leather", Random.Range(1, 3), dropPos, Random.insideUnitSphere);
                QuestManager.Instance?.Report(QuestObjective.Type.Kill, "goblin");
            }
        }
    }

    private void PickPatrolTarget()
    {
        float r = Random.Range(3.5f, 11.5f);
        float a = Random.Range(0f, Mathf.PI * 2f);
        patrolTarget = homePos + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        stateTimer = Random.Range(1.8f, 4.2f);
    }

    private VillageGuardianGolem FindNearestGuardian(float maxRadius)
    {
        var mgr = VillageGuardianManager.Instance;
        if (mgr == null || mgr.Guardians == null) return null;
        var all = mgr.Guardians;
        VillageGuardianGolem best = null;
        float bestSq = maxRadius * maxRadius;
        for (int i = 0; i < all.Count; i++)
        {
            var g = all[i];
            if (g == null || !g.IsAlive) continue;
            float sq = (g.transform.position - transform.position).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                best = g;
            }
        }
        return best;
    }

    private void UpdateVisualPop(float dt)
    {
        if (visualRigTr == null) return;
        if (visualPopY > 0f || visualPopVel > 0f)
        {
            visualPopY += visualPopVel * dt;
            visualPopVel -= 22f * dt;
            if (visualPopY <= 0f)
            {
                visualPopY = 0f;
                visualPopVel = 0f;
            }
        }
        visualRigTr.localPosition = new Vector3(0f, visualPopY, 0f);
    }

    private Vector3 MoveSmoothWithAvoidance(Vector3 desiredDir, float speed, float dt, bool allowWallSlide)
    {
        desiredDir.y = 0f;
        if (desiredDir.sqrMagnitude < 0.0001f) return Vector3.zero;
        desiredDir.Normalize();

        float step = speed * dt;
        float radius = bodyCol != null ? Mathf.Clamp(bodyCol.radius, 0.34f, 0.62f) : 0.42f;
        Vector3 probeOrigin = transform.position + Vector3.up * 0.85f;

        if (!allowWallSlide)
        {
            if (TryFindSolidObstacleHit(probeOrigin, radius, desiredDir, step + 0.34f, out RaycastHit kHit))
            {
                hitObstacleRecently = true;
                float safeAdv = Mathf.Max(0f, kHit.distance - 0.14f);
                if (safeAdv > 0.004f) transform.position += desiredDir * safeAdv;
                return safeAdv > 0.004f ? desiredDir : Vector3.zero;
            }
            transform.position += desiredDir * step;
            return desiredDir;
        }

        // Deteksi stuck: jika gagal maju >= 0.28m selama 0.55 detik, ganti sisi & cari jalur memutar lebar!
        stuckTimer += dt;
        if (stuckTimer >= 0.55f)
        {
            Vector3 delta = transform.position - stuckAnchorPos;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.28f * 0.28f)
            {
                steerSideSign = -steerSideSign;
                Vector3 escapeDir = FindClearestDetourDirection(probeOrigin, radius, desiredDir, 2.5f, forceWide: true);
                if (escapeDir.sqrMagnitude > 0.01f)
                {
                    detourDir = escapeDir;
                    detourTimer = 1.05f;
                }
                if (state == AIState.Patrol && !isVillageRaider)
                    PickPatrolTarget();
            }
            stuckTimer = 0f;
            stuckAnchorPos = transform.position;
        }

        const float lookAhead = 2.05f;
        Vector3 moveDir = desiredDir;

        // Jika sedang dalam mode memutar menghindari tembok/tiang, cek apakah jalur langsung sudah terbuka lebar
        if (detourTimer > 0f && detourDir.sqrMagnitude > 0.01f)
        {
            if (!TryFindSolidObstacleHit(probeOrigin, radius * 1.05f, desiredDir, lookAhead + 0.55f, out _))
            {
                detourTimer = 0f;
                moveDir = desiredDir;
            }
            else if (!TryFindSolidObstacleHit(probeOrigin, radius, detourDir, step + 0.65f, out _))
            {
                moveDir = detourDir;
            }
            else
            {
                // Jalur memutar juga terhalang -> evaluasi ulang 10 arah kipas untuk cari celah terbuka!
                Vector3 alt = FindClearestDetourDirection(probeOrigin, radius, desiredDir, lookAhead + 0.35f, forceWide: false);
                if (alt.sqrMagnitude > 0.01f)
                {
                    detourDir = alt;
                    detourTimer = 0.85f;
                    moveDir = alt;
                }
                else
                {
                    steerSideSign = -steerSideSign;
                    detourTimer = 0f;
                }
            }
        }
        else if (TryFindSolidObstacleHit(probeOrigin, radius, desiredDir, lookAhead, out RaycastHit aheadHit))
        {
            // Terlihat tembok/tiang/rumah di depan -> pikirkan jalur memutar terbaik sebelum menabrak!
            hitObstacleRecently = true;
            Vector3 smartDir = FindClearestDetourDirection(probeOrigin, radius, desiredDir, lookAhead + 0.45f, forceWide: false);
            if (smartDir.sqrMagnitude > 0.01f)
            {
                detourDir = smartDir;
                detourTimer = aheadHit.distance < 1.1f ? 0.95f : 0.65f;
                moveDir = smartDir;
            }
        }

        // Langkah akhir dengan pengaman tabrakan jarak dekat + wall-slide halus
        if (TryFindSolidObstacleHit(probeOrigin, radius, moveDir, step + 0.32f, out RaycastHit closeHit))
        {
            hitObstacleRecently = true;
            Vector3 n = new Vector3(closeHit.normal.x, 0f, closeHit.normal.z);
            if (n.sqrMagnitude > 0.001f) n.Normalize();

            float safeAdvance = Mathf.Max(0f, closeHit.distance - 0.14f);
            Vector3 moved = Vector3.zero;
            if (safeAdvance > 0.004f)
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
                if (!TryFindSolidObstacleHit(transform.position + Vector3.up * 0.85f, radius, tangent, slideStep + 0.24f, out _))
                {
                    Vector3 slideVec = tangent * slideStep;
                    transform.position += slideVec;
                    detourDir = tangent;
                    detourTimer = Mathf.Max(detourTimer, 0.70f);
                    return (moved + slideVec).normalized;
                }
            }

            steerSideSign = -steerSideSign;
            return moved.sqrMagnitude > 0.0001f ? moved.normalized : Vector3.zero;
        }

        transform.position += moveDir * step;
        return moveDir;
    }

    /// <summary>
    /// Memindai 10 sudut kipas di kiri &amp; kanan untuk memilih jalur terbuka paling cerdas menghindari tembok/tiang/rumah.
    /// </summary>
    private Vector3 FindClearestDetourDirection(Vector3 origin, float radius, Vector3 desiredDir, float checkDist, bool forceWide)
    {
        float[] baseAngles = forceWide
            ? new[] { 65f, 95f, 125f, 40f, 150f }
            : new[] { 30f, 58f, 86f, 114f, 142f };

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

                bool hit = TryFindSolidObstacleHit(origin, radius, cand, checkDist, out RaycastHit rh);
                float clearance = hit ? rh.distance : checkDist + 1.4f;
                if (clearance < 0.72f) continue;

                float align = Vector3.Dot(cand, desiredDir);
                float sideBias = (sign == steerSideSign) ? 0.22f : 0f;
                float score = clearance * 1.35f + align * 1.15f + sideBias;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = cand;
                }
            }
        }
        return bestDir;
    }

    private bool TryFindSolidObstacleHit(Vector3 origin, float radius, Vector3 dir, float dist, out RaycastHit closestHit)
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
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.collider.GetComponentInParent<GoblinWildAI>() != null) continue;
            if (h.collider.GetComponentInParent<VillageGuardianGolem>() != null) continue;
            if (h.normal.y >= 0.68f && IsWalkableGroundCollider(h.collider)) continue;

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
        float radius = Mathf.Clamp(bodyCol.radius, 0.34f, 0.58f);
        Vector3 center = transform.position + Vector3.up * 0.85f;
        int count = Physics.OverlapSphereNonAlloc(center, radius, sharedCols, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var c = sharedCols[i];
            if (c == null || c.transform.root == transform.root) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<GoblinWildAI>() != null) continue;
            if (c.GetComponentInParent<VillageGuardianGolem>() != null) continue;
            if (IsWalkableGroundCollider(c)) continue;

            if (Physics.ComputePenetration(
                bodyCol, transform.position, transform.rotation,
                c, c.transform.position, c.transform.rotation,
                out Vector3 pushDir, out float pushDist))
            {
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude > 0.001f && pushDist > 0.001f && pushDist < 1.25f)
                    transform.position += pushDir.normalized * Mathf.Min(pushDist + 0.02f, 0.35f);
            }
        }
    }

    public static bool IsWalkableGroundCollider(Collider c)
    {
        if (c == null) return false;
        Transform cur = c.transform;
        bool hasGroundKeyword = false;
        for (int depth = 0; depth < 4 && cur != null; depth++, cur = cur.parent)
        {
            string nm = cur.name.ToLowerInvariant();
            if (nm.Contains("roof") || nm.Contains("atap") || nm.Contains("wall") || nm.Contains("dinding") ||
                nm.Contains("tree") || nm.Contains("pohon") || nm.Contains("trunk") || nm.Contains("canopy") ||
                nm.Contains("foliage") || nm.Contains("bamboo") || nm.Contains("fence") || nm.Contains("pagar") ||
                nm.Contains("pillar") || nm.Contains("tiang") || nm.Contains("chimney") || nm.Contains("balcony") ||
                nm.Contains("cactus") || nm.Contains("boulder") || nm.Contains("goblin") ||
                nm.Contains("ceiling") || nm.Contains("plafon") || nm.Contains("dome") ||
                nm.Contains("obelisk") || nm.Contains("altar") || nm.Contains("chest") ||
                nm.Contains("brazier") || nm.Contains("shrine"))
                return false;

            if (nm.Contains("chunk") || nm.Contains("terrain") || nm.Contains("ground") || nm.Contains("road") ||
                nm.Contains("path") || nm.Contains("bridge") || nm.Contains("soil") || nm.Contains("grass") ||
                nm.Contains("sand") || nm.Contains("plank") || nm.Contains("floor") || nm.Contains("plaza") ||
                nm.Contains("dais") || nm.Contains("step") || nm.Contains("tier"))
                hasGroundKeyword = true;
        }
        return hasGroundKeyword;
    }

    private void SnapToGround(bool instant)
    {
        float refTerrainY = transform.position.y;
        bool hasRefTerrain = false;
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            refTerrainY = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(transform.position.x, transform.position.z);
            hasRefTerrain = true;
        }
        else if (Terrain.activeTerrain != null)
        {
            refTerrainY = Terrain.activeTerrain.SampleHeight(transform.position) + Terrain.activeTerrain.transform.position.y;
            hasRefTerrain = true;
        }

        // Hanya raycast dari ketinggian langkah wajar (+1.25m) agar tidak pernah tersedot naik ke atap rumah atau kanopi pohon!
        Vector3 origin = new Vector3(transform.position.x, transform.position.y + 1.25f, transform.position.z);
        int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, sharedHits, 8f, ~0, QueryTriggerInteraction.Ignore);
        float gy = hasRefTerrain ? refTerrainY : transform.position.y;
        bool found = hasRefTerrain;

        if (hitCount > 0)
        {
            float bestDist = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                var h = sharedHits[i];
                if (h.distance >= bestDist) continue;
                var c = h.collider;
                if (c == null || c.transform.root == transform.root) continue;
                if (c.GetComponentInParent<PlayerController>() != null ||
                    c.GetComponentInParent<GoblinWildAI>() != null ||
                    c.GetComponentInParent<VillageGuardianGolem>() != null ||
                    c.GetComponentInParent<InjuredGuardActor>() != null) continue;
                if (h.normal.y < 0.58f) continue;

                bool walkable = IsWalkableGroundCollider(c);
                float hitY = h.point.y;
                if (!walkable) continue;
                if (hasRefTerrain && hitY > refTerrainY + 1.15f) continue;
                if (!instant && hitY > transform.position.y + 0.85f) continue;

                bestDist = h.distance;
                gy = hitY;
                found = true;
            }
        }

        if (found)
        {
            Vector3 p = transform.position;
            p.y = instant ? gy : Mathf.Lerp(p.y, gy, Mathf.Clamp01(Time.deltaTime * 14f));
            transform.position = p;
        }
    }

    private void UpdateAnimation(float dt)
    {
        if (rig == null) return;
        breathPhase += dt * 3.0f;
        if (currentSpeed > 0.05f) gaitPhase += dt * currentSpeed * 3.6f;

        float speedNorm = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, walkSpeed));
        float legSwing = Mathf.Sin(gaitPhase) * 34f * Mathf.Min(1.35f, speedNorm);
        if (rig.legL != null) rig.legL.localRotation = Quaternion.Euler( legSwing, 0f, 0f);
        if (rig.legR != null) rig.legR.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);

        float armSwing = Mathf.Sin(gaitPhase) * 26f * Mathf.Min(1.25f, speedNorm);
        if (rig.armL != null) rig.armL.localRotation = Quaternion.Euler(-armSwing, 0f, 0f);

        float attackPitch = 0f;
        if (swingAnimTimer > 0f)
        {
            float u = 1f - (swingAnimTimer / 0.36f);
            attackPitch = u < 0.4f ? Mathf.Lerp(0f, -95f, u / 0.4f) : Mathf.Lerp(-95f, 45f, (u - 0.4f) / 0.6f);
        }
        if (rig.armR != null) rig.armR.localRotation = Quaternion.Euler(armSwing + attackPitch, 0f, 0f);

        if (rig.bodyPivot != null)
        {
            float bob = Mathf.Abs(Mathf.Sin(gaitPhase)) * 0.045f * Mathf.Min(1.2f, speedNorm);
            rig.bodyPivot.localPosition = new Vector3(0f, 0.62f + bob, 0f);
        }
        if (rig.headPivot != null)
        {
            rig.headPivot.localRotation = Quaternion.Euler(Mathf.Sin(breathPhase) * 3.5f, Mathf.Sin(breathPhase * 0.5f) * 6f, 0f);
        }
    }

    private void UpdateHitFlash(float dt)
    {
        if (hitFlashTimer <= 0f) return;
        hitFlashTimer -= dt;
        if (hitFlashTimer <= 0f) ClearFlashTint();
    }

    private void ApplyFlashTint(Color col)
    {
        if (rig == null || rig.renderers == null || flashMpb == null) return;
        flashMpb.SetColor(PropBaseColor, col);
        for (int i = 0; i < rig.renderers.Length; i++)
            if (rig.renderers[i] != null) rig.renderers[i].SetPropertyBlock(flashMpb);
    }

    private void ClearFlashTint()
    {
        if (rig == null || rig.renderers == null) return;
        for (int i = 0; i < rig.renderers.Length; i++)
            if (rig.renderers[i] != null) rig.renderers[i].SetPropertyBlock(null);
    }

    public void SetVillageRaiderMode(Vector3 raidCenter, float hpOverride = -1f, string customName = null)
    {
        isVillageRaider = true;
        raidTargetCenter = raidCenter;
        detectRadius = Mathf.Max(detectRadius, 46f);
        maxChaseDistanceFromPlayer = 180f;
        leashRadius = 220f;
        if (!string.IsNullOrEmpty(customName)) displayName = customName;
        if (hpOverride > 0f)
        {
            maxHealth = hpOverride;
            currentHealth = hpOverride;
        }
        state = AIState.Chase;
    }

    public static GoblinWildAI SpawnSingle(GoblinRole role, int variant, Vector3 pos, float yawDeg, Transform parent, string nameOverride = null)
    {
        var go = new GameObject(string.IsNullOrEmpty(nameOverride) ? $"Goblin_{role}" : nameOverride);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        var ai = go.AddComponent<GoblinWildAI>();
        ai.Configure(role, variant);
        return ai;
    }
}

/// <summary>Bola racun berpendar yang dilemparkan Dukun Racun Goblin (Shaman).</summary>
public class GoblinPoisonBolt : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private Transform shooter;
    private float life = 3.2f;

    private Transform cachedPlayerTr;
    private Health cachedPlayerHealth;

    public static void Spawn(Vector3 origin, Vector3 dir, float dmg, Transform owner)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "GoblinPoisonBolt";
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * 0.28f;
        Destroy(go.GetComponent<Collider>());

        var mr = go.GetComponent<MeshRenderer>();
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(sh);
        Color toxic = new Color(0.24f, 1.00f, 0.45f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", toxic);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", toxic * 2.8f);
        mr.sharedMaterial = mat;

        var bolt = go.AddComponent<GoblinPoisonBolt>();
        bolt.velocity = dir.normalized * 13.5f;
        bolt.damage = dmg;
        bolt.shooter = owner;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            bolt.cachedPlayerTr = pc.transform;
            bolt.cachedPlayerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>() ?? pc.GetComponentInParent<Health>();
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        Vector3 prev = transform.position;
        Vector3 next = prev + velocity * dt;
        Vector3 step = next - prev;
        float stepLen = step.magnitude;

        // 1. Deteksi jarak langsung terhadap tubuh Ki Wira agar bola racun tidak meleset melewati CharacterController
        if (cachedPlayerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            Vector3 torso = cachedPlayerTr.position + Vector3.up * 1.0f;
            float distSq = DistancePointToSegmentSqr(torso, prev, next);
            if (distSq <= 0.92f * 0.92f)
            {
                GoblinWildAI.ApplyDamageToPlayer(cachedPlayerHealth, torso, damage, isPoison: true);
                Destroy(gameObject);
                return;
            }
        }

        // 2. SphereCast untuk mengenai collider lain atau medan
        if (stepLen > 0.001f && Physics.SphereCast(prev, 0.22f, step / stepLen, out RaycastHit hit, stepLen + 0.12f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && (shooter == null || hit.collider.transform.root != shooter.root) &&
                hit.collider.GetComponentInParent<GoblinWildAI>() == null)
            {
                var gGolem = hit.collider.GetComponentInParent<VillageGuardianGolem>();
                if (gGolem != null)
                {
                    gGolem.TakeGoblinDamage(damage, hit.point);
                    EldaraGameplayFx.SpawnBurst(hit.point, new Color(0.24f, 1.00f, 0.45f), new Color(0.10f, 0.45f, 0.18f), 10, 2.5f, 0.08f, 0.5f);
                    Destroy(gameObject);
                    return;
                }

                var pc = hit.collider.GetComponentInParent<PlayerController>();
                if (pc != null)
                {
                    if (EldaraWorldStore.ShouldIgnorePlayerHostility)
                    {
                        Destroy(gameObject);
                        return;
                    }
                    var pHealth = hit.collider.GetComponentInParent<Health>() ?? pc.GetComponent<Health>();
                    GoblinWildAI.ApplyDamageToPlayer(pHealth, hit.point, damage, isPoison: true);
                }
                else
                {
                    EldaraGameplayFx.SpawnBurst(hit.point, new Color(0.24f, 1.00f, 0.45f), new Color(0.10f, 0.45f, 0.18f), 10, 2.5f, 0.08f, 0.5f);
                }
                Destroy(gameObject);
                return;
            }
        }
        transform.position = next;
    }

    private static float DistancePointToSegmentSqr(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-6f) return (p - a).sqrMagnitude;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
        Vector3 proj = a + ab * t;
        return (p - proj).sqrMagnitude;
    }
}

/// <summary>
/// Proyektil sihir merah-ungu kerajaan yang ditembakkan dari ujung tongkat Raja Goblin di Bioma Goblin.
/// Dilengkapi cahaya PointLight berpendar, cincin energi berputar, &amp; ledakan sihir saat mengenai target.
/// </summary>
public class GoblinKingMagicBolt : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private float life = 3.8f;
    private Transform shooter;
    private Transform cachedPlayerTr;
    private Health cachedPlayerHealth;
    private Transform ringPivot;

    public static void Spawn(Vector3 origin, Vector3 dir, float dmg, Transform owner)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "GoblinKing_MagicBolt";
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * 0.42f;
        Destroy(go.GetComponent<Collider>());

        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(sh);
        Color arcane = new Color(0.94f, 0.18f, 0.86f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", arcane);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", arcane * 3.4f);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;

        // Cincin sihir emas-ungu berputar mengelilingi bola sihir
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "MagicRing";
        ring.transform.SetParent(go.transform, false);
        ring.transform.localScale = new Vector3(1.65f, 0.08f, 1.65f);
        Destroy(ring.GetComponent<Collider>());
        var rMat = new Material(sh);
        Color rim = new Color(1.00f, 0.42f, 0.18f, 1f);
        if (rMat.HasProperty("_BaseColor")) rMat.SetColor("_BaseColor", rim);
        rMat.EnableKeyword("_EMISSION");
        if (rMat.HasProperty("_EmissionColor")) rMat.SetColor("_EmissionColor", rim * 2.8f);
        ring.GetComponent<MeshRenderer>().sharedMaterial = rMat;

        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = arcane;
        l.intensity = 2.6f;
        l.range = 8f;
        l.shadows = LightShadows.None;

        var bolt = go.AddComponent<GoblinKingMagicBolt>();
        bolt.velocity = dir.normalized * 16.5f;
        bolt.damage = dmg;
        bolt.shooter = owner;
        bolt.ringPivot = ring.transform;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            bolt.cachedPlayerTr = pc.transform;
            bolt.cachedPlayerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>() ?? pc.GetComponentInParent<Health>();
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        if (ringPivot != null) ringPivot.Rotate(240f * dt, 380f * dt, 180f * dt, Space.Self);

        Vector3 prev = transform.position;
        Vector3 next = prev + velocity * dt;
        Vector3 step = next - prev;
        float stepLen = step.magnitude;

        if (cachedPlayerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            Vector3 torso = cachedPlayerTr.position + Vector3.up * 1.0f;
            float distSq = DistancePointToSegmentSqr(torso, prev, next);
            if (distSq <= 1.05f * 1.05f)
            {
                GoblinWildAI.ApplyDamageToPlayer(cachedPlayerHealth, torso, damage, isPoison: false);
                EldaraGameplayFx.SpawnBurst(torso, new Color(0.96f, 0.20f, 0.86f), new Color(1.00f, 0.55f, 0.18f), 16, 3.4f, 0.10f, 0.6f);
                Destroy(gameObject);
                return;
            }
        }

        if (stepLen > 0.001f && Physics.SphereCast(prev, 0.28f, step / stepLen, out RaycastHit hit, stepLen + 0.14f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && (shooter == null || hit.collider.transform.root != shooter.root) &&
                hit.collider.GetComponentInParent<GoblinWildAI>() == null)
            {
                var gGolem = hit.collider.GetComponentInParent<VillageGuardianGolem>();
                if (gGolem != null)
                {
                    gGolem.TakeGoblinDamage(damage, hit.point);
                    EldaraGameplayFx.SpawnBurst(hit.point, new Color(0.96f, 0.20f, 0.86f), new Color(1.00f, 0.55f, 0.18f), 14, 3.0f, 0.09f, 0.55f);
                    Destroy(gameObject);
                    return;
                }

                var pc = hit.collider.GetComponentInParent<PlayerController>();
                if (pc != null)
                {
                    if (!EldaraWorldStore.ShouldIgnorePlayerHostility)
                    {
                        var pHealth = hit.collider.GetComponentInParent<Health>() ?? pc.GetComponent<Health>();
                        GoblinWildAI.ApplyDamageToPlayer(pHealth, hit.point, damage, isPoison: false);
                    }
                }
                EldaraGameplayFx.SpawnBurst(hit.point, new Color(0.96f, 0.20f, 0.86f), new Color(1.00f, 0.55f, 0.18f), 14, 3.0f, 0.09f, 0.55f);
                Destroy(gameObject);
                return;
            }
        }
        transform.position = next;
    }

    private static float DistancePointToSegmentSqr(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-6f) return (p - a).sqrMagnitude;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
        Vector3 proj = a + ab * t;
        return (p - proj).sqrMagnitude;
    }
}
