using UnityEngine;
using UnityEngine.SceneManagement;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Peran Zombie Gurun (Desert Husk) HD organik (tidak kotak-kotak) penjaga Kuil Gurun &amp; Relic Desert.
/// </summary>
public enum DesertHuskRole
{
    Stalker,   // Zombie gurun lincah (tangan mencakar)
    Guardian,  // Pengawal mumi gurun bersenjata Khopesh perunggu kuno
    Pharaoh    // Penjaga Agung (Boss) bermahkota firaun &amp; tongkat matahari terkutuk
}

/// <summary>
/// AI Tempur Zombie Gurun (Desert Husk) HD Organik:
/// - Dibangun dari anatomi organik (kapsul &amp; bola terpahat: tengkorak cekung, balutan perban mumi,
///   jubah gurun lusuh, mata kuning menyala, bilah Khopesh / Tongkat Firaun).
/// - Mengikuti aturan HostileMobBase: hilang di Mode Damai &amp; mengabaikan pemain di Mode Kreatif.
/// - Mengimplementasikan IDamageable agar bisa diserang semua senjata Ki Wira dengan efek pasir &amp; drop loot.
/// </summary>
public class DesertHuskAI : HostileMobBase, IDamageable
{
    public DesertHuskRole role = DesertHuskRole.Guardian;
    public string displayName = "Zombie Gurun";

    public float maxHealth = 68f;
    public float walkSpeed = 1.85f;
    public float chaseSpeed = 4.15f;
    public float attackRange = 2.35f;
    public float attackDamage = 10f;
    public float attackCooldown = 1.35f;
    public float detectRadius = 24f;
    public float maxChaseDistanceFromPlayer = 32f;
    public float leashRadius = 24f;

    private enum AIState { Patrol, Chase, Attack, Returning, Dead }
    private AIState state = AIState.Patrol;

    public override bool IsMobDead => state == AIState.Dead;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "PatrolDesert";
    private BTNode rootBT;
    private float frameDt;
    private bool framePlayerReachable;
    private float frameDistToPlayer;
    private float frameDistFromHome;

    private Transform playerTr;
    private Health playerHealth;
    private CapsuleCollider bodyCol;

    private float currentHealth;
    private Vector3 homePos;
    private Vector3 patrolTarget;
    private float patrolWaitTimer;
    private float patrolStuckTimer;
    private float attackTimer;
    private float attackAnimTimer;
    private float hitFlashTimer;
    private float deathTimer;
    private float groanTimer;
    private float gaitPhase;
    private float breathPhase;
    private float currentSpeed;
    private Vector3 knockbackVel;
    private Transform hpBarRoot;
    private Transform hpBarFill;

    // Rig anatomi organik Zombie Gurun HD
    private Transform modelRoot;
    private Transform pelvis;
    private Transform torso;
    private Transform head;
    private Transform leftShoulder;
    private Transform leftElbow;
    private Transform rightShoulder;
    private Transform rightElbow;
    private Transform leftHip;
    private Transform leftKnee;
    private Transform rightHip;
    private Transform rightKnee;
    private Renderer[] bodyRenderers;
    private MaterialPropertyBlock flashMpb;

    private static readonly RaycastHit[] sharedHits = new RaycastHit[16];
    private static readonly Collider[] sharedCols = new Collider[20];
    private static Material matSkin;
    private static Material matSkinDark;
    private static Material matBandage;
    private static Material matTunic;
    private static Material matGold;
    private static Material matBronze;
    private static Material matEyeGlow;
    private static Material matSocketDark;
    private static AudioClip huskGroanClip;
    private static AudioClip huskHitClip;
    private static AudioClip huskDeathClip;

    public override void OnRestoredFromPeaceful()
    {
        if (state == AIState.Dead) return;
        state = AIState.Patrol;
        currentSpeed = 0f;
        attackTimer = 0.6f;
    }

    private void Awake()
    {
        flashMpb = new MaterialPropertyBlock();
        homePos = transform.position;
        patrolTarget = homePos;
        groanTimer = Random.Range(2.5f, 7.5f);
        breathPhase = Random.Range(0f, Mathf.PI * 2f);

        EnsureCollider();
        if (modelRoot == null) BuildOrganicHuskModel();
        if (currentHealth <= 0f) ApplyRoleDefaults();
    }

    private void Start()
    {
        homePos = transform.position;
        patrolTarget = homePos;
        FindPlayer();
        SnapToGround(instant: true);
    }

    private void ApplyRoleDefaults()
    {
        switch (role)
        {
            case DesertHuskRole.Stalker:
                maxHealth = 58f;
                walkSpeed = 2.15f;
                chaseSpeed = 4.55f;
                attackRange = 2.2f;
                attackDamage = 9f;
                attackCooldown = 1.15f;
                break;
            case DesertHuskRole.Pharaoh:
                maxHealth = 125f;
                walkSpeed = 1.75f;
                chaseSpeed = 3.95f;
                attackRange = 2.75f;
                attackDamage = 14f;
                attackCooldown = 1.35f;
                break;
            default:
                maxHealth = 75f;
                walkSpeed = 1.9f;
                chaseSpeed = 4.15f;
                attackRange = 2.4f;
                attackDamage = 11f;
                attackCooldown = 1.3f;
                break;
        }
        currentHealth = maxHealth;
    }

    private void EnsureCollider()
    {
        bodyCol = GetComponent<CapsuleCollider>();
        if (bodyCol == null) bodyCol = gameObject.AddComponent<CapsuleCollider>();
        bodyCol.center = new Vector3(0f, 0.98f, 0f);
        bodyCol.radius = 0.42f;
        bodyCol.height = 1.96f;
    }

    private void FindPlayer()
    {
        if (playerTr != null && playerHealth != null) return;
        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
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
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (hitFlashTimer > 0f)
        {
            hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);
            ApplyHitFlash(hitFlashTimer > 0f ? hitFlashTimer / 0.16f : 0f);
        }

        if (state == AIState.Dead)
        {
            if (hpBarRoot != null && hpBarRoot.gameObject.activeSelf)
                hpBarRoot.gameObject.SetActive(false);
            deathTimer += dt;
            if (modelRoot != null)
            {
                float fallT = Mathf.Clamp01(deathTimer / 0.55f);
                float smooth = fallT * fallT * (3f - 2f * fallT);
                modelRoot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 84f, smooth), 0f, Mathf.Lerp(0f, 16f, smooth));
                modelRoot.localPosition = Vector3.Lerp(Vector3.zero, new Vector3(0f, 0.14f, 0f), smooth);
            }
            if (deathTimer >= 4.2f)
                Destroy(gameObject);
            return;
        }

        if (playerTr == null || playerHealth == null) FindPlayer();

        // Tidur otomatis bila pemain sangat jauh agar tetap 60+ FPS
        if (playerTr != null && (playerTr.position - transform.position).sqrMagnitude > 110f * 110f)
            return;

        if (attackTimer > 0f) attackTimer -= dt;
        if (attackAnimTimer > 0f) attackAnimTimer = Mathf.Max(0f, attackAnimTimer - dt);

        if (knockbackVel.sqrMagnitude > 0.02f)
        {
            MoveSmoothWithAvoidance(knockbackVel.normalized, knockbackVel.magnitude, dt);
            knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, dt * 8.5f);
            SnapToGround(instant: false);
        }

        bool ignorePlayer = ShouldIgnorePlayer || EldaraWorldStore.IsCreativeMode;
        bool playerAlive = playerTr != null && (playerHealth == null || playerHealth.Current > 0f) && !ignorePlayer;

        float distToPlayer = 999f;
        float verticalDiff = 999f;
        if (playerAlive)
        {
            Vector3 d = playerTr.position - transform.position;
            verticalDiff = Mathf.Abs(d.y);
            d.y = 0f;
            distToPlayer = d.magnitude;
        }

        float distFromHome = Vector3.Distance(
            new Vector3(transform.position.x, 0f, transform.position.z),
            new Vector3(homePos.x, 0f, homePos.z));

        // Pastikan zombie di ruang bawah tanah tidak mengejar pemain yang masih berada jauh di lantai atas
        frameDt = dt;
        framePlayerReachable = playerAlive && verticalDiff < 8.5f;
        frameDistToPlayer = distToPlayer;
        frameDistFromHome = distFromHome;

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        UpdateAnimation(dt);
        UpdateHealthBarVisual();
    }

    /// <summary>
    /// Membangun Behaviour Tree untuk Zombie Gurun / Desert Husk (Level 2 - Kuil Gurun):
    /// Prioritas 1: Kembali ke pos jaga jika terlalu jauh dari titik asal atau target hilang
    /// Prioritas 2: Serangan jarak dekat (Khopesh / Tongkat Firaun) jika target dalam jangkauan
    /// Prioritas 3: Mengejar pemain yang terdeteksi di ruang bawah tanah / gurun malam
    /// Prioritas 4: Patroli di sekitar Kuil Gurun
    /// </summary>
    private void BuildBehaviourTree()
    {
        var returnSeq = new BTSequence(
            new BTCondition(() =>
                state == AIState.Returning
                || (!framePlayerReachable && frameDistFromHome > 1.8f)
                || (state == AIState.Chase && (frameDistToPlayer > maxChaseDistanceFromPlayer || frameDistFromHome > leashRadius))),
            new BTAction(() =>
            {
                if (framePlayerReachable && frameDistToPlayer <= detectRadius * 0.7f && frameDistFromHome < leashRadius * 0.75f)
                {
                    state = AIState.Chase;
                    return NodeState.FAILURE;
                }
                state = AIState.Returning;
                currentActiveBranch = "ReturnToPost";
                if (frameDistFromHome <= 1.5f)
                {
                    state = AIState.Patrol;
                    patrolWaitTimer = Random.Range(1.2f, 2.8f);
                    currentSpeed = 0f;
                    return NodeState.SUCCESS;
                }
                MoveToward(homePos, walkSpeed * 1.35f, frameDt);
                return NodeState.RUNNING;
            })
        );

        var attackSeq = new BTSequence(
            new BTCondition(() => framePlayerReachable && frameDistToPlayer <= attackRange + (state == AIState.Attack ? 0.75f : 0f)),
            new BTAction(() =>
            {
                state = AIState.Attack;
                currentActiveBranch = role == DesertHuskRole.Pharaoh ? "PharaohStaffStrike" : "HuskMeleeStrike";
                FaceTarget(playerTr.position, frameDt * 10f);
                currentSpeed = 0f;
                if (attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    attackAnimTimer = 0.48f;
                    PerformMeleeStrike();
                }
                return NodeState.RUNNING;
            })
        );

        var chaseSeq = new BTSequence(
            new BTCondition(() => framePlayerReachable && (state == AIState.Chase || frameDistToPlayer <= detectRadius)),
            new BTAction(() =>
            {
                if (state != AIState.Chase && state != AIState.Attack)
                    PlayClip(GetOrCreateGroanClip(), 0.45f);
                state = AIState.Chase;
                currentActiveBranch = "ChasePlayer";
                MoveToward(playerTr.position, chaseSpeed, frameDt);
                groanTimer -= frameDt;
                if (groanTimer <= 0f)
                {
                    groanTimer = Random.Range(4.5f, 9.0f);
                    if (frameDistToPlayer < 16f) PlayClip(GetOrCreateGroanClip(), 0.35f);
                }
                return NodeState.RUNNING;
            })
        );

        var patrolAct = new BTAction(() =>
        {
            state = AIState.Patrol;
            currentActiveBranch = "PatrolDesert";
            UpdatePatrol(frameDt);
            return NodeState.RUNNING;
        });

        rootBT = new BTSelector(returnSeq, attackSeq, chaseSeq, patrolAct);
    }

    private void UpdatePatrol(float dt)
    {
        if (patrolWaitTimer > 0f)
        {
            patrolWaitTimer -= dt;
            currentSpeed = Mathf.Lerp(currentSpeed, 0f, dt * 6f);
            return;
        }

        Vector3 toPatrol = patrolTarget - transform.position;
        toPatrol.y = 0f;
        if (toPatrol.magnitude < 1.1f || patrolStuckTimer > 0.9f)
        {
            patrolStuckTimer = 0f;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float rad = Random.Range(2.2f, 5.2f);
            patrolTarget = homePos + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
            patrolWaitTimer = Random.Range(1.4f, 3.2f);
            currentSpeed = 0f;
            return;
        }

        Vector3 prevPos = transform.position;
        MoveToward(patrolTarget, walkSpeed, dt);
        if ((transform.position - prevPos).sqrMagnitude < 0.00015f)
            patrolStuckTimer += dt;
        else
            patrolStuckTimer = 0f;
    }

    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();

    private void MoveToward(Vector3 targetPos, float speed, float dt)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f)
        {
            currentSpeed = 0f;
            return;
        }

        Vector3 desired = dir.normalized;
        currentSpeed = Mathf.Lerp(currentSpeed, speed, dt * 7f);
        Vector3 actualDir = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, desired, currentSpeed, dt, 0.56f, 0.95f, playerTr);
        if (actualDir.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(actualDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, dt * 8.5f);
        }
        SnapToGround(instant: false);
    }

    private void FaceTarget(Vector3 targetPos, float turnRate)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, Mathf.Clamp01(turnRate));
    }

    private void PerformMeleeStrike()
    {
        if (playerTr == null || playerHealth == null) FindPlayer();
        if (playerTr == null || playerHealth == null) return;
        if (ShouldIgnorePlayer || EldaraWorldStore.IsCreativeMode) return;

        Vector3 d = playerTr.position - transform.position;
        float dy = Mathf.Abs(d.y);
        d.y = 0f;
        if (d.magnitude <= attackRange + 0.85f && dy <= 2.6f)
        {
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 1.0f, attackDamage, isPoison: false);
            EldaraGameplayFx.SpawnBurst(playerTr.position + Vector3.up * 1.0f,
                new Color(0.92f, 0.74f, 0.36f), new Color(0.55f, 0.38f, 0.16f), 10, 2.6f, 0.08f, 0.45f);
        }
        PlayClip(GetOrCreateGroanClip(), 0.5f);
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;

        currentHealth -= amount;
        hitFlashTimer = 0.16f;
        ApplyHitFlash(1f);

        Vector3 hitPos = transform.position + Vector3.up * 1.15f;
        EldaraGameplayFx.SpawnBurst(hitPos,
            new Color(0.90f, 0.76f, 0.46f), new Color(0.48f, 0.36f, 0.18f), 12, 3.0f, 0.08f, 0.48f);
        PlayClip(GetOrCreateHitClip(), 0.65f);

        if (playerTr != null)
        {
            Vector3 kb = transform.position - playerTr.position;
            kb.y = 0f;
            if (kb.sqrMagnitude > 0.001f)
                knockbackVel = kb.normalized * (role == DesertHuskRole.Pharaoh ? 3.2f : 5.2f);
            if (!ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && state == AIState.Patrol)
                state = AIState.Chase;
        }

        if (currentHealth <= 0f)
            Die();
    }

    private void Die()
    {
        state = AIState.Dead;
        deathTimer = 0f;
        currentSpeed = 0f;
        if (bodyCol != null) bodyCol.enabled = false;

        Vector3 burstPos = transform.position + Vector3.up * 1.0f;
        EldaraGameplayFx.SpawnBurst(burstPos,
            new Color(0.96f, 0.78f, 0.32f), new Color(0.45f, 0.34f, 0.18f), 26, 4.2f, 0.10f, 0.75f);
        PlayClip(GetOrCreateDeathClip(), 0.78f);

        // Drop loot gurun & XP
        Vector3 dropPos = transform.position + Vector3.up * 0.6f;
        if (role == DesertHuskRole.Pharaoh)
        {
            EldaraWorldDrop.Spawn("relic_shard", 2, dropPos, Random.insideUnitSphere);
            EldaraWorldDrop.Spawn("gold_ingot", Random.Range(2, 4), dropPos, Random.insideUnitSphere);
            HotbarHUD.AddExperience(95f);
            InventoryUI.ShowToast($"<color=#FFD166>★ {displayName} dikalahkan!</color> (+95 XP)");
        }
        else
        {
            if (Random.value < 0.75f)
                EldaraWorldDrop.Spawn("relic_shard", 1, dropPos, Random.insideUnitSphere);
            if (Random.value < 0.55f)
                EldaraWorldDrop.Spawn("gold_ingot", 1, dropPos, Random.insideUnitSphere);
            HotbarHUD.AddExperience(35f);
        }
    }

    private Vector3 MoveSmoothWithAvoidance(Vector3 desiredDir, float speed, float dt)
    {
        float step = speed * dt;
        if (step <= 0.0001f) return desiredDir;

        float radius = bodyCol != null ? Mathf.Clamp(bodyCol.radius, 0.35f, 0.52f) : 0.42f;
        Vector3 probeOrigin = transform.position + Vector3.up * 0.95f;

        if (TryFindSolidObstacle(probeOrigin, radius, desiredDir, step + 0.34f, out RaycastHit hit))
        {
            // 1. Coba meluncur mulus sejajar dinding/pilar
            Vector3 normal = hit.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude > 0.001f)
            {
                normal.Normalize();
                Vector3 slide = Vector3.ProjectOnPlane(desiredDir, normal);
                slide.y = 0f;
                if (slide.sqrMagnitude > 0.04f)
                {
                    slide.Normalize();
                    if (!TryFindSolidObstacle(probeOrigin, radius, slide, step + 0.28f, out _))
                    {
                        transform.position += slide * (step * 0.88f);
                        ResolveObstaclePenetration();
                        return slide;
                    }
                }
            }

            // 2. Coba belok mengitari pilar/rintangan (kiri/kanan 50° & 85°) agar tidak macet
            float[] steerAngles = { 50f, -50f, 85f, -85f };
            for (int a = 0; a < steerAngles.Length; a++)
            {
                Vector3 alt = Quaternion.Euler(0f, steerAngles[a], 0f) * desiredDir;
                alt.y = 0f;
                if (alt.sqrMagnitude > 0.001f)
                {
                    alt.Normalize();
                    if (!TryFindSolidObstacle(probeOrigin, radius, alt, step + 0.32f, out _))
                    {
                        transform.position += alt * (step * 0.82f);
                        ResolveObstaclePenetration();
                        return alt;
                    }
                }
            }

            ResolveObstaclePenetration();
            return Vector3.zero;
        }

        transform.position += desiredDir * step;
        ResolveObstaclePenetration();
        return desiredDir;
    }

    private bool TryFindSolidObstacle(Vector3 origin, float radius, Vector3 dir, float dist, out RaycastHit closest)
    {
        closest = default;
        int count = Physics.SphereCastNonAlloc(origin, radius, dir, sharedHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            var h = sharedHits[i];
            if (h.distance >= best) continue;
            var c = h.collider;
            if (c == null || c.transform.root == transform.root) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<DesertHuskAI>() != null) continue;
            if (GoblinWildAI.IsWalkableGroundCollider(c)) continue;
            if (h.normal.y > 0.58f) continue;

            best = h.distance;
            closest = h;
            found = true;
        }
        return found;
    }

    private void ResolveObstaclePenetration()
    {
        if (bodyCol == null) return;
        float radius = Mathf.Clamp(bodyCol.radius, 0.35f, 0.52f);
        Vector3 center = transform.position + Vector3.up * 0.95f;
        int count = Physics.OverlapSphereNonAlloc(center, radius, sharedCols, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var c = sharedCols[i];
            if (c == null || c.transform.root == transform.root) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<DesertHuskAI>() != null) continue;
            if (GoblinWildAI.IsWalkableGroundCollider(c)) continue;

            if (Physics.ComputePenetration(
                bodyCol, transform.position, transform.rotation,
                c, c.transform.position, c.transform.rotation,
                out Vector3 pushDir, out float pushDist))
            {
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude > 0.001f && pushDist > 0.001f && pushDist < 1.25f)
                    transform.position += pushDir.normalized * Mathf.Min(pushDist + 0.02f, 0.32f);
            }
        }
    }

    private void SnapToGround(bool instant)
    {
        Vector3 origin = new Vector3(transform.position.x, transform.position.y + 1.25f, transform.position.z);
        int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, sharedHits, 8f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        float gy = transform.position.y;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            var h = sharedHits[i];
            if (h.distance >= bestDist) continue;
            var c = h.collider;
            if (c == null || c.transform.root == transform.root) continue;
            if (c.GetComponentInParent<PlayerController>() != null ||
                c.GetComponentInParent<DesertHuskAI>() != null ||
                c.GetComponentInParent<GoblinWildAI>() != null) continue;
            if (h.normal.y < 0.58f) continue;
            if (!GoblinWildAI.IsWalkableGroundCollider(c)) continue;
            if (!instant && h.point.y > transform.position.y + 0.85f) continue;

            bestDist = h.distance;
            gy = h.point.y;
            found = true;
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
        if (pelvis == null) return;
        breathPhase += dt * 2.4f;
        if (currentSpeed > 0.05f) gaitPhase += dt * currentSpeed * 3.1f;

        float walkAmt = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, chaseSpeed));
        float stride = Mathf.Sin(gaitPhase) * 32f * walkAmt;
        float oppStride = -stride;

        // Postur membungkuk organik ala Zombie Gurun (Husk) + langkah pincang hidup
        float bob = Mathf.Abs(Mathf.Sin(gaitPhase)) * 0.055f * walkAmt + Mathf.Sin(breathPhase) * 0.015f;
        pelvis.localPosition = new Vector3(0f, 0.94f + bob, 0f);
        pelvis.localRotation = Quaternion.Euler(0f, Mathf.Sin(gaitPhase) * 5f * walkAmt, Mathf.Sin(gaitPhase) * 4.5f * walkAmt);

        if (torso != null)
            torso.localRotation = Quaternion.Euler(14f + Mathf.Sin(breathPhase) * 2.5f, 0f, Mathf.Sin(gaitPhase * 0.5f) * 3.5f * walkAmt);

        if (head != null)
            head.localRotation = Quaternion.Euler(-8f + Mathf.Sin(breathPhase * 1.15f) * 3.5f, Mathf.Sin(breathPhase * 0.7f) * 6f, 6f);

        if (leftHip != null) leftHip.localRotation = Quaternion.Euler(stride, 0f, 0f);
        if (leftKnee != null) leftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -stride * 0.85f), 0f, 0f);
        if (rightHip != null) rightHip.localRotation = Quaternion.Euler(oppStride, 0f, 0f);
        if (rightKnee != null) rightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -oppStride * 0.85f), 0f, 0f);

        // Lengan terulur khas Zombie Gurun saat mengejar, dan ayunan tajam saat menyerang
        bool aggressive = (state == AIState.Chase || state == AIState.Attack);
        float zombieReach = aggressive ? -68f : -28f;
        float attackSwing = attackAnimTimer > 0f ? Mathf.Sin((1f - attackAnimTimer / 0.48f) * Mathf.PI) * 92f : 0f;

        if (leftShoulder != null)
            leftShoulder.localRotation = Quaternion.Euler(zombieReach + oppStride * 0.35f - attackSwing * 0.35f, 6f, -8f);
        if (leftElbow != null)
            leftElbow.localRotation = Quaternion.Euler(-22f, 0f, 0f);

        if (rightShoulder != null)
            rightShoulder.localRotation = Quaternion.Euler(zombieReach + stride * 0.35f - attackSwing, -6f, 8f);
        if (rightElbow != null)
            rightElbow.localRotation = Quaternion.Euler(-26f + attackSwing * 0.25f, 0f, 0f);
    }

    private void ApplyHitFlash(float intensity)
    {
        if (bodyRenderers == null) return;
        Color flashCol = Color.Lerp(Color.black, new Color(0.95f, 0.25f, 0.12f), intensity);
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            var r = bodyRenderers[i];
            if (r == null || r.sharedMaterial == matEyeGlow) continue;
            r.GetPropertyBlock(flashMpb);
            flashMpb.SetColor("_EmissionColor", flashCol);
            r.SetPropertyBlock(flashMpb);
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  PEMBANGUN MODEL ZOMBIE GURUN (DESERT HUSK) HD ORGANIK (NON-KOTAK)
    // ════════════════════════════════════════════════════════════════════════
    private void BuildOrganicHuskModel()
    {
        EnsureSharedMaterials();

        var rootGo = new GameObject("Husk_HD_Model");
        rootGo.transform.SetParent(transform, false);
        modelRoot = rootGo.transform;

        // 1. Panggul & kain pinggang gurun lusuh
        pelvis = NewPivot(modelRoot, "Pelvis", new Vector3(0f, 0.94f, 0f));
        Part(pelvis, "Hip_Sculpt", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.42f, 0.24f, 0.28f), Quaternion.identity, matTunic);
        Part(pelvis, "Belt_Wrap", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.44f, 0.06f, 0.31f), Quaternion.identity, matBandage);
        Part(pelvis, "Belt_Clasp", PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0.16f), new Vector3(0.11f, 0.11f, 0.06f), Quaternion.identity, matGold);
        // Kain jubah robek depan & belakang
        Part(pelvis, "Loincloth_Front", PrimitiveType.Capsule, new Vector3(0f, -0.22f, 0.13f), new Vector3(0.24f, 0.26f, 0.06f), Quaternion.Euler(8f, 0f, 0f), matTunic);
        Part(pelvis, "Loincloth_Back", PrimitiveType.Capsule, new Vector3(0f, -0.24f, -0.13f), new Vector3(0.26f, 0.28f, 0.06f), Quaternion.Euler(-8f, 0f, 0f), matTunic);

        // 2. Torso organik ramping ala mumi/zombie gurun + balutan perban rapi & bahu
        torso = NewPivot(pelvis, "Torso", new Vector3(0f, 0.10f, 0f));
        Part(torso, "Abdomen", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.34f, 0.17f, 0.23f), Quaternion.identity, matSkinDark);
        Part(torso, "Ribcage_Chest", PrimitiveType.Sphere, new Vector3(0f, 0.37f, 0.01f), new Vector3(0.46f, 0.38f, 0.30f), Quaternion.identity, matTunic);
        // Lilitan perban mumi pas memeluk dada & pinggang (tanpa kapsul gepeng melebar)
        Part(torso, "Bandage_Chest_A", PrimitiveType.Cylinder, new Vector3(0f, 0.34f, 0.01f), new Vector3(0.47f, 0.055f, 0.31f), Quaternion.Euler(0f, 0f, 12f), matBandage);
        Part(torso, "Bandage_Chest_B", PrimitiveType.Cylinder, new Vector3(0f, 0.21f, 0.01f), new Vector3(0.40f, 0.055f, 0.27f), Quaternion.Euler(0f, 0f, -10f), matBandage);
        Part(torso, "Collar_Gold", PrimitiveType.Cylinder, new Vector3(0f, 0.54f, 0.01f), new Vector3(0.36f, 0.045f, 0.26f), Quaternion.Euler(8f, 0f, 0f), matGold);
        // Selendang bahu robek
        Part(torso, "Shoulder_Drape_L", PrimitiveType.Sphere, new Vector3(-0.26f, 0.47f, 0f), new Vector3(0.20f, 0.15f, 0.22f), Quaternion.Euler(0f, 0f, 16f), matBandage);
        Part(torso, "Shoulder_Drape_R", PrimitiveType.Sphere, new Vector3( 0.26f, 0.47f, 0f), new Vector3(0.20f, 0.15f, 0.22f), Quaternion.Euler(0f, 0f, -16f), matBandage);

        // 3. Leher & Kepala Zombie Gurun organik terpahat (tengkorak kering, rahang tirus, mata kuning menyala, kerudung gurun)
        head = NewPivot(torso, "Head", new Vector3(0f, 0.58f, 0.03f));
        Part(head, "Neck", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.08f, 0.14f), Quaternion.identity, matSkinDark);
        Part(head, "Cranium", PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0.01f), new Vector3(0.31f, 0.33f, 0.32f), Quaternion.identity, matSkin);
        Part(head, "Jaw_Gaunt", PrimitiveType.Sphere, new Vector3(0f, 0.10f, 0.045f), new Vector3(0.21f, 0.16f, 0.22f), Quaternion.identity, matSkinDark);

        // Rongga mata gelap & mata terkutuk kuning emas menyala (jelas terlihat di depan wajah)
        Part(head, "Socket_L", PrimitiveType.Sphere, new Vector3(-0.068f, 0.215f, 0.145f), new Vector3(0.072f, 0.054f, 0.038f), Quaternion.identity, matSocketDark);
        Part(head, "Socket_R", PrimitiveType.Sphere, new Vector3( 0.068f, 0.215f, 0.145f), new Vector3(0.072f, 0.054f, 0.038f), Quaternion.identity, matSocketDark);
        Part(head, "Eye_Glow_L", PrimitiveType.Sphere, new Vector3(-0.068f, 0.215f, 0.162f), new Vector3(0.042f, 0.032f, 0.024f), Quaternion.identity, matEyeGlow);
        Part(head, "Eye_Glow_R", PrimitiveType.Sphere, new Vector3( 0.068f, 0.215f, 0.162f), new Vector3(0.042f, 0.032f, 0.024f), Quaternion.identity, matEyeGlow);

        // Kerudung & balutan kepala gurun (posisinya mundur sedikit agar wajah & mata menyala selalu terlihat jelas)
        Part(head, "Headwrap_Top", PrimitiveType.Sphere, new Vector3(0f, 0.285f, -0.025f), new Vector3(0.33f, 0.22f, 0.33f), Quaternion.identity, matBandage);
        Part(head, "Hood_Back", PrimitiveType.Sphere, new Vector3(0f, 0.17f, -0.11f), new Vector3(0.32f, 0.30f, 0.16f), Quaternion.identity, matTunic);

        if (role == DesertHuskRole.Pharaoh)
        {
            // Mahkota Firaun Gurun untuk Boss Penjaga Agung
            Part(head, "Pharaoh_CrownBase", PrimitiveType.Cylinder, new Vector3(0f, 0.36f, 0.01f), new Vector3(0.36f, 0.07f, 0.36f), Quaternion.identity, matGold);
            Part(head, "Pharaoh_Crest", PrimitiveType.Capsule, new Vector3(0f, 0.48f, 0.08f), new Vector3(0.11f, 0.17f, 0.08f), Quaternion.Euler(-14f, 0f, 0f), matGold);
            Part(head, "Pharaoh_SunGem", PrimitiveType.Sphere, new Vector3(0f, 0.43f, 0.16f), new Vector3(0.09f, 0.11f, 0.06f), Quaternion.identity, matEyeGlow);
        }

        // 4. Lengan Kiri & Kanan organik (sendi bahu + siku + gelang perunggu + cakar / senjata)
        leftShoulder = NewPivot(torso, "LeftShoulder", new Vector3(-0.31f, 0.45f, 0f));
        Part(leftShoulder, "L_UpperArm", PrimitiveType.Capsule, new Vector3(0f, -0.16f, 0f), new Vector3(0.13f, 0.19f, 0.13f), Quaternion.identity, matSkin);
        Part(leftShoulder, "L_ArmBandage", PrimitiveType.Cylinder, new Vector3(0f, -0.14f, 0f), new Vector3(0.145f, 0.07f, 0.145f), Quaternion.identity, matBandage);
        leftElbow = NewPivot(leftShoulder, "LeftElbow", new Vector3(0f, -0.34f, 0f));
        Part(leftElbow, "L_Forearm", PrimitiveType.Capsule, new Vector3(0f, -0.15f, 0f), new Vector3(0.11f, 0.18f, 0.11f), Quaternion.identity, matBandage);
        Part(leftElbow, "L_Bracer", PrimitiveType.Cylinder, new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.06f, 0.13f), Quaternion.identity, matBronze);
        Part(leftElbow, "L_Hand", PrimitiveType.Sphere, new Vector3(0f, -0.33f, 0.02f), new Vector3(0.11f, 0.12f, 0.12f), Quaternion.identity, matSkinDark);

        rightShoulder = NewPivot(torso, "RightShoulder", new Vector3(0.31f, 0.45f, 0f));
        Part(rightShoulder, "R_UpperArm", PrimitiveType.Capsule, new Vector3(0f, -0.16f, 0f), new Vector3(0.13f, 0.19f, 0.13f), Quaternion.identity, matSkin);
        Part(rightShoulder, "R_ArmBandage", PrimitiveType.Cylinder, new Vector3(0f, -0.14f, 0f), new Vector3(0.145f, 0.07f, 0.145f), Quaternion.identity, matBandage);
        rightElbow = NewPivot(rightShoulder, "RightElbow", new Vector3(0f, -0.34f, 0f));
        Part(rightElbow, "R_Forearm", PrimitiveType.Capsule, new Vector3(0f, -0.15f, 0f), new Vector3(0.11f, 0.18f, 0.11f), Quaternion.identity, matBandage);
        Part(rightElbow, "R_Bracer", PrimitiveType.Cylinder, new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.06f, 0.13f), Quaternion.identity, matBronze);
        Part(rightElbow, "R_Hand", PrimitiveType.Sphere, new Vector3(0f, -0.33f, 0.02f), new Vector3(0.11f, 0.12f, 0.12f), Quaternion.identity, matSkinDark);

        if (role == DesertHuskRole.Pharaoh)
        {
            // Tongkat Matahari Firaun Kuno di tangan kanan
            var staff = NewPivot(rightElbow, "Pharaoh_Staff", new Vector3(0f, -0.33f, 0.08f));
            staff.localRotation = Quaternion.Euler(78f, 0f, 0f);
            Part(staff, "Staff_Shaft", PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.065f, 0.85f, 0.065f), Quaternion.identity, matBronze);
            Part(staff, "Staff_Collar", PrimitiveType.Sphere, new Vector3(0f, 1.15f, 0f), new Vector3(0.16f, 0.12f, 0.16f), Quaternion.identity, matGold);
            Part(staff, "Staff_Orb", PrimitiveType.Sphere, new Vector3(0f, 1.32f, 0f), new Vector3(0.20f, 0.24f, 0.20f), Quaternion.identity, matEyeGlow);
        }
        else if (role == DesertHuskRole.Guardian)
        {
            // Pedang Lengkung Gurun (Khopesh Perunggu) di tangan kanan
            var khopesh = NewPivot(rightElbow, "Desert_Khopesh", new Vector3(0f, -0.33f, 0.07f));
            khopesh.localRotation = Quaternion.Euler(75f, 0f, 0f);
            Part(khopesh, "Khopesh_Hilt", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.055f, 0.16f, 0.055f), Quaternion.identity, matBandage);
            Part(khopesh, "Khopesh_Guard", PrimitiveType.Sphere, new Vector3(0f, 0.18f, 0f), new Vector3(0.12f, 0.06f, 0.08f), Quaternion.identity, matGold);
            Part(khopesh, "Khopesh_BladeBase", PrimitiveType.Capsule, new Vector3(0f, 0.36f, 0.02f), new Vector3(0.045f, 0.22f, 0.09f), Quaternion.Euler(10f, 0f, 0f), matBronze);
            Part(khopesh, "Khopesh_BladeCurve", PrimitiveType.Capsule, new Vector3(0f, 0.64f, 0.11f), new Vector3(0.04f, 0.24f, 0.11f), Quaternion.Euler(32f, 0f, 0f), matBronze);
        }

        // 5. Kaki Kiri & Kanan organik berbalut kain & sandal kulit kuno
        leftHip = NewPivot(pelvis, "LeftHip", new Vector3(-0.13f, -0.06f, 0f));
        Part(leftHip, "L_Thigh", PrimitiveType.Capsule, new Vector3(0f, -0.22f, 0f), new Vector3(0.16f, 0.24f, 0.16f), Quaternion.identity, matTunic);
        leftKnee = NewPivot(leftHip, "LeftKnee", new Vector3(0f, -0.44f, 0f));
        Part(leftKnee, "L_Shin", PrimitiveType.Capsule, new Vector3(0f, -0.21f, 0f), new Vector3(0.13f, 0.23f, 0.13f), Quaternion.identity, matBandage);
        Part(leftKnee, "L_Foot", PrimitiveType.Sphere, new Vector3(0f, -0.42f, 0.06f), new Vector3(0.14f, 0.09f, 0.24f), Quaternion.identity, matSkinDark);

        rightHip = NewPivot(pelvis, "RightHip", new Vector3(0.13f, -0.06f, 0f));
        Part(rightHip, "R_Thigh", PrimitiveType.Capsule, new Vector3(0f, -0.22f, 0f), new Vector3(0.16f, 0.24f, 0.16f), Quaternion.identity, matTunic);
        rightKnee = NewPivot(rightHip, "RightKnee", new Vector3(0f, -0.44f, 0f));
        Part(rightKnee, "R_Shin", PrimitiveType.Capsule, new Vector3(0f, -0.21f, 0f), new Vector3(0.13f, 0.23f, 0.13f), Quaternion.identity, matBandage);
        Part(rightKnee, "R_Foot", PrimitiveType.Sphere, new Vector3(0f, -0.42f, 0.06f), new Vector3(0.14f, 0.09f, 0.24f), Quaternion.identity, matSkinDark);

        bodyRenderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        BuildFloatingHealthBar();
    }

    private void BuildFloatingHealthBar()
    {
        if (hpBarRoot != null) return;
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;

        var root = new GameObject("Husk_HPBar");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0f, 2.28f, 0f);
        hpBarRoot = root.transform;

        var bgMat = new Material(unlit);
        bgMat.color = new Color(0.08f, 0.06f, 0.05f, 0.85f);
        Part(hpBarRoot, "HP_BG", PrimitiveType.Quad, Vector3.zero, new Vector3(1.15f, 0.14f, 1f), Quaternion.identity, bgMat);

        var fillPivot = new GameObject("HP_FillPivot");
        fillPivot.transform.SetParent(hpBarRoot, false);
        fillPivot.transform.localPosition = new Vector3(-0.54f, 0f, -0.01f);
        hpBarFill = fillPivot.transform;

        var fillMat = new Material(unlit);
        fillMat.color = role == DesertHuskRole.Pharaoh ? new Color(1.00f, 0.72f, 0.14f) : new Color(0.92f, 0.24f, 0.20f);
        Part(hpBarFill, "HP_Fill", PrimitiveType.Quad, new Vector3(0.54f, 0f, 0f), new Vector3(1.08f, 0.09f, 1f), Quaternion.identity, fillMat);

        hpBarRoot.gameObject.SetActive(false);
    }

    private void UpdateHealthBarVisual()
    {
        if (hpBarRoot == null || hpBarFill == null) return;
        bool show = state != AIState.Dead && currentHealth < maxHealth - 0.5f;
        if (hpBarRoot.gameObject.activeSelf != show)
            hpBarRoot.gameObject.SetActive(show);
        if (!show) return;

        float ratio = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        hpBarFill.localScale = new Vector3(ratio, 1f, 1f);
        Camera cam = Camera.main;
        if (cam != null)
            hpBarRoot.rotation = Quaternion.LookRotation(hpBarRoot.position - cam.transform.position, Vector3.up);
    }

    private static Transform NewPivot(Transform parent, string name, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    private static void Part(Transform parent, string name, PrimitiveType type,
        Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        var rend = go.GetComponent<Renderer>();
        if (rend != null) rend.sharedMaterial = mat;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    private static void EnsureSharedMaterials()
    {
        if (matSkin != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        Texture2D skinTex = CreateGrainTex(64, new Color(0.56f, 0.50f, 0.36f), new Color(0.42f, 0.37f, 0.25f), 19);
        Texture2D bandageTex = CreateBandageTex(64, new Color(0.82f, 0.75f, 0.56f), new Color(0.62f, 0.53f, 0.36f));
        Texture2D tunicTex = CreateGrainTex(64, new Color(0.44f, 0.33f, 0.20f), new Color(0.30f, 0.22f, 0.13f), 73);

        matSkin = MakeMat(lit, "M_DesertHusk_Skin", new Color(0.58f, 0.52f, 0.38f), 0.18f, 0f, skinTex);
        matSkinDark = MakeMat(lit, "M_DesertHusk_SkinDark", new Color(0.40f, 0.35f, 0.25f), 0.15f, 0f, skinTex);
        matBandage = MakeMat(lit, "M_DesertHusk_Bandage", new Color(0.84f, 0.76f, 0.58f), 0.12f, 0f, bandageTex);
        matTunic = MakeMat(lit, "M_DesertHusk_Tunic", new Color(0.42f, 0.31f, 0.19f), 0.14f, 0f, tunicTex);
        matGold = MakeMat(lit, "M_DesertHusk_Gold", new Color(0.92f, 0.72f, 0.22f), 0.78f, 0.85f, null);
        matBronze = MakeMat(lit, "M_DesertHusk_Bronze", new Color(0.64f, 0.48f, 0.26f), 0.65f, 0.78f, null);
        matSocketDark = MakeMat(lit, "M_DesertHusk_Socket", new Color(0.06f, 0.04f, 0.03f), 0.1f, 0f, null);

        matEyeGlow = MakeMat(lit, "M_DesertHusk_EyeGlow", new Color(1.00f, 0.78f, 0.14f), 0.9f, 0f, null);
        matEyeGlow.EnableKeyword("_EMISSION");
        if (matEyeGlow.HasProperty("_EmissionColor"))
            matEyeGlow.SetColor("_EmissionColor", new Color(1.00f, 0.72f, 0.12f) * 3.2f);
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Texture2D tex)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (tex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
        }
        return m;
    }

    private static Texture2D CreateGrainTex(int size, Color a, Color b, int seed)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var rng = new System.Random(seed);
        var cols = new Color[size * size];
        for (int i = 0; i < cols.Length; i++)
            cols[i] = Color.Lerp(a, b, (float)rng.NextDouble());
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateBandageTex(int size, Color cloth, Color seam)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var cols = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            bool isSeam = (y % 10 == 0) || (y % 10 == 1);
            for (int x = 0; x < size; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.25f, y * 0.25f) * 0.22f;
                cols[y * size + x] = Color.Lerp(isSeam ? seam : cloth, seam, n);
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    public static DesertHuskAI SpawnSingle(DesertHuskRole role, Vector3 pos, float yawDeg, Transform parent, string nameOverride = null)
    {
        var go = new GameObject(string.IsNullOrEmpty(nameOverride) ? $"DesertHusk_{role}" : nameOverride);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        var ai = go.AddComponent<DesertHuskAI>();
        ai.role = role;
        ai.displayName = string.IsNullOrEmpty(nameOverride) ? "Zombie Gurun" : nameOverride;
        ai.ApplyRoleDefaults();

        // Bangun ulang visual sesuai peran (gunakan DestroyImmediate agar tidak pernah ada model ganda)
        if (ai.modelRoot != null) DestroyImmediate(ai.modelRoot.gameObject);
        if (ai.hpBarRoot != null) DestroyImmediate(ai.hpBarRoot.gameObject);
        ai.modelRoot = null;
        ai.hpBarRoot = null;
        ai.hpBarFill = null;
        ai.BuildOrganicHuskModel();

        if (role == DesertHuskRole.Pharaoh)
            go.transform.localScale = Vector3.one * 1.24f;

        if (EldaraWorldStore.IsPeacefulMode)
            go.SetActive(false);

        return ai;
    }

    private void PlayClip(AudioClip clip, float volume)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position + Vector3.up * 1.2f, volume);
    }

    private static AudioClip GetOrCreateGroanClip()
    {
        if (huskGroanClip != null) return huskGroanClip;
        const int sr = 22050;
        int n = Mathf.RoundToInt(sr * 0.65f);
        float[] buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float env = Mathf.Sin(Mathf.Min(1f, u / 0.15f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 2.4f);
            float f = Mathf.Lerp(135f, 82f, u);
            float rasp = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f * 1.52f * t) * 0.30f;
            buf[i] = Mathf.Clamp(rasp * env * 0.6f, -0.9f, 0.9f);
        }
        huskGroanClip = AudioClip.Create("Eldara_DesertHuskGroan", n, 1, sr, false);
        huskGroanClip.SetData(buf, 0);
        return huskGroanClip;
    }

    private static AudioClip GetOrCreateHitClip()
    {
        if (huskHitClip != null) return huskHitClip;
        const int sr = 22050;
        int n = Mathf.RoundToInt(sr * 0.22f);
        float[] buf = new float[n];
        var rng = new System.Random(404);
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float env = Mathf.Exp(-u * 6.5f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            buf[i] = Mathf.Clamp(noise * env * 0.65f, -0.9f, 0.9f);
        }
        huskHitClip = AudioClip.Create("Eldara_DesertHuskHit", n, 1, sr, false);
        huskHitClip.SetData(buf, 0);
        return huskHitClip;
    }

    private static AudioClip GetOrCreateDeathClip()
    {
        if (huskDeathClip != null) return huskDeathClip;
        const int sr = 22050;
        int n = Mathf.RoundToInt(sr * 0.85f);
        float[] buf = new float[n];
        var rng = new System.Random(808);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float env = Mathf.Exp(-u * 3.0f);
            float f = Mathf.Lerp(120f, 52f, u);
            float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.45f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
            buf[i] = Mathf.Clamp(tone * env * 0.72f, -0.9f, 0.9f);
        }
        huskDeathClip = AudioClip.Create("Eldara_DesertHuskDeath", n, 1, sr, false);
        huskDeathClip.SetData(buf, 0);
        return huskDeathClip;
    }
}
