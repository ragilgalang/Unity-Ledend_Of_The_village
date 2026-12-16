using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Pemutar Cutscene Video Sinematik In-Game (kamera sinematik + letterbox hitam atas-bawah + subtitle + audio epik):
/// 1. Cutscene Kebangkitan ANGRY KRAKEN (durasi 4.8 detik saat Kraken nge-charge ke Mode Angry).
/// 2. Cutscene Kebangkitan RELIC AGUNG &amp; 5 PORTAL ELDARA (durasi 7.5 detik saat 7/7 Relic Bioma bersatu).
/// Menggunakan kamera sinematik overlay sementara sehingga kamera pemain tetap 100% utuh setelah selesai.
/// </summary>
public class EldaraCinematicCutscenePlayer : MonoBehaviour
{
    public static EldaraCinematicCutscenePlayer Instance { get; private set; }
    public static bool IsPlayingCutscene => Instance != null && Instance.activeMode != CutsceneMode.None;

    private enum CutsceneMode { None, AngryKraken, GrandTemplePortals }

    private CutsceneMode activeMode = CutsceneMode.None;
    private float elapsed;
    private float duration;
    private Transform focusTarget;
    private Vector3 focusCenter;
    private Vector3[] portalPositions;

    private Camera cutsceneCam;
    private GameObject uiCanvasGo;
    private RectTransform topBarRt, botBarRt;
    private TextMeshProUGUI titleText, subtitleText, skipHintText;
    private CanvasGroup textGroup;
    private AudioSource audioSrc;
    private static AudioClip clipTempleFanfare;
    private static AudioClip clipKrakenRiseBoom;
    private static AudioClip clipKrakenAngryScream;
    private float fxPulseTimer;
    private int portalBurstIdx;
    private bool playedSecondScream;

    private static EldaraCinematicCutscenePlayer EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("EldaraCinematicCutscenePlayer");
        Instance = go.AddComponent<EldaraCinematicCutscenePlayer>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.spatialBlend = 0f;
        audioSrc.playOnAwake = false;
        BuildLetterboxUI();
        EnsureClips();
    }

    private void OnDestroy()
    {
        StopCutscene();
        if (Instance == this) Instance = null;
        if (uiCanvasGo != null) Destroy(uiCanvasGo);
    }

    /// <summary>Memutar animasi cutscene singkat 4.8 detik saat Kraken nge-charge menuju Mode Angry.</summary>
    public static void PlayAngryKrakenCutscene(Transform krakenTr)
    {
        if (!Application.isPlaying || krakenTr == null) return;
        var p = EnsureInstance();
        p.playedSecondScream = false;
        p.StartCutscene(CutsceneMode.AngryKraken, 4.8f, krakenTr, krakenTr.position + Vector3.up * 8f, null,
            "☠  ANGRY KRAKEN BANGKIT  ☠",
            "Semua lapisan perisai hancur! Penguasa Samudra murka dengan kekuatan 1000 HP!");
        if (p.audioSrc != null)
        {
            if (clipKrakenRiseBoom != null) p.audioSrc.PlayOneShot(clipKrakenRiseBoom, 0.78f);
            if (clipKrakenAngryScream != null) p.audioSrc.PlayOneShot(clipKrakenAngryScream, 0.96f);
        }
    }

    /// <summary>Memutar animasi cutscene singkat 7.5 detik saat 7 Relic bersatu memunculkan Relic Agung &amp; 5 Portal!</summary>
    public static void PlayGrandTempleAwakening(Vector3 relicCenterPos, Vector3[] portals)
    {
        if (!Application.isPlaying) return;
        var p = EnsureInstance();
        p.StartCutscene(CutsceneMode.GrandTemplePortals, 7.5f, null, relicCenterPos, portals,
            "✦  RELIC AGUNG ELDARA BANGKIT  ✦",
            "Tujuh Relic Bioma telah bersatu! Relic Agung & 5 Portal Eldara kini terbuka!");
        if (p.audioSrc != null && clipTempleFanfare != null)
            p.audioSrc.PlayOneShot(clipTempleFanfare, 0.85f);
    }

    private void StartCutscene(CutsceneMode mode, float dur, Transform target, Vector3 center, Vector3[] portals, string title, string sub)
    {
        StopCutscene();

        activeMode = mode;
        elapsed = 0f;
        duration = dur;
        focusTarget = target;
        focusCenter = center;
        portalPositions = portals;
        fxPulseTimer = 0f;
        portalBurstIdx = 0;

        // Buat kamera cutscene sinematik overlay sementara
        var camGo = new GameObject("CutsceneCamera_Temp");
        camGo.transform.SetParent(transform, false);
        cutsceneCam = camGo.AddComponent<Camera>();
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            cutsceneCam.CopyFrom(mainCam);
        }
        cutsceneCam.depth = 99f;
        cutsceneCam.fieldOfView = 52f;

        if (titleText != null)
        {
            titleText.text = title;
            titleText.color = mode == CutsceneMode.AngryKraken
                ? new Color(1.00f, 0.32f, 0.36f)
                : new Color(1.00f, 0.86f, 0.34f);
        }
        if (subtitleText != null) subtitleText.text = sub;
        if (uiCanvasGo != null) uiCanvasGo.SetActive(true);
    }

    private void StopCutscene()
    {
        activeMode = CutsceneMode.None;
        if (cutsceneCam != null)
        {
            Destroy(cutsceneCam.gameObject);
            cutsceneCam = null;
        }
        if (uiCanvasGo != null) uiCanvasGo.SetActive(false);
    }

    private void Update()
    {
        if (activeMode == CutsceneMode.None || cutsceneCam == null) return;

        float dt = Time.deltaTime;
        elapsed += dt;

        // Izinkan skip cepat dengan Spasi setelah 1.2 detik
        var kb = Keyboard.current;
        if (elapsed > 1.2f && kb != null && kb.spaceKey.wasPressedThisFrame)
        {
            StopCutscene();
            return;
        }

        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, duration));

        // Animasi letterbox hitam atas-bawah masuk & keluar halus
        float barLerp = t < 0.12f ? (t / 0.12f) : (t > 0.88f ? (1f - t) / 0.12f : 1f);
        float barH = Mathf.SmoothStep(0f, 118f, barLerp);
        if (topBarRt != null) topBarRt.sizeDelta = new Vector2(0f, barH);
        if (botBarRt != null) botBarRt.sizeDelta = new Vector2(0f, barH);
        if (textGroup != null) textGroup.alpha = Mathf.Clamp01(barLerp);

        if (activeMode == CutsceneMode.AngryKraken)
            UpdateAngryKrakenCamera(t, dt);
        else if (activeMode == CutsceneMode.GrandTemplePortals)
            UpdateGrandTempleCamera(t, dt);

        if (elapsed >= duration)
            StopCutscene();
    }

    private void UpdateAngryKrakenCamera(float t, float dt)
    {
        // Sorot tepat ke kepala & mata raksasa Kraken di dalam air (bukan ke atas permukaan air!)
        Vector3 pivot = focusTarget != null ? focusTarget.position + Vector3.up * 6.5f : focusCenter;
        float seaLevel = Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel;

        // Orbit dramatis + zoom-in di dalam air menyorot wajah, mata menyala, & 8 tentakel Kraken!
        float angle  = Mathf.Lerp(-38f, 46f, Mathf.SmoothStep(0f, 1f, t)) * Mathf.Deg2Rad;
        float dist   = Mathf.Lerp(32f, 21f, Mathf.SmoothStep(0f, 1f, t));
        float height = Mathf.Lerp(-2.0f, 2.5f, t);

        Vector3 shake = Random.insideUnitSphere * (0.22f + t * 0.35f);
        Vector3 camPos = pivot + new Vector3(Mathf.Cos(angle) * dist, height, Mathf.Sin(angle) * dist) + shake;
        // Jaga kamera tetap berada di bawah permukaan air (atau sejajar wajah Kraken) agar tidak melihat langit/permukaan kosong!
        camPos.y = Mathf.Min(camPos.y, seaLevel - 1.8f);

        cutsceneCam.transform.position = camPos;
        cutsceneCam.transform.LookAt(pivot + Vector3.up * 1.2f);
        cutsceneCam.fieldOfView = Mathf.Lerp(56f, 44f, t);

        fxPulseTimer -= dt;
        if (fxPulseTimer <= 0f)
        {
            fxPulseTimer = 0.35f;
            EldaraGameplayFx.SpawnBurst(pivot, new Color(1.00f, 0.14f, 0.22f), new Color(1.00f, 0.78f, 0.20f), 22, 11f, 0.22f, 0.8f);
        }

        // Teriakan kedua Kraken di puncak zoom-in cutscene
        if (!playedSecondScream && t >= 0.48f)
        {
            playedSecondScream = true;
            if (audioSrc != null && clipKrakenAngryScream != null)
            {
                audioSrc.pitch = 0.86f;
                audioSrc.PlayOneShot(clipKrakenAngryScream, 0.92f);
            }
        }
    }

    private void UpdateGrandTempleCamera(float t, float dt)
    {
        Vector3 pivot = focusCenter;

        // Fase 1 (0..0.48): Close-up orbit menyorot Relic Agung yang muncul di tengah altar
        // Fase 2 (0.48..1.0): Crane-up & zoom-out megah memperlihatkan ke-5 Portal Agung di sekeliling Kuil!
        float orbitDeg = Mathf.Lerp(0f, 155f, Mathf.SmoothStep(0f, 1f, t));
        float rad = orbitDeg * Mathf.Deg2Rad;
        float dist, height;
        if (t < 0.48f)
        {
            float p1 = t / 0.48f;
            dist = Mathf.Lerp(11f, 16f, p1);
            height = Mathf.Lerp(3.2f, 7.5f, p1);
        }
        else
        {
            float p2 = (t - 0.48f) / 0.52f;
            dist = Mathf.Lerp(16f, 42f, Mathf.SmoothStep(0f, 1f, p2));
            height = Mathf.Lerp(7.5f, 22f, Mathf.SmoothStep(0f, 1f, p2));
        }

        Vector3 camPos = pivot + new Vector3(Mathf.Cos(rad) * dist, height, Mathf.Sin(rad) * dist);
        cutsceneCam.transform.position = camPos;
        cutsceneCam.transform.LookAt(pivot + Vector3.up * 1.2f);
        cutsceneCam.fieldOfView = Mathf.Lerp(46f, 58f, t);

        // Ledakan cahaya berurutan di ke-5 Portal saat kamera mulai zoom-out!
        if (portalPositions != null && t > 0.35f && portalBurstIdx < portalPositions.Length)
        {
            fxPulseTimer -= dt;
            if (fxPulseTimer <= 0f)
            {
                fxPulseTimer = 0.55f;
                Vector3 pp = portalPositions[portalBurstIdx++];
                EldaraGameplayFx.SpawnBurst(pp + Vector3.up * 3.5f,
                    new Color(0.28f, 0.96f, 1.00f), new Color(1.00f, 0.86f, 0.28f), 36, 7.5f, 0.18f, 1.1f);
            }
        }
    }

    private void BuildLetterboxUI()
    {
        uiCanvasGo = new GameObject("CinematicCutscene_Canvas");
        uiCanvasGo.transform.SetParent(transform, false);
        var canvas = uiCanvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = uiCanvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Letterbox Atas
        var topGo = new GameObject("LetterboxTop", typeof(RectTransform), typeof(Image));
        topGo.transform.SetParent(uiCanvasGo.transform, false);
        topBarRt = topGo.GetComponent<RectTransform>();
        topBarRt.anchorMin = new Vector2(0f, 1f); topBarRt.anchorMax = new Vector2(1f, 1f);
        topBarRt.pivot = new Vector2(0.5f, 1f);
        topBarRt.sizeDelta = new Vector2(0f, 0f);
        topGo.GetComponent<Image>().color = Color.black;

        // Letterbox Bawah
        var botGo = new GameObject("LetterboxBottom", typeof(RectTransform), typeof(Image));
        botGo.transform.SetParent(uiCanvasGo.transform, false);
        botBarRt = botGo.GetComponent<RectTransform>();
        botBarRt.anchorMin = new Vector2(0f, 0f); botBarRt.anchorMax = new Vector2(1f, 0f);
        botBarRt.pivot = new Vector2(0.5f, 0f);
        botBarRt.sizeDelta = new Vector2(0f, 0f);
        botGo.GetComponent<Image>().color = Color.black;

        var txtRoot = new GameObject("CutsceneTextGroup", typeof(RectTransform), typeof(CanvasGroup));
        txtRoot.transform.SetParent(uiCanvasGo.transform, false);
        textGroup = txtRoot.GetComponent<CanvasGroup>();
        var trt = txtRoot.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 0f); trt.anchorMax = new Vector2(1f, 0f);
        trt.pivot = new Vector2(0.5f, 0f);
        trt.anchoredPosition = new Vector2(0f, 10f);
        trt.sizeDelta = new Vector2(0f, 100f);

        titleText = MakeTmp(txtRoot.transform, "CutsceneTitle", 28f, FontStyles.Bold, new Vector2(0f, 0.48f), new Vector2(1f, 0.98f));
        subtitleText = MakeTmp(txtRoot.transform, "CutsceneSub", 18f, FontStyles.Normal, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.50f));
        subtitleText.color = new Color(0.92f, 0.94f, 0.98f);

        skipHintText = MakeTmp(txtRoot.transform, "SkipHint", 13f, FontStyles.Italic, new Vector2(0.75f, 0.04f), new Vector2(0.98f, 0.34f));
        skipHintText.text = "[Spasi] Lewati";
        skipHintText.alignment = TextAlignmentOptions.BottomRight;
        skipHintText.color = new Color(0.72f, 0.74f, 0.80f, 0.85f);

        uiCanvasGo.SetActive(false);
    }

    private static TextMeshProUGUI MakeTmp(Transform p, string n, float size, FontStyles st, Vector2 aMin, Vector2 aMax)
    {
        var g = new GameObject(n, typeof(RectTransform));
        g.transform.SetParent(p, false);
        var rt = g.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var tmp = g.AddComponent<TextMeshProUGUI>();
        tmp.fontSize = size; tmp.fontStyle = st;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void EnsureClips()
    {
        if (clipTempleFanfare != null) return;
        clipTempleFanfare     = BuildTempleFanfareClip();
        clipKrakenRiseBoom    = BuildKrakenRiseBoomClip();
        clipKrakenAngryScream = BuildKrakenAngryScreamClip();
    }

    /// <summary>Suara teriakan / raungan mengerikan khas Boss Kraken raksasa saat masuk Mode Angry.</summary>
    private static AudioClip BuildKrakenAngryScreamClip()
    {
        const int sr = 22050;
        const float dur = 2.6f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 61927u;
        float phaseLow = 0f, phaseMid = 0f, phaseScreech = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Clamp01(p * 9f) * (1f - Mathf.SmoothStep(0.62f, 1.0f, p));

            // Frekuensi naik tajam lalu meraung turun dalam dengan vibrato kasar
            float vibrato = Mathf.Sin(2f * Mathf.PI * 22f * t) * 18f;
            float fLow = Mathf.Lerp(145f, 52f, p) + vibrato * 0.35f;
            float fMid = (p < 0.25f ? Mathf.Lerp(260f, 520f, p / 0.25f) : Mathf.Lerp(520f, 165f, (p - 0.25f) / 0.75f)) + vibrato;
            float fScreech = (p < 0.30f ? Mathf.Lerp(620f, 1180f, p / 0.30f) : Mathf.Lerp(1180f, 420f, (p - 0.30f) / 0.70f)) + vibrato * 2.2f;

            phaseLow     += 2f * Mathf.PI * fLow / sr;
            phaseMid     += 2f * Mathf.PI * fMid / sr;
            phaseScreech += 2f * Mathf.PI * fScreech / sr;

            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;

            // Distorsi halus (tanh) agar terdengar garang seperti teriakan monster laut raksasa
            float raw = Mathf.Sin(phaseLow) * 0.55f
                      + Mathf.Sin(phaseMid) * 0.42f
                      + Mathf.Sin(phaseScreech) * 0.26f
                      + white * 0.28f;
            float distorted = (float)System.Math.Tanh(raw * 2.1f);
            data[i] = Mathf.Clamp(distorted * env * 0.94f, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("Cinematic_KrakenAngryScream", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>Fanfare orkestra emas megah saat 7 Relic bersatu memunculkan Relic Agung &amp; 5 Portal!</summary>
    private static AudioClip BuildTempleFanfareClip()
    {
        const int sr = 22050;
        const float dur = 6.2f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        // Akor C Mayor / G / Am / C Mayor megah
        float[] chord = { 261.63f, 329.63f, 392.00f, 523.25f, 659.25f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Clamp01(t * 2.2f) * Mathf.Exp(-Mathf.Max(0f, t - 2.6f) * 0.72f);
            float sum = 0f;
            for (int k = 0; k < chord.Length; k++)
            {
                float delay = k * 0.22f;
                if (t < delay) continue;
                float lt = t - delay;
                float f = chord[k];
                sum += (Mathf.Sin(2f * Mathf.PI * f * lt) * 0.65f + Mathf.Sin(4f * Mathf.PI * f * lt) * 0.25f) * 0.22f;
            }
            // Sub-bass megah
            sum += Mathf.Sin(2f * Mathf.PI * 130.81f * t) * 0.26f;
            data[i] = Mathf.Clamp(sum * env, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("Cinematic_GrandTempleFanfare", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>Dentuman sinematik gelap + terompet abyssal saat Angry Kraken bangkit!</summary>
    private static AudioClip BuildKrakenRiseBoomClip()
    {
        const int sr = 22050;
        const float dur = 4.2f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 91823u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Clamp01(t * 5f) * Mathf.Exp(-t * 0.62f);
            float horn = Mathf.Sin(2f * Mathf.PI * 65.41f * t) * 0.45f
                       + Mathf.Sin(2f * Mathf.PI * 130.81f * t) * 0.25f
                       + Mathf.Sin(2f * Mathf.PI * 155.56f * t) * 0.18f; // C minor gelap
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 34f, Mathf.Clamp01(t * 1.4f)) * t) * Mathf.Exp(-t * 2.2f) * 0.55f;
            data[i] = Mathf.Clamp((horn + boom + white * 0.10f) * env, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("Cinematic_KrakenRiseBoom", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }
}

/// <summary>
/// Sistem Efek Suara (SFX) saat Karakter Pemain Terkena Damage + Detak Jantung saat HP Kritis (&lt;= 25%).
/// </summary>
public class EldaraPlayerDamageAudio : MonoBehaviour
{
    private static EldaraPlayerDamageAudio instance;
    private AudioSource sfxSrc;
    private static AudioClip clipPlayerHurt;
    private static AudioClip clipHeartbeat;
    private float lastHurtTime = -1f;
    private float nextHeartbeatTime;
    private Health playerHealth;

    public static void PlayDamageSfx(float healthRatio01)
    {
        if (!Application.isPlaying) return;
        EnsureCreated();
        if (instance == null || instance.sfxSrc == null || clipPlayerHurt == null) return;
        if (Time.time - instance.lastHurtTime < 0.14f) return;

        instance.lastHurtTime = Time.time;
        instance.sfxSrc.pitch = Random.Range(0.90f, 1.12f);
        instance.sfxSrc.PlayOneShot(clipPlayerHurt, healthRatio01 <= 0.30f ? 0.90f : 0.74f);
    }

    private static void EnsureCreated()
    {
        if (instance != null) return;
        var go = new GameObject("EldaraPlayerDamageAudio");
        instance = go.AddComponent<EldaraPlayerDamageAudio>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        EnsureClips();
        sfxSrc = gameObject.AddComponent<AudioSource>();
        sfxSrc.spatialBlend = 0f;
        sfxSrc.playOnAwake = false;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (!Application.isPlaying || EldaraWorldStore.IsCreativeMode) return;
        if (playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerHealth = pc.GetComponent<Health>() ?? pc.GetComponentInChildren<Health>();
        }
        if (playerHealth == null || playerHealth.IsDead) return;

        float ratio = playerHealth.Current / Mathf.Max(1f, playerHealth.max);
        if (ratio <= 0.25f && Time.time >= nextHeartbeatTime)
        {
            nextHeartbeatTime = Time.time + 0.92f;
            if (sfxSrc != null && clipHeartbeat != null)
            {
                sfxSrc.pitch = 1.0f;
                sfxSrc.PlayOneShot(clipHeartbeat, 0.55f);
            }
        }
    }

    private static void EnsureClips()
    {
        if (clipPlayerHurt != null) return;
        clipPlayerHurt = BuildPlayerHurtClip();
        clipHeartbeat  = BuildHeartbeatClip();
    }

    /// <summary>Suara hantaman / kesakitan karakter saat terkena damage (thud + crunch tajam).</summary>
    private static AudioClip BuildPlayerHurtClip()
    {
        const int sr = 22050;
        const float dur = 0.22f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 23197u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Exp(-p * 6.5f);
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 62f, p) * t) * 0.72f;
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            float crunch = white * Mathf.Exp(-p * 14f) * 0.45f;
            data[i] = Mathf.Clamp((thud + crunch) * env * 0.95f, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("PlayerSFX_Hurt", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>Suara detak jantung rendah "lub-dub" saat HP pemain kritis (&lt;= 25%).</summary>
    private static AudioClip BuildHeartbeatClip()
    {
        const int sr = 22050;
        const float dur = 0.42f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float lub = Mathf.Exp(-Mathf.Pow((t - 0.06f) / 0.032f, 2f)) * Mathf.Sin(2f * Mathf.PI * 56f * t);
            float dub = Mathf.Exp(-Mathf.Pow((t - 0.22f) / 0.028f, 2f)) * Mathf.Sin(2f * Mathf.PI * 68f * t) * 0.75f;
            data[i] = Mathf.Clamp((lub + dub) * 0.85f, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("PlayerSFX_Heartbeat", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }
}
