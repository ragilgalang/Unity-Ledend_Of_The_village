using System.Collections.Generic;
using UnityEngine;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Proyektil Anak Panah Goblin HD (ditembakkan oleh Goblin Pemanah maupun Penunggang Ravager).
/// Meluncur parabolik dengan bulu ekor &amp; ujung besi tajam, dapat mengenai Ki Wira maupun Golem Penjaga Desa.
/// </summary>
public class GoblinArrowProjectile : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private Transform shooter;
    private float life = 4.0f;

    private Transform cachedPlayerTr;
    private Health cachedPlayerHealth;

    private static Material matShaft;
    private static Material matTip;
    private static Material matFletch;

    public static void Spawn(Vector3 origin, Vector3 targetPoint, float dmg, Transform owner)
    {
        EnsureMats();

        Vector3 toTarget = targetPoint - origin;
        float horizDist = new Vector2(toTarget.x, toTarget.z).magnitude;
        const float speed = 21.5f;
        float flightTime = Mathf.Clamp(horizDist / speed, 0.12f, 1.45f);
        // Kompensasi gravitasi agar panah melengkung akurat ke sasaran
        const float grav = 7.2f;
        Vector3 launchVel = new Vector3(
            toTarget.x / flightTime,
            (toTarget.y + 0.5f * grav * flightTime * flightTime) / flightTime,
            toTarget.z / flightTime);

        var root = new GameObject("GoblinArrowProjectile");
        root.transform.position = origin;
        if (launchVel.sqrMagnitude > 0.01f)
            root.transform.rotation = Quaternion.LookRotation(launchVel.normalized);

        // Batang kayu panah
        MakePart(PrimitiveType.Cylinder, root.transform, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.032f, 0.36f, 0.032f), matShaft);
        // Mata panah besi runcing berpendar samar agar jelas terlihat pemain
        MakePart(PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, 0.38f), new Vector3(45f, 0f, 0f), new Vector3(0.055f, 0.06f, 0.11f), matTip);
        // Bulu ekor (fletching) merah-putih
        MakePart(PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, -0.32f), new Vector3(0f, 0f, 45f), new Vector3(0.11f, 0.02f, 0.15f), matFletch);
        MakePart(PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, -0.32f), new Vector3(0f, 0f, -45f), new Vector3(0.11f, 0.02f, 0.15f), matFletch);

        var proj = root.AddComponent<GoblinArrowProjectile>();
        proj.velocity = launchVel;
        proj.damage = dmg;
        proj.shooter = owner;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            proj.cachedPlayerTr = pc.transform;
            proj.cachedPlayerHealth = pc.GetComponent<Health>()
                ?? pc.GetComponentInChildren<Health>()
                ?? pc.GetComponentInParent<Health>();
        }

        EldaraGameplayFx.SpawnBurst(origin, new Color(0.95f, 0.85f, 0.55f), new Color(0.75f, 0.55f, 0.25f), 4, 1.8f, 0.04f, 0.22f);
    }

    private static void EnsureMats()
    {
        if (matShaft != null) return;
        matShaft  = EldaraGameplayFx.CreateLitMaterial(new Color(0.42f, 0.27f, 0.14f), 0.18f);
        matTip    = EldaraGameplayFx.CreateLitMaterial(new Color(0.95f, 0.52f, 0.18f), 0.72f);
        matFletch = EldaraGameplayFx.CreateLitMaterial(new Color(0.92f, 0.22f, 0.18f), 0.20f);
    }

    private static void MakePart(PrimitiveType pt, Transform p, Vector3 lp, Vector3 rot, Vector3 sc, Material m)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = Quaternion.Euler(rot);
        g.transform.localScale = sc;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        velocity.y -= 7.2f * dt;
        Vector3 prev = transform.position;
        Vector3 next = prev + velocity * dt;
        Vector3 step = next - prev;
        float dist = step.magnitude;

        if (velocity.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(velocity.normalized);

        // 1. Cek kena pemain (Ki Wira)
        if (cachedPlayerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            Vector3 torso = cachedPlayerTr.position + Vector3.up * 1.05f;
            if (DistToSegSq(torso, prev, next) <= 0.86f * 0.86f)
            {
                GoblinWildAI.ApplyDamageToPlayer(cachedPlayerHealth, torso, damage, isPoison: false);
                EldaraGameplayFx.SpawnBurst(torso, new Color(1f, 0.65f, 0.25f), new Color(0.9f, 0.2f, 0.15f), 8, 2.8f, 0.06f, 0.35f);
                Destroy(gameObject);
                return;
            }
        }

        // 2. Cek kena Golem Penjaga Desa atau tembok padat
        if (dist > 0.001f && Physics.Raycast(prev, step / dist, out RaycastHit hit, dist + 0.15f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (shooter != null && hit.collider.transform.root == shooter.root) { transform.position = next; return; }
            if (hit.collider.GetComponentInParent<GoblinWildAI>() != null || hit.collider.GetComponentInParent<GoblinRavagerAI>() != null)
            {
                transform.position = next;
                return;
            }

            var golem = hit.collider.GetComponentInParent<VillageGuardianGolem>();
            if (golem != null && golem.IsAlive)
            {
                golem.TakeGoblinDamage(damage, prev);
                EldaraGameplayFx.SpawnBurst(hit.point, new Color(1f, 0.78f, 0.32f), new Color(0.8f, 0.85f, 0.95f), 8, 2.5f, 0.06f, 0.3f);
                Destroy(gameObject);
                return;
            }

            EldaraGameplayFx.SpawnBurst(hit.point, new Color(0.75f, 0.68f, 0.56f), new Color(0.45f, 0.36f, 0.26f), 5, 1.8f, 0.05f, 0.25f);
            Destroy(gameObject);
            return;
        }

        transform.position = next;
    }

    private static float DistToSegSq(Vector3 pt, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.00001f) return (pt - a).sqrMagnitude;
        float t = Mathf.Clamp01(Vector3.Dot(pt - a, ab) / lenSq);
        Vector3 closest = a + ab * t;
        return (pt - closest).sqrMagnitude;
    }
}

/// <summary>
/// Ravager Penyerbu HD (non-kotak, terinspirasi Minecraft Ravager) khusus Raid Goblin Desa:
/// - Tubuh banteng tempur raksasa berlapis zirah besi &amp; tanduk melengkung + pelana kulit.
/// - Ditunggangi oleh Goblin Pemanah (Range Attack menggunakan Busur &amp; Anak Panah).
/// - Jika Ravager tumbang, penunggang Goblin Pemanah langsung melompat turun dan terus bertarung!
/// - Dilengkapi Behaviour Tree &amp; navigasi 10-arah kipas anti-stuck terhadap tembok/tiang/rumah.
/// </summary>
public class GoblinRavagerAI : HostileMobBase, IDamageable
{
    public static readonly List<GoblinRavagerAI> ActiveRavagers = new List<GoblinRavagerAI>();

    public string displayName = "Ravager Penyerbu Goblin";
    public float maxHealth = 220f;
    public float walkSpeed = 2.6f;
    public float chargeSpeed = 5.4f;
    public float meleeRange = 3.15f;
    public float meleeDamage = 19f;
    public float meleeCooldown = 1.65f;
    public float riderArrowRange = 21.0f;
    public float riderArrowDamage = 9.5f;
    public float riderArrowCooldown = 1.75f;
    public float roarCooldown = 7.5f;

    public override bool IsMobDead => isDead;

    private float currentHealth;
    private bool isDead;
    private float deathTimer;
    private float nextMeleeTime;
    private float nextArrowTime;
    private float nextRoarTime;
    private float gaitPhase;
    private float ramAnimTimer;
    private float hitFlashTimer;
    private Vector3 raidTargetCenter;

    private BTNode rootBT;
    private Transform playerTr;
    private Health playerHealth;
    private VillageGuardianGolem targetGuardian;
    private Transform frameTarget;
    private bool frameTargetIsGuardian;
    private float frameDist;
    private Vector3 frameMoveDir;
    private float frameSpeed;

    // Navigasi anti-stuck 10 arah
    private int steerSideSign = 1;
    private Vector3 detourDir;
    private float detourTimer;
    private float stuckTimer;
    private Vector3 stuckAnchorPos;
    private static readonly RaycastHit[] sharedHits = new RaycastHit[16];

    // Visual rig
    private Transform visualRoot;
    private Transform headPivot;
    private Transform riderPivot;
    private GoblinRigRefs riderRig;
    private Transform legFL, legFR, legBL, legBR;
    private BoxCollider bodyCol;
    private Renderer[] ravagerRenderers;
    private MaterialPropertyBlock flashMpb;
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private Transform hpBarRoot;
    private Transform hpBarFill;

    private static Material matHide, matArmor, matDarkIron, matHorn, matEye, matLeather, matHpBg, matHpFill;

    public static GoblinRavagerAI Spawn(Vector3 pos, float yawDeg, Vector3 raidCenter, Transform parent = null)
    {
        var go = new GameObject("Goblin_Ravager_HD");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        var ai = go.AddComponent<GoblinRavagerAI>();
        ai.raidTargetCenter = raidCenter;
        ai.Initialize();
        return ai;
    }

    private void OnEnable()
    {
        if (!ActiveRavagers.Contains(this)) ActiveRavagers.Add(this);
    }

    private void OnDisable()
    {
        ActiveRavagers.Remove(this);
    }

    private void Initialize()
    {
        currentHealth = maxHealth;
        steerSideSign = Random.value < 0.5f ? 1 : -1;
        stuckAnchorPos = transform.position;
        BuildOrganicRavagerModel();
        BuildHpBar();
        BuildBehaviourTree();
        SnapToGround(instant: true);
    }

    private void BuildBehaviourTree()
    {
        rootBT = new BTSelector(
            new BTSequence(
                new BTCondition(() => frameTarget != null && frameDist <= meleeRange),
                new BTAction(() =>
                {
                    frameSpeed = 0f;
                    FaceDirection(frameTarget.position - transform.position, 220f * Time.deltaTime);
                    if (Time.time >= nextMeleeTime) PerformHeadbuttRam();
                    return NodeState.SUCCESS;
                })
            ),
            new BTSequence(
                new BTCondition(() => frameTarget != null),
                new BTAction(() =>
                {
                    Vector3 d = frameTarget.position - transform.position;
                    d.y = 0f;
                    frameMoveDir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
                    frameSpeed = chargeSpeed;
                    return NodeState.RUNNING;
                })
            ),
            new BTAction(() =>
            {
                Vector3 toPlaza = raidTargetCenter - transform.position;
                toPlaza.y = 0f;
                if (toPlaza.sqrMagnitude > 6f * 6f)
                {
                    frameMoveDir = toPlaza.normalized;
                    frameSpeed = walkSpeed;
                }
                else
                {
                    frameSpeed = 0f;
                }
                return NodeState.RUNNING;
            })
        );
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (isDead)
        {
            deathTimer += dt;
            float t = Mathf.Clamp01(deathTimer / 0.55f);
            if (visualRoot != null)
                visualRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 88f, t * t));
            if (deathTimer >= 2.2f) Destroy(gameObject);
            return;
        }

        if (detourTimer > 0f) detourTimer = Mathf.Max(0f, detourTimer - dt);
        if (ramAnimTimer > 0f) ramAnimTimer = Mathf.Max(0f, ramAnimTimer - dt);
        if (hitFlashTimer > 0f)
        {
            hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);
            if (hitFlashTimer <= 0f) ClearHitFlash();
        }

        AcquireTarget();
        frameMoveDir = Vector3.zero;
        frameSpeed = 0f;

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        // Penunggang Goblin Pemanah di punggung Ravager menembakkan panah secara independen pada jarak jauh!
        UpdateMountedArcherAttack();

        // Raungan gelombang kejut (Roar) berkala bila musuh terlalu dekat
        if (frameTarget != null && frameDist <= 5.4f && Time.time >= nextRoarTime)
            PerformShockwaveRoar();

        if (frameSpeed > 0.05f && frameMoveDir.sqrMagnitude > 0.01f)
        {
            Vector3 actualDir = MoveSmartAvoidance(frameMoveDir, frameSpeed, dt);
            if (actualDir.sqrMagnitude > 0.01f)
                FaceDirection(actualDir, 195f * dt);
            SnapToGround(instant: false);
        }

        UpdateAnimation(dt);
        UpdateHpBar();
    }

    private void AcquireTarget()
    {
        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTr = pc.transform;
                playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>() ?? pc.GetComponentInParent<Health>();
            }
        }

        // Prioritaskan Golem Penjaga Desa jika dekat, atau Ki Wira (kecuali mode damai/kreatif)
        VillageGuardianGolem bestGolem = null;
        float bestGolemDist = 26f;
        if (VillageGuardianManager.Instance != null)
        {
            var list = VillageGuardianManager.Instance.Guardians;
            for (int i = 0; i < list.Count; i++)
            {
                var g = list[i];
                if (g == null || !g.IsAlive) continue;
                float d = Vector3.Distance(transform.position, g.transform.position);
                if (d < bestGolemDist) { bestGolemDist = d; bestGolem = g; }
            }
        }
        targetGuardian = bestGolem;

        bool canHitPlayer = !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && playerTr != null && (playerHealth == null || playerHealth.Current > 0f);
        float pDist = canHitPlayer ? Vector3.Distance(transform.position, playerTr.position) : 999f;

        if (targetGuardian != null && bestGolemDist <= pDist + 3.5f)
        {
            frameTarget = targetGuardian.transform;
            frameTargetIsGuardian = true;
            frameDist = bestGolemDist;
        }
        else if (canHitPlayer && pDist <= 68f)
        {
            frameTarget = playerTr;
            frameTargetIsGuardian = false;
            frameDist = pDist;
        }
        else
        {
            frameTarget = null;
            frameTargetIsGuardian = false;
            frameDist = 999f;
        }
    }

    private void UpdateMountedArcherAttack()
    {
        if (frameTarget == null || frameDist > riderArrowRange) return;

        // Putar tubuh penunggang Goblin Pemanah menghadap target
        if (riderPivot != null)
        {
            Vector3 toT = frameTarget.position - riderPivot.position;
            toT.y = 0f;
            if (toT.sqrMagnitude > 0.01f)
            {
                Quaternion worldGoal = Quaternion.LookRotation(toT.normalized, Vector3.up);
                riderPivot.rotation = Quaternion.RotateTowards(riderPivot.rotation, worldGoal, 280f * Time.deltaTime);
            }
        }

        if (Time.time >= nextArrowTime)
        {
            nextArrowTime = Time.time + riderArrowCooldown;
            Vector3 origin = (riderPivot != null ? riderPivot.position : transform.position + Vector3.up * 2.15f)
                           + Vector3.up * 0.95f + (riderPivot != null ? riderPivot.forward : transform.forward) * 0.55f;
            Vector3 aimPt = frameTarget.position + Vector3.up * (frameTargetIsGuardian ? 1.45f : 1.05f);
            GoblinArrowProjectile.Spawn(origin, aimPt, riderArrowDamage, transform);
        }
    }

    private void PerformHeadbuttRam()
    {
        nextMeleeTime = Time.time + meleeCooldown;
        ramAnimTimer = 0.42f;

        if (frameTarget == null) return;
        Vector3 impactPos = frameTarget.position + Vector3.up * 1.1f;

        if (frameTargetIsGuardian && targetGuardian != null && targetGuardian.IsAlive)
        {
            targetGuardian.TakeGoblinDamage(meleeDamage, transform.position);
        }
        else if (!frameTargetIsGuardian && playerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, impactPos, meleeDamage, isPoison: false);
            var cc = playerTr.GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                Vector3 push = (playerTr.position - transform.position);
                push.y = 0f;
                if (push.sqrMagnitude > 0.01f) cc.Move(push.normalized * 1.45f);
            }
        }

        EldaraGameplayFx.SpawnBurst(impactPos, new Color(0.88f, 0.72f, 0.42f), new Color(0.50f, 0.45f, 0.40f), 14, 4.2f, 0.11f, 0.5f);
    }

    private void PerformShockwaveRoar()
    {
        nextRoarTime = Time.time + roarCooldown;
        ramAnimTimer = 0.50f;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.4f,
            new Color(1.00f, 0.58f, 0.18f), new Color(0.75f, 0.78f, 0.85f), 26, 6.2f, 0.14f, 0.65f);

        if (playerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility &&
            Vector3.Distance(transform.position, playerTr.position) <= 5.6f)
        {
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up, 8f, isPoison: false);
        }
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;
        currentHealth -= amount;
        hitFlashTimer = 0.16f;
        ApplyHitFlash(new Color(1.0f, 0.34f, 0.28f, 1f));
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.45f,
            new Color(0.95f, 0.35f, 0.25f), new Color(0.55f, 0.58f, 0.64f), 12, 3.4f, 0.09f, 0.4f);
        if (currentHealth <= 0f) Die();
    }

    private void ApplyHitFlash(Color tint)
    {
        if (ravagerRenderers == null) return;
        if (flashMpb == null) flashMpb = new MaterialPropertyBlock();
        for (int i = 0; i < ravagerRenderers.Length; i++)
        {
            if (ravagerRenderers[i] == null) continue;
            ravagerRenderers[i].GetPropertyBlock(flashMpb);
            flashMpb.SetColor(PropBaseColor, tint);
            ravagerRenderers[i].SetPropertyBlock(flashMpb);
        }
    }

    private void ClearHitFlash()
    {
        if (ravagerRenderers == null) return;
        for (int i = 0; i < ravagerRenderers.Length; i++)
            if (ravagerRenderers[i] != null) ravagerRenderers[i].SetPropertyBlock(null);
    }

    private void Die()
    {
        isDead = true;
        deathTimer = 0f;
        // Disable seluruh collider saat mati agar mayat tidak menghalangi
        var allCols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < allCols.Length; i++) allCols[i].enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.4f,
            new Color(0.70f, 0.72f, 0.78f), new Color(1.00f, 0.68f, 0.22f), 32, 5.2f, 0.13f, 0.8f);
        HotbarHUD.AddExperience(120f);

        // Penunggang Goblin Pemanah melompat turun hidup-hidup saat Ravager tumbang!
        if (riderPivot != null) riderPivot.gameObject.SetActive(false);
        Vector3 dismountPos = transform.position + transform.right * 1.1f;
        dismountPos.y = EldaraGoblinRaidDirector.SampleSafeGroundY(dismountPos.x, dismountPos.z);
        var dismounted = GoblinWildAI.SpawnSingle(GoblinRole.Archer, Random.Range(0, 4), dismountPos, transform.eulerAngles.y, null, "Penunggang Pemanah Goblin");
        if (dismounted != null)
        {
            dismounted.SetVillageRaiderMode(raidTargetCenter, 52f, "Penunggang Pemanah Goblin");
            EldaraGoblinRaidDirector.Instance?.RegisterExtraRaider(dismounted);
        }

        if (EldaraWorldStore.ActiveWorld == null || EldaraWorldStore.ActiveWorld.mobLoot)
        {
            Vector3 dropPos = transform.position + Vector3.up * 0.9f;
            EldaraWorldDrop.Spawn("iron_ingot", Random.Range(2, 4), dropPos, Random.insideUnitSphere);
            EldaraWorldDrop.Spawn("arrow", Random.Range(4, 8), dropPos, Random.insideUnitSphere);
        }
        InventoryUI.ShowToast("<color=#7CFF88>★ Ravager Penyerbu tumbang!</color> Penunggang Goblin Pemanahnya melompat turun! (+120 XP)");
    }

    private Vector3 MoveSmartAvoidance(Vector3 desiredDir, float speed, float dt)
    {
        desiredDir.y = 0f;
        if (desiredDir.sqrMagnitude < 0.0001f) return Vector3.zero;
        desiredDir.Normalize();

        float step = speed * dt;
        const float radius = 0.88f;
        Vector3 origin = transform.position + Vector3.up * 1.15f;

        stuckTimer += dt;
        if (stuckTimer >= 0.65f)
        {
            Vector3 d = transform.position - stuckAnchorPos; d.y = 0f;
            if (d.sqrMagnitude < 0.30f * 0.30f)
            {
                steerSideSign = -steerSideSign;
                Vector3 esc = FindBestDetour(origin, radius, desiredDir, 3.4f, true);
                if (esc.sqrMagnitude > 0.01f) { detourDir = esc; detourTimer = 1.20f; }
            }
            stuckTimer = 0f;
            stuckAnchorPos = transform.position;
        }

        const float lookAhead = 2.95f;
        Vector3 moveDir = desiredDir;

        if (detourTimer > 0f && detourDir.sqrMagnitude > 0.01f)
        {
            if (!TryFindObstacle(origin, radius * 1.05f, desiredDir, lookAhead + 0.6f, out _))
            {
                detourTimer = 0f;
                moveDir = desiredDir;
            }
            else if (!TryFindObstacle(origin, radius, detourDir, step + 0.85f, out _))
            {
                moveDir = detourDir;
            }
            else
            {
                Vector3 alt = FindBestDetour(origin, radius, desiredDir, lookAhead + 0.4f, false);
                if (alt.sqrMagnitude > 0.01f) { detourDir = alt; detourTimer = 1.0f; moveDir = alt; }
                else { steerSideSign = -steerSideSign; detourTimer = 0f; }
            }
        }
        else if (TryFindObstacle(origin, radius, desiredDir, lookAhead, out RaycastHit ah))
        {
            Vector3 smart = FindBestDetour(origin, radius, desiredDir, lookAhead + 0.5f, false);
            if (smart.sqrMagnitude > 0.01f)
            {
                detourDir = smart;
                detourTimer = ah.distance < 1.5f ? 1.1f : 0.78f;
                moveDir = smart;
            }
        }

        if (TryFindObstacle(origin, radius, moveDir, step + 0.42f, out RaycastHit hit))
        {
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (n.sqrMagnitude > 0.001f) n.Normalize();
            Vector3 tang = Vector3.ProjectOnPlane(moveDir, n); tang.y = 0f;
            if (tang.sqrMagnitude < 0.08f) tang = Vector3.Cross(Vector3.up, n) * steerSideSign;
            tang.Normalize();
            if (!TryFindObstacle(origin, radius, tang, step + 0.35f, out _))
            {
                transform.position += tang * (step * 0.88f);
                detourDir = tang;
                detourTimer = Mathf.Max(detourTimer, 0.75f);
                return tang;
            }
            steerSideSign = -steerSideSign;
            return Vector3.zero;
        }

        transform.position += moveDir * step;
        return moveDir;
    }

    private Vector3 FindBestDetour(Vector3 origin, float radius, Vector3 desiredDir, float checkDist, bool forceWide)
    {
        float[] angles = forceWide ? new[] { 68f, 96f, 126f, 42f, 150f } : new[] { 32f, 60f, 88f, 116f, 144f };
        Vector3 best = Vector3.zero;
        float bestScore = -999f;
        for (int i = 0; i < angles.Length; i++)
        {
            for (int s = 0; s < 2; s++)
            {
                int sign = (s == 0) ? steerSideSign : -steerSideSign;
                Vector3 cand = Quaternion.Euler(0f, angles[i] * sign, 0f) * desiredDir;
                cand.y = 0f; cand.Normalize();
                bool h = TryFindObstacle(origin, radius, cand, checkDist, out RaycastHit rh);
                float clear = h ? rh.distance : checkDist + 1.5f;
                if (clear < 1.0f) continue;
                float score = clear * 1.35f + Vector3.Dot(cand, desiredDir) * 1.1f + (sign == steerSideSign ? 0.25f : 0f);
                if (score > bestScore) { bestScore = score; best = cand; }
            }
        }
        return best;
    }

    private bool TryFindObstacle(Vector3 origin, float radius, Vector3 dir, float dist, out RaycastHit closest)
    {
        closest = default;
        int cnt = Physics.SphereCastNonAlloc(origin, radius, dir, sharedHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < cnt; i++)
        {
            var h = sharedHits[i];
            if (h.collider == null || h.collider.transform.root == transform.root) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.collider.GetComponentInParent<GoblinWildAI>() != null) continue;
            if (h.collider.GetComponentInParent<GoblinRavagerAI>() != null) continue;
            if (h.collider.GetComponentInParent<VillageGuardianGolem>() != null) continue;
            if (h.normal.y >= 0.65f) continue;
            if (h.distance < best) { best = h.distance; closest = h; found = true; }
        }
        return found;
    }

    private void FaceDirection(Vector3 dir, float maxDeg)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), maxDeg);
    }

    private void SnapToGround(bool instant)
    {
        float gy = EldaraGoblinRaidDirector.SampleSafeGroundY(transform.position.x, transform.position.z);
        Vector3 p = transform.position;
        p.y = instant ? gy : Mathf.Lerp(p.y, gy, Mathf.Clamp01(Time.deltaTime * 12f));
        transform.position = p;
    }

    private void UpdateAnimation(float dt)
    {
        float spdFactor = Mathf.Clamp01(frameSpeed / Mathf.Max(0.1f, chargeSpeed));
        gaitPhase += dt * (2.5f + spdFactor * 6.5f);
        float swing = Mathf.Sin(gaitPhase) * 26f * spdFactor;

        if (legFL != null) legFL.localRotation = Quaternion.Euler(swing, 0f, 0f);
        if (legBR != null) legBR.localRotation = Quaternion.Euler(swing, 0f, 0f);
        if (legFR != null) legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        if (legBL != null) legBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);

        if (headPivot != null)
        {
            float ramPitch = ramAnimTimer > 0f ? Mathf.Sin((ramAnimTimer / 0.42f) * Mathf.PI) * 32f : Mathf.Sin(gaitPhase * 0.5f) * 4f;
            headPivot.localRotation = Quaternion.Euler(ramPitch, 0f, 0f);
        }

        if (visualRoot != null)
        {
            float bob = Mathf.Abs(Mathf.Sin(gaitPhase)) * 0.08f * spdFactor;
            visualRoot.localPosition = new Vector3(0f, bob, 0f);
        }
    }

    private void BuildOrganicRavagerModel()
    {
        EnsureRavagerMaterials();

        visualRoot = new GameObject("RavagerModel_HD").transform;
        visualRoot.SetParent(transform, false);

        // Tubuh banteng raksasa berotot (bukan kotak polos!)
        Part(PrimitiveType.Capsule, visualRoot, new Vector3(0f, 1.48f, 0.10f), new Vector3(86f, 0f, 0f), new Vector3(1.52f, 1.32f, 1.36f), matHide);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(0f, 1.56f, 0.65f), Vector3.zero,            new Vector3(1.64f, 1.38f, 1.32f), matHide);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(0f, 1.42f, -0.78f), Vector3.zero,           new Vector3(1.38f, 1.24f, 1.22f), matHide);

        // Pelat zirah besi gelap di bahu & punggung
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(0f, 2.02f, 0.52f), new Vector3(12f, 0f, 0f),  new Vector3(1.56f, 0.44f, 1.10f), matArmor);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(0f, 1.98f, -0.30f), new Vector3(-6f, 0f, 0f), new Vector3(1.36f, 0.34f, 1.05f), matDarkIron);

        // Pelana kulit & besi di punggung tempat Goblin Pemanah duduk
        Part(PrimitiveType.Sphere,   visualRoot, new Vector3(0f, 2.16f, -0.05f), Vector3.zero, new Vector3(0.95f, 0.24f, 1.12f), matLeather);
        Part(PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 2.28f, -0.52f), new Vector3(14f, 0f, 0f), new Vector3(0.76f, 0.20f, 0.18f), matLeather);

        // Leher kokoh & Kepala Ravager bertanduk melengkung
        headPivot = new GameObject("RavagerHead").transform;
        headPivot.SetParent(visualRoot, false);
        headPivot.localPosition = new Vector3(0f, 1.58f, 1.32f);

        Part(PrimitiveType.Capsule, headPivot, new Vector3(0f, 0.02f, -0.14f), new Vector3(72f, 0f, 0f), new Vector3(0.96f, 0.54f, 0.92f), matHide);
        Part(PrimitiveType.Sphere,  headPivot, new Vector3(0f, 0.04f,  0.46f), Vector3.zero,             new Vector3(1.08f, 0.96f, 1.05f), matHide);
        // Pelindung dahi besi
        Part(PrimitiveType.Sphere,  headPivot, new Vector3(0f, 0.38f,  0.50f), new Vector3(18f, 0f, 0f), new Vector3(1.02f, 0.34f, 0.88f), matArmor);
        // Rahang bawah berat & cincin hidung besi
        Part(PrimitiveType.Sphere,  headPivot, new Vector3(0f, -0.34f, 0.56f), Vector3.zero,             new Vector3(0.84f, 0.36f, 0.78f), matDarkIron);
        Part(PrimitiveType.Cylinder,headPivot, new Vector3(0f, -0.18f, 0.98f), new Vector3(90f, 0f, 0f), new Vector3(0.24f, 0.04f, 0.24f), matArmor);

        // Mata merah-oranye menyala tajam
        Part(PrimitiveType.Sphere, headPivot, new Vector3(-0.34f, 0.16f, 0.88f), Vector3.zero, new Vector3(0.16f, 0.11f, 0.12f), matEye);
        Part(PrimitiveType.Sphere, headPivot, new Vector3( 0.34f, 0.16f, 0.88f), Vector3.zero, new Vector3(0.16f, 0.11f, 0.12f), matEye);

        // Sepasang Tanduk Banteng Melengkung (2 segmen melengkung ke depan-atas)
        for (int side = -1; side <= 1; side += 2)
        {
            Part(PrimitiveType.Capsule, headPivot, new Vector3(side * 0.62f, 0.26f, 0.42f), new Vector3(15f, 0f, side * -62f), new Vector3(0.20f, 0.42f, 0.20f), matHorn);
            Part(PrimitiveType.Capsule, headPivot, new Vector3(side * 0.92f, 0.46f, 0.68f), new Vector3(54f, 0f, side * -28f), new Vector3(0.14f, 0.38f, 0.14f), matHorn);
        }

        // 4 Kaki Raksasa Berotot + Sepatu Besi
        legFL = BuildLeg(visualRoot, "LegFL", new Vector3(-0.62f, 1.02f,  0.76f));
        legFR = BuildLeg(visualRoot, "LegFR", new Vector3( 0.62f, 1.02f,  0.76f));
        legBL = BuildLeg(visualRoot, "LegBL", new Vector3(-0.58f, 1.02f, -0.74f));
        legBR = BuildLeg(visualRoot, "LegBR", new Vector3( 0.58f, 1.02f, -0.74f));

        // Penunggang: Goblin Pemanah duduk di atas pelana Ravager!
        riderPivot = new GameObject("Mounted_GoblinArcher").transform;
        riderPivot.SetParent(visualRoot, false);
        riderPivot.localPosition = new Vector3(0f, 2.02f, -0.04f);
        riderRig = GoblinMeshBuilder.BuildGoblinRig(GoblinRole.Archer, Random.Range(0, 3), riderPivot);
        if (riderRig.legL != null) riderRig.legL.localRotation = Quaternion.Euler(-55f, 0f, -22f);
        if (riderRig.legR != null) riderRig.legR.localRotation = Quaternion.Euler(-55f, 0f,  22f);

        // Hitbox penuh mencakup seluruh tubuh, kepala depan, dan penunggang agar mudah diserang pedang/kapak/busur!
        bodyCol = gameObject.AddComponent<BoxCollider>();
        bodyCol.center = new Vector3(0f, 1.45f, 0.22f);
        bodyCol.size   = new Vector3(2.15f, 2.55f, 3.65f);

        var headCol = headPivot.gameObject.AddComponent<SphereCollider>();
        headCol.center = new Vector3(0f, 0.05f, 0.45f);
        headCol.radius = 0.85f;

        var riderCol = riderPivot.gameObject.AddComponent<SphereCollider>();
        riderCol.center = new Vector3(0f, 0.72f, 0f);
        riderCol.radius = 0.68f;

        ravagerRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
    }

    private Transform BuildLeg(Transform parent, string name, Vector3 pos)
    {
        var p = new GameObject(name).transform;
        p.SetParent(parent, false);
        p.localPosition = pos;
        Part(PrimitiveType.Capsule,  p, new Vector3(0f, -0.36f, 0f), Vector3.zero, new Vector3(0.42f, 0.48f, 0.44f), matHide);
        Part(PrimitiveType.Cylinder, p, new Vector3(0f, -0.82f, 0f), Vector3.zero, new Vector3(0.46f, 0.22f, 0.48f), matDarkIron);
        return p;
    }

    private void BuildHpBar()
    {
        hpBarRoot = new GameObject("RavagerHpBar").transform;
        hpBarRoot.SetParent(transform, false);
        hpBarRoot.localPosition = new Vector3(0f, 3.35f, 0f);
        Part(PrimitiveType.Cube, hpBarRoot, Vector3.zero, Vector3.zero, new Vector3(2.2f, 0.16f, 0.04f), matHpBg);
        var fillGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fillGo.transform.SetParent(hpBarRoot, false);
        fillGo.transform.localPosition = new Vector3(0f, 0f, -0.025f);
        fillGo.transform.localScale = new Vector3(2.12f, 0.11f, 0.04f);
        Destroy(fillGo.GetComponent<Collider>());
        fillGo.GetComponent<Renderer>().sharedMaterial = matHpFill;
        hpBarFill = fillGo.transform;
    }

    private void UpdateHpBar()
    {
        if (hpBarRoot == null || hpBarFill == null || Camera.main == null) return;
        hpBarRoot.LookAt(Camera.main.transform);
        float pct = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        hpBarFill.localScale = new Vector3(2.12f * pct, 0.11f, 0.04f);
        hpBarFill.localPosition = new Vector3(-(1f - pct) * 1.06f, 0f, -0.025f);
    }

    private static void Part(PrimitiveType pt, Transform parent, Vector3 lp, Vector3 rot, Vector3 sc, Material mat)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = Quaternion.Euler(rot);
        g.transform.localScale = sc;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void EnsureRavagerMaterials()
    {
        if (matHide != null) return;
        matHide     = EldaraGameplayFx.CreateLitMaterial(new Color(0.36f, 0.37f, 0.40f), 0.18f);
        matArmor    = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.26f, 0.30f), 0.65f);
        matDarkIron = EldaraGameplayFx.CreateLitMaterial(new Color(0.16f, 0.17f, 0.20f), 0.58f);
        matHorn     = EldaraGameplayFx.CreateLitMaterial(new Color(0.84f, 0.80f, 0.68f), 0.36f);
        matLeather  = EldaraGameplayFx.CreateLitMaterial(new Color(0.34f, 0.20f, 0.10f), 0.22f);
        matHpBg     = EldaraGameplayFx.CreateLitMaterial(new Color(0.10f, 0.10f, 0.12f), 0.1f);
        matHpFill   = EldaraGameplayFx.CreateLitMaterial(new Color(0.95f, 0.24f, 0.18f), 0.2f);

        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        matEye = new Material(sh);
        Color glow = new Color(1.00f, 0.42f, 0.08f);
        if (matEye.HasProperty("_BaseColor")) matEye.SetColor("_BaseColor", glow);
        matEye.EnableKeyword("_EMISSION");
        if (matEye.HasProperty("_EmissionColor")) matEye.SetColor("_EmissionColor", glow * 3.0f);
    }
}
