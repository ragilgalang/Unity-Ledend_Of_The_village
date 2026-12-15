using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Pengarah Cerita & Adegan Penyerangan Goblin Desa Eldara:
/// - HARI KE-5 / KE-6: Penjaga perbatasan desa (`Praka Raka`) kembali tertatih-tatih dalam keadaan terluka
///   (dibuntuti pengintai Goblin di tepi hutan), lalu melapor kepada Ki Wira & Kepala Desa bahwa ia disergap
///   Goblin dan kemungkinan besar akan ada penyerangan besar ke desa pada Hari ke-8.
/// - HARI KE-8 (Menjelang Malam): Terompet perang berbunyi dan pasukan Goblin menyerbu Alun-Alun Desa Eldara
///   dalam 3 gelombang (Prajurit, Pengintai, Dukun Racun, hingga Panglima Penyerbu Goblin) lengkap dengan
///   Raid Bar di HUD dan hadiah Pahlawan Desa saat berhasil memukul mundur seluruh pasukan!
/// </summary>
public class EldaraGoblinRaidDirector : MonoBehaviour
{
    public static EldaraGoblinRaidDirector Instance { get; private set; }

    public static readonly Vector3 VillagePlazaPos = new Vector3(0f, 0f, -6f);

    public bool Day5GuardReported { get; private set; }
    public bool Day8InvasionResolved { get; private set; }
    public bool IsRaidActive => phase == RaidPhase.InvasionBriefing || phase == RaidPhase.WaveActive || phase == RaidPhase.WaveIntermission;
    public IReadOnlyList<GoblinWildAI> ActiveRaiders => activeRaiders;

    private enum RaidPhase
    {
        Idle = 0,
        GuardApproaching = 1,
        GuardReportedAwaitingDay8 = 2,
        InvasionBriefing = 3,
        WaveActive = 4,
        WaveIntermission = 5,
        Victory = 6
    }

    private RaidPhase phase = RaidPhase.Idle;
    private int currentWave = 0;
    private const int TotalWaves = 3;
    private int currentWaveInitialCount = 1;
    private float intermissionTimer = 0f;
    private float victoryBannerTimer = 0f;
    private float awayReminderCooldown = -60f;
    private bool pendingAutoReportDialogue;

    private InjuredGuardActor woundedGuard;
    private readonly List<GoblinWildAI> activeRaiders = new List<GoblinWildAI>();
    private readonly List<GoblinRavagerAI> activeRavagers = new List<GoblinRavagerAI>();
    private readonly List<GoblinWildAI> scoutPursuers = new List<GoblinWildAI>();

    public void RegisterExtraRaider(GoblinWildAI g)
    {
        if (g != null && !activeRaiders.Contains(g))
            activeRaiders.Add(g);
    }

    // Audio
    private AudioSource fxAudioSource;
    private AudioClip warHornClip;
    private AudioClip alarmDrumClip;
    private AudioClip victoryFanfareClip;

    // UI Raid Bar / Peringatan Cerita (tengah atas di bawah bar tombol T/M/ESC)
    private GameObject canvasGo;
    private CanvasGroup bannerGroup;
    private RectTransform bannerRt;
    private Image bannerBgImg;
    private TextMeshProUGUI bannerTitleText;
    private TextMeshProUGUI bannerSubText;
    private GameObject barTrackGo;
    private RectTransform barFillRt;
    private Image barFillImg;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        EnsureExists();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.IsValid() || scene.name == "MainMenu")
        {
            if (Instance != null) Instance.ClearSceneActors(resetFlags: false);
            return;
        }
        var dir = EnsureExists();
        if (dir != null) dir.ClearSceneActors(resetFlags: false);
        VillageGuardianManager.EnsureGuardiansReady(restoreDead: false);
    }

    public static EldaraGoblinRaidDirector EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraGoblinRaidDirector>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[EldaraGoblinRaidDirector]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraGoblinRaidDirector>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildRaidUI();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void ApplyLoadedStoryState(bool guardReported, bool invasionResolved)
    {
        Day5GuardReported = guardReported;
        Day8InvasionResolved = invasionResolved;

        if (Day8InvasionResolved)
            phase = RaidPhase.Idle;
        else if (Day5GuardReported)
            phase = RaidPhase.GuardReportedAwaitingDay8;
        else
            phase = RaidPhase.Idle;
    }

    public void ResetStoryEvents()
    {
        ClearSceneActors(resetFlags: true);
        VillageGuardianManager.EnsureGuardiansReady(restoreDead: true);
        InventoryUI.ShowToast("<color=#9AE6FF>Progres cerita serangan Goblin di-reset.</color> Gunakan /story day5 atau /story day8 untuk memutar adegan.");
    }

    public void TriggerDay5GuardSceneImmediate()
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return;

        ClearSceneActors(resetFlags: false);
        Day5GuardReported = false;
        Day8InvasionResolved = false;

        if (DayNightCycle.Instance != null)
            DayNightCycle.Instance.SetTime(8.5f, 5);

        MovePlayerNearPlazaIfFar();
        BeginDay5GuardSequence();
    }

    public void TriggerDay8InvasionImmediate()
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return;

        ClearSceneActors(resetFlags: false);
        Day5GuardReported = true;
        Day8InvasionResolved = false;

        if (DayNightCycle.Instance != null)
            DayNightCycle.Instance.SetTime(17.75f, 8);

        MovePlayerNearPlazaIfFar();
        EnsureGuardReadyForBattle();
        VillageGuardianManager.EnsureGuardiansReady(restoreDead: true);
        BeginDay8InvasionSequence();
    }

    private void MovePlayerNearPlazaIfFar()
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc == null) return;
        float d = Vector3.Distance(pc.transform.position, VillagePlazaPos);
        if (d > 55f)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 dest = new Vector3(0f, SampleSafeGroundY(0f, -8f) + 0.15f, -8f);
            pc.transform.position = dest;
            pc.transform.rotation = Quaternion.Euler(0f, 65f, 0f);
            if (cc != null) cc.enabled = true;
            if (CameraRig.Instance != null) CameraRig.Instance.SetYaw(65f, true);
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (SceneManager.GetActiveScene().name != "SampleScene")
        {
            HideBannerImmediate();
            return;
        }

        float dt = Time.deltaTime;
        if (victoryBannerTimer > 0f)
        {
            victoryBannerTimer = Mathf.Max(0f, victoryBannerTimer - dt);
            if (victoryBannerTimer <= 0f && phase == RaidPhase.Victory)
                phase = RaidPhase.Idle;
        }

        // Kelola pengintai Goblin yang sempat membuntuti Praka Raka di Hari ke-5/6
        UpdateScoutPursuers(dt);

        // Cek progres hari secara alami dari DayNightCycle
        EvaluateTimelineTriggers();

        // Kelola gelombang serbuan Hari ke-8
        if (phase == RaidPhase.WaveActive)
        {
            PruneDeadRaiders();
            if (activeRaiders.Count == 0 && activeRavagers.Count == 0)
            {
                if (currentWave < TotalWaves)
                {
                    phase = RaidPhase.WaveIntermission;
                    intermissionTimer = 5.5f;
                    InventoryUI.ShowToast($"<color=#FFD166>Gelombang {currentWave}/{TotalWaves} berhasil dipukul mundur!</color> Bersiap menghadapi gelombang berikutnya...");
                }
                else
                {
                    CompleteDay8Victory();
                }
            }
        }
        else if (phase == RaidPhase.WaveIntermission)
        {
            intermissionTimer -= dt;
            if (intermissionTimer <= 0f)
            {
                StartWave(currentWave + 1);
            }
        }

        UpdateRaidBannerUI();
    }

    private void EvaluateTimelineTriggers()
    {
        var dnc = DayNightCycle.Instance;
        if (dnc == null) return;

        int day = dnc.DayCount;
        float hour = dnc.Hour;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc == null) return;
        float distVillage = Vector3.Distance(pc.transform.position, VillagePlazaPos);

        // ── ADEGAN 1: HARI KE-5 ATAU HARI KE-6 (Penjaga Desa Pulang Terluka & Melapor) ──
        if (!Day5GuardReported && (day == 5 || day == 6) && hour >= 7.5f &&
            phase == RaidPhase.Idle && distVillage <= 105f)
        {
            BeginDay5GuardSequence();
            return;
        }

        // ── ADEGAN 2: HARI KE-8 MENJELANG MALAM (Penyerangan Besar Pasukan Goblin ke Desa!) ──
        if (!Day8InvasionResolved && day >= 8 && hour >= 17.2f &&
            (phase == RaidPhase.Idle || phase == RaidPhase.GuardReportedAwaitingDay8))
        {
            if (distVillage <= 135f)
            {
                BeginDay8InvasionSequence();
            }
            else if (Time.unscaledTime - awayReminderCooldown > 25f)
            {
                awayReminderCooldown = Time.unscaledTime;
                InventoryUI.ShowToast("<color=#FF5E5E>⚠ BAHAYA DI DESA ELDARA (HARI KE-8)!</color> Pasukan Goblin mulai mengepung desa! Ketik /tp desa atau segera kembali!");
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  ADEGAN 1: PENJAGA DESA TERLUKA & MELAPOR (HARI KE-5 / KE-6)
    // ═══════════════════════════════════════════════════════════════════════════
    private void BeginDay5GuardSequence()
    {
        phase = RaidPhase.GuardApproaching;
        pendingAutoReportDialogue = true;

        PlayFxClip(GetOrCreateAlarmDrumClip(), 0.72f);

        // Munculkan Praka Raka DI DEPAN arah pandang pemain (sekitar 15m) agar langsung terlihat jelas berjalan tertatih-tatih!
        var pc = FindFirstObjectByType<PlayerController>();
        Vector3 viewFwd = Vector3.right;
        if (Camera.main != null)
        {
            Vector3 f = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
            if (f.sqrMagnitude > 0.01f) viewFwd = f.normalized;
        }
        else if (pc != null)
        {
            viewFwd = pc.transform.forward;
        }

        Vector3 spawnOrigin = pc != null ? pc.transform.position : VillagePlazaPos;
        Vector3 spawnPos = FindClearSpotAround(spawnOrigin, viewFwd, 10.5f, null, pc != null ? pc.transform : null);
        woundedGuard = SpawnInjuredGuard(spawnPos, spawnOrigin);
        if (woundedGuard != null)
        {
            woundedGuard.BeginWoundedReturn(VillagePlazaPos);
            // Arahkan pandangan kamera tepat ke Praka Raka yang datang dari depan
            if (CameraRig.Instance != null && pc != null)
            {
                Vector3 toGuard = woundedGuard.transform.position - pc.transform.position;
                toGuard.y = 0f;
                if (toGuard.sqrMagnitude > 0.04f)
                {
                    float gYaw = Quaternion.LookRotation(toGuard.normalized, Vector3.up).eulerAngles.y;
                    CameraRig.Instance.SetYaw(gYaw, true);
                }
            }
        }

        // Munculkan 2 pengintai Goblin di belakangnya (jika bukan mode Damai) untuk memberi kesan baru lolos dari penyergapan!
        if (!EldaraWorldStore.ShouldIgnorePlayerHostility)
        {
            Vector3 dirOut = (spawnPos - spawnOrigin);
            dirOut.y = 0f;
            dirOut = dirOut.sqrMagnitude > 0.01f ? dirOut.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, dirOut).normalized;

            for (int i = 0; i < 2; i++)
            {
                Vector3 sp = FindSafeApproachPoint(spawnPos + dirOut * (7f + i * 2.5f) + side * (i == 0 ? -2.8f : 2.8f));
                var scout = GoblinWildAI.SpawnSingle(GoblinRole.Scout, i, sp, Quaternion.LookRotation(-dirOut).eulerAngles.y, null, $"Pengintai_Pengejar_{i + 1}");
                if (scout != null)
                {
                    scout.detectRadius = 4f; // fokus mengejar sebentar lalu kabur kembali ke hutan
                    scout.maxChaseDistanceFromPlayer = 18f;
                    scoutPursuers.Add(scout);
                }
            }
        }

        InventoryUI.ShowToast("<color=#FF9F43>⚠ Penjaga Perbatasan (Praka Raka) kembali dalam keadaan terluka di depanmu!</color>");
    }

    private void UpdateScoutPursuers(float dt)
    {
        for (int i = scoutPursuers.Count - 1; i >= 0; i--)
        {
            var s = scoutPursuers[i];
            if (s == null) { scoutPursuers.RemoveAt(i); continue; }

            if (EldaraWorldStore.IsPeacefulMode || phase != RaidPhase.GuardApproaching)
            {
                EldaraGameplayFx.SpawnBurst(s.transform.position + Vector3.up * 0.9f,
                    new Color(0.28f, 0.72f, 0.32f), new Color(0.16f, 0.28f, 0.16f), 8, 2.2f, 0.08f, 0.3f);
                Destroy(s.gameObject);
                scoutPursuers.RemoveAt(i);
                continue;
            }

            // Mengendap & mundur ke arah hutan timur setelah mendekati gerbang desa
            float distPlaza = Vector3.Distance(s.transform.position, VillagePlazaPos);
            if (distPlaza < 22f)
            {
                EldaraGameplayFx.SpawnBurst(s.transform.position + Vector3.up * 0.9f,
                    new Color(0.32f, 0.85f, 0.36f), new Color(0.16f, 0.28f, 0.16f), 8, 2.2f, 0.08f, 0.3f);
                Destroy(s.gameObject);
                scoutPursuers.RemoveAt(i);
            }
        }
    }

    public void OnWoundedGuardReachedReportTrigger()
    {
        if (!pendingAutoReportDialogue) return;
        pendingAutoReportDialogue = false;
        PlayDay5GuardReportDialogue();
    }

    public void PlayDay5GuardReportDialogue()
    {
        if (DialogueManager.Instance == null || DialogueManager.Instance.IsActive)
        {
            CompleteDay5ReportState();
            return;
        }

        FrameCutsceneOnGuard(true);

        var dlg = ScriptableObject.CreateInstance<DialogueData>();
        dlg.musicMood = DialogueData.MusicMood.VillageWarning;
        dlg.lines = new[]
        {
            new DialogueData.Line
            {
                speaker = "Praka Raka (Penjaga Desa — Terluka)",
                text = "Uhuk...! Ki Wira... syukurlah kau ada di desa... Akhirnya aku berhasil lolos sampai ke sini..."
            },
            new DialogueData.Line
            {
                speaker = "Praka Raka (Penjaga Desa — Terluka)",
                text = "Saat kami berpatroli di batas Lembah Selatan, reguku disergap sekelompok Goblin bersenjata tajam dan Dukun Racun!"
            },
            new DialogueData.Line
            {
                speaker = "Praka Raka (Penjaga Desa — Terluka)",
                text = "Aku melihat mereka mengibarkan panji perang dan mengumpulkan pasukan. Ini bukan sekadar pengintaian..."
            },
            new DialogueData.Line
            {
                speaker = "Praka Raka (Penjaga Desa — Terluka)",
                text = "Mungkin akan ada penyerangan besar ke Desa Eldara dalam waktu dekat — perkiraan kami tepat pada HARI KE-8!"
            },
            new DialogueData.Line
            {
                speaker = "Ki Wira",
                text = "Tenanglah, Raka! Kami akan mengobati lukamu. Aku dan para warga akan memperkuat pertahanan desa sebelum Hari ke-8 tiba!"
            }
        };

        DialogueManager.Instance.Play(dlg, () =>
        {
            Destroy(dlg);
            if (CameraRig.Instance != null) CameraRig.Instance.ClearCutsceneCamera();
            CompleteDay5ReportState();
        });
    }

    public void FrameCutsceneOnGuard(bool snapImmediate = true)
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (woundedGuard == null) return;

        woundedGuard.gameObject.SetActive(true);
        EnsureGuardVisualsVisible(woundedGuard.gameObject);

        Vector3 gPos = woundedGuard.transform.position;
        gPos.y = SampleSafeGroundY(gPos.x, gPos.z);
        woundedGuard.transform.position = gPos;

        if (pc != null)
        {
            Vector3 pPos = pc.transform.position;
            Vector3 toGuardXZ = gPos - pPos;
            toGuardXZ.y = 0f;
            float distXZ = toGuardXZ.magnitude;
            bool clearToPlayer = distXZ >= 1.9f && distXZ <= 4.3f &&
                HasClearLineOfSight(pPos + Vector3.up * 1.18f, gPos + Vector3.up * 1.18f, pc.transform, woundedGuard.transform);

            if (!clearToPlayer)
            {
                Vector3 baseFwd = pc.transform.forward;
                if (Camera.main != null)
                {
                    Vector3 cf = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
                    if (cf.sqrMagnitude > 0.01f) baseFwd = cf.normalized;
                }
                Vector3 openSpot = FindClearSpotAround(pPos, baseFwd, 2.65f, woundedGuard.transform, pc.transform);
                woundedGuard.transform.position = openSpot;
                gPos = openSpot;
            }

            Vector3 toPlayer = pPos - gPos;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.04f)
            {
                Vector3 dirGP = toPlayer.normalized;
                woundedGuard.transform.rotation = Quaternion.LookRotation(dirGP, Vector3.up);
                pc.transform.rotation = Quaternion.LookRotation(-dirGP, Vector3.up);
            }
        }

        Vector3 lookTarget = gPos + Vector3.up * 1.02f;
        Vector3 dirFromGuard = pc != null ? (pc.transform.position - gPos) : woundedGuard.transform.forward;
        dirFromGuard.y = 0f;
        dirFromGuard = dirFromGuard.sqrMagnitude > 0.01f ? dirFromGuard.normalized : Vector3.forward;

        Vector3 camPos = FindBestCutsceneCameraPos(gPos, lookTarget, dirFromGuard, pc != null ? pc.transform : null, woundedGuard.transform);

        if (CameraRig.Instance != null)
        {
            CameraRig.Instance.SetCutsceneCamera(camPos, lookTarget, snapImmediate);
        }
        else if (Camera.main != null)
        {
            Vector3 toTarget = lookTarget - camPos;
            if (toTarget.sqrMagnitude > 0.001f)
                Camera.main.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(toTarget.normalized, Vector3.up));
        }
    }

    private void CompleteDay5ReportState()
    {
        bool firstReport = !Day5GuardReported;
        Day5GuardReported = true;
        pendingAutoReportDialogue = false;
        phase = Day8InvasionResolved ? RaidPhase.Idle : RaidPhase.GuardReportedAwaitingDay8;

        if (woundedGuard != null)
            woundedGuard.SetRestingAfterReport();

        if (firstReport)
        {
            HotbarHUD.AddExperience(30f);
            if (Inventory.Instance != null)
                Inventory.Instance.Add("health_potion", 1, showToast: false);
            InventoryUI.ShowToast("<color=#FFD166>Laporan Diterima!</color> +30 XP & +1 Ramuan Pemulih • Bersiap hadapi Serbuan Goblin pada Hari ke-8!");
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  ADEGAN 2: PENYERANGAN PASUKAN GOBLIN KE DESA (HARI KE-8)
    // ═══════════════════════════════════════════════════════════════════════════
    private void BeginDay8InvasionSequence()
    {
        if (EldaraWorldStore.IsPeacefulMode)
        {
            Day8InvasionResolved = true;
            phase = RaidPhase.Idle;
            InventoryUI.ShowToast("<color=#72F5A8>Hari ke-8 tiba dalam kedamaian (Mode Damai).</color> Tidak ada pasukan Goblin yang menyerang desa.");
            return;
        }

        Day5GuardReported = true;
        phase = RaidPhase.InvasionBriefing;

        PlayFxClip(GetOrCreateWarHornClip(), 0.85f);
        if (WeatherSystem.Instance != null && WeatherSystem.Instance.Current == WeatherSystem.WeatherType.Clear)
            WeatherSystem.Instance.ForceWeather(WeatherSystem.WeatherType.Cloudy);

        EnsureGuardReadyForBattle();
        VillageGuardianManager.EnsureGuardiansReady(restoreDead: false);

        if (DialogueManager.Instance != null && !DialogueManager.Instance.IsActive)
        {
            FrameCutsceneOnGuard(true);

            var dlg = ScriptableObject.CreateInstance<DialogueData>();
            dlg.musicMood = DialogueData.MusicMood.VillageWarning;
            dlg.lines = new[]
            {
                new DialogueData.Line
                {
                    speaker = "Praka Raka (Penjaga Desa)",
                    text = "Dengar suara terompet perang itu, Ki Wira?! Pasukan Goblin benar-benar datang menyerbu Desa Eldara!"
                },
                new DialogueData.Line
                {
                    speaker = "Kepala Desa Eldara",
                    text = "Warga desa sudah mengungsi ke dalam rumah! Ki Wira, pimpin pertahanan di Alun-Alun dan kalahkan seluruh gelombang Goblin!"
                }
            };

            DialogueManager.Instance.Play(dlg, () =>
            {
                Destroy(dlg);
                if (CameraRig.Instance != null) CameraRig.Instance.ClearCutsceneCamera();
                StartWave(1);
            });
        }
        else
        {
            StartWave(1);
        }
    }

    private void StartWave(int waveNum)
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return;

        currentWave = Mathf.Clamp(waveNum, 1, TotalWaves);
        phase = RaidPhase.WaveActive;
        PlayFxClip(GetOrCreateWarHornClip(), 0.78f);

        Vector3[] approaches =
        {
            new Vector3( 36f, 0f,  -4f), // Timur
            new Vector3(  2f, 0f, -40f), // Selatan
            new Vector3(-34f, 0f,  24f), // Barat Laut
            new Vector3( 24f, 0f,  30f)  // Timur Laut
        };

        var specs = new List<(GoblinRole role, string customName, float hpOverride)>();
        int ravagerCount = 0;
        if (currentWave == 1)
        {
            for (int i = 0; i < 4; i++) specs.Add((GoblinRole.Warrior, "Penyerbu Goblin", -1f));
            for (int i = 0; i < 2; i++) specs.Add((GoblinRole.Archer,  "Pemanah Serbu Goblin", -1f));
            for (int i = 0; i < 2; i++) specs.Add((GoblinRole.Scout,   "Pengintai Serbu", -1f));
            InventoryUI.ShowToast("<color=#FF5E5E>GELOMBANG 1/3:</color> Pasukan depan & Pemanah Goblin menyerbu Alun-Alun Desa!");
        }
        else if (currentWave == 2)
        {
            for (int i = 0; i < 4; i++) specs.Add((GoblinRole.Warrior, "Penyerbu Goblin", 65f));
            for (int i = 0; i < 3; i++) specs.Add((GoblinRole.Archer,  "Pemanah Serbu Goblin", 52f));
            for (int i = 0; i < 2; i++) specs.Add((GoblinRole.Shaman,  "Dukun Racun Serbu", -1f));
            ravagerCount = 1;
            InventoryUI.ShowToast("<color=#FF5E5E>GELOMBANG 2/3:</color> Ravager Penyerbu ditunggangi Pemanah Goblin ikut menerjang desa!");
        }
        else
        {
            // Raja Goblin TIDAK ikut menyerbu desa (tetap berkuasa di Biome Goblin); gelombang akhir dipimpin Ravager & Garda Elit!
            for (int i = 0; i < 5; i++) specs.Add((GoblinRole.Warrior, "Garda Elit Goblin", 76f));
            for (int i = 0; i < 3; i++) specs.Add((GoblinRole.Archer,  "Pemanah Elit Goblin", 58f));
            for (int i = 0; i < 3; i++) specs.Add((GoblinRole.Shaman,  "Dukun Racun Serbu", 58f));
            ravagerCount = 2;
            InventoryUI.ShowToast("<color=#FF3B3B>GELOMBANG AKHIR 3/3:</color> 2 Ravager Penyerbu (ditunggangi Pemanah Goblin) & Garda Elit menyerang!");
        }

        currentWaveInitialCount = specs.Count + ravagerCount;

        for (int i = 0; i < specs.Count; i++)
        {
            Vector3 anchor = approaches[i % approaches.Length];
            Vector3 jitter = new Vector3(UnityEngine.Random.Range(-5f, 5f), 0f, UnityEngine.Random.Range(-5f, 5f));
            Vector3 spawnPos = FindSafeApproachPoint(anchor + jitter);
            Vector3 lookToPlaza = VillagePlazaPos - spawnPos;
            lookToPlaza.y = 0f;
            float yaw = lookToPlaza.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(lookToPlaza).eulerAngles.y
                : 0f;

            var g = GoblinWildAI.SpawnSingle(specs[i].role, i, spawnPos, yaw, null, specs[i].customName);
            if (g != null)
            {
                g.SetVillageRaiderMode(VillagePlazaPos, specs[i].hpOverride, specs[i].customName);
                EldaraGameplayFx.SpawnBurst(spawnPos + Vector3.up * 0.9f,
                    new Color(0.95f, 0.26f, 0.20f), new Color(0.24f, 0.90f, 0.36f), 10, 2.8f, 0.09f, 0.5f);
                activeRaiders.Add(g);
            }
        }

        // Spawn Ravager Penyerbu (ditunggangi Goblin Pemanah)
        for (int r = 0; r < ravagerCount; r++)
        {
            Vector3 anchor = approaches[(r * 2) % approaches.Length];
            Vector3 spawnPos = FindSafeApproachPoint(anchor);
            Vector3 lookToPlaza = VillagePlazaPos - spawnPos;
            lookToPlaza.y = 0f;
            float yaw = lookToPlaza.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookToPlaza).eulerAngles.y : 0f;
            var rav = GoblinRavagerAI.Spawn(spawnPos, yaw, VillagePlazaPos);
            if (rav != null)
            {
                EldaraGameplayFx.SpawnBurst(spawnPos + Vector3.up * 1.4f,
                    new Color(1.00f, 0.42f, 0.16f), new Color(0.55f, 0.58f, 0.65f), 22, 4.2f, 0.13f, 0.7f);
                activeRavagers.Add(rav);
            }
        }
    }

    private void CompleteDay8Victory()
    {
        Day8InvasionResolved = true;
        phase = RaidPhase.Victory;
        victoryBannerTimer = 7.5f;

        PlayFxClip(GetOrCreateVictoryFanfareClip(), 0.82f);
        HotbarHUD.AddExperience(250f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("gold_ingot",    3, showToast: false);
            Inventory.Instance.Add("golden_apple",  1, showToast: false);
            Inventory.Instance.Add("health_potion", 2, showToast: false);
        }

        // Kembang api emas kemenangan di sekitar Ki Wira & Alun-Alun
        var pc = FindFirstObjectByType<PlayerController>();
        Vector3 fxCenter = pc != null ? pc.transform.position : VillagePlazaPos;
        EldaraGameplayFx.SpawnBurst(fxCenter + Vector3.up * 2.2f,
            new Color(1.00f, 0.86f, 0.24f), new Color(0.42f, 1.00f, 0.56f), 36, 5.2f, 0.13f, 0.6f);

        InventoryUI.ShowToast("<color=#68FF8A>DESA ELDARA SELAMAT!</color> +250 XP, +3 Emas, +1 Apel Emas & +2 Ramuan Pemulih!");

        if (DialogueManager.Instance != null && !DialogueManager.Instance.IsActive)
        {
            var dlg = ScriptableObject.CreateInstance<DialogueData>();
            dlg.musicMood = DialogueData.MusicMood.Gathering;
            dlg.lines = new[]
            {
                new DialogueData.Line
                {
                    speaker = "Praka Raka (Penjaga Desa)",
                    text = "Luar biasa, Ki Wira! Panglima Goblin dan seluruh pasukannya telah hancur berantakan!"
                },
                new DialogueData.Line
                {
                    speaker = "Kepala Desa Eldara",
                    text = "Atas nama seluruh rakyat Eldara, terima kasih telah menyelamatkan desa dari kehancuran! Desa Eldara akan selalu mengingat jasamu."
                }
            };
            DialogueManager.Instance.Play(dlg, () => Destroy(dlg));
        }
    }

    private void PruneDeadRaiders()
    {
        for (int i = activeRaiders.Count - 1; i >= 0; i--)
        {
            var r = activeRaiders[i];
            if (r == null || r.IsMobDead)
                activeRaiders.RemoveAt(i);
        }
        for (int i = activeRavagers.Count - 1; i >= 0; i--)
        {
            var rv = activeRavagers[i];
            if (rv == null || rv.IsMobDead)
                activeRavagers.RemoveAt(i);
        }
    }

    private void EnsureGuardReadyForBattle()
    {
        var pc = FindFirstObjectByType<PlayerController>();
        Vector3 desiredPos = FindSafeApproachPoint(new Vector3(4.5f, 0f, -3.5f));
        if (pc != null && Vector3.Distance(pc.transform.position, VillagePlazaPos) <= 55f)
            desiredPos = FindClearSpotAround(pc.transform.position, pc.transform.forward, 3.0f,
                woundedGuard != null ? woundedGuard.transform : null, pc.transform);

        if (woundedGuard != null && woundedGuard.gameObject != null)
        {
            woundedGuard.transform.position = desiredPos;
            woundedGuard.SetRestingAfterReport();
            return;
        }
        woundedGuard = SpawnInjuredGuard(desiredPos, pc != null ? pc.transform.position : VillagePlazaPos);
        if (woundedGuard != null) woundedGuard.SetRestingAfterReport();
    }

    private InjuredGuardActor SpawnInjuredGuard(Vector3 pos, Vector3 lookTarget)
    {
        pos.y = SampleSafeGroundY(pos.x, pos.z);
        Vector3 dir = lookTarget - pos;
        dir.y = 0f;
        Quaternion rot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;

        GameObject guardGo = null;
#if UNITY_EDITOR
        var guardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Villagers/Patrol/Villager_Patrol_Guard.prefab");
        if (guardPrefab != null)
            guardGo = Instantiate(guardPrefab, pos, rot);
#endif
        if (guardGo == null)
        {
            var template = FindVisibleGuardTemplate();
            if (template != null)
                guardGo = Instantiate(template, pos, rot);
            else
                guardGo = ProceduralNpcBuilder.BuildNpc(ProceduralNpcBuilder.NpcStyle.Guard, pos, rot, null, "NPC_Penjaga_Raka");
        }

        if (guardGo == null) return null;

        guardGo.name = "NPC_Penjaga_Raka";
        guardGo.transform.position = pos;
        guardGo.transform.rotation = rot;
        guardGo.SetActive(true);

        if (guardGo.transform.localScale.x < 0.85f)
            guardGo.transform.localScale = Vector3.one * 1.03f;

        var oldMovers = guardGo.GetComponentsInChildren<NpcMover>(true);
        for (int i = 0; i < oldMovers.Length; i++)
        {
            oldMovers[i].enabled = false;
            Destroy(oldMovers[i]);
        }
        var oldDlgs = guardGo.GetComponentsInChildren<NpcDialogue>(true);
        for (int i = 0; i < oldDlgs.Length; i++)
        {
            oldDlgs[i].enabled = false;
            Destroy(oldDlgs[i]);
        }

        var anim = guardGo.GetComponentInChildren<Animator>(true);
        if (anim != null)
        {
            anim.enabled = true;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.Update(0f);
        }

        EnsureGuardVisualsVisible(guardGo);

        // Tambahkan visual perban medis & noda luka di bahu/kepala/dada agar tampak benar-benar habis diserang
        AttachInjuryBandageVisuals(guardGo.transform);

        var actor = guardGo.AddComponent<InjuredGuardActor>();
        actor.Initialize(this);
        return actor;
    }

    private static GameObject FindVisibleGuardTemplate()
    {
        string[] candidateNames = { "NPC_PenjagaPortal_Goblin", "NPC_PandaiBesi", "NPC_PenjagaGerbang", "NPC_Penjaga" };
        for (int i = 0; i < candidateNames.Length; i++)
        {
            var go = GameObject.Find(candidateNames[i]);
            if (go != null && CountVisibleMeshRenderers(go) > 0)
                return go;
        }
        return null;
    }

    private static int CountVisibleMeshRenderers(GameObject root)
    {
        if (root == null) return 0;
        var mrs = root.GetComponentsInChildren<MeshRenderer>(true);
        int count = 0;
        for (int i = 0; i < mrs.Length; i++)
        {
            if (mrs[i] != null && mrs[i].enabled && mrs[i].gameObject.activeInHierarchy)
                count++;
        }
        return count;
    }

    private static void EnsureGuardVisualsVisible(GameObject guardGo)
    {
        if (guardGo == null) return;
        guardGo.layer = 0;

        var allTrs = guardGo.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allTrs.Length; i++)
        {
            allTrs[i].gameObject.layer = 0;
        }

        var mrs = guardGo.GetComponentsInChildren<MeshRenderer>(true);
        int activeMeshCount = 0;
        for (int i = 0; i < mrs.Length; i++)
        {
            var mr = mrs[i];
            if (mr == null) continue;
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            Transform cur = mr.transform;
            while (cur != null && cur != guardGo.transform)
            {
                if (!cur.gameObject.activeSelf) cur.gameObject.SetActive(true);
                cur = cur.parent;
            }
            mr.enabled = true;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            activeMeshCount++;
        }

        if (activeMeshCount == 0)
        {
            var smrs = guardGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] == null || smrs[i].sharedMesh == null) continue;
                smrs[i].gameObject.SetActive(true);
                smrs[i].enabled = true;
                smrs[i].updateWhenOffscreen = true;
                activeMeshCount++;
            }
        }

        if (activeMeshCount == 0)
            BuildGuaranteedGuardFallbackBody(guardGo.transform);
    }

    private static void BuildGuaranteedGuardFallbackBody(Transform root)
    {
        Material skinMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.88f, 0.70f, 0.56f), 0.25f);
        Material armorMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.20f, 0.36f, 0.68f), 0.35f, 0.2f);
        Material steelMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.68f, 0.73f, 0.80f), 0.72f, 0.8f);
        Material pantsMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.26f, 0.32f), 0.15f);

        void Part(string n, PrimitiveType t, Vector3 lp, Vector3 ls, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = n;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = lp;
            go.transform.localScale = ls;
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        Part("Fallback_LegL", PrimitiveType.Capsule, new Vector3(-0.12f, 0.42f, 0f), new Vector3(0.16f, 0.42f, 0.16f), pantsMat);
        Part("Fallback_LegR", PrimitiveType.Capsule, new Vector3( 0.12f, 0.42f, 0f), new Vector3(0.16f, 0.42f, 0.16f), pantsMat);
        Part("Fallback_Torso", PrimitiveType.Capsule, new Vector3(0f, 1.10f, 0f), new Vector3(0.42f, 0.38f, 0.28f), armorMat);
        Part("Fallback_ChestPlate", PrimitiveType.Cube, new Vector3(0f, 1.14f, 0.04f), new Vector3(0.36f, 0.40f, 0.22f), steelMat);
        Part("Fallback_ArmL", PrimitiveType.Capsule, new Vector3(-0.29f, 1.06f, 0f), new Vector3(0.13f, 0.34f, 0.13f), armorMat);
        Part("Fallback_ArmR", PrimitiveType.Capsule, new Vector3( 0.29f, 1.06f, 0f), new Vector3(0.13f, 0.34f, 0.13f), armorMat);
        Part("Fallback_Head", PrimitiveType.Sphere, new Vector3(0f, 1.58f, 0f), new Vector3(0.30f, 0.32f, 0.30f), skinMat);
        Part("Fallback_Helmet", PrimitiveType.Sphere, new Vector3(0f, 1.66f, -0.01f), new Vector3(0.33f, 0.24f, 0.34f), steelMat);
    }

    private static void AttachInjuryBandageVisuals(Transform npcRoot)
    {
        Material bandageMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.94f, 0.92f, 0.86f), 0.08f);
        Material woundMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.68f, 0.07f, 0.07f), 0.22f);

        Transform torso = FindChildDeep(npcRoot, "B-chest") ?? FindChildDeep(npcRoot, "Torso") ?? npcRoot;
        Transform head  = FindChildDeep(npcRoot, "B-head")  ?? FindChildDeep(npcRoot, "Head")  ?? FindChildDeep(npcRoot, "Kepala");
        Transform armL  = FindChildDeep(npcRoot, "B-upperArm.L") ?? FindChildDeep(npcRoot, "LeftArm") ?? FindChildDeep(npcRoot, "Lengan_Kiri");

        // Buat perban dalam ruang dunia relatif ke posisi tulang lalu SetParent(..., true)
        // agar skala dan orientasi selalu presisi pada rig Humanoid apa pun!
        void MakeWorldBandage(string name, Transform parentBone, PrimitiveType type, Vector3 worldPos, Vector3 worldScale, Vector3 worldEuler, Material mat)
        {
            if (parentBone == null) return;
            var p = GameObject.CreatePrimitive(type);
            p.name = name;
            p.transform.position = worldPos;
            p.transform.rotation = npcRoot.rotation * Quaternion.Euler(worldEuler);
            p.transform.localScale = worldScale;
            Destroy(p.GetComponent<Collider>());
            p.GetComponent<Renderer>().sharedMaterial = mat;
            p.transform.SetParent(parentBone, worldPositionStays: true);
        }

        Vector3 torsoRef = torso != null && torso != npcRoot ? torso.position : npcRoot.position + Vector3.up * 1.15f;
        MakeWorldBandage("WoundBandage_Chest", torso, PrimitiveType.Cylinder,
            torsoRef + npcRoot.up * 0.08f, new Vector3(0.36f, 0.045f, 0.28f), new Vector3(0f, 0f, -24f), bandageMat);
        MakeWorldBandage("WoundStain_Chest", torso, PrimitiveType.Sphere,
            torsoRef + npcRoot.forward * 0.14f - npcRoot.right * 0.06f + npcRoot.up * 0.06f,
            new Vector3(0.11f, 0.08f, 0.05f), Vector3.zero, woundMat);

        if (head != null)
        {
            MakeWorldBandage("WoundBandage_Head", head, PrimitiveType.Cylinder,
                head.position + npcRoot.up * 0.13f, new Vector3(0.24f, 0.036f, 0.24f), new Vector3(0f, 0f, 10f), bandageMat);
            MakeWorldBandage("WoundStain_Head", head, PrimitiveType.Sphere,
                head.position + npcRoot.forward * 0.11f + npcRoot.right * 0.06f + npcRoot.up * 0.12f,
                new Vector3(0.065f, 0.05f, 0.045f), Vector3.zero, woundMat);
        }
        if (armL != null)
        {
            MakeWorldBandage("WoundBandage_Arm", armL, PrimitiveType.Cylinder,
                armL.position - npcRoot.up * 0.08f, new Vector3(0.14f, 0.06f, 0.14f), new Vector3(0f, 0f, 12f), bandageMat);
        }
    }

    private static Transform FindChildDeep(Transform root, string targetName)
    {
        if (root == null) return null;
        if (string.Equals(root.name, targetName, StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindChildDeep(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static Vector3 FindSafeApproachPoint(Vector3 approx)
    {
        Vector3 basePt = new Vector3(approx.x, SampleSafeGroundY(approx.x, approx.z), approx.z);
        if (!IsSpotBlocked(basePt, null, null))
            return basePt;

        for (float r = 1.6f; r <= 6.5f; r += 1.6f)
        {
            for (int a = 0; a < 8; a++)
            {
                float rad = a * (Mathf.PI * 0.25f);
                Vector3 cand = new Vector3(approx.x + Mathf.Cos(rad) * r, 0f, approx.z + Mathf.Sin(rad) * r);
                cand.y = SampleSafeGroundY(cand.x, cand.z);
                if (!IsSpotBlocked(cand, null, null))
                    return cand;
            }
        }
        return basePt;
    }

    public static float SampleSafeGroundY(float x, float z)
    {
        float y = 0.05f;
        if (SceneManager.GetActiveScene().name == "SampleScene")
            y = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(x, z);

        var hits = Physics.RaycastAll(new Vector3(x, y + 8f, z), Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.GetComponentInParent<PlayerController>() != null) continue;
                if (c.GetComponentInParent<GoblinWildAI>() != null) continue;
                if (c.GetComponentInParent<InjuredGuardActor>() != null) continue;
                if (c.GetComponentInParent<VillageGuardianGolem>() != null) continue;
                if (hits[i].normal.y < 0.62f) continue;

                string cn = c.name.ToLowerInvariant();
                bool isTerrainChunk = cn.Contains("chunk") || cn.Contains("terrain") || cn.Contains("ground");
                if (!isTerrainChunk && (!GoblinWildAI.IsWalkableGroundCollider(c) || hits[i].point.y > y + 1.25f))
                    continue;

                return hits[i].point.y;
            }
        }
        return y;
    }

    public static Vector3 FindClearSpotAround(Vector3 origin, Vector3 preferredDir, float distance, Transform ignoreA, Transform ignoreB)
    {
        Vector3 dir0 = new Vector3(preferredDir.x, 0f, preferredDir.z);
        if (dir0.sqrMagnitude < 0.01f) dir0 = Vector3.forward;
        dir0.Normalize();

        float[] angles = { 0f, 22f, -22f, 45f, -45f, 75f, -75f, 110f, -110f, 150f, -150f, 180f };
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 d = Quaternion.Euler(0f, angles[i], 0f) * dir0;
            Vector3 cand = origin + d * distance;
            cand.y = SampleSafeGroundY(cand.x, cand.z);
            if (!IsSpotBlocked(cand, ignoreA, ignoreB) &&
                HasClearLineOfSight(origin + Vector3.up * 1.15f, cand + Vector3.up * 1.15f, ignoreA, ignoreB))
            {
                return cand;
            }
        }

        Vector3 fb = origin + dir0 * distance;
        fb.y = SampleSafeGroundY(fb.x, fb.z);
        return fb;
    }

    private static Vector3 FindBestCutsceneCameraPos(Vector3 guardPos, Vector3 lookTarget, Vector3 dirFromGuard, Transform ignoreA, Transform ignoreB)
    {
        float[] angles = { 12f, -16f, 34f, -38f, 62f, -64f, 95f, -95f, 135f, -135f, 180f };
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 d = (Quaternion.Euler(0f, angles[i], 0f) * dirFromGuard).normalized;
            Vector3 cand = guardPos + d * 2.65f + Vector3.up * 1.38f;
            cand.y = Mathf.Max(cand.y, SampleSafeGroundY(cand.x, cand.z) + 0.92f);

            if (ignoreA != null)
            {
                Vector3 toP = new Vector3(cand.x - ignoreA.position.x, 0f, cand.z - ignoreA.position.z);
                if (toP.magnitude < 0.65f) continue; // jangan menempel/menembus kepala pemain
            }

            if (HasClearLineOfSight(cand, lookTarget, ignoreA, ignoreB) && !IsCameraBlocked(cand, ignoreA, ignoreB))
                return cand;
        }

        Vector3 side = Vector3.Cross(Vector3.up, dirFromGuard).normalized;
        Vector3 fallback = guardPos + dirFromGuard * 2.55f + side * 0.60f + Vector3.up * 1.40f;
        fallback.y = Mathf.Max(fallback.y, SampleSafeGroundY(fallback.x, fallback.z) + 0.92f);
        return fallback;
    }

    private static bool IsSpotBlocked(Vector3 footPos, Transform ignoreA, Transform ignoreB)
    {
        var cols = Physics.OverlapSphere(footPos + Vector3.up * 1.0f, 0.55f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cols.Length; i++)
        {
            var c = cols[i];
            if (c == null) continue;
            if (ignoreA != null && c.transform.IsChildOf(ignoreA)) continue;
            if (ignoreB != null && c.transform.IsChildOf(ignoreB)) continue;
            string cn = c.name.ToLowerInvariant();
            if (cn.Contains("chunk") || cn.Contains("terrain") || cn.Contains("ground") || cn.Contains("road") || cn.Contains("path"))
                continue;
            return true;
        }
        return false;
    }

    private static bool IsCameraBlocked(Vector3 camPos, Transform ignoreA, Transform ignoreB)
    {
        var cols = Physics.OverlapSphere(camPos, 0.24f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cols.Length; i++)
        {
            var c = cols[i];
            if (c == null) continue;
            if (ignoreA != null && c.transform.IsChildOf(ignoreA)) continue;
            if (ignoreB != null && c.transform.IsChildOf(ignoreB)) continue;
            return true;
        }
        return false;
    }

    public static bool HasClearLineOfSight(Vector3 fromPos, Vector3 toPos, Transform ignoreA, Transform ignoreB)
    {
        Vector3 delta = toPos - fromPos;
        float dist = delta.magnitude;
        if (dist < 0.05f) return true;
        var hits = Physics.RaycastAll(fromPos, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            if (ignoreA != null && c.transform.IsChildOf(ignoreA)) continue;
            if (ignoreB != null && c.transform.IsChildOf(ignoreB)) continue;
            return false;
        }
        return true;
    }

    private void ClearSceneActors(bool resetFlags)
    {
        for (int i = 0; i < activeRaiders.Count; i++)
            if (activeRaiders[i] != null) Destroy(activeRaiders[i].gameObject);
        activeRaiders.Clear();

        for (int i = 0; i < activeRavagers.Count; i++)
            if (activeRavagers[i] != null) Destroy(activeRavagers[i].gameObject);
        activeRavagers.Clear();

        for (int i = 0; i < scoutPursuers.Count; i++)
            if (scoutPursuers[i] != null) Destroy(scoutPursuers[i].gameObject);
        scoutPursuers.Clear();

        if (woundedGuard != null)
        {
            Destroy(woundedGuard.gameObject);
            woundedGuard = null;
        }

        phase = RaidPhase.Idle;
        currentWave = 0;
        pendingAutoReportDialogue = false;
        victoryBannerTimer = 0f;
        if (CameraRig.Instance != null) CameraRig.Instance.ClearCutsceneCamera();

        if (resetFlags)
        {
            Day5GuardReported = false;
            Day8InvasionResolved = false;
        }
        else if (Day5GuardReported && !Day8InvasionResolved)
        {
            phase = RaidPhase.GuardReportedAwaitingDay8;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  UI RAID BAR & PENGINGAT SERANGAN HARI KE-8
    // ═══════════════════════════════════════════════════════════════════════════
    private void BuildRaidUI()
    {
        canvasGo = new GameObject("EldaraRaidCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 52;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var rootGo = new GameObject("RaidBannerRoot", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        rootGo.transform.SetParent(canvasGo.transform, false);
        bannerRt = rootGo.GetComponent<RectTransform>();
        bannerRt.anchorMin = new Vector2(0.5f, 1f);
        bannerRt.anchorMax = new Vector2(0.5f, 1f);
        bannerRt.pivot     = new Vector2(0.5f, 1f);
        bannerRt.anchoredPosition = new Vector2(0f, -88f);
        bannerRt.sizeDelta = new Vector2(520f, 66f);

        bannerBgImg = rootGo.GetComponent<Image>();
        bannerBgImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, withTopGloss: false, withBorder: true,
            borderCol: new Color(0.92f, 0.34f, 0.28f, 0.72f));
        bannerBgImg.type = Image.Type.Sliced;
        bannerBgImg.color = new Color(0.09f, 0.04f, 0.05f, 0.88f);
        bannerBgImg.raycastTarget = false;

        bannerGroup = rootGo.GetComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        bannerGroup.interactable = false;

        bannerTitleText = CreateBannerText(rootGo.transform, "RaidTitle", "", new Vector2(0f, 15f), new Vector2(490f, 24f), 16.5f, FontStyles.Bold, new Color(1.00f, 0.82f, 0.42f, 1f));
        bannerSubText   = CreateBannerText(rootGo.transform, "RaidSub",   "", new Vector2(0f, -5f), new Vector2(490f, 20f), 13.5f, FontStyles.Normal, new Color(0.95f, 0.90f, 0.88f, 0.96f));

        barTrackGo = new GameObject("RaidProgressTrack", typeof(RectTransform), typeof(Image));
        barTrackGo.transform.SetParent(rootGo.transform, false);
        var trRt = barTrackGo.GetComponent<RectTransform>();
        trRt.anchorMin = trRt.anchorMax = trRt.pivot = new Vector2(0.5f, 0.5f);
        trRt.anchoredPosition = new Vector2(0f, -21f);
        trRt.sizeDelta = new Vector2(456f, 9f);
        var trImg = barTrackGo.GetComponent<Image>();
        trImg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        trImg.type = Image.Type.Sliced;
        trImg.pixelsPerUnitMultiplier = 2.8f;
        trImg.color = new Color(0.03f, 0.02f, 0.03f, 0.94f);
        trImg.raycastTarget = false;

        var fillGo = new GameObject("RaidProgressFill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(barTrackGo.transform, false);
        barFillRt = fillGo.GetComponent<RectTransform>();
        barFillRt.anchorMin = Vector2.zero;
        barFillRt.anchorMax = new Vector2(1f, 1f);
        barFillRt.offsetMin = Vector2.zero;
        barFillRt.offsetMax = Vector2.zero;
        barFillImg = fillGo.GetComponent<Image>();
        barFillImg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        barFillImg.type = Image.Type.Sliced;
        barFillImg.pixelsPerUnitMultiplier = 2.8f;
        barFillImg.color = new Color(0.92f, 0.18f, 0.18f, 1f);
        barFillImg.raycastTarget = false;
    }

    private void UpdateRaidBannerUI()
    {
        if (bannerGroup == null) return;

        bool hiddenOverlay =
            Time.timeScale <= 0.001f ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraCommandConsoleUI.IsAnyOpen ||
            EldaraWorldMapUI.IsFullMapOpen ||
            EldaraVideoSettings.HideHud;

        bool show = false;
        bool showBar = false;
        float barFill = 1f;
        string title = "";
        string sub = "";
        Color barCol = new Color(0.92f, 0.18f, 0.18f, 1f);
        Color titleCol = new Color(1.00f, 0.84f, 0.44f, 1f);

        if (!hiddenOverlay)
        {
            if (phase == RaidPhase.GuardApproaching)
            {
                show = true;
                title = "PENJAGA PERBATASAN KEMBALI TERLUKA!";
                sub = "Hampiri & bicara dengan Praka Raka di sekitar Alun-Alun Desa";
                titleCol = new Color(1.00f, 0.72f, 0.34f, 1f);
            }
            else if (phase == RaidPhase.GuardReportedAwaitingDay8)
            {
                int curDay = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 5;
                int daysLeft = Mathf.Max(0, 8 - curDay);
                show = true;
                title = "PERINGATAN DESA: ANCAMAN SERANGAN GOBLIN";
                sub = daysLeft > 0
                    ? $"Perkiraan serbuan tiba pada Hari ke-8 ({daysLeft} hari lagi) • Siapkan senjata & ramuan"
                    : "Hari ke-8 telah tiba! Bersiap di Alun-Alun menjelang malam";
                titleCol = new Color(1.00f, 0.78f, 0.38f, 1f);
            }
            else if (phase == RaidPhase.InvasionBriefing || phase == RaidPhase.WaveActive || phase == RaidPhase.WaveIntermission)
            {
                show = true;
                showBar = true;
                title = "SERANGAN PASUKAN GOBLIN — PERTAHANKAN DESA ELDARA!";
                titleCol = new Color(1.00f, 0.42f, 0.42f, 1f);
                if (phase == RaidPhase.WaveIntermission)
                {
                    sub = $"Gelombang {currentWave}/{TotalWaves} dikalahkan • Gelombang berikutnya dalam {Mathf.CeilToInt(intermissionTimer)} dtk";
                    barFill = 1f;
                    barCol = new Color(0.98f, 0.72f, 0.24f, 1f);
                }
                else
                {
                    int rem = activeRaiders.Count + activeRavagers.Count;
                    int golemCount = VillageGuardianManager.GetActiveGuardianCount();
                    sub = $"Gelombang {Mathf.Max(1, currentWave)}/{TotalWaves}  •  Sisa Musuh: {rem}  •  Golem Penjaga: {golemCount}";
                    barFill = Mathf.Clamp01(rem / (float)Mathf.Max(1, currentWaveInitialCount));
                }
            }
            else if (phase == RaidPhase.Victory)
            {
                show = true;
                showBar = true;
                barFill = 1f;
                barCol = new Color(0.30f, 0.92f, 0.44f, 1f);
                titleCol = new Color(0.45f, 1.00f, 0.56f, 1f);
                title = "DESA ELDARA SELAMAT!";
                sub = "Seluruh 3 Gelombang Serangan Goblin berhasil dipatahkan!";
            }
        }

        bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, show ? EldaraVideoSettings.EffectiveHudAlpha : 0f, Time.unscaledDeltaTime * 10f);
        if (!show) return;

        if (bannerTitleText != null)
        {
            bannerTitleText.text = title;
            bannerTitleText.color = titleCol;
            bannerTitleText.rectTransform.anchoredPosition = new Vector2(0f, showBar ? 18f : 10f);
        }
        if (bannerSubText != null)
        {
            bannerSubText.text = sub;
            bannerSubText.rectTransform.anchoredPosition = new Vector2(0f, showBar ? -3f : -12f);
        }
        if (bannerRt != null)
            bannerRt.sizeDelta = new Vector2(540f, showBar ? 74f : 56f);
        if (barTrackGo != null)
            barTrackGo.SetActive(showBar);
        if (showBar && barFillRt != null && barFillImg != null)
        {
            barFillRt.anchorMax = new Vector2(Mathf.Clamp(barFill, 0.03f, 1f), 1f);
            barFillImg.color = barCol;
        }
    }

    private void HideBannerImmediate()
    {
        if (bannerGroup != null) bannerGroup.alpha = 0f;
    }

    private static TextMeshProUGUI CreateBannerText(Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: true);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  AUDIO PROSEDURAL TEROMPET PERANG, GENDERANG DARURAT & FANFARE KEMENANGAN
    // ═══════════════════════════════════════════════════════════════════════════
    private void PlayFxClip(AudioClip clip, float volume)
    {
        if (clip == null) return;
        if (fxAudioSource == null)
        {
            fxAudioSource = gameObject.AddComponent<AudioSource>();
            fxAudioSource.spatialBlend = 0f;
            fxAudioSource.playOnAwake = false;
        }
        fxAudioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private AudioClip GetOrCreateWarHornClip()
    {
        if (warHornClip != null) return warHornClip;
        const int sr = 22050;
        float dur = 1.65f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float env = Mathf.Sin(Mathf.Min(1f, u / 0.14f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, u - 0.55f) * 3.8f);
            float f = Mathf.Lerp(118f, 142f, Mathf.SmoothStep(0f, 0.25f, u)) - u * 8f;
            float brass = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.30f
                        + Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.15f;
            float drum = (u < 0.15f || (u > 0.32f && u < 0.47f))
                ? Mathf.Sin(2f * Mathf.PI * 64f * t) * Mathf.Exp(-((u % 0.32f) * 18f)) * 0.45f
                : 0f;
            buf[i] = Mathf.Clamp((brass * env + drum) * 0.72f, -0.95f, 0.95f);
        }
        warHornClip = AudioClip.Create("Eldara_GoblinWarHorn", n, 1, sr, false);
        warHornClip.SetData(buf, 0);
        return warHornClip;
    }

    private AudioClip GetOrCreateAlarmDrumClip()
    {
        if (alarmDrumClip != null) return alarmDrumClip;
        const int sr = 22050;
        float dur = 0.85f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float bell = (Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 785f * t) * 0.30f) * Mathf.Exp(-u * 4.5f);
            float drum = Mathf.Sin(2f * Mathf.PI * 82f * t) * Mathf.Exp(-u * 9f) * 0.50f;
            buf[i] = Mathf.Clamp((bell + drum) * 0.68f, -0.95f, 0.95f);
        }
        alarmDrumClip = AudioClip.Create("Eldara_GuardAlarm", n, 1, sr, false);
        alarmDrumClip.SetData(buf, 0);
        return alarmDrumClip;
    }

    private AudioClip GetOrCreateVictoryFanfareClip()
    {
        if (victoryFanfareClip != null) return victoryFanfareClip;
        const int sr = 22050;
        float dur = 1.45f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            int idx = Mathf.Clamp(Mathf.FloorToInt(u * 4f), 0, 3);
            float localU = (u * 4f) - idx;
            float env = Mathf.Sin(Mathf.Min(1f, localU / 0.1f) * Mathf.PI * 0.5f) * Mathf.Exp(-localU * 2.2f);
            float freq = notes[idx];
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.25f;
            buf[i] = Mathf.Clamp(tone * env * 0.65f, -0.95f, 0.95f);
        }
        victoryFanfareClip = AudioClip.Create("Eldara_RaidVictory", n, 1, sr, false);
        victoryFanfareClip.SetData(buf, 0);
        return victoryFanfareClip;
    }
}

/// <summary>
/// Komponen perilaku NPC Penjaga Terluka (`Praka Raka`) untuk adegan Hari ke-5/6 & Hari ke-8:
/// - Berjalan terpincang-pincang menuju Alun-Alun Desa / Ki Wira saat kembali dari patroli perbatasan.
/// - Memicu dialog laporan penyerangan otomatis saat mendekati Ki Wira atau saat diajak bicara [E].
/// </summary>
public class InjuredGuardActor : Interactable
{
    private EldaraGoblinRaidDirector director;
    private Vector3 destination;
    private bool isLimpingBack;
    private float limpPhase;
    private float limpElapsed;
    private float fxTimer;
    private Transform playerTr;
    private bool isHumanoidRig;
    private Transform spineTr;
    private Transform chestTr;
    private Transform leftLegTr;
    private Transform rightLegTr;
    private Transform leftArmTr;
    private Transform rightArmTr;

    public void Initialize(EldaraGoblinRaidDirector dir)
    {
        director = dir;
        prompt = "Tekan E untuk memeriksa keadaan Praka Raka";
        CacheRigParts();
    }

    private void CacheRigParts()
    {
        Transform bSpine = FindPart("B-spine");
        if (bSpine != null)
        {
            isHumanoidRig = true;
            spineTr    = bSpine;
            chestTr    = FindPart("B-chest");
            leftLegTr  = FindPart("B-thigh.L");
            rightLegTr = FindPart("B-thigh.R");
            leftArmTr  = FindPart("B-upperArm.L");
            rightArmTr = FindPart("B-upperArm.R");
        }
        else
        {
            isHumanoidRig = false;
            chestTr    = FindPart("Torso") ?? transform.Find("Visual");
            leftLegTr  = FindPart("LeftLeg")  ?? FindPart("Kaki_Kiri");
            rightLegTr = FindPart("RightLeg") ?? FindPart("Kaki_Kanan");
            leftArmTr  = FindPart("LeftArm")  ?? FindPart("Lengan_Kiri");
            rightArmTr = FindPart("RightArm") ?? FindPart("Lengan_Kanan");
        }
    }

    private Transform FindPart(string name)
    {
        var all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (string.Equals(all[i].name, name, StringComparison.OrdinalIgnoreCase))
                return all[i];
        }
        return null;
    }

    public void BeginWoundedReturn(Vector3 targetPos)
    {
        destination = targetPos;
        isLimpingBack = true;
        limpElapsed = 0f;
        prompt = "Tekan E untuk menolong Praka Raka (Terluka!)";
    }

    public void SetRestingAfterReport()
    {
        isLimpingBack = false;
        prompt = "Tekan E untuk berbicara dengan Praka Raka";
    }

    private void Update()
    {
        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (isLimpingBack)
        {
            limpElapsed += dt;
            Vector3 goal = playerTr != null && Vector3.Distance(playerTr.position, transform.position) <= 85f
                ? playerTr.position
                : destination;

            Vector3 toGoal = goal - transform.position;
            toGoal.y = 0f;
            float dist = toGoal.magnitude;

            if (dist <= 2.75f || limpElapsed >= 6.5f)
            {
                isLimpingBack = false;
                if (director != null) director.OnWoundedGuardReachedReportTrigger();
                return;
            }

            Vector3 dir = toGoal / dist;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 6f);
            float limpSpeed = 3.15f * (0.68f + 0.32f * Mathf.Abs(Mathf.Sin(limpPhase)));
            Vector3 nextPos = transform.position + dir * (limpSpeed * dt);
            nextPos.y = EldaraGoblinRaidDirector.SampleSafeGroundY(nextPos.x, nextPos.z);
            transform.position = nextPos;

            limpPhase += dt * 4.6f;

            fxTimer -= dt;
            if (fxTimer <= 0f)
            {
                fxTimer = 0.45f;
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.15f,
                    new Color(0.85f, 0.16f, 0.16f), new Color(0.55f, 0.35f, 0.25f), 4, 1.3f, 0.05f, 0.8f);
            }
        }
        else if (playerTr != null)
        {
            Vector3 look = playerTr.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.04f && look.sqrMagnitude < 100f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), dt * 4f);
        }
    }

    private void LateUpdate()
    {
        if (isHumanoidRig)
        {
            Vector3 rAxis = transform.right;
            Vector3 fAxis = transform.forward;

            if (isLimpingBack)
            {
                float s = Mathf.Sin(limpPhase);
                if (spineTr != null)
                {
                    spineTr.rotation = Quaternion.AngleAxis(14f, rAxis) * spineTr.rotation;
                    spineTr.rotation = Quaternion.AngleAxis(s * 6f, fAxis) * spineTr.rotation;
                }
                if (leftLegTr != null)  leftLegTr.rotation  = Quaternion.AngleAxis(-s * 26f, rAxis) * leftLegTr.rotation;
                if (rightLegTr != null) rightLegTr.rotation = Quaternion.AngleAxis( s * 13f, rAxis) * rightLegTr.rotation;
                if (leftArmTr != null)  leftArmTr.rotation  = Quaternion.AngleAxis(-34f, rAxis) * leftArmTr.rotation;
                if (rightArmTr != null) rightArmTr.rotation = Quaternion.AngleAxis(-14f + s * 10f, rAxis) * rightArmTr.rotation;
            }
            else if (director != null && !director.Day8InvasionResolved)
            {
                // Masih agak membungkuk menahan nyeri luka setelah melapor
                if (spineTr != null) spineTr.rotation = Quaternion.AngleAxis(7f, rAxis) * spineTr.rotation;
            }
        }
        else if (isLimpingBack)
        {
            float stride = Mathf.Sin(limpPhase);
            if (leftLegTr != null)  leftLegTr.localRotation  = Quaternion.Euler( stride * 24f, 0f, 0f);
            if (rightLegTr != null) rightLegTr.localRotation = Quaternion.Euler(-stride * 12f, 0f, 0f);
            if (chestTr != null)    chestTr.localRotation    = Quaternion.Euler(14f, 0f, stride * 7f);
            if (leftArmTr != null)  leftArmTr.localRotation  = Quaternion.Euler(-38f, 18f, 12f);
            if (rightArmTr != null) rightArmTr.localRotation = Quaternion.Euler(-16f + stride * 12f, 0f, 0f);
        }
    }

    public override void Interact(PlayerController player)
    {
        if (director == null) return;
        if (!director.Day5GuardReported)
        {
            director.PlayDay5GuardReportDialogue();
            return;
        }

        if (DialogueManager.Instance == null || DialogueManager.Instance.IsActive) return;

        if (director != null) director.FrameCutsceneOnGuard(true);

        int curDay = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 5;
        string msg;
        if (director.Day8InvasionResolved)
            msg = "Terima kasih, Ki Wira! Berkatmu pasukan Goblin berhasil kita pukul mundur dari Desa Eldara!";
        else if (curDay >= 8)
            msg = "Hari ke-8 sudah tiba, Ki Wira! Tetap siaga di Alun-Alun — pasukan Goblin bisa menyerbu kapan saja menjelang malam!";
        else
            msg = $"Lukaku mulai membaik berkat ramuan tabib, tapi tetap waspada! Serangan Goblin diperkirakan tiba pada Hari ke-8 ({Mathf.Max(1, 8 - curDay)} hari lagi).";

        var dlg = ScriptableObject.CreateInstance<DialogueData>();
        dlg.musicMood = DialogueData.MusicMood.VillageWarning;
        dlg.lines = new[]
        {
            new DialogueData.Line
            {
                speaker = "Praka Raka (Penjaga Desa)",
                text = msg
            }
        };
        DialogueManager.Instance.Play(dlg, () =>
        {
            Destroy(dlg);
            if (CameraRig.Instance != null) CameraRig.Instance.ClearCutsceneCamera();
        });
    }
}
