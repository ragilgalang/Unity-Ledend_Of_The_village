using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem Audio Ambience Alam Hutan (Random di Semua Bioma) &amp; Backsound Berenang / Bawah Air:
/// - 100% prosedural (synthesized AudioClips) sehingga langsung berbunyi tanpa perlu aset eksternal.
/// - Backsound Berenang: suara riak &amp; kayuhan air saat berenang, cipratan saat masuk/keluar air,
///   serta suara redam bawah laut + gelembung lembut saat kamera menyelam di bawah air.
/// - Backsound Random Ala Hutan di Semua Bioma:
///   * Desir angin &amp; dedaunan lembut terus-menerus sesuai bioma
///   * Panggilan alam acak setiap 3.5–8.5 detik (kicau burung hutan, burung tropis rimba,
///     jangkrik &amp; burung hantu malam, deburan ombak &amp; camar pantai, angin gurun, kodok rawa, &amp; desir mistis).
/// </summary>
public class EldaraBiomeAmbienceAudio : MonoBehaviour
{
    public static EldaraBiomeAmbienceAudio Instance { get; private set; }

    private AudioSource bedForestSrc;
    private AudioSource bedOceanWaveSrc;
    private AudioSource bedUnderwaterSrc;
    private AudioSource oneShotSrc;

    private AudioClip clipForestBreeze;
    private AudioClip clipOceanWaves;
    private AudioClip clipUnderwaterLoop;
    private AudioClip clipSwimStroke;
    private AudioClip clipWaterSplash;
    private AudioClip[] clipBirdChirps;
    private AudioClip clipTropicalBird;
    private AudioClip clipNightCrickets;
    private AudioClip clipOwlHoot;
    private AudioClip clipSwampFrog;
    private AudioClip clipSwampBubbles;
    private AudioClip clipGoblinDrum;
    private AudioClip clipSeagull;
    private AudioClip clipWindGust;
    private AudioClip clipBubbles;

    private PlayerController player;
    private Vector3 lastPlayerPos;
    private bool wasSwimming;
    private bool wasUnderwater;
    private float nextSwimStrokeTime;
    private float nextBubbleTime;
    private float nextNatureCallTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => EnsureInstance();

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && scene.name != "MainMenu")
            EnsureInstance();
    }

    private static void EnsureInstance()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        if (Instance != null) return;
        var go = new GameObject("[EldaraBiomeAmbienceAudio]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraBiomeAmbienceAudio>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildClips();
        BuildAudioSources();
        nextNatureCallTime = Time.time + 2.5f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void BuildAudioSources()
    {
        bedForestSrc     = CreateLoopSource("ForestBreezeBed", clipForestBreeze);
        bedOceanWaveSrc  = CreateLoopSource("OceanWaveBed",    clipOceanWaves);
        bedUnderwaterSrc = CreateLoopSource("UnderwaterBed",   clipUnderwaterLoop);

        var osGo = new GameObject("NatureOneShot");
        osGo.transform.SetParent(transform, false);
        oneShotSrc = osGo.AddComponent<AudioSource>();
        oneShotSrc.playOnAwake = false;
        oneShotSrc.loop = false;
        oneShotSrc.spatialBlend = 0f;
    }

    private AudioSource CreateLoopSource(string name, AudioClip clip)
    {
        var g = new GameObject(name);
        g.transform.SetParent(transform, false);
        var src = g.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0f;
        src.Play();
        return src;
    }

    private void Update()
    {
        string scene = SceneManager.GetActiveScene().name;
        bool muted = scene == "MainMenu" || (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused);
        float dt = Time.unscaledDeltaTime;

        if (muted)
        {
            Fade(bedForestSrc, 0f, dt * 4f);
            Fade(bedOceanWaveSrc, 0f, dt * 4f);
            Fade(bedUnderwaterSrc, 0f, dt * 4f);
            return;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player != null) lastPlayerPos = player.transform.position;
        }
        if (player == null) return;

        Vector3 p = player.transform.position;
        float horizSpeed = new Vector2(p.x - lastPlayerPos.x, p.z - lastPlayerPos.z).magnitude / Mathf.Max(0.001f, Time.deltaTime);
        lastPlayerPos = p;

        bool isSwimming = player.isSwimming;
        bool camUnderwater = IsCameraUnderwater();

        // 1. Suara cipratan saat baru masuk atau keluar air
        if (isSwimming != wasSwimming)
        {
            wasSwimming = isSwimming;
            PlayOneShot(clipWaterSplash, 0.34f, Random.Range(0.92f, 1.12f), Random.Range(-0.15f, 0.15f));
        }

        // 2. Suara kayuhan renang berirama saat pemain berenang & bergerak
        if (isSwimming && horizSpeed > 0.65f && Time.time >= nextSwimStrokeTime)
        {
            nextSwimStrokeTime = Time.time + Random.Range(0.52f, 0.72f);
            PlayOneShot(clipSwimStroke, camUnderwater ? 0.24f : 0.32f, Random.Range(0.88f, 1.15f), Random.Range(-0.22f, 0.22f));
        }

        // 3. Suara gelembung lembut sesekali saat menyelam di bawah air
        if (camUnderwater && Time.time >= nextBubbleTime)
        {
            nextBubbleTime = Time.time + Random.Range(1.8f, 3.8f);
            PlayOneShot(clipBubbles, 0.28f, Random.Range(0.85f, 1.25f), Random.Range(-0.35f, 0.35f));
        }
        wasUnderwater = camUnderwater;

        // 4. Tentukan bioma aktif & siang/malam
        bool isSwampScene = scene.ToLowerInvariant().Contains("swamp");
        var biome = isSwampScene
            ? Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome
            : Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z);
        bool isOcean = !isSwampScene && biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean;
        bool isNight = DayNightCycle.Instance != null && (DayNightCycle.Instance.Hour >= 18.2f || DayNightCycle.Instance.Hour < 5.6f);

        // Crossfade 3 lapisan backsound (Angin Hutan / Ombak Laut / Bawah Air)
        float targetUnder  = camUnderwater ? 0.42f : (isSwimming ? 0.14f : 0f);
        float targetOcean  = (!camUnderwater && isOcean) ? 0.26f : 0f;
        float targetForest = camUnderwater ? 0.02f : (isOcean ? 0.08f : 0.19f);

        Fade(bedUnderwaterSrc, targetUnder,  dt * 3.5f);
        Fade(bedOceanWaveSrc,  targetOcean,  dt * 2.0f);
        Fade(bedForestSrc,     targetForest, dt * 2.0f);

        // 5. Backsound random ala hutan / alam di semua bioma (hanya saat tidak di bawah air)
        if (!camUnderwater && Time.time >= nextNatureCallTime)
        {
            nextNatureCallTime = Time.time + Random.Range(3.6f, 8.8f);
            PlayRandomBiomeNatureCall(biome, isSwampScene, isNight);
        }
    }

    private void PlayRandomBiomeNatureCall(Eldara.SmoothMinecraftWorldGenerator.BiomeKind biome, bool isSwamp, bool isNight)
    {
        float pan = Random.Range(-0.65f, 0.65f);

        if (isSwamp)
        {
            float r = Random.value;
            if (r < 0.42f)
                PlayOneShot(clipSwampFrog, 0.28f, Random.Range(0.84f, 1.18f), pan);
            else if (r < 0.72f)
                PlayOneShot(clipSwampBubbles, 0.26f, Random.Range(0.82f, 1.15f), pan);
            else
                PlayOneShot(clipOwlHoot, 0.24f, Random.Range(0.78f, 1.02f), pan);
            return;
        }

        if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
        {
            if (!isNight && Random.value < 0.65f)
                PlayOneShot(clipSeagull, 0.22f, Random.Range(0.90f, 1.16f), pan);
            else
                PlayOneShot(clipWindGust, 0.20f, Random.Range(0.85f, 1.10f), pan);
            return;
        }

        if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert)
        {
            PlayOneShot(clipWindGust, 0.24f, Random.Range(0.78f, 1.08f), pan);
            return;
        }

        if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome)
        {
            float r = Random.value;
            if (r < 0.40f)
                PlayOneShot(clipGoblinDrum, 0.24f, Random.Range(0.85f, 1.12f), pan);
            else if (r < 0.72f)
                PlayOneShot(clipOwlHoot, 0.24f, Random.Range(0.76f, 0.98f), pan);
            else
                PlayOneShot(clipWindGust, 0.24f, Random.Range(0.74f, 0.96f), pan);
            return;
        }

        if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden)
        {
            if (Random.value < 0.50f)
                PlayOneShot(clipOwlHoot, 0.24f, Random.Range(0.78f, 1.02f), pan);
            else
                PlayOneShot(clipWindGust, 0.22f, Random.Range(0.75f, 0.98f), pan);
            return;
        }

        if (isNight)
        {
            if (Random.value < 0.68f)
                PlayOneShot(clipNightCrickets, 0.20f, Random.Range(0.94f, 1.08f), pan);
            else
                PlayOneShot(clipOwlHoot, 0.22f, Random.Range(0.88f, 1.12f), pan);
            return;
        }

        // Siang hari di Plains, Cherry Grove, & Jungle -> Kicau burung hutan & tropis acak!
        if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle && Random.value < 0.55f)
        {
            PlayOneShot(clipTropicalBird, 0.25f, Random.Range(0.88f, 1.22f), pan);
        }
        else if (clipBirdChirps != null && clipBirdChirps.Length > 0)
        {
            var clip = clipBirdChirps[Random.Range(0, clipBirdChirps.Length)];
            PlayOneShot(clip, 0.22f, Random.Range(0.88f, 1.20f), pan);
        }
    }

    private void PlayOneShot(AudioClip clip, float vol, float pitch, float pan)
    {
        if (clip == null || oneShotSrc == null) return;
        oneShotSrc.pitch = pitch;
        oneShotSrc.panStereo = pan;
        oneShotSrc.PlayOneShot(clip, vol);
    }

    private static void Fade(AudioSource src, float target, float maxDelta)
    {
        if (src != null) src.volume = Mathf.MoveTowards(src.volume, target, maxDelta);
    }

    private static bool IsCameraUnderwater()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 cp = cam.transform.position;
        if (SceneManager.GetActiveScene().name.ToLowerInvariant().Contains("swamp"))
            return cp.y < 0.02f;
        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(cp.x, cp.z, 2f) &&
            cp.y < Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel - 0.08f)
            return true;
        if (Eldara.SmoothMinecraftWorldGenerator.SampleVillageLakeNormDist(cp.x, cp.z) <= 1.03f && cp.y < -0.04f)
            return true;
        var lakes = Eldara.SmoothMinecraftWorldGenerator.NaturalLakes;
        Vector2 p2 = new Vector2(cp.x, cp.z);
        for (int i = 0; i < lakes.Length; i++)
        {
            if (Vector2.Distance(p2, lakes[i].centerXZ) <= lakes[i].radius + 1.5f && cp.y < lakes[i].waterY - 0.06f)
                return true;
        }
        return false;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  SINTESIS AUDIO PROSEDURAL (TANPA FILE EKSTERNAL)
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildClips()
    {
        const int sr = 22050;
        clipForestBreeze   = MakeFilteredNoiseLoop("ForestBreeze",   sr, 4.0f, 0.08f, 0.35f, 1.2f);
        clipOceanWaves     = MakeFilteredNoiseLoop("OceanWaves",     sr, 6.0f, 0.05f, 0.65f, 0.32f);
        clipUnderwaterLoop = MakeFilteredNoiseLoop("UnderwaterLoop", sr, 4.0f, 0.018f, 0.55f, 0.55f);
        clipSwimStroke     = MakeWaterBurst("SwimStroke",  sr, 0.42f, 0.14f);
        clipWaterSplash    = MakeWaterBurst("WaterSplash", sr, 0.55f, 0.28f);
        clipBubbles        = MakeBubblesClip("Bubbles",    sr, 0.65f);
        clipBirdChirps     = new[]
        {
            MakeBirdChirp("BirdChirpA", sr, 2400f, 3400f, 2),
            MakeBirdChirp("BirdChirpB", sr, 1950f, 2950f, 3),
            MakeBirdChirp("BirdChirpC", sr, 2750f, 3850f, 2)
        };
        clipTropicalBird  = MakeBirdChirp("TropicalBird", sr, 1450f, 2600f, 4);
        clipNightCrickets = MakeCricketsClip("Crickets",  sr, 1.35f);
        clipOwlHoot       = MakeOwlClip("OwlHoot",        sr, 1.25f);
        clipSwampFrog     = MakeFrogClip("SwampFrog",     sr, 0.55f);
        clipSwampBubbles  = MakeBubblesClip("SwampBogBubbles", sr, 0.85f);
        clipGoblinDrum    = MakeDistantGoblinDrum("GoblinDrum", sr, 1.40f);
        clipSeagull       = MakeSeagullClip("Seagull",    sr, 0.90f);
        clipWindGust      = MakeWindGustClip("WindGust",  sr, 2.20f);
    }

    private static AudioClip MakeFilteredNoiseLoop(string name, int sr, float dur, float cutoff, float swellDepth, float swellHz)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        var rng = new System.Random(name.GetHashCode());
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += cutoff * (white - lp1);
            lp2 += cutoff * (lp1 - lp2);
            float t = i / (float)sr;
            float swell = 1f - swellDepth * 0.5f + swellDepth * 0.5f * Mathf.Sin(t * Mathf.PI * 2f * swellHz);
            data[i] = Mathf.Clamp(lp2 * 2.4f * swell, -0.95f, 0.95f);
        }
        // Crossfade ujung loop agar mulus tanpa klik
        int fade = Mathf.Min(n / 8, sr / 2);
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            data[i] = Mathf.Lerp(data[n - fade + i], data[i], w);
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeWaterBurst(string name, int sr, float dur, float cutoff)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        var rng = new System.Random(name.GetHashCode());
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float env = Mathf.Sin(Mathf.Pow(t, 0.55f) * Mathf.PI);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += cutoff * (white - lp);
            float bubble = Mathf.Sin(i / (float)sr * Mathf.PI * 2f * Mathf.Lerp(280f, 540f, t)) * 0.16f;
            data[i] = Mathf.Clamp((lp * 2.1f + bubble) * env, -0.95f, 0.95f);
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeBubblesClip(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        float[] starts = { 0.04f, 0.22f, 0.42f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float v = 0f;
            for (int b = 0; b < starts.Length; b++)
            {
                float lt = t - starts[b];
                if (lt >= 0f && lt < 0.14f)
                {
                    float u = lt / 0.14f;
                    float f = Mathf.Lerp(260f + b * 90f, 780f + b * 140f, u * u);
                    v += Mathf.Sin(lt * Mathf.PI * 2f * f) * Mathf.Sin(u * Mathf.PI) * 0.42f;
                }
            }
            data[i] = Mathf.Clamp(v, -0.95f, 0.95f);
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeBirdChirp(string name, int sr, float fLow, float fHigh, int notes)
    {
        float dur = notes * 0.16f + 0.12f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            int idx = Mathf.FloorToInt(t / 0.16f);
            float lt = t - idx * 0.16f;
            if (idx < notes && lt < 0.11f)
            {
                float u = lt / 0.11f;
                float freq = Mathf.Lerp(fLow, fHigh, Mathf.Sin(u * Mathf.PI)) + Mathf.Sin(u * 26f) * 140f;
                phase += (freq / sr) * Mathf.PI * 2f;
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * 0.42f;
            }
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeCricketsClip(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float pulse = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 26f));
            float burst = Mathf.Sin(t / dur * Mathf.PI);
            data[i] = Mathf.Sin(t * Mathf.PI * 2f * 4250f) * pulse * burst * 0.24f;
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeOwlClip(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float v = 0f;
            if (t >= 0.05f && t < 0.40f)
            {
                float u = (t - 0.05f) / 0.35f;
                v = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(430f, 380f, u)) * Mathf.Sin(u * Mathf.PI) * 0.45f;
            }
            else if (t >= 0.55f && t < 1.15f)
            {
                float u = (t - 0.55f) / 0.60f;
                v = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(410f, 330f, u)) * Mathf.Sin(u * Mathf.PI) * 0.52f;
            }
            data[i] = v;
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeFrogClip(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float env = Mathf.Sin(u * Mathf.PI);
            float rib = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(155f, 230f, u)) * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2f * 32f));
            data[i] = rib * env * 0.46f;
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeSeagullClip(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float freq = Mathf.Lerp(1650f, 920f, Mathf.Pow(u, 0.7f));
            phase += (freq / sr) * Mathf.PI * 2f;
            float env = Mathf.Sin(u * Mathf.PI);
            data[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.25f) * env * 0.32f;
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeWindGustClip(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        var rng = new System.Random(7731);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float env = Mathf.Sin(u * Mathf.PI);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += Mathf.Lerp(0.03f, 0.11f, env) * (white - lp);
            data[i] = Mathf.Clamp(lp * 2.8f * env, -0.95f, 0.95f);
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip MakeDistantGoblinDrum(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        float[] data = new float[n];
        float[] hits = { 0.05f, 0.42f, 0.64f, 1.02f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float v = 0f;
            for (int h = 0; h < hits.Length; h++)
            {
                float lt = t - hits[h];
                if (lt >= 0f && lt < 0.30f)
                {
                    float u = lt / 0.30f;
                    float freq = Mathf.Lerp(108f, 52f, Mathf.Pow(u, 0.5f));
                    v += Mathf.Sin(lt * Mathf.PI * 2f * freq) * Mathf.Exp(-u * 5.2f) * 0.55f;
                }
            }
            data[i] = Mathf.Clamp(v, -0.95f, 0.95f);
        }
        return CreateClip(name, data, sr);
    }

    private static AudioClip CreateClip(string name, float[] samples, int sr)
    {
        var c = AudioClip.Create(name, samples.Length, 1, sr, false);
        c.SetData(samples, 0);
        return c;
    }
}
