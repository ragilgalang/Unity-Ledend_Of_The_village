using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
class EldaraCloudWorldsManifest
{
    public long updatedAtTicks;
    public List<EldaraWorldProfile> worlds = new List<EldaraWorldProfile>();
}

[Serializable]
class EldaraSaveTimestampProbe
{
    public long savedAtTicks;
}

public enum CloudSyncState
{
    Idle,
    Syncing,
    Connected,
    Offline,
    Error
}

/// <summary>
/// Modul sinkronisasi Hybrid (Lokal JSON + Firebase Realtime Database via REST API).
/// - Tidak memerlukan instalasi Firebase SDK eksternal (bebas konflik di Unity 6 / Windows).
/// - Seluruh penulisan tetap tersimpan instan di lokal terlebih dahulu lalu diunggah asinkron ke RTDB.
/// - Struktur pohon RTDB:
///     /eldara/players/{playerId}/worlds_manifest.json
///     /eldara/players/{playerId}/worlds/{worldId}.json
///     /eldara/players/{playerId}/saves/{worldId}.json
/// </summary>
public class EldaraFirebaseRTDB : MonoBehaviour
{
    public const string DefaultDatabaseUrl = FirebaseDatabaseConfig.DefaultDatabaseUrl;
    const string PrefsPlayerIdKey = "eldara_firebase_player_id";

    static EldaraFirebaseRTDB instance;
    static string cachedPlayerId;

    public static CloudSyncState State { get; private set; } = CloudSyncState.Idle;
    public static string LastStatusMessage { get; private set; } = "Menunggu sinkronisasi";
    public static event Action<CloudSyncState, string> OnStatusChanged;

    int activeUploads;

    public static bool IsCloudEnabled
    {
        get => FirebaseDatabaseConfig.IsCloudEnabled;
        set => FirebaseDatabaseConfig.IsCloudEnabled = value;
    }

    public static string DatabaseUrl
    {
        get => FirebaseDatabaseConfig.DatabaseUrl;
        set => FirebaseDatabaseConfig.DatabaseUrl = value;
    }

    public static string PlayerId
    {
        get
        {
            if (!string.IsNullOrEmpty(cachedPlayerId)) return cachedPlayerId;
            string saved = PlayerPrefs.GetString(PrefsPlayerIdKey, "");
            if (string.IsNullOrWhiteSpace(saved))
            {
                string raw = SystemInfo.deviceUniqueIdentifier;
                if (string.IsNullOrWhiteSpace(raw) || raw == SystemInfo.unsupportedIdentifier)
                    raw = Guid.NewGuid().ToString("N");
                saved = "player_" + SanitizeKey(raw);
                if (saved.Length > 20) saved = saved.Substring(0, 20);
                PlayerPrefs.SetString(PrefsPlayerIdKey, saved);
                PlayerPrefs.Save();
            }
            cachedPlayerId = SanitizeKey(saved);
            return cachedPlayerId;
        }
        set
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            cachedPlayerId = SanitizeKey(value);
            PlayerPrefs.SetString(PrefsPlayerIdKey, cachedPlayerId);
            PlayerPrefs.Save();
        }
    }

    public static bool HasPendingUploads => instance != null && instance.activeUploads > 0;

    static EldaraFirebaseRTDB EnsureInstance()
    {
        if (!Application.isPlaying) return null;
        if (instance != null) return instance;

        var go = new GameObject("EldaraFirebaseRTDB");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EldaraFirebaseRTDB>();
        return instance;
    }

    static string BuildEndpoint(string relativePath)
    {
        return FirebaseDatabaseConfig.BuildPlayerEndpoint(PlayerId, relativePath);
    }

    static string SanitizeKey(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "default";
        var sb = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
        }
        return sb.ToString();
    }

    static void SetState(CloudSyncState next, string msg)
    {
        State = next;
        LastStatusMessage = msg;
        OnStatusChanged?.Invoke(next, msg);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  API PUBLIK SINKRONISASI DUNIA & SAVE
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Menarik daftar dunia dari Firebase RTDB lalu menggabungkan dengan lokal (atau mengunggah bila cloud masih kosong).</summary>
    public static void SyncWorldsWithCloud(Action<bool, string> onDone = null)
    {
        if (!IsCloudEnabled)
        {
            SetState(CloudSyncState.Offline, "Cloud dinonaktifkan");
            onDone?.Invoke(false, "Cloud dinonaktifkan");
            return;
        }

        var runner = EnsureInstance();
        if (runner == null)
        {
            onDone?.Invoke(false, "Tidak sedang dalam Play Mode");
            return;
        }

        runner.StartCoroutine(runner.SyncWorldsRoutine(onDone));
    }

    /// <summary>Mengunggah 1 profil dunia + daftar manifest dunia terbaru ke Firebase RTDB.</summary>
    public static void PushWorldProfile(EldaraWorldProfile world)
    {
        if (!IsCloudEnabled || world == null) return;
        var runner = EnsureInstance();
        if (runner == null) return;

        string worldJson = JsonUtility.ToJson(world, false);
        string manifestJson = BuildCurrentManifestJson();
        string safeId = SanitizeKey(world.id);

        runner.StartCoroutine(runner.PutJsonRoutine(BuildEndpoint($"worlds/{safeId}"), worldJson, FirebaseDatabaseConfig.RequestTimeoutSeconds, null));
        runner.StartCoroutine(runner.PutJsonRoutine(BuildEndpoint("worlds_manifest"), manifestJson, FirebaseDatabaseConfig.RequestTimeoutSeconds, null));
    }

    /// <summary>Menghapus profil dunia & berkas save-nya dari Firebase RTDB serta memperbarui manifest.</summary>
    public static void DeleteWorldFromCloud(string worldId)
    {
        if (!IsCloudEnabled || string.IsNullOrWhiteSpace(worldId)) return;
        var runner = EnsureInstance();
        if (runner == null) return;

        string safeId = SanitizeKey(worldId);
        string manifestJson = BuildCurrentManifestJson();

        runner.StartCoroutine(runner.DeleteRoutine(BuildEndpoint($"worlds/{safeId}"), FirebaseDatabaseConfig.RequestTimeoutSeconds));
        runner.StartCoroutine(runner.DeleteRoutine(BuildEndpoint($"saves/{safeId}"), FirebaseDatabaseConfig.RequestTimeoutSeconds));
        runner.StartCoroutine(runner.PutJsonRoutine(BuildEndpoint("worlds_manifest"), manifestJson, FirebaseDatabaseConfig.RequestTimeoutSeconds, null));
    }

    /// <summary>Mengunggah isi SaveData JSON milik 1 dunia ke Firebase RTDB.</summary>
    public static void UploadWorldSave(string worldId, string saveJson, Action<bool> onDone = null)
    {
        if (!IsCloudEnabled || string.IsNullOrWhiteSpace(worldId) || string.IsNullOrWhiteSpace(saveJson))
        {
            onDone?.Invoke(false);
            return;
        }

        var runner = EnsureInstance();
        if (runner == null)
        {
            onDone?.Invoke(false);
            return;
        }

        string safeId = SanitizeKey(worldId);
        runner.StartCoroutine(runner.PutJsonRoutine(BuildEndpoint($"saves/{safeId}"), saveJson, 10, onDone));
    }

    /// <summary>
    /// Mengunduh save dunia dari Firebase RTDB jika belum ada di lokal atau versi cloud lebih baru.
    /// Aman dipanggil saat Loading Screen (dibatasi timeout singkat agar tidak pernah menggantung).
    /// </summary>
    public static IEnumerator DownloadWorldSaveIfNewerRoutine(string worldId, string localSavePath, float timeoutSeconds = 3.5f)
    {
        if (!IsCloudEnabled || string.IsNullOrWhiteSpace(worldId))
            yield break;

        string safeId = SanitizeKey(worldId);
        string url = BuildEndpoint($"saves/{safeId}");

        using (var req = UnityWebRequest.Get(url))
        {
            req.timeout = Mathf.Max(2, Mathf.CeilToInt(timeoutSeconds));
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                if (req.result == UnityWebRequest.Result.ConnectionError)
                    SetState(CloudSyncState.Offline, "Mode Offline (pakai save lokal)");
                else
                    Debug.LogWarning($"[EldaraFirebaseRTDB] Unduh save '{worldId}' gagal: {req.error}");
                yield break;
            }

            string body = req.downloadHandler != null ? req.downloadHandler.text : "";
            if (string.IsNullOrWhiteSpace(body) || body.Trim() == "null")
                yield break;

            long cloudTicks = ExtractSavedAtTicks(body);
            long localTicks = 0;
            bool localExists = !string.IsNullOrEmpty(localSavePath) && File.Exists(localSavePath);
            if (localExists)
            {
                try { localTicks = ExtractSavedAtTicks(File.ReadAllText(localSavePath)); }
                catch { localTicks = 0; }
            }

            if (!localExists || cloudTicks > localTicks)
            {
                try
                {
                    string dir = Path.GetDirectoryName(localSavePath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);

                    string tmp = localSavePath + ".tmp";
                    File.WriteAllText(tmp, body);
                    File.Copy(tmp, localSavePath, overwrite: true);
                    File.Delete(tmp);

                    Debug.Log($"[EldaraFirebaseRTDB] Save dunia '{worldId}' disinkronkan dari Firebase RTDB ke lokal.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[EldaraFirebaseRTDB] Gagal menulis hasil unduhan save: " + ex.Message);
                }
            }

            SetState(CloudSyncState.Connected, "Firebase RTDB terhubung");
        }
    }

    /// <summary>Menunggu unggahan cloud yang sedang berjalan sebelum keluar game (maksimal beberapa detik).</summary>
    public static IEnumerator WaitForPendingUploadsRoutine(float maxWaitSeconds = 1.4f)
    {
        float deadline = Time.unscaledTime + Mathf.Max(0.1f, maxWaitSeconds);
        while (HasPendingUploads && Time.unscaledTime < deadline)
            yield return null;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  COROUTINE INTERNAL REST API
    // ═══════════════════════════════════════════════════════════════════════
    IEnumerator SyncWorldsRoutine(Action<bool, string> onDone)
    {
        SetState(CloudSyncState.Syncing, "Menyinkronkan Firebase RTDB...");

        string manifestUrl = BuildEndpoint("worlds_manifest");
        using (var req = UnityWebRequest.Get(manifestUrl))
        {
            req.timeout = 8;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                bool isNetErr = req.result == UnityWebRequest.Result.ConnectionError;
                string errMsg = isNetErr
                    ? "Mode Offline (data lokal aktif)"
                    : $"RTDB gagal ({req.responseCode}): {req.error}";
                SetState(isNetErr ? CloudSyncState.Offline : CloudSyncState.Error, errMsg);
                Debug.LogWarning("[EldaraFirebaseRTDB] " + errMsg);
                onDone?.Invoke(false, errMsg);
                yield break;
            }

            string body = req.downloadHandler != null ? req.downloadHandler.text : "";
            bool hasCloudManifest = !string.IsNullOrWhiteSpace(body) && body.Trim() != "null";
            bool localChanged = false;
            bool needPushBack = false;

            if (hasCloudManifest)
            {
                try
                {
                    var manifest = JsonUtility.FromJson<EldaraCloudWorldsManifest>(body);
                    if (manifest != null && manifest.worlds != null && manifest.worlds.Count > 0)
                    {
                        localChanged = EldaraWorldStore.MergeWorldsFromCloud(manifest.worlds, out needPushBack);
                    }
                    else
                    {
                        needPushBack = true;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[EldaraFirebaseRTDB] Format manifest cloud tidak terbaca: " + ex.Message);
                    needPushBack = true;
                }
            }
            else
            {
                // Cloud masih kosong -> unggah semua dunia lokal agar langsung tampil di Firebase Console
                needPushBack = true;
            }

            if (needPushBack)
            {
                string pushJson = BuildCurrentManifestJson();
                yield return PutJsonRoutine(manifestUrl, pushJson, 8, null);

                var allLocal = EldaraWorldStore.GetAllWorlds();
                for (int i = 0; i < allLocal.Count; i++)
                {
                    var w = allLocal[i];
                    if (w == null || string.IsNullOrEmpty(w.id)) continue;
                    string safeId = SanitizeKey(w.id);
                    StartCoroutine(PutJsonRoutine(BuildEndpoint($"worlds/{safeId}"), JsonUtility.ToJson(w, false), 8, null));
                }
            }

            string okMsg = localChanged
                ? "Firebase RTDB tersinkron (dunia diperbarui)"
                : "Firebase RTDB tersinkron";
            SetState(CloudSyncState.Connected, okMsg);
            onDone?.Invoke(true, okMsg);
        }
    }

    IEnumerator PutJsonRoutine(string url, string json, int timeoutSec, Action<bool> onDone)
    {
        activeUploads++;
        bool success = false;

        byte[] payload = Encoding.UTF8.GetBytes(json);
        using (var req = new UnityWebRequest(url, "PUT"))
        {
            req.uploadHandler = new UploadHandlerRaw(payload);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            req.timeout = timeoutSec;

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                success = true;
                SetState(CloudSyncState.Connected, "Firebase RTDB tersimpan");
            }
            else
            {
                bool isNetErr = req.result == UnityWebRequest.Result.ConnectionError;
                string err = isNetErr ? "Mode Offline (tersimpan di lokal)" : $"Gagal unggah RTDB ({req.responseCode}): {req.error}";
                SetState(isNetErr ? CloudSyncState.Offline : CloudSyncState.Error, err);
                Debug.LogWarning("[EldaraFirebaseRTDB] " + err);
            }
        }

        activeUploads = Mathf.Max(0, activeUploads - 1);
        onDone?.Invoke(success);
    }

    IEnumerator DeleteRoutine(string url, int timeoutSec)
    {
        activeUploads++;
        using (var req = UnityWebRequest.Delete(url))
        {
            req.timeout = timeoutSec;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
                Debug.LogWarning($"[EldaraFirebaseRTDB] Hapus node cloud gagal: {req.error}");
        }
        activeUploads = Mathf.Max(0, activeUploads - 1);
    }

    static string BuildCurrentManifestJson()
    {
        var manifest = new EldaraCloudWorldsManifest
        {
            updatedAtTicks = DateTime.UtcNow.Ticks,
            worlds = new List<EldaraWorldProfile>(EldaraWorldStore.GetAllWorlds())
        };
        return JsonUtility.ToJson(manifest, false);
    }

    static long ExtractSavedAtTicks(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return 0;
        try
        {
            var probe = JsonUtility.FromJson<EldaraSaveTimestampProbe>(json);
            return probe != null ? probe.savedAtTicks : 0;
        }
        catch
        {
            return 0;
        }
    }
}
