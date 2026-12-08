using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Pilihan lokasi penyimpanan lokal bergaya Minecraft (Application vs External):
/// - AppInternal    : Disimpan di dalam folder internal game (ikut terhapus saat game di-uninstall).
/// - DeviceExternal : Disimpan di penyimpanan internal HP / Laptop di luar folder aplikasi
///                    (tetap aman dan tidak hilang meski game dihapus / di-uninstall).
/// </summary>
public enum EldaraStorageLocation
{
    AppInternal = 0,
    DeviceExternal = 1
}

/// <summary>
/// Pengelola lokasi penyimpanan lokal murni (tanpa Firebase / cloud) untuk Legenda Desa Eldara.
/// Mendukung dua lokasi seperti mekanik Minecraft Bedrock:
/// 1. Internal Game (Aplikasi)        -> Application.persistentDataPath / folder privat game
/// 2. Internal HP / Laptop (Eksternal)-> Documents/Legenda Desa Eldara/Saves (PC/Laptop)
///                                       atau /storage/emulated/0/Documents/Legenda Desa Eldara/Saves (Android)
/// </summary>
public static class EldaraLocalStorage
{
    public const string WorldsFileName = "eldara_worlds.json";
    const string PrefsLocationKey = "eldara_storage_location_v1";
    const string AppFolderName = "Legenda Desa Eldara";
    const string SavesSubFolder = "Saves";

    static bool initialized;
    static EldaraStorageLocation currentLocation = EldaraStorageLocation.AppInternal;
    static string cachedAppInternalDir;
    static string cachedDeviceExternalDir;

    public static event Action<EldaraStorageLocation> OnStorageLocationChanged;

    public static EldaraStorageLocation Location
    {
        get
        {
            EnsureInitialized();
            return currentLocation;
        }
    }

    public static bool IsDeviceExternal => Location == EldaraStorageLocation.DeviceExternal;

    public static bool CanChangeLocationNow =>
        SceneManager.GetActiveScene().name == "MainMenu";

    static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        if (PlayerPrefs.HasKey(PrefsLocationKey))
        {
            int raw = PlayerPrefs.GetInt(PrefsLocationKey, 0);
            currentLocation = raw == (int)EldaraStorageLocation.DeviceExternal
                ? EldaraStorageLocation.DeviceExternal
                : EldaraStorageLocation.AppInternal;

            // Jika sebelumnya memilih Internal HP/Laptop namun folder saat ini tidak dapat ditulis, jatuh aman ke Internal Game
            if (currentLocation == EldaraStorageLocation.DeviceExternal && !CanWriteToDirectory(GetDeviceExternalDirectory()))
            {
                Debug.LogWarning("[EldaraLocalStorage] Folder penyimpanan perangkat belum dapat diakses, beralih sementara ke Internal Game.");
                currentLocation = EldaraStorageLocation.AppInternal;
            }
            return;
        }

        // Instalasi baru / setelah install ulang: jika sudah ada data dunia di Internal HP/Laptop
        // sedangkan Internal Game masih kosong, otomatis gunakan Internal HP/Laptop agar dunia langsung pulih!
        try
        {
            string extFile = Path.Combine(GetDeviceExternalDirectory(), WorldsFileName);
            string appFile = Path.Combine(GetAppInternalDirectory(), WorldsFileName);
            if (File.Exists(extFile) && !File.Exists(appFile) && CanWriteToDirectory(GetDeviceExternalDirectory()))
            {
                currentLocation = EldaraStorageLocation.DeviceExternal;
                PlayerPrefs.SetInt(PrefsLocationKey, (int)currentLocation);
                PlayerPrefs.Save();
                Debug.Log("[EldaraLocalStorage] Data dunia terdeteksi di penyimpanan Internal HP/Laptop — otomatis dipulihkan.");
                return;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraLocalStorage] Pemeriksaan pemulihan awal dilewati: " + ex.Message);
        }

        currentLocation = EldaraStorageLocation.AppInternal;
    }

    /// <summary>Direktori penyimpanan aktif tempat eldara_worlds.json dan eldara_save_*.json disimpan.</summary>
    public static string GetActiveSaveDirectory()
    {
        return GetDirectoryFor(Location);
    }

    public static string GetDirectoryFor(EldaraStorageLocation loc)
    {
        return loc == EldaraStorageLocation.DeviceExternal
            ? GetDeviceExternalDirectory()
            : GetAppInternalDirectory();
    }

    /// <summary>
    /// Lokasi Internal Game (Aplikasi):
    /// - Android: folder privat aplikasi (/data/user/0/&lt;pkg&gt;/files atau Android/data/&lt;pkg&gt;/files) -> otomatis terhapus saat uninstall.
    /// - Windows Standalone Build: folder InternalSaves di dalam direktori _Data game bila dapat ditulis
    ///   (sehingga menghapus folder game juga menghapus datanya), fallback ke Application.persistentDataPath.
    /// - Unity Editor / macOS / Linux / iOS: Application.persistentDataPath (sandbox aplikasi).
    /// </summary>
    public static string GetAppInternalDirectory()
    {
        if (!string.IsNullOrEmpty(cachedAppInternalDir))
            return cachedAppInternalDir;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var filesDir = activity != null ? activity.Call<AndroidJavaObject>("getFilesDir") : null)
            {
                string internalPath = filesDir != null ? filesDir.Call<string>("getAbsolutePath") : null;
                if (!string.IsNullOrEmpty(internalPath))
                {
                    string candidate = Path.Combine(internalPath, SavesSubFolder);
                    if (CanWriteToDirectory(candidate))
                    {
                        cachedAppInternalDir = candidate;
                        return cachedAppInternalDir;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraLocalStorage] Fallback AppInternal Android ke persistentDataPath: " + ex.Message);
        }
#elif UNITY_STANDALONE_WIN && !UNITY_EDITOR
        try
        {
            string portableCandidate = Path.Combine(Application.dataPath, "InternalSaves");
            if (CanWriteToDirectory(portableCandidate))
            {
                cachedAppInternalDir = portableCandidate;
                return cachedAppInternalDir;
            }
        }
        catch { }
#endif

        cachedAppInternalDir = Application.persistentDataPath;
        return cachedAppInternalDir;
    }

    /// <summary>
    /// Lokasi Internal HP / Laptop (Eksternal — di luar folder aplikasi):
    /// - Windows / macOS / Linux (Laptop/PC): Documents/Legenda Desa Eldara/Saves
    /// - Android (HP): /storage/emulated/0/Documents/Legenda Desa Eldara/Saves
    ///   (fallback ke Download atau games/Legenda Desa Eldara/Saves jika diperlukan).
    /// Data di lokasi ini TIDAK ikut terhapus apabila game dihapus atau di-uninstall.
    /// </summary>
    public static string GetDeviceExternalDirectory()
    {
        if (!string.IsNullOrEmpty(cachedDeviceExternalDir))
            return cachedDeviceExternalDir;

#if UNITY_ANDROID && !UNITY_EDITOR
        string[] androidCandidates = BuildAndroidExternalCandidates();
        for (int i = 0; i < androidCandidates.Length; i++)
        {
            string c = androidCandidates[i];
            if (!string.IsNullOrEmpty(c) && CanWriteToDirectory(c))
            {
                cachedDeviceExternalDir = c;
                return cachedDeviceExternalDir;
            }
        }
        // Kembalikan kandidat utama agar UI tetap menampilkan jalur tujuan yang benar sebelum izin diberikan
        if (androidCandidates.Length > 0 && !string.IsNullOrEmpty(androidCandidates[0]))
            return androidCandidates[0];
#endif

        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(docs))
            docs = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
        if (string.IsNullOrWhiteSpace(docs))
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(profile))
                docs = Path.Combine(profile, "Documents");
        }

        if (string.IsNullOrWhiteSpace(docs))
            docs = Application.persistentDataPath;

        cachedDeviceExternalDir = Path.Combine(docs, AppFolderName, SavesSubFolder);
        return cachedDeviceExternalDir;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static string[] BuildAndroidExternalCandidates()
    {
        var list = new List<string>(4);
        try
        {
            using (var env = new AndroidJavaClass("android.os.Environment"))
            {
                string docDirName = env.GetStatic<string>("DIRECTORY_DOCUMENTS");
                using (var docFile = env.CallStatic<AndroidJavaObject>("getExternalStoragePublicDirectory", docDirName))
                {
                    string docPath = docFile != null ? docFile.Call<string>("getAbsolutePath") : null;
                    if (!string.IsNullOrEmpty(docPath))
                        list.Add(Path.Combine(docPath, AppFolderName, SavesSubFolder));
                }

                string dlDirName = env.GetStatic<string>("DIRECTORY_DOWNLOADS");
                using (var dlFile = env.CallStatic<AndroidJavaObject>("getExternalStoragePublicDirectory", dlDirName))
                {
                    string dlPath = dlFile != null ? dlFile.Call<string>("getAbsolutePath") : null;
                    if (!string.IsNullOrEmpty(dlPath))
                        list.Add(Path.Combine(dlPath, AppFolderName, SavesSubFolder));
                }

                using (var rootFile = env.CallStatic<AndroidJavaObject>("getExternalStorageDirectory"))
                {
                    string rootPath = rootFile != null ? rootFile.Call<string>("getAbsolutePath") : null;
                    if (!string.IsNullOrEmpty(rootPath))
                        list.Add(Path.Combine(rootPath, "games", AppFolderName, SavesSubFolder));
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraLocalStorage] Gagal membaca direktori eksternal Android via JNI: " + ex.Message);
        }

        if (list.Count == 0)
            list.Add($"/storage/emulated/0/Documents/{AppFolderName}/{SavesSubFolder}");

        return list.ToArray();
    }
#endif

    public static bool TrySetLocation(EldaraStorageLocation next, out string statusMessage, bool allowDuringGameplay = false)
    {
        EnsureInitialized();

        if (!allowDuringGameplay && !CanChangeLocationNow)
        {
            statusMessage = "Kembali ke Menu Utama terlebih dahulu untuk mengganti lokasi penyimpanan.";
            return false;
        }

        if (next == EldaraStorageLocation.DeviceExternal)
        {
            cachedDeviceExternalDir = null;

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.ExternalStorageWrite))
                Permission.RequestUserPermission(Permission.ExternalStorageWrite);
#endif
            string extDir = GetDeviceExternalDirectory();
            if (!CanWriteToDirectory(extDir))
            {
                statusMessage = "Izin tulis ke penyimpanan Internal HP/Laptop belum tersedia. Izinkan akses penyimpanan lalu coba lagi.";
                return false;
            }
        }
        else
        {
            string appDir = GetAppInternalDirectory();
            EnsureDirectoryExists(appDir);
        }

        bool changed = currentLocation != next;
        currentLocation = next;
        PlayerPrefs.SetInt(PrefsLocationKey, (int)currentLocation);
        PlayerPrefs.Save();

        if (changed)
        {
            EldaraWorldStore.ReloadForCurrentStorage();
            OnStorageLocationChanged?.Invoke(currentLocation);
        }

        statusMessage = next == EldaraStorageLocation.DeviceExternal
            ? "Penyimpanan diubah ke Internal HP / Laptop (data tetap aman meski game dihapus)."
            : "Penyimpanan diubah ke Internal Game (data ikut terhapus jika game dihapus).";
        return true;
    }

    public static bool CanWriteToDirectory(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return false;
        try
        {
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            string probe = Path.Combine(dir, ".eldara_write_probe");
            File.WriteAllText(probe, "ok");
            if (File.Exists(probe)) File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void EnsureDirectoryExists(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return;
        try
        {
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[EldaraLocalStorage] Gagal membuat folder '{dir}': {ex.Message}");
        }
    }

    public static string GetShortDisplayName(EldaraStorageLocation loc)
    {
        return loc == EldaraStorageLocation.DeviceExternal
            ? "Internal HP / Laptop"
            : "Internal Game";
    }

    public static string GetBehaviorSummary(EldaraStorageLocation loc)
    {
        return loc == EldaraStorageLocation.DeviceExternal
            ? "Disimpan di penyimpanan perangkat (Documents / Internal HP). Jika game dihapus, data dunia TIDAK akan hilang."
            : "Disimpan di folder internal aplikasi game. Jika game dihapus / di-uninstall, semua data dunia akan ikut hilang.";
    }

    public static int CountWorldsInLocation(EldaraStorageLocation loc)
    {
        try
        {
            string dir = GetDirectoryFor(loc);
            string worldsFile = Path.Combine(dir, WorldsFileName);
            if (!File.Exists(worldsFile)) return 0;

            string json = File.ReadAllText(worldsFile);
            var container = JsonUtility.FromJson<EldaraWorldListContainer>(json);
            return container != null && container.worlds != null ? container.worlds.Count : 0;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// Menyalin seluruh dunia & berkas save dari satu lokasi penyimpanan ke lokasi lain
    /// tanpa menimpa versi yang lebih baru di tujuan.
    /// </summary>
    public static bool CopyWorldsBetween(
        EldaraStorageLocation source,
        EldaraStorageLocation destination,
        out int copiedCount,
        out string message)
    {
        copiedCount = 0;
        if (source == destination)
        {
            message = "Lokasi sumber dan tujuan sama.";
            return false;
        }

        string srcDir = GetDirectoryFor(source);
        string dstDir = GetDirectoryFor(destination);
        string srcManifestPath = Path.Combine(srcDir, WorldsFileName);

        if (!File.Exists(srcManifestPath))
        {
            message = $"Belum ada data dunia tersimpan di {GetShortDisplayName(source)}.";
            return false;
        }

        if (!CanWriteToDirectory(dstDir))
        {
            message = $"Tidak dapat menulis ke folder {GetShortDisplayName(destination)}.";
            return false;
        }

        try
        {
            var srcContainer = JsonUtility.FromJson<EldaraWorldListContainer>(File.ReadAllText(srcManifestPath));
            var srcWorlds = srcContainer?.worlds ?? new List<EldaraWorldProfile>();
            if (srcWorlds.Count == 0)
            {
                message = $"Daftar dunia di {GetShortDisplayName(source)} kosong.";
                return false;
            }

            string dstManifestPath = Path.Combine(dstDir, WorldsFileName);
            var dstWorlds = new List<EldaraWorldProfile>();
            if (File.Exists(dstManifestPath))
            {
                var existing = JsonUtility.FromJson<EldaraWorldListContainer>(File.ReadAllText(dstManifestPath));
                if (existing?.worlds != null) dstWorlds = existing.worlds;
            }

            for (int i = 0; i < srcWorlds.Count; i++)
            {
                var sw = srcWorlds[i];
                if (sw == null || string.IsNullOrWhiteSpace(sw.id)) continue;

                int idx = dstWorlds.FindIndex(w => w != null && w.id == sw.id);
                bool shouldCopySave = false;
                if (idx < 0)
                {
                    dstWorlds.Add(sw.Clone());
                    copiedCount++;
                    shouldCopySave = true;
                }
                else if (sw.updatedAtTicks > dstWorlds[idx].updatedAtTicks)
                {
                    dstWorlds[idx] = sw.Clone();
                    copiedCount++;
                    shouldCopySave = true;
                }

                string saveFileName = EldaraWorldStore.GetSaveFileName(sw.id);
                string srcSave = Path.Combine(srcDir, saveFileName);
                string dstSave = Path.Combine(dstDir, saveFileName);
                if (File.Exists(srcSave) && (shouldCopySave || !File.Exists(dstSave)))
                {
                    File.Copy(srcSave, dstSave, overwrite: true);
                    if (!shouldCopySave) copiedCount++;
                }
            }

            dstWorlds.Sort((a, b) => b.updatedAtTicks.CompareTo(a.updatedAtTicks));
            var outContainer = new EldaraWorldListContainer { worlds = dstWorlds };
            File.WriteAllText(dstManifestPath, JsonUtility.ToJson(outContainer, prettyPrint: true));

            if (destination == Location)
                EldaraWorldStore.ReloadForCurrentStorage();

            message = copiedCount > 0
                ? $"Berhasil menyalin {copiedCount} data dunia dari {GetShortDisplayName(source)} ke {GetShortDisplayName(destination)}."
                : $"Semua dunia di {GetShortDisplayName(destination)} sudah versi terbaru.";
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraLocalStorage] Gagal menyalin dunia antar lokasi: " + ex.Message);
            message = "Gagal menyalin data dunia: " + ex.Message;
            return false;
        }
    }

    public static bool OpenActiveFolderInExplorer(out string infoMessage)
    {
        string dir = GetActiveSaveDirectory();
        EnsureDirectoryExists(dir);

#if UNITY_ANDROID || UNITY_IOS
        infoMessage = $"Jalur penyimpanan aktif: {dir}";
        return false;
#else
        try
        {
            string normalized = dir.Replace('\\', '/');
            Application.OpenURL("file:///" + normalized);
            infoMessage = $"Membuka folder: {dir}";
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EldaraLocalStorage] Gagal membuka folder penyimpanan: " + ex.Message);
            infoMessage = $"Jalur penyimpanan aktif: {dir}";
            return false;
        }
#endif
    }
}
