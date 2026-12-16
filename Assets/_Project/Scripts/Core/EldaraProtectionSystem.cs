using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Eldara;

/// <summary>
/// Sistem Proteksi Desa Eldara &amp; Proteksi Awal Spawn / Hidup Ulang Karakter (25 Detik):
/// 1. Proteksi Desa Eldara (kecuali saat Raid Goblin aktif):
///    - Seluruh wilayah Inti Desa Eldara menjadi Zona Aman dari mob jahat liar.
///    - Mob jahat liar yang mencoba masuk/muncul di dalam Desa Eldara (di luar Raid Goblin) otomatis
///      didorong keluar batas desa dengan efek perisai suci.
///    - Otomatis nonaktif sementara saat Raid Goblin Hari ke-8 berlangsung.
/// 2. Proteksi Spawn &amp; Respawn Karakter (25 Detik):
///    - Aktif otomatis selama 25 detik saat karakter pertama kali spawn di dunia DAN saat karakter
///      mati lalu hidup ulang (respawn).
///    - Selama 25 detik: karakter kebal terhadap seluruh damage dan diabaikan oleh semua mob jahat.
/// </summary>
public class EldaraProtectionSystem : MonoBehaviour
{
    public const float SpawnProtectionDuration = 25.0f;

    public static EldaraProtectionSystem Instance { get; private set; }

    public static bool IsPlayerSpawnProtected => Instance != null && Instance.spawnProtectionTimer > 0f;

    public static bool IsRaidCurrentlyActive =>
        EldaraGoblinRaidDirector.Instance != null && EldaraGoblinRaidDirector.Instance.IsRaidActive;

    public static bool IsVillageSafeZoneActive
    {
        get
        {
            if (IsRaidCurrentlyActive) return false;
            string s = SceneManager.GetActiveScene().name;
            return s == "SampleScene" || s == "MainWorld";
        }
    }

    public static bool IsPlayerInsideProtectedVillage =>
        Instance != null && Instance.playerInsideSafeVillage;

    /// <summary>True jika pemain sedang kebal damage (Proteksi Spawn 25 dtk ATAU di dalam Zona Aman Desa di luar Raid).</summary>
    public static bool IsPlayerInvulnerable => IsPlayerSpawnProtected || IsPlayerInsideProtectedVillage;

    /// <summary>True jika semua mob jahat harus mengabaikan pemain (Proteksi Spawn 25 dtk ATAU Zona Aman Desa di luar Raid).</summary>
    public static bool IsPlayerProtectedFromMobs => IsPlayerSpawnProtected || IsPlayerInsideProtectedVillage;

    private float spawnProtectionTimer;
    private bool playerInsideSafeVillage;
    private float nextVillageSweepTime;
    private Transform playerTr;

    // HUD Indikator Proteksi
    private GameObject canvasGo;
    private CanvasGroup bannerGroup;
    private Image bannerBg;
    private TextMeshProUGUI bannerText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => EnsureCreated(SceneManager.GetActiveScene());

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureCreated(scene);

    public static void EnsureCreated(Scene scene)
    {
        if (!Application.isPlaying || !scene.IsValid() || scene.name == "MainMenu") return;
        if (Instance == null)
        {
            var go = new GameObject("EldaraProtectionSystem");
            Instance = go.AddComponent<EldaraProtectionSystem>();
        }
        // Berikan proteksi awal spawn 25 detik setiap kali memasuki scene gameplay!
        GrantSpawnProtection(SpawnProtectionDuration, showToast: false);
    }

    public static void GrantSpawnProtection(float durationSeconds = SpawnProtectionDuration, bool showToast = true)
    {
        if (!Application.isPlaying) return;
        if (Instance == null)
        {
            var go = new GameObject("EldaraProtectionSystem");
            Instance = go.AddComponent<EldaraProtectionSystem>();
        }
        Instance.spawnProtectionTimer = Mathf.Max(Instance.spawnProtectionTimer, durationSeconds);
        if (showToast)
            InventoryUI.ShowToast($"<color=#7CFFAE>🛡 PROTEKSI KARAKTER AKTIF ({Mathf.CeilToInt(durationSeconds)} detik)!</color> Kamu kebal dari serangan monster.");
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildHud();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (canvasGo != null) Destroy(canvasGo);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }

        // 1. Countdown Proteksi Spawn / Respawn 25 detik
        if (spawnProtectionTimer > 0f)
        {
            float prev = spawnProtectionTimer;
            spawnProtectionTimer = Mathf.Max(0f, spawnProtectionTimer - dt);
            if (prev > 0f && spawnProtectionTimer <= 0f)
                InventoryUI.ShowToast("<color=#FFD166>🛡 Proteksi awal spawn (25 detik) telah berakhir. Tetap waspada!</color>");
        }

        // 2. Cek apakah pemain berada di dalam Zona Aman Desa Eldara (kecuali saat Raid Goblin!)
        bool villageProtected = IsVillageSafeZoneActive;
        if (villageProtected && playerTr != null)
        {
            playerInsideSafeVillage = SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(playerTr.position.x, playerTr.position.z);
        }
        else
        {
            playerInsideSafeVillage = false;
        }

        // 3. Penjaga Perisai Desa: dorong keluar mob jahat liar yang masuk ke Desa Eldara saat tidak Raid Goblin!
        if (villageProtected && Time.time >= nextVillageSweepTime)
        {
            nextVillageSweepTime = Time.time + 0.55f;
            RepelHostilesFromProtectedVillage();
        }

        // 4. Perbarui HUD status proteksi
        UpdateHud(dt);
    }

    private static void RepelHostilesFromProtectedVillage()
    {
        var hostiles = FindObjectsByType<HostileMobBase>(FindObjectsSortMode.None);
        for (int i = 0; i < hostiles.Length; i++)
        {
            var mob = hostiles[i];
            if (mob == null || mob.IsMobDead || !mob.gameObject.activeInHierarchy) continue;

            Vector3 p = mob.transform.position;
            if (!SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z)) continue;

            // Dorong mob liar ke luar batas desa (radius aman ~104m dari pusat Alun-Alun 0,0)
            Vector2 outXZ = new Vector2(p.x, p.z);
            if (outXZ.sqrMagnitude < 1f) outXZ = new Vector2(0f, -1f);
            outXZ = outXZ.normalized * 106f;

            float gy = SmoothMinecraftWorldGenerator.SampleHeight(outXZ.x, outXZ.y);
            Vector3 safeOutPos = new Vector3(outXZ.x, gy + 0.2f, outXZ.y);

            EldaraGameplayFx.SpawnBurst(p + Vector3.up * 1.0f,
                new Color(0.35f, 0.96f, 0.72f), new Color(1.00f, 0.90f, 0.42f), 10, 3.2f, 0.09f, 0.45f);
            mob.transform.position = safeOutPos;
        }
    }

    private void BuildHud()
    {
        canvasGo = new GameObject("EldaraProtection_Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 43;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var rootGo = new GameObject("ProtectionBanner", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        rootGo.transform.SetParent(canvasGo.transform, false);
        bannerGroup = rootGo.GetComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.interactable = false;
        bannerGroup.blocksRaycasts = false;

        var rt = rootGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot     = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -72f);
        rt.sizeDelta = new Vector2(390f, 32f);

        bannerBg = rootGo.GetComponent<Image>();
        bannerBg.color = new Color(0.05f, 0.16f, 0.12f, 0.78f);
        bannerBg.raycastTarget = false;

        var txtGo = new GameObject("ProtectionText", typeof(RectTransform));
        txtGo.transform.SetParent(rootGo.transform, false);
        var trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(10f, 0f); trt.offsetMax = new Vector2(-10f, 0f);
        bannerText = txtGo.AddComponent<TextMeshProUGUI>();
        bannerText.fontSize = 14.5f;
        bannerText.fontStyle = FontStyles.Bold;
        bannerText.alignment = TextAlignmentOptions.Center;
        bannerText.raycastTarget = false;
    }

    private void UpdateHud(float dt)
    {
        if (bannerGroup == null || bannerText == null) return;

        bool uiBlocking =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen ||
            EldaraWitchHouseAndShop.IsShopOpen ||
            EldaraCinematicCutscenePlayer.IsPlayingCutscene;

        bool showSpawn = spawnProtectionTimer > 0f;
        bool showVillage = !showSpawn && playerInsideSafeVillage;
        bool show = !uiBlocking && (showSpawn || showVillage);

        bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, show ? 1f : 0f, dt * 5.5f);
        if (bannerGroup.alpha <= 0.01f) return;

        if (showSpawn)
        {
            bannerBg.color = new Color(0.06f, 0.22f, 0.14f, 0.84f);
            bannerText.color = new Color(0.56f, 1.00f, 0.76f);
            bannerText.text = $"🛡 PROTEKSI SPAWN AKTIF ({Mathf.CeilToInt(spawnProtectionTimer)} dtk)";
        }
        else if (showVillage)
        {
            bannerBg.color = new Color(0.06f, 0.14f, 0.22f, 0.72f);
            bannerText.color = new Color(0.68f, 0.90f, 1.00f);
            bannerText.text = "🛡 PROTEKSI DESA ELDARA (ZONA AMAN)";
        }
    }
}
