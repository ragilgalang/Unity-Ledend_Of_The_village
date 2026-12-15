using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Eldara.AI.BehaviourTree;

public enum SwampWardenRole
{
    Stalker,
    ElderWarden
}

/// <summary>
/// Mob jahat baru HD organik khusus pelindung Kuil Relic Rawa Purba:
/// - Penjaga Lumut Rawa (Swamp Stalker) &amp; Tetua Rawa Penjaga Relic (Elder Bog Warden / Mini-Boss).
/// - Anatomi organik berlumut: tubuh kulit kayu &amp; batu lumut purba, inti rune toska bercahaya di dada,
///   jamur rawa bercahaya di bahu, tanduk ranting purba, mata cyan menyala, cakar akar / tombak rune.
/// - Mengikuti aturan HostileMobBase: hilang di Mode Damai &amp; tidak menyerang di Mode Kreatif.
/// - Mengimplementasikan IDamageable agar bisa diserang semua senjata Ki Wira.
/// </summary>
public class SwampBogWardenAI : HostileMobBase, IDamageable
{
    public SwampWardenRole role = SwampWardenRole.Stalker;
    public string displayName = "Penjaga Lumut Rawa";

    public float maxHealth = 82f;
    public float walkSpeed = 1.9f;
    public float chaseSpeed = 4.25f;
    public float attackRange = 2.55f;
    public float attackDamage = 11f;
    public float attackCooldown = 1.4f;
    public float detectRadius = 26f;
    public float leashRadius = 28f;

    private enum AIState { Patrol, Chase, Attack, Returning, Dead }
    private AIState state = AIState.Patrol;
    public override bool IsMobDead => state == AIState.Dead;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "PatrolSanctuary";
    private BTNode rootBT;
    private float frameDt;
    private bool frameCanTarget;
    private float frameDistPlayer;
    private float frameDistHome;

    private SwampBiomeGenerator swampGen;
    private Transform playerTr;
    private Health playerHealth;
    private CapsuleCollider bodyCol;

    private float currentHealth;
    private float attackTimer;
    private float attackAnimTimer;
    private float hitFlashTimer;
    private float deathTimer;
    private float patrolWaitTimer;
    private float walkCycle;
    private float currentSpeed;
    private Vector3 homePosition;
    private Vector3 patrolTarget;
    private bool orbitSanctuary;
    private float orbitAngle;
    private float orbitRadius = 15.5f;
    private float orbitDir = 1f;
    private float stuckTimer;
    private Vector3 lastProgressPos;
    private float avoidHoldTimer;
    private float avoidSign = 1f;

    // Anatomi artikulasi organik
    private Transform modelRoot;
    private Transform torsoPivot;
    private Transform headPivot;
    private Transform leftArmPivot;
    private Transform rightArmPivot;
    private Transform leftLegPivot;
    private Transform rightLegPivot;
    private Renderer[] bodyRenderers;
    private Color[] baseColors;

    // Health bar melayang
    private Transform hpBarRoot;
    private Transform hpBarFill;

    private static Material matBarkDark, matMossBody, matStoneArmor, matTealRune, matEyeGlow, matMushroomGlow, matBronze;
    private static AudioClip roarClip, hurtClip, deathClip;

    public static SwampBogWardenAI SpawnSingle(SwampWardenRole role, int index, Vector3 worldPos, float yaw, Transform parent, SwampBiomeGenerator gen,
                                               Vector3? sanctuaryOrbitCenter = null, float orbitRad = 15.5f)
    {
        var go = new GameObject(role == SwampWardenRole.ElderWarden ? $"Swamp_ElderWarden_{index:D2}" : $"Swamp_Stalker_{index:D2}");
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        var ai = go.AddComponent<SwampBogWardenAI>();
        ai.role = role;
        ai.swampGen = gen;
        ai.ConfigureByRole();
        if (sanctuaryOrbitCenter.HasValue)
        {
            ai.orbitSanctuary = true;
            ai.homePosition = sanctuaryOrbitCenter.Value;
            ai.orbitRadius = orbitRad;
            ai.orbitDir = (index % 2 == 0) ? 1f : -1f;
            Vector3 rel = worldPos - sanctuaryOrbitCenter.Value;
            ai.orbitAngle = Mathf.Atan2(rel.z, rel.x);
            ai.patrolTarget = worldPos;
            ai.leashRadius = 38f;
        }
        else
        {
            ai.homePosition = worldPos;
            ai.patrolTarget = worldPos;
        }
        ai.lastProgressPos = worldPos;
        ai.BuildOrganicVisual();
        return ai;
    }

    private void ConfigureByRole()
    {
        if (role == SwampWardenRole.ElderWarden)
        {
            displayName = "Tetua Rawa Penjaga Relic";
            maxHealth = 165f;
            walkSpeed = 1.65f;
            chaseSpeed = 3.85f;
            attackRange = 3.15f;
            attackDamage = 16f;
            attackCooldown = 1.65f;
            detectRadius = 28f;
            leashRadius = 26f;
        }
        else
        {
            displayName = "Penjaga Lumut Rawa";
            maxHealth = 82f;
            walkSpeed = 1.95f;
            chaseSpeed = 4.35f;
            attackRange = 2.45f;
            attackDamage = 11f;
            attackCooldown = 1.35f;
            detectRadius = 25f;
            leashRadius = 26f;
        }
        currentHealth = maxHealth;
    }

    private void Start()
    {
        if (currentHealth <= 0f) currentHealth = maxHealth;
        if (rootBT == null) BuildBehaviourTree();
    }

    /// <summary>
    /// Membangun Behaviour Tree untuk Penjaga Kuil Relic Rawa (Level 4 - SwampBiome):
    /// Prioritas 1: Kembali ke altar jika terlalu jauh atau target hilang
    /// Prioritas 2: Serangan beracun jika target dalam jangkauan serang
    /// Prioritas 3: Kejar penyusup yang memasuki radius deteksi kuil
    /// Prioritas 4: Patroli menjaga pelataran Kuil Relic Rawa
    /// </summary>
    private void BuildBehaviourTree()
    {
        var returnSeq = new BTSequence(
            new BTCondition(() => state == AIState.Returning || frameDistHome > leashRadius),
            new BTAction(() =>
            {
                state = AIState.Returning;
                currentActiveBranch = "ReturnToSanctuary";
                Vector3 returnDest = orbitSanctuary
                    ? homePosition + new Vector3(Mathf.Cos(orbitAngle) * orbitRadius, 0f, Mathf.Sin(orbitAngle) * orbitRadius)
                    : homePosition;
                if (Vector3.Distance(transform.position, returnDest) <= 2.4f)
                {
                    state = AIState.Patrol;
                    currentSpeed = 0f;
                    return NodeState.SUCCESS;
                }
                MoveToward(returnDest, walkSpeed * 1.25f, frameDt);
                return NodeState.RUNNING;
            })
        );

        var attackSeq = new BTSequence(
            new BTCondition(() => frameCanTarget && frameDistPlayer <= attackRange * 1.18f),
            new BTAction(() =>
            {
                state = AIState.Attack;
                currentActiveBranch = role == SwampWardenRole.ElderWarden ? "ElderWarden_HalberdStrike" : "Stalker_VenomClaw";
                FaceTarget(playerTr.position, frameDt * 8f);
                currentSpeed = 0f;
                if (attackTimer <= 0f) PerformAttack();
                return NodeState.RUNNING;
            })
        );

        var chaseSeq = new BTSequence(
            new BTCondition(() => frameCanTarget && (frameDistPlayer <= detectRadius || (state == AIState.Chase && frameDistPlayer <= detectRadius * 1.45f))),
            new BTAction(() =>
            {
                if (state != AIState.Chase && state != AIState.Attack)
                    PlayClip(GetOrCreateRoarClip(), 0.55f);
                state = AIState.Chase;
                currentActiveBranch = "ChaseIntruder";
                MoveToward(playerTr.position, chaseSpeed, frameDt);
                return NodeState.RUNNING;
            })
        );

        var patrolAct = new BTAction(() =>
        {
            state = AIState.Patrol;
            currentActiveBranch = "PatrolSanctuary";
            UpdatePatrol(frameDt);
            return NodeState.RUNNING;
        });

        rootBT = new BTSelector(returnSeq, attackSeq, chaseSeq, patrolAct);
    }

    public override void OnRestoredFromPeaceful()
    {
        if (state == AIState.Dead) return;
        state = AIState.Patrol;
        currentSpeed = 0f;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (state == AIState.Dead)
        {
            deathTimer += dt;
            if (modelRoot != null)
            {
                float t = Mathf.Clamp01(deathTimer / 0.65f);
                modelRoot.localRotation = Quaternion.Euler(t * 88f, 0f, 0f);
                modelRoot.localPosition = Vector3.down * (t * 0.45f);
            }
            if (deathTimer >= 2.2f) Destroy(gameObject);
            return;
        }

        if (attackTimer > 0f) attackTimer -= dt;
        if (attackAnimTimer > 0f) attackAnimTimer -= dt;
        UpdateHitFlash(dt);

        EnsurePlayerRef();

        frameDt = dt;
        frameCanTarget = !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && playerTr != null && (playerHealth == null || playerHealth.Current > 0f);
        frameDistPlayer = frameCanTarget ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        frameDistHome = Vector3.Distance(transform.position, homePosition);

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        SnapToGround();
        UpdateAnimation(dt);
        UpdateHealthBarVisual();
    }

    private void UpdatePatrol(float dt)
    {
        if (patrolWaitTimer > 0f)
        {
            patrolWaitTimer -= dt;
            currentSpeed = 0f;
            return;
        }
        Vector3 flat = patrolTarget - transform.position;
        flat.y = 0f;
        if (flat.magnitude < 1.8f || stuckTimer > 1.2f)
        {
            stuckTimer = 0f;
            if (orbitSanctuary)
            {
                // Berkeliling rapi di luar perimeter bangunan Kuil Relic (radius 13.5m - 18.5m)
                orbitAngle += orbitDir * Random.Range(0.55f, 1.05f);
                float rad = orbitRadius + Random.Range(-1.4f, 2.2f);
                patrolTarget = homePosition + new Vector3(Mathf.Cos(orbitAngle) * rad, 0f, Mathf.Sin(orbitAngle) * rad);
                patrolWaitTimer = Random.Range(0.4f, 1.4f);
            }
            else
            {
                patrolWaitTimer = Random.Range(1.2f, 2.6f);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float rad = Random.Range(5.0f, 13.0f);
                patrolTarget = homePosition + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
            }
            currentSpeed = 0f;
        }
        else
        {
            MoveToward(patrolTarget, walkSpeed, dt);
        }
    }

    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();

    private void MoveToward(Vector3 target, float speed, float dt)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        float dist = dir.magnitude;
        if (dist < 0.08f) { currentSpeed = 0f; return; }
        dir /= dist;

        // Jika sedang patroli mengelilingi kuil, dorong lembut keluar dari zona dalam bangunan (radius < 12.2m) agar tidak menabrak tembok!
        if (orbitSanctuary && state != AIState.Chase)
        {
            Vector3 fromCenter = transform.position - homePosition;
            fromCenter.y = 0f;
            float dCenter = fromCenter.magnitude;
            if (dCenter < 12.2f && dCenter > 0.01f)
            {
                dir = (dir + (fromCenter / dCenter) * 1.4f).normalized;
            }
        }

        Vector3 actualDir = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, dir, speed, dt, 0.65f, 1.0f, playerTr);
        if (actualDir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(actualDir, Vector3.up), Mathf.Clamp01(dt * 8.5f));
        currentSpeed = speed;
    }

    private void LegacySwampMoveUnused(Vector3 target, float speed, float dt)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        float dist = dir.magnitude;
        if (dist < 0.08f) { currentSpeed = 0f; return; }
        dir /= dist;

        if (orbitSanctuary && state != AIState.Chase)
        {
            Vector3 fromCenter = transform.position - homePosition;
            fromCenter.y = 0f;
            float dCenter = fromCenter.magnitude;
            if (dCenter < 12.2f && dCenter > 0.01f)
            {
                dir = (dir + (fromCenter / dCenter) * 1.4f).normalized;
            }
        }

        // Hindari tembok/pilar dengan luncuran sejajar permukaan (tangent slide) agar TIDAK PERNAH bergetar!
        if (avoidHoldTimer > 0f) avoidHoldTimer -= dt;
        Vector3 origin = transform.position + Vector3.up * 1.05f;
        if (Physics.SphereCast(origin, 0.42f, dir, out RaycastHit wallHit, 1.35f, ~0, QueryTriggerInteraction.Ignore)
            && wallHit.collider != bodyCol && !wallHit.transform.IsChildOf(transform))
        {
            Vector3 n = wallHit.normal; n.y = 0f;
            if (n.sqrMagnitude > 0.001f)
            {
                n.Normalize();
                Vector3 tangent = Vector3.Cross(Vector3.up, n);
                if (avoidHoldTimer <= 0f)
                {
                    avoidSign = Vector3.Dot(tangent, dir) >= 0f ? 1f : -1f;
                    avoidHoldTimer = 0.65f;
                }
                dir = (tangent * avoidSign + n * 0.28f).normalized;
            }
        }

        // Cek lagi apakah arah luncuran benar-benar bebas (mencegah getar di sudut tembok)
        if (Physics.SphereCast(origin, 0.36f, dir, out RaycastHit blockHit, 0.75f, ~0, QueryTriggerInteraction.Ignore)
            && blockHit.collider != bodyCol && !blockHit.transform.IsChildOf(transform))
        {
            stuckTimer += dt;
            currentSpeed = 0f;
            return;
        }

        FaceTarget(transform.position + dir, dt * 6.5f);
        transform.position += dir * (speed * dt);
        currentSpeed = speed;

        if ((transform.position - lastProgressPos).sqrMagnitude > 0.35f * 0.35f)
        {
            lastProgressPos = transform.position;
            stuckTimer = 0f;
        }
        else
        {
            stuckTimer += dt * 0.5f;
        }
    }

    private void FaceTarget(Vector3 target, float lerpSpeed)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, Mathf.Clamp01(lerpSpeed));
    }

    private void SnapToGround()
    {
        Vector3 pos = transform.position;
        var hits = Physics.RaycastAll(pos + Vector3.up * 2.2f, Vector3.down, 6.0f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            if (col == null || col == bodyCol || col is CapsuleCollider || col.transform.IsChildOf(transform)) continue;
            if (hits[i].point.y <= pos.y + 1.15f && hits[i].point.y > bestY)
                bestY = hits[i].point.y;
        }
        if (bestY > float.MinValue + 1f)
        {
            pos.y = Mathf.Lerp(pos.y, bestY, 0.35f);
            transform.position = pos;
            return;
        }
        if (swampGen != null)
        {
            float gy = Mathf.Max(0.05f, swampGen.Height(pos.x, pos.z));
            pos.y = Mathf.Lerp(pos.y, gy, 0.35f);
            transform.position = pos;
        }
    }

    private void PerformAttack()
    {
        attackTimer = attackCooldown;
        attackAnimTimer = 0.45f;

        if (playerTr != null && playerHealth != null && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode)
        {
            float d = Vector3.Distance(transform.position, playerTr.position);
            if (d <= attackRange * 1.25f)
            {
                GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 1.0f, attackDamage, isPoison: true);
                EldaraGameplayFx.SpawnBurst(playerTr.position + Vector3.up * 1.0f,
                    new Color(0.18f, 0.94f, 0.76f), new Color(0.14f, 0.48f, 0.28f), 12, 2.8f, 0.09f, 0.48f);
            }
        }
        PlayClip(GetOrCreateRoarClip(), 0.55f);
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;

        currentHealth -= amount;
        hitFlashTimer = 0.16f;
        ApplyHitFlash(true);

        Vector3 hitPos = transform.position + Vector3.up * 1.35f;
        EldaraGameplayFx.SpawnBurst(hitPos,
            new Color(0.20f, 0.95f, 0.78f), new Color(0.18f, 0.36f, 0.18f), 14, 3.2f, 0.09f, 0.5f);

        if (!ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && playerTr != null && state != AIState.Chase && state != AIState.Attack)
            state = AIState.Chase;

        // Knockback ringan
        if (playerTr != null)
        {
            Vector3 away = transform.position - playerTr.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f)
                transform.position += away.normalized * (role == SwampWardenRole.ElderWarden ? 0.35f : 0.65f);
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
        else
        {
            PlayClip(GetOrCreateHurtClip(), 0.65f);
        }
    }

    private void Die()
    {
        state = AIState.Dead;
        currentHealth = 0f;
        deathTimer = 0f;
        if (bodyCol != null) bodyCol.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        Vector3 fxPos = transform.position + Vector3.up * 1.3f;
        EldaraGameplayFx.SpawnBurst(fxPos,
            new Color(0.20f, 0.98f, 0.82f), new Color(0.12f, 0.44f, 0.24f),
            role == SwampWardenRole.ElderWarden ? 38 : 22, 4.5f, 0.12f, 0.85f);
        PlayClip(GetOrCreateDeathClip(), 0.80f);

        if (Inventory.Instance != null)
        {
            if (role == SwampWardenRole.ElderWarden)
            {
                Inventory.Instance.Add("relic_shard", 1, showToast: false);
                Inventory.Instance.Add("gold_ingot", 3, showToast: false);
                HotbarHUD.AddExperience(140f);
                InventoryUI.ShowToast("<color=#52F2D4>Tetua Rawa Penjaga Relic dikalahkan!</color> (+1 Pecahan Relik, +3 Emas, +140 XP)");
            }
            else
            {
                Inventory.Instance.Add("crystal", 1, showToast: false);
                HotbarHUD.AddExperience(45f);
                InventoryUI.ShowToast("<color=#72F2B8>Penjaga Lumut Rawa dikalahkan!</color> (+1 Kristal, +45 XP)");
            }
        }
    }

    private void EnsurePlayerRef()
    {
        if (playerTr != null && playerHealth != null) return;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTr = pc.transform;
            playerHealth = pc.GetComponent<Health>();
        }
    }

    private void UpdateAnimation(float dt)
    {
        if (torsoPivot == null) return;
        float speedRatio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, chaseSpeed));
        walkCycle += dt * (2.2f + speedRatio * 6.5f);

        float legSwing = Mathf.Sin(walkCycle) * 32f * speedRatio;
        float idleBreath = Mathf.Sin(Time.time * 2.2f) * 3.5f;

        if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
        if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
        torsoPivot.localRotation = Quaternion.Euler(8f + speedRatio * 10f + idleBreath * 0.4f, 0f, Mathf.Sin(walkCycle * 0.5f) * 3.5f * speedRatio);

        if (attackAnimTimer > 0f)
        {
            float swing = Mathf.Sin((1f - attackAnimTimer / 0.45f) * Mathf.PI);
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(-115f * swing, 0f, -12f);
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-55f * swing, 0f, 14f);
        }
        else
        {
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-legSwing * 0.7f - 10f, 0f, 10f + idleBreath * 0.5f);
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(legSwing * 0.7f - 12f, 0f, -10f - idleBreath * 0.5f);
        }
    }

    private void UpdateHitFlash(float dt)
    {
        if (hitFlashTimer <= 0f) return;
        hitFlashTimer -= dt;
        if (hitFlashTimer <= 0f) ApplyHitFlash(false);
    }

    private void ApplyHitFlash(bool flash)
    {
        if (bodyRenderers == null || baseColors == null) return;
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            var r = bodyRenderers[i];
            if (r == null || r.sharedMaterial == null) continue;
            if (r.name.Contains("HpBar") || r.name.Contains("Eye") || r.name.Contains("Rune")) continue;
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            Color c = flash ? new Color(0.75f, 1.0f, 0.92f) : baseColors[i];
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
        }
    }

    // ------------------------------------------------------------------ Model Organik HD

    private void BuildOrganicVisual()
    {
        EnsureSharedMaterials();
        bool isBoss = role == SwampWardenRole.ElderWarden;
        float s = isBoss ? 1.34f : 1.02f;

        var mr = new GameObject("SwampWarden_Model").transform;
        mr.SetParent(transform, false);
        mr.localScale = Vector3.one * s;
        modelRoot = mr;

        // Kaki artikulasi berakar lumut
        leftLegPivot = MakePivot(mr, "Leg_L", new Vector3(-0.28f, 0.95f, 0f));
        Part(leftLegPivot, "Thigh_L", PrimitiveType.Capsule, new Vector3(0f, -0.26f, 0f), new Vector3(0.30f, 0.34f, 0.30f), Quaternion.identity, matBarkDark);
        Part(leftLegPivot, "Shin_L",  PrimitiveType.Capsule, new Vector3(0f, -0.68f, 0.04f), new Vector3(0.24f, 0.32f, 0.26f), Quaternion.Euler(6f, 0f, 0f), matMossBody);

        rightLegPivot = MakePivot(mr, "Leg_R", new Vector3(0.28f, 0.95f, 0f));
        Part(rightLegPivot, "Thigh_R", PrimitiveType.Capsule, new Vector3(0f, -0.26f, 0f), new Vector3(0.30f, 0.34f, 0.30f), Quaternion.identity, matBarkDark);
        Part(rightLegPivot, "Shin_R",  PrimitiveType.Capsule, new Vector3(0f, -0.68f, 0.04f), new Vector3(0.24f, 0.32f, 0.26f), Quaternion.Euler(6f, 0f, 0f), matMossBody);

        // Tubuh organik membungkuk berotot kayu-lumut + inti rune bercahaya di dada
        torsoPivot = MakePivot(mr, "Torso", new Vector3(0f, 0.96f, 0f));
        Part(torsoPivot, "Waist", PrimitiveType.Capsule, new Vector3(0f, 0.22f, 0f), new Vector3(0.56f, 0.30f, 0.44f), Quaternion.identity, matBarkDark);
        Part(torsoPivot, "Chest", PrimitiveType.Sphere,  new Vector3(0f, 0.68f, 0.05f), new Vector3(0.95f, 0.78f, 0.68f), Quaternion.identity, matMossBody);
        Part(torsoPivot, "RuneCore", PrimitiveType.Sphere, new Vector3(0f, 0.68f, 0.34f), new Vector3(0.32f, 0.36f, 0.14f), Quaternion.identity, matTealRune);

        // Bahu batu berlumut & jamur bercahaya tumbuh di punggung
        Part(torsoPivot, "Pauldron_L", PrimitiveType.Sphere, new Vector3(-0.52f, 0.88f, 0.02f), new Vector3(0.46f, 0.36f, 0.44f), Quaternion.Euler(0f, 0f, 18f), matStoneArmor);
        Part(torsoPivot, "Pauldron_R", PrimitiveType.Sphere, new Vector3( 0.52f, 0.88f, 0.02f), new Vector3(0.46f, 0.36f, 0.44f), Quaternion.Euler(0f, 0f, -18f), matStoneArmor);
        Part(torsoPivot, "BackShroom_1", PrimitiveType.Sphere, new Vector3(-0.34f, 1.08f, -0.22f), new Vector3(0.30f, 0.14f, 0.30f), Quaternion.Euler(-22f, 0f, 15f), matMushroomGlow);
        Part(torsoPivot, "BackShroom_2", PrimitiveType.Sphere, new Vector3( 0.28f, 1.02f, -0.26f), new Vector3(0.24f, 0.12f, 0.24f), Quaternion.Euler(-18f, 0f, -12f), matMushroomGlow);

        // Kepala bertopeng kayu purba + mata cyan-toska menyala + tanduk ranting
        headPivot = MakePivot(torsoPivot, "Head", new Vector3(0f, 1.15f, 0.14f));
        Part(headPivot, "Skull", PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0.04f), new Vector3(0.50f, 0.54f, 0.52f), Quaternion.identity, matStoneArmor);
        Part(headPivot, "Jaw",   PrimitiveType.Capsule, new Vector3(0f, -0.05f, 0.16f), new Vector3(0.30f, 0.16f, 0.24f), Quaternion.Euler(20f, 0f, 0f), matBarkDark);
        Part(headPivot, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.12f, 0.18f, 0.26f), new Vector3(0.11f, 0.07f, 0.08f), Quaternion.identity, matEyeGlow);
        Part(headPivot, "Eye_R", PrimitiveType.Sphere, new Vector3( 0.12f, 0.18f, 0.26f), new Vector3(0.11f, 0.07f, 0.08f), Quaternion.identity, matEyeGlow);

        // Tanduk cabang purba (lebih besar & bercabang pada Tetua Rawa!)
        float hornScale = isBoss ? 1.45f : 0.95f;
        for (int side = -1; side <= 1; side += 2)
        {
            Part(headPivot, $"HornMain_{side}", PrimitiveType.Capsule,
                new Vector3(side * 0.26f, 0.44f, -0.04f), new Vector3(0.08f, 0.34f * hornScale, 0.08f),
                Quaternion.Euler(-18f, 0f, -side * 34f), matBarkDark);
            Part(headPivot, $"HornTip_{side}", PrimitiveType.Capsule,
                new Vector3(side * 0.42f, 0.64f * hornScale, -0.08f), new Vector3(0.055f, 0.24f * hornScale, 0.055f),
                Quaternion.Euler(-10f, 0f, -side * 12f), isBoss ? matTealRune : matBarkDark);
        }

        // Lengan panjang berakar + cakar / Tombak Rune Rawa pada Mini-Boss
        leftArmPivot = MakePivot(torsoPivot, "Arm_L", new Vector3(-0.56f, 0.82f, 0.02f));
        Part(leftArmPivot, "UpperArm_L", PrimitiveType.Capsule, new Vector3(-0.04f, -0.32f, 0f), new Vector3(0.24f, 0.38f, 0.24f), Quaternion.identity, matBarkDark);
        Part(leftArmPivot, "Forearm_L",  PrimitiveType.Capsule, new Vector3(-0.04f, -0.78f, 0.10f), new Vector3(0.22f, 0.36f, 0.22f), Quaternion.Euler(-16f, 0f, 0f), matMossBody);
        Part(leftArmPivot, "Claw_L",     PrimitiveType.Capsule, new Vector3(-0.04f, -1.12f, 0.22f), new Vector3(0.12f, 0.22f, 0.12f), Quaternion.Euler(-38f, 0f, 0f), matTealRune);

        rightArmPivot = MakePivot(torsoPivot, "Arm_R", new Vector3(0.56f, 0.82f, 0.02f));
        Part(rightArmPivot, "UpperArm_R", PrimitiveType.Capsule, new Vector3(0.04f, -0.32f, 0f), new Vector3(0.24f, 0.38f, 0.24f), Quaternion.identity, matBarkDark);
        Part(rightArmPivot, "Forearm_R",  PrimitiveType.Capsule, new Vector3(0.04f, -0.78f, 0.10f), new Vector3(0.22f, 0.36f, 0.22f), Quaternion.Euler(-16f, 0f, 0f), matMossBody);

        if (isBoss)
        {
            // Tombak Rune Rawa Kuno di tangan kanan Tetua Rawa
            Part(rightArmPivot, "Halberd_Shaft", PrimitiveType.Cylinder, new Vector3(0.06f, -0.92f, 0.55f), new Vector3(0.07f, 1.35f, 0.07f), Quaternion.Euler(78f, 0f, 0f), matBronze);
            Part(rightArmPivot, "Halberd_Blade", PrimitiveType.Cube,     new Vector3(0.06f, -0.66f, 1.72f), new Vector3(0.06f, 0.42f, 0.68f), Quaternion.Euler(12f, 0f, 0f), matTealRune);
        }
        else
        {
            Part(rightArmPivot, "Claw_R", PrimitiveType.Capsule, new Vector3(0.04f, -1.12f, 0.22f), new Vector3(0.12f, 0.22f, 0.12f), Quaternion.Euler(-38f, 0f, 0f), matTealRune);
        }

        // Collider badan untuk serangan & fisika
        bodyCol = gameObject.AddComponent<CapsuleCollider>();
        bodyCol.center = new Vector3(0f, 1.25f * s, 0f);
        bodyCol.radius = 0.55f * s;
        bodyCol.height = 2.5f * s;

        bodyRenderers = mr.GetComponentsInChildren<Renderer>(true);
        baseColors = new Color[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            var m = bodyRenderers[i].sharedMaterial;
            baseColors[i] = (m != null && m.HasProperty("_BaseColor")) ? m.GetColor("_BaseColor") : Color.white;
        }

        BuildFloatingHealthBar(s);
    }

    private void BuildFloatingHealthBar(float s)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;

        var root = new GameObject("HpBarRoot").transform;
        root.SetParent(transform, false);
        root.localPosition = new Vector3(0f, 2.75f * s, 0f);
        hpBarRoot = root;

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "HpBarBg";
        bg.transform.SetParent(root, false);
        bg.transform.localScale = new Vector3(1.25f, 0.14f, 1f);
        Destroy(bg.GetComponent<Collider>());
        var bgMat = new Material(unlit);
        bgMat.color = new Color(0.06f, 0.09f, 0.08f, 0.85f);
        if (bgMat.HasProperty("_BaseColor")) bgMat.SetColor("_BaseColor", bgMat.color);
        bg.GetComponent<Renderer>().sharedMaterial = bgMat;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fill.name = "HpBarFill";
        fill.transform.SetParent(root, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fill.transform.localScale = new Vector3(1.18f, 0.09f, 1f);
        Destroy(fill.GetComponent<Collider>());
        var fMat = new Material(unlit);
        Color fc = role == SwampWardenRole.ElderWarden ? new Color(0.18f, 0.96f, 0.80f) : new Color(0.32f, 0.88f, 0.48f);
        fMat.color = fc;
        if (fMat.HasProperty("_BaseColor")) fMat.SetColor("_BaseColor", fc);
        fill.GetComponent<Renderer>().sharedMaterial = fMat;
        hpBarFill = fill.transform;

        root.gameObject.SetActive(false);
    }

    private void UpdateHealthBarVisual()
    {
        if (hpBarRoot == null || hpBarFill == null) return;
        bool show = state != AIState.Dead && currentHealth < maxHealth - 0.5f;
        if (hpBarRoot.gameObject.activeSelf != show) hpBarRoot.gameObject.SetActive(show);
        if (!show) return;

        var cam = Camera.main;
        if (cam != null) hpBarRoot.rotation = cam.transform.rotation;
        float ratio = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        hpBarFill.localScale = new Vector3(1.18f * ratio, 0.09f, 1f);
        hpBarFill.localPosition = new Vector3(-0.59f * (1f - ratio), 0f, -0.01f);
    }

    private static Transform MakePivot(Transform parent, string name, Vector3 lp)
    {
        var g = new GameObject(name).transform;
        g.SetParent(parent, false);
        g.localPosition = lp;
        return g;
    }

    private static void Part(Transform parent, string name, PrimitiveType type, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = lr;
        g.transform.localScale = ls;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void EnsureSharedMaterials()
    {
        if (matBarkDark != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        matBarkDark     = MakeMat(lit, "M_Warden_Bark",    new Color(0.18f, 0.16f, 0.13f), 0.14f, 0.0f);
        matMossBody     = MakeMat(lit, "M_Warden_Moss",    new Color(0.16f, 0.30f, 0.18f), 0.18f, 0.0f);
        matStoneArmor   = MakeMat(lit, "M_Warden_Stone",   new Color(0.24f, 0.29f, 0.25f), 0.24f, 0.1f);
        matBronze       = MakeMat(lit, "M_Warden_Bronze",  new Color(0.36f, 0.56f, 0.45f), 0.72f, 0.8f);
        matTealRune     = MakeMat(lit, "M_Warden_Rune",    new Color(0.18f, 0.96f, 0.80f), 0.85f, 0.1f, new Color(0.18f, 0.96f, 0.80f) * 3.0f);
        matEyeGlow      = MakeMat(lit, "M_Warden_Eye",     new Color(0.45f, 1.00f, 0.88f), 0.90f, 0.0f, new Color(0.35f, 1.00f, 0.85f) * 3.8f);
        matMushroomGlow = MakeMat(lit, "M_Warden_Shroom",  new Color(0.20f, 0.92f, 0.76f), 0.50f, 0.0f, new Color(0.18f, 0.92f, 0.76f) * 2.2f);
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Color? emis = null)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (emis.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emis.Value);
        }
        return m;
    }

    private void PlayClip(AudioClip clip, float vol)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position + Vector3.up * 1.4f, vol);
    }

    private static AudioClip GetOrCreateRoarClip()
    {
        if (roarClip != null) return roarClip;
        int sr = 16000, n = (int)(sr * 0.45f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float f = Mathf.Lerp(115f, 62f, t / 0.45f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * f * 1.5f * t) * 0.3f) * Mathf.Exp(-t * 4.5f) * 0.4f;
        }
        roarClip = AudioClip.Create("SwampWardenRoar", n, 1, sr, false);
        roarClip.SetData(d, 0);
        return roarClip;
    }

    private static AudioClip GetOrCreateHurtClip()
    {
        if (hurtClip != null) return hurtClip;
        int sr = 16000, n = (int)(sr * 0.22f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            d[i] = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 95f, t / 0.22f) * t) * Mathf.Exp(-t * 9f) * 0.4f;
        }
        hurtClip = AudioClip.Create("SwampWardenHurt", n, 1, sr, false);
        hurtClip.SetData(d, 0);
        return hurtClip;
    }

    private static AudioClip GetOrCreateDeathClip()
    {
        if (deathClip != null) return deathClip;
        int sr = 16000, n = (int)(sr * 0.65f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            d[i] = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 42f, t / 0.65f) * t) * Mathf.Exp(-t * 3.5f) * 0.45f;
        }
        deathClip = AudioClip.Create("SwampWardenDeath", n, 1, sr, false);
        deathClip.SetData(d, 0);
        return deathClip;
    }
}

/// <summary>
/// Spawner otomatis mob jahat rawa (Penjaga Lumut Rawa &amp; Tetua Rawa) di seluruh peta SwampBiome,
/// sehingga mob jahat rawa muncul berkeliaran di seluruh bioma rawa, tidak hanya di sekitar Kuil Relic!
/// </summary>
public class SwampBiomeWildMobSpawner : MonoBehaviour
{
    public SwampBiomeGenerator swampGen;
    public Vector3 sanctuaryCenter;

    private readonly List<SwampBogWardenAI> wildMobs = new List<SwampBogWardenAI>(12);
    private PlayerController cachedPlayer;
    private float spawnTimer = 2.0f;
    private int spawnCounter;
    private const int MaxWildMobs = 10;

    private void Update()
    {
        if (!Application.isPlaying) return;
        spawnTimer -= Time.deltaTime;
        if (spawnTimer > 0f) return;
        spawnTimer = 4.5f;

        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();
        if (cachedPlayer == null) return;

        Vector3 playerPos = cachedPlayer.transform.position;

        for (int i = wildMobs.Count - 1; i >= 0; i--)
        {
            var m = wildMobs[i];
            if (m == null || m.IsMobDead)
            {
                wildMobs.RemoveAt(i);
                continue;
            }
            if ((m.transform.position - playerPos).sqrMagnitude > 115f * 115f)
            {
                Destroy(m.gameObject);
                wildMobs.RemoveAt(i);
            }
        }

        if (wildMobs.Count >= MaxWildMobs) return;

        float halfLimit = swampGen != null ? (swampGen.worldSize * 0.46f) : 210f;
        int toSpawn = Mathf.Min(2, MaxWildMobs - wildMobs.Count);

        for (int s = 0; s < toSpawn; s++)
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(22f, 54f);
                float wx = playerPos.x + Mathf.Cos(ang) * dist;
                float wz = playerPos.z + Mathf.Sin(ang) * dist;

                if (Mathf.Abs(wx) > halfLimit || Mathf.Abs(wz) > halfLimit) continue;
                // Jaga zona aman portal kedatangan (-2, 9) & jangan spawn di dalam bangunan Kuil Relic
                if (Vector2.Distance(new Vector2(wx, wz), new Vector2(-2f, 9f)) < 20f) continue;
                if (Vector2.Distance(new Vector2(wx, wz), new Vector2(sanctuaryCenter.x, sanctuaryCenter.z)) < 18f) continue;

                float wy = swampGen != null ? swampGen.Height(wx, wz) : 0.3f;
                if (wy < 0.08f) continue; // hindari dasar rawa yang terlalu dalam

                spawnCounter++;
                SwampWardenRole role = (spawnCounter % 6 == 0) ? SwampWardenRole.ElderWarden : SwampWardenRole.Stalker;
                var mob = SwampBogWardenAI.SpawnSingle(role, 100 + spawnCounter, new Vector3(wx, wy, wz), Random.Range(0f, 360f), transform, swampGen);
                wildMobs.Add(mob);
                break;
            }
        }
    }
}
