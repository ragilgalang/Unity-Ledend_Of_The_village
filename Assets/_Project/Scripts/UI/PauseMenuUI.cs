using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Menu Pause / Jeda Permainan untuk Legenda Desa Eldara.
/// - Terbuka otomatis saat menekan ESC atau Q.
/// - Menjeda waktu (Time.timeScale = 0), membuka kunci mouse, dan mengunci input pemain.
/// - Tombol: Lanjutkan, Ulangi Hari Ini, Pengaturan, Menu Utama, Keluar.
/// - Sub-panel Pengaturan: Volume Audio, Sensitivitas Kamera, Mode Kamera, dan Jarak Render.
/// - Otomatis terpasang di semua scene gameplay (SampleScene & SwampBiome).
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public static PauseMenuUI Instance { get; private set; }

    [Header("Status")]
    [SerializeField] bool isPaused = false;
    public bool IsPaused => isPaused;

    // Komponen UI
    GameObject canvasGo;
    GameObject pauseRoot;
    GameObject mainCard;
    GameObject settingsCard;
    EldaraSettingsPanelUI settingsUI;

    Button saveBtn;
    Button quitBtn;

    float pausedAtUnscaledTime = -10f;
    float quitConfirmExpireTime = -10f;
    float saveFeedbackExpireTime = -10f;

    Font uiFont;
    Color goldColor   = new Color(0.96f, 0.80f, 0.40f, 1f);
    Color cardColor   = new Color(0.04f, 0.06f, 0.12f, 0.94f);
    Color btnColor    = new Color(0.08f, 0.11f, 0.20f, 0.95f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (Instance != null)
            {
                Instance.SetPaused(false);
                if (Instance.canvasGo != null)
                {
                    var cv = Instance.canvasGo.GetComponent<Canvas>();
                    if (cv) cv.enabled = false;
                    Instance.canvasGo.SetActive(false);
                }
            }
        }
        else
        {
            var ui = EnsureExists();
            if (ui != null)
            {
                ui.OnGameplaySceneLoaded();
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInit()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "MainMenu") return; // Jangan pasang di scene Main Menu

        var ui = EnsureExists();
        if (ui != null)
        {
            ui.OnGameplaySceneLoaded();
        }
    }

    public static PauseMenuUI EnsureExists()
    {
        if (Instance != null) return Instance;

        var existing = FindFirstObjectByType<PauseMenuUI>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var go = new GameObject("PauseMenuController");
        DontDestroyOnLoad(go);
        var comp = go.AddComponent<PauseMenuUI>();
        return comp;
    }

    public void OnGameplaySceneLoaded()
    {
        isPaused = false;
        Time.timeScale = 1f;

        if (canvasGo != null)
        {
            canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }
        else
        {
            BuildPauseUI();
        }

        if (pauseRoot != null) pauseRoot.SetActive(false);
        if (settingsCard != null) settingsCard.SetActive(false);
        if (mainCard != null) mainCard.SetActive(true);

        EnsureEventSystem();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!uiFont) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        EnsureEventSystem();
        BuildPauseUI();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        SetPaused(false);
    }

    void Update()
    {
        // Jangan buka pause jika sedang berada di scene Main Menu
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (isPaused) isPaused = false;
            if (canvasGo != null && canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        // Reset teks konfirmasi tombol keluar jika sudah lewat 3.5 detik
        if (quitConfirmExpireTime > 0f && Time.unscaledTime > quitConfirmExpireTime)
        {
            ResetQuitConfirm();
        }
        if (saveFeedbackExpireTime > 0f && Time.unscaledTime > saveFeedbackExpireTime)
        {
            ResetSaveButtonLabel();
        }

        if (EldaraSettingsPanelUI.ShouldBlockEscapeClose) return;

        // Jika Konsol Command atau Peta Dunia sedang terbuka (atau baru saja ditutup dengan ESC di frame ini), jangan buka Pause
        if (!isPaused && (EldaraCommandConsoleUI.IsAnyOpen || EldaraCommandConsoleUI.ConsumedEscapeThisFrame ||
                          EldaraWorldMapUI.IsFullMapOpen || EldaraWorldMapUI.ConsumedEscapeThisFrame))
            return;

        bool toggle = false;
        var kb = Keyboard.current;
        if (kb != null)
        {
            bool modifierHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed
                             || kb.leftAltKey.isPressed  || kb.rightAltKey.isPressed;
            var dropBind = EldaraInputBindings.GetBinding(ControlAction.DropItem);
            bool qUsedByDrop = !isPaused && dropBind.kind == InputBindingKind.Key && dropBind.key == Key.Q;
            toggle |= kb.escapeKey.wasPressedThisFrame || (!modifierHeld && !qUsedByDrop && kb.qKey.wasPressedThisFrame);
        }
#if !ENABLE_INPUT_SYSTEM
        toggle |= Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q);
#endif

        if (toggle)
        {
            // Jika tas / kerajinan / jurnal misi sedang terbuka, tombol ESC / Q menutupnya terlebih dahulu
            if (!isPaused && EldaraWitchHouseAndShop.IsShopOpen)
            {
                EldaraWitchHouseAndShop.CloseShopIfOpen();
                return;
            }
            if (!isPaused && MissionDirectionGuideHUD.IsJournalOpen && MissionDirectionGuideHUD.Instance != null)
            {
                MissionDirectionGuideHUD.Instance.SetJournalOpen(false);
                return;
            }
            if (!isPaused && EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen)
            {
                EldaraCraftingUI.Instance.Close();
                return;
            }
            if (!isPaused && InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
            {
                InventoryUI.Instance.Close();
                return;
            }

            // Jika panel pengaturan di dalam pause sedang terbuka, tombol ESC / Q kembali ke kartu menu utama
            if (isPaused && settingsCard != null && settingsCard.activeSelf)
            {
                OpenSettings(false);
                return;
            }

            // Jika sedang ada dialog NPC yang aktif, biarkan dialog manager yang menangani ESC terlebih dahulu
            if (!isPaused && DialogueManager.Instance != null && DialogueManager.Instance.IsActive)
                return;

            TogglePause();
        }
    }

    public void TogglePause()
    {
        SetPaused(!isPaused);
    }

    public void SetPaused(bool paused)
    {
        isPaused = paused;
        Time.timeScale = isPaused ? 0f : 1f;

        // Pastikan Canvas parent selalu aktif agar menu pause pasti terlihat
        if (canvasGo != null)
        {
            if (!canvasGo.activeSelf) canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv && !cv.enabled) cv.enabled = true;
        }

        if (pauseRoot != null)
            pauseRoot.SetActive(isPaused);

        if (isPaused)
        {
            pausedAtUnscaledTime = Time.unscaledTime;
            ResetQuitConfirm();
            ResetSaveButtonLabel();
            OpenSettings(false); // Selalu mulai dari menu pause utama
            UpdateSettingsValues();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }
        else
        {
            ResetQuitConfirm();
        }

        // Kunci / buka kursor mouse
        Cursor.lockState = isPaused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible   = isPaused;

        // Kunci input kontrol pemain
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null)
            player.inputLocked = isPaused;

        // Sinkronkan dengan GameManager jika ada
        if (GameManager.Instance != null && GameManager.Instance.IsPaused != isPaused)
            GameManager.Instance.SetPaused(isPaused);
    }

    public void Resume()
    {
        SetPaused(false);
    }

    public void Retry()
    {
        if (Time.unscaledTime - pausedAtUnscaledTime < 0.40f) return;

        // 1. Hapus file save dunia aktif agar game benar-benar mulai ulang dari Hari ke-1, Desa Eldara, HP penuh, & tas kosong!
        try
        {
            string savePath = EldaraWorldStore.GetActiveSaveFilePath();
            if (!string.IsNullOrEmpty(savePath) && System.IO.File.Exists(savePath))
                System.IO.File.Delete(savePath);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[PauseMenuUI] Gagal menghapus file save saat Ulangi Scene: {ex.Message}");
        }

        // 2. Reset seluruh status Relic semua Bioma & Kuil Agung di PlayerPrefs agar SEMUA Relic muncul kembali!
        ResetAllRelicProgressForActiveWorld();

        // 3. Reset state manager DontDestroyOnLoad (Inventaris, Cerita Serangan Goblin, Hari/Waktu)
        if (Inventory.Instance != null)
            Inventory.Instance.Load(null, null);
        if (EldaraGoblinRaidDirector.Instance != null)
            EldaraGoblinRaidDirector.Instance.ResetStoryEvents();
        if (DayNightCycle.Instance != null)
            DayNightCycle.Instance.SetTime(8.0f, 1);

        SetPaused(false);
        Time.timeScale = 1f;

        // 4. Muat ulang dari awal game (SampleScene) agar benar-benar kembali ke awal petualangan
        SceneManager.LoadScene("SampleScene");
    }

    private static void ResetAllRelicProgressForActiveWorld()
    {
        string activeWid = (EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id))
            ? EldaraWorldStore.ActiveWorld.id : "default";

        string[] wids = activeWid == "default" ? new[] { "default" } : new[] { activeWid, "default" };
        string[] templeSlotIds =
        {
            "relic_desert", "relic_swamp", "relic_goblin", "relic_jungle",
            "relic_sakura", "relic_ocean", "relic_pale"
        };

        for (int w = 0; w < wids.Length; w++)
        {
            string wid = wids[w];
            // Desert Temple (segel + 8 altar + relic ruang bawah tanah)
            PlayerPrefs.DeleteKey($"Eldara_DesertShaftSealOpened_{wid}");
            PlayerPrefs.DeleteKey($"Eldara_DesertBasementRelic_{wid}_Collected");
            PlayerPrefs.DeleteKey($"Eldara_DesertTrueRelic_{wid}_RandomMask");
            for (int i = 0; i < 12; i++)
                PlayerPrefs.DeleteKey($"Eldara_DesertTrueRelic_{wid}_{i}");

            // Relic semua bioma lainnya
            PlayerPrefs.DeleteKey($"Eldara_SwampSanctuaryRelic_{wid}_Collected");
            PlayerPrefs.DeleteKey($"Eldara_GoblinBiomeRelic_{wid}_Collected");
            PlayerPrefs.DeleteKey($"Eldara_JungleShrineRelic_{wid}_Collected");
            PlayerPrefs.DeleteKey($"Eldara_RelicSakura_{wid}_Collected");
            PlayerPrefs.DeleteKey($"Eldara_RelicOcean_{wid}_Collected");
            PlayerPrefs.DeleteKey($"Eldara_RelicPale_{wid}_Collected");

            // Kuil Agung 7 Relic + Relic Agung Eldara + Kunci Portal Rawa (Raja Goblin)
            for (int s = 0; s < templeSlotIds.Length; s++)
                PlayerPrefs.DeleteKey($"Eldara_GrandTemple_{wid}_{templeSlotIds[s]}");
            PlayerPrefs.DeleteKey($"Eldara_GrandRelic_{wid}_Collected");
            PlayerPrefs.DeleteKey($"Eldara_GoblinKingDefeated_{wid}");
        }
        PlayerPrefs.Save();
    }

    public void SaveNow()
    {
        if (Time.unscaledTime - pausedAtUnscaledTime < 0.25f) return;
        bool ok = SaveSystem.TrySaveActiveWorld(showToast: true);
        if (saveBtn != null)
        {
            var txt = saveBtn.GetComponentInChildren<Text>();
            if (txt != null)
                txt.text = ok ? "✓   DUNIA TERSIMPAN!" : "⚠   GAGAL MENYIMPAN";
            saveFeedbackExpireTime = Time.unscaledTime + 2.5f;
        }
    }

    void ResetSaveButtonLabel()
    {
        saveFeedbackExpireTime = -10f;
        if (saveBtn != null)
        {
            var txt = saveBtn.GetComponentInChildren<Text>();
            if (txt != null) txt.text = "✦   SIMPAN DUNIA";
        }
    }

    public void ReturnToMainMenu()
    {
        if (Time.unscaledTime - pausedAtUnscaledTime < 0.40f) return;
        SaveSystem.TrySaveActiveWorld(showToast: false);
        SetPaused(false);
        if (canvasGo != null)
        {
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = false;
            canvasGo.SetActive(false);
        }
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
        SceneManager.LoadScene("MainMenu");
    }

    void ResetQuitConfirm()
    {
        quitConfirmExpireTime = -10f;
        if (quitBtn != null)
        {
            var txt = quitBtn.GetComponentInChildren<Text>();
            if (txt != null) txt.text = "✕   KELUAR KE DESKTOP";
        }
    }

    public void OnQuitButtonClicked()
    {
        // Cegah klik/input tak sengaja di frame yang sama saat menu pause baru dibuka
        if (Time.unscaledTime - pausedAtUnscaledTime < 0.45f) return;

        // Konfirmasi 2 klik agar tombol Keluar tidak pernah menghentikan game secara tak sengaja
        if (Time.unscaledTime > quitConfirmExpireTime)
        {
            quitConfirmExpireTime = Time.unscaledTime + 3.5f;
            if (quitBtn != null)
            {
                var txt = quitBtn.GetComponentInChildren<Text>();
                if (txt != null) txt.text = "⚠  YAKIN KELUAR? KLIK LAGI";
            }
            return;
        }

        QuitGame();
    }

    bool isQuitting;

    public void QuitGame()
    {
        if (isQuitting) return;
        isQuitting = true;
        Debug.Log("[PauseMenuUI] Keluar dari permainan (QuitGame dikonfirmasi oleh pemain).");
        SaveSystem.TrySaveActiveWorld(showToast: false);
        PlayerPrefs.Save();

        SetPaused(false);
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OpenSettings(bool open)
    {
        if (settingsCard != null) settingsCard.SetActive(open);
        if (mainCard != null)     mainCard.SetActive(!open);
        ResetQuitConfirm();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        if (open) UpdateSettingsValues();
        else PlayerPrefs.Save();
    }

    void EnsureEventSystem()
    {
        var es = FindFirstObjectByType<EventSystem>();
        if (!es)
        {
            var esGo = new GameObject("EventSystem");
            es = esGo.AddComponent<EventSystem>();
        }

#if ENABLE_INPUT_SYSTEM
        var oldMod = es.GetComponent<StandaloneInputModule>();
        if (oldMod != null)
        {
            oldMod.enabled = false;
            if (Application.isPlaying) Destroy(oldMod); else DestroyImmediate(oldMod);
        }

        var inputMod = es.GetComponent<InputSystemUIInputModule>();
        if (!inputMod) inputMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
        if (inputMod.actionsAsset == null) inputMod.AssignDefaultActions();
#endif
    }

    void BuildPauseUI()
    {
        if (canvasGo != null) return;

        // Buat Canvas khusus Pause Menu (sorting order tinggi agar selalu di atas)
        canvasGo = new GameObject("PauseMenuCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight  = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        pauseRoot = MakePanel("PauseRoot", canvasGo.transform);

        // 1. Dim Background Overlay
        var dim = MakeImage("DimOverlay", pauseRoot.transform, new Color(0.02f, 0.03f, 0.06f, 0.78f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true; // Tangkap klik agar tidak bocor ke game saat pause

        // 2. Main Pause Card
        BuildMainCard(pauseRoot.transform);

        // 3. Settings Card
        BuildSettingsCard(pauseRoot.transform);

        pauseRoot.SetActive(false);
    }

    void BuildMainCard(Transform parent)
    {
        mainCard = MakePanel("MainCard", parent);
        Center(mainCard.GetComponent<RectTransform>(), new Vector2(560, 650), Vector2.zero);

        // Background box kartu
        var box = MakeImage("Box", mainCard.transform, cardColor);
        Stretch(box.rectTransform);
        var outl = box.gameObject.AddComponent<Outline>();
        outl.effectColor    = new Color(0.88f, 0.74f, 0.38f, 0.85f);
        outl.effectDistance = new Vector2(2, -2);
        var sh = box.gameObject.AddComponent<Shadow>();
        sh.effectColor    = new Color(0, 0, 0, 0.85f);
        sh.effectDistance = new Vector2(4, -4);

        // Header Title
        var title = MakeText("Title", mainCard.transform, "✦  PERMAINAN DIJEDA  ✦", 36, goldColor, FontStyle.Bold);
        Center(title.rectTransform, new Vector2(500, 50), new Vector2(0, 268));
        var tOutl = title.gameObject.AddComponent<Outline>();
        tOutl.effectColor = new Color(0.35f, 0.20f, 0.05f, 0.9f);
        tOutl.effectDistance = new Vector2(1.5f, -1.5f);

        // Garis Pembatas
        var line = MakeText("Divider", mainCard.transform, "───────────  ❖  ───────────", 16, new Color(1f, 0.85f, 0.5f, 0.6f), FontStyle.Normal);
        Center(line.rectTransform, new Vector2(400, 24), new Vector2(0, 232));

        // Tombol-Tombol
        float startY = 170f;
        float gap    = 72f;

        MakeButton("ResumeBtn",   mainCard.transform, "▶   LANJUTKAN",            new Vector2(0, startY - gap * 0), new Vector2(460, 56), 23).onClick.AddListener(Resume);
        saveBtn = MakeButton("SaveBtn", mainCard.transform, "✦   SIMPAN DUNIA",   new Vector2(0, startY - gap * 1), new Vector2(460, 56), 23);
        saveBtn.onClick.AddListener(SaveNow);
        MakeButton("RetryBtn",    mainCard.transform, "⟳   ULANGI SCENE",         new Vector2(0, startY - gap * 2), new Vector2(460, 56), 23).onClick.AddListener(Retry);
        MakeButton("SettingsBtn", mainCard.transform, "⚙   PENGATURAN",           new Vector2(0, startY - gap * 3), new Vector2(460, 56), 23).onClick.AddListener(() => OpenSettings(true));
        MakeButton("MenuBtn",     mainCard.transform, "⌂   SIMPAN & MENU UTAMA",  new Vector2(0, startY - gap * 4), new Vector2(460, 56), 23).onClick.AddListener(ReturnToMainMenu);
        quitBtn = MakeButton("QuitBtn", mainCard.transform, "✕   KELUAR KE DESKTOP", new Vector2(0, startY - gap * 5), new Vector2(460, 56), 23);
        quitBtn.onClick.AddListener(OnQuitButtonClicked);

        var hint = MakeText("Hint", mainCard.transform, "Tekan ESC atau Q untuk melanjutkan  •  F5 Simpan Cepat", 15, new Color(0.85f, 0.85f, 0.85f, 0.62f), FontStyle.Italic);
        Center(hint.rectTransform, new Vector2(460, 30), new Vector2(0, -284));
    }

    void BuildSettingsCard(Transform parent)
    {
        settingsUI = EldaraSettingsPanelUI.Create(parent, () => OpenSettings(false));
        settingsCard = settingsUI.gameObject;
        settingsCard.SetActive(false);
    }

    void UpdateSettingsValues()
    {
        if (settingsUI != null)
            settingsUI.RefreshFromPrefs(instantToggles: true);
    }

    // ───────────────────────────────────────────────────────────────────────
    //  FACTORY UI PRIMITIVES
    // ───────────────────────────────────────────────────────────────────────
    GameObject MakePanel(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>());
        return go;
    }

    Image MakeImage(string name, Transform parent, Color c)
    {
        var go  = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = c;
        return img;
    }

    Text MakeText(string name, Transform parent, string content, int size, Color c, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t  = go.GetComponent<Text>();
        t.font      = uiFont;
        t.text      = content;
        t.fontSize  = size;
        t.fontStyle = style;
        t.color     = c;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Button MakeButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, int fontSize)
    {
        var img = MakeImage(name, parent, btnColor);
        Center(img.rectTransform, size, pos);

        var sh = img.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0.05f, 0.75f);
        sh.effectDistance = new Vector2(3, -3);

        var outl = img.gameObject.AddComponent<Outline>();
        outl.effectColor    = new Color(0.88f, 0.74f, 0.38f, 0.85f);
        outl.effectDistance = new Vector2(1.5f, -1.5f);

        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None; // Cegah navigasi keyboard tak sengaja memilih/menekan tombol Keluar
        btn.navigation = nav;

        var cb = btn.colors;
        cb.normalColor      = Color.white;
        cb.highlightedColor = new Color(1.2f, 1.05f, 0.60f, 1f);
        cb.pressedColor     = new Color(0.65f, 0.45f, 0.15f, 1f);
        cb.selectedColor    = Color.white;
        cb.fadeDuration     = 0.10f;
        btn.colors = cb;

        var t = MakeText("Label", img.transform, label, fontSize, new Color(1f, 0.92f, 0.65f, 1f), FontStyle.Bold);
        t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.85f);
        Stretch(t.rectTransform);

        return btn;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Center(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }
}
