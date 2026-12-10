using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

/// <summary>
/// Daftar aksi kontrol Keyboard & Mouse di Legenda Desa Eldara yang dapat dipetakan ulang
/// melalui tab Pengaturan → Keyboard & Mouse dan tersimpan otomatis di PlayerPrefs.
/// </summary>
public enum ControlAction
{
    // Aksi & Item
    AttackDestroy,
    PickBlock,
    UsePlaceItem,
    Interact,
    DropItem,

    // Slot Hotbar 1-9
    Hotbar1,
    Hotbar2,
    Hotbar3,
    Hotbar4,
    Hotbar5,
    Hotbar6,
    Hotbar7,
    Hotbar8,
    Hotbar9,

    // Menu & Perspektif
    Inventory,
    Crafting,
    WorldMap,
    TogglePerspective,
    ToggleCoordinates,

    // Pergerakan
    Jump,
    Sneak,
    Sprint,
    MoveLeft,
    MoveRight,
    MoveBack,
    MoveForward,

    // Sosial, Utilitas & Navigasi Menu
    MobEffects,
    Chat,
    Command,
    Emote,
    IdentifyBlock,
    Screenshot,
    SocialDrawer,
    MenuTabLeft,
    MenuTabRight,
    MenuCancel,
    Notifications,

    // Akord (CTRL + ALT + Tombol)
    ChordCopyCoords
}

public enum InputBindingKind
{
    None = 0,
    Key = 1,
    MouseButton = 2
}

public struct InputBinding
{
    public InputBindingKind kind;
    public Key key;
    public int mouseButton; // 0=LMB (Tombol1), 1=RMB (Tombol2), 2=MMB (Tombol3), 3=Back (Tombol4), 4=Forward (Tombol5)

    public static InputBinding None => new InputBinding { kind = InputBindingKind.None, key = Key.None, mouseButton = -1 };
    public static InputBinding FromKey(Key k) => new InputBinding { kind = k == Key.None ? InputBindingKind.None : InputBindingKind.Key, key = k, mouseButton = -1 };
    public static InputBinding FromMouse(int btn) => new InputBinding { kind = InputBindingKind.MouseButton, key = Key.None, mouseButton = btn };

    public bool IsNone => kind == InputBindingKind.None || (kind == InputBindingKind.Key && key == Key.None);

    public string Serialize()
    {
        return kind switch
        {
            InputBindingKind.Key => "K:" + (int)key,
            InputBindingKind.MouseButton => "M:" + mouseButton,
            _ => "N"
        };
    }

    public static InputBinding Deserialize(string raw, InputBinding fallback)
    {
        if (string.IsNullOrEmpty(raw)) return fallback;
        if (raw == "N") return None;
        if (raw.StartsWith("K:") && int.TryParse(raw.Substring(2), out int ki))
        {
            if (Enum.IsDefined(typeof(Key), ki))
                return FromKey((Key)ki);
        }
        else if (raw.StartsWith("M:") && int.TryParse(raw.Substring(2), out int mi) && mi >= 0 && mi <= 4)
        {
            return FromMouse(mi);
        }
        return fallback;
    }
}

/// <summary>
/// Manajer pusat pemetaan Keyboard & Mouse (New Input System) untuk Legenda Desa Eldara.
/// Mendukung baca tombol real-time, rebind interaktif (keyboard maupun tombol mouse 1..5),
/// penyimpanan PlayerPrefs otomatis, serta eksekusi pintasan utilitas (F2 Screenshot, Ctrl+Alt+C Salin Koordinat).
/// </summary>
public static class EldaraInputBindings
{
    public struct ActionMeta
    {
        public ControlAction action;
        public string label;
        public InputBinding defaultBinding;
        public bool isChord;
    }

    const string PrefPrefix = "eldara_kb_";

    public static readonly ActionMeta[] AllActions =
    {
        // 1. Aksi & Item
        new ActionMeta { action = ControlAction.AttackDestroy,     label = "Serang / Hancurkan",          defaultBinding = InputBinding.FromMouse(0) },
        new ActionMeta { action = ControlAction.PickBlock,         label = "Pilih Blok",                  defaultBinding = InputBinding.FromMouse(2) },
        new ActionMeta { action = ControlAction.UsePlaceItem,      label = "Gunakan Item / Tempatkan",    defaultBinding = InputBinding.FromMouse(1) },
        new ActionMeta { action = ControlAction.Interact,          label = "Interaksi / Ambil",           defaultBinding = InputBinding.FromKey(Key.E) },
        new ActionMeta { action = ControlAction.DropItem,          label = "Jatuhkan Item",               defaultBinding = InputBinding.FromKey(Key.Q) },

        // 2. Slot Panel Pilihan 1 - 9
        new ActionMeta { action = ControlAction.Hotbar1,           label = "Slot Panel Pilihan 1",        defaultBinding = InputBinding.FromKey(Key.Digit1) },
        new ActionMeta { action = ControlAction.Hotbar2,           label = "Slot Panel Pilihan 2",        defaultBinding = InputBinding.FromKey(Key.Digit2) },
        new ActionMeta { action = ControlAction.Hotbar3,           label = "Slot Panel Pilihan 3",        defaultBinding = InputBinding.FromKey(Key.Digit3) },
        new ActionMeta { action = ControlAction.Hotbar4,           label = "Slot Panel Pilihan 4",        defaultBinding = InputBinding.FromKey(Key.Digit4) },
        new ActionMeta { action = ControlAction.Hotbar5,           label = "Slot Panel Pilihan 5",        defaultBinding = InputBinding.FromKey(Key.Digit5) },
        new ActionMeta { action = ControlAction.Hotbar6,           label = "Slot Panel Pilihan 6",        defaultBinding = InputBinding.FromKey(Key.Digit6) },
        new ActionMeta { action = ControlAction.Hotbar7,           label = "Slot Panel Pilihan 7",        defaultBinding = InputBinding.FromKey(Key.Digit7) },
        new ActionMeta { action = ControlAction.Hotbar8,           label = "Slot Panel Pilihan 8",        defaultBinding = InputBinding.FromKey(Key.Digit8) },
        new ActionMeta { action = ControlAction.Hotbar9,           label = "Slot Panel Pilihan 9",        defaultBinding = InputBinding.FromKey(Key.Digit9) },

        // 3. Menu & Kamera
        new ActionMeta { action = ControlAction.Inventory,         label = "Persediaan (Tas)",            defaultBinding = InputBinding.FromKey(Key.I) },
        new ActionMeta { action = ControlAction.Crafting,          label = "Meja Kerajinan",              defaultBinding = InputBinding.FromKey(Key.C) },
        new ActionMeta { action = ControlAction.WorldMap,          label = "Buka Peta Dunia",             defaultBinding = InputBinding.FromKey(Key.M) },
        new ActionMeta { action = ControlAction.TogglePerspective, label = "Alihkan Perspektif",          defaultBinding = InputBinding.FromKey(Key.V) },
        new ActionMeta { action = ControlAction.ToggleCoordinates, label = "Tampilkan Koordinat",         defaultBinding = InputBinding.FromKey(Key.F3) },

        // 4. Pergerakan
        new ActionMeta { action = ControlAction.Jump,              label = "Lompat / Terbang",            defaultBinding = InputBinding.FromKey(Key.Space) },
        new ActionMeta { action = ControlAction.Sneak,             label = "Menyelinap / Menyelam",       defaultBinding = InputBinding.FromKey(Key.LeftCtrl) },
        new ActionMeta { action = ControlAction.Sprint,            label = "Lari Cepat",                  defaultBinding = InputBinding.FromKey(Key.LeftShift) },
        new ActionMeta { action = ControlAction.MoveLeft,          label = "Menyamping Kiri",             defaultBinding = InputBinding.FromKey(Key.A) },
        new ActionMeta { action = ControlAction.MoveRight,         label = "Menyamping Kanan",            defaultBinding = InputBinding.FromKey(Key.D) },
        new ActionMeta { action = ControlAction.MoveBack,          label = "Jalan Mundur",                defaultBinding = InputBinding.FromKey(Key.S) },
        new ActionMeta { action = ControlAction.MoveForward,       label = "Jalan Maju",                  defaultBinding = InputBinding.FromKey(Key.W) },

        // 5. Utilitas, Sosial & Navigasi Menu
        new ActionMeta { action = ControlAction.MobEffects,        label = "Efek Mob",                    defaultBinding = InputBinding.FromKey(Key.Z) },
        new ActionMeta { action = ControlAction.Chat,              label = "Tombol Obrolan",              defaultBinding = InputBinding.FromKey(Key.T) },
        new ActionMeta { action = ControlAction.Command,           label = "Buka Perintah",               defaultBinding = InputBinding.FromKey(Key.Slash) },
        new ActionMeta { action = ControlAction.Emote,             label = "Emosi",                       defaultBinding = InputBinding.FromKey(Key.B) },
        new ActionMeta { action = ControlAction.IdentifyBlock,     label = "Identifikasi Blok",           defaultBinding = InputBinding.None },
        new ActionMeta { action = ControlAction.Screenshot,        label = "Ambil Cuplikan Layar",        defaultBinding = InputBinding.FromKey(Key.F2) },
        new ActionMeta { action = ControlAction.SocialDrawer,      label = "Laci Sosial",                 defaultBinding = InputBinding.FromKey(Key.F4) },
        new ActionMeta { action = ControlAction.MenuTabLeft,       label = "Tab Menu Kiri",               defaultBinding = InputBinding.FromKey(Key.LeftBracket) },
        new ActionMeta { action = ControlAction.MenuTabRight,      label = "Tab Menu Kanan",              defaultBinding = InputBinding.FromKey(Key.RightBracket) },
        new ActionMeta { action = ControlAction.MenuCancel,        label = "Menu Batal",                  defaultBinding = InputBinding.FromMouse(4) },
        new ActionMeta { action = ControlAction.Notifications,     label = "Buka Pemberitahuan",          defaultBinding = InputBinding.FromKey(Key.N) },

        // 6. Akord (CTRL + ALT)
        new ActionMeta { action = ControlAction.ChordCopyCoords,   label = "Salin Koordinat",             defaultBinding = InputBinding.FromKey(Key.C), isChord = true }
    };

    static readonly Dictionary<ControlAction, InputBinding> activeBindings = new Dictionary<ControlAction, InputBinding>();
    static readonly Dictionary<ControlAction, InputBinding> defaultMap = new Dictionary<ControlAction, InputBinding>();
    static bool initialized;

    public static event Action OnBindingsChanged;

    static void EnsureLoaded()
    {
        if (initialized) return;
        initialized = true;
        defaultMap.Clear();
        activeBindings.Clear();

        for (int i = 0; i < AllActions.Length; i++)
        {
            var meta = AllActions[i];
            defaultMap[meta.action] = meta.defaultBinding;
            string saved = PlayerPrefs.GetString(PrefPrefix + meta.action, string.Empty);
            activeBindings[meta.action] = InputBinding.Deserialize(saved, meta.defaultBinding);
        }

        // Lindungi aksi utama: Jangan pernah biarkan DropItem bentrok dengan Klik Kanan (UsePlaceItem) / Klik Kiri (AttackDestroy)!
        SanitizeConflictingPrimaryMouseBindings();
    }

    private static bool BindingsEqual(InputBinding a, InputBinding b)
    {
        if (a.kind != b.kind) return false;
        if (a.kind == InputBindingKind.Key) return a.key == b.key;
        if (a.kind == InputBindingKind.MouseButton) return a.mouseButton == b.mouseButton;
        return true;
    }

    private static void SanitizeConflictingPrimaryMouseBindings()
    {
        bool changed = false;

        if (!activeBindings.TryGetValue(ControlAction.UsePlaceItem, out var useBind) || useBind.IsNone)
        {
            useBind = InputBinding.FromMouse(1);
            activeBindings[ControlAction.UsePlaceItem] = useBind;
            PlayerPrefs.SetString(PrefPrefix + ControlAction.UsePlaceItem, useBind.Serialize());
            changed = true;
        }

        if (activeBindings.TryGetValue(ControlAction.DropItem, out var dropBind))
        {
            bool dropIsRightClick = dropBind.kind == InputBindingKind.MouseButton && dropBind.mouseButton == 1;
            bool dropIsLeftClick  = dropBind.kind == InputBindingKind.MouseButton && dropBind.mouseButton == 0;
            bool collidesWithUse  = !dropBind.IsNone && BindingsEqual(dropBind, useBind);
            if (dropIsRightClick || dropIsLeftClick || collidesWithUse)
            {
                var safeDrop = InputBinding.FromKey(Key.Q);
                activeBindings[ControlAction.DropItem] = safeDrop;
                PlayerPrefs.SetString(PrefPrefix + ControlAction.DropItem, safeDrop.Serialize());
                changed = true;
            }
        }

        if (changed) PlayerPrefs.Save();
    }

    public static InputBinding GetBinding(ControlAction action)
    {
        EnsureLoaded();
        return activeBindings.TryGetValue(action, out var b) ? b : InputBinding.None;
    }

    public static InputBinding GetDefaultBinding(ControlAction action)
    {
        EnsureLoaded();
        return defaultMap.TryGetValue(action, out var b) ? b : InputBinding.None;
    }

    public static void SetBinding(ControlAction action, InputBinding binding, bool savePrefs = true)
    {
        EnsureLoaded();
        // Cegah Jatuhkan Item (DropItem) menimpa Klik Kiri / Klik Kanan agar menanam/menyerang tidak pernah salah buang item!
        if (action == ControlAction.DropItem && binding.kind == InputBindingKind.MouseButton && (binding.mouseButton == 0 || binding.mouseButton == 1))
        {
            binding = InputBinding.FromKey(Key.Q);
        }
        activeBindings[action] = binding;
        PlayerPrefs.SetString(PrefPrefix + action, binding.Serialize());
        if (savePrefs) PlayerPrefs.Save();
        OnBindingsChanged?.Invoke();
    }

    public static void ResetAllToDefaults()
    {
        EnsureLoaded();
        for (int i = 0; i < AllActions.Length; i++)
        {
            var meta = AllActions[i];
            activeBindings[meta.action] = meta.defaultBinding;
            PlayerPrefs.DeleteKey(PrefPrefix + meta.action);
        }
        PlayerPrefs.Save();
        OnBindingsChanged?.Invoke();
    }

    public static bool IsPressed(ControlAction action)
    {
        var b = GetBinding(action);
        return EvaluateBinding(b, pressedThisFrame: false);
    }

    public static bool WasPressedThisFrame(ControlAction action)
    {
        var b = GetBinding(action);
        return EvaluateBinding(b, pressedThisFrame: true);
    }

    public static bool IsChordPressedThisFrame(ControlAction action)
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        bool alt  = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
        if (!ctrl || !alt) return false;
        return WasPressedThisFrame(action);
    }

    static bool EvaluateBinding(InputBinding b, bool pressedThisFrame)
    {
        if (b.kind == InputBindingKind.Key && b.key != Key.None)
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            KeyControl ctrl = kb[b.key];
            if (ctrl == null) return false;
            return pressedThisFrame ? ctrl.wasPressedThisFrame : ctrl.isPressed;
        }

        if (b.kind == InputBindingKind.MouseButton)
        {
            var ms = Mouse.current;
            if (ms == null) return false;
            ButtonControl btn = b.mouseButton switch
            {
                0 => ms.leftButton,
                1 => ms.rightButton,
                2 => ms.middleButton,
                3 => ms.backButton,
                4 => ms.forwardButton,
                _ => null
            };
            if (btn == null) return false;
            return pressedThisFrame ? btn.wasPressedThisFrame : btn.isPressed;
        }

        return false;
    }

    /// <summary>Menangkap input keyboard atau tombol mouse 1..5 pertama yang ditekan saat mode rebind.</summary>
    public static bool TryCaptureAnyInput(out InputBinding captured, out bool cancelled, out bool cleared)
    {
        captured = InputBinding.None;
        cancelled = false;
        cleared = false;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame)
            {
                cancelled = true;
                return true;
            }
            if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)
            {
                cleared = true;
                captured = InputBinding.None;
                return true;
            }

            foreach (var kc in kb.allKeys)
            {
                if (kc == null || !kc.wasPressedThisFrame) continue;
                Key k = kc.keyCode;
                if (k == Key.None || k == Key.Escape || k == Key.LeftMeta || k == Key.RightMeta || k == Key.ContextMenu)
                    continue;
                captured = InputBinding.FromKey(k);
                return true;
            }
        }

        var ms = Mouse.current;
        if (ms != null)
        {
            if (ms.leftButton.wasPressedThisFrame)    { captured = InputBinding.FromMouse(0); return true; }
            if (ms.rightButton.wasPressedThisFrame)   { captured = InputBinding.FromMouse(1); return true; }
            if (ms.middleButton.wasPressedThisFrame)  { captured = InputBinding.FromMouse(2); return true; }
            if (ms.backButton.wasPressedThisFrame)    { captured = InputBinding.FromMouse(3); return true; }
            if (ms.forwardButton.wasPressedThisFrame) { captured = InputBinding.FromMouse(4); return true; }
        }

        return false;
    }

    public static string FormatDisplayName(InputBinding b)
    {
        if (b.IsNone) return "Belum Ditetapkan";

        if (b.kind == InputBindingKind.MouseButton)
        {
            return b.mouseButton switch
            {
                0 => "Tombol 1",
                1 => "Tombol 2",
                2 => "Tombol 3",
                3 => "Tombol 4",
                4 => "Tombol 5",
                _ => "Mouse"
            };
        }

        return b.key switch
        {
            Key.Space        => "SPACE",
            Key.LeftShift    => "SHIFT",
            Key.RightShift   => "R-SHIFT",
            Key.LeftCtrl     => "CONTROL",
            Key.RightCtrl    => "R-CONTROL",
            Key.LeftAlt      => "ALT",
            Key.RightAlt     => "R-ALT",
            Key.Tab          => "TAB",
            Key.Enter        => "RETURN",
            Key.NumpadEnter  => "NUM ENTER",
            Key.Slash        => "SLASH",
            Key.Backslash    => "BACKSLASH",
            Key.LeftBracket  => "LBRACKET",
            Key.RightBracket => "RBRACKET",
            Key.Backquote    => "GRAVE",
            Key.Minus        => "-",
            Key.Equals       => "=",
            Key.Comma        => ",",
            Key.Period       => ".",
            Key.Semicolon    => ";",
            Key.Quote        => "'",
            Key.Digit0       => "0",
            Key.Digit1       => "1",
            Key.Digit2       => "2",
            Key.Digit3       => "3",
            Key.Digit4       => "4",
            Key.Digit5       => "5",
            Key.Digit6       => "6",
            Key.Digit7       => "7",
            Key.Digit8       => "8",
            Key.Digit9       => "9",
            Key.UpArrow      => "ATAS",
            Key.DownArrow    => "BAWAH",
            Key.LeftArrow    => "KIRI",
            Key.RightArrow   => "KANAN",
            _                => b.key.ToString().ToUpperInvariant()
        };
    }
}

/// <summary>
/// Menjalankan pintasan utilitas Keyboard & Mouse secara otomatis di Play Mode:
/// - Ambil Cuplikan Layar (default F2) → menyimpan PNG ke folder Screenshots
/// - Akord Salin Koordinat (default CTRL + ALT + C) → menyalin posisi X, Y, Z ke clipboard
/// </summary>
public class EldaraKeybindShortcutRunner : MonoBehaviour
{
    static EldaraKeybindShortcutRunner instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("EldaraKeybindShortcutRunner");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EldaraKeybindShortcutRunner>();
    }

    void Update()
    {
        if (EldaraSettingsPanelUI.IsRebindingKey) return;

        // 1. Ambil Cuplikan Layar (default F2)
        if (EldaraInputBindings.WasPressedThisFrame(ControlAction.Screenshot))
        {
            CaptureScreenshot();
        }

        // 2. Akord CTRL + ALT + C → Salin Koordinat pemain ke clipboard
        if (SceneManager.GetActiveScene().name != "MainMenu" &&
            EldaraInputBindings.IsChordPressedThisFrame(ControlAction.ChordCopyCoords))
        {
            CopyPlayerCoordinates();
        }
    }

    static void CaptureScreenshot()
    {
        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "Screenshots");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string file = $"Eldara_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string fullPath = Path.Combine(dir, file);
            ScreenCapture.CaptureScreenshot(fullPath);
            InventoryUI.ShowToast($"<color=#72F5A8>Cuplikan layar disimpan:</color> {file}");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Eldara] Gagal menyimpan cuplikan layar: " + ex.Message);
        }
    }

    static void CopyPlayerCoordinates()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        Vector3 p = player.transform.position;
        string coordText = $"{Mathf.RoundToInt(p.x)}, {Mathf.RoundToInt(p.y)}, {Mathf.RoundToInt(p.z)}";
        GUIUtility.systemCopyBuffer = coordText;
        InventoryUI.ShowToast($"<color=#7CC8FF>Koordinat disalin:</color> {coordText}");
    }
}
