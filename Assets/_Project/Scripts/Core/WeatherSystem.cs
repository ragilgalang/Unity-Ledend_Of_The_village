using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem cuaca dinamis Desa Eldara.
/// Mendukung: Cerah, Mendung, Hujan Biasa (Rain), Hujan Petir (Storm), Kabut Tebal, & Salju.
/// Dilengkapi partikel hujan/percikan tanah prosedural, kilat petir 3D bercabang, kilatan langit,
/// serta audio hujan & guntur prosedural.
/// </summary>
[DefaultExecutionOrder(50)]
public class WeatherSystem : MonoBehaviour
{
    public static WeatherSystem Instance { get; private set; }

    public enum WeatherType { Clear, Cloudy, Rain, Storm, HeavyFog, Snow }

    [Header("Cuaca Saat Ini")]
    [SerializeField] WeatherType currentWeather = WeatherType.Clear;
    [SerializeField, Range(0f, 1f)] float intensity = 0f;

    [Header("Durasi Cuaca (detik)")]
    [SerializeField] float minWeatherDuration = 60f;
    [SerializeField] float maxWeatherDuration = 125f;

    [Header("Referensi")]
    [SerializeField] Light sun;
    [SerializeField] ParticleSystem rainParticles;
    [SerializeField] ParticleSystem snowParticles;

    [Header("Override Kabut")]
    [SerializeField] bool overrideFog = true;
    [SerializeField] float clearFogDensity  = 0.004f;
    [SerializeField] float rainFogDensity   = 0.014f;
    [SerializeField] float stormFogDensity  = 0.026f;
    [SerializeField] float fogFogDensity    = 0.048f;

    private ParticleSystem splashParticles;
    private Transform weatherRigRoot;
    private Transform playerFollowTr;

    // State internal
    private float weatherTimer;
    private float nextChangeDuration;
    private int dryCycles;
    private float baseSunIntensity = 1.25f;
    private float baseAmbientIntensity = 1.0f;
    private bool baseLightingCaptured;
    private Coroutine transitionRoutine;

    // Petir & Kilat (khusus WeatherType.Storm)
    private float nextLightningTimer;
    private float lightningFlashAlpha;
    private float indoorCheckTimer;
    private bool isPlayerIndoors;
    private bool isPlayerInDesert;
    private bool allowRareDesertRain;

    // Audio hujan & petir prosedural
    private AudioSource rainAudioSource;
    private AudioSource thunderAudioSource;
    private AudioClip rainLoopClip;
    private AudioClip[] thunderClips;
    private readonly List<PendingThunder> pendingThunders = new List<PendingThunder>(4);

    private struct PendingThunder
    {
        public float triggerTime;
        public float volume;
    }

    public WeatherType Current => currentWeather;
    public float Intensity => intensity;

    public event System.Action<WeatherType> OnWeatherChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureWeatherSystemInScene()
    {
        SceneManager.sceneLoaded -= OnSceneLoadedEnsureWeather;
        SceneManager.sceneLoaded += OnSceneLoadedEnsureWeather;
        SpawnIfMissing();
    }

    private static void OnSceneLoadedEnsureWeather(Scene scene, LoadSceneMode mode)
    {
        SpawnIfMissing();
    }

    private static void SpawnIfMissing()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name == "MainMenu") return;
        if (Instance != null || FindFirstObjectByType<WeatherSystem>() != null) return;
        var go = new GameObject("WeatherSystem_Auto");
        go.AddComponent<WeatherSystem>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        baseAmbientIntensity = RenderSettings.ambientIntensity;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            RenderSettings.ambientIntensity = baseAmbientIntensity;
            Instance = null;
        }
    }

    private void Start()
    {
        EnsureSceneReferences();
        EnsureWeatherParticles();
        EnsureAudioSources();

        nextChangeDuration = currentWeather == WeatherType.Clear
            ? Random.Range(40f, 75f)
            : GetDurationForWeather(currentWeather);
        weatherTimer = 0f;
        dryCycles = 0;
        nextLightningTimer = 1.2f;
        ApplyWeather(currentWeather, GetTargetIntensity(currentWeather));
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (!EldaraWorldStore.WeatherCyclePaused)
        {
            weatherTimer += dt;
            if (weatherTimer >= nextChangeDuration)
            {
                weatherTimer = 0f;
                PickNextWeather();
            }
        }

        if (transitionRoutine == null)
        {
            float targetIntensity = GetTargetIntensity(currentWeather);
            intensity = Mathf.MoveTowards(intensity, targetIntensity, dt * 0.35f);
        }

        UpdateParticles();
        UpdateIndoorCheck(dt);
        UpdateRainAudio(dt);
        UpdateThunderstorm(dt);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return;
        EnsureSceneReferences();
        FollowPlayerWithParticles();
        UpdateFog();
        UpdateAtmosphereLighting();
    }

    private void EnsureSceneReferences()
    {
        if (sun == null)
        {
            sun = RenderSettings.sun;
            if (sun == null)
            {
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i].type == LightType.Directional)
                    {
                        sun = lights[i];
                        break;
                    }
                }
            }
        }

        if (sun != null && !baseLightingCaptured)
        {
            baseSunIntensity = Mathf.Max(0.25f, sun.intensity);
            baseLightingCaptured = true;
        }

        if (playerFollowTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerFollowTr = pc.transform;
            else if (Camera.main != null) playerFollowTr = Camera.main.transform;
        }
    }

    private void FollowPlayerWithParticles()
    {
        if (weatherRigRoot == null) return;
        Vector3 anchor = Camera.main != null ? Camera.main.transform.position
                       : (playerFollowTr != null ? playerFollowTr.position : Vector3.zero);
        weatherRigRoot.position = anchor;

        if (rainParticles != null)
        {
            // Posisi kotak hujan tepat rata di atas pemain (gaya Minecraft: merata ke segala arah, tidak tergantung posisi awan)
            rainParticles.transform.localPosition = new Vector3(0f, 20f, 0f);
            rainParticles.transform.localRotation = Quaternion.identity;
        }
        if (splashParticles != null)
        {
            float gy = SampleSafeGround(anchor.x, anchor.z, anchor.y);
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(anchor.x, anchor.z, 2f))
                gy = Mathf.Max(gy, Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel);
            splashParticles.transform.position = new Vector3(anchor.x, gy + 0.12f, anchor.z);
        }
        if (snowParticles != null)
        {
            snowParticles.transform.localPosition = new Vector3(0f, 14f, 0f);
        }
    }

    private bool IsRainSuppressedByDesert()
    {
        if (!isPlayerInDesert) return false;
        if (currentWeather == WeatherType.Storm) return true;
        if (currentWeather == WeatherType.Rain && !allowRareDesertRain) return true;
        return false;
    }

    private float GetDurationForWeather(WeatherType w)
    {
        float lo = Mathf.Max(20f, minWeatherDuration);
        float hi = Mathf.Max(lo + 15f, maxWeatherDuration);
        switch (w)
        {
            case WeatherType.Cloudy:   return Random.Range(22f, 40f);
            case WeatherType.Rain:     return (isPlayerInDesert && allowRareDesertRain) ? Random.Range(28f, 48f) : Random.Range(55f, 105f);
            case WeatherType.Storm:    return Random.Range(45f, 88f);
            case WeatherType.HeavyFog: return Random.Range(45f, 80f);
            case WeatherType.Snow:     return Random.Range(50f, 90f);
            default:                   return Random.Range(lo, hi);
        }
    }

    private void PickNextWeather()
    {
        bool isNight = DayNightCycle.Instance &&
                       (DayNightCycle.Instance.Phase == TimePhase.Night ||
                        DayNightCycle.Instance.Phase == TimePhase.Dusk);

        WeatherType next;
        float roll = Random.value;

        // Di bioma Padang Pasir (Desert): tidak ada hujan petir, peluang hujan sangat kecil (5%)
        if (isPlayerInDesert)
        {
            if (roll < 0.05f)
            {
                next = WeatherType.Rain;
                allowRareDesertRain = true;
            }
            else if (roll < 0.18f)
            {
                next = WeatherType.Cloudy;
                allowRareDesertRain = false;
            }
            else
            {
                next = WeatherType.Clear;
                allowRareDesertRain = false;
            }

            nextChangeDuration = GetDurationForWeather(next);
            if (next != currentWeather)
            {
                if (transitionRoutine != null) StopCoroutine(transitionRoutine);
                transitionRoutine = StartCoroutine(TransitionWeather(next, fadeDur: 4.5f, notifyPlayer: true));
            }
            return;
        }

        allowRareDesertRain = false;

        // Pastikan setelah maksimal 2 siklus kering (di luar Desert), cuaca otomatis turun Hujan Biasa atau Hujan Petir
        if (currentWeather != WeatherType.Rain && currentWeather != WeatherType.Storm && dryCycles >= 2)
        {
            next = roll < 0.60f ? WeatherType.Rain : WeatherType.Storm;
        }
        else
        {
            switch (currentWeather)
            {
                case WeatherType.Clear:
                    if (isNight)
                        next = roll < 0.38f ? WeatherType.Cloudy
                             : roll < 0.70f ? WeatherType.Rain
                             : roll < 0.90f ? WeatherType.Storm
                             : WeatherType.HeavyFog;
                    else
                        next = roll < 0.45f ? WeatherType.Cloudy
                             : roll < 0.78f ? WeatherType.Rain
                             : roll < 0.94f ? WeatherType.Storm
                             : WeatherType.HeavyFog;
                    break;

                case WeatherType.Cloudy:
                    // Mendung secara alami meningkat menjadi Hujan Biasa atau Hujan Petir
                    next = roll < 0.48f ? WeatherType.Rain
                         : roll < 0.78f ? WeatherType.Storm
                         : WeatherType.Clear;
                    break;

                case WeatherType.Rain:
                    // Hujan biasa dapat membesar menjadi Hujan Petir atau mereda ke Mendung/Cerah
                    next = roll < 0.38f ? WeatherType.Storm
                         : roll < 0.72f ? WeatherType.Cloudy
                         : WeatherType.Clear;
                    break;

                case WeatherType.Storm:
                    // Badai petir mereda menjadi Hujan Biasa, Mendung, atau Cerah
                    next = roll < 0.45f ? WeatherType.Rain
                         : roll < 0.75f ? WeatherType.Cloudy
                         : WeatherType.Clear;
                    break;

                default:
                    next = roll < 0.45f ? WeatherType.Clear
                         : roll < 0.78f ? WeatherType.Rain
                         : WeatherType.Storm;
                    break;
            }
        }

        if (next == WeatherType.Rain || next == WeatherType.Storm)
            dryCycles = 0;
        else
            dryCycles++;

        nextChangeDuration = GetDurationForWeather(next);

        if (next != currentWeather)
        {
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = StartCoroutine(TransitionWeather(next, fadeDur: 4.5f, notifyPlayer: true));
        }
    }

    private IEnumerator TransitionWeather(WeatherType next, float fadeDur, bool notifyPlayer)
    {
        if (currentWeather != next && intensity > 0.05f)
        {
            float elapsed = 0f;
            float outDur = Mathf.Max(0.4f, fadeDur * 0.45f);
            float startIntensity = intensity;
            while (elapsed < outDur)
            {
                intensity = Mathf.Lerp(startIntensity, 0f, elapsed / outDur);
                elapsed += Time.deltaTime;
                yield return null;
            }
            intensity = 0f;
        }

        currentWeather = next;
        OnWeatherChanged?.Invoke(next);

        if (next == WeatherType.Storm)
            nextLightningTimer = 1.15f;

        if (notifyPlayer)
        {
            if (next == WeatherType.Rain)
                InventoryUI.ShowToast("<color=#8ED8FF>Awan mendung menebal — hujan mulai turun.</color>");
            else if (next == WeatherType.Storm)
                InventoryUI.ShowToast("<color=#FFD166>Kilat menyambar langit! Hujan petir melanda wilayah ini.</color>");
        }

        float endIntensity = GetTargetIntensity(next);
        float inElapsed = 0f;
        float inDur = Mathf.Max(0.5f, fadeDur * 0.55f);
        while (inElapsed < inDur)
        {
            intensity = Mathf.Lerp(0f, endIntensity, inElapsed / inDur);
            inElapsed += Time.deltaTime;
            yield return null;
        }
        intensity = endIntensity;
        transitionRoutine = null;
        ApplyWeather(next, intensity);
    }

    private void ApplyWeather(WeatherType w, float i)
    {
        intensity = i;
        UpdateParticles();
        UpdateFog();
        UpdateAtmosphereLighting();
    }

    private void UpdateFog()
    {
        if (!overrideFog || !RenderSettings.fog) return;

        float targetDensity = currentWeather switch
        {
            WeatherType.Rain     => Mathf.Lerp(clearFogDensity, rainFogDensity,  intensity),
            WeatherType.Storm    => Mathf.Lerp(rainFogDensity,  stormFogDensity, intensity),
            WeatherType.HeavyFog => Mathf.Lerp(clearFogDensity, fogFogDensity,   intensity),
            WeatherType.Cloudy   => Mathf.Lerp(clearFogDensity, clearFogDensity * 1.6f, intensity),
            WeatherType.Snow     => Mathf.Lerp(clearFogDensity, rainFogDensity,  intensity),
            _                    => clearFogDensity,
        };

        RenderSettings.fogDensity = Mathf.MoveTowards(
            RenderSettings.fogDensity, targetDensity, Time.deltaTime * 0.008f);

        Color stormFog = new Color(0.24f, 0.27f, 0.34f);
        Color rainFog  = new Color(0.52f, 0.59f, 0.68f);

        if (currentWeather == WeatherType.Storm)
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, stormFog, intensity * 0.72f);
        else if (currentWeather == WeatherType.Rain)
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, rainFog, intensity * 0.55f);

        if (lightningFlashAlpha > 0.01f)
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.84f, 0.91f, 1.0f), lightningFlashAlpha * 0.65f);
    }

    private void UpdateAtmosphereLighting()
    {
        float dimFactor = currentWeather switch
        {
            WeatherType.Storm    => Mathf.Lerp(1f, 0.34f, intensity),
            WeatherType.Rain     => Mathf.Lerp(1f, 0.60f, intensity),
            WeatherType.Cloudy   => Mathf.Lerp(1f, 0.78f, intensity),
            WeatherType.HeavyFog => Mathf.Lerp(1f, 0.58f, intensity),
            WeatherType.Snow     => Mathf.Lerp(1f, 0.74f, intensity),
            _                    => 1f,
        };

        if (sun != null)
        {
            float baseSun = DayNightCycle.Instance != null ? sun.intensity : baseSunIntensity;
            sun.intensity = Mathf.Max(0.05f, baseSun * dimFactor + lightningFlashAlpha * 2.4f);
        }

        float targetAmbient = baseAmbientIntensity * Mathf.Lerp(1f, 0.62f,
            currentWeather == WeatherType.Storm ? intensity : (currentWeather == WeatherType.Rain ? intensity * 0.55f : 0f));
        RenderSettings.ambientIntensity = Mathf.Clamp(targetAmbient + lightningFlashAlpha * 0.55f, 0.3f, 2.2f);
    }

    private bool IsCameraUnderwater()
    {
        Vector3 cp = Camera.main != null ? Camera.main.transform.position
                   : (playerFollowTr != null ? playerFollowTr.position + Vector3.up * 1.4f : Vector3.zero);

        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(cp.x, cp.z, 2f) &&
            cp.y < Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.08f)
            return true;

        if (Eldara.SmoothMinecraftWorldGenerator.SampleVillageLakeNormDist(cp.x, cp.z) <= 1.03f &&
            cp.y < 0.05f)
            return true;

        var lakes = Eldara.SmoothMinecraftWorldGenerator.NaturalLakes;
        Vector2 p2 = new Vector2(cp.x, cp.z);
        for (int i = 0; i < lakes.Length; i++)
        {
            if (Vector2.Distance(p2, lakes[i].centerXZ) <= lakes[i].radius + 2f && cp.y < lakes[i].waterY + 0.05f)
                return true;
        }
        return false;
    }

    private bool IsCameraInsideCave()
    {
        Vector3 cp = Camera.main != null ? Camera.main.transform.position
                   : (playerFollowTr != null ? playerFollowTr.position + Vector3.up * 1.4f : Vector3.zero);

        Vector2 pXZ = new Vector2(cp.x, cp.z);
        float caveRad = RockyMountainBiomeBuilder.CaveOuterRadius + 22f;
        if ((pXZ - RockyMountainBiomeBuilder.MountainCenterXZ).sqrMagnitude <= caveRad * caveRad
            && cp.y < RockyMountainBiomeBuilder.CaveCeilingY + 2.5f)
            return true;

        if (cp.y < -6.5f && !Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(cp.x, cp.z, 6f))
            return true;

        return false;
    }

    private void UpdateParticles()
    {
        if (rainParticles == null) EnsureWeatherParticles();

        bool desertSuppressed = IsRainSuppressedByDesert();
        bool underwater = IsCameraUnderwater();
        bool insideCave = IsCameraInsideCave();
        bool hideRain = underwater || insideCave;

        if (rainParticles != null)
        {
            var rRend = rainParticles.GetComponent<ParticleSystemRenderer>();
            if (rRend != null) rRend.enabled = !hideRain;

            bool shouldRain = !hideRain && !desertSuppressed && (currentWeather == WeatherType.Rain || currentWeather == WeatherType.Storm) && intensity > 0.02f;
            if (hideRain)
            {
                if (rainParticles.isPlaying || rainParticles.particleCount > 0)
                    rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            else
            {
                if (shouldRain && !rainParticles.isPlaying) rainParticles.Play();
                if (!shouldRain && rainParticles.isPlaying) rainParticles.Stop();
            }

            var em = rainParticles.emission;
            em.rateOverTime = shouldRain
                ? (currentWeather == WeatherType.Storm ? 1350f * intensity : 720f * intensity)
                : 0f;

            var main = rainParticles.main;
            main.startSpeed = 0f; // Jangan pakai startSpeed pada Box shape (mengirim partikel ke samping +Z!)

            var vel = rainParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = currentWeather == WeatherType.Storm ? 1.8f : 0.25f;
            vel.y = currentWeather == WeatherType.Storm ? -34f : -27f;
            vel.z = currentWeather == WeatherType.Storm ? 0.9f : 0.12f;
        }

        if (splashParticles != null)
        {
            var spRend = splashParticles.GetComponent<ParticleSystemRenderer>();
            if (spRend != null) spRend.enabled = !underwater;

            bool shouldSplash = !underwater && !desertSuppressed && (currentWeather == WeatherType.Rain || currentWeather == WeatherType.Storm) && intensity > 0.08f && !isPlayerIndoors;
            if (underwater)
            {
                if (splashParticles.isPlaying || splashParticles.particleCount > 0)
                    splashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            else
            {
                if (shouldSplash && !splashParticles.isPlaying) splashParticles.Play();
                if (!shouldSplash && splashParticles.isPlaying) splashParticles.Stop();
            }

            var em = splashParticles.emission;
            em.rateOverTime = shouldSplash
                ? (currentWeather == WeatherType.Storm ? 220f * intensity : 110f * intensity)
                : 0f;
        }

        if (snowParticles != null)
        {
            var snRend = snowParticles.GetComponent<ParticleSystemRenderer>();
            if (snRend != null) snRend.enabled = !underwater;

            bool shouldSnow = !underwater && currentWeather == WeatherType.Snow && intensity > 0.02f;
            if (underwater)
            {
                if (snowParticles.isPlaying || snowParticles.particleCount > 0)
                    snowParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            else
            {
                if (shouldSnow && !snowParticles.isPlaying) snowParticles.Play();
                if (!shouldSnow && snowParticles.isPlaying) snowParticles.Stop();
            }
            var em = snowParticles.emission;
            em.rateOverTime = shouldSnow ? 240f * intensity : 0f;
        }
    }

    private void UpdateIndoorCheck(float dt)
    {
        indoorCheckTimer -= dt;
        if (indoorCheckTimer > 0f) return;
        indoorCheckTimer = 0.35f;

        Vector3 origin = playerFollowTr != null
            ? playerFollowTr.position + Vector3.up * 1.4f
            : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        isPlayerIndoors = Physics.Raycast(origin, Vector3.up, 14f, ~0, QueryTriggerInteraction.Ignore);
        isPlayerInDesert = Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(origin.x, origin.z)
            == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert;
    }

    private void UpdateRainAudio(float dt)
    {
        if (!rainAudioSource) return;
        bool suppressed = IsRainSuppressedByDesert() || IsCameraInsideCave() || IsCameraUnderwater();
        bool raining = !suppressed && (currentWeather == WeatherType.Rain || currentWeather == WeatherType.Storm) && intensity > 0.02f;
        float baseVol = currentWeather == WeatherType.Storm ? 0.42f : 0.24f;
        if (isPlayerIndoors) baseVol *= 0.36f;

        float targetVol = raining ? baseVol * intensity : 0f;
        rainAudioSource.volume = Mathf.MoveTowards(rainAudioSource.volume, targetVol, dt * 0.45f);
        rainAudioSource.pitch = currentWeather == WeatherType.Storm ? 1.06f : 0.96f;

        if (rainAudioSource.volume > 0.01f && !rainAudioSource.isPlaying && rainLoopClip != null)
        {
            rainAudioSource.clip = rainLoopClip;
            rainAudioSource.Play();
        }
        else if (rainAudioSource.volume <= 0.005f && rainAudioSource.isPlaying)
        {
            rainAudioSource.Stop();
        }
    }

    private void UpdateThunderstorm(float dt)
    {
        if (IsCameraInsideCave())
        {
            lightningFlashAlpha = 0f;
            pendingThunders.Clear();
            if (thunderAudioSource != null && thunderAudioSource.isPlaying)
                thunderAudioSource.Stop();
            return;
        }

        if (lightningFlashAlpha > 0f)
            lightningFlashAlpha = Mathf.Max(0f, lightningFlashAlpha - dt * 2.8f);

        for (int i = pendingThunders.Count - 1; i >= 0; i--)
        {
            if (Time.time >= pendingThunders[i].triggerTime)
            {
                PlayThunderClip(pendingThunders[i].volume);
                pendingThunders.RemoveAt(i);
            }
        }

        if (currentWeather != WeatherType.Storm || intensity < 0.32f || IsRainSuppressedByDesert()) return;

        nextLightningTimer -= dt;
        if (nextLightningTimer <= 0f)
        {
            nextLightningTimer = Random.Range(4.5f, 11.0f);
            TriggerLightningStrike();
        }
    }

    public void TriggerLightningStrike()
    {
        Vector3 anchor = playerFollowTr != null ? playerFollowTr.position
                       : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);

        float dist = Random.Range(32f, 95f);
        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 strikeXZ = new Vector3(anchor.x + Mathf.Cos(angle) * dist, anchor.y, anchor.z + Mathf.Sin(angle) * dist);
        float groundY = SampleSafeGround(strikeXZ.x, strikeXZ.z, anchor.y);
        Vector3 groundPos = new Vector3(strikeXZ.x, groundY, strikeXZ.z);

        StartCoroutine(LightningFlashRoutine(groundPos, dist));
    }

    private IEnumerator LightningFlashRoutine(Vector3 groundPos, float dist)
    {
        SpawnLightningBoltVisual(groundPos);
        EldaraGameplayFx.SpawnBurst(groundPos + Vector3.up * 0.4f,
            new Color(0.85f, 0.95f, 1.00f), new Color(0.45f, 0.72f, 1.00f), 14, 4.5f, 0.11f, 0.45f);

        // Kilatan ganda realistis
        lightningFlashAlpha = 1.0f;
        yield return new WaitForSeconds(0.07f);
        lightningFlashAlpha = 0.25f;
        yield return new WaitForSeconds(0.05f);
        lightningFlashAlpha = 0.85f;

        float speedDelay = Mathf.Clamp((dist - 25f) / 140f, 0.08f, 0.75f);
        float vol = Mathf.Clamp(1.05f - (dist / 130f), 0.35f, 0.95f) * (isPlayerIndoors ? 0.65f : 1f);
        pendingThunders.Add(new PendingThunder { triggerTime = Time.time + speedDelay, volume = vol });
    }

    private void SpawnLightningBoltVisual(Vector3 groundPos)
    {
        Vector3 skyStart = groundPos + new Vector3(Random.Range(-10f, 10f), 72f, Random.Range(-10f, 10f));
        const int segments = 14;

        var boltGo = new GameObject("LightningBolt3D");
        var lr = boltGo.AddComponent<LineRenderer>();
        lr.positionCount = segments;
        lr.useWorldSpace = true;
        lr.startWidth = 0.58f;
        lr.endWidth = 0.16f;
        lr.numCapVertices = 2;

        Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        var mat = new Material(sh);
        Color boltCol = new Color(0.88f, 0.96f, 1.0f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", boltCol);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", boltCol);
        lr.sharedMaterial = mat;

        Vector3[] pts = new Vector3[segments];
        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)(segments - 1);
            Vector3 p = Vector3.Lerp(skyStart, groundPos, t);
            if (i > 0 && i < segments - 1)
            {
                float jitter = (1f - t * 0.4f) * 3.4f;
                p += new Vector3(Random.Range(-jitter, jitter), Random.Range(-1.2f, 1.2f), Random.Range(-jitter, jitter));
            }
            pts[i] = p;
        }
        lr.SetPositions(pts);

        // Cabang petir kecil (fork)
        int forkIdx = Random.Range(4, 9);
        var forkGo = new GameObject("LightningFork3D");
        forkGo.transform.SetParent(boltGo.transform, false);
        var flr = forkGo.AddComponent<LineRenderer>();
        flr.positionCount = 5;
        flr.useWorldSpace = true;
        flr.startWidth = 0.24f;
        flr.endWidth = 0.05f;
        flr.sharedMaterial = mat;
        Vector3 forkDir = new Vector3(Random.Range(-1f, 1f), -0.9f, Random.Range(-1f, 1f)).normalized;
        Vector3 fPos = pts[forkIdx];
        for (int j = 0; j < 5; j++)
        {
            flr.SetPosition(j, fPos);
            fPos += forkDir * 4.5f + new Vector3(Random.Range(-1.4f, 1.4f), 0f, Random.Range(-1.4f, 1.4f));
        }

        Destroy(boltGo, 0.24f);
    }

    private void EnsureWeatherParticles()
    {
        if (weatherRigRoot == null)
        {
            var rigGo = new GameObject("[WeatherParticlesRig]");
            rigGo.transform.SetParent(transform, false);
            weatherRigRoot = rigGo.transform;
        }

        if (rainParticles == null)
            rainParticles = CreateRainSystem(weatherRigRoot);

        if (splashParticles == null)
            splashParticles = CreateSplashSystem(weatherRigRoot);

        if (snowParticles == null)
            snowParticles = CreateSnowSystem(weatherRigRoot);
    }

    private static ParticleSystem CreateRainSystem(Transform parent)
    {
        var go = new GameObject("RainParticles");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 20f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1800;
        main.startLifetime = 1.15f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.036f, 0.054f);
        main.startColor = new Color(0.76f, 0.88f, 1.0f, 0.65f);

        var em = ps.emission;
        em.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(44f, 6f, 44f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = 0.25f;
        vel.y = -27f;
        vel.z = 0.12f;

        var col = ps.collision;
        col.enabled = true;
        col.type = ParticleSystemCollisionType.World;
        col.mode = ParticleSystemCollisionMode.Collision3D;
        col.quality = ParticleSystemCollisionQuality.Low;
        col.dampen = 1f;
        col.bounce = 0f;
        col.lifetimeLoss = 0.96f;
        col.collidesWith = ~(1 << 5); // abaikan layer UI

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.lengthScale = 6.2f;
        rend.velocityScale = 0.06f;
        rend.sharedMaterial = CreateWeatherParticleMat(new Color(0.80f, 0.90f, 1.0f, 0.58f));

        ps.Stop();
        return ps;
    }

    private static ParticleSystem CreateSplashSystem(Transform parent)
    {
        var go = new GameObject("RainSplashParticles");
        go.transform.SetParent(parent, false);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 320;
        main.startLifetime = 0.22f;
        main.startSpeed = 1.1f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new Color(0.84f, 0.94f, 1.0f, 0.48f);

        var em = ps.emission;
        em.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(36f, 0.2f, 36f);

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sharedMaterial = CreateWeatherParticleMat(new Color(0.84f, 0.94f, 1.0f, 0.45f));

        ps.Stop();
        return ps;
    }

    private static ParticleSystem CreateSnowSystem(Transform parent)
    {
        var go = new GameObject("SnowParticles");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 14f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 450;
        main.startLifetime = 4.2f;
        main.startSpeed = 2.6f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
        main.startColor = new Color(0.96f, 0.98f, 1.0f, 0.85f);

        var em = ps.emission;
        em.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(32f, 1f, 32f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.y = -2.8f;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sharedMaterial = CreateWeatherParticleMat(new Color(0.96f, 0.98f, 1.0f, 0.85f));

        ps.Stop();
        return ps;
    }

    private static Material CreateWeatherParticleMat(Color tint)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                 ?? Shader.Find("Particles/Standard Unlit")
                 ?? Shader.Find("Sprites/Default");
        var mat = new Material(sh);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        return mat;
    }

    private void EnsureAudioSources()
    {
        if (rainAudioSource == null)
        {
            rainAudioSource = gameObject.AddComponent<AudioSource>();
            rainAudioSource.loop = true;
            rainAudioSource.playOnAwake = false;
            rainAudioSource.spatialBlend = 0f;
            rainAudioSource.priority = 110;
            rainAudioSource.volume = 0f;
        }
        if (thunderAudioSource == null)
        {
            thunderAudioSource = gameObject.AddComponent<AudioSource>();
            thunderAudioSource.loop = false;
            thunderAudioSource.playOnAwake = false;
            thunderAudioSource.spatialBlend = 0f;
            thunderAudioSource.priority = 64;
        }
        if (rainLoopClip == null)
            rainLoopClip = CreateRainLoopClip();
        if (thunderClips == null)
            thunderClips = new[] { CreateThunderClip(0), CreateThunderClip(1) };
    }

    private void PlayThunderClip(float vol)
    {
        if (!thunderAudioSource || thunderClips == null || thunderClips.Length == 0) return;
        var clip = thunderClips[Random.Range(0, thunderClips.Length)];
        thunderAudioSource.pitch = Random.Range(0.88f, 1.08f);
        thunderAudioSource.PlayOneShot(clip, vol);
    }

    private static AudioClip CreateRainLoopClip()
    {
        const int sr = 22050;
        const float dur = 2.5f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];

        var rng = new System.Random(1337);
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 = lp1 * 0.72f + white * 0.28f;
            lp2 = lp2 * 0.94f + white * 0.06f;
            buf[i] = Mathf.Clamp((lp1 * 0.45f + lp2 * 0.65f) * 0.35f, -0.7f, 0.7f);
        }

        // Crossfade ujung loop agar mulus tanpa klik
        int fadeSamples = Mathf.RoundToInt(sr * 0.15f);
        for (int i = 0; i < fadeSamples; i++)
        {
            float t = i / (float)fadeSamples;
            buf[i] = Mathf.Lerp(buf[n - fadeSamples + i], buf[i], t);
        }

        var clip = AudioClip.Create("Eldara_RainLoop", n, 1, sr, false);
        clip.SetData(buf, 0);
        return clip;
    }

    private static AudioClip CreateThunderClip(int seed)
    {
        const int sr = 22050;
        const float dur = 2.8f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];

        var rng = new System.Random(4242 + seed * 97);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.90f + white * 0.10f;

            float crackEnv = Mathf.Exp(-t * 9.5f);
            float rumbleEnv = Mathf.Sin(Mathf.Min(1f, t / 0.16f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 2.1f);
            float subBass = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(58f, 32f, u) * t) * rumbleEnv * 0.55f;
            float roll = lp * rumbleEnv * 1.45f + white * crackEnv * 0.42f;
            buf[i] = Mathf.Clamp((roll + subBass) * 0.72f, -0.95f, 0.95f);
        }

        var clip = AudioClip.Create($"Eldara_Thunder_{seed}", n, 1, sr, false);
        clip.SetData(buf, 0);
        return clip;
    }

    private static float SampleSafeGround(float x, float z, float fallbackY)
    {
        if (SceneManager.GetActiveScene().name == "SampleScene")
            return Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(x, z);
        if (Terrain.activeTerrain != null)
            return Terrain.activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + Terrain.activeTerrain.transform.position.y;
        return fallbackY;
    }

    private float GetTargetIntensity(WeatherType w) => w switch
    {
        WeatherType.Clear    => 0f,
        WeatherType.Cloudy   => 0.6f,
        WeatherType.Rain     => 0.85f,
        WeatherType.Storm    => 1f,
        WeatherType.HeavyFog => 0.9f,
        WeatherType.Snow     => 0.75f,
        _                    => 0f,
    };

    public void ForceWeather(WeatherType w)
    {
        weatherTimer = 0f;
        allowRareDesertRain = (w == WeatherType.Rain && isPlayerInDesert);
        nextChangeDuration = GetDurationForWeather(w);
        if (w == WeatherType.Rain || w == WeatherType.Storm) dryCycles = 0;
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(TransitionWeather(w, fadeDur: 2.2f, notifyPlayer: false));
    }
}
