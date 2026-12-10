using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class SaveData
{
    public string worldId;
    public string worldName;
    public string savedAt;
    public long savedAtTicks;
    public string sceneName;

    public int day = 1;
    public float hour = 8f;
    public int weatherType;

    public Vector3 playerPos;
    public float playerRotY;
    public bool hasRotationData;

    public float playerHealth = 100f;
    public float playerHunger = 100f;
    public bool hasHungerData;

    public int playerLevel;
    public float playerXp;
    public int selectedHotbarSlot;

    public List<string> itemIds = new();
    public List<int> itemCounts = new();
    public List<string> durabilityIds = new();
    public List<float> durabilityValues = new();

    public string questId;
    public List<int> questProgress = new();
    public bool bossDefeated;
    public bool day5GuardReported;
    public bool day8InvasionResolved;
}

/// <summary>
/// Sistem Simpan &amp; Muat per-dunia berbasis file JSON lokal murni (tanpa cloud/Firebase).
/// Lokasi penyimpanan mengikuti pilihan pemain di EldaraLocalStorage (ala Minecraft):
/// - Internal Game (Aplikasi)        : folder internal game (ikut hilang jika game dihapus).
/// - Internal HP / Laptop (Eksternal): Documents/Legenda Desa Eldara/Saves (tetap aman meski game dihapus).
/// - Memuat otomatis saat pemain membuka kembali dunia yang sudah tersimpan.
/// - Menyimpan otomatis berkala, saat kembali ke Menu Utama, saat keluar game,
///   atau kapan saja melalui tombol "Simpan Dunia" di Pause Menu / tombol F5.
/// </summary>
public class SaveSystem : MonoBehaviour
{
    public static SaveSystem Instance { get; private set; }

    [Header("Referensi (otomatis dicari jika kosong)")]
    [SerializeField] PlayerController player;
    [SerializeField] Health playerHealth;
    [SerializeField] QuestData[] allQuests;

    [Header("Simpan Otomatis")]
    [SerializeField] float autoSaveIntervalSeconds = 60f;

    float autoSaveTimer;
    float lastSaveUnscaledTime = -10f;
    bool hasInitializedWorld;

    // Indikator visual tipis saat menyimpan (aktif jika opsi Tampilkan Ikon Simpan Otomatis menyala)
    GameObject autosaveBadgeGo;
    CanvasGroup autosaveBadgeGroup;
    float autosaveBadgeTimer;

    string SavePath => EldaraWorldStore.GetActiveSaveFilePath();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RegisterSceneBootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu") return;
        EnsureExistsInScene();
    }

    public static SaveSystem EnsureExistsInScene()
    {
        if (!Application.isPlaying) return Instance;
        if (SceneManager.GetActiveScene().name == "MainMenu") return null;

        if (Instance != null) return Instance;
        var existing = FindFirstObjectByType<SaveSystem>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var go = new GameObject("SaveSystem_Auto");
        return go.AddComponent<SaveSystem>();
    }

    public static bool TrySaveActiveWorld(bool showToast = false)
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return false;
        var sys = EnsureExistsInScene();
        if (sys == null) return false;
        return sys.Save(showToast);
    }

    public static bool TryLoadActiveWorld(bool showToast = false)
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return false;
        var sys = EnsureExistsInScene();
        if (sys == null) return false;
        return sys.Load(showToast);
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Pertahankan SaveSystem bawaan scene yang memiliki referensi Inspector
            if (Instance.allQuests != null && Instance.allQuests.Length > 0 && (allQuests == null || allQuests.Length == 0))
            {
                Destroy(this);
                return;
            }
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (autosaveBadgeGo != null) Destroy(autosaveBadgeGo);
    }

    void Start()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        ResolveReferences();
        StartCoroutine(InitializeWorldSaveRoutine());
    }

    IEnumerator InitializeWorldSaveRoutine()
    {
        // Tunggu 1 frame agar Inventory, DayNightCycle, PlayerHunger, HotbarHUD, & QuestManager selesai Start()
        yield return null;
        ResolveReferences();

        bool shouldLoadForWorld = EldaraWorldStore.ConsumePendingWorldLoad();
        bool legacyLoadFlag = PlayerPrefs.GetInt("LoadSave", 0) == 1;
        if (legacyLoadFlag) PlayerPrefs.SetInt("LoadSave", 0);

        if (shouldLoadForWorld || legacyLoadFlag)
        {
            if (File.Exists(SavePath))
            {
                Load(showToast: false);
            }
            else if (EldaraWorldStore.ActiveWorld != null)
            {
                // Dunia baru: tunggu sesaat agar Peti Bonus & aturan dunia selesai diterapkan lalu buat berkas save awal
                yield return new WaitForSecondsRealtime(0.25f);
                Save(showToast: false);
            }
        }

        hasInitializedWorld = true;
        autoSaveTimer = 0f;
    }

    void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;

        // Animasi pudar halus untuk ikon Simpan Otomatis
        if (autosaveBadgeTimer > 0f && autosaveBadgeGroup != null)
        {
            autosaveBadgeTimer -= Time.unscaledDeltaTime;
            float alpha = autosaveBadgeTimer > 0.4f ? 1f : Mathf.Clamp01(autosaveBadgeTimer / 0.4f);
            autosaveBadgeGroup.alpha = alpha;
            if (autosaveBadgeTimer <= 0f && autosaveBadgeGo != null)
                autosaveBadgeGo.SetActive(false);
        }

        // Quick-Save (F5) & Quick-Load (F9)
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.f5Key.wasPressedThisFrame) Save(showToast: true);
            if (kb.f9Key.wasPressedThisFrame) Load(showToast: true);
        }

        // Auto-save berkala saat gameplay berjalan normal
        if (hasInitializedWorld && autoSaveIntervalSeconds > 5f && Time.timeScale > 0.01f)
        {
            if (playerHealth == null || !playerHealth.IsDead)
            {
                autoSaveTimer += Time.deltaTime;
                if (autoSaveTimer >= autoSaveIntervalSeconds)
                {
                    autoSaveTimer = 0f;
                    Save(showToast: false);
                }
            }
        }
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && hasInitializedWorld && SceneManager.GetActiveScene().name != "MainMenu")
            Save(showToast: false);
    }

    void OnApplicationQuit()
    {
        if (hasInitializedWorld && SceneManager.GetActiveScene().name != "MainMenu")
            Save(showToast: false);
    }

    void ResolveReferences()
    {
        if (player == null)
            player = FindFirstObjectByType<PlayerController>();
        if (playerHealth == null && player != null)
            playerHealth = player.GetComponent<Health>();
        if (playerHealth == null)
        {
            var pObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pObj != null) playerHealth = pObj.GetComponent<Health>();
        }
        if (allQuests == null || allQuests.Length == 0)
            allQuests = Resources.FindObjectsOfTypeAll<QuestData>();
    }

    public void Save() => Save(showToast: true);

    public bool Save(bool showToast)
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == "MainMenu") return false;

        // Cegah tulis ganda dalam rentang < 0.2 detik (misal ReturnToMainMenu diikuti OnDisable)
        if (!showToast && Time.unscaledTime - lastSaveUnscaledTime < 0.20f)
            return true;

        ResolveReferences();
        if (player == null) return false;

        try
        {
            EldaraWorldDrop.FlushPendingDrops();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveSystem] FlushPendingDrops warning: " + ex.Message);
        }

        var activeWorld = EldaraWorldStore.ActiveWorld;
        int curDay = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 1;
        float curHour = DayNightCycle.Instance != null ? DayNightCycle.Instance.Hour : 8f;
        var hunger = PlayerHunger.EnsureOnPlayer();

        var d = new SaveData
        {
            worldId = activeWorld != null ? activeWorld.id : "",
            worldName = activeWorld != null ? activeWorld.worldName : "Dunia Desa Eldara",
            savedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
            savedAtTicks = DateTime.UtcNow.Ticks,
            sceneName = activeScene,
            day = curDay,
            hour = curHour,
            weatherType = WeatherSystem.Instance != null ? (int)WeatherSystem.Instance.Current : 0,
            playerPos = player.transform.position,
            playerRotY = player.transform.eulerAngles.y,
            hasRotationData = true,
            playerHealth = playerHealth != null ? playerHealth.Current : 100f,
            playerHunger = hunger != null ? hunger.Current : 100f,
            hasHungerData = true,
            playerLevel = HotbarHUD.PlayerLevel,
            playerXp = HotbarHUD.PlayerXp,
            selectedHotbarSlot = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedSlotIndex : 0,
            bossDefeated = GameManager.Instance != null && GameManager.Instance.BossDefeated,
            day5GuardReported = EldaraGoblinRaidDirector.Instance != null && EldaraGoblinRaidDirector.Instance.Day5GuardReported,
            day8InvasionResolved = EldaraGoblinRaidDirector.Instance != null && EldaraGoblinRaidDirector.Instance.Day8InvasionResolved
        };

        if (Inventory.Instance != null)
        {
            foreach (var kv in Inventory.Instance.Snapshot())
            {
                d.itemIds.Add(kv.Key);
                d.itemCounts.Add(kv.Value);
            }
            foreach (var kv in Inventory.Instance.SnapshotDurabilities())
            {
                d.durabilityIds.Add(kv.Key);
                d.durabilityValues.Add(kv.Value);
            }
        }

        var q = QuestManager.Instance != null ? QuestManager.Instance.Current : null;
        if (q != null)
        {
            d.questId = q.questId;
            if (q.objectives != null)
            {
                foreach (var o in q.objectives) d.questProgress.Add(o.current);
            }
        }

        try
        {
            string targetPath = SavePath;
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string json = JsonUtility.ToJson(d, true);
            string tmpPath = targetPath + ".tmp";
            File.WriteAllText(tmpPath, json);
            File.Copy(tmpPath, targetPath, overwrite: true);
            File.Delete(tmpPath);

            lastSaveUnscaledTime = Time.unscaledTime;
            EldaraWorldStore.UpdateActiveWorldSaveMeta(curDay, activeScene);

            string locLabel = EldaraLocalStorage.GetShortDisplayName(EldaraLocalStorage.Location);
            Debug.Log($"[SaveSystem] Dunia '{d.worldName}' tersimpan lokal ({locLabel}): {targetPath}");

            if (showToast)
                InventoryUI.ShowToast($"<color=#72F5A8>Dunia '{d.worldName}' tersimpan ({locLabel})!</color> (Hari {curDay})");

            TriggerAutosaveBadge(d.worldName);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveSystem] Gagal menyimpan dunia: " + ex.Message);
            if (showToast)
                InventoryUI.ShowToast("<color=#FF7070>Gagal menyimpan progres dunia.</color>");
            return false;
        }
    }

    public void Load() => Load(showToast: true);

    public bool Load(bool showToast)
    {
        ResolveReferences();
        string targetPath = SavePath;
        if (!File.Exists(targetPath))
        {
            Debug.Log("[SaveSystem] Belum ada berkas save untuk dunia ini: " + targetPath);
            if (showToast) InventoryUI.ShowToast("Belum ada data tersimpan untuk dunia ini.");
            return false;
        }

        SaveData d;
        try
        {
            d = JsonUtility.FromJson<SaveData>(File.ReadAllText(targetPath));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveSystem] Gagal membaca file save: " + ex.Message);
            return false;
        }
        if (d == null) return false;

        // Posisi & arah pemain (hanya terapkan koordinat jika berada di scene yang sama dengan saat disimpan)
        string currentScene = SceneManager.GetActiveScene().name;
        bool sameScene = string.IsNullOrEmpty(d.sceneName) || d.sceneName == currentScene;
        if (player != null && sameScene)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = d.playerPos;
            if (d.hasRotationData)
            {
                Vector3 e = player.transform.eulerAngles;
                player.transform.eulerAngles = new Vector3(e.x, d.playerRotY, e.z);
            }
            if (cc != null) cc.enabled = true;
        }

        // HP & Kelaparan
        if (playerHealth != null)
        {
            float hp = d.playerHealth > 0.5f ? d.playerHealth : playerHealth.max;
            playerHealth.SetCurrent(hp);
        }

        var hunger = PlayerHunger.EnsureOnPlayer();
        if (hunger != null)
            hunger.SetHunger(d.hasHungerData ? d.playerHunger : hunger.max);

        // Waktu, Cuaca, Status Boss
        if (DayNightCycle.Instance != null)
        {
            float hour = EldaraWorldStore.AlwaysDayActive ? 12f : d.hour;
            DayNightCycle.Instance.SetTime(hour, Mathf.Max(1, d.day));
        }

        if (WeatherSystem.Instance != null && !EldaraWorldStore.WeatherCyclePaused)
        {
            int maxWeather = Enum.GetValues(typeof(WeatherSystem.WeatherType)).Length - 1;
            var wt = (WeatherSystem.WeatherType)Mathf.Clamp(d.weatherType, 0, maxWeather);
            if (wt != WeatherSystem.Instance.Current)
                WeatherSystem.Instance.ForceWeather(wt);
        }

        if (GameManager.Instance != null)
            GameManager.Instance.BossDefeated = d.bossDefeated;

        var raidDir = EldaraGoblinRaidDirector.EnsureExists();
        if (raidDir != null)
            raidDir.ApplyLoadedStoryState(d.day5GuardReported, d.day8InvasionResolved);

        // Level, XP, & Slot Hotbar
        HotbarHUD.SetExperience(d.playerLevel, d.playerXp);

        // Tas & Ketahanan Alat
        if (Inventory.Instance != null)
        {
            var inv = new Dictionary<string, int>();
            int itemCount = Mathf.Min(d.itemIds != null ? d.itemIds.Count : 0, d.itemCounts != null ? d.itemCounts.Count : 0);
            for (int i = 0; i < itemCount; i++)
            {
                if (!string.IsNullOrEmpty(d.itemIds[i]) && d.itemCounts[i] > 0)
                    inv[d.itemIds[i]] = d.itemCounts[i];
            }

            Dictionary<string, float> dur = null;
            int durCount = Mathf.Min(d.durabilityIds != null ? d.durabilityIds.Count : 0, d.durabilityValues != null ? d.durabilityValues.Count : 0);
            if (durCount > 0)
            {
                dur = new Dictionary<string, float>();
                for (int i = 0; i < durCount; i++)
                {
                    if (!string.IsNullOrEmpty(d.durabilityIds[i]))
                        dur[d.durabilityIds[i]] = d.durabilityValues[i];
                }
            }

            Inventory.Instance.Load(inv, dur);
        }

        if (HotbarHUD.Instance != null)
            HotbarHUD.Instance.SelectSlot(Mathf.Clamp(d.selectedHotbarSlot, 0, HotbarHUD.SlotCount - 1), showBanner: false);

        // Progres Quest
        if (!string.IsNullOrEmpty(d.questId) && QuestManager.Instance != null && allQuests != null)
        {
            for (int i = 0; i < allQuests.Length; i++)
            {
                var q = allQuests[i];
                if (q == null || q.questId != d.questId) continue;
                QuestManager.Instance.StartQuest(q);
                if (q.objectives != null && d.questProgress != null)
                {
                    for (int j = 0; j < q.objectives.Length && j < d.questProgress.Count; j++)
                        q.objectives[j].current = d.questProgress[j];
                }
                QuestManager.Instance.Refresh();
                break;
            }
        }

        Debug.Log($"[SaveSystem] Progres dunia '{d.worldName}' dimuat (Hari {d.day}) dari: {targetPath}");
        if (showToast)
            InventoryUI.ShowToast($"<color=#72F5A8>Progres '{d.worldName}' dimuat!</color> (Hari {d.day})");
        return true;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  INDIKATOR KAPSUL "MENYIMPAN OTOMATIS" (SESUAI OPSI VIDEO & GRAFIS)
    // ─────────────────────────────────────────────────────────────────────────
    void TriggerAutosaveBadge(string worldName)
    {
        EldaraVideoSettings.EnsureLoaded();
        if (!EldaraVideoSettings.ShowAutosaveIcon || EldaraVideoSettings.HideHud) return;

        EnsureAutosaveBadgeUI();
        if (autosaveBadgeGo == null) return;

        var txt = autosaveBadgeGo.GetComponentInChildren<TextMeshProUGUI>();
        if (txt != null)
            txt.text = $"●  Tersimpan • {worldName}";

        autosaveBadgeGo.SetActive(true);
        if (autosaveBadgeGroup != null) autosaveBadgeGroup.alpha = 1f;
        autosaveBadgeTimer = 2.0f;
    }

    void EnsureAutosaveBadgeUI()
    {
        if (autosaveBadgeGo != null) return;

        var cGo = new GameObject("AutosaveIndicatorCanvas");
        var cv = cGo.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 550;
        var scaler = cGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var pill = new GameObject("AutosavePill", typeof(RectTransform));
        pill.transform.SetParent(cGo.transform, false);
        var img = pill.AddComponent<Image>();
        img.sprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        img.type = Image.Type.Sliced;
        img.color = new Color(0.10f, 0.13f, 0.18f, 0.88f);
        img.raycastTarget = false;

        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -84f);
        rt.sizeDelta = new Vector2(260f, 36f);

        autosaveBadgeGroup = pill.AddComponent<CanvasGroup>();

        var tGo = new GameObject("Label", typeof(RectTransform));
        tGo.transform.SetParent(pill.transform, false);
        var tmp = tGo.AddComponent<TextMeshProUGUI>();
        tmp.text = "●  Tersimpan";
        tmp.fontSize = 15f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(0.56f, 0.96f, 0.64f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        EldaraItemIconFactory.ApplyCrispStyle(tmp, useShadow: false, useOutline: false);

        var tRt = tmp.rectTransform;
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = Vector2.one;
        tRt.offsetMin = new Vector2(12f, 0f);
        tRt.offsetMax = new Vector2(-12f, 0f);

        autosaveBadgeGo = cGo;
        autosaveBadgeGo.SetActive(false);
    }
}
