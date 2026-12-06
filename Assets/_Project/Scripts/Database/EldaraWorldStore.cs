using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Data profil satu dunia petualangan lokal di Legenda Desa Eldara.
/// Menyimpan seluruh opsi Umum, Tingkat Lanjut, dan Cheat agar persisten antar sesi.
/// </summary>
[Serializable]
public class EldaraWorldProfile
{
    public string id;
    public string worldName = "Dunia Desa Eldara";
    public string lastPlayed = "";
    public bool hasPlayedBefore = false;
    public int savedDay = 1;
    public string savedSceneName = "SampleScene";
    public long updatedAtTicks = 0;
    public bool hasCloudSave = false;

    // ── UMUM ──
    public int gameMode = 0;         // 0 = Bertahan Hidup, 1 = Kreatif
    public int difficulty = 2;       // 0 = Damai, 1 = Mudah, 2 = Normal, 3 = Sulit
    public bool hardcore = false;    // Tersulit

    // ── TINGKAT LANJUT ──
    public string seed = "3257840388504953787";
    public bool flatWorld = false;
    public bool startingMap = false;
    public bool bonusChest = false;
    public bool bonusChestGranted = false;
    public bool showCoordinates = false;
    public bool showDaysPlayed = false;
    public bool unlockRecipes = true;
    public bool fireSpreads = true;
    public bool tntExplodes = true;
    public bool mobLoot = true;
    public bool naturalRegeneration = true;
    public bool tileDrops = true;
    public bool skipNightSleep = true;
    public int playersSleepingPercent = 100;
    public bool immediateRespawn = false;
    public bool respawnBlocksExplode = true;
    public int respawnRadius = 10;
    public int simulationDistanceChunks = 4; // 4, 6, atau 8 bongkah

    // ── CHEAT ──
    public bool cheatsEnabled = false;
    public int daylightCycleMode = 0;        // 0 = Normal, 1 = Selalu siang
    public bool keepInventory = false;
    public bool mobSpawning = true;
    public bool mobGriefing = true;
    public bool entityDrops = true;
    public bool weatherCycle = true;
    public bool commandBlocks = true;
    public bool educationFeatures = false;
    public int randomTickSpeed = 1;

    public static EldaraWorldProfile CreateDefault(string name = "Dunia Saya")
    {
        var rng = new System.Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
        long s1 = rng.Next(100000000, 999999999);
        long s2 = rng.Next(100000000, 999999999);

        return new EldaraWorldProfile
        {
            id = Guid.NewGuid().ToString("N").Substring(0, 12),
            worldName = string.IsNullOrWhiteSpace(name) ? "Dunia Saya" : name.Trim(),
            lastPlayed = DateTime.Now.ToString("dd/MM/yyyy HH:mm"),
            seed = $"{s1}{s2}",
            showCoordinates = CoordinatesHUD.IsEnabled,
            showDaysPlayed = CoordinatesHUD.IsDaysPlayedEnabled
        };
    }

    public string GetModeBadgeText()
    {
        if (hardcore) return "Tersulit";
        return gameMode == 1 ? "Kreatif" : "Bertahan Hidup";
    }

    public string GetDifficultyText()
    {
        return difficulty switch
        {
            0 => "Damai",
            1 => "Mudah",
            2 => "Normal",
            3 => "Sulit",
            _ => "Normal"
        };
    }

    public EldaraWorldProfile Clone()
    {
        return JsonUtility.FromJson<EldaraWorldProfile>(JsonUtility.ToJson(this));
    }
}

[Serializable]
class EldaraWorldListContainer
{
    public List<EldaraWorldProfile> worlds = new List<EldaraWorldProfile>();
}

/// <summary>
/// Penyimpanan JSON dunia lokal (Application.persistentDataPath/eldara_worlds.json)
/// serta penegak aturan dunia aktif saat masuk ke SampleScene.
/// </summary>
public static class EldaraWorldStore
{
    static string StorePath => Path.Combine(Application.persistentDataPath, "eldara_worlds.json");

    static List<EldaraWorldProfile> cachedWorlds;
    static bool pendingWorldLoad;
    public static EldaraWorldProfile ActiveWorld { get; private set; }

    public static bool IsCreativeMode => ActiveWorld != null && ActiveWorld.gameMode == 1;
    public static bool IsPeacefulMode => ActiveWorld != null && ActiveWorld.difficulty == 0;
    public static bool IsHardcoreMode => ActiveWorld != null && ActiveWorld.hardcore;
    public static bool AllowNaturalRegen => ActiveWorld == null || ActiveWorld.naturalRegeneration;
    public static bool AlwaysDayActive => ActiveWorld != null && ActiveWorld.cheatsEnabled && ActiveWorld.daylightCycleMode == 1;
    public static bool WeatherCyclePaused => ActiveWorld != null && ActiveWorld.cheatsEnabled && !ActiveWorld.weatherCycle;

    public static string GetSaveFilePath(string worldId)
    {
        if (string.IsNullOrWhiteSpace(worldId))
            return Path.Combine(Application.persistentDataPath, "eldara_save.json");

        string safeId = SanitizeFileId(worldId);
        return Path.Combine(Application.persistentDataPath, $"eldara_save_{safeId}.json");
    }

    public static string GetActiveSaveFilePath()
    {
        return GetSaveFilePath(ActiveWorld != null ? ActiveWorld.id : null);
    }

    public static bool HasSaveFile(string worldId)
    {
        try { return File.Exists(GetSaveFilePath(worldId)); }
        catch { return false; }
    }

    public static void DeleteSaveFile(string worldId)
    {
        try
        {
            string p = GetSaveFilePath(worldId);
            if (File.Exists(p)) File.Delete(p);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraWorldStore] Gagal menghapus file save dunia: " + ex.Message);
        }
    }

    public static void MarkPendingWorldLoad() => pendingWorldLoad = true;

    public static bool ConsumePendingWorldLoad()
    {
        if (!pendingWorldLoad) return false;
        pendingWorldLoad = false;
        return true;
    }

    public static void UpdateActiveWorldSaveMeta(int day, string sceneName)
    {
        if (ActiveWorld == null) return;
        ActiveWorld.savedDay = Mathf.Max(1, day);
        if (!string.IsNullOrEmpty(sceneName) && sceneName != "MainMenu")
            ActiveWorld.savedSceneName = sceneName;
        ActiveWorld.hasPlayedBefore = true;
        ActiveWorld.hasCloudSave = true;
        ActiveWorld.lastPlayed = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        SaveWorld(ActiveWorld, pushToCloud: true);
    }

    static string SanitizeFileId(string raw)
    {
        var chars = raw.Trim().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
                chars[i] = '_';
        }
        return new string(chars);
    }

    public static List<EldaraWorldProfile> GetAllWorlds()
    {
        EnsureLoaded();
        return cachedWorlds;
    }

    static void EnsureLoaded()
    {
        if (cachedWorlds != null) return;
        cachedWorlds = new List<EldaraWorldProfile>();

        try
        {
            if (File.Exists(StorePath))
            {
                string json = File.ReadAllText(StorePath);
                var container = JsonUtility.FromJson<EldaraWorldListContainer>(json);
                if (container != null && container.worlds != null)
                    cachedWorlds = container.worlds;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraWorldStore] Gagal memuat daftar dunia: " + ex.Message);
        }

        // Pastikan minimal ada 1 dunia default siap dimainkan seperti di referensi "Dunia (1)"
        if (cachedWorlds.Count == 0)
        {
            var starter = EldaraWorldProfile.CreateDefault("Dunia Desa Eldara");
            starter.seed = "3257840388504953787";
            cachedWorlds.Add(starter);
            SaveToDisk();
        }
    }

    public static void SaveWorld(EldaraWorldProfile world, bool pushToCloud = true)
    {
        EnsureLoaded();
        if (world == null) return;
        if (string.IsNullOrEmpty(world.id))
            world.id = Guid.NewGuid().ToString("N").Substring(0, 12);
        if (string.IsNullOrWhiteSpace(world.worldName))
            world.worldName = "Dunia Saya";

        world.lastPlayed = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        world.updatedAtTicks = DateTime.UtcNow.Ticks;

        int idx = cachedWorlds.FindIndex(w => w.id == world.id);
        if (idx >= 0) cachedWorlds[idx] = world;
        else cachedWorlds.Insert(0, world);

        SaveToDisk();
        if (pushToCloud)
            EldaraFirebaseRTDB.PushWorldProfile(world);
    }

    public static bool MergeWorldsFromCloud(List<EldaraWorldProfile> cloudWorlds, out bool localHasNewerOrExtra)
    {
        EnsureLoaded();
        localHasNewerOrExtra = false;
        if (cloudWorlds == null || cloudWorlds.Count == 0)
        {
            localHasNewerOrExtra = cachedWorlds.Count > 0;
            return false;
        }

        bool localChanged = false;
        var cloudIds = new HashSet<string>();

        for (int i = 0; i < cloudWorlds.Count; i++)
        {
            var cw = cloudWorlds[i];
            if (cw == null || string.IsNullOrWhiteSpace(cw.id)) continue;
            cloudIds.Add(cw.id);

            int idx = cachedWorlds.FindIndex(w => w.id == cw.id);
            if (idx < 0)
            {
                cachedWorlds.Add(cw);
                localChanged = true;
            }
            else
            {
                var lw = cachedWorlds[idx];
                if (cw.updatedAtTicks > lw.updatedAtTicks)
                {
                    cachedWorlds[idx] = cw;
                    localChanged = true;
                }
                else if (lw.updatedAtTicks > cw.updatedAtTicks)
                {
                    localHasNewerOrExtra = true;
                }
            }
        }

        for (int i = 0; i < cachedWorlds.Count; i++)
        {
            if (cachedWorlds[i] != null && !cloudIds.Contains(cachedWorlds[i].id))
            {
                localHasNewerOrExtra = true;
                break;
            }
        }

        if (localChanged)
        {
            cachedWorlds.Sort((a, b) => b.updatedAtTicks.CompareTo(a.updatedAtTicks));
            SaveToDisk();
        }

        return localChanged;
    }

    public static void DeleteWorld(string id)
    {
        EnsureLoaded();
        cachedWorlds.RemoveAll(w => w.id == id);
        DeleteSaveFile(id);
        if (ActiveWorld != null && ActiveWorld.id == id)
            ActiveWorld = null;
        SaveToDisk();
        EldaraFirebaseRTDB.DeleteWorldFromCloud(id);
    }

    public static void SetActiveWorld(EldaraWorldProfile world)
    {
        EnsureLoaded();
        if (world == null) return;
        world.lastPlayed = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        ActiveWorld = world;
        SaveWorld(world);
    }

    public static void SaveToDisk()
    {
        if (cachedWorlds == null) return;
        try
        {
            var container = new EldaraWorldListContainer { worlds = cachedWorlds };
            string json = JsonUtility.ToJson(container, prettyPrint: true);
            File.WriteAllText(StorePath, json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraWorldStore] Gagal menyimpan daftar dunia: " + ex.Message);
        }
    }
}

/// <summary>
/// Menerapkan otomatis aturan dunia aktif (koordinat, hari bermain, jarak simulasi,
/// kemunculan ulang seketika, selalu siang, cuaca, dan peti bonus awal) saat masuk scene gameplay.
/// </summary>
public class EldaraWorldRuleApplier : MonoBehaviour
{
    static EldaraWorldRuleApplier instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance == null)
        {
            var go = new GameObject("EldaraWorldRuleApplier");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<EldaraWorldRuleApplier>();
            SceneManager.sceneLoaded += instance.HandleSceneLoaded;
        }
        instance.ApplyIfGameplay(SceneManager.GetActiveScene());
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyIfGameplay(scene);
    }

    void ApplyIfGameplay(Scene scene)
    {
        if (scene.name == "MainMenu") return;
        var w = EldaraWorldStore.ActiveWorld;
        if (w == null) return;

        StartCoroutine(ApplyDelayedRoutine(w));
    }

    System.Collections.IEnumerator ApplyDelayedRoutine(EldaraWorldProfile w)
    {
        yield return null; // tunggu 1 frame agar seluruh manager scene selesai Start()

        CoordinatesHUD.SetEnabled(w.showCoordinates);
        CoordinatesHUD.SetDaysPlayedEnabled(w.showDaysPlayed);

        if (ChunkRenderDistance.Instance != null)
            ChunkRenderDistance.Instance.SetRenderDistance(Mathf.Clamp(w.simulationDistanceChunks, 4, 8));

        var spawnMgr = FindFirstObjectByType<Eldara.SpawnManager>();
        if (spawnMgr != null)
            spawnMgr.jedaRespawn = w.immediateRespawn ? 0.08f : 1.5f;

        if (w.cheatsEnabled && w.daylightCycleMode == 1 && DayNightCycle.Instance != null)
            DayNightCycle.Instance.SetTime(12f, DayNightCycle.Instance.DayCount);

        if (w.bonusChest && !w.bonusChestGranted && Inventory.Instance != null)
        {
            w.bonusChestGranted = true;
            Inventory.Instance.Add("wood", 12, false);
            Inventory.Instance.Add("bread", 3, false);
            Inventory.Instance.Add("apple", 3, false);
            Inventory.Instance.Add("torch", 4, false);
            Inventory.Instance.Add("pickaxe_iron", 1, false);
            Inventory.Instance.Add("axe_iron", 1, false);
            InventoryUI.ShowToast("<color=#FFD666>Peti Bonus Diterima!</color> Bekal kayu, makanan, obor, kapak & beliung masuk ke tas.");
        }

        if (!w.hasPlayedBefore)
            w.hasPlayedBefore = true;
        EldaraWorldStore.SaveToDisk();

        InventoryUI.ShowToast($"<color=#72F5A8>Memasuki {w.worldName}</color>  •  {w.GetModeBadgeText()} ({w.GetDifficultyText()})");
    }
}
