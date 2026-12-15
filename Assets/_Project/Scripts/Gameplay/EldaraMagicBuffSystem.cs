using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Sistem Buff Ramuan &amp; Buku Sihir Positif (Referensi Minecraft — tanpa efek negatif apa pun!).
/// Mengelola durasi aktif, efek langsung pada pemain (Regenerasi, Speed, Water Breathing, Night Vision,
/// Strength/Sharpness, Resistance/Protection, Efficiency, Fortune, Looting, Mending, Depth Strider),
/// serta HUD daftar buff aktif di layar.
/// </summary>
public class EldaraMagicBuffSystem : MonoBehaviour
{
    private static EldaraMagicBuffSystem instance;

    private readonly Dictionary<string, float> activeBuffs = new Dictionary<string, float>();
    private readonly List<string> expiredKeys = new List<string>();

    private PlayerController playerCtrl;
    private Health playerHealth;
    private float baseWalkSpeed, baseRunSpeed, baseJumpSpeed;
    private bool cachedBaseMovement;
    private bool nightVisionApplied;
    private Color savedAmbientColor;

    private GameObject canvasGo;
    private TextMeshProUGUI buffListText;
    private CanvasGroup buffPanelGroup;

    // ── Query statis untuk sistem lain ──
    public static bool HasWaterBreathing => instance != null && instance.GetRemaining("water_breathing") > 0f;
    public static bool HasFireResistance => instance != null && instance.GetRemaining("fire_resistance") > 0f;
    public static bool HasNightVision    => instance != null && instance.GetRemaining("night_vision") > 0f;
    public static bool HasFortuneBuff    => instance != null && instance.GetRemaining("fortune") > 0f;
    public static bool HasFeatherFalling => instance != null && instance.GetRemaining("feather_falling") > 0f;

    public static float GetAttackDamageMultiplier()
    {
        if (instance == null) return 1f;
        float mult = 1f;
        if (instance.GetRemaining("strength") > 0f) mult += 0.45f;
        if (instance.GetRemaining("sharpness") > 0f) mult += 0.35f;
        return mult;
    }

    public static float GetIncomingDamageMultiplier()
    {
        if (instance == null) return 1f;
        float red = 0f;
        if (instance.GetRemaining("resistance") > 0f) red += 0.35f;
        if (instance.GetRemaining("protection") > 0f) red += 0.30f;
        return Mathf.Clamp(1f - red, 0.30f, 1f);
    }

    public static float GetMiningSpeedMultiplier()
    {
        if (instance == null) return 1f;
        return instance.GetRemaining("efficiency") > 0f ? 1.50f : 1f;
    }

    public static float GetLootXpMultiplier()
    {
        if (instance == null) return 1f;
        return instance.GetRemaining("looting") > 0f ? 1.50f : 1f;
    }

    public static void NotifyKillForMending()
    {
        if (instance == null || instance.GetRemaining("mending") <= 0f) return;
        if (instance.playerHealth != null && instance.playerHealth.Current > 0f)
            instance.playerHealth.Heal(14f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => EnsureCreated(SceneManager.GetActiveScene());

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureCreated(scene);

    public static EldaraMagicBuffSystem EnsureCreated(Scene scene)
    {
        if (!Application.isPlaying || !scene.IsValid() || scene.name == "MainMenu") return null;
        if (instance != null) return instance;
        var go = new GameObject("EldaraMagicBuffSystem");
        instance = go.AddComponent<EldaraMagicBuffSystem>();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        BuildBuffHud();
    }

    private void OnDestroy()
    {
        RestoreNightVisionIfNeeded();
        RestoreMovementIfNeeded();
        if (instance == this) instance = null;
        if (canvasGo != null) Destroy(canvasGo);
    }

    /// <summary>
    /// Dipanggil dari Inventory.UseItem() saat pemain mengonsumsi Ramuan atau Buku Sihir.
    /// Mengembalikan true jika item termasuk item sihir/ramuan positif &amp; berhasil dipakai.
    /// </summary>
    public static bool TryConsumeMagicItem(string itemId, PlayerController pc, Health hp)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        if (!itemId.StartsWith("potion_") && !itemId.StartsWith("book_")) return false;

        var sys = EnsureCreated(SceneManager.GetActiveScene());
        if (sys == null) return false;
        if (pc != null) sys.playerCtrl = pc;
        if (hp != null) sys.playerHealth = hp;

        return sys.ApplyMagicItemInternal(itemId);
    }

    private bool ApplyMagicItemInternal(string id)
    {
        Vector3 fxPos = playerCtrl != null ? playerCtrl.transform.position + Vector3.up * 1.1f : Vector3.zero;

        switch (id)
        {
            // ── RAMUAN POSITIF MINECRAFT ──
            case "potion_healing":
                if (playerHealth != null) playerHealth.Heal(65f);
                SpawnFx(fxPos, new Color(1.00f, 0.28f, 0.42f));
                InventoryUI.ShowToast("<color=#FF708D>♥ Ramuan Penyembuhan diminum! (+65 HP)</color>");
                return true;

            case "potion_regeneration":
                SetBuff("regeneration", 45f);
                SpawnFx(fxPos, new Color(1.00f, 0.48f, 0.78f));
                InventoryUI.ShowToast("<color=#FF88C8>✦ Ramuan Regenerasi aktif (45 detik)!</color>");
                return true;

            case "potion_swiftness":
                SetBuff("swiftness", 90f);
                SpawnFx(fxPos, new Color(0.45f, 0.88f, 1.00f));
                InventoryUI.ShowToast("<color=#7EE4FF>⚡ Ramuan Kecepatan aktif (+40% Speed, 90 detik)!</color>");
                return true;

            case "potion_strength":
                SetBuff("strength", 90f);
                SpawnFx(fxPos, new Color(1.00f, 0.42f, 0.24f));
                InventoryUI.ShowToast("<color=#FF825C>⚔ Ramuan Kekuatan aktif (+45% Serangan, 90 detik)!</color>");
                return true;

            case "potion_leaping":
                SetBuff("leaping", 90f);
                SpawnFx(fxPos, new Color(0.44f, 0.98f, 0.46f));
                InventoryUI.ShowToast("<color=#7CFF84>⬆ Ramuan Lompatan aktif (90 detik)!</color>");
                return true;

            case "potion_water_breathing":
                SetBuff("water_breathing", 180f);
                SpawnFx(fxPos, new Color(0.24f, 0.82f, 1.00f));
                InventoryUI.ShowToast("<color=#5CE1FF>🫧 Ramuan Napas Air aktif (3 menit tanpa kehabisan napas)!</color>");
                return true;

            case "potion_night_vision":
                SetBuff("night_vision", 180f);
                SpawnFx(fxPos, new Color(0.42f, 0.60f, 1.00f));
                InventoryUI.ShowToast("<color=#8EB0FF>👁 Ramuan Penglihatan Malam aktif (3 menit terang di gua & malam)!</color>");
                return true;

            case "potion_fire_resistance":
                SetBuff("fire_resistance", 180f);
                SpawnFx(fxPos, new Color(1.00f, 0.66f, 0.18f));
                InventoryUI.ShowToast("<color=#FFB84D>🔥 Ramuan Tahan Api aktif (3 menit)!</color>");
                return true;

            case "potion_resistance":
                SetBuff("resistance", 90f);
                SpawnFx(fxPos, new Color(0.72f, 0.56f, 1.00f));
                InventoryUI.ShowToast("<color=#C6A6FF>🛡 Ramuan Ketahanan aktif (-35% Damage, 90 detik)!</color>");
                return true;

            case "potion_health_boost":
                if (playerHealth != null) playerHealth.Heal(45f);
                SetBuff("regeneration", 30f);
                SetBuff("resistance", 60f);
                SpawnFx(fxPos, new Color(1.00f, 0.84f, 0.26f));
                InventoryUI.ShowToast("<color=#FFE066>★ Ramuan Vitalitas aktif! (+45 HP, Regenerasi & Ketahanan)</color>");
                return true;

            // ── BUKU SIHIR POSITIF (ENCHANTED BOOKS MINECRAFT) ──
            case "book_sharpness":
                SetBuff("sharpness", 300f);
                SpawnFx(fxPos, new Color(0.86f, 0.42f, 1.00f));
                InventoryUI.ShowToast("<color=#DF88FF>📖 Buku Sihir Sharpness V aktif (+35% Serangan, 5 menit)!</color>");
                return true;

            case "book_protection":
                SetBuff("protection", 300f);
                SpawnFx(fxPos, new Color(0.54f, 0.76f, 1.00f));
                InventoryUI.ShowToast("<color=#8CC4FF>📖 Buku Sihir Protection IV aktif (-30% Damage, 5 menit)!</color>");
                return true;

            case "book_efficiency":
                SetBuff("efficiency", 300f);
                SpawnFx(fxPos, new Color(1.00f, 0.84f, 0.34f));
                InventoryUI.ShowToast("<color=#FFE066>📖 Buku Sihir Efficiency V aktif (+50% Kecepatan Tambang, 5 menit)!</color>");
                return true;

            case "book_fortune":
                SetBuff("fortune", 300f);
                SpawnFx(fxPos, new Color(0.32f, 0.98f, 0.56f));
                InventoryUI.ShowToast("<color=#62FFA0>📖 Buku Sihir Fortune III aktif (Peluang 2× Hasil Ore, 5 menit)!</color>");
                return true;

            case "book_looting":
                SetBuff("looting", 300f);
                SpawnFx(fxPos, new Color(1.00f, 0.72f, 0.32f));
                InventoryUI.ShowToast("<color=#FFC066>📖 Buku Sihir Looting III aktif (+50% Bonus XP Monster, 5 menit)!</color>");
                return true;

            case "book_depth_strider":
                SetBuff("depth_strider", 300f);
                SpawnFx(fxPos, new Color(0.26f, 0.90f, 1.00f));
                InventoryUI.ShowToast("<color=#5CEBFF>📖 Buku Sihir Depth Strider III aktif (+50% Renang, 5 menit)!</color>");
                return true;

            case "book_mending":
                SetBuff("mending", 300f);
                SpawnFx(fxPos, new Color(0.46f, 1.00f, 0.62f));
                InventoryUI.ShowToast("<color=#82FFA8>📖 Buku Sihir Mending aktif (Pulih +14 HP tiap kalahkan monster, 5 menit)!</color>");
                return true;

            case "book_feather_falling":
                SetBuff("feather_falling", 300f);
                SpawnFx(fxPos, new Color(0.86f, 0.94f, 1.00f));
                InventoryUI.ShowToast("<color=#DCF0FF>📖 Buku Sihir Feather Falling IV aktif (5 menit)!</color>");
                return true;
        }

        return false;
    }

    private void SetBuff(string key, float duration)
    {
        if (activeBuffs.TryGetValue(key, out float cur))
            activeBuffs[key] = Mathf.Max(cur, duration);
        else
            activeBuffs[key] = duration;
    }

    private float GetRemaining(string key) => activeBuffs.TryGetValue(key, out float t) ? t : 0f;

    private static void SpawnFx(Vector3 pos, Color col)
    {
        EldaraGameplayFx.SpawnBurst(pos, col, Color.white, 20, 3.8f, 0.10f, 0.6f);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerCtrl == null)
        {
            playerCtrl = FindFirstObjectByType<PlayerController>();
            if (playerCtrl != null)
            {
                playerHealth = playerCtrl.GetComponent<Health>() ?? playerCtrl.GetComponentInChildren<Health>();
                if (!cachedBaseMovement)
                {
                    baseWalkSpeed = playerCtrl.walkSpeed;
                    baseRunSpeed  = playerCtrl.runSpeed;
                    cachedBaseMovement = true;
                }
            }
        }

        // Countdown semua buff aktif
        if (activeBuffs.Count > 0)
        {
            expiredKeys.Clear();
            var keys = new List<string>(activeBuffs.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                float rem = activeBuffs[k] - dt;
                if (rem <= 0f) expiredKeys.Add(k);
                else activeBuffs[k] = rem;
            }
            for (int i = 0; i < expiredKeys.Count; i++)
                activeBuffs.Remove(expiredKeys[i]);
        }

        // 1. Efek Regenerasi HP
        if (GetRemaining("regeneration") > 0f && playerHealth != null && playerHealth.Current > 0f && playerHealth.Current < playerHealth.max)
        {
            playerHealth.Heal(5.0f * dt);
        }

        // 2. Efek Speed (Swiftness & Depth Strider saat berenang)
        if (playerCtrl != null && cachedBaseMovement)
        {
            float speedMul = 1f;
            if (GetRemaining("swiftness") > 0f) speedMul *= 1.40f;
            if (playerCtrl.isSwimming && GetRemaining("depth_strider") > 0f) speedMul *= 1.45f;
            playerCtrl.walkSpeed = baseWalkSpeed * speedMul;
            playerCtrl.runSpeed  = baseRunSpeed  * speedMul;
        }

        // 3. Efek Night Vision (menerangi kegelapan gua & malam!)
        bool wantNV = GetRemaining("night_vision") > 0f;
        if (wantNV && !nightVisionApplied)
        {
            savedAmbientColor = RenderSettings.ambientLight;
            RenderSettings.ambientLight = new Color(0.76f, 0.82f, 0.94f);
            nightVisionApplied = true;
        }
        else if (!wantNV && nightVisionApplied)
        {
            RestoreNightVisionIfNeeded();
        }

        // 4. Refresh HUD Buff Aktif
        UpdateBuffHud();
    }

    private void RestoreNightVisionIfNeeded()
    {
        if (!nightVisionApplied) return;
        RenderSettings.ambientLight = savedAmbientColor;
        nightVisionApplied = false;
    }

    private void RestoreMovementIfNeeded()
    {
        if (!cachedBaseMovement || playerCtrl == null) return;
        playerCtrl.walkSpeed = baseWalkSpeed;
        playerCtrl.runSpeed  = baseRunSpeed;
    }

    private void BuildBuffHud()
    {
        canvasGo = new GameObject("EldaraMagicBuffs_Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 41;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var panelGo = new GameObject("ActiveBuffsPanel", typeof(RectTransform), typeof(CanvasGroup));
        panelGo.transform.SetParent(canvasGo.transform, false);
        buffPanelGroup = panelGo.GetComponent<CanvasGroup>();
        buffPanelGroup.alpha = 0f;
        buffPanelGroup.interactable = false;
        buffPanelGroup.blocksRaycasts = false;

        var rt = panelGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot     = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-20f, 24f);
        rt.sizeDelta = new Vector2(280f, 220f);

        var bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0.06f, 0.05f, 0.12f, 0.72f);
        bg.raycastTarget = false;

        var txtGo = new GameObject("BuffListText", typeof(RectTransform));
        txtGo.transform.SetParent(panelGo.transform, false);
        var trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(12f, 8f); trt.offsetMax = new Vector2(-12f, -8f);
        buffListText = txtGo.AddComponent<TextMeshProUGUI>();
        buffListText.fontSize = 14f;
        buffListText.alignment = TextAlignmentOptions.BottomRight;
        buffListText.color = Color.white;
        buffListText.raycastTarget = false;
    }

    private void UpdateBuffHud()
    {
        if (buffPanelGroup == null || buffListText == null) return;
        if (activeBuffs.Count == 0)
        {
            buffPanelGroup.alpha = 0f;
            return;
        }

        buffPanelGroup.alpha = 1f;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<color=#DFB0FF><b>✦ EFEK SIHIR AKTIF</b></color>");
        foreach (var kv in activeBuffs)
        {
            string label = kv.Key switch
            {
                "regeneration"    => "♥ Regenerasi",
                "swiftness"       => "⚡ Kecepatan",
                "strength"        => "⚔ Kekuatan",
                "leaping"         => "⬆ Lompatan",
                "water_breathing" => "🫧 Napas Air",
                "night_vision"    => "👁 Penglihatan Malam",
                "fire_resistance" => "🔥 Tahan Api",
                "resistance"      => "🛡 Ketahanan",
                "sharpness"       => "📖 Sharpness V",
                "protection"      => "📖 Protection IV",
                "efficiency"      => "📖 Efficiency V",
                "fortune"         => "📖 Fortune III",
                "looting"         => "📖 Looting III",
                "depth_strider"   => "📖 Depth Strider",
                "mending"         => "📖 Mending",
                "feather_falling" => "📖 Feather Falling",
                _                 => kv.Key
            };
            sb.AppendLine($"{label}  <color=#FFE066>{Mathf.CeilToInt(kv.Value)}s</color>");
        }
        buffListText.text = sb.ToString();
    }
}
