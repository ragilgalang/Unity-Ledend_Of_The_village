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

    // Teks & Slider Pengaturan
    Text volumeLabel;
    Text sensLabel;
    Text chunkLabel;
    Button camModeBtn;
    Button qualityBtn;
    Button natureMotionBtn;
    Button coordinatesBtn;
    Button daysPlayedBtn;
    Button quitBtn;
    Slider volumeSlider;
    Slider sensSlider;

    float pausedAtUnscaledTime = -10f;
    float quitConfirmExpireTime = -10f;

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

        bool toggle = false;
        var kb = Keyboard.current;
        if (kb != null)
        {
            bool modifierHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed
                             || kb.leftAltKey.isPressed  || kb.rightAltKey.isPressed;
            toggle |= kb.escapeKey.wasPressedThisFrame || (!modifierHeld && kb.qKey.wasPressedThisFrame);
        }
#if !ENABLE_INPUT_SYSTEM
        toggle |= Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q);
#endif

        if (toggle)
        {
            // Jika tas / kerajinan sedang terbuka, tombol ESC / Q menutupnya terlebih dahulu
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
        SetPaused(false);
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ReturnToMainMenu()
    {
        if (Time.unscaledTime - pausedAtUnscaledTime < 0.40f) return;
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

    public void QuitGame()
    {
        Debug.Log("[PauseMenuUI] Keluar dari permainan (QuitGame dikonfirmasi oleh pemain).");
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
        Center(mainCard.GetComponent<RectTransform>(), new Vector2(560, 620), Vector2.zero);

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
        Center(title.rectTransform, new Vector2(500, 50), new Vector2(0, 240));
        var tOutl = title.gameObject.AddComponent<Outline>();
        tOutl.effectColor = new Color(0.35f, 0.20f, 0.05f, 0.9f);
        tOutl.effectDistance = new Vector2(1.5f, -1.5f);

        // Garis Pembatas
        var line = MakeText("Divider", mainCard.transform, "───────────  ❖  ───────────", 16, new Color(1f, 0.85f, 0.5f, 0.6f), FontStyle.Normal);
        Center(line.rectTransform, new Vector2(400, 24), new Vector2(0, 205));

        // Tombol-Tombol
        float startY = 145f;
        float gap    = 75f;

        MakeButton("ResumeBtn",   mainCard.transform, "▶   LANJUTKAN",            new Vector2(0, startY - gap * 0), new Vector2(460, 60), 24).onClick.AddListener(Resume);
        MakeButton("RetryBtn",    mainCard.transform, "⟳   ULANGI SCENE",         new Vector2(0, startY - gap * 1), new Vector2(460, 60), 24).onClick.AddListener(Retry);
        MakeButton("SettingsBtn", mainCard.transform, "⚙   PENGATURAN",           new Vector2(0, startY - gap * 2), new Vector2(460, 60), 24).onClick.AddListener(() => OpenSettings(true));
        MakeButton("MenuBtn",     mainCard.transform, "⌂   KEMBALI KE MENU UTAMA", new Vector2(0, startY - gap * 3), new Vector2(460, 60), 24).onClick.AddListener(ReturnToMainMenu);
        quitBtn = MakeButton("QuitBtn", mainCard.transform, "✕   KELUAR KE DESKTOP", new Vector2(0, startY - gap * 4), new Vector2(460, 60), 24);
        quitBtn.onClick.AddListener(OnQuitButtonClicked);

        var hint = MakeText("Hint", mainCard.transform, "Tekan ESC atau Q untuk melanjutkan", 16, new Color(0.85f, 0.85f, 0.85f, 0.6f), FontStyle.Italic);
        Center(hint.rectTransform, new Vector2(400, 30), new Vector2(0, -265));
    }

    void BuildSettingsCard(Transform parent)
    {
        settingsCard = MakePanel("SettingsCard", parent);
        Center(settingsCard.GetComponent<RectTransform>(), new Vector2(680, 844), Vector2.zero);

        var box = MakeImage("Box", settingsCard.transform, cardColor);
        Stretch(box.rectTransform);
        var outl = box.gameObject.AddComponent<Outline>();
        outl.effectColor    = goldColor;
        outl.effectDistance = new Vector2(2, -2);
        var sh = box.gameObject.AddComponent<Shadow>();
        sh.effectColor    = new Color(0, 0, 0, 0.85f);
        sh.effectDistance = new Vector2(4, -4);

        // Header Title
        var title = MakeText("Title", settingsCard.transform, "⚙  PENGATURAN", 36, goldColor, FontStyle.Bold);
        Center(title.rectTransform, new Vector2(500, 50), new Vector2(0, 352));

        var line = MakeText("Divider", settingsCard.transform, "───────────  ❖  ───────────", 16, new Color(1f, 0.85f, 0.5f, 0.6f), FontStyle.Normal);
        Center(line.rectTransform, new Vector2(400, 24), new Vector2(0, 318));

        // 1. Slider Volume
        float curVol = PlayerPrefs.GetFloat("eldara_volume", 1f);
        volumeLabel = MakeText("VolLabel", settingsCard.transform, $"Volume Suara: {Mathf.RoundToInt(curVol * 100)}%", 22, Color.white, FontStyle.Normal);
        Center(volumeLabel.rectTransform, new Vector2(520, 30), new Vector2(0, 276));

        volumeSlider = MakeSlider("VolSlider", settingsCard.transform, new Vector2(0, 242), new Vector2(480, 28), 0f, 1f, curVol);
        volumeSlider.onValueChanged.AddListener(v =>
        {
            AudioListener.volume = v;
            PlayerPrefs.SetFloat("eldara_volume", v);
            volumeLabel.text = $"Volume Suara: {Mathf.RoundToInt(v * 100)}%";
        });

        // 2. Slider Sensitivitas Kamera
        float curSens = PlayerPrefs.GetFloat("eldara_cam_sensitivity", 0.12f);
        sensLabel = MakeText("SensLabel", settingsCard.transform, $"Sensitivitas Mouse: {Mathf.RoundToInt((curSens / 0.12f) * 100)}%", 22, Color.white, FontStyle.Normal);
        Center(sensLabel.rectTransform, new Vector2(520, 30), new Vector2(0, 192));

        sensSlider = MakeSlider("SensSlider", settingsCard.transform, new Vector2(0, 158), new Vector2(480, 28), 0.03f, 0.36f, curSens);
        sensSlider.onValueChanged.AddListener(s =>
        {
            PlayerPrefs.SetFloat("eldara_cam_sensitivity", s);
            sensLabel.text = $"Sensitivitas Mouse: {Mathf.RoundToInt((s / 0.12f) * 100)}%";
            if (CameraRig.Instance != null) CameraRig.Instance.Sensitivity = s;
        });

        // 3. Baris Sudut Pandang Kamera & Kualitas Grafis PC
        int curCamMode = PlayerPrefs.GetInt("eldara_cam_mode", 1);
        var camLabel = MakeText("CamLabel", settingsCard.transform, "Mode Kamera", 20, Color.white, FontStyle.Normal);
        Center(camLabel.rectTransform, new Vector2(240, 28), new Vector2(-132, 108));

        camModeBtn = MakeButton("CamModeBtn", settingsCard.transform, FormatCameraMode(curCamMode), new Vector2(-132, 70), new Vector2(242, 46), 17);
        camModeBtn.onClick.AddListener(() =>
        {
            int mode = PlayerPrefs.GetInt("eldara_cam_mode", 1);
            mode = (mode + 1) % 3;
            PlayerPrefs.SetInt("eldara_cam_mode", mode);
            camModeBtn.GetComponentInChildren<Text>().text = FormatCameraMode(mode);
            if (CameraRig.Instance != null) CameraRig.Instance.SetMode((CameraMode)mode);
        });

        var qualLabel = MakeText("QualLabel", settingsCard.transform, "Kualitas Grafis", 20, Color.white, FontStyle.Normal);
        Center(qualLabel.rectTransform, new Vector2(240, 28), new Vector2(132, 108));

        qualityBtn = MakeButton("QualityBtn", settingsCard.transform, GraphicsQualityManager.GetCurrentDisplayName(), new Vector2(132, 70), new Vector2(242, 46), 18);
        qualityBtn.onClick.AddListener(() =>
        {
            GraphicsQualityManager.CycleNextTier();
            qualityBtn.GetComponentInChildren<Text>().text = GraphicsQualityManager.GetCurrentDisplayName();
        });

        // 4. Tombol Jarak Render Chunk
        int curChunk = PlayerPrefs.GetInt("eldara_chunk_distance", 4);
        chunkLabel = MakeText("ChunkLabel", settingsCard.transform, FormatChunk(curChunk), 21, Color.white, FontStyle.Normal);
        Center(chunkLabel.rectTransform, new Vector2(540, 30), new Vector2(0, 18));

        var chunkBtn = MakeButton("ChunkBtn", settingsCard.transform, "GANTI JARAK RENDER", new Vector2(0, -20), new Vector2(500, 44), 18);
        chunkBtn.onClick.AddListener(() =>
        {
            int c = PlayerPrefs.GetInt("eldara_chunk_distance", 4);
            c = c switch { <= 2 => 4, <= 4 => 6, <= 6 => 8, _ => 2 };
            PlayerPrefs.SetInt("eldara_chunk_distance", c);
            chunkLabel.text = FormatChunk(c);
            if (ChunkRenderDistance.Instance != null) ChunkRenderDistance.Instance.SetRenderDistance(c);
        });

        // 5. Shader & Gerak Alam (Pohon, Rumput, Bunga, Sungai)
        bool curNature = NatureShaderSettings.IsMotionEnabled;
        natureMotionBtn = MakeButton("NatureMotionBtn", settingsCard.transform, FormatNatureMotion(curNature), new Vector2(0, -74), new Vector2(500, 44), 17);
        natureMotionBtn.onClick.AddListener(() =>
        {
            bool next = !NatureShaderSettings.IsMotionEnabled;
            NatureShaderSettings.SetMotionEnabled(next);
            natureMotionBtn.GetComponentInChildren<Text>().text = FormatNatureMotion(next);
        });

        // 6. Tampilkan Koordinat (Seperti Minecraft)
        bool curCoord = CoordinatesHUD.IsEnabled;
        coordinatesBtn = MakeButton("CoordinatesBtn", settingsCard.transform, FormatCoordinates(curCoord), new Vector2(0, -128), new Vector2(500, 44), 17);
        coordinatesBtn.onClick.AddListener(() =>
        {
            bool next = !CoordinatesHUD.IsEnabled;
            CoordinatesHUD.SetEnabled(next);
            coordinatesBtn.GetComponentInChildren<Text>().text = FormatCoordinates(next);
        });

        // 7. Tampilkan Jumlah Hari Bermain
        bool curDays = CoordinatesHUD.IsDaysPlayedEnabled;
        daysPlayedBtn = MakeButton("DaysPlayedBtn", settingsCard.transform, FormatDaysPlayed(curDays), new Vector2(0, -182), new Vector2(500, 44), 17);
        daysPlayedBtn.onClick.AddListener(() =>
        {
            bool next = !CoordinatesHUD.IsDaysPlayedEnabled;
            CoordinatesHUD.SetDaysPlayedEnabled(next);
            daysPlayedBtn.GetComponentInChildren<Text>().text = FormatDaysPlayed(next);
        });

        // 8. Layar Penuh
        bool curFs = PlayerPrefs.GetInt("eldara_fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        var fsBtn = MakeButton("FSBtn", settingsCard.transform, curFs ? "🖥  MODE LAYAR: PENUH" : "🗖  MODE LAYAR: JENDELA", new Vector2(0, -236), new Vector2(500, 44), 18);
        fsBtn.onClick.AddListener(() =>
        {
            bool nextFs = PlayerPrefs.GetInt("eldara_fullscreen", Screen.fullScreen ? 1 : 0) != 1;
            EldaraMainMenu.SetFullscreen(nextFs);
            fsBtn.GetComponentInChildren<Text>().text = nextFs ? "🖥  MODE LAYAR: PENUH" : "🗖  MODE LAYAR: JENDELA";
        });

        // Tombol Kembali
        MakeButton("BackBtn", settingsCard.transform, "←  KEMBALI", new Vector2(0, -334), new Vector2(360, 52), 22).onClick.AddListener(() =>
        {
            PlayerPrefs.Save();
            OpenSettings(false);
        });

        settingsCard.SetActive(false);
    }

    void UpdateSettingsValues()
    {
        float vol = PlayerPrefs.GetFloat("eldara_volume", AudioListener.volume);
        if (volumeSlider) volumeSlider.SetValueWithoutNotify(vol);
        if (volumeLabel)  volumeLabel.text  = $"Volume Suara: {Mathf.RoundToInt(vol * 100)}%";

        float sens = PlayerPrefs.GetFloat("eldara_cam_sensitivity", 0.12f);
        if (sensSlider) sensSlider.SetValueWithoutNotify(sens);
        if (sensLabel)  sensLabel.text  = $"Sensitivitas Mouse: {Mathf.RoundToInt((sens / 0.12f) * 100)}%";

        int camMode = PlayerPrefs.GetInt("eldara_cam_mode", 1);
        if (camModeBtn) camModeBtn.GetComponentInChildren<Text>().text = FormatCameraMode(camMode);

        int chunks = PlayerPrefs.GetInt("eldara_chunk_distance", 4);
        if (chunkLabel) chunkLabel.text = FormatChunk(chunks);

        if (qualityBtn) qualityBtn.GetComponentInChildren<Text>().text = GraphicsQualityManager.GetCurrentDisplayName();
        if (natureMotionBtn) natureMotionBtn.GetComponentInChildren<Text>().text = FormatNatureMotion(NatureShaderSettings.IsMotionEnabled);
        if (coordinatesBtn) coordinatesBtn.GetComponentInChildren<Text>().text = FormatCoordinates(CoordinatesHUD.IsEnabled);
        if (daysPlayedBtn) daysPlayedBtn.GetComponentInChildren<Text>().text = FormatDaysPlayed(CoordinatesHUD.IsDaysPlayedEnabled);
    }

    static string FormatNatureMotion(bool on) =>
        on ? "🌿  SHADER ALAM BERGERAK: AKTIF" : "🌿  SHADER ALAM: MATI (SEMUA DIAM)";

    static string FormatCoordinates(bool on) =>
        on ? "🧭  TAMPILKAN KOORDINAT: AKTIF (F3)" : "🧭  TAMPILKAN KOORDINAT: MATI (F3)";

    static string FormatDaysPlayed(bool on) =>
        on ? "☀  TAMPILKAN HARI BERMAIN: AKTIF" : "☀  TAMPILKAN HARI BERMAIN: MATI";

    static string FormatCameraMode(int mode) => mode switch
    {
        0 => "Orang Pertama (FPV)",
        1 => "Orang Ketiga (Belakang)",
        2 => "Orang Ketiga (Depan)",
        _ => "Orang Ketiga"
    };

    static string FormatChunk(int c)
    {
        int meter = c * 25;
        string desc = c switch { <= 2 => "Sangat Ringan", <= 4 => "Standar (Seimbang)", <= 6 => "Jauh", _ => "Ultra" };
        return $"Jarak Render: {c} Chunk ({meter}m) • {desc}";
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

    Slider MakeSlider(string name, Transform parent, Vector2 pos, Vector2 size, float min, float max, float val)
    {
        var sliderGo = new GameObject(name, typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(parent, false);
        Center(sliderGo.GetComponent<RectTransform>(), size, pos);
        var slider = sliderGo.GetComponent<Slider>();
        var sNav = slider.navigation;
        sNav.mode = Navigation.Mode.None;
        slider.navigation = sNav;

        // Background slider
        var bg = MakeImage("Background", sliderGo.transform, new Color(0.06f, 0.08f, 0.14f, 0.95f));
        Stretch(bg.rectTransform);
        bg.gameObject.AddComponent<Outline>().effectColor = new Color(0.6f, 0.5f, 0.25f, 0.5f);

        // Fill Area
        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderGo.transform, false);
        var faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.15f);
        faRt.anchorMax = new Vector2(1f, 0.85f);
        faRt.offsetMin = new Vector2(4, 0);
        faRt.offsetMax = new Vector2(-4, 0);

        var fill = MakeImage("Fill", fillArea.transform, new Color(0.96f, 0.80f, 0.40f, 0.9f));
        Stretch(fill.rectTransform);
        slider.fillRect = fill.rectTransform;

        // Handle Area
        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderGo.transform, false);
        var haRt = handleArea.GetComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero;
        haRt.anchorMax = Vector2.one;
        haRt.offsetMin = new Vector2(8, 0);
        haRt.offsetMax = new Vector2(-8, 0);

        var handle = MakeImage("Handle", handleArea.transform, Color.white);
        handle.rectTransform.sizeDelta = new Vector2(20, 36);
        handle.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.2f, 0.05f, 1f);
        slider.handleRect = handle.rectTransform;

        slider.minValue = min;
        slider.maxValue = max;
        slider.value    = val;

        return slider;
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
