using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Bilah Ikon HUD Atas Tengah bergaya Minecraft (Tombol Command [...] & Tombol Pause [≡] — tanpa tombol Emote)
/// serta Konsol Chat & Command ala Minecraft yang hanya mengaktifkan perintah '/' apabila fitur Cheat hidup.
/// - Terpasang otomatis di seluruh scene gameplay (SampleScene, SwampBiome, OceanWorld) & disembunyikan di MainMenu.
/// - Shortcut PC: [T] buka chat, [/] langsung buka command, [TAB] autocomplete, [↑/↓] riwayat perintah,
///   [ESC] tutup konsol, [Alt] bebaskan kursor sementara untuk mengklik tombol HUD atas secara langsung.
/// </summary>
public class EldaraCommandConsoleUI : MonoBehaviour
{
    public static EldaraCommandConsoleUI Instance { get; private set; }
    public static bool IsAnyOpen => Instance != null && Instance.isOpen;
    private static int escapeConsumedFrame = -1;
    public static bool ConsumedEscapeThisFrame => Time.frameCount == escapeConsumedFrame;

    private struct FeedEntry
    {
        public string text;
        public float createdUnscaledTime;
    }

    private bool isOpen;
    private bool altUnlockingCursor;
    private float lastOpenUnscaledTime = -10f;

    // UI Root & Top-Center Minecraft Action Buttons
    private GameObject canvasGo;
    private GameObject topBarGo;
    private CanvasGroup topBarGroup;
    private Button commandTopBtn;
    private Button mapTopBtn;
    private Button pauseTopBtn;
    private Image cheatDotImg;

    // Floating Recent Chat/Output Feed (selalu terlihat sementara seperti chat Minecraft!)
    private GameObject feedGo;
    private CanvasGroup feedGroup;
    private TextMeshProUGUI feedText;

    // Console Panel (terbuka saat klik [...] atau tekan T / /)
    private GameObject consolePanelGo;
    private TextMeshProUGUI cheatBadgeText;
    private Image cheatBadgeBg;
    private GameObject quickCmdRowGo;
    private GameObject cheatLockedNoticeGo;
    private TextMeshProUGUI historyLogText;
    private ScrollRect historyScrollRect;
    private GameObject suggestBarGo;
    private TextMeshProUGUI suggestText;
    private TMP_InputField inputField;

    // Riwayat pesan & riwayat perintah (Up/Down)
    private readonly List<FeedEntry> feedEntries = new List<FeedEntry>();
    private readonly List<string> commandHistory = new List<string>();
    private int historyCursor = -1;
    private List<string> currentSuggestions = new List<string>();
    private int suggestionCycleIdx = 0;

    // Sprite tombol HUD HD anti-aliased (di-cache)
    private static Sprite cachedCmdBtnSprite;
    private static Sprite cachedMapBtnSprite;
    private static Sprite cachedPauseBtnSprite;

    private GameObject dimmerGo;
    private GameObject consoleWindowRtGo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        EnsureExists();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (Instance != null)
            {
                Instance.SetOpen(false);
                if (Instance.canvasGo != null) Instance.canvasGo.SetActive(false);
            }
            return;
        }

        var ui = EnsureExists();
        if (ui != null)
        {
            ui.SetOpen(false);
            if (ui.canvasGo != null) ui.canvasGo.SetActive(true);
            ui.RefreshCheatBadge();
        }
    }

    public static EldaraCommandConsoleUI EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraCommandConsoleUI>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        var go = new GameObject("[EldaraCommandConsoleUI]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraCommandConsoleUI>();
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

        EnsureEventSystem();
        BuildUI();
        SetOpen(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (isOpen) SetOpen(false);
            if (canvasGo != null && canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        if (canvasGo != null && !canvasGo.activeSelf)
            canvasGo.SetActive(true);

        bool blockedByOtherOverlay =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive);

        // Jika Pause atau Dialog terbuka, pastikan konsol tertutup dulu
        if (blockedByOtherOverlay && isOpen)
        {
            SetOpen(false);
        }

        // Atur visibilitas 3 tombol HUD atas tengah ([...], [M], & [≡]) — sembunyikan saat Peta/Tas/Kerajinan/Pause/Dialog terbuka
        bool hideTopBar =
            blockedByOtherOverlay ||
            EldaraVideoSettings.HideHud ||
            EldaraWorldMapUI.IsFullMapOpen ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen);
        if (topBarGroup != null)
        {
            float targetA = hideTopBar ? 0f : EldaraVideoSettings.EffectiveHudAlpha;
            topBarGroup.alpha = Mathf.MoveTowards(topBarGroup.alpha, targetA, Time.unscaledDeltaTime * 12f);
            bool interact = !hideTopBar;
            topBarGroup.interactable = interact;
            topBarGroup.blocksRaycasts = interact;
        }

        RefreshCheatBadge();
        UpdateFloatingFeed();
        if (isOpen) FitConsoleToCanvas();
        HandleKeyboardInput(blockedByOtherOverlay);
    }

    private void HandleKeyboardInput(bool blockedByOtherOverlay)
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        // 1. Jika konsol sedang TERBUKA: tangani Enter, ESC, TAB, Up/Down riwayat
        if (isOpen)
        {
            if (kb.escapeKey.wasPressedThisFrame)
            {
                escapeConsumedFrame = Time.frameCount;
                SetOpen(false);
                return;
            }

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                SubmitCurrentInput();
                return;
            }

            if (kb.tabKey.wasPressedThisFrame)
            {
                ApplyAutocompleteSuggestion();
                return;
            }

            if (kb.upArrowKey.wasPressedThisFrame && commandHistory.Count > 0)
            {
                if (historyCursor < 0) historyCursor = commandHistory.Count - 1;
                else historyCursor = Mathf.Max(0, historyCursor - 1);
                SetInputFieldText(commandHistory[historyCursor]);
                return;
            }

            if (kb.downArrowKey.wasPressedThisFrame && commandHistory.Count > 0)
            {
                if (historyCursor >= 0)
                {
                    historyCursor++;
                    if (historyCursor >= commandHistory.Count)
                    {
                        historyCursor = -1;
                        SetInputFieldText("");
                    }
                    else
                    {
                        SetInputFieldText(commandHistory[historyCursor]);
                    }
                }
                return;
            }

            // Jaga kursor tetap bebas & fokus input saat konsol terbuka
            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            return;
        }

        // 2. Konsol sedang TERTUTUP — jangan buka jika Pause / Dialog / Tas / Kerajinan / Peta / Rebind sedang aktif
        bool blockedForHotkeys =
            blockedByOtherOverlay ||
            EldaraSettingsPanelUI.IsRebindingKey ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (blockedForHotkeys)
        {
            altUnlockingCursor = false;
            return;
        }

        // Tahan tombol Alt agar pemain PC bisa bebas mengklik tombol [...] atau [≡] di atas layar kapan saja
        bool altHeld = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
        if (altHeld)
        {
            if (!altUnlockingCursor)
            {
                altUnlockingCursor = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
        else if (altUnlockingCursor)
        {
            altUnlockingCursor = false;
            if (!isOpen && (PauseMenuUI.Instance == null || !PauseMenuUI.Instance.IsPaused))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        // Shortcut klasik: [T] buka Chat/Command, [/] langsung buka dengan awalan '/'
        bool modifierHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || altHeld;
        if (!modifierHeld && kb.tKey.wasPressedThisFrame)
        {
            OpenWithText("");
        }
        else if (!modifierHeld && (kb.slashKey.wasPressedThisFrame || kb.numpadDivideKey.wasPressedThisFrame))
        {
            OpenWithText("/");
        }
    }

    public void OpenWithText(string prefill)
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) return;

        SetOpen(true);
        SetInputFieldText(prefill ?? "");
    }

    public void ToggleConsole()
    {
        if (isOpen) SetOpen(false);
        else OpenWithText(EldaraCommandProcessor.AreCheatsActive ? "/" : "");
    }

    public void Close() => SetOpen(false);

    public void SetOpen(bool open)
    {
        isOpen = open;
        altUnlockingCursor = false;

        if (open)
        {
            lastOpenUnscaledTime = Time.unscaledTime;
            historyCursor = -1;

            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
                InventoryUI.Instance.Close();
            if (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen)
                EldaraCraftingUI.Instance.Close();
            if (EldaraWorldMapUI.IsFullMapOpen)
                EldaraWorldMapUI.CloseFullMapStatic();
        }

        if (dimmerGo != null)
            dimmerGo.SetActive(open);

        if (consolePanelGo != null)
        {
            consolePanelGo.SetActive(open);
            if (open) FitConsoleToCanvas();
        }

        if (feedGo != null)
            feedGo.SetActive(!open && feedEntries.Count > 0);

        RefreshCheatBadge();

        var player = FindFirstObjectByType<PlayerController>();
        bool otherUiOpen =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (open)
        {
            if (player != null) player.inputLocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (inputField != null)
            {
                inputField.ActivateInputField();
                inputField.Select();
            }
            UpdateSuggestionsUI(inputField != null ? inputField.text : "");
            ScrollHistoryToBottom();
        }
        else if (!otherUiOpen)
        {
            if (player != null) player.inputLocked = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnClickTopCommandButton()
    {
        if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) return;
        ToggleConsole();
    }

    private void OnClickTopMapButton()
    {
        if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) return;
        if (isOpen) SetOpen(false);
        EldaraWorldMapUI.ToggleFullMapStatic();
    }

    private void OnClickTopPauseButton()
    {
        if (isOpen) SetOpen(false);
        if (EldaraWorldMapUI.IsFullMapOpen) EldaraWorldMapUI.CloseFullMapStatic();
        var pm = PauseMenuUI.EnsureExists();
        if (pm != null) pm.TogglePause();
    }

    private void SubmitCurrentInput()
    {
        if (inputField == null) return;
        string raw = inputField.text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            SetOpen(false);
            return;
        }

        string trimmed = raw.Trim();
        if (commandHistory.Count == 0 || commandHistory[commandHistory.Count - 1] != trimmed)
        {
            commandHistory.Add(trimmed);
            if (commandHistory.Count > 30) commandHistory.RemoveAt(0);
        }
        historyCursor = -1;

        // Tampilkan perintah yang diketik di log bila berupa '/'
        if (trimmed.StartsWith("/"))
            AppendFeedMessage($"<color=#9EB0CC>> {EldaraCommandProcessor.EscapeRichText(trimmed)}</color>");

        var res = EldaraCommandProcessor.Execute(trimmed);
        if (!string.IsNullOrEmpty(res.message))
            AppendFeedMessage(res.message);

        inputField.text = "";
        UpdateSuggestionsUI("");

        // Hasil perintah info/error tetap membuka konsol agar mudah dibaca;
        // Perintah aksi yang berhasil langsung menutup konsol & tampil di feed layar!
        bool keepOpen = !res.success ||
                        trimmed.StartsWith("/help", System.StringComparison.OrdinalIgnoreCase) ||
                        trimmed.StartsWith("/?", System.StringComparison.OrdinalIgnoreCase) ||
                        trimmed.IndexOf(" list", System.StringComparison.OrdinalIgnoreCase) >= 0;

        if (keepOpen)
        {
            ScrollHistoryToBottom();
            inputField.ActivateInputField();
        }
        else
        {
            SetOpen(false);
        }
    }

    private void RunQuickCommand(string cmdText, bool executeNow)
    {
        if (!isOpen) SetOpen(true);
        SetInputFieldText(cmdText);
        if (executeNow)
            SubmitCurrentInput();
    }

    public void AppendFeedMessage(string richText)
    {
        if (string.IsNullOrEmpty(richText)) return;
        feedEntries.Add(new FeedEntry
        {
            text = richText,
            createdUnscaledTime = Time.unscaledTime
        });
        while (feedEntries.Count > 60)
            feedEntries.RemoveAt(0);

        RebuildHistoryLogText();
        ScrollHistoryToBottom();
    }

    private void RebuildHistoryLogText()
    {
        if (historyLogText == null) return;
        var sb = new StringBuilder();
        for (int i = 0; i < feedEntries.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            sb.Append(feedEntries[i].text);
        }
        historyLogText.text = sb.ToString();
    }

    private void ScrollHistoryToBottom()
    {
        if (historyScrollRect == null) return;
        Canvas.ForceUpdateCanvases();
        historyScrollRect.verticalNormalizedPosition = 0f;
    }

    private void UpdateFloatingFeed()
    {
        if (feedGo == null || feedText == null || feedGroup == null) return;
        if (isOpen || (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) || EldaraVideoSettings.HideHud)
        {
            if (feedGo.activeSelf) feedGo.SetActive(false);
            return;
        }

        const float visibleDuration = 8.5f;
        float now = Time.unscaledTime;
        var sb = new StringBuilder();
        float newestAge = 999f;
        int shown = 0;

        for (int i = Mathf.Max(0, feedEntries.Count - 6); i < feedEntries.Count; i++)
        {
            float age = now - feedEntries[i].createdUnscaledTime;
            if (age > visibleDuration) continue;
            if (age < newestAge) newestAge = age;
            if (shown > 0) sb.Append('\n');
            sb.Append(feedEntries[i].text);
            shown++;
        }

        if (shown == 0)
        {
            if (feedGo.activeSelf) feedGo.SetActive(false);
            return;
        }

        if (!feedGo.activeSelf) feedGo.SetActive(true);
        feedText.text = sb.ToString();
        float fadeAlpha = newestAge > (visibleDuration - 1.5f)
            ? Mathf.Clamp01((visibleDuration - newestAge) / 1.5f)
            : 1f;
        feedGroup.alpha = fadeAlpha * EldaraVideoSettings.EffectiveHudAlpha;
    }

    private void OnInputValueChanged(string value)
    {
        // Hindari huruf 't' atau '/' terketik ganda pada frame yang sama saat konsol dibuka lewat shortcut T atau /
        if (Time.unscaledTime - lastOpenUnscaledTime < 0.07f)
        {
            if (value == "t" || value == "T")
            {
                inputField.SetTextWithoutNotify("");
                value = "";
            }
            else if (value == "//")
            {
                inputField.SetTextWithoutNotify("/");
                inputField.caretPosition = 1;
                value = "/";
            }
        }
        suggestionCycleIdx = 0;
        UpdateSuggestionsUI(value);
    }

    private void UpdateSuggestionsUI(string value)
    {
        if (suggestBarGo == null || suggestText == null) return;
        currentSuggestions = EldaraCommandProcessor.GetSuggestions(value);
        if (currentSuggestions.Count == 0)
        {
            suggestBarGo.SetActive(false);
            return;
        }

        suggestBarGo.SetActive(true);
        var sb = new StringBuilder("<color=#FFE07D>[TAB]</color> ");
        int maxShow = Mathf.Min(currentSuggestions.Count, 6);
        for (int i = 0; i < maxShow; i++)
        {
            if (i > 0) sb.Append("  <color=#5A6880>|</color>  ");
            string s = currentSuggestions[i];
            sb.Append(i == (suggestionCycleIdx % maxShow)
                ? $"<color=#78FFB5><b>{s}</b></color>"
                : $"<color=#CBD6EA>{s}</color>");
        }
        suggestText.text = sb.ToString();
    }

    private void ApplyAutocompleteSuggestion()
    {
        if (currentSuggestions == null || currentSuggestions.Count == 0 || inputField == null) return;
        int idx = suggestionCycleIdx % currentSuggestions.Count;
        string pick = currentSuggestions[idx];
        suggestionCycleIdx = (idx + 1) % currentSuggestions.Count;

        // Tambahkan spasi di belakang perintah utama agar langsung siap mengetik argumen
        string nextText = pick.Contains(" ") ? pick : (pick + " ");
        SetInputFieldText(nextText);
    }

    private void SetInputFieldText(string text)
    {
        if (inputField == null) return;
        inputField.SetTextWithoutNotify(text);
        inputField.ActivateInputField();
        inputField.caretPosition = text.Length;
        inputField.selectionAnchorPosition = text.Length;
        inputField.selectionFocusPosition = text.Length;
        UpdateSuggestionsUI(text);
    }

    private void RefreshCheatBadge()
    {
        bool cheatOn = EldaraCommandProcessor.AreCheatsActive;
        if (cheatDotImg != null)
            cheatDotImg.color = cheatOn ? new Color(0.26f, 0.92f, 0.45f, 1f) : new Color(0.75f, 0.34f, 0.34f, 0.92f);

        if (cheatBadgeText != null)
            cheatBadgeText.text = cheatOn ? "CHEAT: AKTIF" : "CHEAT: NONAKTIF";

        if (cheatBadgeBg != null)
            cheatBadgeBg.color = cheatOn ? new Color(0.11f, 0.42f, 0.22f, 0.95f) : new Color(0.45f, 0.14f, 0.14f, 0.95f);

        if (quickCmdRowGo != null && quickCmdRowGo.activeSelf != cheatOn)
            quickCmdRowGo.SetActive(cheatOn);

        if (cheatLockedNoticeGo != null && cheatLockedNoticeGo.activeSelf == cheatOn)
            cheatLockedNoticeGo.SetActive(!cheatOn);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  PEMBANGUNAN UI — TOMBOL HUD ATAS HD ([...] & [≡]) + KONSOL BESAR HD
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildUI()
    {
        canvasGo = new GameObject("EldaraCommandConsoleCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        BuildTopCenterActionBar(canvasGo.transform);
        BuildFloatingFeedUI(canvasGo.transform);
        BuildConsolePanelUI(canvasGo.transform);

        AppendFeedMessage("<color=#FFE07D>Konsol Perintah Eldara siap.</color> <color=#B8C6DC>Tekan [T], [/], atau tahan [Alt] lalu klik ikon [...] di atas.</color>");
    }

    private void BuildTopCenterActionBar(Transform parent)
    {
        topBarGo = new GameObject("TopCenterActionButtons", typeof(RectTransform), typeof(CanvasGroup));
        topBarGo.transform.SetParent(parent, false);
        var barRt = topBarGo.GetComponent<RectTransform>();
        barRt.anchorMin = new Vector2(0.5f, 1f);
        barRt.anchorMax = new Vector2(0.5f, 1f);
        barRt.pivot = new Vector2(0.5f, 1f);
        barRt.anchoredPosition = new Vector2(0f, -12f);
        barRt.sizeDelta = new Vector2(224f, 84f);
        topBarGroup = topBarGo.GetComponent<CanvasGroup>();

        // 1. Tombol Kiri: CHAT & COMMAND [...]
        commandTopBtn = CreateHdTopButton(
            topBarGo.transform,
            "Btn_HudCommand",
            new Vector2(-72f, -31f),
            GetCommandIconSprite(),
            "T / /",
            OnClickTopCommandButton);

        // Titik indikator status Cheat (Hijau = Aktif, Merah = Nonaktif)
        var dotGo = new GameObject("CheatStatusDot", typeof(RectTransform), typeof(Image));
        dotGo.transform.SetParent(commandTopBtn.transform, false);
        var dRt = dotGo.GetComponent<RectTransform>();
        dRt.anchorMin = new Vector2(1f, 0f);
        dRt.anchorMax = new Vector2(1f, 0f);
        dRt.pivot = new Vector2(1f, 0f);
        dRt.anchoredPosition = new Vector2(-6f, 6f);
        dRt.sizeDelta = new Vector2(11f, 11f);
        cheatDotImg = dotGo.GetComponent<Image>();
        cheatDotImg.sprite = EldaraItemIconFactory.GetCircleSprite();
        cheatDotImg.raycastTarget = false;
        var dOut = dotGo.AddComponent<Outline>();
        dOut.effectColor = new Color(0f, 0f, 0f, 0.9f);
        dOut.effectDistance = new Vector2(1.2f, -1.2f);

        // 2. Tombol Tengah: PETA DUNIA [M]
        mapTopBtn = CreateHdTopButton(
            topBarGo.transform,
            "Btn_HudMap",
            new Vector2(0f, -31f),
            GetMapIconSprite(),
            "M",
            OnClickTopMapButton);

        // 3. Tombol Kanan: PAUSE [≡]
        pauseTopBtn = CreateHdTopButton(
            topBarGo.transform,
            "Btn_HudPause",
            new Vector2(72f, -31f),
            GetPauseIconSprite(),
            "ESC",
            OnClickTopPauseButton);
    }

    private Button CreateHdTopButton(
        Transform parent, string name, Vector2 pos, Sprite iconSprite, string hotkeyHint, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(60f, 60f);

        var img = go.GetComponent<Image>();
        img.sprite = iconSprite;
        img.color = Color.white;
        img.preserveAspect = true;

        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
        sh.effectDistance = new Vector2(0f, -3f);

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        var colors = btn.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0.94f);
        colors.highlightedColor = new Color(1.06f, 1.06f, 1.02f, 1f);
        colors.pressedColor = new Color(0.80f, 0.82f, 0.86f, 1f);
        colors.selectedColor = colors.normalColor;
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        // Label kecil penunjuk tombol pintas tepat di bawah ikon
        var hintGo = new GameObject("HintLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        hintGo.transform.SetParent(go.transform, false);
        var hRt = hintGo.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0.5f, 0f);
        hRt.anchorMax = new Vector2(0.5f, 0f);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = new Vector2(0f, -3f);
        hRt.sizeDelta = new Vector2(66f, 18f);
        var hTmp = hintGo.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(hTmp, useShadow: true, useOutline: true);
        hTmp.text = hotkeyHint;
        hTmp.fontSize = 12.5f;
        hTmp.fontStyle = FontStyles.Bold;
        hTmp.alignment = TextAlignmentOptions.Center;
        hTmp.color = new Color(0.96f, 0.97f, 1f, 0.88f);
        hTmp.raycastTarget = false;

        return btn;
    }

    private void BuildFloatingFeedUI(Transform parent)
    {
        feedGo = new GameObject("FloatingChatFeed", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        feedGo.transform.SetParent(parent, false);
        var rt = feedGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(26f, 148f);
        rt.sizeDelta = new Vector2(820f, 184f);

        var bg = feedGo.GetComponent<Image>();
        bg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, false, true, new Color(0.84f, 0.72f, 0.42f, 0.32f));
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.03f, 0.045f, 0.08f, 0.68f);
        bg.raycastTarget = false;

        feedGroup = feedGo.GetComponent<CanvasGroup>();
        feedGroup.blocksRaycasts = false;
        feedGroup.interactable = false;

        var txtGo = new GameObject("FeedText", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(feedGo.transform, false);
        var tRt = txtGo.GetComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = Vector2.one;
        tRt.offsetMin = new Vector2(16f, 10f);
        tRt.offsetMax = new Vector2(-16f, -10f);

        feedText = txtGo.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(feedText, useShadow: true, useOutline: false);
        feedText.fontSize = 17.5f;
        feedText.alignment = TextAlignmentOptions.BottomLeft;
        feedText.textWrappingMode = TextWrappingModes.Normal;
        feedText.lineSpacing = 4f;
        feedText.color = Color.white;
        feedText.raycastTarget = false;
        feedGo.SetActive(false);
    }

    private void FitConsoleToCanvas()
    {
        if (consoleWindowRtGo == null || canvasGo == null) return;
        var cRt = canvasGo.GetComponent<RectTransform>();
        if (cRt == null || cRt.rect.width <= 10f || cRt.rect.height <= 10f) return;

        float sx = (cRt.rect.width  * 0.92f) / 1220f;
        float sy = (cRt.rect.height * 0.90f) / 700f;
        float fit = Mathf.Clamp(Mathf.Min(sx, sy), 0.58f, 1.0f);
        consoleWindowRtGo.transform.localScale = new Vector3(fit, fit, 1f);
    }

    private void BuildConsolePanelUI(Transform parent)
    {
        // Dimmer layar tipis di belakang konsol agar fokus & nyaman dibaca
        dimmerGo = new GameObject("ConsoleDimmer", typeof(RectTransform), typeof(Image), typeof(Button));
        dimmerGo.transform.SetParent(parent, false);
        var dRt = dimmerGo.GetComponent<RectTransform>();
        dRt.anchorMin = Vector2.zero;
        dRt.anchorMax = Vector2.one;
        dRt.offsetMin = Vector2.zero;
        dRt.offsetMax = Vector2.zero;
        dimmerGo.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.05f, 0.48f);
        var dBtn = dimmerGo.GetComponent<Button>();
        dBtn.transition = Selectable.Transition.None;
        var dNav = dBtn.navigation; dNav.mode = Navigation.Mode.None; dBtn.navigation = dNav;
        dBtn.onClick.AddListener(() => SetOpen(false));
        dimmerGo.SetActive(false);

        // Kartu Utama Besar HD di Tengah Layar (1220 x 700)
        consolePanelGo = new GameObject("CommandConsolePanel", typeof(RectTransform), typeof(Image));
        consolePanelGo.transform.SetParent(parent, false);
        consoleWindowRtGo = consolePanelGo;
        var rt = consolePanelGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(1220f, 700f);

        var panelBg = consolePanelGo.GetComponent<Image>();
        panelBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(24, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.92f, 0.78f, 0.45f, 0.85f));
        panelBg.type = Image.Type.Sliced;
        panelBg.color = new Color(0.055f, 0.075f, 0.125f, 0.96f);

        var cardShadow = consolePanelGo.AddComponent<Shadow>();
        cardShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
        cardShadow.effectDistance = new Vector2(0f, -12f);

        // ── 1. HEADER BAR HD + BADGE STATUS CHEAT ──
        var headerGo = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
        headerGo.transform.SetParent(consolePanelGo.transform, false);
        var hRt = headerGo.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0.5f, 1f);
        hRt.anchorMax = new Vector2(0.5f, 1f);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = new Vector2(0f, -20f);
        hRt.sizeDelta = new Vector2(1168f, 68f);
        var hBg = headerGo.GetComponent<Image>();
        hBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, withTopGloss: true, withBorder: true,
            borderCol: new Color(0.90f, 0.76f, 0.44f, 0.58f));
        hBg.type = Image.Type.Sliced;
        hBg.color = new Color(0.09f, 0.125f, 0.205f, 0.96f);

        // Ikon badge kecil di kiri judul
        var iconGo = new GameObject("TitleIcon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(headerGo.transform, false);
        var icRt = iconGo.GetComponent<RectTransform>();
        icRt.anchorMin = new Vector2(0f, 0.5f);
        icRt.anchorMax = new Vector2(0f, 0.5f);
        icRt.pivot = new Vector2(0f, 0.5f);
        icRt.anchoredPosition = new Vector2(16f, 0f);
        icRt.sizeDelta = new Vector2(40f, 40f);
        var icImg = iconGo.GetComponent<Image>();
        icImg.sprite = GetCommandIconSprite();
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        MakeTmp(headerGo.transform, "Title", "OBROLAN & PERINTAH ELDARA",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(68f, 0f), new Vector2(460f, 40f), 23f, FontStyles.Bold, new Color(0.96f, 0.81f, 0.42f, 1f), TextAlignmentOptions.MidlineLeft);

        // Badge Status Cheat HD
        var badgeGo = new GameObject("CheatBadge", typeof(RectTransform), typeof(Image));
        badgeGo.transform.SetParent(headerGo.transform, false);
        var bRt = badgeGo.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(1f, 0.5f);
        bRt.anchorMax = new Vector2(1f, 0.5f);
        bRt.pivot = new Vector2(1f, 0.5f);
        bRt.anchoredPosition = new Vector2(-72f, 0f);
        bRt.sizeDelta = new Vector2(214f, 38f);
        cheatBadgeBg = badgeGo.GetComponent<Image>();
        cheatBadgeBg.sprite = EldaraItemIconFactory.GetFlatCapsuleSprite();
        cheatBadgeBg.type = Image.Type.Sliced;
        cheatBadgeText = MakeTmp(badgeGo.transform, "BadgeTxt", "CHEAT: NONAKTIF",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            15.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

        // Tombol Tutup [X] HD (mengganti glyph kotak menjadi huruf X tebal tajam)
        CreateSmallActionButton(headerGo.transform, "BtnClose", "X",
            new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(44f, 44f),
            new Color(0.76f, 0.20f, 0.24f, 0.96f), 21f, () => SetOpen(false));

        // ── 2. AREA LOG PESAN (SCROLLABLE HD) ──
        var scrollGo = new GameObject("HistoryScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        scrollGo.transform.SetParent(consolePanelGo.transform, false);
        var sRt = scrollGo.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 0f);
        sRt.anchorMax = new Vector2(1f, 1f);
        sRt.offsetMin = new Vector2(26f, 178f);
        sRt.offsetMax = new Vector2(-26f, -100f);
        var sBg = scrollGo.GetComponent<Image>();
        sBg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(16, false, true, new Color(0.52f, 0.58f, 0.72f, 0.38f));
        sBg.type = Image.Type.Sliced;
        sBg.color = new Color(0.03f, 0.045f, 0.08f, 0.88f);

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        viewportGo.transform.SetParent(scrollGo.transform, false);
        var vpRt = viewportGo.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = new Vector2(20f, 14f);
        vpRt.offsetMax = new Vector2(-24f, -14f);
        viewportGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(viewportGo.transform, false);
        var cRt = contentGo.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0f, 0f);
        cRt.anchorMax = new Vector2(1f, 0f);
        cRt.pivot = new Vector2(0.5f, 0f);
        cRt.anchoredPosition = Vector2.zero;
        cRt.sizeDelta = new Vector2(0f, 340f);

        var fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        historyLogText = contentGo.AddComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(historyLogText, useShadow: true, useOutline: false);
        historyLogText.fontSize = 18.5f;
        historyLogText.alignment = TextAlignmentOptions.BottomLeft;
        historyLogText.textWrappingMode = TextWrappingModes.Normal;
        historyLogText.color = new Color(0.94f, 0.96f, 0.99f, 1f);
        historyLogText.lineSpacing = 6f;

        historyScrollRect = scrollGo.GetComponent<ScrollRect>();
        historyScrollRect.viewport = vpRt;
        historyScrollRect.content = cRt;
        historyScrollRect.horizontal = false;
        historyScrollRect.vertical = true;
        historyScrollRect.movementType = ScrollRect.MovementType.Clamped;
        historyScrollRect.scrollSensitivity = 36f;

        // ── 3. BARIS PERINTAH CEPAT (HANYA MUNCUL SAAT CHEAT AKTIF) ──
        quickCmdRowGo = new GameObject("QuickCommandRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        quickCmdRowGo.transform.SetParent(consolePanelGo.transform, false);
        var qRt = quickCmdRowGo.GetComponent<RectTransform>();
        qRt.anchorMin = new Vector2(0f, 0f);
        qRt.anchorMax = new Vector2(1f, 0f);
        qRt.pivot = new Vector2(0.5f, 0f);
        qRt.anchoredPosition = new Vector2(0f, 122f);
        qRt.sizeDelta = new Vector2(-52f, 44f);
        var qLay = quickCmdRowGo.GetComponent<HorizontalLayoutGroup>();
        qLay.spacing = 8f;
        qLay.childControlWidth = true;
        qLay.childControlHeight = true;
        qLay.childForceExpandWidth = true;

        AddQuickPill(quickCmdRowGo.transform, "Siang",    "/time set day",      true);
        AddQuickPill(quickCmdRowGo.transform, "Malam",    "/time set night",    true);
        AddQuickPill(quickCmdRowGo.transform, "Cerah",    "/weather clear",     true);
        AddQuickPill(quickCmdRowGo.transform, "Hujan",    "/weather rain",      true);
        AddQuickPill(quickCmdRowGo.transform, "Kreatif",  "/gamemode creative", true);
        AddQuickPill(quickCmdRowGo.transform, "Survival", "/gamemode survival", true);
        AddQuickPill(quickCmdRowGo.transform, "+Sapi",    "/summon cow",        true);
        AddQuickPill(quickCmdRowGo.transform, "Pulih",    "/heal",              true);
        AddQuickPill(quickCmdRowGo.transform, "/help",    "/help",              true);

        // Pemberitahuan HD saat Cheat NONAKTIF
        cheatLockedNoticeGo = new GameObject("CheatLockedNotice", typeof(RectTransform), typeof(Image));
        cheatLockedNoticeGo.transform.SetParent(consolePanelGo.transform, false);
        var lRt = cheatLockedNoticeGo.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0f, 0f);
        lRt.anchorMax = new Vector2(1f, 0f);
        lRt.pivot = new Vector2(0.5f, 0f);
        lRt.anchoredPosition = new Vector2(0f, 122f);
        lRt.sizeDelta = new Vector2(-52f, 44f);
        var lockImg = cheatLockedNoticeGo.GetComponent<Image>();
        lockImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(12, false, true, new Color(0.95f, 0.42f, 0.42f, 0.45f));
        lockImg.type = Image.Type.Sliced;
        lockImg.color = new Color(0.32f, 0.10f, 0.12f, 0.92f);
        MakeTmp(cheatLockedNoticeGo.transform, "LockMsg",
            "Perintah '/' terkunci karena Cheat NONAKTIF. Aktifkan 'Cheat' lewat Menu Utama -> MAIN -> Edit Dunia.",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 0f),
            16f, FontStyles.Bold, new Color(1f, 0.86f, 0.82f, 1f), TextAlignmentOptions.Center, useShadow: false);

        // ── 4. BAR AUTOCOMPLETE (TAB) ──
        suggestBarGo = new GameObject("AutocompleteBar", typeof(RectTransform), typeof(Image));
        suggestBarGo.transform.SetParent(consolePanelGo.transform, false);
        var sgRt = suggestBarGo.GetComponent<RectTransform>();
        sgRt.anchorMin = new Vector2(0f, 0f);
        sgRt.anchorMax = new Vector2(1f, 0f);
        sgRt.pivot = new Vector2(0.5f, 0f);
        sgRt.anchoredPosition = new Vector2(0f, 84f);
        sgRt.sizeDelta = new Vector2(-52f, 30f);
        var sgImg = suggestBarGo.GetComponent<Image>();
        sgImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(10, false, true, new Color(0.45f, 0.65f, 0.95f, 0.45f));
        sgImg.type = Image.Type.Sliced;
        sgImg.color = new Color(0.08f, 0.13f, 0.22f, 0.96f);
        suggestText = MakeTmp(suggestBarGo.transform, "SuggestTxt", "",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, 0f),
            15f, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineLeft);
        suggestBarGo.SetActive(false);

        // ── 5. KOTAK INPUT COMMAND + TOMBOL KIRIM HD ──
        var inputBgGo = new GameObject("CommandInput", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        inputBgGo.transform.SetParent(consolePanelGo.transform, false);
        var inRt = inputBgGo.GetComponent<RectTransform>();
        inRt.anchorMin = new Vector2(0f, 0f);
        inRt.anchorMax = new Vector2(1f, 0f);
        inRt.pivot = new Vector2(0f, 0f);
        inRt.anchoredPosition = new Vector2(26f, 22f);
        inRt.sizeDelta = new Vector2(-214f, 54f);
        var inImg = inputBgGo.GetComponent<Image>();
        inImg.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(14, false, true, new Color(0.55f, 0.74f, 0.98f, 0.72f));
        inImg.type = Image.Type.Sliced;
        inImg.color = new Color(0.07f, 0.10f, 0.16f, 0.98f);

        var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        textArea.transform.SetParent(inputBgGo.transform, false);
        var taRt = textArea.GetComponent<RectTransform>();
        taRt.anchorMin = Vector2.zero;
        taRt.anchorMax = Vector2.one;
        taRt.offsetMin = new Vector2(18f, 6f);
        taRt.offsetMax = new Vector2(-18f, -6f);

        var placeholderTmp = MakeTmp(textArea.transform, "Placeholder",
            "Ketik obrolan atau perintah (mis. /time set day, /give @s diamond 10, /tp jungle, /help)...",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            17.5f, FontStyles.Italic, new Color(0.62f, 0.70f, 0.84f, 0.80f), TextAlignmentOptions.MidlineLeft, useShadow: false);

        var inputTxtTmp = MakeTmp(textArea.transform, "Text", "",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            18.5f, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineLeft, useShadow: false);

        inputField = inputBgGo.GetComponent<TMP_InputField>();
        inputField.textViewport = taRt;
        inputField.textComponent = inputTxtTmp;
        inputField.placeholder = placeholderTmp;
        inputField.lineType = TMP_InputField.LineType.SingleLine;
        inputField.characterLimit = 180;
        inputField.caretColor = new Color(0.98f, 0.86f, 0.45f, 1f);
        inputField.selectionColor = new Color(0.28f, 0.52f, 0.85f, 0.45f);
        inputField.onValueChanged.AddListener(OnInputValueChanged);

        // Tombol Kirim HD
        CreateSmallActionButton(consolePanelGo.transform, "BtnSend", "KIRIM",
            new Vector2(1f, 0f), new Vector2(-26f, 49f), new Vector2(148f, 54f),
            new Color(0.16f, 0.54f, 0.30f, 0.98f), 18f, SubmitCurrentInput);

        consolePanelGo.SetActive(false);
    }

    private void AddQuickPill(Transform parent, string label, string cmd, bool executeNow)
    {
        var go = new GameObject("Quick_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(12, true, true, new Color(0.62f, 0.74f, 0.92f, 0.52f));
        img.type = Image.Type.Sliced;
        img.color = new Color(0.13f, 0.19f, 0.30f, 0.96f);

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        btn.onClick.AddListener(() => RunQuickCommand(cmd, executeNow));

        MakeTmp(go.transform, "Lbl", label, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, 15.5f, FontStyles.Bold, new Color(0.92f, 0.96f, 1f, 1f), TextAlignmentOptions.Center, useShadow: false);
    }

    private void CreateSmallActionButton(
        Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size,
        Color bgCol, float fontSize, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.sprite = EldaraItemIconFactory.GetRoundedPanelSprite(12, true, true, new Color(1f, 1f, 1f, 0.42f));
        img.type = Image.Type.Sliced;
        img.color = bgCol;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        btn.onClick.AddListener(onClick);

        MakeTmp(go.transform, "Label", label, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, fontSize, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);
    }

    private static TextMeshProUGUI MakeTmp(
        Transform parent, string name, string text,
        Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color col, TextAlignmentOptions align, bool useShadow = true)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var tmp = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(tmp, useShadow: useShadow, useOutline: false);
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = col;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  GENERATOR IKON HD ANTI-ALIASED ([...] COMMAND & [≡] PAUSE)
    // ═══════════════════════════════════════════════════════════════════════
    private static Sprite GetCommandIconSprite()
    {
        if (cachedCmdBtnSprite != null) return cachedCmdBtnSprite;
        cachedCmdBtnSprite = BuildHdTopButtonSprite(glyphKind: 0);
        return cachedCmdBtnSprite;
    }

    private static Sprite GetPauseIconSprite()
    {
        if (cachedPauseBtnSprite != null) return cachedPauseBtnSprite;
        cachedPauseBtnSprite = BuildHdTopButtonSprite(glyphKind: 1);
        return cachedPauseBtnSprite;
    }

    private static Sprite GetMapIconSprite()
    {
        if (cachedMapBtnSprite != null) return cachedMapBtnSprite;
        cachedMapBtnSprite = BuildHdTopButtonSprite(glyphKind: 2);
        return cachedMapBtnSprite;
    }

    private static Sprite BuildHdTopButtonSprite(int glyphKind)
    {
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var px = new Color[S * S];
        float half = S * 0.5f;
        float cornerR = 26f;
        float boxHalf = half - 4f;

        Color borderCol  = new Color(0.92f, 0.78f, 0.45f, 0.88f);
        Color bgTop      = new Color(0.15f, 0.20f, 0.31f, 0.96f);
        Color bgBot      = new Color(0.08f, 0.11f, 0.18f, 0.96f);
        Color glossCol   = new Color(1.00f, 1.00f, 1.00f, 0.10f);
        Color glyphLight = new Color(0.98f, 0.95f, 0.86f, 1.00f);
        Color glyphGold  = new Color(0.96f, 0.81f, 0.42f, 1.00f);

        float SdRoundedBox(Vector2 p, Vector2 b, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x) - (b.x - r), Mathf.Abs(p.y) - (b.y - r));
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        float SdCapsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-5f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }

        float SdTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(new Vector2(pq0.sqrMagnitude, s * (v0.x * e0.y - v0.y * e0.x)),
                            new Vector2(pq1.sqrMagnitude, s * (v1.x * e1.y - v1.y * e1.x))),
                            new Vector2(pq2.sqrMagnitude, s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        for (int y = 0; y < S; y++)
        {
            float ny = (y + 0.5f) / S;
            for (int x = 0; x < S; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) - half, (y + 0.5f) - half);
                float dBox = SdRoundedBox(p, new Vector2(boxHalf, boxHalf), cornerR);
                float outerAlpha = Mathf.Clamp01(0.75f - dBox);
                if (outerAlpha <= 0.001f)
                {
                    px[y * S + x] = Color.clear;
                    continue;
                }

                Color col = Color.Lerp(bgBot, bgTop, ny);
                if (ny > 0.52f)
                {
                    float gT = Mathf.Clamp01((ny - 0.52f) / 0.46f);
                    col = Color.Lerp(col, glossCol, gT * 0.45f);
                }

                // Bingkai tipis keemasan halus di tepi
                float borderT = Mathf.Clamp01(1f - Mathf.Abs(dBox + 2.2f) / 2.2f);
                col = Color.Lerp(col, borderCol, borderT * borderCol.a);

                if (glyphKind == 0)
                {
                    // Ikon Gelembung Chat [...] HD halus
                    float dBubble = SdRoundedBox(p - new Vector2(0f, 3f), new Vector2(34f, 24f), 9f);
                    float dTail   = SdTriangle(p, new Vector2(-20f, -19f), new Vector2(-8f, -19f), new Vector2(-21f, -34f));
                    float dShape  = Mathf.Min(dBubble, dTail);
                    float dRing   = Mathf.Abs(dShape) - 3.6f;
                    float ringCov = Mathf.Clamp01(0.75f - dRing);

                    float dot1 = (p - new Vector2(-14f, 3f)).magnitude - 4.4f;
                    float dot2 = (p - new Vector2(  0f, 3f)).magnitude - 4.4f;
                    float dot3 = (p - new Vector2( 14f, 3f)).magnitude - 4.4f;
                    float dotsCov = Mathf.Clamp01(0.75f - Mathf.Min(dot1, Mathf.Min(dot2, dot3)));

                    col = Color.Lerp(col, glyphLight, ringCov);
                    col = Color.Lerp(col, glyphGold, dotsCov);
                }
                else if (glyphKind == 2)
                {
                    // Ikon Peta Lipat 3 Panel + Pin Lokasi Emas HD
                    float pLeft  = SdRoundedBox(p - new Vector2(-20f,  2f), new Vector2(10.5f, 22f), 3.5f);
                    float pMid   = SdRoundedBox(p - new Vector2(  0f, -2f), new Vector2(10.5f, 22f), 3.5f);
                    float pRight = SdRoundedBox(p - new Vector2( 20f,  2f), new Vector2(10.5f, 22f), 3.5f);
                    float dPanels = Mathf.Min(pLeft, Mathf.Min(pMid, pRight));
                    float dOutl   = Mathf.Abs(dPanels) - 2.8f;
                    float fillCov = Mathf.Clamp01(0.75f - dPanels);
                    float outlCov = Mathf.Clamp01(0.75f - dOutl);

                    col = Color.Lerp(col, new Color(0.28f, 0.50f, 0.36f, 1f), fillCov * 0.55f);
                    col = Color.Lerp(col, glyphLight, outlCov);

                    // Pin lokasi emas di tengah peta
                    float pinHead = (p - new Vector2(0f, 10f)).magnitude - 9.0f;
                    float pinTip  = SdTriangle(p, new Vector2(-7.5f, 6f), new Vector2(7.5f, 6f), new Vector2(0f, -10f));
                    float pinCov  = Mathf.Clamp01(0.75f - Mathf.Min(pinHead, pinTip));
                    float pinDot  = Mathf.Clamp01(0.75f - ((p - new Vector2(0f, 10f)).magnitude - 3.4f));
                    col = Color.Lerp(col, glyphGold, pinCov);
                    col = Color.Lerp(col, new Color(0.10f, 0.13f, 0.20f, 1f), pinDot);
                }
                else
                {
                    // Ikon Menu Pause 3 Garis Kapsul HD [≡]
                    float l1 = SdCapsule(p, new Vector2(-24f,  17f), new Vector2(24f,  17f), 4.6f);
                    float l2 = SdCapsule(p, new Vector2(-24f,   0f), new Vector2(24f,   0f), 4.6f);
                    float l3 = SdCapsule(p, new Vector2(-24f, -17f), new Vector2(24f, -17f), 4.6f);
                    float lineCov = Mathf.Clamp01(0.75f - Mathf.Min(l1, Mathf.Min(l2, l3)));
                    col = Color.Lerp(col, glyphLight, lineCov);
                }

                col.a *= outerAlpha;
                px[y * S + x] = col;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
    }

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }
}
