using UnityEngine;

/// <summary>
/// Pengaturan utama koneksi Firebase Realtime Database (RTDB) Legenda Desa Eldara.
/// Ubah URL database, node akar, atau timeout cukup dari file kecil ini.
/// </summary>
public static class FirebaseDatabaseConfig
{
    /// <summary>URL Firebase Realtime Database utama (tanpa garis miring di akhir).</summary>
    public const string DefaultDatabaseUrl = "https://gameunity-34787-default-rtdb.asia-southeast1.firebasedatabase.app";

    /// <summary>Nama cabang/node akar di dalam Firebase RTDB.</summary>
    public const string RootNode = "eldara";

    /// <summary>Batas waktu tunggu request REST API (detik).</summary>
    public const int RequestTimeoutSeconds = 8;

    /// <summary>Batas waktu tunggu unduh save saat Loading Screen (detik).</summary>
    public const float LoadSyncTimeoutSeconds = 3.5f;

    const string PrefsUrlKey     = "eldara_firebase_rtdb_url";
    const string PrefsEnabledKey = "eldara_firebase_rtdb_enabled";

    public static bool IsCloudEnabled
    {
        get => PlayerPrefs.GetInt(PrefsEnabledKey, 1) == 1 && !string.IsNullOrWhiteSpace(DatabaseUrl);
        set
        {
            PlayerPrefs.SetInt(PrefsEnabledKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static string DatabaseUrl
    {
        get
        {
            string url = PlayerPrefs.GetString(PrefsUrlKey, DefaultDatabaseUrl);
            if (string.IsNullOrWhiteSpace(url)) url = DefaultDatabaseUrl;
            return url.Trim().TrimEnd('/');
        }
        set
        {
            string clean = string.IsNullOrWhiteSpace(value) ? DefaultDatabaseUrl : value.Trim().TrimEnd('/');
            PlayerPrefs.SetString(PrefsUrlKey, clean);
            PlayerPrefs.Save();
        }
    }

    public static string BuildPlayerEndpoint(string playerId, string relativePath)
    {
        return $"{DatabaseUrl}/{RootNode}/players/{playerId}/{relativePath}.json";
    }
}
