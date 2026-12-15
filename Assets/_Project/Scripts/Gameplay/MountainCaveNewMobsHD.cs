using UnityEngine;

/// <summary>
/// 3 Mob Goa Baru HD Orisinal (menggantikan Zombie &amp; Skeleton):
/// 1. CaveStoneGolemAI   (MELEE Tank)  : Golem Kristal Batu kekar dengan inti cyan menyala &amp; hantaman berat.
/// 2. CaveShadowStalkerAI (MELEE Cepat): Pengintai Bayangan bertanduk, cakar bercahaya magenta, &amp; ekor berduri.
/// 3. CaveCrystalMageAI  (RANGED)      : Penyihir Kristal Kedalaman berjubah indigo yang menembakkan Bola Kristal Energi.
/// Seluruhnya menggunakan EldaraSmartMobSteering.StepGround2D (anti-tembus, anti-geter) &amp; animasi jalan lengkap!
/// </summary>
public abstract class CaveMobBaseHD : HostileMobBase, IDamageable
{
    public override bool IsMobDead => isDead;

    protected float hp;
    protected bool isDead;
    protected float deathTimer;
    protected float flashTimer;
    protected float walkPhase;
    protected float attackAnimTimer;
    protected float patrolTimer;
    protected Vector3 patrolDir;

    protected Transform playerTr;
    protected Health playerHealth;
    protected Transform visualRoot, legL, legR, armL, armR;
    protected Renderer[] rends;
    protected MaterialPropertyBlock mpb;
    protected readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();

    protected static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    protected static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

    protected void EnsurePlayerRef()
    {
        if (playerTr != null) return;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTr = pc.transform;
            playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>();
        }
    }

    protected bool TickDeathAndFlash(float dt)
    {
        if (isDead)
        {
            deathTimer += dt;
            transform.Rotate(0f, 0f, 95f * dt);
            if (deathTimer >= 1.15f) Destroy(gameObject);
            return true;
        }
        if (flashTimer > 0f)
        {
            flashTimer = Mathf.Max(0f, flashTimer - dt);
            if (flashTimer <= 0f && rends != null)
                for (int i = 0; i < rends.Length; i++) if (rends[i] != null) rends[i].SetPropertyBlock(null);
        }
        if (attackAnimTimer > 0f) attackAnimTimer = Mathf.Max(0f, attackAnimTimer - dt);
        return false;
    }

    protected void AnimateWalkCycle(float dt, float speedNorm, float legAmp, float armAmp, float freq)
    {
        if (speedNorm > 0.05f)
        {
            walkPhase += dt * freq * Mathf.Clamp(speedNorm, 0.5f, 1.4f);
            float s = Mathf.Sin(walkPhase);
            if (legL != null) legL.localRotation = Quaternion.Euler( s * legAmp, 0f, 0f);
            if (legR != null) legR.localRotation = Quaternion.Euler(-s * legAmp, 0f, 0f);

            if (attackAnimTimer <= 0f)
            {
                if (armL != null) armL.localRotation = Quaternion.Euler(-s * armAmp, 0f, 0f);
                if (armR != null) armR.localRotation = Quaternion.Euler( s * armAmp, 0f, 0f);
            }
            if (visualRoot != null)
                visualRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Cos(walkPhase)) * 0.09f, 0f);
        }
        else
        {
            if (legL != null) legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.identity, dt * 8f);
            if (legR != null) legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.identity, dt * 8f);
            if (attackAnimTimer <= 0f)
            {
                if (armL != null) armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.identity, dt * 8f);
                if (armR != null) armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.identity, dt * 8f);
            }
            if (visualRoot != null)
                visualRoot.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 2.2f) * 0.03f, 0f);
        }

        if (attackAnimTimer > 0f)
        {
            float swing = Mathf.Sin((attackAnimTimer / 0.45f) * Mathf.PI) * -75f;
            if (armR != null) armR.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (armL != null) armL.localRotation = Quaternion.Euler(swing * 0.65f, 0f, 0f);
        }
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;
        hp -= amount * EldaraMagicBuffSystem.GetAttackDamageMultiplier();
        flashTimer = 0.20f;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        if (rends != null)
        {
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].GetPropertyBlock(mpb);
                mpb.SetColor(PropBaseColor, new Color(1f, 0.20f, 0.20f));
                mpb.SetColor(PropEmissionColor, new Color(1f, 0.16f, 0.16f) * 1.8f);
                rends[i].SetPropertyBlock(mpb);
            }
        }
        if (hp <= 0f) OnCaveMobDied();
    }

    protected abstract void OnCaveMobDied();

    protected static GameObject Part(PrimitiveType pt, Transform p, Vector3 lp, Vector3 rot, Vector3 sc, Material m)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = Quaternion.Euler(rot);
        g.transform.localScale = sc;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    protected static Material MakeM(Shader sh, Color c, float sm, float met = 0.05f, Color? em = null)
    {
        var m = new Material(sh) { enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", met);
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em ?? Color.black);
        return m;
    }
}

/// <summary>1. Golem Kristal Batu (MELEE Tank) — kekar, inti kristal cyan menyala, hantaman berat.</summary>
public class CaveStoneGolemAI : CaveMobBaseHD
{
    private float nextAtk;
    private static Material matRock, matDarkRock, matCrystal;

    public static CaveStoneGolemAI Spawn(Transform parent, Vector3 pos)
    {
        var go = new GameObject("Cave_StoneGolem_HD");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var ai = go.AddComponent<CaveStoneGolemAI>();
        ai.hp = 135f;
        ai.walkPhase = Random.Range(0f, 6.28f);
        ai.BuildModel();
        return ai;
    }

    private void BuildModel()
    {
        if (matRock == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            matRock     = MakeM(sh, new Color(0.32f, 0.34f, 0.39f), 0.25f, 0.15f);
            matDarkRock = MakeM(sh, new Color(0.18f, 0.19f, 0.24f), 0.30f, 0.20f);
            matCrystal  = MakeM(sh, new Color(0.24f, 0.94f, 1.00f), 0.90f, 0.10f, new Color(0.20f, 0.90f, 1.00f) * 2.6f);
        }

        visualRoot = new GameObject("GolemVisual").transform;
        visualRoot.SetParent(transform, false);

        // Badan batu kekar lebar + inti kristal bercahaya di dada + bahu tebal
        Part(PrimitiveType.Cube, visualRoot, new Vector3(0f, 1.45f, 0f), Vector3.zero, new Vector3(1.10f, 0.95f, 0.68f), matRock);
        Part(PrimitiveType.Cube, visualRoot, new Vector3(0f, 1.48f, 0.35f), new Vector3(0f, 0f, 45f), new Vector3(0.34f, 0.34f, 0.14f), matCrystal);
        Part(PrimitiveType.Sphere, visualRoot, new Vector3(-0.68f, 1.82f, 0f), Vector3.zero, new Vector3(0.52f, 0.46f, 0.52f), matDarkRock);
        Part(PrimitiveType.Sphere, visualRoot, new Vector3( 0.68f, 1.82f, 0f), Vector3.zero, new Vector3(0.52f, 0.46f, 0.52f), matDarkRock);

        // Kepala batu rendah + 2 mata kristal menyala
        Part(PrimitiveType.Cube, visualRoot, new Vector3(0f, 2.08f, 0.08f), Vector3.zero, new Vector3(0.56f, 0.48f, 0.52f), matDarkRock);
        Part(PrimitiveType.Sphere, visualRoot, new Vector3(-0.14f, 2.10f, 0.34f), Vector3.zero, Vector3.one * 0.11f, matCrystal);
        Part(PrimitiveType.Sphere, visualRoot, new Vector3( 0.14f, 2.10f, 0.34f), Vector3.zero, Vector3.one * 0.11f, matCrystal);

        // Lengan palu batu kiri & kanan (pivot di bahu)
        armL = new GameObject("GolemArmL").transform; armL.SetParent(visualRoot, false); armL.localPosition = new Vector3(-0.74f, 1.72f, 0f);
        Part(PrimitiveType.Cube, armL, new Vector3(0f, -0.52f, 0f), Vector3.zero, new Vector3(0.36f, 1.05f, 0.38f), matRock);
        Part(PrimitiveType.Cube, armL, new Vector3(0f, -1.02f, 0.05f), Vector3.zero, new Vector3(0.44f, 0.36f, 0.46f), matDarkRock);

        armR = new GameObject("GolemArmR").transform; armR.SetParent(visualRoot, false); armR.localPosition = new Vector3( 0.74f, 1.72f, 0f);
        Part(PrimitiveType.Cube, armR, new Vector3(0f, -0.52f, 0f), Vector3.zero, new Vector3(0.36f, 1.05f, 0.38f), matRock);
        Part(PrimitiveType.Cube, armR, new Vector3(0f, -1.02f, 0.05f), Vector3.zero, new Vector3(0.44f, 0.36f, 0.46f), matDarkRock);

        // Kaki batu tebal kiri & kanan
        legL = new GameObject("GolemLegL").transform; legL.SetParent(visualRoot, false); legL.localPosition = new Vector3(-0.30f, 0.92f, 0f);
        Part(PrimitiveType.Cube, legL, new Vector3(0f, -0.46f, 0f), Vector3.zero, new Vector3(0.38f, 0.92f, 0.44f), matDarkRock);

        legR = new GameObject("GolemLegR").transform; legR.SetParent(visualRoot, false); legR.localPosition = new Vector3( 0.30f, 0.92f, 0f);
        Part(PrimitiveType.Cube, legR, new Vector3(0f, -0.46f, 0f), Vector3.zero, new Vector3(0.38f, 0.92f, 0.44f), matDarkRock);

        var col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.18f, 0f);
        col.radius = 0.75f;
        col.height = 2.35f;
        rends = GetComponentsInChildren<Renderer>(true);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f || TickDeathAndFlash(dt)) return;
        EnsurePlayerRef();

        float moveSpd = 0f;
        bool canAggro = playerTr != null && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        if (canAggro)
        {
            Vector3 toP = playerTr.position - transform.position; toP.y = 0f;
            float dist = toP.magnitude;
            if (dist <= 30f && dist > 0.1f)
            {
                Vector3 dir = toP / dist;
                if (dist > 2.7f)
                {
                    Vector3 act = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, dir, 2.85f, dt, 0.78f, 1.1f, playerTr);
                    if (act.sqrMagnitude > 0.001f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(act, Vector3.up), dt * 5.5f);
                    moveSpd = 1f;
                }
                else
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 7f);
                    if (Time.time >= nextAtk && !EldaraWorldStore.ShouldIgnorePlayerHostility)
                    {
                        nextAtk = Time.time + 1.85f;
                        attackAnimTimer = 0.45f;
                        GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 0.9f, 16f, isPoison: false);
                        EldaraGameplayFx.SpawnBurst(playerTr.position + Vector3.up * 0.4f, new Color(0.24f, 0.94f, 1f), Color.gray, 14, 4.2f, 0.10f, 0.45f);
                    }
                }
            }
        }

        if (moveSpd <= 0.01f && !canAggro)
        {
            patrolTimer -= dt;
            if (patrolTimer <= 0f) { patrolTimer = Random.Range(3f, 6f); float a = Random.Range(0f, 6.28f); patrolDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
            Vector3 act = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, patrolDir, 1.5f, dt, 0.78f, 1.1f);
            if (act.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(act, Vector3.up), dt * 4f);
            moveSpd = 0.55f;
        }

        AnimateWalkCycle(dt, moveSpd, legAmp: 24f, armAmp: 20f, freq: 5.2f);
    }

    protected override void OnCaveMobDied()
    {
        isDead = true;
        var col = GetComponent<Collider>(); if (col != null) col.enabled = false;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up, new Color(0.24f, 0.94f, 1f), Color.gray, 22, 4.5f, 0.12f, 0.55f);
        HotbarHUD.AddExperience(65f * EldaraMagicBuffSystem.GetLootXpMultiplier());
        EldaraMagicBuffSystem.NotifyKillForMending();
        if (Inventory.Instance != null && Random.value < 0.65f)
            Inventory.Instance.Add(Random.value < 0.35f ? "emerald" : "iron_ore", Random.Range(1, 3), showToast: false);
    }
}

/// <summary>2. Pengintai Bayangan Goa (MELEE Cepat) — predator gelap bertanduk, cakar magenta menyala, ekor berduri.</summary>
public class CaveShadowStalkerAI : CaveMobBaseHD
{
    private float nextAtk;
    private Transform tailPivot;
    private static Material matShadow, matClaw, matHorn;

    public static CaveShadowStalkerAI Spawn(Transform parent, Vector3 pos)
    {
        var go = new GameObject("Cave_ShadowStalker_HD");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var ai = go.AddComponent<CaveShadowStalkerAI>();
        ai.hp = 82f;
        ai.walkPhase = Random.Range(0f, 6.28f);
        ai.BuildModel();
        return ai;
    }

    private void BuildModel()
    {
        if (matShadow == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            matShadow = MakeM(sh, new Color(0.14f, 0.10f, 0.22f), 0.42f, 0.15f);
            matHorn   = MakeM(sh, new Color(0.32f, 0.28f, 0.38f), 0.55f, 0.20f);
            matClaw   = MakeM(sh, new Color(0.98f, 0.24f, 0.64f), 0.90f, 0.10f, new Color(0.98f, 0.20f, 0.62f) * 2.6f);
        }

        visualRoot = new GameObject("StalkerVisual").transform;
        visualRoot.SetParent(transform, false);

        // Badan ramping predator condong ke depan + kepala bertanduk melengkung + mata menyala
        Part(PrimitiveType.Capsule, visualRoot, new Vector3(0f, 1.12f, 0.06f), new Vector3(16f, 0f, 0f), new Vector3(0.46f, 0.48f, 0.36f), matShadow);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(0f, 1.66f, 0.22f), Vector3.zero, new Vector3(0.40f, 0.36f, 0.48f), matShadow);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(-0.10f, 1.70f, 0.42f), Vector3.zero, Vector3.one * 0.08f, matClaw);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3( 0.10f, 1.70f, 0.42f), Vector3.zero, Vector3.one * 0.08f, matClaw);
        Part(PrimitiveType.Capsule, visualRoot, new Vector3(-0.18f, 1.92f, 0.08f), new Vector3(-30f, 0f, 22f), new Vector3(0.08f, 0.24f, 0.08f), matHorn);
        Part(PrimitiveType.Capsule, visualRoot, new Vector3( 0.18f, 1.92f, 0.08f), new Vector3(-30f, 0f, -22f), new Vector3(0.08f, 0.24f, 0.08f), matHorn);

        // Ekor panjang bergoyang
        tailPivot = new GameObject("StalkerTail").transform; tailPivot.SetParent(visualRoot, false); tailPivot.localPosition = new Vector3(0f, 0.92f, -0.22f);
        Part(PrimitiveType.Capsule, tailPivot, new Vector3(0f, -0.05f, -0.45f), new Vector3(72f, 0f, 0f), new Vector3(0.12f, 0.48f, 0.12f), matShadow);
        Part(PrimitiveType.Sphere,  tailPivot, new Vector3(0f, -0.15f, -0.88f), Vector3.zero, Vector3.one * 0.14f, matClaw);

        // Lengan cakar panjang kiri & kanan
        armL = new GameObject("StalkerArmL").transform; armL.SetParent(visualRoot, false); armL.localPosition = new Vector3(-0.34f, 1.38f, 0.10f);
        Part(PrimitiveType.Capsule, armL, new Vector3(0f, -0.35f, 0.12f), new Vector3(-22f, 0f, 0f), new Vector3(0.14f, 0.38f, 0.14f), matShadow);
        Part(PrimitiveType.Cube,    armL, new Vector3(0f, -0.70f, 0.30f), new Vector3(-20f, 0f, 0f), new Vector3(0.06f, 0.32f, 0.12f), matClaw);

        armR = new GameObject("StalkerArmR").transform; armR.SetParent(visualRoot, false); armR.localPosition = new Vector3( 0.34f, 1.38f, 0.10f);
        Part(PrimitiveType.Capsule, armR, new Vector3(0f, -0.35f, 0.12f), new Vector3(-22f, 0f, 0f), new Vector3(0.14f, 0.38f, 0.14f), matShadow);
        Part(PrimitiveType.Cube,    armR, new Vector3(0f, -0.70f, 0.30f), new Vector3(-20f, 0f, 0f), new Vector3(0.06f, 0.32f, 0.12f), matClaw);

        // Kaki predator cepat kiri & kanan
        legL = new GameObject("StalkerLegL").transform; legL.SetParent(visualRoot, false); legL.localPosition = new Vector3(-0.16f, 0.76f, 0f);
        Part(PrimitiveType.Capsule, legL, new Vector3(0f, -0.38f, 0f), Vector3.zero, new Vector3(0.16f, 0.38f, 0.18f), matShadow);

        legR = new GameObject("StalkerLegR").transform; legR.SetParent(visualRoot, false); legR.localPosition = new Vector3( 0.16f, 0.76f, 0f);
        Part(PrimitiveType.Capsule, legR, new Vector3(0f, -0.38f, 0f), Vector3.zero, new Vector3(0.16f, 0.38f, 0.18f), matShadow);

        var col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.95f, 0f);
        col.radius = 0.50f;
        col.height = 1.95f;
        rends = GetComponentsInChildren<Renderer>(true);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f || TickDeathAndFlash(dt)) return;
        EnsurePlayerRef();

        float moveSpd = 0f;
        bool canAggro = playerTr != null && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        if (canAggro)
        {
            Vector3 toP = playerTr.position - transform.position; toP.y = 0f;
            float dist = toP.magnitude;
            if (dist <= 32f && dist > 0.1f)
            {
                Vector3 dir = toP / dist;
                if (dist > 2.3f)
                {
                    Vector3 act = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, dir, 5.1f, dt, 0.54f, 0.92f, playerTr);
                    if (act.sqrMagnitude > 0.001f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(act, Vector3.up), dt * 8.5f);
                    moveSpd = 1.25f;
                }
                else
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 9f);
                    if (Time.time >= nextAtk && !EldaraWorldStore.ShouldIgnorePlayerHostility)
                    {
                        nextAtk = Time.time + 1.15f;
                        attackAnimTimer = 0.40f;
                        GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 0.9f, 11f, isPoison: false);
                    }
                }
            }
        }

        if (tailPivot != null)
            tailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 5.5f + walkPhase) * 26f, 0f);

        AnimateWalkCycle(dt, moveSpd, legAmp: 40f, armAmp: 34f, freq: 9.2f);
    }

    protected override void OnCaveMobDied()
    {
        isDead = true;
        var col = GetComponent<Collider>(); if (col != null) col.enabled = false;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up, new Color(0.98f, 0.24f, 0.64f), new Color(0.24f, 0.12f, 0.36f), 18, 4.2f, 0.10f, 0.5f);
        HotbarHUD.AddExperience(52f * EldaraMagicBuffSystem.GetLootXpMultiplier());
        EldaraMagicBuffSystem.NotifyKillForMending();
        if (Inventory.Instance != null && Random.value < 0.50f)
            Inventory.Instance.Add(Random.value < 0.30f ? "mythril_ore" : "coal", 1, showToast: false);
    }
}

/// <summary>3. Penyihir Kristal Kedalaman (RANGED) — berjubah indigo, mahkota kristal melayang, menembak Bola Kristal!</summary>
public class CaveCrystalMageAI : CaveMobBaseHD
{
    private float nextShoot;
    private Transform crownOrb;
    private static Material matRobe, matHood, matOrb;

    public static CaveCrystalMageAI Spawn(Transform parent, Vector3 pos)
    {
        var go = new GameObject("Cave_CrystalMage_HD");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var ai = go.AddComponent<CaveCrystalMageAI>();
        ai.hp = 74f;
        ai.walkPhase = Random.Range(0f, 6.28f);
        ai.BuildModel();
        return ai;
    }

    private void BuildModel()
    {
        if (matRobe == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            matRobe = MakeM(sh, new Color(0.18f, 0.16f, 0.36f), 0.32f, 0.10f);
            matHood = MakeM(sh, new Color(0.12f, 0.10f, 0.24f), 0.36f, 0.12f);
            matOrb  = MakeM(sh, new Color(0.56f, 0.34f, 1.00f), 0.92f, 0.10f, new Color(0.52f, 0.30f, 1.00f) * 3.0f);
        }

        visualRoot = new GameObject("MageVisual").transform;
        visualRoot.SetParent(transform, false);

        // Jubah panjang & tudung misterius + 2 mata ungu menyala
        Part(PrimitiveType.Capsule, visualRoot, new Vector3(0f, 1.08f, 0f), Vector3.zero, new Vector3(0.58f, 0.56f, 0.48f), matRobe);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(0f, 1.72f, 0f), Vector3.zero, new Vector3(0.46f, 0.48f, 0.48f), matHood);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3(-0.09f, 1.72f, 0.22f), Vector3.zero, Vector3.one * 0.08f, matOrb);
        Part(PrimitiveType.Sphere,  visualRoot, new Vector3( 0.09f, 1.72f, 0.22f), Vector3.zero, Vector3.one * 0.08f, matOrb);

        // Kristal mahkota melayang di atas kepala
        var cr = Part(PrimitiveType.Cube, visualRoot, new Vector3(0f, 2.24f, 0f), new Vector3(45f, 45f, 0f), Vector3.one * 0.22f, matOrb);
        crownOrb = cr.transform;

        // Lengan kiri + lengan kanan memegang tongkat kristal bercahaya
        armL = new GameObject("MageArmL").transform; armL.SetParent(visualRoot, false); armL.localPosition = new Vector3(-0.36f, 1.38f, 0f);
        Part(PrimitiveType.Capsule, armL, new Vector3(0f, -0.32f, 0.08f), new Vector3(-16f, 0f, 0f), new Vector3(0.16f, 0.34f, 0.16f), matRobe);

        armR = new GameObject("MageArmR").transform; armR.SetParent(visualRoot, false); armR.localPosition = new Vector3( 0.36f, 1.38f, 0f);
        Part(PrimitiveType.Capsule, armR, new Vector3(0f, -0.32f, 0.12f), new Vector3(-28f, 0f, 0f), new Vector3(0.16f, 0.34f, 0.16f), matRobe);
        Part(PrimitiveType.Cylinder,armR, new Vector3(0.04f, -0.15f, 0.36f), Vector3.zero, new Vector3(0.06f, 0.78f, 0.06f), matHood);
        Part(PrimitiveType.Sphere,  armR, new Vector3(0.04f,  0.68f, 0.36f), Vector3.zero, Vector3.one * 0.20f, matOrb);

        // Kaki beranimasi melangkah di bawah jubah
        legL = new GameObject("MageLegL").transform; legL.SetParent(visualRoot, false); legL.localPosition = new Vector3(-0.16f, 0.62f, 0f);
        Part(PrimitiveType.Capsule, legL, new Vector3(0f, -0.31f, 0f), Vector3.zero, new Vector3(0.18f, 0.32f, 0.20f), matHood);

        legR = new GameObject("MageLegR").transform; legR.SetParent(visualRoot, false); legR.localPosition = new Vector3( 0.16f, 0.62f, 0f);
        Part(PrimitiveType.Capsule, legR, new Vector3(0f, -0.31f, 0f), Vector3.zero, new Vector3(0.18f, 0.32f, 0.20f), matHood);

        var col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.0f, 0f);
        col.radius = 0.50f;
        col.height = 2.05f;
        rends = GetComponentsInChildren<Renderer>(true);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f || TickDeathAndFlash(dt)) return;
        EnsurePlayerRef();

        if (crownOrb != null)
        {
            crownOrb.Rotate(0f, 110f * dt, 0f, Space.World);
            crownOrb.localPosition = new Vector3(0f, 2.24f + Mathf.Sin(Time.time * 3.4f) * 0.08f, 0f);
        }

        float moveSpd = 0f;
        bool canAggro = playerTr != null && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        if (canAggro)
        {
            Vector3 toP = playerTr.position - transform.position; toP.y = 0f;
            float dist = toP.magnitude;
            if (dist <= 36f && dist > 0.1f)
            {
                Vector3 dir = toP / dist;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 7f);

                // Jaga jarak ideal ranged (11–18m) dengan pergerakan cerdas anti-dinding!
                float sign = dist > 17f ? 1f : (dist < 9f ? -0.75f : 0f);
                if (Mathf.Abs(sign) > 0.05f)
                {
                    EldaraSmartMobSteering.StepGround2D(transform, smartSteer, dir * Mathf.Sign(sign), 3.6f * Mathf.Abs(sign), dt, 0.54f, 0.95f, playerTr);
                    moveSpd = 0.85f;
                }

                if (dist <= 24f && Time.time >= nextShoot && !EldaraWorldStore.ShouldIgnorePlayerHostility)
                {
                    nextShoot = Time.time + 2.25f;
                    attackAnimTimer = 0.45f;
                    Vector3 origin = transform.position + Vector3.up * 1.55f + transform.forward * 0.7f;
                    Vector3 aim = (playerTr.position + Vector3.up * 1.0f - origin).normalized;
                    CaveCrystalBolt.Spawn(origin, aim, 11f);
                }
            }
        }

        AnimateWalkCycle(dt, moveSpd, legAmp: 26f, armAmp: 18f, freq: 6.5f);
    }

    protected override void OnCaveMobDied()
    {
        isDead = true;
        var col = GetComponent<Collider>(); if (col != null) col.enabled = false;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up, new Color(0.56f, 0.34f, 1.00f), new Color(0.24f, 0.94f, 1f), 20, 4.5f, 0.11f, 0.55f);
        HotbarHUD.AddExperience(58f * EldaraMagicBuffSystem.GetLootXpMultiplier());
        EldaraMagicBuffSystem.NotifyKillForMending();
        if (Inventory.Instance != null && Random.value < 0.55f)
            Inventory.Instance.Add(Random.value < 0.35f ? "lapis_lazuli" : "emerald", 1, showToast: false);
    }
}

/// <summary>Proyektil Bola Kristal Energi yang ditembakkan Penyihir Kristal Goa.</summary>
public class CaveCrystalBolt : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private float life = 3.8f;
    private Transform playerTr;
    private Health playerHealth;
    private static Material boltMat;

    public static void Spawn(Vector3 pos, Vector3 dir, float dmg)
    {
        if (boltMat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            boltMat = new Material(sh);
            if (boltMat.HasProperty("_BaseColor")) boltMat.SetColor("_BaseColor", new Color(0.58f, 0.36f, 1.00f));
            boltMat.EnableKeyword("_EMISSION");
            if (boltMat.HasProperty("_EmissionColor")) boltMat.SetColor("_EmissionColor", new Color(0.56f, 0.32f, 1.00f) * 3.0f);
        }

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "CaveCrystalBolt";
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 0.34f;
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = boltMat;

        var b = go.AddComponent<CaveCrystalBolt>();
        b.velocity = dir.normalized * 17.5f;
        b.damage = dmg;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) { b.playerTr = pc.transform; b.playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>(); }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        transform.position += velocity * dt;
        if (playerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            Vector3 torso = playerTr.position + Vector3.up * 0.95f;
            if ((torso - transform.position).sqrMagnitude <= 1.05f * 1.05f)
            {
                GoblinWildAI.ApplyDamageToPlayer(playerHealth, torso, damage, isPoison: false);
                EldaraGameplayFx.SpawnBurst(torso, new Color(0.58f, 0.36f, 1f), Color.white, 12, 3.6f, 0.09f, 0.45f);
                Destroy(gameObject);
            }
        }
    }
}
