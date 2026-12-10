using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Utilitas efek audio prosedural (tanpa file wav/mp3 eksternal) dan partikel serpihan 3D (URP-safe)
/// untuk aktivitas menebang kayu, menambang batu, berkebun, serangan pedang, dan memanah.
/// </summary>
public static class EldaraGameplayFx
{
    public enum SfxType
    {
        WoodChop,
        TreeFall,
        StoneMine,
        RockBreak,
        SoilTill,
        PlantSeed,
        CropHarvest,
        SwordSwing,
        BowDraw,
        BowShoot,
        ArrowHit,
        HitConfirm,
        PlayerHurt
    }

    private static readonly Dictionary<SfxType, AudioClip> clipCache = new Dictionary<SfxType, AudioClip>();
    private static AudioSource sharedAudioSource;
    private static Material sharedParticleMat;

    // ─────────────────────────────────────────────────────────────────────────
    //  1. AUDIO PROSEDURAL RINGAN & REALISTIS
    // ─────────────────────────────────────────────────────────────────────────
    public static void PlaySfx(SfxType type, float volume = 0.65f, float pitchJitter = 0.08f)
    {
        var clip = GetOrCreateClip(type);
        if (clip == null) return;

        var src = EnsureAudioSource();
        if (src == null) return;

        src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        src.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private static AudioSource EnsureAudioSource()
    {
        if (sharedAudioSource != null && sharedAudioSource.gameObject != null) return sharedAudioSource;

        var go = new GameObject("[EldaraGameplayAudio]");
        Object.DontDestroyOnLoad(go);
        sharedAudioSource = go.AddComponent<AudioSource>();
        sharedAudioSource.spatialBlend = 0f;
        sharedAudioSource.playOnAwake = false;
        return sharedAudioSource;
    }

    private static AudioClip GetOrCreateClip(SfxType type)
    {
        if (clipCache.TryGetValue(type, out var cached) && cached != null) return cached;

        const int sampleRate = 22050;
        float duration = type switch
        {
            SfxType.TreeFall    => 0.55f,
            SfxType.RockBreak   => 0.34f,
            SfxType.BowDraw     => 0.24f,
            SfxType.BowShoot    => 0.22f,
            SfxType.SwordSwing  => 0.18f,
            SfxType.CropHarvest => 0.22f,
            SfxType.PlayerHurt  => 0.24f,
            _                   => 0.16f
        };

        int count = Mathf.Max(256, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[count];
        var rng = new System.Random((int)type * 997 + 17);
        float lp = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float u = i / (float)count;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float val = 0f;

            switch (type)
            {
                case SfxType.WoodChop:
                    // Pukulan kayu tumpul + resonansi batang 170Hz -> 95Hz
                    float fWood = Mathf.Lerp(185f, 88f, u);
                    float envW = Mathf.Exp(-u * 11f);
                    lp = Mathf.Lerp(lp, noise, 0.22f);
                    val = (Mathf.Sin(2f * Mathf.PI * fWood * t) * 0.65f + lp * 0.55f) * envW;
                    break;

                case SfxType.TreeFall:
                    // Kretek patah lalu gedebuk lembut
                    float crack = Mathf.Exp(-Mathf.Abs(u - 0.15f) * 28f) * noise * 0.7f;
                    float thud  = Mathf.Exp(-Mathf.Max(0f, u - 0.55f) * 9f) * (u > 0.55f ? Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.8f + noise * 0.35f : 0f);
                    float rustle = Mathf.Sin(u * Mathf.PI) * (lp = Mathf.Lerp(lp, noise, 0.16f)) * 0.32f;
                    val = crack + thud + rustle;
                    break;

                case SfxType.StoneMine:
                    // Denting logam beliung + serpihan batu tajam
                    float ring = (Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.42f + Mathf.Sin(2f * Mathf.PI * 2280f * t) * 0.26f) * Mathf.Exp(-u * 14f);
                    float grit = noise * Mathf.Exp(-u * 20f) * 0.55f;
                    val = ring + grit;
                    break;

                case SfxType.RockBreak:
                    // Batu pecah bergemuruh pendek
                    lp = Mathf.Lerp(lp, noise, 0.30f);
                    float lowR = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 52f, u) * t) * 0.5f;
                    val = (lp * 0.75f + lowR) * Mathf.Exp(-u * 6.5f);
                    break;

                case SfxType.SoilTill:
                    // Gesekan tanah gembur hangat
                    lp = Mathf.Lerp(lp, noise, 0.18f);
                    val = (lp * 0.85f + Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.25f) * Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 3.5f);
                    break;

                case SfxType.PlantSeed:
                    // Suara lembut menabur benih (dua blip halus)
                    float pop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 840f, u) * t) * Mathf.Exp(-u * 12f);
                    val = pop * 0.55f + (lp = Mathf.Lerp(lp, noise, 0.25f)) * 0.25f * Mathf.Exp(-u * 10f);
                    break;

                case SfxType.CropHarvest:
                    // Desiran gandum renyah + lonceng lembut
                    float swish = noise * Mathf.Sin(u * Mathf.PI) * 0.42f;
                    float chime = Mathf.Sin(2f * Mathf.PI * 760f * t) * Mathf.Exp(-u * 8f) * 0.30f;
                    val = swish + chime;
                    break;

                case SfxType.SwordSwing:
                    // Sabetan udara cepat (whoosh bandpass)
                    lp = Mathf.Lerp(lp, noise, Mathf.Lerp(0.45f, 0.12f, u));
                    val = lp * Mathf.Sin(u * Mathf.PI) * 0.85f;
                    break;

                case SfxType.BowDraw:
                    // Derit halus kayu & tali busur ditarik
                    float creak = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 230f, u) * t) * (0.4f + 0.6f * Mathf.Sin(u * 38f));
                    val = creak * Mathf.Sin(u * Mathf.PI) * 0.28f;
                    break;

                case SfxType.BowShoot:
                    // Petikan tali busur "twang" + desingan panah
                    float twang = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 150f, u) * t) * Mathf.Exp(-u * 10f) * 0.65f;
                    float zip   = noise * Mathf.Exp(-u * 14f) * 0.48f;
                    val = twang + zip;
                    break;

                case SfxType.ArrowHit:
                    // "Thunk" anak panah menancap
                    float fHit = Mathf.Lerp(240f, 75f, u);
                    val = (Mathf.Sin(2f * Mathf.PI * fHit * t) * 0.72f + noise * 0.4f) * Mathf.Exp(-u * 15f);
                    break;

                case SfxType.HitConfirm:
                    // Denting singkat konfirmasi serangan kena musuh
                    val = (Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 990f * t) * 0.35f) * Mathf.Exp(-u * 14f);
                    break;

                case SfxType.PlayerHurt:
                    // Hentakan berat + retak singkat saat Ki Wira terkena serangan musuh
                    lp = Mathf.Lerp(lp, noise, 0.32f);
                    float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 52f, u) * t) * 0.80f;
                    val = (punch + lp * 0.55f) * Mathf.Exp(-u * 10.5f);
                    break;
            }

            samples[i] = Mathf.Clamp(val, -0.95f, 0.95f);
        }

        var clip = AudioClip.Create("EldaraSfx_" + type, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        clipCache[type] = clip;
        return clip;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  2. PARTIKEL SERPIHAN 3D RINGAN (KAYU, BATU, TANAH, GANDUM, PERCIKAN)
    // ─────────────────────────────────────────────────────────────────────────
    public static void SpawnBurst(Vector3 worldPos, Color colA, Color colB, int count = 12, float speed = 3.2f, float size = 0.09f, float gravity = 1.1f)
    {
        var go = new GameObject("EldaraFxBurst");
        go.transform.position = worldPos;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.65f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size * 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(16, count + 4);

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.18f;

        var sizeOver = ps.sizeOverLifetime;
        sizeOver.enabled = true;
        sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.75f, 0.85f), new Keyframe(1f, 0f)));

        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = GetParticleMaterial();
        rend.renderMode = ParticleSystemRenderMode.Billboard;

        ps.Play();
        Object.Destroy(go, 1.2f);
    }

    public static Material CreateLitMaterial(Color color, float smoothness = 0.25f, float metallic = 0f)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(sh);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        return mat;
    }

    private static Material GetParticleMaterial()
    {
        if (sharedParticleMat != null) return sharedParticleMat;
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                 ?? Shader.Find("Particles/Standard Unlit")
                 ?? Shader.Find("Sprites/Default");
        sharedParticleMat = new Material(sh);
        if (sharedParticleMat.HasProperty("_BaseColor")) sharedParticleMat.SetColor("_BaseColor", Color.white);
        if (sharedParticleMat.HasProperty("_Color")) sharedParticleMat.SetColor("_Color", Color.white);
        return sharedParticleMat;
    }
}
