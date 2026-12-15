using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Eldara;

/// <summary>
/// Indikator 10 Gelembung Napas (Oksigen) HD saat pemain menyelam di dalam air pada Mode Survival.
/// - Otomatis muncul saat kepala/kamera masuk ke bawah permukaan air (Samudra, Danau Desa, Danau Alami, atau OceanWorld).
/// - Hanya aktif di Mode Survival (disembunyikan & oksigen penuh di Mode Creative).
/// - Jika semua gelembung habis, pemain mulai menerima damage tenggelam secara berkala hingga naik ke permukaan.
/// </summary>
public class PlayerUnderwaterOxygenHUD : MonoBehaviour
{
    public const int BubbleCount = 10;
    public float maxOxygenSeconds = 15.0f;
    public float oxygenRecoverRate = 4.5f;
    public float drownDamageInterval = 1.15f;
    public float drownDamageAmount = 8.0f;

    private static PlayerUnderwaterOxygenHUD instance;

    private float currentOxygen;
    private float drownTimer;
    private float lowAirToastCooldown;

    private PlayerController playerCtrl;
    private Health playerHealth;

    private GameObject canvasGo;
    private CanvasGroup barGroup;
    private readonly Image[] bubbleImages = new Image[BubbleCount];
    private readonly RectTransform[] bubbleRts = new RectTransform[BubbleCount];
    private TextMeshProUGUI airLabelText;

    private static Sprite spBubbleFull;
    private static Sprite spBubblePop;
    private static Sprite spBubbleEmpty;

    private AudioSource audioSrc;
    private static AudioClip clipBubblePop;
    private static AudioClip clipDrownHurt;
    private static AudioClip clipSurfaceGasp;
    private int lastWholeBubbles = BubbleCount;
    private bool wasUnderwater;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot()
    {
        EnsureCreated(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureCreated(scene);
    }

    private static void EnsureCreated(Scene scene)
    {
        if (!Application.isPlaying || !scene.IsValid() || scene.name == "MainMenu") return;
        if (instance != null) return;

        var go = new GameObject("PlayerUnderwaterOxygenHUD");
        instance = go.AddComponent<PlayerUnderwaterOxygenHUD>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        currentOxygen = maxOxygenSeconds;
        lastWholeBubbles = BubbleCount;
        InitAudio();
        BuildBubbleUI();
    }

    private void InitAudio()
    {
        EnsureAudioClips();
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.spatialBlend = 0f;
        audioSrc.loop = false;
        audioSrc.playOnAwake = false;
        audioSrc.volume = 0.72f;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (canvasGo != null) Destroy(canvasGo);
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
                playerHealth = playerCtrl.GetComponent<Health>()
                            ?? playerCtrl.GetComponentInChildren<Health>()
                            ?? playerCtrl.GetComponentInParent<Health>();
            }
        }

        // Hanya aktif di Mode Survival
        if (EldaraWorldStore.IsCreativeMode || playerCtrl == null || (playerHealth != null && playerHealth.Current <= 0f))
        {
            currentOxygen = maxOxygenSeconds;
            drownTimer = 0f;
            SetBarVisible(false, dt);
            return;
        }

        bool underwater = IsPlayerHeadUnderwater();

        if (underwater && !EldaraMagicBuffSystem.HasWaterBreathing)
        {
            currentOxygen = Mathf.Max(0f, currentOxygen - dt);
            int curWholeBubbles = Mathf.CeilToInt(Mathf.Clamp01(currentOxygen / Mathf.Max(0.1f, maxOxygenSeconds)) * BubbleCount);
            if (curWholeBubbles < lastWholeBubbles)
            {
                // Bunyi gelembung udara pecah/hilang setiap 1 gelembung berkurang!
                PlayBubblePopSfx(curWholeBubbles);
            }
            lastWholeBubbles = curWholeBubbles;

            if (currentOxygen <= 0f)
            {
                drownTimer += dt;
                if (drownTimer >= drownDamageInterval)
                {
                    drownTimer = 0f;
                    ApplyDrownDamage();
                }
            }
            else
            {
                drownTimer = 0f;
            }
        }
        else
        {
            // Jika baru saja naik ke permukaan setelah gelembung berkurang cukup banyak, putar bunyi tarikan napas lega
            if (wasUnderwater && !underwater && lastWholeBubbles <= 7 && audioSrc != null && clipSurfaceGasp != null)
            {
                audioSrc.pitch = 1.0f;
                audioSrc.PlayOneShot(clipSurfaceGasp, 0.58f);
            }
            drownTimer = 0f;
            currentOxygen = Mathf.Min(maxOxygenSeconds, currentOxygen + oxygenRecoverRate * dt);
            lastWholeBubbles = Mathf.CeilToInt(Mathf.Clamp01(currentOxygen / Mathf.Max(0.1f, maxOxygenSeconds)) * BubbleCount);
        }
        wasUnderwater = underwater;

        if (lowAirToastCooldown > 0f)
            lowAirToastCooldown = Mathf.Max(0f, lowAirToastCooldown - dt);

        bool uiBlocking =
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen;

        bool shouldShow = !uiBlocking && (underwater || currentOxygen < maxOxygenSeconds - 0.05f);
        SetBarVisible(shouldShow, dt);

        if (barGroup != null && barGroup.alpha > 0.01f)
            RefreshBubbleVisuals();
    }

    private bool IsPlayerHeadUnderwater()
    {
        Camera cam = Camera.main;
        Vector3 headPos = cam != null
            ? cam.transform.position
            : (playerCtrl.transform.position + Vector3.up * 1.48f);

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "OceanWorld")
        {
            return headPos.y < -0.05f;
        }

        float waterY;
        if (EldaraLakeWaterSwim.TryGetLakeWaterLevel(headPos.x, headPos.z, out waterY))
        {
            return headPos.y < waterY - 0.06f;
        }

        return false;
    }

    private void ApplyDrownDamage()
    {
        if (playerHealth == null || playerCtrl == null) return;
        Vector3 pos = playerCtrl.transform.position + Vector3.up * 1.2f;
        GoblinWildAI.ApplyDamageToPlayer(playerHealth, pos, drownDamageAmount, isPoison: false);
        if (audioSrc != null && clipDrownHurt != null)
        {
            audioSrc.pitch = Random.Range(0.92f, 1.06f);
            audioSrc.PlayOneShot(clipDrownHurt, 0.78f);
        }
        EldaraGameplayFx.SpawnBurst(pos, new Color(0.32f, 0.88f, 1.00f), new Color(0.95f, 0.25f, 0.30f), 10, 2.8f, 0.08f, 0.45f);

        if (lowAirToastCooldown <= 0f)
        {
            lowAirToastCooldown = 3.5f;
            InventoryUI.ShowToast("<color=#5CE1FF>⚠ Kehabisan napas! Tahan [Spasi] untuk naik ke permukaan air!</color>");
        }
    }

    private void SetBarVisible(bool show, float dt)
    {
        if (barGroup == null) return;
        barGroup.alpha = Mathf.MoveTowards(barGroup.alpha, show ? 1f : 0f, dt * 6.5f);
    }

    private void RefreshBubbleVisuals()
    {
        float ratio = Mathf.Clamp01(currentOxygen / Mathf.Max(0.1f, maxOxygenSeconds));
        float exactBubbles = ratio * BubbleCount;
        int fullCount = Mathf.FloorToInt(exactBubbles);
        float frac = exactBubbles - fullCount;
        bool lowAir = exactBubbles <= 3.0f;
        float tNow = Time.unscaledTime;

        for (int i = 0; i < BubbleCount; i++)
        {
            var img = bubbleImages[i];
            if (img == null) continue;

            if (i < fullCount)
            {
                img.sprite = spBubbleFull;
                img.color = Color.white;
            }
            else if (i == fullCount && frac > 0.08f)
            {
                img.sprite = frac > 0.45f ? spBubbleFull : spBubblePop;
                img.color = Color.white;
            }
            else
            {
                img.sprite = spBubbleEmpty;
                img.color = new Color(1f, 1f, 1f, 0.42f);
            }

            if (bubbleRts[i] != null)
            {
                float jitterY = lowAir && i <= fullCount
                    ? Mathf.Sin(tNow * 16f + i * 1.3f) * 2.8f
                    : Mathf.Sin(tNow * 3.2f + i * 0.55f) * 1.1f;
                Vector2 p = bubbleRts[i].anchoredPosition;
                bubbleRts[i].anchoredPosition = new Vector2(p.x, jitterY);
            }
        }

        if (airLabelText != null)
        {
            airLabelText.text = currentOxygen <= 0.01f
                ? "<color=#FF5C6C>KEHABISAN NAPAS!</color>"
                : $"<color=#9BEBFF>NAPAS ({Mathf.CeilToInt(currentOxygen)}s)</color>";
        }
    }

    private void BuildBubbleUI()
    {
        EnsureBubbleSprites();

        canvasGo = new GameObject("UnderwaterOxygen_Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 42;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        const float iconSize = 26f;
        const float gap = 5f;
        const float stride = iconSize + gap;
        float totalW = BubbleCount * iconSize + (BubbleCount - 1) * gap;

        var rootGo = new GameObject("OxygenBubblesRoot", typeof(RectTransform), typeof(CanvasGroup));
        rootGo.transform.SetParent(canvasGo.transform, false);
        barGroup = rootGo.GetComponent<CanvasGroup>();
        barGroup.alpha = 0f;
        barGroup.interactable = false;
        barGroup.blocksRaycasts = false;

        var rt = rootGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot     = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 142f);
        rt.sizeDelta = new Vector2(totalW + 24f, 54f);

        // Latar gelap transparan halus agar gelembung tetap kontras di bawah air biru terang
        var bg = rootGo.AddComponent<Image>();
        bg.color = new Color(0.03f, 0.09f, 0.16f, 0.62f);
        bg.raycastTarget = false;

        // Label kecil di atas deretan gelembung
        var lblGo = new GameObject("OxygenLabel", typeof(RectTransform));
        lblGo.transform.SetParent(rootGo.transform, false);
        var lrt = lblGo.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0f, 1f); lrt.anchorMax = new Vector2(1f, 1f);
        lrt.pivot = new Vector2(0.5f, 1f);
        lrt.anchoredPosition = new Vector2(0f, -2f);
        lrt.sizeDelta = new Vector2(0f, 18f);
        airLabelText = lblGo.AddComponent<TextMeshProUGUI>();
        airLabelText.fontSize = 13f;
        airLabelText.fontStyle = FontStyles.Bold;
        airLabelText.alignment = TextAlignmentOptions.Center;
        airLabelText.raycastTarget = false;

        // Container 10 gelembung
        var rowGo = new GameObject("BubblesRow", typeof(RectTransform));
        rowGo.transform.SetParent(rootGo.transform, false);
        var rowRt = rowGo.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 0f);
        rowRt.anchorMax = new Vector2(0.5f, 0f);
        rowRt.pivot     = new Vector2(0.5f, 0f);
        rowRt.anchoredPosition = new Vector2(0f, 6f);
        rowRt.sizeDelta = new Vector2(totalW, iconSize);

        for (int i = 0; i < BubbleCount; i++)
        {
            var bGo = new GameObject($"Bubble_{i + 1}", typeof(RectTransform), typeof(Image));
            bGo.transform.SetParent(rowGo.transform, false);
            var brt = bGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot     = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(iconSize, iconSize);
            brt.anchoredPosition = new Vector2(iconSize * 0.5f + i * stride, 0f);

            var img = bGo.GetComponent<Image>();
            img.sprite = spBubbleFull;
            img.preserveAspect = true;
            img.raycastTarget = false;

            bubbleImages[i] = img;
            bubbleRts[i] = brt;
        }
    }

    private static void EnsureBubbleSprites()
    {
        if (spBubbleFull != null) return;
        spBubbleFull  = MakeBubbleSprite(state: 2);
        spBubblePop   = MakeBubbleSprite(state: 1);
        spBubbleEmpty = MakeBubbleSprite(state: 0);
    }

    private static Sprite MakeBubbleSprite(int state)
    {
        const int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color[s * s];
        float c = (s - 1) * 0.5f;
        float rad = s * 0.42f;

        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float dx = (x - c) / rad;
            float dy = (y - c) / rad;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            Color col = Color.clear;

            if (state == 2) // Gelembung penuh HD mengkilap
            {
                if (dist <= 1.0f)
                {
                    float rim = Mathf.SmoothStep(0.62f, 0.96f, dist);
                    float edgeFade = 1f - Mathf.SmoothStep(0.92f, 1.0f, dist);
                    Color inner = new Color(0.16f, 0.72f, 0.98f, 0.52f);
                    Color outer = new Color(0.66f, 0.95f, 1.00f, 0.96f);
                    col = Color.Lerp(inner, outer, rim);

                    // Kilau spekular putih di kanan-atas gelembung
                    float hx = dx + 0.34f;
                    float hy = dy - 0.36f;
                    float hDist = Mathf.Sqrt(hx * hx + hy * hy);
                    if (hDist < 0.28f)
                    {
                        float spec = 1f - (hDist / 0.28f);
                        col = Color.Lerp(col, Color.white, spec * 0.92f);
                    }
                    // Kilau sekunder kecil di kiri-bawah
                    float hx2 = dx - 0.35f;
                    float hy2 = dy + 0.38f;
                    float hDist2 = Mathf.Sqrt(hx2 * hx2 + hy2 * hy2);
                    if (hDist2 < 0.16f)
                        col = Color.Lerp(col, new Color(0.85f, 0.98f, 1f, 0.95f), (1f - hDist2 / 0.16f) * 0.55f);

                    col.a *= edgeFade;
                }
            }
            else if (state == 1) // Gelembung setengah pecah (popping)
            {
                float ang = Mathf.Atan2(dy, dx);
                float burst = Mathf.Abs(Mathf.Sin(ang * 4f));
                if (dist > 0.58f && dist < 0.96f && burst > 0.42f)
                {
                    col = new Color(0.75f, 0.96f, 1.00f, 0.90f);
                }
            }
            else // Slot gelembung kosong (cincin tipis transparan)
            {
                if (dist >= 0.74f && dist <= 0.96f)
                {
                    float a = 1f - Mathf.Abs(dist - 0.85f) / 0.12f;
                    col = new Color(0.32f, 0.62f, 0.80f, Mathf.Clamp01(a) * 0.65f);
                }
            }

            px[y * s + x] = col;
        }

        tex.SetPixels(px);
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 64f);
    }

    private void PlayBubblePopSfx(int remainingBubbles)
    {
        if (audioSrc == null || clipBubblePop == null) return;
        // Semakin tipis sisa gelembung (<= 3), bunyi pop sedikit lebih tinggi & tegas sebagai peringatan!
        audioSrc.pitch = remainingBubbles <= 3
            ? Random.Range(1.18f, 1.32f)
            : Random.Range(0.92f, 1.08f);
        audioSrc.PlayOneShot(clipBubblePop, remainingBubbles <= 3 ? 0.82f : 0.62f);
    }

    private static void EnsureAudioClips()
    {
        if (clipBubblePop != null) return;
        clipBubblePop   = BuildBubblePopClip();
        clipDrownHurt   = BuildDrownHurtClip();
        clipSurfaceGasp = BuildSurfaceGaspClip();
    }

    /// <summary>Suara gelembung udara pecah ("blup-pop") yang jernih ala Minecraft.</summary>
    private static AudioClip BuildBubblePopClip()
    {
        const int sr = 22050;
        const float dur = 0.13f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            // Pitch naik cepat khas gelembung air pecah (320 Hz -> 940 Hz)
            float freq = Mathf.Lerp(320f, 940f, p * p);
            float env = Mathf.Sin(p * Mathf.PI) * Mathf.Exp(-p * 2.2f);
            float pop = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.78f
                      + Mathf.Sin(2f * Mathf.PI * (freq * 1.5f) * t) * 0.22f;
            data[i] = Mathf.Clamp(pop * env * 0.92f, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("OxygenSFX_BubblePop", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>Suara glug-glug tegang saat kehabisan napas (tenggelam).</summary>
    private static AudioClip BuildDrownHurtClip()
    {
        const int sr = 22050;
        const float dur = 0.34f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 44819u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Exp(-p * 3.6f);
            float f = Mathf.Lerp(180f, 72f, p) + Mathf.Sin(t * 36f) * 28f;
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            float s = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f + white * 0.30f) * env;
            data[i] = Mathf.Clamp(s * 0.90f, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("OxygenSFX_Drown", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>Suara tarikan napas lembut + percikan air saat kembali ke permukaan.</summary>
    private static AudioClip BuildSurfaceGaspClip()
    {
        const int sr = 22050;
        const float dur = 0.32f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 66109u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Sin(p * Mathf.PI) * 0.55f;
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            float breath = white * env + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 440f, p) * t) * env * 0.25f;
            data[i] = Mathf.Clamp(breath, -0.9f, 0.9f);
        }
        var c = AudioClip.Create("OxygenSFX_SurfaceGasp", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }
}
