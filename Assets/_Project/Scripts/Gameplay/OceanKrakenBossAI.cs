using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Boss Monster Kraken Samudra HD (non-kotak, organik dengan 8 tentakel bergerak, sirip mantel bercahaya,
/// serangan Tentacle Slam &amp; Abyssal Ink Volley, Behaviour Tree, dan Boss HP Bar di atas layar!).
/// Otomatis muncul di perairan dalam Bioma Samudra (SampleScene).
/// </summary>
public class OceanKrakenBossAI : HostileMobBase, IDamageable
{
    public const string RootName = "Ocean_Kraken_Boss_HD";
    public static readonly Vector2 KrakenHomeXZ = new Vector2(-380f, -145f);
    public static OceanKrakenBossAI ActiveBoss { get; private set; }

    public string bossTitle = "KRAKEN PENGUASA SAMUDRA";
    public float maxHealth = 650f;
    public float swimSpeed = 4.6f;
    public float chaseSpeed = 7.2f;
    public float meleeRange = 16.5f;
    public float rangedRange = 58.0f;
    public float bossBarShowRadius = 115.0f;

    public override bool IsMobDead => isDead;

    private float currentHealth;
    private bool isDead;
    private bool isPhase2;
    private float deathTimer;
    private float nextMeleeTime;
    private float nextInkTime;
    private float nextSurgeTime;
    private float hitFlashTimer;
    private float slamAnimTimer;
    private float inkRecoilTimer;
    private float surgeAnimTimer;
    private float sprayFxTimer;
    private float swimPhase;
    private float surfaceCycleTimer = 11f;
    private bool isSurfaced = false;
    private float currentBodyPitch;
    private float currentBodyRoll;
    private float lastYaw;
    private float seaLevel;
    private Vector3 homePos;
    private Vector3 patrolTarget;

    private BTNode rootBT;
    private Transform playerTr;
    private Health playerHealth;
    private bool frameCanTarget;
    private float frameDist;
    private Vector3 frameMoveDir;
    private float frameSpeed;

    // Visual rig
    private Transform visualRoot;
    private Transform mantlePivot;
    private Transform finLPivot, finRPivot;
    private Transform eyeLPivot, eyeRPivot;
    private Renderer[] glowSpotRenderers;
    private Transform[][] tentacleSegs; // 8 tentacles x 4 segments
    private Renderer[] bodyRenderers;
    private MaterialPropertyBlock flashMpb;
    private MaterialPropertyBlock glowMpb;
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

    // Top-of-screen Boss HP Bar UI
    private GameObject bossCanvasGo;
    private CanvasGroup bossBarGroup;
    private RectTransform bossBarFillRt;
    private Image bossBarFillImg;
    private TextMeshProUGUI bossTitleText;
    private TextMeshProUGUI bossHpText;
    private float currentBarAlpha;

    private static Material matSkin, matUnderbelly, matGlowSpot, matEyeGlow, matPupil, matBeak, matSucker;
    private static bool sMatsBuilt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => TrySpawnInOcean();

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && (scene.name == "SampleScene" || scene.name == "MainWorld"))
            TrySpawnInOcean();
    }

    private static void TrySpawnInOcean()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene != "SampleScene" && scene != "MainWorld") return;
        if (ActiveBoss != null || GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        var boss = go.AddComponent<OceanKrakenBossAI>();
        boss.InitializeBoss();
    }

    private void OnEnable() => ActiveBoss = this;

    private void OnDisable()
    {
        if (ActiveBoss == this) ActiveBoss = null;
        if (bossCanvasGo != null) Destroy(bossCanvasGo);
    }

    private void InitializeBoss()
    {
        seaLevel = Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel;
        homePos = new Vector3(KrakenHomeXZ.x, seaLevel - 0.8f, KrakenHomeXZ.y);
        transform.position = homePos;
        currentHealth = maxHealth;
        patrolTarget = homePos;

        BuildOrganicKrakenModel();
        BuildTopBossBarUI();
        BuildBehaviourTree();
    }

    private void BuildBehaviourTree()
    {
        rootBT = new BTSelector(
            // 1. Serangan Tentacle Slam jarak dekat
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= meleeRange),
                new BTAction(() =>
                {
                    frameSpeed = 0f;
                    FaceTarget(playerTr.position, 140f * Time.deltaTime);
                    if (Time.time >= nextMeleeTime) PerformTentacleSlam();
                    return NodeState.SUCCESS;
                })
            ),
            // 2. Serangan Abyssal Ink Volley + berenang mendekat
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= rangedRange),
                new BTAction(() =>
                {
                    Vector3 d = playerTr.position - transform.position;
                    d.y = 0f;
                    frameMoveDir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
                    frameSpeed = frameDist > meleeRange + 2f ? chaseSpeed : swimSpeed * 0.4f;
                    FaceTarget(playerTr.position, 130f * Time.deltaTime);
                    if (Time.time >= nextInkTime) PerformInkVolley();
                    if (isPhase2 && frameDist <= 15f && Time.time >= nextSurgeTime) PerformWhirlpoolSurge();
                    return NodeState.RUNNING;
                })
            ),
            // 3. Patroli berenang mengelilingi perairan dalam Samudra
            new BTAction(() =>
            {
                Vector3 toP = patrolTarget - transform.position;
                toP.y = 0f;
                if (toP.magnitude < 4.5f)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    float r = Random.Range(14f, 40f);
                    float tx = Mathf.Clamp(homePos.x + Mathf.Cos(a) * r, -560f, -295f);
                    float tz = Mathf.Clamp(homePos.z + Mathf.Sin(a) * r, -260f, 80f);
                    patrolTarget = new Vector3(tx, seaLevel - 0.8f, tz);
                }
                else
                {
                    frameMoveDir = toP.normalized;
                    frameSpeed = swimSpeed;
                    FaceTarget(patrolTarget, 75f * Time.deltaTime);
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

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTr = pc.transform;
                playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>() ?? pc.GetComponentInParent<Health>();
            }
        }

        if (isDead)
        {
            deathTimer += dt;
            transform.position += Vector3.down * (2.6f * dt);
            if (visualRoot != null) visualRoot.Rotate(14f * dt, 22f * dt, 18f * dt, Space.Self);
            UpdateTopBossBarUI(dt, forceHide: true);
            if (deathTimer >= 3.2f) Destroy(gameObject);
            return;
        }

        if (hitFlashTimer > 0f)
        {
            hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);
            if (hitFlashTimer <= 0f) ClearHitFlash();
        }
        if (slamAnimTimer > 0f)  slamAnimTimer  = Mathf.Max(0f, slamAnimTimer - dt);
        if (inkRecoilTimer > 0f) inkRecoilTimer = Mathf.Max(0f, inkRecoilTimer - dt);
        if (surgeAnimTimer > 0f) surgeAnimTimer = Mathf.Max(0f, surgeAnimTimer - dt);

        frameDist = playerTr != null ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        bool playerInOcean = playerTr != null && playerTr.position.x < -220f;
        frameCanTarget = !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && playerTr != null
                      && playerInOcean && (playerHealth == null || playerHealth.Current > 0f);

        frameMoveDir = Vector3.zero;
        frameSpeed = 0f;

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        // Siklus menyelam dalam & sesekali muncul ke permukaan (kepala mayoritas berada di bawah laut!)
        surfaceCycleTimer -= dt;
        if (surfaceCycleTimer <= 0f)
        {
            isSurfaced = !isSurfaced;
            surfaceCycleTimer = isSurfaced ? Random.Range(6.0f, 8.5f) : Random.Range(14.0f, 19.0f);
            if (isSurfaced && frameDist < 95f)
            {
                EldaraGameplayFx.SpawnBurst(new Vector3(transform.position.x, seaLevel + 0.4f, transform.position.z),
                    new Color(0.75f, 0.96f, 1f), new Color(0.18f, 0.72f, 0.92f), 32, 8.5f, 0.22f, 0.9f);
            }
        }

        // Saat menyelam: kepala berada jauh di bawah permukaan (-14.5m) sehingga hanya ujung tentakel & bayangan raksasa yang terlihat;
        // Saat muncul (sesekali): kepala & mantel menjulang keluar ombak (-1.6m)!
        float baseDepthY = isSurfaced ? (seaLevel - 1.6f) : (seaLevel - 14.5f);
        float bobY = baseDepthY + Mathf.Sin(Time.time * 1.35f) * 0.75f;

        if (frameSpeed > 0.05f && frameMoveDir.sqrMagnitude > 0.01f)
        {
            Vector3 next = transform.position + frameMoveDir * (frameSpeed * dt);
            // Jaga agar Kraken tetap berada di perairan laut dalam (tidak naik ke daratan pantai)
            next.x = Mathf.Min(next.x, -305f);
            next.y = Mathf.Lerp(transform.position.y, bobY, Mathf.Clamp01(dt * 1.85f));
            transform.position = next;
        }
        else
        {
            Vector3 p = transform.position;
            p.y = Mathf.Lerp(p.y, bobY, Mathf.Clamp01(dt * 1.85f));
            transform.position = p;
        }

        UpdateKrakenAnimation(dt);
        UpdateTopBossBarUI(dt, forceHide: false);
    }

    private void PerformTentacleSlam()
    {
        nextMeleeTime = Time.time + (isPhase2 ? 1.65f : 2.15f);
        slamAnimTimer = 0.85f;

        if (playerTr == null || EldaraWorldStore.ShouldIgnorePlayerHostility) return;
        Vector3 hitPos = playerTr.position + Vector3.up * 0.8f;
        float dmg = isPhase2 ? 26f : 20f;
        GoblinWildAI.ApplyDamageToPlayer(playerHealth, hitPos, dmg, isPoison: false);

        var cc = playerTr.GetComponent<CharacterController>();
        if (cc != null && cc.enabled)
        {
            Vector3 push = playerTr.position - transform.position;
            push.y = 0.35f;
            if (push.sqrMagnitude > 0.01f) cc.Move(push.normalized * 2.2f);
        }

        EldaraGameplayFx.SpawnBurst(hitPos, new Color(0.20f, 0.85f, 1.00f), new Color(0.75f, 0.22f, 0.48f), 22, 5.5f, 0.14f, 0.65f);
    }

    private void PerformInkVolley()
    {
        nextInkTime = Time.time + (isPhase2 ? 2.4f : 3.2f);
        inkRecoilTimer = 0.45f;
        if (playerTr == null) return;

        Vector3 origin = transform.position + Vector3.up * 5.2f + transform.forward * 5.8f;
        Vector3 toPlayer = (playerTr.position + Vector3.up * 0.8f - origin).normalized;
        int count = isPhase2 ? 5 : 3;
        float spreadStep = 11f;

        for (int i = 0; i < count; i++)
        {
            float yawOff = (i - (count - 1) * 0.5f) * spreadStep;
            Vector3 dir = Quaternion.Euler(0f, yawOff, 0f) * toPlayer;
            KrakenInkBolt.Spawn(origin, dir, isPhase2 ? 14f : 11f, transform);
        }

        EldaraGameplayFx.SpawnBurst(origin, new Color(0.18f, 0.08f, 0.30f), new Color(0.24f, 0.96f, 0.92f), 14, 3.8f, 0.11f, 0.5f);
    }

    private void PerformWhirlpoolSurge()
    {
        nextSurgeTime = Time.time + 9.0f;
        surgeAnimTimer = 1.10f;
        slamAnimTimer = 0.80f;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.4f,
            new Color(0.18f, 0.94f, 1.00f), new Color(0.62f, 0.18f, 0.85f), 42, 9.5f, 0.18f, 0.9f);
        if (playerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility && frameDist <= 15.5f)
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up, 14f, isPoison: false);
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;
        currentHealth = Mathf.Max(0f, currentHealth - amount);
        hitFlashTimer = 0.16f;
        ApplyHitFlash(new Color(1.0f, 0.36f, 0.30f, 1f));

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 2.0f,
            new Color(0.24f, 0.94f, 1.00f), new Color(0.95f, 0.28f, 0.36f), 14, 4.2f, 0.11f, 0.5f);

        if (!isPhase2 && currentHealth > 0f && currentHealth <= maxHealth * 0.5f)
        {
            isPhase2 = true;
            isSurfaced = true;
            surfaceCycleTimer = 9.0f;
            chaseSpeed = 7.6f;
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 2.4f,
                new Color(1.00f, 0.25f, 0.42f), new Color(0.24f, 0.96f, 1.00f), 48, 9.0f, 0.18f, 1.0f);
            InventoryUI.ShowToast("<color=#FF4D6D>☠ KRAKEN MENGAMUK (FASE 2)!</color> Tentakel dan semburan tintanya semakin ganas!");
        }

        if (currentHealth <= 0f) Die();
    }

    private void Die()
    {
        isDead = true;
        deathTimer = 0f;
        var cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 2.5f,
            new Color(0.22f, 0.98f, 1.00f), new Color(1.00f, 0.86f, 0.28f), 64, 10.5f, 0.22f, 1.3f);

        HotbarHUD.AddExperience(800f);
        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("diamond",    Random.Range(3, 6), showToast: false);
            Inventory.Instance.Add("gold_ingot", Random.Range(4, 8), showToast: false);
            Inventory.Instance.Add("emerald",    Random.Range(2, 5), showToast: false);
            Inventory.Instance.Add("rare_herb",  Random.Range(4, 7), showToast: false);
        }
        InventoryUI.ShowToast("<color=#FFE066>★ KRAKEN PENGUASA SAMUDRA DIKALAHKAN! (+800 XP • Diamond, Emas &amp; Emerald) ★</color>");
    }

    private void FaceTarget(Vector3 targetPos, float maxDeg)
    {
        Vector3 d = targetPos - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), maxDeg);
    }

    private void ApplyHitFlash(Color tint)
    {
        if (bodyRenderers == null) return;
        if (flashMpb == null) flashMpb = new MaterialPropertyBlock();
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] == null) continue;
            bodyRenderers[i].GetPropertyBlock(flashMpb);
            flashMpb.SetColor(PropBaseColor, tint);
            bodyRenderers[i].SetPropertyBlock(flashMpb);
        }
    }

    private void ClearHitFlash()
    {
        if (bodyRenderers == null) return;
        for (int i = 0; i < bodyRenderers.Length; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].SetPropertyBlock(null);
    }

    private void UpdateKrakenAnimation(float dt)
    {
        float speedNorm = Mathf.Clamp01(frameSpeed / Mathf.Max(0.1f, chaseSpeed));
        float phaseRate = (isPhase2 ? 3.5f : 2.35f) + speedNorm * 1.45f;
        swimPhase += dt * phaseRate;

        // 1. Pitch & Roll tubuh organik mengikuti kecepatan renang, belokan, dan hembusan ombak
        float curYaw = transform.eulerAngles.y;
        float yawDelta = Mathf.DeltaAngle(lastYaw, curYaw) / Mathf.Max(0.001f, dt);
        lastYaw = curYaw;

        float targetPitch = speedNorm * 11f + Mathf.Sin(swimPhase * 0.75f) * 3.5f;
        if (slamAnimTimer > 0f)
        {
            float p = 1f - (slamAnimTimer / 0.85f); // 0 -> 1
            // Tarik kepala ke belakang saat ancang-ancang, lalu menghujam kuat ke depan!
            targetPitch += p < 0.45f
                ? Mathf.Lerp(0f, -18f, p / 0.45f)
                : (p < 0.72f ? Mathf.Lerp(-18f, 22f, (p - 0.45f) / 0.27f) : Mathf.Lerp(22f, 0f, (p - 0.72f) / 0.28f));
        }
        float targetRoll = Mathf.Clamp(-yawDelta * 0.16f, -16f, 16f) + Mathf.Cos(swimPhase * 0.6f) * 2.8f;
        currentBodyPitch = Mathf.Lerp(currentBodyPitch, targetPitch, Mathf.Clamp01(dt * 6.5f));
        currentBodyRoll  = Mathf.Lerp(currentBodyRoll,  targetRoll,  Mathf.Clamp01(dt * 5.5f));

        if (visualRoot != null)
        {
            float surgeLift = surgeAnimTimer > 0f ? Mathf.Sin((surgeAnimTimer / 1.10f) * Mathf.PI) * 1.45f : 0f;
            float breathBob = Mathf.Sin(swimPhase * 1.1f) * 0.18f;
            visualRoot.localPosition = new Vector3(0f, breathBob + surgeLift, 0f);
            visualRoot.localRotation = Quaternion.Euler(currentBodyPitch, 0f, currentBodyRoll);
        }

        // 2. Pompa jet-propulsi pada mantel (kembang-kempis asimetris seperti cumi raksasa asli!)
        if (mantlePivot != null)
        {
            float rawWave = Mathf.Sin(swimPhase * 1.35f);
            float jetPulse = rawWave > 0f ? Mathf.Pow(rawWave, 0.7f) : -Mathf.Pow(-rawWave, 1.4f);
            float recoilSquash = inkRecoilTimer > 0f ? Mathf.Sin((inkRecoilTimer / 0.45f) * Mathf.PI) * 0.16f : 0f;
            float sxz = 1f + jetPulse * 0.085f + recoilSquash;
            float sy  = 1f - jetPulse * 0.065f - recoilSquash * 0.7f;
            mantlePivot.localScale = new Vector3(sxz, sy, sxz);
            mantlePivot.localRotation = Quaternion.Euler(-6f + jetPulse * 5.5f, 0f, Mathf.Sin(swimPhase * 0.7f) * 3.5f);
        }

        // 3. Kepakan bergelombang sirip samping mantel (seperti sayap pari/cumi)
        float finFlap = Mathf.Sin(swimPhase * 1.55f - 0.5f) * (16f + speedNorm * 12f);
        float finTwist = Mathf.Cos(swimPhase * 1.55f - 0.5f) * 9f;
        if (finLPivot != null) finLPivot.localRotation = Quaternion.Euler(-14f + finTwist,  12f,  24f + finFlap);
        if (finRPivot != null) finRPivot.localRotation = Quaternion.Euler(-14f + finTwist, -12f, -24f - finFlap);

        // 4. Pelacakan mata ke arah pemain
        if (playerTr != null && eyeLPivot != null && eyeRPivot != null && frameDist < 48f)
        {
            Vector3 localPlayer = visualRoot.InverseTransformPoint(playerTr.position + Vector3.up * 1.0f);
            float eyeYaw = Mathf.Clamp(Mathf.Atan2(localPlayer.x, Mathf.Max(0.5f, localPlayer.z)) * Mathf.Rad2Deg * 0.45f, -22f, 22f);
            float eyePitch = Mathf.Clamp(-localPlayer.y * 2.2f, -14f, 16f);
            eyeLPivot.localRotation = Quaternion.Euler(eyePitch, -22f + eyeYaw, 0f);
            eyeRPivot.localRotation = Quaternion.Euler(eyePitch,  22f + eyeYaw, 0f);
        }

        // 5. Gelombang cahaya bioluminescent berjalan di sepanjang bintik mantel
        if (glowSpotRenderers != null)
        {
            if (glowMpb == null) glowMpb = new MaterialPropertyBlock();
            Color baseGlow = isPhase2 ? new Color(1.00f, 0.22f, 0.52f) : new Color(0.18f, 0.96f, 0.94f);
            for (int i = 0; i < glowSpotRenderers.Length; i++)
            {
                if (glowSpotRenderers[i] == null) continue;
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * (isPhase2 ? 6.5f : 3.4f) - i * 0.85f);
                glowSpotRenderers[i].GetPropertyBlock(glowMpb);
                glowMpb.SetColor(PropEmissionColor, baseGlow * (1.5f + pulse * 3.2f));
                glowSpotRenderers[i].SetPropertyBlock(glowMpb);
            }
        }

        // 6. 8 Tentakel dengan Traveling Wave 3D + Aksi Cambukan Slam / Flare Ink / Spiral Surge
        if (tentacleSegs != null)
        {
            float slamCurve = 0f;
            if (slamAnimTimer > 0f)
            {
                float p = 1f - (slamAnimTimer / 0.85f);
                if (p < 0.45f) slamCurve = Mathf.Lerp(0f, -44f, Mathf.SmoothStep(0f, 1f, p / 0.45f));       // Menggulung tinggi ke atas!
                else if (p < 0.72f) slamCurve = Mathf.Lerp(-44f, 52f, (p - 0.45f) / 0.27f);                 // Mencambuk deras ke bawah!
                else slamCurve = Mathf.Lerp(52f, 0f, Mathf.SmoothStep(0f, 1f, (p - 0.72f) / 0.28f));        // Kembali melambai alami
            }
            float flareBoost = inkRecoilTimer > 0f ? Mathf.Sin((inkRecoilTimer / 0.45f) * Mathf.PI) * -22f : 0f;
            float surgeSpin  = surgeAnimTimer > 0f ? Mathf.Sin((surgeAnimTimer / 1.10f) * Mathf.PI) * 28f : 0f;

            for (int t = 0; t < tentacleSegs.Length; t++)
            {
                float ph = swimPhase + t * 0.785f;
                bool frontTentacle = (t == 0 || t == 1 || t == 7);
                for (int s = 0; s < tentacleSegs[t].Length; s++)
                {
                    var seg = tentacleSegs[t][s];
                    if (seg == null) continue;
                    float segFrac = (s + 1) / 4f;
                    // Lengkungan kolosal: pangkal menjulang tinggi keluar air (-38°), lalu melengkung anggun ke luar & atas!
                    float archBase = s == 0 ? -38f : (s == 1 ? 26f : (s == 2 ? 22f : -18f));
                    float wavePitch = Mathf.Sin(ph - s * 0.82f) * (12f + s * 8.5f);
                    float waveYaw   = Mathf.Cos(ph * 0.85f - s * 0.70f) * (9f + s * 6.5f) + surgeSpin * segFrac;
                    float waveRoll  = Mathf.Sin(ph * 0.65f - s * 0.55f) * (6f + s * 3.5f);
                    float actionPitch = (frontTentacle ? slamCurve * (0.35f + segFrac * 0.65f) : 0f) + flareBoost * (1f - segFrac * 0.4f);

                    seg.localRotation = Quaternion.Euler(archBase + wavePitch + actionPitch, waveYaw, waveRoll);
                }
            }
        }

        // 7. Percikan buih air halus di permukaan laut saat Kraken bergerak
        sprayFxTimer -= dt;
        if (sprayFxTimer <= 0f && frameDist < 65f)
        {
            sprayFxTimer = isPhase2 ? 0.35f : 0.65f;
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 foamPos = transform.position + new Vector3(Mathf.Cos(a) * 3.4f, 0.75f, Mathf.Sin(a) * 3.4f);
            EldaraGameplayFx.SpawnBurst(foamPos, new Color(0.75f, 0.95f, 1f), new Color(0.24f, 0.72f, 0.92f), 4, 1.9f, 0.08f, 0.35f);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  TOP-OF-SCREEN BOSS HP BAR UI (SELALU KELIHATAN DI ATAS LAYAR!)
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildTopBossBarUI()
    {
        bossCanvasGo = new GameObject("KrakenBossBar_Canvas");
        bossCanvasGo.transform.SetParent(transform, false);
        var canvas = bossCanvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;
        var scaler = bossCanvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var rootGo = new GameObject("BossBarRoot", typeof(RectTransform), typeof(CanvasGroup));
        rootGo.transform.SetParent(bossCanvasGo.transform, false);
        bossBarGroup = rootGo.GetComponent<CanvasGroup>();
        bossBarGroup.alpha = 0f;
        bossBarGroup.interactable = false;
        bossBarGroup.blocksRaycasts = false;

        var rt = rootGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -112f);
        rt.sizeDelta = new Vector2(540f, 64f);

        // Panel gelap semi-transparan dengan bingkai merah-emas
        var bg = rootGo.AddComponent<Image>();
        bg.color = new Color(0.06f, 0.07f, 0.11f, 0.84f);

        // Judul Boss di atas bar
        var titleGo = new GameObject("BossTitle", typeof(RectTransform));
        titleGo.transform.SetParent(rootGo.transform, false);
        var trt = titleGo.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 0.52f); trt.anchorMax = new Vector2(1f, 1f);
        trt.offsetMin = new Vector2(12f, 0f);   trt.offsetMax = new Vector2(-12f, -4f);
        bossTitleText = titleGo.AddComponent<TextMeshProUGUI>();
        bossTitleText.text = $"—  {bossTitle}  —";
        bossTitleText.fontSize = 20f;
        bossTitleText.fontStyle = FontStyles.Bold;
        bossTitleText.alignment = TextAlignmentOptions.Center;
        bossTitleText.color = new Color(1.00f, 0.84f, 0.42f);

        // Track bar HP
        var trackGo = new GameObject("HpTrack", typeof(RectTransform));
        trackGo.transform.SetParent(rootGo.transform, false);
        var trackRt = trackGo.GetComponent<RectTransform>();
        trackRt.anchorMin = new Vector2(0f, 0f); trackRt.anchorMax = new Vector2(1f, 0.48f);
        trackRt.offsetMin = new Vector2(14f, 8f); trackRt.offsetMax = new Vector2(-14f, -4f);
        var trackImg = trackGo.AddComponent<Image>();
        trackImg.color = new Color(0.16f, 0.10f, 0.14f, 0.95f);

        // Fill bar HP
        var fillGo = new GameObject("HpFill", typeof(RectTransform));
        fillGo.transform.SetParent(trackGo.transform, false);
        bossBarFillRt = fillGo.GetComponent<RectTransform>();
        bossBarFillRt.anchorMin = Vector2.zero;
        bossBarFillRt.anchorMax = Vector2.one;
        bossBarFillRt.offsetMin = new Vector2(2f, 2f);
        bossBarFillRt.offsetMax = new Vector2(-2f, -2f);
        bossBarFillImg = fillGo.AddComponent<Image>();
        bossBarFillImg.color = new Color(0.88f, 0.16f, 0.28f, 1f);

        // Angka HP di tengah bar
        var hpGo = new GameObject("HpText", typeof(RectTransform));
        hpGo.transform.SetParent(trackGo.transform, false);
        var hrt = hpGo.GetComponent<RectTransform>();
        hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
        hrt.offsetMin = Vector2.zero; hrt.offsetMax = Vector2.zero;
        bossHpText = hpGo.AddComponent<TextMeshProUGUI>();
        bossHpText.fontSize = 14f;
        bossHpText.fontStyle = FontStyles.Bold;
        bossHpText.alignment = TextAlignmentOptions.Center;
        bossHpText.color = Color.white;
    }

    private void UpdateTopBossBarUI(float dt, bool forceHide)
    {
        if (bossBarGroup == null) return;

        bool uiBlocking =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen;

        bool show = !forceHide && !isDead && !uiBlocking && frameDist <= bossBarShowRadius;
        currentBarAlpha = Mathf.MoveTowards(currentBarAlpha, show ? 1f : 0f, dt * 4.5f);
        bossBarGroup.alpha = currentBarAlpha;

        if (currentBarAlpha > 0.01f)
        {
            float pct = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
            if (bossBarFillRt != null)
                bossBarFillRt.anchorMax = new Vector2(pct, 1f);
            if (bossBarFillImg != null)
                bossBarFillImg.color = isPhase2
                    ? new Color(1.00f, 0.20f, 0.48f, 1f)
                    : new Color(0.86f, 0.16f, 0.26f, 1f);
            if (bossTitleText != null)
                bossTitleText.text = isPhase2
                    ? "—  KRAKEN MENGAMUK (FASE 2)  —"
                    : $"—  {bossTitle}  —";
            if (bossHpText != null)
                bossHpText.text = $"{Mathf.CeilToInt(currentHealth)} / {Mathf.CeilToInt(maxHealth)}";
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  MODEL KRAKEN ORGANIK HD (NON-KOTAK + 8 TENTAKEL BERGERAK)
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildOrganicKrakenModel()
    {
        EnsureKrakenMaterials();

        visualRoot = new GameObject("KrakenModel_HD").transform;
        visualRoot.SetParent(transform, false);
        visualRoot.localScale = Vector3.one * 3.1f;

        // 1. Kepala & Leher Bawah Bulat Organik
        Part(PrimitiveType.Sphere, visualRoot, new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(3.6f, 2.7f, 3.8f), matSkin);
        Part(PrimitiveType.Sphere, visualRoot, new Vector3(0f, -0.35f, 0f), Vector3.zero, new Vector3(2.8f, 1.4f, 2.8f), matUnderbelly);
        // Paruh tajam di bawah mulut
        Part(PrimitiveType.Sphere, visualRoot, new Vector3(0f, -0.95f, 0.25f), new Vector3(18f, 0f, 0f), new Vector3(0.95f, 1.15f, 0.95f), matBeak);

        // 2. Mantel Raksasa Menjulang ke Atas + 2 Sirip Samping Lebar + Bintik Bioluminescent
        mantlePivot = new GameObject("MantlePivot").transform;
        mantlePivot.SetParent(visualRoot, false);
        mantlePivot.localPosition = new Vector3(0f, 1.65f, -0.35f);

        Part(PrimitiveType.Capsule, mantlePivot, new Vector3(0f, 1.85f, -0.25f), new Vector3(-16f, 0f, 0f), new Vector3(3.4f, 2.75f, 3.6f), matSkin);
        Part(PrimitiveType.Sphere,  mantlePivot, new Vector3(0f, 3.75f, -0.75f), Vector3.zero,               new Vector3(2.5f, 2.2f, 2.7f), matSkin);
        // Sirip samping melengkung kiri & kanan dengan pivot sendi agar bisa mengepak bergelombang!
        finLPivot = new GameObject("FinL_Pivot").transform;
        finLPivot.SetParent(mantlePivot, false);
        finLPivot.localPosition = new Vector3(-1.35f, 2.95f, -0.65f);
        Part(PrimitiveType.Sphere, finLPivot, new Vector3(-0.75f, 0f, 0f), Vector3.zero, new Vector3(1.85f, 0.34f, 2.35f), matUnderbelly);

        finRPivot = new GameObject("FinR_Pivot").transform;
        finRPivot.SetParent(mantlePivot, false);
        finRPivot.localPosition = new Vector3( 1.35f, 2.95f, -0.65f);
        Part(PrimitiveType.Sphere, finRPivot, new Vector3( 0.75f, 0f, 0f), Vector3.zero, new Vector3(1.85f, 0.34f, 2.35f), matUnderbelly);

        // Bintik bercahaya bioluminescent di punggung mantel (berdenyut bergelombang)
        glowSpotRenderers = new Renderer[6];
        for (int i = 0; i < 6; i++)
        {
            float y = 1.1f + i * 0.52f;
            float side = (i % 2 == 0) ? -1.15f : 1.15f;
            var sp = PartObj(PrimitiveType.Sphere, mantlePivot, new Vector3(side, y, 0.65f - i * 0.16f), Vector3.zero, new Vector3(0.36f, 0.42f, 0.24f), matGlowSpot);
            glowSpotRenderers[i] = sp.GetComponent<Renderer>();
        }

        // 3. Sepasang Mata Emas-Amber Menyala Tajam dengan pivot pelacakan pemain + Alis Kerut Garang
        for (int s = -1; s <= 1; s += 2)
        {
            var ePivot = new GameObject(s < 0 ? "EyeL_Pivot" : "EyeR_Pivot").transform;
            ePivot.SetParent(visualRoot, false);
            ePivot.localPosition = new Vector3(s * 1.38f, 0.85f, 1.35f);
            ePivot.localRotation = Quaternion.Euler(0f, s * 22f, 0f);
            if (s < 0) eyeLPivot = ePivot; else eyeRPivot = ePivot;

            Part(PrimitiveType.Sphere, ePivot, Vector3.zero, Vector3.zero, new Vector3(0.72f, 0.56f, 0.50f), matEyeGlow);
            Part(PrimitiveType.Cube,   ePivot, new Vector3(0f, 0f, 0.22f), Vector3.zero, new Vector3(0.14f, 0.42f, 0.16f), matPupil);
            Part(PrimitiveType.Capsule,visualRoot, new Vector3(s * 1.32f, 1.24f, 1.30f), new Vector3(0f, s * 20f, s * -22f), new Vector3(0.32f, 0.65f, 0.36f), matSkin);
        }

        // 4. 8 Tentakel Raksasa Berbuku (masing-masing 4 segmen meruncing + cangkir hisap)
        tentacleSegs = new Transform[8][];
        for (int t = 0; t < 8; t++)
        {
            float ang = (t / 8f) * Mathf.PI * 2f;
            Vector3 baseDir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
            var tRoot = new GameObject($"Tentacle_{t}").transform;
            tRoot.SetParent(visualRoot, false);
            tRoot.localPosition = baseDir * 1.45f + Vector3.up * -0.10f;
            tRoot.localRotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f);

            tentacleSegs[t] = new Transform[4];
            Transform curParent = tRoot;
            for (int s = 0; s < 4; s++)
            {
                var segPivot = new GameObject($"Seg_{s}").transform;
                segPivot.SetParent(curParent, false);
                segPivot.localPosition = s == 0 ? Vector3.zero : new Vector3(0f, -0.15f, 1.55f - s * 0.12f);
                tentacleSegs[t][s] = segPivot;

                float thick = Mathf.Lerp(0.72f, 0.24f, s / 3f);
                float len   = Mathf.Lerp(1.05f, 0.80f, s / 3f);
                Part(PrimitiveType.Capsule, segPivot, new Vector3(0f, -0.05f, len * 0.72f), new Vector3(84f, 0f, 0f), new Vector3(thick, len, thick), matSkin);
                // Cangkir hisap (suction cups) di sisi bawah tentakel
                Part(PrimitiveType.Sphere, segPivot, new Vector3(0f, -thick * 0.42f, len * 0.55f), Vector3.zero, Vector3.one * (thick * 0.42f), matSucker);
                Part(PrimitiveType.Sphere, segPivot, new Vector3(0f, -thick * 0.42f, len * 1.05f), Vector3.zero, Vector3.one * (thick * 0.36f), matSucker);

                curParent = segPivot;
            }
        }

        // Hitbox kolosal mengikuti skala 3.1x (tubuh, mantel, & pangkal tentakel) agar mudah diserang pedang/panah!
        var mainCol = gameObject.AddComponent<SphereCollider>();
        mainCol.center = new Vector3(0f, 3.2f, 0f);
        mainCol.radius = 8.2f;

        var crownCol = mantlePivot.gameObject.AddComponent<SphereCollider>();
        crownCol.center = new Vector3(0f, 2.2f, -0.4f);
        crownCol.radius = 2.6f;

        bodyRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
    }

    private static void Part(PrimitiveType pt, Transform parent, Vector3 lp, Vector3 rot, Vector3 sc, Material mat)
    {
        PartObj(pt, parent, lp, rot, sc, mat);
    }

    private static GameObject PartObj(PrimitiveType pt, Transform parent, Vector3 lp, Vector3 rot, Vector3 sc, Material mat)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = Quaternion.Euler(rot);
        g.transform.localScale = sc;
        Destroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.On;
        r.receiveShadows = true;
        return g;
    }

    private static void EnsureKrakenMaterials()
    {
        if (sMatsBuilt && matSkin != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        matSkin       = MakeMat(sh, "M_KrakenSkin_HD",    Color.white, 0.48f, 0.08f, null, MakeKrakenSkinTex(256));
        matUnderbelly = MakeMat(sh, "M_KrakenBelly_HD",   new Color(0.56f, 0.22f, 0.34f), 0.42f, 0.05f);
        matSucker     = MakeMat(sh, "M_KrakenSucker_HD",  new Color(0.86f, 0.62f, 0.66f), 0.35f, 0f);
        matBeak       = MakeMat(sh, "M_KrakenBeak_HD",    new Color(0.14f, 0.11f, 0.16f), 0.65f, 0.25f);
        matPupil      = MakeMat(sh, "M_KrakenPupil_HD",   new Color(0.04f, 0.02f, 0.05f), 0.90f, 0f);
        matGlowSpot   = MakeMat(sh, "M_KrakenGlow_HD",    new Color(0.22f, 0.96f, 0.94f), 0.80f, 0f, new Color(0.18f, 0.96f, 0.94f) * 3.0f);
        matEyeGlow    = MakeMat(sh, "M_KrakenEye_HD",     new Color(1.00f, 0.78f, 0.16f), 0.85f, 0f, new Color(1.00f, 0.68f, 0.12f) * 3.2f);
        sMatsBuilt = true;
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Color? em = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = name, enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (em.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value);
        }
        return m;
    }

    private static Texture2D MakeKrakenSkinTex(int s)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            float n1 = Mathf.PerlinNoise(u * 10f + 1.4f, v * 10f + 2.7f);
            float n2 = Mathf.PerlinNoise(u * 28f + 5.1f, v * 28f + 3.9f);
            Color deepCrimson = new Color(0.36f, 0.10f, 0.22f);
            Color abyssIndigo = new Color(0.16f, 0.11f, 0.28f);
            Color spotTeal    = new Color(0.16f, 0.54f, 0.56f);
            Color c = Color.Lerp(abyssIndigo, deepCrimson, n1);
            if (n2 > 0.74f) c = Color.Lerp(c, spotTeal, (n2 - 0.74f) / 0.26f);
            px[y * s + x] = c;
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }
}

/// <summary>Proyektil Tinta &amp; Energi Laut Dalam yang ditembakkan Boss Kraken Samudra.</summary>
public class KrakenInkBolt : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private Transform owner;
    private float life = 4.2f;
    private Transform playerTr;
    private Health playerHealth;

    private static Material boltMat;

    public static void Spawn(Vector3 origin, Vector3 dir, float dmg, Transform owner)
    {
        if (boltMat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            boltMat = new Material(sh);
            Color col = new Color(0.18f, 0.08f, 0.30f);
            if (boltMat.HasProperty("_BaseColor")) boltMat.SetColor("_BaseColor", col);
            boltMat.EnableKeyword("_EMISSION");
            if (boltMat.HasProperty("_EmissionColor")) boltMat.SetColor("_EmissionColor", new Color(0.24f, 0.92f, 0.96f) * 2.4f);
        }

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "KrakenInkBolt";
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * 0.52f;
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = boltMat;

        var b = go.AddComponent<KrakenInkBolt>();
        b.velocity = dir.normalized * 16.5f;
        b.damage = dmg;
        b.owner = owner;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            b.playerTr = pc.transform;
            b.playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>() ?? pc.GetComponentInParent<Health>();
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        Vector3 prev = transform.position;
        Vector3 next = prev + velocity * dt;
        transform.position = next;

        if (playerTr != null && !EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            Vector3 torso = playerTr.position + Vector3.up * 0.95f;
            if ((torso - next).sqrMagnitude <= 1.25f * 1.25f)
            {
                GoblinWildAI.ApplyDamageToPlayer(playerHealth, torso, damage, isPoison: true);
                EldaraGameplayFx.SpawnBurst(torso, new Color(0.15f, 0.06f, 0.25f), new Color(0.22f, 0.94f, 0.98f), 14, 3.8f, 0.09f, 0.45f);
                Destroy(gameObject);
            }
        }
    }
}
