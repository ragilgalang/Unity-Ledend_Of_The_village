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

    public const int TotalHealthLayers = 5;
    public const float KrakenVisualScale = 3.7f;

    public string bossTitle = "KRAKEN PENGUASA SAMUDRA";
    public float layerMaxHealth = 450f;
    public float whiteShieldMaxHealth = 380f;
    public float angryMaxHealth = 1000f;
    public float angryWhiteShieldMaxHealth = 500f;
    public float angryChargeDuration = 5.0f;
    public float angryStunDuration = 3.0f;
    public float angrySummonInterval = 10.0f;
    public int angrySummonCount = 6;
    public float swimSpeed = 4.8f;
    public float chaseSpeed = 7.4f;
    public float meleeRange = 19.5f;
    public float rangedRange = 64.0f;
    public float bossBarShowRadius = 125.0f;
    public float firstSightBlindnessRadius = 90.0f;
    public float outOfCombatRegenDelay = 7.5f;
    public float outOfCombatRegenRate = 24.0f;
    public float layerRegenStepDelay = 3.2f;

    public override bool IsMobDead => isDead;

    // 5-Layer HP State (Lapis 1..4 punya ability khusus, Lapis 5 normal) + ANGRY KRAKEN MODE
    private int currentLayer = 1;
    private float currentLayerHealth;
    private float whiteShieldHealth;
    private float lastDamageTime = -999f;
    private float lastHitAcceptTime = -999f;
    private float layerRestoreTimer;
    private bool layer1RegenTriggered;
    private float layer1RegenTimer;
    private bool isOutOfCombatRegening;

    // Angry Kraken Charge (5s), Player Stun (3s), & Angry Mode (1000 HP + 5 Mini Kraken setiap 10s)
    private bool isAngryCharging;
    private bool isAngryMode;
    private float angryChargeTimer;
    private float angryChargeFxTimer;
    private float angrySummonTimer;
    private float playerStunTimer;
    private bool didLockPlayerInputForStun;
    private PlayerController cachedPlayerCtrl;

    // First-encounter 30s Blindness effect
    private bool hasTriggeredFirstSightBlindness;
    private float blindnessTimer;
    private readonly List<MiniKrakenMinionAI> activeMinions = new List<MiniKrakenMinionAI>();

    // Orbit around Ocean Relic Guardian building
    private Vector2 orbitCenterXZ;
    private float orbitAngle;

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
    private float regenFxTimer;
    private float swimPhase;
    private float surfaceCycleTimer = 18f;
    private bool isSurfaced = false;
    private float currentBodyPitch;
    private float currentBodyRoll;
    private float lastYaw;
    private float seaLevel;
    private Vector3 homePos;
    private Vector3 patrolTarget;
    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();
    private OceanKrakenBossAudio bossAudio;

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

    // Top-of-screen Boss HP Bar UI + First-Encounter Blindness Overlay
    private GameObject bossCanvasGo;
    private CanvasGroup bossBarGroup;
    private RectTransform bossBarFillRt;
    private Image bossBarFillImg;
    private TextMeshProUGUI bossTitleText;
    private TextMeshProUGUI bossHpText;
    private TextMeshProUGUI bossAbilityText;
    private Image[] layerPipImgs;
    private CanvasGroup blindnessGroup;
    private TextMeshProUGUI blindnessStatusText;
    private CanvasGroup stunOverlayGroup;
    private TextMeshProUGUI stunStatusText;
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
        ReleasePlayerStunIfLocked();
        if (ActiveBoss == this) ActiveBoss = null;
        if (bossCanvasGo != null) Destroy(bossCanvasGo);
    }

    private void ReleasePlayerStunIfLocked()
    {
        if (didLockPlayerInputForStun)
        {
            if (cachedPlayerCtrl != null) cachedPlayerCtrl.inputLocked = false;
            didLockPlayerInputForStun = false;
        }
        playerStunTimer = 0f;
    }

    private void InitializeBoss()
    {
        seaLevel = Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel;
        orbitCenterXZ = ResolveRelicBuildingCenterXZ();
        orbitAngle = Random.Range(0f, Mathf.PI * 2f);

        float startRadius = 40f;
        homePos = new Vector3(
            orbitCenterXZ.x + Mathf.Cos(orbitAngle) * startRadius,
            seaLevel - 29.5f,
            orbitCenterXZ.y + Mathf.Sin(orbitAngle) * startRadius);
        transform.position = homePos;

        currentLayer = 1;
        currentLayerHealth = layerMaxHealth;
        whiteShieldHealth = 0f;
        layer1RegenTriggered = false;
        layer1RegenTimer = 0f;
        hasTriggeredFirstSightBlindness = false;
        blindnessTimer = 0f;
        patrolTarget = homePos;

        BuildOrganicKrakenModel();
        BuildTopBossBarUI();
        BuildBehaviourTree();
        bossAudio = gameObject.AddComponent<OceanKrakenBossAudio>();
    }

    private Vector2 ResolveRelicBuildingCenterXZ()
    {
        var ruinsObj = GameObject.Find("Ocean_PrismarineRuins_HD");
        if (ruinsObj != null)
            return new Vector2(ruinsObj.transform.position.x, ruinsObj.transform.position.z);
        return OceanBiomeEldaraUpgrader.RuinsPosXZ;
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
            // 3. Patroli berenang mengitari bangunan penjaga Relic Samudra
            new BTAction(() =>
            {
                orbitCenterXZ = ResolveRelicBuildingCenterXZ();
                orbitAngle += 0.22f * Time.deltaTime;
                float orbitRadius = 40f + Mathf.Sin(Time.time * 0.35f) * 6f;
                float tx = Mathf.Min(orbitCenterXZ.x + Mathf.Cos(orbitAngle) * orbitRadius, -295f);
                float tz = orbitCenterXZ.y + Mathf.Sin(orbitAngle) * orbitRadius;
                patrolTarget = new Vector3(tx, seaLevel - 29.5f, tz);

                Vector3 toP = patrolTarget - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.25f)
                {
                    frameMoveDir = toP.normalized;
                    frameSpeed = swimSpeed;
                    FaceTarget(patrolTarget, 78f * Time.deltaTime);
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
                cachedPlayerCtrl = pc;
                playerTr = pc.transform;
                playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>() ?? pc.GetComponentInParent<Health>();
            }
        }

        // ── Kelola Stun Pemain (3 detik saat Kraken nge-charge ke Mode Angry) ──
        if (playerStunTimer > 0f)
        {
            playerStunTimer = Mathf.Max(0f, playerStunTimer - dt);
            if (cachedPlayerCtrl != null)
            {
                cachedPlayerCtrl.inputLocked = true;
                didLockPlayerInputForStun = true;
            }
            if (playerStunTimer <= 0f)
                ReleasePlayerStunIfLocked();
        }

        if (isDead)
        {
            deathTimer += dt;
            transform.position += Vector3.down * (2.6f * dt);
            if (visualRoot != null) visualRoot.Rotate(14f * dt, 22f * dt, 18f * dt, Space.Self);
            UpdateTopBossBarUI(dt, forceHide: true);
            if (bossAudio != null) bossAudio.UpdateBossAudio(dt, frameDist, isDead: true, isAngryOrCharging: false);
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

        // ── Mode Charge menuju ANGRY KRAKEN (durasi 5 detik) ──
        if (isAngryCharging)
        {
            angryChargeTimer = Mathf.Max(0f, angryChargeTimer - dt);
            float chargeProgress = 1f - (angryChargeTimer / Mathf.Max(0.1f, angryChargeDuration));
            currentLayerHealth = Mathf.Lerp(0f, angryMaxHealth, chargeProgress);

            angryChargeFxTimer -= dt;
            if (angryChargeFxTimer <= 0f)
            {
                angryChargeFxTimer = 0.42f;
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 8.0f,
                    new Color(1.00f, 0.14f, 0.22f), new Color(1.00f, 0.72f, 0.18f), 26, 9.5f, 0.18f, 0.75f);
            }

            // Kraken naik dramatis & bergetar saat mengisi energi amarah
            Vector3 pCharge = transform.position;
            pCharge.y = Mathf.Lerp(pCharge.y, seaLevel - 15.0f, Mathf.Clamp01(dt * 2.2f));
            transform.position = pCharge;

            if (angryChargeTimer <= 0f)
            {
                FinishAngryChargeAndEnterAngryMode();
            }

            UpdateKrakenAnimation(dt);
            UpdateTopBossBarUI(dt, forceHide: false);
            if (bossAudio != null) bossAudio.UpdateBossAudio(dt, frameDist, isDead: false, isAngryOrCharging: true);
            return;
        }

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        // ── Mode ANGRY KRAKEN: Memanggil 6 Kraken Kecil setiap jeda 10 detik! ──
        if (isAngryMode)
        {
            angrySummonTimer -= dt;
            if (angrySummonTimer <= 0f)
            {
                angrySummonTimer = angrySummonInterval;
                PruneDeadMinions();
                if (frameDist <= bossBarShowRadius)
                {
                    SpawnMiniKrakenSwarm(angrySummonCount);
                    EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 6.0f,
                        new Color(1.00f, 0.18f, 0.28f), new Color(1.00f, 0.56f, 0.18f), 32, 9.0f, 0.18f, 0.85f);
                    InventoryUI.ShowToast($"<color=#FF4D5E>☠ ANGRY KRAKEN memanggil {angrySummonCount} Kraken Kecil baru!</color>");
                }
            }
        }

        // ── First-Encounter Blindness 30 detik saat karakter pertama kali bertemu Kraken ──
        if (!hasTriggeredFirstSightBlindness && playerTr != null && playerInOcean && frameDist <= firstSightBlindnessRadius)
        {
            hasTriggeredFirstSightBlindness = true;
            blindnessTimer = 30.0f;
            EldaraGameplayFx.SpawnBurst(playerTr.position + Vector3.up * 1.2f,
                new Color(0.05f, 0.02f, 0.12f), new Color(0.16f, 0.65f, 0.85f), 28, 4.5f, 0.16f, 0.85f);
            if (bossAudio != null) bossAudio.PlayRoar(frameDist);
            InventoryUI.ShowToast("<color=#B388FF>☠ KRAKEN MENYEMBURKAN KABUT TINTA ABYSSAL! Pandangan gelap (Blindness) selama 30 detik!</color>");
        }
        if (blindnessTimer > 0f)
            blindnessTimer = Mathf.Max(0f, blindnessTimer - dt);

        // ── Ability Lapis 1: Regenerasi HP aktif 15 HP/detik selama 10-20 detik ──
        if (layer1RegenTimer > 0f && currentLayer == 1 && !isAngryMode)
        {
            layer1RegenTimer = Mathf.Max(0f, layer1RegenTimer - dt);
            currentLayerHealth = Mathf.Min(layerMaxHealth, currentLayerHealth + 15.0f * dt);
            regenFxTimer -= dt;
            if (regenFxTimer <= 0f)
            {
                regenFxTimer = 0.65f;
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 8f,
                    new Color(0.24f, 1.00f, 0.62f), new Color(0.18f, 0.90f, 0.95f), 10, 5.2f, 0.14f, 0.6f);
            }
        }

        // ── Pemulihan HP + Lapisan HP yang Hilang jika pemain meninggalkan Kraken / tidak menyerang ──
        isOutOfCombatRegening = false;
        float activeMaxHp = isAngryMode ? angryMaxHealth : layerMaxHealth;
        float activeWhiteMax = isAngryMode ? angryWhiteShieldMaxHealth : whiteShieldMaxHealth;
        bool playerLeftArea = frameDist > bossBarShowRadius || !playerInOcean;
        bool shouldRecover = !isAngryCharging && layer1RegenTimer <= 0f &&
            (playerLeftArea || (lastDamageTime > -100f && (Time.time - lastDamageTime) >= outOfCombatRegenDelay));

        if (shouldRecover)
        {
            if (currentLayerHealth < activeMaxHp)
            {
                currentLayerHealth = Mathf.Min(activeMaxHp, currentLayerHealth + outOfCombatRegenRate * dt);
                isOutOfCombatRegening = true;
                layerRestoreTimer = 0f;
            }
            else if ((isAngryMode || currentLayer == 2) && whiteShieldHealth < activeWhiteMax)
            {
                whiteShieldHealth = Mathf.Min(activeWhiteMax, whiteShieldHealth + outOfCombatRegenRate * dt);
                isOutOfCombatRegening = true;
                layerRestoreTimer = 0f;
            }
            else if (isAngryMode || currentLayer > 1)
            {
                // HP lapis aktif sudah penuh -> pulihkan lapisan yang sudah hilang satu per satu!
                isOutOfCombatRegening = true;
                layerRestoreTimer += dt;
                if (layerRestoreTimer >= layerRegenStepDelay)
                {
                    layerRestoreTimer = 0f;
                    if (isAngryMode)
                    {
                        isAngryMode = false;
                        currentLayer = TotalHealthLayers; // Kembali ke Lapis 5 penuh
                        currentLayerHealth = layerMaxHealth;
                        whiteShieldHealth = 0f;
                        chaseSpeed = 7.4f;
                        swimSpeed = 4.8f;
                    }
                    else if (currentLayer > 1)
                    {
                        currentLayer--;
                        currentLayerHealth = layerMaxHealth;
                        whiteShieldHealth = (currentLayer == 2) ? whiteShieldMaxHealth : 0f;
                        if (currentLayer == 1)
                        {
                            layer1RegenTriggered = false;
                            isPhase2 = false;
                        }
                    }
                }
            }
        }
        else
        {
            layerRestoreTimer = 0f;
        }

        // Siklus menyelam penuh di dalam laut & sesekali benar-benar naik ke permukaan!
        // Tinggi puncak mantel Kraken (skala 3.7x) adalah ~24.05m di atas pivot root.
        surfaceCycleTimer -= dt;
        if (surfaceCycleTimer <= 0f)
        {
            isSurfaced = !isSurfaced;
            surfaceCycleTimer = isSurfaced ? Random.Range(7.5f, 10.0f) : Random.Range(14.0f, 19.0f);
            if (isSurfaced && frameDist < 130f)
            {
                if (bossAudio != null) bossAudio.PlayRoar(frameDist);
                EldaraGameplayFx.SpawnBurst(new Vector3(transform.position.x, seaLevel + 0.6f, transform.position.z),
                    new Color(0.75f, 0.96f, 1f), new Color(0.18f, 0.72f, 0.92f), 44, 11.5f, 0.25f, 1.0f);
            }
        }

        // Saat menyelam (-29.5m): puncak mantel (+24.05m) berada di -5.45m DI BAWAH permukaan air (tidak ada bagian muncul);
        // Saat sesekali muncul (-10.5m): kepala, mata & mantel raksasa (+13.5m) menjulang dramatis menembus ombak!
        float baseDepthY = isSurfaced ? (seaLevel - 10.5f) : (seaLevel - 29.5f);
        float bobY = baseDepthY + Mathf.Sin(Time.time * 1.35f) * 0.65f;

        if (frameSpeed > 0.05f && frameMoveDir.sqrMagnitude > 0.01f)
        {
            float vertBias = Mathf.Clamp((bobY - transform.position.y) * (isSurfaced ? 0.55f : 0.35f), -0.65f, 0.75f);
            Vector3 desired3D = new Vector3(frameMoveDir.x, vertBias, frameMoveDir.z).normalized;
            EldaraSmartMobSteering.StepAquatic3D(
                transform, smartSteer, desired3D, frameSpeed, dt,
                bodyRadius: 9.2f, minY: seaLevel - 38f, maxY: isSurfaced ? (seaLevel - 9.5f) : (seaLevel - 25.5f), maxX: -310f, ignoreTarget: playerTr);
            // Pastikan naik/turun vertikal mulus mencapai target kedalaman (agar benar-benar naik ke permukaan saat isSurfaced!)
            Vector3 pSync = transform.position;
            pSync.y = Mathf.Lerp(pSync.y, bobY, Mathf.Clamp01(dt * (isSurfaced ? 2.2f : 1.35f)));
            transform.position = pSync;
        }
        else
        {
            Vector3 p = transform.position;
            p.y = Mathf.Lerp(p.y, bobY, Mathf.Clamp01(dt * (isSurfaced ? 2.2f : 1.45f)));
            transform.position = p;
        }

        UpdateKrakenAnimation(dt);
        UpdateTopBossBarUI(dt, forceHide: false);
        if (bossAudio != null) bossAudio.UpdateBossAudio(dt, frameDist, isDead: false, isAngryOrCharging: isAngryMode || isAngryCharging);
    }

    private void PerformTentacleSlam()
    {
        nextMeleeTime = Time.time + (isPhase2 ? 1.65f : 2.15f);
        slamAnimTimer = 0.85f;
        if (bossAudio != null) bossAudio.PlayTentacleSlam(frameDist);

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

        // Cegah double-hit multi-collider dalam 1 ayunan senjata/tangan (0.18 detik i-frame)
        if (Time.time - lastHitAcceptTime < 0.18f) return;
        lastHitAcceptTime = Time.time;

        // Selama 5 detik nge-charge ke Mode Angry, Kraken menyerap energi (kebal sementara)
        if (isAngryCharging)
        {
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 4.5f,
                new Color(1.00f, 0.64f, 0.20f), new Color(1.00f, 0.18f, 0.28f), 10, 4.5f, 0.11f, 0.4f);
            return;
        }

        lastDamageTime = Time.time;
        layerRestoreTimer = 0f;

        // Lapis 4 & Mode Angry Kraken: Pengurangan kerusakan yang diterima sebesar 50%!
        bool hasArmorReduction = (currentLayer == 4 || isAngryMode);
        float effectiveDamage = hasArmorReduction ? (amount * 0.50f) : amount;

        bool hasWhiteShield = (currentLayer == 2 || isAngryMode) && whiteShieldHealth > 0f;
        hitFlashTimer = 0.24f;
        inkRecoilTimer = Mathf.Max(inkRecoilTimer, 0.25f);
        Color flashTint = hasWhiteShield
            ? new Color(1.0f, 1.0f, 1.0f, 1f)
            : (hasArmorReduction ? new Color(1.0f, 0.28f, 0.52f, 1f) : new Color(1.0f, 0.14f, 0.14f, 1f));
        ApplyHitFlash(flashTint);

        // Ledakan partikel hit besar tepat di sisi tubuh Kraken yang menghadap pemain agar sangat jelas terlihat!
        Vector3 dirToPlayer = playerTr != null ? (playerTr.position - transform.position).normalized : transform.forward;
        Vector3 hitFxPos = transform.position + dirToPlayer * 7.8f + Vector3.up * 5.2f;
        EldaraGameplayFx.SpawnBurst(hitFxPos,
            flashTint, new Color(1.00f, 0.88f, 0.28f), 28, 7.2f, 0.22f, 0.72f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 9.5f,
            flashTint, new Color(0.24f, 0.94f, 1.00f), 16, 6.0f, 0.18f, 0.60f);

        // Lapis 2 (380 HP Putih) & Mode Angry Kraken (500 HP Putih): Harus habiskan HP Putih dulu!
        if (hasWhiteShield)
        {
            whiteShieldHealth = Mathf.Max(0f, whiteShieldHealth - effectiveDamage);
            if (whiteShieldHealth <= 0f)
            {
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 5.0f,
                    Color.white, new Color(0.68f, 0.92f, 1f), 42, 9.5f, 0.18f, 0.95f);
                InventoryUI.ShowToast(isAngryMode
                    ? "<color=#E6F7FF>✦ PERISAI PUTIH ANGRY KRAKEN (500) HANCUR!</color> HP 1000 Angry Kraken kini terbuka!"
                    : "<color=#E6F7FF>✦ PERISAI PUTIH KRAKEN HANCUR!</color> HP Lapis 2 kini terbuka!");
            }
            return;
        }

        currentLayerHealth = Mathf.Max(0f, currentLayerHealth - effectiveDamage);

        // Lapis 1 Ability: Saat HP turun <= 55%, aktifkan Regenerasi 10-20 detik!
        if (!isAngryMode && currentLayer == 1 && !layer1RegenTriggered && currentLayerHealth > 0f && currentLayerHealth <= layerMaxHealth * 0.55f)
        {
            layer1RegenTriggered = true;
            layer1RegenTimer = Random.Range(10.0f, 20.0f);
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 6.0f,
                new Color(0.24f, 1.00f, 0.64f), new Color(0.20f, 0.92f, 1.00f), 38, 8.5f, 0.18f, 0.9f);
            InventoryUI.ShowToast($"<color=#5CFFB0>✦ KRAKEN LAPIS 1: REGENERASI SAMUDRA ({Mathf.RoundToInt(layer1RegenTimer)} detik)!</color>");
        }

        // Transisi ke lapis berikutnya, atau masuk ANGRY KRAKEN setelah Lapis 5 habis!
        if (currentLayerHealth <= 0f)
        {
            if (isAngryMode)
            {
                Die();
            }
            else if (currentLayer < TotalHealthLayers)
            {
                AdvanceToNextHealthLayer();
            }
            else
            {
                StartAngryCharge();
            }
        }
    }

    private void StartAngryCharge()
    {
        isAngryCharging = true;
        angryChargeTimer = angryChargeDuration; // 5 detik
        angryChargeFxTimer = 0f;
        currentLayerHealth = 0f;
        isSurfaced = true;
        surfaceCycleTimer = 14.0f;

        // Stun pemain (tidak bisa bergerak selama 3 detik) saat Kraken nge-charge ke mode Angry!
        if (playerTr != null && !EldaraWorldStore.IsCreativeMode && frameDist <= bossBarShowRadius)
        {
            playerStunTimer = angryStunDuration; // 3 detik
            if (cachedPlayerCtrl == null) cachedPlayerCtrl = FindFirstObjectByType<PlayerController>();
            if (cachedPlayerCtrl != null)
            {
                cachedPlayerCtrl.inputLocked = true;
                didLockPlayerInputForStun = true;
            }
            EldaraGameplayFx.SpawnBurst(playerTr.position + Vector3.up * 1.0f,
                new Color(1.00f, 0.78f, 0.24f), new Color(0.88f, 0.22f, 1.00f), 26, 5.2f, 0.14f, 0.75f);
        }

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 7.0f,
            new Color(1.00f, 0.15f, 0.22f), new Color(1.00f, 0.80f, 0.20f), 58, 12.5f, 0.24f, 1.2f);
        if (bossAudio != null) bossAudio.PlayAngryCharge(frameDist);
        if (frameDist <= bossBarShowRadius)
            EldaraCinematicCutscenePlayer.PlayAngryKrakenCutscene(transform);
        InventoryUI.ShowToast("<color=#FF3B4E>⚡ SEMUA LAPIS HANCUR! KRAKEN NGE-CHARGE KE MODE ANGRY (5 dtk)! Kamu terkena STUN 3 detik!</color>");
    }

    private void FinishAngryChargeAndEnterAngryMode()
    {
        isAngryCharging = false;
        isAngryMode = true;
        isPhase2 = true;
        currentLayerHealth = angryMaxHealth; // 1000 HP!
        whiteShieldHealth = angryWhiteShieldMaxHealth; // 500 HP Putih (setengah dari 1000)!
        angrySummonTimer = angrySummonInterval; // 10 detik jeda panggil berikutnya
        chaseSpeed = 8.4f;
        swimSpeed = 5.4f;
        lastDamageTime = Time.time;

        PruneDeadMinions();
        SpawnMiniKrakenSwarm(angrySummonCount);

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 7.0f,
            new Color(1.00f, 0.10f, 0.18f), new Color(1.00f, 0.62f, 0.12f), 70, 14.0f, 0.26f, 1.3f);
        InventoryUI.ShowToast($"<color=#FF2A3C>☠ ANGRY KRAKEN BANGKIT (500 Perisai Putih + 1000 HP • -50% DMG)! Memanggil {angrySummonCount} Kraken Kecil tiap 10 detik!</color>");
    }

    /// <summary>
    /// Dipanggil oleh command /kill: menghapus semua 5 lapis dan langsung menyisakan Mode Angry Kraken
    /// (500 Perisai Putih + 1000 HP) TANPA memutar cutscene dan TANPA stun pemain.
    /// </summary>
    public void ForceSkipToAngryModeSilent()
    {
        if (isDead) return;
        isAngryCharging = false;
        isAngryMode = true;
        isPhase2 = true;
        currentLayer = TotalHealthLayers;
        layer1RegenTimer = 0f;
        whiteShieldHealth = angryWhiteShieldMaxHealth;
        currentLayerHealth = angryMaxHealth;
        angrySummonTimer = angrySummonInterval;
        chaseSpeed = 8.4f;
        swimSpeed = 5.4f;
        lastDamageTime = Time.time;
        ReleasePlayerStunIfLocked();
    }

    private void PruneDeadMinions()
    {
        for (int i = activeMinions.Count - 1; i >= 0; i--)
        {
            if (activeMinions[i] == null || activeMinions[i].IsMobDead)
                activeMinions.RemoveAt(i);
        }
    }

    private void AdvanceToNextHealthLayer()
    {
        currentLayer++;
        currentLayerHealth = layerMaxHealth;
        layer1RegenTimer = 0f;

        if (currentLayer >= 3 && !isPhase2)
        {
            isPhase2 = true;
            chaseSpeed = 7.9f;
        }

        // Efek visual pergantian lapis + naik sebentar agar dramatis
        isSurfaced = true;
        surfaceCycleTimer = 7.0f;
        if (bossAudio != null) bossAudio.PlayLayerBreak(frameDist);

        switch (currentLayer)
        {
            case 2:
                // Lapis 2: Perisai HP Putih muncul lebih dulu sebelum HP Lapis 2!
                whiteShieldHealth = whiteShieldMaxHealth;
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 5.0f,
                    Color.white, new Color(0.76f, 0.94f, 1f), 46, 10f, 0.20f, 1.0f);
                InventoryUI.ShowToast("<color=#FFFFFF>◈ KRAKEN LAPIS 2: PERISAI PUTIH AKTIF!</color> Hancurkan HP Putih terlebih dahulu!");
                break;

            case 3:
                // Lapis 3: Memanggil 5 Kraken Kecil untuk menyerang pemain!
                SpawnMiniKrakenSwarm(5);
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 5.0f,
                    new Color(1.00f, 0.56f, 0.22f), new Color(0.95f, 0.28f, 0.42f), 48, 10.5f, 0.20f, 1.0f);
                InventoryUI.ShowToast("<color=#FFAE42>☠ KRAKEN LAPIS 3: 5 KRAKEN KECIL DIPANGGIL!</color> Waspadai sergapan dari segala arah!");
                break;

            case 4:
                // Lapis 4: Mengurangi kerusakan yang diterima (-50%)!
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 5.0f,
                    new Color(0.66f, 0.42f, 1.00f), new Color(0.32f, 0.86f, 1.00f), 48, 10.5f, 0.20f, 1.0f);
                InventoryUI.ShowToast("<color=#C49BFF>🛡 KRAKEN LAPIS 4: CANGKANG ABYSSAL!</color> Kerusakan yang diterima berkurang 50%!");
                break;

            case 5:
                // Lapis 5: Lapis terakhir biasa (tanpa ability khusus)
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 5.0f,
                    new Color(1.00f, 0.24f, 0.30f), new Color(1.00f, 0.78f, 0.22f), 50, 11.0f, 0.22f, 1.0f);
                InventoryUI.ShowToast("<color=#FF5C6C>⚔ KRAKEN LAPIS 5 (TERAKHIR)!</color> Tidak ada perisai lagi — habisi sekarang!");
                break;
        }
    }

    private void SpawnMiniKrakenSwarm(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = (i / (float)count) * Mathf.PI * 2f;
            Vector3 spawnPos = transform.position + new Vector3(Mathf.Cos(ang) * 14f, 6f, Mathf.Sin(ang) * 14f);
            spawnPos.y = Mathf.Min(spawnPos.y, seaLevel - 2.0f);
            var mini = MiniKrakenMinionAI.Spawn(spawnPos, seaLevel);
            if (mini != null) activeMinions.Add(mini);
        }
    }

    private void Die()
    {
        isDead = true;
        deathTimer = 0f;
        blindnessTimer = 0f;
        ReleasePlayerStunIfLocked();
        var cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;

        // Bersihkan semua Kraken Kecil yang masih hidup
        for (int i = 0; i < activeMinions.Count; i++)
        {
            if (activeMinions[i] != null)
                activeMinions[i].TakeDamage(9999f);
        }
        activeMinions.Clear();

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 2.5f,
            new Color(0.22f, 0.98f, 1.00f), new Color(1.00f, 0.86f, 0.28f), 64, 10.5f, 0.22f, 1.3f);

        HotbarHUD.AddExperience(1200f);
        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("diamond",    Random.Range(4, 8), showToast: false);
            Inventory.Instance.Add("gold_ingot", Random.Range(6, 10), showToast: false);
            Inventory.Instance.Add("emerald",    Random.Range(3, 6), showToast: false);
            Inventory.Instance.Add("rare_herb",  Random.Range(5, 8), showToast: false);
        }
        InventoryUI.ShowToast("<color=#FFE066>★ KRAKEN PENGUASA SAMUDRA (5 LAPIS) DIKALAHKAN! (+1200 XP • Diamond, Emas &amp; Emerald) ★</color>");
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
        Color emGlow = tint * 2.4f;
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] == null) continue;
            bodyRenderers[i].GetPropertyBlock(flashMpb);
            flashMpb.SetColor(PropBaseColor, tint);
            flashMpb.SetColor(PropEmissionColor, emGlow);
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

        // 7. Percikan buih air halus di permukaan laut hanya saat Kraken sedang muncul ke permukaan
        sprayFxTimer -= dt;
        if (isSurfaced && sprayFxTimer <= 0f && frameDist < 85f)
        {
            sprayFxTimer = isPhase2 ? 0.35f : 0.65f;
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 foamPos = new Vector3(transform.position.x + Mathf.Cos(a) * 6.5f, seaLevel + 0.25f, transform.position.z + Mathf.Sin(a) * 6.5f);
            EldaraGameplayFx.SpawnBurst(foamPos, new Color(0.75f, 0.95f, 1f), new Color(0.24f, 0.72f, 0.92f), 4, 2.2f, 0.10f, 0.40f);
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

        // ── 0. Overlay Efek Blindness (Tinta Abyssal 30 Detik saat Pertama Bertemu Kraken) ──
        var blindGo = new GameObject("KrakenBlindnessOverlay", typeof(RectTransform), typeof(CanvasGroup));
        blindGo.transform.SetParent(bossCanvasGo.transform, false);
        blindnessGroup = blindGo.GetComponent<CanvasGroup>();
        blindnessGroup.alpha = 0f;
        blindnessGroup.interactable = false;
        blindnessGroup.blocksRaycasts = false;
        var brt = blindGo.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;

        var blindImg = blindGo.AddComponent<RawImage>();
        blindImg.texture = MakeBlindnessVignetteTex(256);
        blindImg.color = Color.white;
        blindImg.raycastTarget = false;

        var blindTxtGo = new GameObject("BlindnessTimerText", typeof(RectTransform));
        blindTxtGo.transform.SetParent(blindGo.transform, false);
        var btrt = blindTxtGo.GetComponent<RectTransform>();
        btrt.anchorMin = new Vector2(0.5f, 1f); btrt.anchorMax = new Vector2(0.5f, 1f);
        btrt.pivot = new Vector2(0.5f, 1f);
        btrt.anchoredPosition = new Vector2(0f, -206f);
        btrt.sizeDelta = new Vector2(520f, 32f);
        blindnessStatusText = blindTxtGo.AddComponent<TextMeshProUGUI>();
        blindnessStatusText.fontSize = 18f;
        blindnessStatusText.fontStyle = FontStyles.Bold;
        blindnessStatusText.alignment = TextAlignmentOptions.Center;
        blindnessStatusText.color = new Color(0.84f, 0.72f, 1.00f);

        // ── 0B. Overlay Efek Stun Pemain (3 Detik saat Kraken Nge-Charge ke Mode Angry) ──
        var stunGo = new GameObject("KrakenStunOverlay", typeof(RectTransform), typeof(CanvasGroup));
        stunGo.transform.SetParent(bossCanvasGo.transform, false);
        stunOverlayGroup = stunGo.GetComponent<CanvasGroup>();
        stunOverlayGroup.alpha = 0f;
        stunOverlayGroup.interactable = false;
        stunOverlayGroup.blocksRaycasts = false;
        var srt = stunGo.GetComponent<RectTransform>();
        srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
        srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;

        var stunTintImg = stunGo.AddComponent<Image>();
        stunTintImg.color = new Color(0.26f, 0.04f, 0.34f, 0.32f);
        stunTintImg.raycastTarget = false;

        var stunBannerGo = new GameObject("StunBanner", typeof(RectTransform));
        stunBannerGo.transform.SetParent(stunGo.transform, false);
        var sbrt = stunBannerGo.GetComponent<RectTransform>();
        sbrt.anchorMin = new Vector2(0.5f, 0.5f); sbrt.anchorMax = new Vector2(0.5f, 0.5f);
        sbrt.pivot = new Vector2(0.5f, 0.5f);
        sbrt.anchoredPosition = new Vector2(0f, 92f);
        sbrt.sizeDelta = new Vector2(620f, 52f);
        var sbg = stunBannerGo.AddComponent<Image>();
        sbg.color = new Color(0.14f, 0.03f, 0.18f, 0.88f);

        var stunTxtGo = new GameObject("StunTimerText", typeof(RectTransform));
        stunTxtGo.transform.SetParent(stunBannerGo.transform, false);
        var strt = stunTxtGo.GetComponent<RectTransform>();
        strt.anchorMin = Vector2.zero; strt.anchorMax = Vector2.one;
        strt.offsetMin = new Vector2(12f, 0f); strt.offsetMax = new Vector2(-12f, 0f);
        stunStatusText = stunTxtGo.AddComponent<TextMeshProUGUI>();
        stunStatusText.fontSize = 20f;
        stunStatusText.fontStyle = FontStyles.Bold;
        stunStatusText.alignment = TextAlignmentOptions.Center;
        stunStatusText.color = new Color(1.00f, 0.86f, 0.28f);

        // ── 1. Panel Boss HP Bar 5 Lapis ──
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
        rt.anchoredPosition = new Vector2(0f, -108f);
        rt.sizeDelta = new Vector2(580f, 88f);

        // Panel gelap semi-transparan
        var bg = rootGo.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.06f, 0.10f, 0.86f);

        // Judul Boss + Lapis di atas bar
        var titleGo = new GameObject("BossTitle", typeof(RectTransform));
        titleGo.transform.SetParent(rootGo.transform, false);
        var trt = titleGo.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 0.66f); trt.anchorMax = new Vector2(1f, 1f);
        trt.offsetMin = new Vector2(12f, 0f);   trt.offsetMax = new Vector2(-12f, -3f);
        bossTitleText = titleGo.AddComponent<TextMeshProUGUI>();
        bossTitleText.text = $"—  {bossTitle} • LAPIS 1/5  —";
        bossTitleText.fontSize = 19f;
        bossTitleText.fontStyle = FontStyles.Bold;
        bossTitleText.alignment = TextAlignmentOptions.Center;
        bossTitleText.color = new Color(1.00f, 0.84f, 0.42f);

        // Track bar HP
        var trackGo = new GameObject("HpTrack", typeof(RectTransform));
        trackGo.transform.SetParent(rootGo.transform, false);
        var trackRt = trackGo.GetComponent<RectTransform>();
        trackRt.anchorMin = new Vector2(0f, 0.30f); trackRt.anchorMax = new Vector2(1f, 0.65f);
        trackRt.offsetMin = new Vector2(14f, 2f);   trackRt.offsetMax = new Vector2(-14f, -2f);
        var trackImg = trackGo.AddComponent<Image>();
        trackImg.color = new Color(0.14f, 0.10f, 0.16f, 0.96f);

        // Fill bar HP
        var fillGo = new GameObject("HpFill", typeof(RectTransform));
        fillGo.transform.SetParent(trackGo.transform, false);
        bossBarFillRt = fillGo.GetComponent<RectTransform>();
        bossBarFillRt.anchorMin = Vector2.zero;
        bossBarFillRt.anchorMax = Vector2.one;
        bossBarFillRt.offsetMin = new Vector2(2f, 2f);
        bossBarFillRt.offsetMax = new Vector2(-2f, -2f);
        bossBarFillImg = fillGo.AddComponent<Image>();
        bossBarFillImg.color = new Color(0.18f, 0.86f, 0.56f, 1f);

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

        // 5 Kotak Indikator Lapis HP (kiri bawah) + Teks Status Ability (kanan bawah)
        layerPipImgs = new Image[TotalHealthLayers];
        for (int i = 0; i < TotalHealthLayers; i++)
        {
            var pipGo = new GameObject($"LayerPip_{i + 1}", typeof(RectTransform));
            pipGo.transform.SetParent(rootGo.transform, false);
            var prt = pipGo.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0f, 0f); prt.anchorMax = new Vector2(0f, 0f);
            prt.pivot = new Vector2(0f, 0f);
            prt.anchoredPosition = new Vector2(14f + i * 26f, 8f);
            prt.sizeDelta = new Vector2(20f, 10f);
            layerPipImgs[i] = pipGo.AddComponent<Image>();
            layerPipImgs[i].color = Color.white;
        }

        var abGo = new GameObject("BossAbilityText", typeof(RectTransform));
        abGo.transform.SetParent(rootGo.transform, false);
        var art = abGo.GetComponent<RectTransform>();
        art.anchorMin = new Vector2(0f, 0f); art.anchorMax = new Vector2(1f, 0.28f);
        art.offsetMin = new Vector2(150f, 2f); art.offsetMax = new Vector2(-14f, -2f);
        bossAbilityText = abGo.AddComponent<TextMeshProUGUI>();
        bossAbilityText.fontSize = 13f;
        bossAbilityText.fontStyle = FontStyles.Bold;
        bossAbilityText.alignment = TextAlignmentOptions.MidlineRight;
        bossAbilityText.color = new Color(0.75f, 0.94f, 1.00f);
    }

    private static Texture2D MakeBlindnessVignetteTex(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            // Tengah sangat gelap redup (seperti efek Blindness Minecraft), pinggiran hitam pekat 100%
            float a = Mathf.Clamp01(0.84f + Mathf.SmoothStep(0.18f, 0.92f, r) * 0.16f);
            px[y * size + x] = new Color(0.02f, 0.01f, 0.05f, a);
        }
        tex.SetPixels(px);
        tex.Apply(false, false);
        return tex;
    }

    private void UpdateTopBossBarUI(float dt, bool forceHide)
    {
        // Update overlay Blindness 30 detik
        if (blindnessGroup != null)
        {
            float targetBlindAlpha = blindnessTimer > 0f
                ? Mathf.Clamp01(blindnessTimer < 2.5f ? blindnessTimer / 2.5f : 1f)
                : 0f;
            blindnessGroup.alpha = Mathf.MoveTowards(blindnessGroup.alpha, targetBlindAlpha, dt * 2.5f);
            if (blindnessStatusText != null)
            {
                blindnessStatusText.text = blindnessTimer > 0f
                    ? $"☠ EFEK BLINDNESS TINTA KRAKEN ({Mathf.CeilToInt(blindnessTimer)} dtk)"
                    : string.Empty;
            }
        }

        // Update overlay Stun 3 detik
        if (stunOverlayGroup != null)
        {
            float targetStunAlpha = playerStunTimer > 0f ? 1f : 0f;
            stunOverlayGroup.alpha = Mathf.MoveTowards(stunOverlayGroup.alpha, targetStunAlpha, dt * 8.0f);
            if (stunStatusText != null && playerStunTimer > 0f)
            {
                stunStatusText.text = $"⚡ TERKENA STUN KRAKEN! Tidak bisa bergerak ({playerStunTimer:F1} dtk)";
            }
        }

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
            bool showingWhiteShield = (!isAngryCharging && (currentLayer == 2 || isAngryMode) && whiteShieldHealth > 0f);
            float whiteMaxForBar = isAngryMode ? angryWhiteShieldMaxHealth : whiteShieldMaxHealth;
            float maxHpForBar = (isAngryMode || isAngryCharging) ? angryMaxHealth : layerMaxHealth;
            float pct = showingWhiteShield
                ? Mathf.Clamp01(whiteShieldHealth / Mathf.Max(1f, whiteMaxForBar))
                : Mathf.Clamp01(currentLayerHealth / Mathf.Max(1f, maxHpForBar));

            if (bossBarFillRt != null)
                bossBarFillRt.anchorMax = new Vector2(pct, 1f);

            Color barCol;
            string abStatus;
            string titleLine;

            if (isAngryCharging)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 14f);
                barCol = Color.Lerp(new Color(0.96f, 0.14f, 0.22f, 1f), new Color(1.00f, 0.78f, 0.18f, 1f), pulse);
                titleLine = "—  ⚡ KRAKEN MENGISI AMARAH... ⚡  —";
                abStatus = $"⚡ NGE-CHARGE KE ANGRY KRAKEN ({Mathf.CeilToInt(angryChargeTimer)}s)";
            }
            else if (isAngryMode)
            {
                barCol = showingWhiteShield ? new Color(0.96f, 0.98f, 1.00f, 1f) : new Color(0.98f, 0.08f, 0.16f, 1f);
                titleLine = "—  ☠ ANGRY KRAKEN PENGUASA SAMUDRA ☠  —";
                abStatus = showingWhiteShield
                    ? $"◈ PERISAI PUTIH (-50% DMG) • {angrySummonCount} Mini Kraken ({Mathf.CeilToInt(angrySummonTimer)}s)"
                    : (isOutOfCombatRegening
                        ? $"✦ Memulihkan HP & Lapis... • {angrySummonCount} Mini Kraken ({Mathf.CeilToInt(angrySummonTimer)}s)"
                        : $"🛡 ANGRY (-50% DMG) • {angrySummonCount} Mini Kraken ({Mathf.CeilToInt(angrySummonTimer)}s)");
            }
            else
            {
                titleLine = $"—  {bossTitle} • LAPIS {currentLayer}/{TotalHealthLayers}  —";
                switch (currentLayer)
                {
                    case 1:
                        barCol = layer1RegenTimer > 0f
                            ? new Color(0.28f, 1.00f, 0.66f, 1f)
                            : new Color(0.16f, 0.80f, 0.54f, 1f);
                        abStatus = layer1RegenTimer > 0f
                            ? $"✦ REGENERASI AKTIF ({Mathf.CeilToInt(layer1RegenTimer)}s)"
                            : (isOutOfCombatRegening ? "✦ Memulihkan HP..." : "Lapis 1: Regenerasi Samudra");
                        break;
                    case 2:
                        if (showingWhiteShield)
                        {
                            barCol = new Color(0.96f, 0.98f, 1.00f, 1f);
                            abStatus = "◈ HANCURKAN PERISAI PUTIH DULU!";
                        }
                        else
                        {
                            barCol = new Color(0.22f, 0.72f, 1.00f, 1f);
                            abStatus = isOutOfCombatRegening ? "✦ Memulihkan HP..." : "Lapis 2: Perisai Putih Hancur";
                        }
                        break;
                    case 3:
                        barCol = new Color(1.00f, 0.56f, 0.18f, 1f);
                        abStatus = isOutOfCombatRegening ? "✦ Memulihkan HP..." : "☠ Lapis 3: Kawanan 5 Kraken Kecil";
                        break;
                    case 4:
                        barCol = new Color(0.64f, 0.36f, 1.00f, 1f);
                        abStatus = isOutOfCombatRegening ? "✦ Memulihkan HP..." : "🛡 Lapis 4: Pengurangan Damage -50%";
                        break;
                    default:
                        barCol = new Color(0.92f, 0.16f, 0.24f, 1f);
                        abStatus = isOutOfCombatRegening ? "✦ Memulihkan HP..." : "⚔ Lapis 5 (Terakhir)";
                        break;
                }
            }

            if (bossBarFillImg != null) bossBarFillImg.color = barCol;

            if (bossTitleText != null)
            {
                bossTitleText.text = titleLine;
                bossTitleText.color = (isAngryMode || isAngryCharging)
                    ? new Color(1.00f, 0.36f, 0.36f)
                    : new Color(1.00f, 0.84f, 0.42f);
            }

            if (bossHpText != null)
            {
                bossHpText.color = showingWhiteShield ? new Color(0.08f, 0.10f, 0.16f) : Color.white;
                bossHpText.text = showingWhiteShield
                    ? $"PERISAI PUTIH: {Mathf.CeilToInt(whiteShieldHealth)} / {Mathf.CeilToInt(whiteMaxForBar)}"
                    : $"{Mathf.CeilToInt(currentLayerHealth)} / {Mathf.CeilToInt(maxHpForBar)}";
            }

            if (bossAbilityText != null)
            {
                bossAbilityText.text = abStatus;
                bossAbilityText.color = showingWhiteShield ? Color.white : barCol;
            }

            if (layerPipImgs != null)
            {
                int remainingLayers = (isAngryMode || isAngryCharging) ? 0 : (TotalHealthLayers - currentLayer + 1);
                for (int i = 0; i < layerPipImgs.Length; i++)
                {
                    if (layerPipImgs[i] == null) continue;
                    layerPipImgs[i].color = (isAngryMode || isAngryCharging)
                        ? new Color(0.98f, 0.12f, 0.20f, 0.90f)
                        : ((i < remainingLayers) ? barCol : new Color(0.22f, 0.22f, 0.26f, 0.55f));
                }
            }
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
        visualRoot.localScale = Vector3.one * KrakenVisualScale;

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

        // Hitbox kolosal mengikuti skala 3.7x (tubuh, mantel, & pangkal tentakel) agar mudah diserang pedang/panah!
        var mainCol = gameObject.AddComponent<SphereCollider>();
        mainCol.center = new Vector3(0f, 3.8f, 0f);
        mainCol.radius = 9.6f;

        var crownCol = mantlePivot.gameObject.AddComponent<SphereCollider>();
        crownCol.center = new Vector3(0f, 2.4f, -0.4f);
        crownCol.radius = 2.9f;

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

        matSkin       = MakeMat(sh, "M_KrakenSkin_HD",    Color.white, 0.48f, 0.08f, Color.black, MakeKrakenSkinTex(256));
        matUnderbelly = MakeMat(sh, "M_KrakenBelly_HD",   new Color(0.56f, 0.22f, 0.34f), 0.42f, 0.05f, Color.black);
        matSucker     = MakeMat(sh, "M_KrakenSucker_HD",  new Color(0.86f, 0.62f, 0.66f), 0.35f, 0f, Color.black);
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

/// <summary>
/// Kraken Kecil (Minion Lapis 3) yang dipanggil Boss Kraken Samudra sebanyak 5 ekor untuk menyerang pemain.
/// </summary>
public class MiniKrakenMinionAI : HostileMobBase, IDamageable
{
    public float maxHealth = 85f;
    public float swimSpeed = 6.2f;
    public float attackRange = 3.2f;
    public float attackDamage = 10f;

    public override bool IsMobDead => isDead;

    private float currentHealth;
    private bool isDead;
    private float deathTimer;
    private float nextAttackTime;
    private float hitFlashTimer;
    private float seaLevel;
    private float swimPhase;
    private Transform playerTr;
    private Health playerHealth;
    private Transform[] tentacles;
    private Renderer[] rends;
    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();
    private MaterialPropertyBlock flashMpb;
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static Material matMiniSkin, matMiniBelly, matMiniEye, matMiniPupil, matMiniGlow, matMiniSucker;

    public static MiniKrakenMinionAI Spawn(Vector3 pos, float seaY)
    {
        var go = new GameObject("MiniKraken_Minion_HD");
        go.transform.position = pos;
        var ai = go.AddComponent<MiniKrakenMinionAI>();
        ai.seaLevel = seaY;
        ai.currentHealth = ai.maxHealth;
        ai.swimPhase = Random.Range(0f, 6.28f);
        ai.BuildModel();
        return ai;
    }

    private void BuildModel()
    {
        if (matMiniSkin == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            matMiniSkin = new Material(sh) { name = "M_MiniKrakenSkin_HD", enableInstancing = true };
            if (matMiniSkin.HasProperty("_BaseColor")) matMiniSkin.SetColor("_BaseColor", new Color(0.32f, 0.11f, 0.28f));
            if (matMiniSkin.HasProperty("_Smoothness")) matMiniSkin.SetFloat("_Smoothness", 0.58f);

            matMiniBelly = new Material(sh) { name = "M_MiniKrakenBelly_HD", enableInstancing = true };
            if (matMiniBelly.HasProperty("_BaseColor")) matMiniBelly.SetColor("_BaseColor", new Color(0.58f, 0.22f, 0.36f));
            if (matMiniBelly.HasProperty("_Smoothness")) matMiniBelly.SetFloat("_Smoothness", 0.45f);

            matMiniSucker = new Material(sh) { name = "M_MiniKrakenSucker_HD", enableInstancing = true };
            if (matMiniSucker.HasProperty("_BaseColor")) matMiniSucker.SetColor("_BaseColor", new Color(0.88f, 0.66f, 0.70f));

            matMiniPupil = new Material(sh) { name = "M_MiniKrakenPupil_HD", enableInstancing = true };
            if (matMiniPupil.HasProperty("_BaseColor")) matMiniPupil.SetColor("_BaseColor", new Color(0.05f, 0.02f, 0.06f));

            matMiniGlow = new Material(sh) { name = "M_MiniKrakenGlow_HD", enableInstancing = true };
            if (matMiniGlow.HasProperty("_BaseColor")) matMiniGlow.SetColor("_BaseColor", new Color(0.22f, 0.96f, 0.94f));
            matMiniGlow.EnableKeyword("_EMISSION");
            if (matMiniGlow.HasProperty("_EmissionColor")) matMiniGlow.SetColor("_EmissionColor", new Color(0.20f, 0.94f, 0.96f) * 2.6f);

            matMiniEye = new Material(sh) { name = "M_MiniKrakenEye_HD", enableInstancing = true };
            if (matMiniEye.HasProperty("_BaseColor")) matMiniEye.SetColor("_BaseColor", new Color(1f, 0.78f, 0.16f));
            matMiniEye.EnableKeyword("_EMISSION");
            if (matMiniEye.HasProperty("_EmissionColor")) matMiniEye.SetColor("_EmissionColor", new Color(1f, 0.65f, 0.1f) * 3.0f);
        }

        // 1. Kepala & leher bawah organik + paruh tajam
        MakePart(PrimitiveType.Sphere, transform, new Vector3(0f, 0.10f, 0f),     Vector3.zero,          new Vector3(1.18f, 0.92f, 1.24f), matMiniSkin);
        MakePart(PrimitiveType.Sphere, transform, new Vector3(0f, -0.22f, 0f),    Vector3.zero,          new Vector3(0.92f, 0.46f, 0.92f), matMiniBelly);
        MakePart(PrimitiveType.Sphere, transform, new Vector3(0f, -0.44f, 0.12f), new Vector3(18f, 0f, 0f), new Vector3(0.30f, 0.36f, 0.30f), matMiniPupil);

        // 2. Mantel kerucut organik bertingkat + sirip samping mini + 4 bintik bioluminescent cyan
        MakePart(PrimitiveType.Capsule, transform, new Vector3(0f, 1.05f, -0.22f), new Vector3(-20f, 0f, 0f), new Vector3(1.02f, 0.92f, 1.08f), matMiniSkin);
        MakePart(PrimitiveType.Sphere,  transform, new Vector3(0f, 1.72f, -0.44f), Vector3.zero,              new Vector3(0.76f, 0.72f, 0.80f), matMiniSkin);
        MakePart(PrimitiveType.Sphere,  transform, new Vector3(-0.62f, 1.38f, -0.34f), new Vector3(0f, 0f, 16f),  new Vector3(0.68f, 0.14f, 0.78f), matMiniBelly);
        MakePart(PrimitiveType.Sphere,  transform, new Vector3( 0.62f, 1.38f, -0.34f), new Vector3(0f, 0f, -16f), new Vector3(0.68f, 0.14f, 0.78f), matMiniBelly);

        for (int g = 0; g < 4; g++)
        {
            float side = (g % 2 == 0) ? -0.36f : 0.36f;
            MakePart(PrimitiveType.Sphere, transform, new Vector3(side, 0.85f + g * 0.22f, 0.24f - g * 0.10f),
                Vector3.zero, new Vector3(0.14f, 0.16f, 0.10f), matMiniGlow);
        }

        // 3. Sepasang mata amber menyala + pupil vertikal + alis garang
        for (int s = -1; s <= 1; s += 2)
        {
            MakePart(PrimitiveType.Sphere,  transform, new Vector3(s * 0.42f, 0.22f, 0.48f), Vector3.zero, new Vector3(0.26f, 0.22f, 0.20f), matMiniEye);
            MakePart(PrimitiveType.Cube,    transform, new Vector3(s * 0.42f, 0.22f, 0.58f), Vector3.zero, new Vector3(0.06f, 0.18f, 0.06f), matMiniPupil);
            MakePart(PrimitiveType.Capsule, transform, new Vector3(s * 0.40f, 0.38f, 0.46f), new Vector3(0f, s * 18f, s * -22f), new Vector3(0.12f, 0.22f, 0.12f), matMiniSkin);
        }

        // 4. 8 Tentakel berbuku 2-segmen melengkung dengan cangkir hisap
        tentacles = new Transform[8];
        for (int i = 0; i < 8; i++)
        {
            float ang = (i / 8f) * Mathf.PI * 2f;
            var piv = new GameObject($"MiniTent_{i}").transform;
            piv.SetParent(transform, false);
            piv.localPosition = new Vector3(Mathf.Sin(ang) * 0.48f, -0.18f, Mathf.Cos(ang) * 0.48f);
            piv.localRotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f);

            MakePart(PrimitiveType.Capsule, piv, new Vector3(0f, -0.12f, 0.42f), new Vector3(74f, 0f, 0f), new Vector3(0.24f, 0.46f, 0.24f), matMiniSkin);
            MakePart(PrimitiveType.Sphere,  piv, new Vector3(0f, -0.22f, 0.36f), Vector3.zero,             Vector3.one * 0.11f, matMiniSucker);
            MakePart(PrimitiveType.Capsule, piv, new Vector3(0f, -0.34f, 0.94f), new Vector3(106f, 0f, 0f), new Vector3(0.14f, 0.42f, 0.14f), matMiniSkin);
            MakePart(PrimitiveType.Sphere,  piv, new Vector3(0f, -0.44f, 0.88f), Vector3.zero,              Vector3.one * 0.08f, matMiniSucker);

            tentacles[i] = piv;
        }

        var col = gameObject.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, 0.45f, 0f);
        col.radius = 1.40f;
        rends = GetComponentsInChildren<Renderer>(true);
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
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (isDead)
        {
            deathTimer += dt;
            transform.position += Vector3.down * (2.2f * dt);
            transform.Rotate(45f * dt, 60f * dt, 30f * dt);
            if (deathTimer >= 1.4f) Destroy(gameObject);
            return;
        }

        if (hitFlashTimer > 0f)
        {
            hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);
            if (hitFlashTimer <= 0f && rends != null)
            {
                for (int i = 0; i < rends.Length; i++)
                    if (rends[i] != null) rends[i].SetPropertyBlock(null);
            }
        }

        swimPhase += dt * 4.2f;
        if (tentacles != null)
        {
            for (int i = 0; i < tentacles.Length; i++)
            {
                if (tentacles[i] == null) continue;
                float ang = (i / (float)tentacles.Length) * 360f;
                tentacles[i].localRotation = Quaternion.Euler(Mathf.Sin(swimPhase + i * 1.1f) * 26f, ang, 0f);
            }
        }

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTr = pc.transform;
                playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>() ?? pc.GetComponentInParent<Health>();
            }
        }

        if (playerTr == null || ShouldIgnorePlayer || EldaraWorldStore.IsCreativeMode) return;

        Vector3 targetPos = playerTr.position + Vector3.up * 0.6f;
        targetPos.y = Mathf.Min(targetPos.y, seaLevel - 0.5f);
        targetPos.x = Mathf.Min(targetPos.x, -260f);

        Vector3 toP = targetPos - transform.position;
        float dist = toP.magnitude;
        if (dist > 0.2f)
        {
            Vector3 dir = toP / dist;
            if (dist > attackRange * 0.8f)
            {
                Vector3 actualDir = EldaraSmartMobSteering.StepAquatic3D(
                    transform, smartSteer, dir, swimSpeed, dt,
                    bodyRadius: 1.35f, minY: seaLevel - 46f, maxY: seaLevel - 0.8f, maxX: -260f, ignoreTarget: playerTr);
                if (actualDir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(actualDir, Vector3.up), Mathf.Clamp01(dt * 5.5f));
            }
            else
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 5.5f));
            }
        }

        if (dist <= attackRange && Time.time >= nextAttackTime && !EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            nextAttackTime = Time.time + 1.65f;
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 0.8f, attackDamage, isPoison: false);
            EldaraGameplayFx.SpawnBurst(playerTr.position + Vector3.up * 0.8f,
                new Color(0.95f, 0.35f, 0.42f), new Color(0.22f, 0.88f, 1f), 10, 3.2f, 0.08f, 0.4f);
        }
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;
        currentHealth = Mathf.Max(0f, currentHealth - amount);
        hitFlashTimer = 0.14f;
        if (flashMpb == null) flashMpb = new MaterialPropertyBlock();
        if (rends != null)
        {
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].GetPropertyBlock(flashMpb);
                flashMpb.SetColor(PropBaseColor, new Color(1f, 0.35f, 0.32f, 1f));
                rends[i].SetPropertyBlock(flashMpb);
            }
        }
        if (currentHealth <= 0f)
        {
            isDead = true;
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            EldaraGameplayFx.SpawnBurst(transform.position, new Color(0.24f, 0.92f, 1f), new Color(0.85f, 0.3f, 0.45f), 16, 4.2f, 0.10f, 0.5f);
            HotbarHUD.AddExperience(35f);
        }
    }
}
