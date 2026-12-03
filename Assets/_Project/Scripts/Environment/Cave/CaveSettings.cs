using System;
using UnityEngine;

/// <summary>
/// Semua pengaturan gua & terrain. Tampil di Inspector lewat CaveWorld.
/// Density > 0 = padat (tanah/batu), density <= 0 = udara/gua.
/// </summary>
[Serializable]
public class CaveSettings
{
    public int seed = 12345;

    [Header("Terrain permukaan")]
    public float baseHeight = 50f;
    public float terrainAmplitude = 18f;
    public float terrainScale = 0.012f;
    [Tooltip("Noise 3D tambahan di permukaan supaya ada tonjolan/overhang")]
    public float overhang = 6f;
    [Tooltip("Di bawah ketinggian ini selalu padat (lantai dunia)")]
    public float floorY = 2f;

    [Header("Gua besar (cheese caves)")]
    public float cheeseScale = 0.035f;
    [Tooltip("Makin kecil = gua makin banyak/besar")]
    public float cheeseThreshold = 0.25f;
    [Tooltip(">1 = gua lebih pipih dan lebar, <1 = lebih tinggi")]
    public float cheeseVerticalSquash = 1.5f;

    [Header("Lorong berkelok (spaghetti tunnels)")]
    public float tunnelScale = 0.02f;
    [Tooltip("Ketebalan lorong. Makin besar = lorong makin lebar")]
    public float tunnelThickness = 0.08f;

    [Header("Umum")]
    [Tooltip("Pengali noise->unit dunia, supaya hasil blending halus")]
    public float caveStrength = 30f;
}

/// <summary>Perlin noise 3D (improved noise) dengan seed.</summary>
public class Noise3D
{
    readonly int[] p = new int[512];

    public Noise3D(int seed)
    {
        var rng = new System.Random(seed);
        int[] perm = new int[256];
        for (int i = 0; i < 256; i++) perm[i] = i;
        for (int i = 255; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            int tmp = perm[i]; perm[i] = perm[j]; perm[j] = tmp;
        }
        for (int i = 0; i < 512; i++) p[i] = perm[i & 255];
    }

    static float Fade(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }
    static float Lerp(float t, float a, float b) { return a + t * (b - a); }

    static float Grad(int hash, float x, float y, float z)
    {
        int h = hash & 15;
        float u = h < 8 ? x : y;
        float v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }

    public float Sample(float x, float y, float z)
    {
        int X = Mathf.FloorToInt(x) & 255;
        int Y = Mathf.FloorToInt(y) & 255;
        int Z = Mathf.FloorToInt(z) & 255;
        x -= Mathf.Floor(x);
        y -= Mathf.Floor(y);
        z -= Mathf.Floor(z);
        float u = Fade(x), v = Fade(y), w = Fade(z);

        int A = p[X] + Y, AA = p[A] + Z, AB = p[A + 1] + Z;
        int B = p[X + 1] + Y, BA = p[B] + Z, BB = p[B + 1] + Z;

        return Lerp(w,
            Lerp(v,
                Lerp(u, Grad(p[AA], x, y, z), Grad(p[BA], x - 1, y, z)),
                Lerp(u, Grad(p[AB], x, y - 1, z), Grad(p[BB], x - 1, y - 1, z))),
            Lerp(v,
                Lerp(u, Grad(p[AA + 1], x, y, z - 1), Grad(p[BA + 1], x - 1, y, z - 1)),
                Lerp(u, Grad(p[AB + 1], x, y - 1, z - 1), Grad(p[BB + 1], x - 1, y - 1, z - 1))));
    }
}

/// <summary>Fungsi density dunia: terrain + gua.</summary>
public class CaveDensity
{
    readonly CaveSettings s;
    readonly Noise3D terrainN, detailN, cheeseN, tunnelA, tunnelB;
    readonly Func<float, float, float, float> customOverride;

    public CaveDensity(CaveSettings settings, Func<float, float, float, float> customDensityFn = null)
    {
        s = settings;
        customOverride = customDensityFn;
        terrainN = new Noise3D(s.seed);
        detailN = new Noise3D(s.seed + 1);
        cheeseN = new Noise3D(s.seed + 2);
        tunnelA = new Noise3D(s.seed + 3);
        tunnelB = new Noise3D(s.seed + 4);
    }

    static float Fbm(Noise3D n, float x, float y, float z, int octaves)
    {
        float sum = 0f, amp = 1f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += n.Sample(x, y, z) * amp;
            norm += amp;
            x *= 2f; y *= 2f; z *= 2f;
            amp *= 0.5f;
        }
        return sum / norm;
    }

    public float SampleCaveCarve(float x, float y, float z)
    {
        // Gua besar: area di mana noise 3D tinggi dilubangi
        float cheeseNoise = Fbm(cheeseN, x * s.cheeseScale, y * s.cheeseScale * s.cheeseVerticalSquash, z * s.cheeseScale, 3);
        float cheese = (s.cheeseThreshold - cheeseNoise) * s.caveStrength;

        // Lorong: tempat di mana DUA noise sama-sama mendekati 0 (membentuk tabung berkelok)
        float tx = x * s.tunnelScale, ty = y * s.tunnelScale, tz = z * s.tunnelScale;
        float a = tunnelA.Sample(tx, ty, tz);
        float b = tunnelB.Sample(tx, ty, tz);
        float dist = Mathf.Sqrt(a * a + b * b);
        float tunnel = (dist - s.tunnelThickness) * s.caveStrength;

        return Mathf.Min(cheese, tunnel);
    }

    public float SampleOverhangNoise(float x, float y, float z)
    {
        return Fbm(detailN, x * 0.05f, y * 0.05f, z * 0.05f, 2) * s.overhang;
    }

    public float Get(float x, float y, float z)
    {
        if (customOverride != null)
            return customOverride(x, y, z);

        // 1) Permukaan: heightmap + sedikit noise 3D untuk overhang
        float height = s.baseHeight + Fbm(terrainN, x * s.terrainScale, 13.37f, z * s.terrainScale, 4) * s.terrainAmplitude;
        float terrain = height - y + SampleOverhangNoise(x, y, z);

        // 2) Gua besar + lorong berkelok
        float cave = SampleCaveCarve(x, y, z);

        // Padat hanya jika di bawah permukaan DAN di luar gua
        float density = Mathf.Min(terrain, cave);

        // Lantai dunia
        return Mathf.Max(density, s.floorY - y);
    }
}
