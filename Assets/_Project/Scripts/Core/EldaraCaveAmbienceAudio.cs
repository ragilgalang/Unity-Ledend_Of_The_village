using UnityEngine;
using UnityEngine.SceneManagement;
using Eldara;

/// <summary>
/// Sistem Ambience Sound Goa Bawah Tanah Acak (ala Minecraft Cave Sounds):
/// - Aktif saat pemain berada di dalam Goa Pegunungan Bebatuan maupun gua bawah tanah lain (bukan di dalam air laut).
/// - Setiap 14–32 detik melakukan undian acak (~55% muncul suara, ~45% tetap hening) sehingga tidak selalu berbunyi.
/// - Memilih acak dari 5 klip suasana goa prosedural (tetesan air bergema, angin lorong batu, guguran kerikil jauh,
///   resonansi misterius eerie cave, &amp; gema dalam) dengan stereo pan kiri-kanan acak.
/// </summary>
public class EldaraCaveAmbienceAudio : MonoBehaviour
{
    private static EldaraCaveAmbienceAudio instance;

    private AudioSource sfxSrc;
    private Transform playerTr;
    private float nextRollTimer = 10f;

    private static AudioClip[] caveClips;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => EnsureCreated(SceneManager.GetActiveScene());

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureCreated(scene);

    private static void EnsureCreated(Scene scene)
    {
        if (!Application.isPlaying || !scene.IsValid() || scene.name == "MainMenu") return;
        if (instance != null) return;
        var go = new GameObject("EldaraCaveAmbienceAudio");
        instance = go.AddComponent<EldaraCaveAmbienceAudio>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        EnsureClips();
        sfxSrc = gameObject.AddComponent<AudioSource>();
        sfxSrc.spatialBlend = 0f;
        sfxSrc.loop = false;
        sfxSrc.playOnAwake = false;
        nextRollTimer = Random.Range(10f, 20f);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }
        if (playerTr == null) return;

        if (!IsPlayerInsideCave(playerTr.position))
        {
            // Saat di luar goa, jaga timer agar tidak langsung meledak begitu masuk
            if (nextRollTimer < 6f) nextRollTimer = Random.Range(8f, 16f);
            return;
        }

        nextRollTimer -= dt;
        if (nextRollTimer <= 0f)
        {
            // Jeda acak berikutnya: 14–32 detik
            nextRollTimer = Random.Range(14f, 32f);

            // Acak muncul atau tidak (~55% bunyi, ~45% tetap hening)
            if (Random.value <= 0.55f && sfxSrc != null && caveClips != null && caveClips.Length > 0)
            {
                AudioClip chosen = caveClips[Random.Range(0, caveClips.Length)];
                sfxSrc.panStereo = Random.Range(-0.65f, 0.65f);
                sfxSrc.pitch = Random.Range(0.88f, 1.12f);
                sfxSrc.PlayOneShot(chosen, Random.Range(0.42f, 0.68f));
            }
        }
    }

    private static bool IsPlayerInsideCave(Vector3 pos)
    {
        // 1. Di dalam Goa Bawah Tanah Pegunungan Bebatuan
        Vector2 pXZ = new Vector2(pos.x, pos.z);
        if ((pXZ - RockyMountainBiomeBuilder.MountainCenterXZ).sqrMagnitude <= (RockyMountainBiomeBuilder.CaveOuterRadius + 18f) * (RockyMountainBiomeBuilder.CaveOuterRadius + 18f)
            && pos.y < RockyMountainBiomeBuilder.CaveCeilingY + 2f)
            return true;

        // 2. Di dalam gua bawah tanah lain (Y < -6.5m dan tidak berada di dalam air Samudra)
        if (pos.y < -6.5f && !SmoothMinecraftWorldGenerator.IsInsideOceanWater(pos.x, pos.z, 6f))
            return true;

        return false;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  5 KLIP AMBIENCE GOA PROSEDURAL (ALA MINECRAFT CAVE SOUNDS)
    // ═══════════════════════════════════════════════════════════════════════
    private static void EnsureClips()
    {
        if (caveClips != null) return;
        caveClips = new[]
        {
            BuildWaterDripEchoClip(),
            BuildHollowCaveWindClip(),
            BuildDistantRockRumbleClip(),
            BuildEerieCaveResonanceClip(),
            BuildDeepCavernEchoClip()
        };
    }

    /// <summary>1. Tetesan air gua bergema di dalam ruang batu.</summary>
    private static AudioClip BuildWaterDripEchoClip()
    {
        const int sr = 22050;
        const float dur = 2.6f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        float[] dripTimes = { 0.12f, 0.78f, 1.45f };
        float[] dripVols  = { 0.85f, 0.48f, 0.25f };

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float s = 0f;
            for (int k = 0; k < dripTimes.Length; k++)
            {
                float lt = t - dripTimes[k];
                if (lt < 0f || lt > 0.24f) continue;
                float p = lt / 0.24f;
                float f = Mathf.Lerp(620f, 1480f, p * p);
                float env = Mathf.Sin(p * Mathf.PI) * Mathf.Exp(-p * 5.2f);
                s += Mathf.Sin(2f * Mathf.PI * f * lt) * env * dripVols[k];
            }
            data[i] = Mathf.Clamp(s * 0.85f, -0.9f, 0.9f);
        }
        var c = AudioClip.Create("CaveAmb_WaterDrip", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>2. Embusan angin lorong gua rendah yang melengking samar.</summary>
    private static AudioClip BuildHollowCaveWindClip()
    {
        const int sr = 22050;
        const float dur = 4.2f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 10947u;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Sin(p * Mathf.PI);
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            lp = Mathf.Lerp(lp, white, 0.045f);
            float whistle = Mathf.Sin(2f * Mathf.PI * (240f + Mathf.Sin(t * 1.6f) * 32f) * t) * 0.16f;
            data[i] = Mathf.Clamp((lp * 1.4f + whistle) * env * 0.72f, -0.9f, 0.9f);
        }
        var c = AudioClip.Create("CaveAmb_HollowWind", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>3. Gemuruh guguran batu/kerikil jauh di kedalaman gua.</summary>
    private static AudioClip BuildDistantRockRumbleClip()
    {
        const int sr = 22050;
        const float dur = 2.8f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        uint seed = 88213u;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Clamp01(p * 6f) * Mathf.Exp(-p * 2.6f);
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 9) / 8388608f) * 2f - 1f;
            lp = Mathf.Lerp(lp, white, 0.06f);
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(68f, 38f, p) * t) * 0.45f;
            data[i] = Mathf.Clamp((lp * 1.6f + sub) * env * 0.78f, -0.9f, 0.9f);
        }
        var c = AudioClip.Create("CaveAmb_RockRumble", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>4. Resonansi misterius minor gelap (khas Minecraft eerie cave sound).</summary>
    private static AudioClip BuildEerieCaveResonanceClip()
    {
        const int sr = 22050;
        const float dur = 4.6f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Sin(p * Mathf.PI) * Mathf.Exp(-p * 0.9f);
            // Interval tritone / minor misterius meluncur turun perlahan
            float f1 = Mathf.Lerp(185f, 164f, p);
            float f2 = Mathf.Lerp(261.6f, 233.1f, p);
            float f3 = Mathf.Lerp(370f, 311f, p);
            float tone = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.36f
                       + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.28f
                       + Mathf.Sin(2f * Mathf.PI * f3 * t) * 0.16f;
            data[i] = Mathf.Clamp(tone * env * 0.78f, -0.9f, 0.9f);
        }
        var c = AudioClip.Create("CaveAmb_EerieResonance", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>5. Gema ruang gua dalam samar dari kejauhan.</summary>
    private static AudioClip BuildDeepCavernEchoClip()
    {
        const int sr = 22050;
        const float dur = 3.2f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float p = t / dur;
            float env = Mathf.Clamp01(p * 5f) * Mathf.Exp(-p * 2.2f);
            float echo = Mathf.Sin(2f * Mathf.PI * (92f + Mathf.Sin(t * 2.5f) * 6f) * t) * 0.52f
                       + Mathf.Sin(2f * Mathf.PI * 138f * t) * 0.24f;
            data[i] = Mathf.Clamp(echo * env * 0.72f, -0.9f, 0.9f);
        }
        var c = AudioClip.Create("CaveAmb_DeepCavernEcho", n, 1, sr, false);
        c.SetData(data, 0);
        return c;
    }
}
