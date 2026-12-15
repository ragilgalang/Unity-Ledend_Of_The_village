using UnityEngine;

/// <summary>
/// Backsound Musik Boss &amp; Efek Suara (SFX) Prosedural Sinematik khusus Boss Kraken Samudra:
/// - Track 1 (Normal Lapis 1-5): Musik orkestra laut dalam gelap (bass drone abyssal, drum perang timpani, &amp; harmoni D-minor).
/// - Track 2 (Angry Kraken Mode): Crossfade otomatis ke versi cepat, berat, &amp; intens saat Kraken masuk Mode Angry (1000 HP)!
/// - SFX Dinamis: Raungan abyssal saat muncul ke permukaan, gemuruh charge 5 detik, &amp; ledakan pergantian lapis!
/// - Fade-in/fade-out halus berdasarkan jarak pemain ke Kraken dan otomatis berhenti saat Kraken mati.
/// </summary>
public class OceanKrakenBossAudio : MonoBehaviour
{
    public float maxAudibleRadius = 125f;
    public float musicMaxVolume = 0.56f;
    public float sfxVolume = 0.72f;

    private AudioSource normalBgmSrc;
    private AudioSource angryBgmSrc;
    private AudioSource sfxSrc;

    private static AudioClip clipNormalBossBgm;
    private static AudioClip clipAngryBossBgm;
    private static AudioClip clipKrakenRoar;
    private static AudioClip clipAngryCharge;
    private static AudioClip clipLayerBreak;
    private static AudioClip clipTentacleSlam;

    private float currentMasterFade;
    private float currentAngryBlend;

    private void Awake()
    {
        EnsureClipsBuilt();

        normalBgmSrc = gameObject.AddComponent<AudioSource>();
        normalBgmSrc.clip = clipNormalBossBgm;
        normalBgmSrc.loop = true;
        normalBgmSrc.spatialBlend = 0f; // 2D Boss BGM dengan volume berbasis jarak
        normalBgmSrc.volume = 0f;
        normalBgmSrc.playOnAwake = false;
        normalBgmSrc.Play();

        angryBgmSrc = gameObject.AddComponent<AudioSource>();
        angryBgmSrc.clip = clipAngryBossBgm;
        angryBgmSrc.loop = true;
        angryBgmSrc.spatialBlend = 0f;
        angryBgmSrc.volume = 0f;
        angryBgmSrc.playOnAwake = false;
        angryBgmSrc.Play();

        sfxSrc = gameObject.AddComponent<AudioSource>();
        sfxSrc.loop = false;
        sfxSrc.spatialBlend = 0f;
        sfxSrc.volume = sfxVolume;
        sfxSrc.playOnAwake = false;
    }

    public void UpdateBossAudio(float dt, float playerDist, bool isDead, bool isAngryOrCharging)
    {
        bool paused = PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused;
        float distNorm = (!isDead && !paused && playerDist <= maxAudibleRadius)
            ? Mathf.Clamp01(1f - Mathf.Max(0f, playerDist - 35f) / Mathf.Max(1f, maxAudibleRadius - 35f))
            : 0f;

        currentMasterFade = Mathf.MoveTowards(currentMasterFade, distNorm, dt * (distNorm > currentMasterFade ? 0.9f : 1.4f));
        currentAngryBlend = Mathf.MoveTowards(currentAngryBlend, isAngryOrCharging ? 1f : 0f, dt * 1.2f);

        if (normalBgmSrc != null)
            normalBgmSrc.volume = currentMasterFade * (1f - currentAngryBlend) * musicMaxVolume;

        if (angryBgmSrc != null)
            angryBgmSrc.volume = currentMasterFade * currentAngryBlend * (musicMaxVolume * 1.12f);
    }

    public void PlayRoar(float playerDist)
    {
        if (sfxSrc == null || clipKrakenRoar == null || playerDist > maxAudibleRadius) return;
        float atten = Mathf.Clamp01(1f - playerDist / maxAudibleRadius);
        sfxSrc.PlayOneShot(clipKrakenRoar, sfxVolume * (0.45f + 0.55f * atten));
    }

    public void PlayAngryCharge(float playerDist)
    {
        if (sfxSrc == null || clipAngryCharge == null || playerDist > maxAudibleRadius) return;
        sfxSrc.PlayOneShot(clipAngryCharge, sfxVolume);
    }

    public void PlayLayerBreak(float playerDist)
    {
        if (sfxSrc == null || clipLayerBreak == null || playerDist > maxAudibleRadius) return;
        sfxSrc.PlayOneShot(clipLayerBreak, sfxVolume * 0.9f);
    }

    public void PlayTentacleSlam(float playerDist)
    {
        if (sfxSrc == null || clipTentacleSlam == null || playerDist > 75f) return;
        float atten = Mathf.Clamp01(1f - playerDist / 75f);
        sfxSrc.PlayOneShot(clipTentacleSlam, sfxVolume * 0.75f * atten);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  SINTESIS PROSEDURAL MUSIK BOSS & SFX KRAKEN (44.1 kHz / 22.05 kHz)
    // ═══════════════════════════════════════════════════════════════════════
    private static void EnsureClipsBuilt()
    {
        if (clipNormalBossBgm != null) return;
        clipNormalBossBgm = BuildBossMusicLoop(isAngry: false);
        clipAngryBossBgm  = BuildBossMusicLoop(isAngry: true);
        clipKrakenRoar    = BuildKrakenRoarClip();
        clipAngryCharge   = BuildAngryChargeClip();
        clipLayerBreak    = BuildLayerBreakClip();
        clipTentacleSlam  = BuildTentacleSlamClip();
    }

    /// <summary>
    /// Musik boss orkestra laut dalam (loop 16 detik mulus, tangga nada D minor epik):
    /// - Bass drone abyssal + sub-bass berdenyut
    /// - Drum perang timpani/taiko (lebih cepat &amp; ganda pada Mode Angry)
    /// - Melodi brass/string gelap yang tegang
    /// </summary>
    private static AudioClip BuildBossMusicLoop(bool isAngry)
    {
        const int sr = 22050;
        const float duration = 16.0f;
        int totalSamples = Mathf.RoundToInt(sr * duration);
        var data = new float[totalSamples];

        // Progresi akor D minor epik (4 bar x 4 detik = 16 detik): Dm -> Bb -> Gm -> A7
        float[] rootFreqs  = { 73.42f, 58.27f, 98.00f, 55.00f };   // D2, Bb1, G2, A1
        float[] thirdFreqs = { 174.61f, 146.83f, 233.08f, 138.59f }; // F3, D3, Bb3, C#3
        float[] fifthFreqs = { 220.00f, 174.61f, 293.66f, 164.81f }; // A3, F3, D4, E3

        // Motif melodi boss (16 langkah, 1 detik per langkah untuk normal; 0.5 detik variasi di Angry)
        float[] melodyNotes =
        {
            293.66f, 349.23f, 329.63f, 293.66f, // D4 F4 E4 D4
            233.08f, 293.66f, 261.63f, 233.08f, // Bb3 D4 C4 Bb3
            196.00f, 233.08f, 293.66f, 261.63f, // G3 Bb3 D4 C4
            220.00f, 277.18f, 329.63f, 293.66f  // A3 C#4 E4 D4
        };

        float beatPeriod = isAngry ? 0.50f : 1.00f; // Angry 120 BPM, Normal 60 BPM
        uint noiseSeed = isAngry ? 99213u : 41237u;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)sr;
            int bar = Mathf.Clamp((int)(t / 4.0f), 0, 3);
            int step = Mathf.Clamp((int)(t / 1.0f), 0, 15);
            float stepFrac = t - step;

            // 1. Sub-bass & Abyssal Drone (menggelegar pelan)
            float fRoot = rootFreqs[bar];
            float drone = Mathf.Sin(2f * Mathf.PI * fRoot * t) * 0.28f
                        + Mathf.Sin(2f * Mathf.PI * (fRoot * 0.5f) * t) * 0.22f;
            float lfo = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * (isAngry ? 2.0f : 0.5f) * t);
            drone *= lfo;

            // 2. Pad String / Brass Gelap Minor (harmoni penuh)
            float f3 = thirdFreqs[bar];
            float f5 = fifthFreqs[bar];
            float pad = (Mathf.Sin(2f * Mathf.PI * f3 * t) + 0.45f * Mathf.Sin(4f * Mathf.PI * f3 * t)) * 0.11f
                      + (Mathf.Sin(2f * Mathf.PI * f5 * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * f5 * t)) * 0.09f;

            // 3. Melodi Brass Epik (dengan attack & decay lembut per ketukan)
            float fMel = melodyNotes[step] * (isAngry ? 1.0f : 0.5f);
            float melEnv = Mathf.Clamp01(stepFrac * 8f) * Mathf.Exp(-stepFrac * (isAngry ? 1.6f : 1.1f));
            float saw = Mathf.Sin(2f * Mathf.PI * fMel * t) * 0.65f
                      + Mathf.Sin(4f * Mathf.PI * fMel * t) * 0.25f
                      + Mathf.Sin(6f * Mathf.PI * fMel * t) * 0.10f;
            float melody = saw * melEnv * (isAngry ? 0.18f : 0.13f);

            // 4. Drum Perang Taiko / Timpani
            float beatLocal = t % beatPeriod;
            float drumEnv = Mathf.Exp(-beatLocal * (isAngry ? 14f : 9f));
            float drumPitch = Mathf.Lerp(isAngry ? 115f : 92f, 38f, Mathf.Clamp01(beatLocal * 12f));
            float drum = Mathf.Sin(2f * Mathf.PI * drumPitch * beatLocal) * drumEnv * (isAngry ? 0.42f : 0.32f);

            // Tambahan ketukan snare/impact halus di Mode Angry
            noiseSeed = noiseSeed * 1664525u + 1013904223u;
            float white = ((noiseSeed >> 9) / 8388608f) * 2f - 1f;
            float percNoise = isAngry
                ? white * Mathf.Exp(-((t + 0.25f) % 0.50f) * 26f) * 0.10f
                : white * Mathf.Exp(-(beatLocal) * 18f) * 0.04f;

            // Loop crossfade lembut di 0.05 detik awal & akhir agar nol klik saat loop
            float edgeFade = 1f;
            if (t < 0.05f) edgeFade = t / 0.05f;
            else if (t > duration - 0.05f) edgeFade = (duration - t) / 0.05f;

            float mix = (drone + pad + melody + drum + percNoise) * edgeFade;
            data[i] = Mathf.Clamp(mix, -0.95f, 0.95f);
        }

        var clip = AudioClip.Create(isAngry ? "KrakenBGM_Angry" : "KrakenBGM_Normal", totalSamples, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildKrakenRoarClip()
    {
        const int sr = 22050;
        const float dur = 2.4f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 55123u;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Clamp01(t * 4.5f) * Mathf.Exp(-t * 1.15f);
            float f = Mathf.Lerp(110f, 44f, t / dur) + Mathf.Sin(t * 28f) * 8f;
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;

            float growl = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * (f * 1.52f) * t) * 0.25f
                        + white * 0.22f;
            data[i] = Mathf.Clamp(growl * env * 0.85f, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("KrakenSFX_Roar", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    private static AudioClip BuildAngryChargeClip()
    {
        const int sr = 22050;
        const float dur = 4.6f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 77812u;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Clamp01(p * 3f) * (1f - Mathf.SmoothStep(0.90f, 1.0f, p));
            float freq = Mathf.Lerp(52f, 240f, p * p);
            float pulse = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(4f, 18f, p) * t);
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;

            float s = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.50f
                     + Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * t) * 0.35f
                     + white * 0.18f * p) * pulse * env;
            data[i] = Mathf.Clamp(s * 0.85f, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("KrakenSFX_AngryCharge", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    private static AudioClip BuildLayerBreakClip()
    {
        const int sr = 22050;
        const float dur = 1.1f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 31907u;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 3.8f);
            float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 38f, Mathf.Clamp01(t * 2.5f)) * t) * 0.65f;
            float chime = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 6.5f) * 0.30f;
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            data[i] = Mathf.Clamp((boom + chime + white * 0.25f) * env, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("KrakenSFX_LayerBreak", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    private static AudioClip BuildTentacleSlamClip()
    {
        const int sr = 22050;
        const float dur = 0.65f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 18841u;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 6.5f);
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 34f, Mathf.Clamp01(t * 4f)) * t) * 0.72f;
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            data[i] = Mathf.Clamp((thud + white * 0.35f) * env, -0.95f, 0.95f);
        }
        var c = AudioClip.Create("KrakenSFX_TentacleSlam", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }
}
