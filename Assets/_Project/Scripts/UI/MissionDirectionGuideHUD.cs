using System;
using System.Collections.Generic;
using Eldara;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Sistem Petunjuk Arah &amp; Panduan Penyelesaian Misi (100% Aditif / Non-Invasif):
/// - Tidak mengubah scene, script, maupun konten game yang sudah ada.
/// - Otomatis mendeteksi progres seluruh misi &amp; Relic di semua level (Desa Eldara, Gurun,
///   Rimba, Sakura, Taman Pucat, Benteng Goblin, Rawa Purba, Samudra, serta Kuil Agung).
/// - Menampilkan:
///   1. Panel Kompas Misi ringkas di sisi kiri layar (tepat di bawah ClockUI) berisi panah arah
///      kompas real-time, jarak, arah mata angin, beda ketinggian (Naik/Turun), dan langkah penyelesaian.
///   2. Penanda arah mengambang di layar (On-Screen Directional Indicator) yang menuntun langsung ke
///      posisi target misi 3D (menempel di tepi layar jika target di luar pandangan kamera).
/// - Pintasan: [G] Ganti Misi yang diikuti, [H] Sembunyikan / Tampilkan Petunjuk Arah.
/// </summary>
public class MissionDirectionGuideHUD : MonoBehaviour
{
    public static MissionDirectionGuideHUD Instance { get; private set; }
    public static bool IsJournalOpen => Instance != null && Instance.isExpanded;

    private struct MissionTarget
    {
        public string id;
        public string categoryTag;
        public string title;
        public string instruction;
        public Vector3 worldPos;
        public bool hasVerticalHint;
        public Color accentColor;
    }

    private const string PrefGuideVisible = "eldara_mission_guide_visible";

    private readonly List<MissionTarget> missions = new List<MissionTarget>(12);
    private string selectedMissionId;
    private int selectedMissionIndex;
    private bool isGuideVisible = true;
    private bool isExpanded = false;
    private float nextRefreshTime;

    private Transform playerTr;

    // UI Canvas & Panel Kiri (di bawah ClockUI)
    private GameObject canvasGo;
    private CanvasGroup rootGroup;
    private RectTransform cardRt;
    private Image cardBgImg;
    private Image badgeBgImg;
    private TextMeshProUGUI badgeText;
    private TextMeshProUGUI counterText;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI directionLineText;
    private TextMeshProUGUI instructionText;
    private TextMeshProUGUI hotkeyHintText;
    private RectTransform compassArrowRt;
    private Image compassArrowImg;
    private Image compassRingImg;

    // Panel Jurnal Misi Diperbesar (Modal Klik / Tombol J)
    private GameObject modalBackdropGo;
    private Transform modalListContent;
    private TextMeshProUGUI modalHeaderCountText;
    private Image modalDetailBadgeBg;
    private TextMeshProUGUI modalDetailBadgeText;
    private TextMeshProUGUI modalDetailTitleText;
    private TextMeshProUGUI modalDetailCoordText;
    private TextMeshProUGUI modalDetailDescText;
    private TextMeshProUGUI modalToggleGuideBtnText;
    private int lastModalListCount = -1;
    private string lastModalSelectedId = "";

    // Penanda Arah 3D / Tepi Layar (On-Screen Directional Marker)
    private GameObject markerGo;
    private RectTransform markerRt;
    private CanvasGroup markerGroup;
    private RectTransform markerArrowRt;
    private Image markerArrowImg;
    private Image markerDotImg;
    private TextMeshProUGUI markerLabelText;

    private static readonly string[] CardinalNames =
    {
        "Utara", "Timur Laut", "Timur", "Tenggara",
        "Selatan", "Barat Daya", "Barat", "Barat Laut"
    };

    private static readonly string[] AllRelicIds =
    {
        "relic_desert", "relic_jungle", "relic_sakura",
        "relic_pale", "relic_goblin", "relic_swamp", "relic_ocean"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        EnsureExists();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (Instance != null && Instance.canvasGo != null)
            {
                var cv = Instance.canvasGo.GetComponent<Canvas>();
                if (cv) cv.enabled = false;
                Instance.canvasGo.SetActive(false);
            }
            return;
        }

        var hud = EnsureExists();
        if (hud != null) hud.OnGameplaySceneReady();
    }

    public static MissionDirectionGuideHUD EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<MissionDirectionGuideHUD>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        var go = new GameObject("[MissionDirectionGuideHUD]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<MissionDirectionGuideHUD>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        isGuideVisible = PlayerPrefs.GetInt(PrefGuideVisible, 1) == 1;
        BuildUI();
        OnGameplaySceneReady();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnGameplaySceneReady()
    {
        playerTr = null;
        nextRefreshTime = 0f;
        if (canvasGo != null)
        {
            canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }
        RefreshMissions();
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;

        ResolvePlayer();
        HandleHotkeys();

        if (Time.unscaledTime >= nextRefreshTime)
        {
            nextRefreshTime = Time.unscaledTime + 0.55f;
            RefreshMissions();
        }

        UpdateCardPosition();
        UpdateHudVisibilityAndDirection();
    }

    private void ResolvePlayer()
    {
        if (playerTr != null) return;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) { playerTr = pc.transform; return; }
        var pObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (pObj != null) { playerTr = pObj.transform; return; }
        if (Camera.main != null) playerTr = Camera.main.transform;
    }

    private void HandleHotkeys()
    {
        if (EldaraSettingsPanelUI.IsRebindingKey) return;

        bool uiBlocked =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen ||
            EldaraCommandConsoleUI.IsAnyOpen;

        if (uiBlocked) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        bool mod = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
        if (mod) return;

        if (kb.jKey.wasPressedThisFrame)
        {
            SetJournalOpen(!isExpanded);
            return;
        }

        if (isExpanded && kb.escapeKey.wasPressedThisFrame)
        {
            SetJournalOpen(false);
            return;
        }

        if (isExpanded) return;

        if (kb.hKey.wasPressedThisFrame)
        {
            isGuideVisible = !isGuideVisible;
            PlayerPrefs.SetInt(PrefGuideVisible, isGuideVisible ? 1 : 0);
            PlayerPrefs.Save();
            InventoryUI.ShowToast(isGuideVisible
                ? "<color=#82E8FF>Petunjuk Arah Misi: AKTIF</color> ([G] ganti misi, [J] perbesar, [H] sembunyikan)"
                : "<color=#B8C6DC>Petunjuk Arah Misi disembunyikan.</color> Tekan [H] untuk menampilkan lagi.");
        }

        if (kb.gKey.wasPressedThisFrame && isGuideVisible && missions.Count > 0)
        {
            CycleMission(1);
        }
    }

    public void SetJournalOpen(bool open)
    {
        isExpanded = open;
        if (modalBackdropGo != null)
            modalBackdropGo.SetActive(open);

        if (open)
        {
            RefreshMissions();
            RebuildModalMissionList();
            RefreshModalDetailPanel();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            bool otherMenuOpen =
                (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
                (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
                (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
                (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
                EldaraWorldMapUI.IsFullMapOpen ||
                EldaraCommandConsoleUI.IsAnyOpen;
            if (!otherMenuOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }

    private void CycleMission(int delta)
    {
        if (missions.Count == 0) return;
        selectedMissionIndex = (selectedMissionIndex + delta + missions.Count) % missions.Count;
        selectedMissionId = missions[selectedMissionIndex].id;
        ApplyMissionTextToCard(missions[selectedMissionIndex]);
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  PENGUMPULAN MISI & TARGET ARAH SECARA DINAMIS (TANPA UBAH KONTEN GAME)
    // ═════════════════════════════════════════════════════════════════════════
    private void RefreshMissions()
    {
        missions.Clear();

        string sceneName = SceneManager.GetActiveScene().name;
        string wid = GetActiveWorldId();
        Vector3 playerPos = playerTr != null ? playerTr.position : Vector3.zero;

        bool isSample = sceneName.IndexOf("SampleScene", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isSwamp  = sceneName.IndexOf("Swamp", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isOcean  = sceneName.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) >= 0;

        if (isSwamp)
        {
            BuildSwampSceneMissions(wid);
        }
        else if (isOcean)
        {
            BuildOceanSceneMissions();
        }
        else if (isSample)
        {
            BuildSampleSceneMissions(wid, playerPos);
        }
        else
        {
            missions.Add(new MissionTarget
            {
                id = "explore_area",
                categoryTag = "EKSPLORASI",
                title = $"Jelajahi {sceneName}",
                instruction = "Ikuti penanda arah untuk menjelajahi area ini.",
                worldPos = Vector3.zero,
                hasVerticalHint = false,
                accentColor = new Color(0.45f, 0.88f, 1.00f)
            });
        }

        // Pertahankan misi yang sedang dipilih user jika masih ada di daftar
        int foundIdx = -1;
        if (!string.IsNullOrEmpty(selectedMissionId))
        {
            for (int i = 0; i < missions.Count; i++)
            {
                if (missions[i].id == selectedMissionId)
                {
                    foundIdx = i;
                    break;
                }
            }
        }

        selectedMissionIndex = foundIdx >= 0 ? foundIdx : 0;
        if (missions.Count > 0)
        {
            selectedMissionId = missions[selectedMissionIndex].id;
            ApplyMissionTextToCard(missions[selectedMissionIndex]);
        }
    }

    private void BuildSampleSceneMissions(string wid, Vector3 playerPos)
    {
        // =========================================================================
        // LEVEL 1 — DESA ELDARA (Misi 1: Persiapan, Peringatan Praka Raka, Raid Hari 8)
        // =========================================================================
        bool raidActive = EldaraGoblinRaidDirector.Instance != null && EldaraGoblinRaidDirector.Instance.IsRaidActive;
        bool raidResolved = EldaraGoblinRaidDirector.Instance != null && EldaraGoblinRaidDirector.Instance.Day8InvasionResolved;

        // 1A. Event Cerita Mendesak: Raid Goblin Hari ke-8
        if (raidActive)
        {
            Vector3 raidPos = ResolveNearestActiveRaiderPos(playerPos);
            missions.Add(new MissionTarget
            {
                id = "story_day8_raid",
                categoryTag = "LEVEL 1 • DARURAT",
                title = "Pertahankan Desa (Raid Hari 8)",
                instruction = "Kalahkan seluruh gelombang pasukan Goblin & Ravager yang menyerbu Alun-Alun Desa!",
                worldPos = raidPos,
                hasVerticalHint = false,
                accentColor = new Color(1.00f, 0.34f, 0.30f)
            });
        }

        // 1B. Event Cerita Mendesak: Praka Raka terluka (Hari ke-5/6)
        var injuredGuard = FindFirstObjectByType<InjuredGuardActor>();
        if (injuredGuard != null && injuredGuard.gameObject.activeInHierarchy)
        {
            missions.Add(new MissionTarget
            {
                id = "story_injured_guard",
                categoryTag = "LEVEL 1 • CERITA",
                title = "Laporan Penjaga Terluka",
                instruction = "Dekati Praka Raka dan tekan [E] untuk mendengar peringatan serangan Goblin.",
                worldPos = injuredGuard.transform.position + Vector3.up * 1.4f,
                hasVerticalHint = false,
                accentColor = new Color(1.00f, 0.72f, 0.28f)
            });
        }

        // 1C. Misi Level 1 — Panduan Awal Desa Eldara (selalu Misi 1 jika Raid Hari 8 belum selesai)
        if (!raidActive && !raidResolved)
        {
            missions.Add(new MissionTarget
            {
                id = "mission_village_hub",
                categoryTag = "LEVEL 1 • DESA",
                title = "Persiapan Desa Eldara",
                instruction = "Temui Kepala Desa Ki Ageng Wiradarma di Alun-Alun (0, 0), buat senjata [C], bertani & bersiap hadapi Raid Goblin Hari ke-8.",
                worldPos = new Vector3(0f, 1.5f, -6f),
                hasVerticalHint = false,
                accentColor = new Color(0.98f, 0.86f, 0.44f)
            });
        }

        // Quest aktif dari QuestManager (jika ada)
        if (QuestManager.Instance != null && QuestManager.Instance.Current != null)
        {
            var q = QuestManager.Instance.Current;
            string objText = string.IsNullOrWhiteSpace(q.description) ? q.title : q.description;
            if (q.objectives != null && q.objectives.Length > 0)
            {
                foreach (var o in q.objectives)
                {
                    if (o != null && o.current < o.requiredAmount)
                    {
                        objText = $"Target: {o.targetId} ({o.current}/{o.requiredAmount})";
                        break;
                    }
                }
            }
            missions.Add(new MissionTarget
            {
                id = "active_quest_" + q.questId,
                categoryTag = "QUEST AKTIF",
                title = q.title,
                instruction = objText,
                worldPos = new Vector3(0f, 1.5f, -6f),
                hasVerticalHint = false,
                accentColor = new Color(0.98f, 0.84f, 0.36f)
            });
        }

        // Jika pemain sedang membawa Relic yang belum dipasang -> arahkan ke Kuil Agung
        int placedRelics = CountPlacedGrandTempleRelics(wid);
        for (int i = 0; i < AllRelicIds.Length; i++)
        {
            string rId = AllRelicIds[i];
            if (Inventory.Instance != null && Inventory.Instance.Has(rId, 1) && !IsGrandTempleSlotPlaced(wid, rId))
            {
                Vector3 templePos = ResolveGrandTemplePos();
                missions.Add(new MissionTarget
                {
                    id = "place_carried_relic",
                    categoryTag = "KUIL AGUNG",
                    title = $"Pasang {GetRelicDisplayName(rId)} ({placedRelics}/7)",
                    instruction = "Pergi ke Kuil Agung (0, 380) utara Hutan Sakura & tekan [E] di pedestal Relic.",
                    worldPos = templePos,
                    hasVerticalHint = false,
                    accentColor = new Color(1.00f, 0.84f, 0.34f)
                });
                break;
            }
        }

        // 5. Misi Level 2 — Gurun Pasir (Relic Desert)
        if (!IsRelicCompleted(wid, "relic_desert", DesertTempleBasementRelic.IsBasementRelicCollected()))
        {
            Vector3 templePos = ResolveNamedOrFallback("Desert_Temple_HD", new Vector3(510f, 14f, -330f), 2.5f);
            if (!DesertTempleShaftSeal.IsSealOpened())
            {
                Vector3 trueRelicPos = ResolveNearestTrueDesertRelic(playerPos, templePos);
                int found = DesertTempleRelicShrine.CountTrueRelicsCollected();
                missions.Add(new MissionTarget
                {
                    id = "mission_desert",
                    categoryTag = "LEVEL 2 • GURUN",
                    title = $"Relic Gurun ({found}/3 Relik Emas)",
                    instruction = "Masuk Kuil Gurun -> Ambil 3 Relik cahaya Emas Murni (hindari 5 relik palsu) untuk membuka segel.",
                    worldPos = trueRelicPos,
                    hasVerticalHint = true,
                    accentColor = new Color(1.00f, 0.78f, 0.22f)
                });
            }
            else
            {
                var basementRelic = FindFirstObjectByType<DesertTempleBasementRelic>();
                Vector3 target = basementRelic != null ? basementRelic.transform.position + Vector3.up * 0.8f : templePos + Vector3.down * 8f;
                missions.Add(new MissionTarget
                {
                    id = "mission_desert",
                    categoryTag = "LEVEL 2 • GURUN",
                    title = "Relic Gurun (Ruang Bawah Tanah)",
                    instruction = "Segel terbuka! Turun tangga spiral di tengah kuil -> Kalahkan Firaun & tekan [E] ambil Relic.",
                    worldPos = target,
                    hasVerticalHint = true,
                    accentColor = new Color(1.00f, 0.78f, 0.22f)
                });
            }
        }

        // 6. Misi Level 3 — Hutan Rimba (Relic Rimba)
        if (!IsRelicCompleted(wid, "relic_jungle", PlayerPrefs.GetInt($"Eldara_JungleShrineRelic_{wid}_Collected", 0) == 1))
        {
            Vector3 junglePos = ResolveNamedOrFallback(JungleBattleTowerDungeon.RootName,
                new Vector3(JungleBattleTowerDungeon.TowerPosXZ.x, 8f, JungleBattleTowerDungeon.TowerPosXZ.y), 2.2f);
            missions.Add(new MissionTarget
            {
                id = "mission_jungle",
                categoryTag = "LEVEL 3 • RIMBA",
                title = "Kuil & Relic Rimba",
                instruction = "Menuju Kuil Rimba -> Kalahkan 4 Penjaga penyergapan (Ambush) -> Tekan [E] ambil Relic Rimba.",
                worldPos = junglePos,
                hasVerticalHint = true,
                accentColor = new Color(0.32f, 0.94f, 0.46f)
            });
        }

        // 7. Misi Level 4 — Hutan Sakura (Relic Sakura)
        if (!IsRelicCompleted(wid, "relic_sakura", PlayerPrefs.GetInt($"Eldara_RelicSakura_{wid}_Collected", 0) == 1))
        {
            Vector3 sakuraPos = ResolveNamedOrFallback(CherryRelicShrineBuilder.RootName,
                new Vector3(CherryRelicShrineBuilder.ShrinePosXZ.x, 12f, CherryRelicShrineBuilder.ShrinePosXZ.y), 2.4f);
            missions.Add(new MissionTarget
            {
                id = "mission_sakura",
                categoryTag = "LEVEL 4 • SAKURA",
                title = "Kuil & Relic Sakura",
                instruction = "Ikuti pilar cahaya pink ke Kuil Sakura -> Kalahkan Ronin Sakura -> Tekan [E] ambil Relic.",
                worldPos = sakuraPos,
                hasVerticalHint = true,
                accentColor = new Color(1.00f, 0.56f, 0.82f)
            });
        }

        // 8. Misi Level 5 — Taman Pucat (Relic Taman Pucat)
        if (!IsRelicCompleted(wid, "relic_pale", PlayerPrefs.GetInt($"Eldara_RelicPale_{wid}_Collected", 0) == 1))
        {
            PaleCreakingHeart greatHeart = FindActivePaleGreatHeart();
            if (greatHeart != null)
            {
                missions.Add(new MissionTarget
                {
                    id = "mission_pale",
                    categoryTag = "LEVEL 5 • PUCAT",
                    title = "Taman Pucat: Hancurkan Jantung Inti",
                    instruction = "Tatap Penjaga Akar agar membeku -> Tahan Klik Kiri (Kapak) tebang Jantung Inti oranye di Pohon Induk!",
                    worldPos = greatHeart.GetHeartWorldPos(),
                    hasVerticalHint = true,
                    accentColor = new Color(1.00f, 0.58f, 0.22f)
                });
            }
            else
            {
                var palePickup = FindFirstObjectByType<PaleRelicPickup>();
                Vector3 palePos = palePickup != null
                    ? palePickup.transform.position
                    : ResolveNamedOrFallback("Pale_GreatTree_HD",
                        new Vector3(PaleGardenEldaraUpgrader.GreatTreePosXZ.x, 8f, PaleGardenEldaraUpgrader.GreatTreePosXZ.y), 2.0f);
                missions.Add(new MissionTarget
                {
                    id = "mission_pale",
                    categoryTag = "LEVEL 5 • PUCAT",
                    title = "Ambil Relic Taman Pucat",
                    instruction = "Segel terbuka! Kalahkan Monster Akar di sekitar Pohon Induk & tekan [E] ambil Relic.",
                    worldPos = palePos,
                    hasVerticalHint = true,
                    accentColor = new Color(1.00f, 0.58f, 0.22f)
                });
            }
        }

        // 9. Misi Level 6 — Benteng Goblin (Raja Goblin + Relic Goblin)
        bool kingDefeated = GoblinWildAI.IsGoblinKingDefeated();
        bool goblinRelicCollected = PlayerPrefs.GetInt($"Eldara_GoblinBiomeRelic_{wid}_Collected", 0) == 1;
        if (!kingDefeated)
        {
            Vector3 kingPos = ResolveGoblinKingPos();
            missions.Add(new MissionTarget
            {
                id = "mission_goblin_king",
                categoryTag = "LEVEL 6 • GOBLIN",
                title = "Kalahkan Boss Raja Goblin",
                instruction = "Serbu Benteng Goblin (-360, -660) & kalahkan Raja Goblin untuk membuka segel Portal Rawa.",
                worldPos = kingPos,
                hasVerticalHint = false,
                accentColor = new Color(0.94f, 0.28f, 0.86f)
            });
        }
        else if (!IsRelicCompleted(wid, "relic_goblin", goblinRelicCollected))
        {
            var wanderer = FindFirstObjectByType<GoblinRelicWanderer>();
            Vector3 relPos = wanderer != null ? wanderer.transform.position : new Vector3(-360f, 4f, -605f);
            missions.Add(new MissionTarget
            {
                id = "mission_goblin_relic",
                categoryTag = "LEVEL 6 • GOBLIN",
                title = "Ambil Relic Goblin",
                instruction = "Kejar kristal Relic Goblin yang melayang di sekitar Benteng Goblin & tekan [E].",
                worldPos = relPos,
                hasVerticalHint = true,
                accentColor = new Color(0.94f, 0.28f, 0.86f)
            });
        }

        // 10. Misi Level 7 — Portal Rawa Purba (SwampBiome)
        bool swampRelicCollected = PlayerPrefs.GetInt($"Eldara_SwampSanctuaryRelic_{wid}_Collected", 0) == 1;
        if (!IsRelicCompleted(wid, "relic_swamp", swampRelicCollected))
        {
            if (!kingDefeated)
            {
                missions.Add(new MissionTarget
                {
                    id = "mission_swamp_locked",
                    categoryTag = "LEVEL 7 • RAWA",
                    title = "Buka Segel Portal Rawa",
                    instruction = "Portal Rawa masih terkunci! Kalahkan Raja Goblin di Benteng Goblin terlebih dahulu.",
                    worldPos = ResolveGoblinKingPos(),
                    hasVerticalHint = false,
                    accentColor = new Color(0.22f, 0.94f, 0.78f)
                });
            }
            else
            {
                Vector3 portalPos = ResolvePortalToScene("SwampBiome", new Vector3(-360f, 3f, -605f));
                missions.Add(new MissionTarget
                {
                    id = "mission_swamp_portal",
                    categoryTag = "LEVEL 7 • RAWA",
                    title = "Masuki Portal Rawa Purba",
                    instruction = "Segel terbuka! Masuk ke Portal Rawa untuk menuju scene SwampBiome dan mengambil Relic Rawa.",
                    worldPos = portalPos,
                    hasVerticalHint = true,
                    accentColor = new Color(0.22f, 0.94f, 0.78f)
                });
            }
        }

        // 11. Misi Level 8 — Samudra & Boss Kraken
        bool oceanRelicCollected = PlayerPrefs.GetInt($"Eldara_RelicOcean_{wid}_Collected", 0) == 1;
        if (!IsRelicCompleted(wid, "relic_ocean", oceanRelicCollected))
        {
            var oceanPickup = FindFirstObjectByType<OceanRelicPickup>();
            Vector3 ruinsPos = oceanPickup != null
                ? oceanPickup.transform.position
                : ResolveNamedOrFallback("Ocean_PrismarineRuins_HD",
                    new Vector3(OceanBiomeEldaraUpgrader.RuinsPosXZ.x, -4f, OceanBiomeEldaraUpgrader.RuinsPosXZ.y), 6f);
            missions.Add(new MissionTarget
            {
                id = "mission_ocean_relic",
                categoryTag = "LEVEL 8 • LAUT",
                title = "Reruntuhan & Relic Samudra",
                instruction = "Berenang & menyelam ke Reruntuhan Prismarin (tahan Spasi bernapas) -> Tekan [E] ambil Relic.",
                worldPos = ruinsPos,
                hasVerticalHint = true,
                accentColor = new Color(0.22f, 0.90f, 1.00f)
            });
        }

        if (OceanKrakenBossAI.ActiveBoss != null && !OceanKrakenBossAI.ActiveBoss.IsMobDead)
        {
            missions.Add(new MissionTarget
            {
                id = "mission_ocean_kraken",
                categoryTag = "LEVEL 8 • BOSS",
                title = "Kalahkan Kraken Samudra",
                instruction = "Tantang Kraken 8 Tentakel di palung laut barat (gunakan Panah/Pedang & waspadai Fase 2).",
                worldPos = OceanKrakenBossAI.ActiveBoss.transform.position + Vector3.up * 2f,
                hasVerticalHint = true,
                accentColor = new Color(1.00f, 0.42f, 0.38f)
            });
        }

        // 12. Misi Akhir — Kuil Agung Relic Eldara
        Vector3 grandTemplePos = ResolveGrandTemplePos();
        if (placedRelics < 7)
        {
            missions.Add(new MissionTarget
            {
                id = "mission_grand_temple",
                categoryTag = "MISI AKHIR • KUIL AGUNG",
                title = $"Kuil Agung Eldara ({placedRelics}/7 Relic)",
                instruction = "Kumpulkan 7 Relic Bioma lalu pasang di pedestal Kuil Agung (0, 380) untuk bangkitkan 5 Portal Agung.",
                worldPos = grandTemplePos,
                hasVerticalHint = false,
                accentColor = new Color(0.96f, 0.82f, 0.40f)
            });
        }
        else
        {
            missions.Add(new MissionTarget
            {
                id = "mission_grand_temple_done",
                categoryTag = "SELESAI ✓",
                title = "7/7 Relic Agung Eldara Aktif!",
                instruction = "Relic Agung & 5 Portal Agung telah bangkit di Kuil Agung (0, 380). Jelajahi dunia bebas!",
                worldPos = grandTemplePos,
                hasVerticalHint = false,
                accentColor = new Color(0.38f, 0.96f, 0.62f)
            });
        }
    }

    private void BuildSwampSceneMissions(string wid)
    {
        bool swampRelicCollected = PlayerPrefs.GetInt($"Eldara_SwampSanctuaryRelic_{wid}_Collected", 0) == 1;
        if (!swampRelicCollected)
        {
            var altarPickup = FindFirstObjectByType<SwampRelicAltarPickup>();
            Vector3 sancPos = altarPickup != null
                ? altarPickup.transform.position
                : ResolveNamedOrFallback("Swamp_RelicSanctuary_HD",
                    new Vector3(SwampRelicSanctuaryBuilder.SanctuaryPosXZ.x, 2.5f, SwampRelicSanctuaryBuilder.SanctuaryPosXZ.y), 2.0f);

            missions.Add(new MissionTarget
            {
                id = "swamp_get_relic",
                categoryTag = "LEVEL 7 • RAWA",
                title = "Kuil & Relic Rawa Purba",
                instruction = "Ikuti 6 Tugu Lentera menembus kabut -> Kalahkan penjaga katedral -> Tekan [E] ambil Relic Rawa.",
                worldPos = sancPos,
                hasVerticalHint = true,
                accentColor = new Color(0.22f, 0.96f, 0.80f)
            });
        }

        Vector3 returnPortalPos = ResolvePortalToScene("SampleScene", new Vector3(-2f, 2f, 12.5f));
        missions.Add(new MissionTarget
        {
            id = "swamp_return_portal",
            categoryTag = swampRelicCollected ? "SELESAI • PULANG" : "PORTAL KEMBALI",
            title = "Portal Kembali ke Desa Eldara",
            instruction = swampRelicCollected
                ? "Relic Rawa sudah didapat! Masuki Portal Kembali untuk memasangnya di Kuil Agung."
                : "Gunakan portal ini kapan saja untuk kembali ke Desa Eldara.",
            worldPos = returnPortalPos,
            hasVerticalHint = true,
            accentColor = swampRelicCollected ? new Color(0.38f, 0.96f, 0.62f) : new Color(0.76f, 0.54f, 1.00f)
        });
    }

    private void BuildOceanSceneMissions()
    {
        Vector3 ruinsPos = ResolveNamedOrFallback("Reruntuhan Samudra", new Vector3(0f, -8f, 0f), 2f);
        missions.Add(new MissionTarget
        {
            id = "oceanworld_explore",
            categoryTag = "EKSPLORASI LAUT",
            title = "Jelajahi Palung & Reruntuhan Samudra",
            instruction = "Gunakan WASD untuk berenang/terbang, E/Q naik-turun, dan Shift untuk cepat.",
            worldPos = ruinsPos,
            hasVerticalHint = true,
            accentColor = new Color(0.22f, 0.90f, 1.00f)
        });
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  PENCARIAN POSISI TARGET AKURAT DI SCENE
    // ═════════════════════════════════════════════════════════════════════════
    private Vector3 ResolveNearestActiveRaiderPos(Vector3 playerPos)
    {
        var raiders = EldaraGoblinRaidDirector.Instance.ActiveRaiders;
        float bestSqr = float.MaxValue;
        Vector3 best = new Vector3(0f, 1.5f, -6f);
        for (int i = 0; i < raiders.Count; i++)
        {
            var g = raiders[i];
            if (g == null || g.IsMobDead) continue;
            float sqr = (g.transform.position - playerPos).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = g.transform.position + Vector3.up * 1.5f;
            }
        }
        return best;
    }

    private Vector3 ResolveNearestTrueDesertRelic(Vector3 playerPos, Vector3 fallbackTemplePos)
    {
        if ((playerPos - fallbackTemplePos).sqrMagnitude > 38f * 38f)
            return fallbackTemplePos;

        var shrines = FindObjectsByType<DesertTempleRelicShrine>(FindObjectsSortMode.None);
        float bestSqr = float.MaxValue;
        Vector3 best = fallbackTemplePos;
        bool foundAny = false;
        for (int i = 0; i < shrines.Length; i++)
        {
            var s = shrines[i];
            if (s == null || !s.isTrueRelic) continue;
            if (DesertTempleRelicShrine.IsTrueRelicCollected(s.shrineIndex)) continue;
            float sqr = (s.transform.position - playerPos).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = s.transform.position + Vector3.up * 1.8f;
                foundAny = true;
            }
        }
        return foundAny ? best : fallbackTemplePos;
    }

    private PaleCreakingHeart FindActivePaleGreatHeart()
    {
        var hearts = FindObjectsByType<PaleCreakingHeart>(FindObjectsSortMode.None);
        for (int i = 0; i < hearts.Length; i++)
        {
            var h = hearts[i];
            if (h != null && h.isGreatHeart && !h.IsDestroyed)
                return h;
        }
        return null;
    }

    private Vector3 ResolveGoblinKingPos()
    {
        var goblins = FindObjectsByType<GoblinWildAI>(FindObjectsSortMode.None);
        for (int i = 0; i < goblins.Length; i++)
        {
            var g = goblins[i];
            if (g != null && g.role == GoblinRole.King && !g.IsMobDead)
                return g.transform.position + Vector3.up * 2.0f;
        }
        var oldBoss = FindFirstObjectByType<RajaGoblinBoss>();
        if (oldBoss != null && !oldBoss.IsMobDead)
            return oldBoss.transform.position + Vector3.up * 2.0f;

        return new Vector3(-360f, SampleGroundFallback(-360f, -660f, 5f) + 2f, -660f);
    }

    private Vector3 ResolvePortalToScene(string targetScene, Vector3 fallback)
    {
        var portals = FindObjectsByType<PortalGate>(FindObjectsSortMode.None);
        for (int i = 0; i < portals.Length; i++)
        {
            var p = portals[i];
            if (p != null && p.gameObject.activeInHierarchy &&
                !string.IsNullOrEmpty(p.targetSceneName) &&
                p.targetSceneName.IndexOf(targetScene, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return p.transform.position + Vector3.up * 1.8f;
            }
        }
        return fallback;
    }

    private Vector3 ResolveGrandTemplePos()
    {
        return ResolveNamedOrFallback(
            GrandBiomeRelicTempleBuilder.RootName,
            new Vector3(GrandBiomeRelicTempleBuilder.TemplePosXZ.x,
                SampleGroundFallback(GrandBiomeRelicTempleBuilder.TemplePosXZ.x, GrandBiomeRelicTempleBuilder.TemplePosXZ.y, 6f),
                GrandBiomeRelicTempleBuilder.TemplePosXZ.y),
            3.0f);
    }

    private static Vector3 ResolveNamedOrFallback(string goName, Vector3 fallback, float yOffset)
    {
        var go = GameObject.Find(goName);
        if (go != null) return go.transform.position + Vector3.up * yOffset;
        return fallback + Vector3.up * yOffset;
    }

    private static float SampleGroundFallback(float x, float z, float defaultY)
    {
        if (SceneManager.GetActiveScene().name.Contains("SampleScene"))
        {
            SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float gy, out _);
            return gy;
        }
        return defaultY;
    }

    private static string GetActiveWorldId()
    {
        return EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id
            : "default";
    }

    private static bool IsGrandTempleSlotPlaced(string wid, string itemId)
    {
        return PlayerPrefs.GetInt($"Eldara_GrandTemple_{wid}_{itemId}", 0) == 1;
    }

    private static int CountPlacedGrandTempleRelics(string wid)
    {
        int c = 0;
        for (int i = 0; i < AllRelicIds.Length; i++)
            if (IsGrandTempleSlotPlaced(wid, AllRelicIds[i])) c++;
        return c;
    }

    private static bool IsRelicCompleted(string wid, string itemId, bool pickedUpPref)
    {
        if (pickedUpPref) return true;
        if (IsGrandTempleSlotPlaced(wid, itemId)) return true;
        if (Inventory.Instance != null && Inventory.Instance.Has(itemId, 1)) return true;
        return false;
    }

    private static string GetRelicDisplayName(string id) => id switch
    {
        "relic_desert" => "Relic Desert",
        "relic_jungle" => "Relic Rimba",
        "relic_sakura" => "Relic Sakura",
        "relic_pale"   => "Relic Taman Pucat",
        "relic_goblin" => "Relic Goblin",
        "relic_swamp"  => "Relic Rawa",
        "relic_ocean"  => "Relic Samudra",
        _              => "Relic Bioma"
    };

    // ═════════════════════════════════════════════════════════════════════════
    //  PEMBARUAN VISUAL HUD & PENANDA ARAH 3D REAL-TIME
    // ═════════════════════════════════════════════════════════════════════════
    private void UpdateCardPosition()
    {
        if (cardRt == null) return;
        // Letakkan rapi tepat di bawah ClockUI (tinggi ClockUI = 80px, jarak = 12px)
        float targetY = -(CoordinatesHUD.GetBottomEdgeFromTop() + 92f);
        if (Mathf.Abs(cardRt.anchoredPosition.y - targetY) > 0.5f)
            cardRt.anchoredPosition = new Vector2(22f, targetY);
    }

    private void UpdateHudVisibilityAndDirection()
    {
        if (rootGroup == null) return;

        bool hiddenByMenu =
            EldaraVideoSettings.HideHud ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen ||
            EldaraCommandConsoleUI.IsAnyOpen;

        bool show = isGuideVisible && !hiddenByMenu && missions.Count > 0;
        float targetAlpha = show ? EldaraVideoSettings.EffectiveHudAlpha : 0f;
        rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 11f);
        bool active = rootGroup.alpha > 0.02f;
        rootGroup.blocksRaycasts = active;
        rootGroup.interactable = active;

        if (!active || missions.Count == 0)
        {
            if (markerGo != null && markerGo.activeSelf) markerGo.SetActive(false);
            return;
        }

        var current = missions[Mathf.Clamp(selectedMissionIndex, 0, missions.Count - 1)];
        Vector3 pPos = playerTr != null ? playerTr.position : Vector3.zero;
        Vector3 delta = current.worldPos - pPos;
        Vector2 flatDelta = new Vector2(delta.x, delta.z);
        float distHoriz = flatDelta.magnitude;
        float dist3D = delta.magnitude;

        // Sudut kompas target terhadap Utara (+Z) searah jarum jam
        float worldAngleDeg = Mathf.Atan2(flatDelta.x, flatDelta.y) * Mathf.Rad2Deg;
        float camYaw = CameraRig.Instance != null
            ? CameraRig.Instance.AimYaw
            : (Camera.main != null ? Camera.main.transform.eulerAngles.y : (playerTr != null ? playerTr.eulerAngles.y : 0f));

        float relAngleDeg = Mathf.DeltaAngle(camYaw, worldAngleDeg);
        if (compassArrowRt != null)
            compassArrowRt.localRotation = Quaternion.Euler(0f, 0f, -relAngleDeg);

        string cardinal = GetCardinalName(worldAngleDeg);
        string turnCue = GetRelativeTurnCue(relAngleDeg);
        string vertCue = "";
        if (current.hasVerticalHint && Mathf.Abs(delta.y) >= 4.5f)
            vertCue = delta.y > 0f ? "  •  <color=#8AF0FF>Naik ↑</color>" : "  •  <color=#8AF0FF>Turun ↓</color>";

        if (directionLineText != null)
        {
            directionLineText.text =
                $"<color=#FFE184>{Mathf.RoundToInt(distHoriz)} m</color> ke <color=#FFFFFF>{cardinal}</color>  ({turnCue}){vertCue}";
        }

        if (isExpanded)
        {
            if (lastModalListCount != missions.Count || lastModalSelectedId != selectedMissionId)
                RebuildModalMissionList();
            RefreshModalDetailPanel();
        }

        UpdateOnScreenMarker(current, dist3D);
    }

    private void UpdateOnScreenMarker(MissionTarget target, float dist3D)
    {
        if (markerGo == null || markerRt == null || markerGroup == null) return;
        Camera cam = Camera.main;
        if (cam == null)
        {
            if (markerGo.activeSelf) markerGo.SetActive(false);
            return;
        }

        if (!markerGo.activeSelf) markerGo.SetActive(true);

        var canvasRt = canvasGo.GetComponent<RectTransform>();
        float refW = canvasRt != null && canvasRt.rect.width > 10f ? canvasRt.rect.width : 1920f;
        float refH = canvasRt != null && canvasRt.rect.height > 10f ? canvasRt.rect.height : 1080f;

        Vector3 vp = cam.WorldToViewportPoint(target.worldPos);
        bool inFront = vp.z > 0.1f;

        if (!inFront)
        {
            vp.x = 1f - vp.x;
            vp.y = 1f - vp.y;
        }

        Vector2 centered = new Vector2((vp.x - 0.5f) * refW, (vp.y - 0.5f) * refH);
        float maxX = refW * 0.5f - 76f;
        float maxY = refH * 0.5f - 88f;

        bool offScreen = !inFront || Mathf.Abs(centered.x) > maxX || Mathf.Abs(centered.y) > maxY;
        if (offScreen)
        {
            Vector2 dir = centered.sqrMagnitude > 0.001f ? centered.normalized : Vector2.up;
            float sx = Mathf.Abs(dir.x) > 0.001f ? maxX / Mathf.Abs(dir.x) : float.MaxValue;
            float sy = Mathf.Abs(dir.y) > 0.001f ? maxY / Mathf.Abs(dir.y) : float.MaxValue;
            centered = dir * Mathf.Min(sx, sy);
        }

        markerRt.anchoredPosition = centered;

        if (markerArrowRt != null)
        {
            markerArrowRt.gameObject.SetActive(offScreen);
            if (offScreen)
            {
                float ang = Mathf.Atan2(centered.y, centered.x) * Mathf.Rad2Deg - 90f;
                markerArrowRt.localRotation = Quaternion.Euler(0f, 0f, ang);
            }
        }

        if (markerDotImg != null) markerDotImg.color = target.accentColor;
        if (markerArrowImg != null) markerArrowImg.color = target.accentColor;

        if (markerLabelText != null)
        {
            string shortTitle = target.title.Length > 22 ? target.title.Substring(0, 20) + ".." : target.title;
            markerLabelText.text = $"{shortTitle} ({Mathf.RoundToInt(dist3D)}m)";
        }

        // Sedikit meredup jika sudah sangat dekat (< 6m) agar tidak menghalangi interaksi [E]
        float nearFade = Mathf.Clamp(dist3D / 6.0f, 0.35f, 1.0f);
        markerGroup.alpha = nearFade * 0.92f;
    }

    private void ApplyMissionTextToCard(MissionTarget target)
    {
        if (badgeText != null) badgeText.text = target.categoryTag;
        if (badgeBgImg != null)
            badgeBgImg.color = new Color(target.accentColor.r * 0.28f, target.accentColor.g * 0.28f, target.accentColor.b * 0.28f, 0.96f);
        if (counterText != null)
            counterText.text = $"Misi {selectedMissionIndex + 1}/{missions.Count}";
        if (titleText != null)
            titleText.text = target.title;
        if (instructionText != null)
            instructionText.text = target.instruction;
        if (compassArrowImg != null)
            compassArrowImg.color = target.accentColor;
        if (compassRingImg != null)
            compassRingImg.color = new Color(target.accentColor.r, target.accentColor.g, target.accentColor.b, 0.60f);
    }

    private static string GetCardinalName(float angleDeg)
    {
        float norm = Mathf.Repeat(angleDeg, 360f);
        int idx = Mathf.RoundToInt(norm / 45f) % 8;
        return CardinalNames[idx];
    }

    private static string GetRelativeTurnCue(float relDeg)
    {
        float abs = Mathf.Abs(relDeg);
        if (abs <= 22f)  return "↑ Lurus";
        if (abs >= 158f) return "↓ Di Belakang";
        if (relDeg > 0f) return abs < 68f ? "↗ Serong Kanan" : "→ Belok Kanan";
        return abs < 68f ? "↖ Serong Kiri" : "← Belok Kiri";
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  PEMBANGUNAN UI (GAYA KACA GELAP MEMBULAT SELARAS CLOCKUI & MINIMAP)
    // ═════════════════════════════════════════════════════════════════════════
    private void BuildUI()
    {
        canvasGo = new GameObject("EldaraMissionGuideCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        var rootGo = new GameObject("MissionGuideRoot", typeof(RectTransform), typeof(CanvasGroup));
        rootGo.transform.SetParent(canvasGo.transform, false);
        var rRt = rootGo.GetComponent<RectTransform>();
        rRt.anchorMin = Vector2.zero;
        rRt.anchorMax = Vector2.one;
        rRt.offsetMin = Vector2.zero;
        rRt.offsetMax = Vector2.zero;
        rootGroup = rootGo.GetComponent<CanvasGroup>();
        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;

        // 1. KARTU PANEL PETUNJUK MISI DI KIRI LAYAR (DI BAWAH CLOCKUI — LEBIH LEGA, RAPI, & BISA DIKLIK PERBESAR!)
        var cardGo = new GameObject("MissionGuideCard", typeof(RectTransform), typeof(Image), typeof(Button));
        cardGo.transform.SetParent(rootGo.transform, false);
        cardRt = cardGo.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0f, 1f);
        cardRt.anchorMax = new Vector2(0f, 1f);
        cardRt.pivot     = new Vector2(0f, 1f);
        cardRt.anchoredPosition = new Vector2(22f, -156f);
        cardRt.sizeDelta = new Vector2(384f, 152f);

        cardBgImg = cardGo.GetComponent<Image>();
        cardBgImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.95f, 0.80f, 0.44f, 0.72f));
        cardBgImg.type = Image.Type.Sliced;
        cardBgImg.color = new Color(0.052f, 0.078f, 0.138f, 0.92f);
        cardBgImg.raycastTarget = true;

        var cardBtn = cardGo.GetComponent<Button>();
        cardBtn.targetGraphic = cardBgImg;
        var cardColors = cardBtn.colors;
        cardColors.normalColor = Color.white;
        cardColors.highlightedColor = new Color(1.08f, 1.06f, 1.00f, 1f);
        cardColors.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        cardBtn.colors = cardColors;
        cardBtn.onClick.AddListener(() => SetJournalOpen(true));

        // Dial Kompas Mini (kiri kartu, lebih besar & tegas)
        var dialGo = new GameObject("CompassDial", typeof(RectTransform), typeof(Image));
        dialGo.transform.SetParent(cardGo.transform, false);
        var dialRt = dialGo.GetComponent<RectTransform>();
        dialRt.anchorMin = new Vector2(0f, 1f);
        dialRt.anchorMax = new Vector2(0f, 1f);
        dialRt.pivot     = new Vector2(0.5f, 0.5f);
        dialRt.anchoredPosition = new Vector2(34f, -48f);
        dialRt.sizeDelta = new Vector2(46f, 46f);
        compassRingImg = dialGo.GetComponent<Image>();
        compassRingImg.sprite = EldaraItemIconFactory.GetCircleSprite();
        compassRingImg.color = new Color(0.96f, 0.82f, 0.40f, 0.65f);
        compassRingImg.raycastTarget = false;

        var dialInner = new GameObject("CompassInner", typeof(RectTransform), typeof(Image));
        dialInner.transform.SetParent(dialGo.transform, false);
        var diRt = dialInner.GetComponent<RectTransform>();
        diRt.anchorMin = Vector2.zero; diRt.anchorMax = Vector2.one;
        diRt.offsetMin = new Vector2(3.5f, 3.5f); diRt.offsetMax = new Vector2(-3.5f, -3.5f);
        var diImg = dialInner.GetComponent<Image>();
        diImg.sprite = EldaraItemIconFactory.GetCircleSprite();
        diImg.color = new Color(0.05f, 0.08f, 0.14f, 0.97f);
        diImg.raycastTarget = false;

        var arrowGo = new GameObject("CompassArrow", typeof(RectTransform), typeof(Image));
        arrowGo.transform.SetParent(dialGo.transform, false);
        compassArrowRt = arrowGo.GetComponent<RectTransform>();
        compassArrowRt.anchorMin = compassArrowRt.anchorMax = compassArrowRt.pivot = new Vector2(0.5f, 0.5f);
        compassArrowRt.anchoredPosition = Vector2.zero;
        compassArrowRt.sizeDelta = new Vector2(28f, 28f);
        compassArrowImg = arrowGo.GetComponent<Image>();
        compassArrowImg.sprite = EldaraWorldMapGenerator.GetPlayerArrowSprite();
        compassArrowImg.raycastTarget = false;

        // Lencana Kategori & Tombol Perbesar
        var badgeGo = new GameObject("CategoryBadge", typeof(RectTransform), typeof(Image));
        badgeGo.transform.SetParent(cardGo.transform, false);
        var bRt = badgeGo.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0f, 1f); bRt.anchorMax = new Vector2(0f, 1f);
        bRt.pivot     = new Vector2(0f, 1f);
        bRt.anchoredPosition = new Vector2(66f, -10f);
        bRt.sizeDelta = new Vector2(142f, 21f);
        badgeBgImg = badgeGo.GetComponent<Image>();
        badgeBgImg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        badgeBgImg.type = Image.Type.Sliced;
        badgeBgImg.color = new Color(0.24f, 0.20f, 0.08f, 0.96f);
        badgeBgImg.raycastTarget = false;

        badgeText = CreateText(badgeGo.transform, "BadgeTxt", "MISI UTAMA",
            Vector2.zero, new Vector2(134f, 20f), 11f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        counterText = CreateText(cardGo.transform, "CounterTxt", "Misi 1/1",
            new Vector2(-14f, -10f), new Vector2(146f, 21f), 11.5f, FontStyles.Bold, new Color(0.84f, 0.90f, 1.0f, 0.95f),
            TextAlignmentOptions.MidlineRight, new Vector2(1f, 1f), new Vector2(1f, 1f));

        titleText = CreateText(cardGo.transform, "TitleTxt", "Memuat Misi...",
            new Vector2(66f, -33f), new Vector2(304f, 25f), 16f, FontStyles.Bold, new Color(1.00f, 0.93f, 0.72f, 1f),
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

        directionLineText = CreateText(cardGo.transform, "DirectionTxt", "...",
            new Vector2(66f, -58f), new Vector2(304f, 21f), 13.5f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

        instructionText = CreateText(cardGo.transform, "InstructionTxt", "",
            new Vector2(14f, -84f), new Vector2(356f, 44f), 12.2f, FontStyles.Normal, new Color(0.86f, 0.92f, 0.98f, 0.96f),
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        instructionText.textWrappingMode = TextWrappingModes.Normal;

        hotkeyHintText = CreateText(cardGo.transform, "HotkeyTxt", "[J / Klik] Perbesar Jurnal  •  [G] Ganti  •  [H] Arah",
            new Vector2(14f, 7f), new Vector2(356f, 17f), 10.8f, FontStyles.Bold, new Color(0.68f, 0.84f, 1.00f, 0.94f),
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0f), new Vector2(0f, 0f));

        // 1B. PANEL MODAL JURNAL MISI DIPERBESAR (KLIK KARTU / TEKAN [J])
        BuildEnlargedJournalModal(canvasGo.transform);

        // 2. PENANDA ARAH MENGAMBANG DI LAYAR (ON-SCREEN DIRECTIONAL MARKER)
        markerGo = new GameObject("OnScreenMissionMarker", typeof(RectTransform), typeof(CanvasGroup));
        markerGo.transform.SetParent(rootGo.transform, false);
        markerRt = markerGo.GetComponent<RectTransform>();
        markerRt.anchorMin = markerRt.anchorMax = markerRt.pivot = new Vector2(0.5f, 0.5f);
        markerRt.anchoredPosition = Vector2.zero;
        markerRt.sizeDelta = new Vector2(180f, 52f);
        markerGroup = markerGo.GetComponent<CanvasGroup>();
        markerGroup.blocksRaycasts = false;
        markerGroup.interactable = false;

        var mDotGo = new GameObject("MarkerDot", typeof(RectTransform), typeof(Image));
        mDotGo.transform.SetParent(markerGo.transform, false);
        var mDotRt = mDotGo.GetComponent<RectTransform>();
        mDotRt.anchorMin = mDotRt.anchorMax = mDotRt.pivot = new Vector2(0.5f, 0.5f);
        mDotRt.anchoredPosition = new Vector2(0f, 8f);
        mDotRt.sizeDelta = new Vector2(14f, 14f);
        markerDotImg = mDotGo.GetComponent<Image>();
        markerDotImg.sprite = EldaraItemIconFactory.GetCircleSprite();
        markerDotImg.color = new Color(1.00f, 0.84f, 0.36f, 1f);
        markerDotImg.raycastTarget = false;

        var mArrowGo = new GameObject("MarkerEdgeArrow", typeof(RectTransform), typeof(Image));
        mArrowGo.transform.SetParent(markerGo.transform, false);
        markerArrowRt = mArrowGo.GetComponent<RectTransform>();
        markerArrowRt.anchorMin = markerArrowRt.anchorMax = markerArrowRt.pivot = new Vector2(0.5f, 0.5f);
        markerArrowRt.anchoredPosition = new Vector2(0f, 24f);
        markerArrowRt.sizeDelta = new Vector2(18f, 18f);
        markerArrowImg = mArrowGo.GetComponent<Image>();
        markerArrowImg.sprite = EldaraWorldMapGenerator.GetPlayerArrowSprite();
        markerArrowImg.raycastTarget = false;

        var mLblBgGo = new GameObject("MarkerLabelBg", typeof(RectTransform), typeof(Image));
        mLblBgGo.transform.SetParent(markerGo.transform, false);
        var mlRt = mLblBgGo.GetComponent<RectTransform>();
        mlRt.anchorMin = mlRt.anchorMax = mlRt.pivot = new Vector2(0.5f, 0.5f);
        mlRt.anchoredPosition = new Vector2(0f, -12f);
        mlRt.sizeDelta = new Vector2(176f, 20f);
        var mlImg = mLblBgGo.GetComponent<Image>();
        mlImg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        mlImg.type = Image.Type.Sliced;
        mlImg.color = new Color(0.04f, 0.06f, 0.11f, 0.78f);
        mlImg.raycastTarget = false;

        markerLabelText = CreateText(mLblBgGo.transform, "MarkerLabel", "",
            Vector2.zero, new Vector2(166f, 18f), 11f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
    }

    private static TextMeshProUGUI CreateText(
        Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color color, TextAlignmentOptions align,
        Vector2 anchor, Vector2 pivot)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: true, useOutline: false);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  MODAL JURNAL MISI DIPERBESAR (KLIK KARTU / TEKAN [J])
    // ═════════════════════════════════════════════════════════════════════════
    private void BuildEnlargedJournalModal(Transform canvasRoot)
    {
        modalBackdropGo = new GameObject("MissionJournalModalBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        modalBackdropGo.transform.SetParent(canvasRoot, false);
        var bdRt = modalBackdropGo.GetComponent<RectTransform>();
        bdRt.anchorMin = Vector2.zero; bdRt.anchorMax = Vector2.one;
        bdRt.offsetMin = Vector2.zero; bdRt.offsetMax = Vector2.zero;
        var bdImg = modalBackdropGo.GetComponent<Image>();
        bdImg.color = new Color(0.02f, 0.03f, 0.07f, 0.74f);
        var bdBtn = modalBackdropGo.GetComponent<Button>();
        bdBtn.targetGraphic = bdImg;
        bdBtn.onClick.AddListener(() => SetJournalOpen(false));

        // Jendela utama di tengah layar (940 x 610)
        var winGo = new GameObject("JournalWindow", typeof(RectTransform), typeof(Image));
        winGo.transform.SetParent(modalBackdropGo.transform, false);
        var winRt = winGo.GetComponent<RectTransform>();
        winRt.anchorMin = winRt.anchorMax = winRt.pivot = new Vector2(0.5f, 0.5f);
        winRt.sizeDelta = new Vector2(940f, 610f);
        var winImg = winGo.GetComponent<Image>();
        winImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(20, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.95f, 0.80f, 0.44f, 0.85f));
        winImg.type = Image.Type.Sliced;
        winImg.color = new Color(0.055f, 0.080f, 0.145f, 0.97f);
        winImg.raycastTarget = true;

        // Header
        CreateText(winGo.transform, "HeaderTitle", "JURNAL MISI BUMI ELDARA",
            new Vector2(28f, -20f), new Vector2(460f, 36f), 24f, FontStyles.Bold, new Color(1.00f, 0.88f, 0.52f, 1f),
            TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

        modalHeaderCountText = CreateText(winGo.transform, "HeaderCount", "0 Misi Aktif",
            new Vector2(-148f, -24f), new Vector2(240f, 28f), 15f, FontStyles.Bold, new Color(0.76f, 0.86f, 0.98f, 0.95f),
            TextAlignmentOptions.MidlineRight, new Vector2(1f, 1f), new Vector2(1f, 1f));

        // Tombol Tutup [✕]
        var closeBtnGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        closeBtnGo.transform.SetParent(winGo.transform, false);
        var clRt = closeBtnGo.GetComponent<RectTransform>();
        clRt.anchorMin = clRt.anchorMax = clRt.pivot = new Vector2(1f, 1f);
        clRt.anchoredPosition = new Vector2(-22f, -18f);
        clRt.sizeDelta = new Vector2(110f, 38f);
        var clImg = closeBtnGo.GetComponent<Image>();
        clImg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        clImg.type = Image.Type.Sliced;
        clImg.color = new Color(0.56f, 0.18f, 0.22f, 0.95f);
        var clBtn = closeBtnGo.GetComponent<Button>();
        clBtn.targetGraphic = clImg;
        clBtn.onClick.AddListener(() => SetJournalOpen(false));
        CreateText(closeBtnGo.transform, "CloseTxt", "Tutup [J]",
            Vector2.zero, new Vector2(104f, 34f), 14f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        // Kolom Kiri: Daftar Scrollable Semua Misi (370 x 510)
        var scrollGo = new GameObject("MissionListScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
        scrollGo.transform.SetParent(winGo.transform, false);
        var scRt = scrollGo.GetComponent<RectTransform>();
        scRt.anchorMin = scRt.anchorMax = scRt.pivot = new Vector2(0f, 1f);
        scRt.anchoredPosition = new Vector2(24f, -74f);
        scRt.sizeDelta = new Vector2(376f, 512f);
        var scImg = scrollGo.GetComponent<Image>();
        scImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, false, true, new Color(1f, 1f, 1f, 0.12f));
        scImg.type = Image.Type.Sliced;
        scImg.color = new Color(0.035f, 0.052f, 0.100f, 0.90f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);
        var ctRt = contentGo.GetComponent<RectTransform>();
        ctRt.anchorMin = new Vector2(0f, 1f); ctRt.anchorMax = new Vector2(1f, 1f);
        ctRt.pivot = new Vector2(0.5f, 1f);
        ctRt.offsetMin = Vector2.zero; ctRt.offsetMax = Vector2.zero;
        var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.spacing = 8f;
        vlg.childControlWidth = true; vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
        var csf = contentGo.GetComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scrollRect = scrollGo.GetComponent<ScrollRect>();
        scrollRect.content = ctRt;
        scrollRect.viewport = scRt;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.scrollSensitivity = 32f;
        modalListContent = contentGo.transform;

        // Kolom Kanan: Panel Detail Misi Terpilih (500 x 512)
        var detailGo = new GameObject("MissionDetailPanel", typeof(RectTransform), typeof(Image));
        detailGo.transform.SetParent(winGo.transform, false);
        var dtRt = detailGo.GetComponent<RectTransform>();
        dtRt.anchorMin = dtRt.anchorMax = dtRt.pivot = new Vector2(1f, 1f);
        dtRt.anchoredPosition = new Vector2(-24f, -74f);
        dtRt.sizeDelta = new Vector2(496f, 512f);
        var dtImg = detailGo.GetComponent<Image>();
        dtImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, false, true, new Color(0.95f, 0.80f, 0.44f, 0.35f));
        dtImg.type = Image.Type.Sliced;
        dtImg.color = new Color(0.042f, 0.062f, 0.115f, 0.92f);

        var dBadgeGo = new GameObject("DetailBadge", typeof(RectTransform), typeof(Image));
        dBadgeGo.transform.SetParent(detailGo.transform, false);
        var dbRt = dBadgeGo.GetComponent<RectTransform>();
        dbRt.anchorMin = dbRt.anchorMax = dbRt.pivot = new Vector2(0f, 1f);
        dbRt.anchoredPosition = new Vector2(22f, -22f);
        dbRt.sizeDelta = new Vector2(180f, 28f);
        modalDetailBadgeBg = dBadgeGo.GetComponent<Image>();
        modalDetailBadgeBg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        modalDetailBadgeBg.type = Image.Type.Sliced;
        modalDetailBadgeBg.color = new Color(0.28f, 0.22f, 0.08f, 0.96f);
        modalDetailBadgeText = CreateText(dBadgeGo.transform, "DetailBadgeTxt", "MISI UTAMA",
            Vector2.zero, new Vector2(170f, 26f), 13f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        modalDetailTitleText = CreateText(detailGo.transform, "DetailTitle", "Judul Misi",
            new Vector2(22f, -62f), new Vector2(452f, 54f), 24f, FontStyles.Bold, new Color(1.00f, 0.92f, 0.68f, 1f),
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        modalDetailTitleText.textWrappingMode = TextWrappingModes.Normal;

        modalDetailCoordText = CreateText(detailGo.transform, "DetailCoord", "Jarak: ...",
            new Vector2(22f, -124f), new Vector2(452f, 44f), 15.5f, FontStyles.Bold, new Color(0.56f, 0.92f, 1.00f, 1f),
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        modalDetailCoordText.textWrappingMode = TextWrappingModes.Normal;

        modalDetailDescText = CreateText(detailGo.transform, "DetailDesc", "Panduan misi...",
            new Vector2(22f, -182f), new Vector2(452f, 236f), 16.5f, FontStyles.Normal, new Color(0.90f, 0.94f, 0.99f, 0.98f),
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        modalDetailDescText.textWrappingMode = TextWrappingModes.Normal;

        // Tombol Aksi Bawah: Ikuti Misi + Toggle Penunjuk Arah 3D
        var trackBtnGo = new GameObject("TrackBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        trackBtnGo.transform.SetParent(detailGo.transform, false);
        var tbRt = trackBtnGo.GetComponent<RectTransform>();
        tbRt.anchorMin = tbRt.anchorMax = tbRt.pivot = new Vector2(0f, 0f);
        tbRt.anchoredPosition = new Vector2(22f, 22f);
        tbRt.sizeDelta = new Vector2(218f, 46f);
        var tbImg = trackBtnGo.GetComponent<Image>();
        tbImg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        tbImg.type = Image.Type.Sliced;
        tbImg.color = new Color(0.18f, 0.56f, 0.30f, 0.96f);
        var tbBtn = trackBtnGo.GetComponent<Button>();
        tbBtn.targetGraphic = tbImg;
        tbBtn.onClick.AddListener(() =>
        {
            isGuideVisible = true;
            PlayerPrefs.SetInt(PrefGuideVisible, 1);
            PlayerPrefs.Save();
            SetJournalOpen(false);
        });
        CreateText(trackBtnGo.transform, "TrackTxt", "Ikuti Misi Ini",
            Vector2.zero, new Vector2(204f, 40f), 15f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        var toggleBtnGo = new GameObject("ToggleGuideBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        toggleBtnGo.transform.SetParent(detailGo.transform, false);
        var tgRt = toggleBtnGo.GetComponent<RectTransform>();
        tgRt.anchorMin = tgRt.anchorMax = tgRt.pivot = new Vector2(1f, 0f);
        tgRt.anchoredPosition = new Vector2(-22f, 22f);
        tgRt.sizeDelta = new Vector2(224f, 46f);
        var tgImg = toggleBtnGo.GetComponent<Image>();
        tgImg.sprite = EldaraItemIconFactory.GetCapsuleSprite();
        tgImg.type = Image.Type.Sliced;
        tgImg.color = new Color(0.18f, 0.28f, 0.46f, 0.96f);
        var tgBtn = toggleBtnGo.GetComponent<Button>();
        tgBtn.targetGraphic = tgImg;
        tgBtn.onClick.AddListener(() =>
        {
            isGuideVisible = !isGuideVisible;
            PlayerPrefs.SetInt(PrefGuideVisible, isGuideVisible ? 1 : 0);
            PlayerPrefs.Save();
            RefreshModalDetailPanel();
        });
        modalToggleGuideBtnText = CreateText(toggleBtnGo.transform, "ToggleGuideTxt", "Arah 3D: AKTIF",
            Vector2.zero, new Vector2(210f, 40f), 14.5f, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        modalBackdropGo.SetActive(false);
    }

    private void RebuildModalMissionList()
    {
        if (modalListContent == null) return;
        for (int i = modalListContent.childCount - 1; i >= 0; i--)
            Destroy(modalListContent.GetChild(i).gameObject);

        lastModalListCount = missions.Count;
        lastModalSelectedId = selectedMissionId;

        if (modalHeaderCountText != null)
            modalHeaderCountText.text = $"{missions.Count} Misi Aktif";

        Vector3 pPos = playerTr != null ? playerTr.position : Vector3.zero;
        for (int i = 0; i < missions.Count; i++)
        {
            int idx = i;
            var m = missions[i];
            bool isSel = idx == selectedMissionIndex;

            var rowGo = new GameObject($"MissionRow_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
            rowGo.transform.SetParent(modalListContent, false);
            var rRt = rowGo.GetComponent<RectTransform>();
            rRt.sizeDelta = new Vector2(350f, 66f);

            var rImg = rowGo.GetComponent<Image>();
            rImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(12, false, true,
                isSel ? new Color(1.00f, 0.84f, 0.40f, 0.95f) : new Color(1f, 1f, 1f, 0.14f));
            rImg.type = Image.Type.Sliced;
            rImg.color = isSel ? new Color(0.14f, 0.19f, 0.30f, 0.98f) : new Color(0.06f, 0.09f, 0.16f, 0.90f);

            var btn = rowGo.GetComponent<Button>();
            btn.targetGraphic = rImg;
            btn.onClick.AddListener(() =>
            {
                selectedMissionIndex = idx;
                selectedMissionId = missions[idx].id;
                ApplyMissionTextToCard(missions[idx]);
                RebuildModalMissionList();
                RefreshModalDetailPanel();
            });

            int distM = Mathf.RoundToInt(Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(m.worldPos.x, m.worldPos.z)));
            CreateText(rowGo.transform, "RowCat", $"{m.categoryTag}  •  {distM} m",
                new Vector2(14f, -8f), new Vector2(320f, 18f), 11.5f, FontStyles.Bold, m.accentColor,
                TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));

            CreateText(rowGo.transform, "RowTitle", m.title,
                new Vector2(14f, -30f), new Vector2(320f, 26f), 15f, FontStyles.Bold, isSel ? new Color(1f, 0.93f, 0.70f) : Color.white,
                TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f));
        }
    }

    private void RefreshModalDetailPanel()
    {
        if (missions.Count == 0) return;
        var m = missions[Mathf.Clamp(selectedMissionIndex, 0, missions.Count - 1)];
        Vector3 pPos = playerTr != null ? playerTr.position : Vector3.zero;
        Vector3 delta = m.worldPos - pPos;
        float distHoriz = new Vector2(delta.x, delta.z).magnitude;
        float worldAngleDeg = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        string cardinal = GetCardinalName(worldAngleDeg);

        if (modalDetailBadgeText != null) modalDetailBadgeText.text = m.categoryTag;
        if (modalDetailBadgeBg != null)
            modalDetailBadgeBg.color = new Color(m.accentColor.r * 0.30f, m.accentColor.g * 0.30f, m.accentColor.b * 0.30f, 0.96f);
        if (modalDetailTitleText != null) modalDetailTitleText.text = m.title;
        if (modalDetailCoordText != null)
            modalDetailCoordText.text = $"Jarak: {Mathf.RoundToInt(distHoriz)} m ke {cardinal}   •   Koordinat ({Mathf.RoundToInt(m.worldPos.x)}, {Mathf.RoundToInt(m.worldPos.z)})";
        if (modalDetailDescText != null) modalDetailDescText.text = m.instruction;
        if (modalToggleGuideBtnText != null)
            modalToggleGuideBtnText.text = isGuideVisible ? "Arah 3D: AKTIF" : "Arah 3D: NONAKTIF";
    }
}
