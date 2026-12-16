using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Kelas dasar standar untuk SEMUA hostile mob (sekarang maupun yang akan ditambahkan di masa depan)
/// di Legenda Desa Eldara:
/// - Otomatis memastikan mob tidak mendeteksi, mengejar, memanggil bantuan, atau menyerang Pemain
///   saat Mode Kreatif (Creative) maupun Tingkat Kesulitan Damai (Peaceful) aktif.
/// - Pada Tingkat Kesulitan Damai (Peaceful), seluruh turunan `HostileMobBase` otomatis
///   dihilangkan dari dunia (tersisa mob jinak/ternak &amp; NPC), dan muncul kembali jika kesulitan
///   dikembalikan ke Mudah / Normal / Sulit.
/// </summary>
public abstract class HostileMobBase : MonoBehaviour
{
    /// <summary>True jika mob ini sudah mati dan tidak boleh dipulihkan saat keluar dari Damai.</summary>
    public virtual bool IsMobDead => false;

    /// <summary>Dipanggil otomatis saat dunia beralih dari Damai kembali ke Mudah/Normal/Sulit.</summary>
    public virtual void OnRestoredFromPeaceful() { }

    /// <summary>True jika pemain sedang dalam Mode Kreatif, Damai, Proteksi Spawn 25 dtk, atau Zona Aman Desa.</summary>
    protected static bool ShouldIgnorePlayer => EldaraWorldStore.ShouldIgnorePlayerHostility || EldaraProtectionSystem.IsPlayerProtectedFromMobs;

    /// <summary>Mengembalikan true jika kandidat target boleh diserang (bukan Pemain yang dilindungi Mode Kreatif/Damai).</summary>
    protected static bool CanTarget(Component candidate)
    {
        return candidate != null && !EldaraWorldStore.IsPlayerProtectedFromMobs(candidate);
    }

    /// <summary>Mengembalikan true jika Pemain valid, hidup, dan boleh menjadi target agresi.</summary>
    protected static bool CanAggroPlayer(Transform playerTr, Health playerHealth = null)
    {
        if (ShouldIgnorePlayer || playerTr == null) return false;
        return playerHealth == null || !playerHealth.IsDead;
    }

    /// <summary>
    /// Mencari Transform Pemain secara aman; otomatis mengembalikan null jika Mode Kreatif / Damai aktif
    /// bila <paramref name="respectHostilityRules"/> bernilai true.
    /// </summary>
    protected static Transform FindHostilePlayerTarget(bool respectHostilityRules = true)
    {
        if (respectHostilityRules && ShouldIgnorePlayer) return null;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) return pc.transform;
        var pObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        return pObj != null ? pObj.transform : null;
    }

    /// <summary>
    /// Mengirimkan damage ke target hanya jika bukan Pemain dalam Mode Kreatif / Damai.
    /// </summary>
    protected static bool TryDealDamage(Component target, float damage)
    {
        if (damage <= 0f || !CanTarget(target)) return false;

        var hp = target.GetComponentInParent<Health>() ?? target.GetComponentInChildren<Health>();
        if (hp != null)
        {
            if (hp.IsDead) return false;
            hp.Damage(damage);
            return true;
        }

        var dmg = target.GetComponentInParent<IDamageable>() ?? target.GetComponentInChildren<IDamageable>();
        if (dmg != null)
        {
            dmg.TakeDamage(damage);
            return true;
        }

        return false;
    }
}

/// <summary>
/// Pengawas global tingkat kesulitan Damai (Peaceful) ala Minecraft:
/// - Menghilangkan semua hostile mob (`HostileMobBase`) + proyektil racun + gelombang malam saat Damai aktif,
///   sementara mob jinak (Sapi, Domba, Babi, Ayam, Unta, Penduduk Desa) tetap aman berkeliaran.
/// - Jika pemain mengganti kembali ke Mudah / Normal / Sulit, mob yang tersimpan akan muncul kembali cleanly.
/// </summary>
public sealed class EldaraPeacefulSupervisor : MonoBehaviour
{
    public static EldaraPeacefulSupervisor Instance { get; private set; }

    private static readonly HashSet<HostileMobBase> suppressedMobs = new HashSet<HostileMobBase>();
    private bool lastPeacefulState;
    private float nextScanTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHooks()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        EnsureExists();
        RefreshNow();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        suppressedMobs.Clear();
        if (!scene.IsValid() || scene.name == "MainMenu") return;
        EnsureExists();
        RefreshNow();
    }

    public static EldaraPeacefulSupervisor EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraPeacefulSupervisor>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[EldaraPeacefulSupervisor]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraPeacefulSupervisor>();
        return Instance;
    }

    public static void RefreshNow()
    {
        if (!Application.isPlaying) return;
        var sup = EnsureExists();
        if (sup != null) sup.ApplyPeacefulState(forceScan: true);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (SceneManager.GetActiveScene().name == "MainMenu") return;

        bool peaceful = EldaraWorldStore.IsPeacefulMode;
        if (peaceful != lastPeacefulState || (peaceful && Time.unscaledTime >= nextScanTime))
        {
            ApplyPeacefulState(forceScan: true);
        }
    }

    private void ApplyPeacefulState(bool forceScan)
    {
        bool peaceful = EldaraWorldStore.IsPeacefulMode;
        lastPeacefulState = peaceful;
        nextScanTime = Time.unscaledTime + 0.35f;

        if (peaceful)
        {
            if (forceScan)
            {
                var activeHostiles = FindObjectsByType<HostileMobBase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < activeHostiles.Length; i++)
                {
                    var mob = activeHostiles[i];
                    if (mob == null || mob.IsMobDead) continue;
                    suppressedMobs.Add(mob);
                    mob.gameObject.SetActive(false);
                }

                // Bersihkan bola racun aktif & hentikan gelombang malam
                var bolts = FindObjectsByType<GoblinPoisonBolt>(FindObjectsSortMode.None);
                for (int i = 0; i < bolts.Length; i++)
                {
                    if (bolts[i] != null) Destroy(bolts[i].gameObject);
                }

                var spawners = FindObjectsByType<NightSpawner>(FindObjectsSortMode.None);
                for (int i = 0; i < spawners.Length; i++)
                {
                    if (spawners[i] != null) spawners[i].RetreatAll(immediate: true);
                }
            }
        }
        else if (suppressedMobs.Count > 0)
        {
            var toRestore = new List<HostileMobBase>(suppressedMobs);
            suppressedMobs.Clear();
            for (int i = 0; i < toRestore.Count; i++)
            {
                var mob = toRestore[i];
                if (mob == null || mob.IsMobDead) continue;
                mob.gameObject.SetActive(true);
                mob.OnRestoredFromPeaceful();
            }
        }
    }
}
