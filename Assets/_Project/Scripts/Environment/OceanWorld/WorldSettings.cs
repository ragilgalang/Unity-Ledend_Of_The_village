using System;
using UnityEngine;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Pengaturan Dunia Lautan (terinspirasi Minecraft Aquatic, 100% halus tanpa kotak):
    /// - Terumbu karang hangat, hutan kelp, palung laut dalam, pantai landai, & pulau tropis.
    /// </summary>
    [Serializable]
    public class WorldSettings
    {
        public int seed = 12345;

        [Header("Laut dan pantai")]
        [Tooltip("Tinggi permukaan air (unit dunia)")]
        public float seaLevel = 40f;
        [Tooltip("Lebar zona pantai, diukur sebagai selisih tinggi di sekitar permukaan laut")]
        public float beachWidth = 5.5f;
        [Range(0.1f, 1f)]
        [Tooltip("Makin kecil = pantai makin landai dan lebar")]
        public float beachFlatness = 0.32f;
        [Tooltip("Pengali kedalaman laut. >1 = laut lebih dalam")]
        public float oceanDepth = 1.75f;
        [Tooltip("Sampai setinggi ini di atas laut, tanah berwarna pasir")]
        public float beachHeight = 3.2f;

        [Header("Ukuran Dunia Lautan (2 - 5 km)")]
        [Tooltip("Setengah ukuran peta dalam meter (2000 = 4 km x 4 km)")]
        public float worldHalfSize = 2000f;

        [Header("Terrain daratan & pulau")]
        [Tooltip("Di bawah seaLevel (40) agar mayoritas dunia berupa lautan luas 2-5 km dengan pulau tersebar")]
        public float baseHeight = 31f;
        [Tooltip("Skala benua/pulau. Makin kecil = lautan antar pulau makin luas (kilometer)")]
        public float continentScale = 0.0014f;
        public float continentAmplitude = 44f;
        public float hillScale = 0.018f;
        public float hillAmplitude = 10f;
        [Tooltip("Noise 3D tambahan di permukaan supaya ada tonjolan halus")]
        public float overhang = 3.2f;
        [Tooltip("Di bawah ketinggian ini selalu padat (lantai dunia)")]
        public float floorY = 2f;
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

    /// <summary>Fungsi density dunia: laut (terumbu karang, hutan kelp, laut dalam), pantai, & pulau.</summary>
    public class WorldDensity
    {
        readonly WorldSettings s;
        readonly Noise3D terrainN, detailN, hillN, tempN;

        public WorldDensity(WorldSettings settings)
        {
            s = settings;
            terrainN = new Noise3D(s.seed);
            detailN  = new Noise3D(s.seed + 1);
            hillN    = new Noise3D(s.seed + 5);
            tempN    = new Noise3D(s.seed + 9);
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

        /// <summary>
        /// Suhu bioma laut (0 = Kelp Forest / Laut Dalam Sejuk, 1 = Warm Coral Reef Tropis).
        /// </summary>
        public float SampleOceanTemperature(float x, float z)
        {
            float n = Fbm(tempN, x * 0.008f, 7.2f, z * 0.008f, 2);
            return Mathf.Clamp01(n * 0.85f + 0.5f);
        }

        /// <summary>
        /// Tinggi permukaan tanah/dasar laut di (x, z), sudah termasuk bentuk pantai & palung laut.
        /// </summary>
        public float SurfaceHeight(float x, float z)
        {
            float cont = s.baseHeight + Fbm(terrainN, x * s.continentScale, 13.37f, z * s.continentScale, 3) * s.continentAmplitude;

            // Pulau awal kecil & landai di sekitar (0, 0) supaya portal kembali & pemain muncul di pantai yang indah
            float dOrigin = Mathf.Sqrt(x * x + z * z);
            if (dOrigin < 48f)
            {
                float t0 = 1f - Mathf.SmoothStep(0f, 1f, dOrigin / 48f);
                cont = Mathf.Max(cont, s.seaLevel - 2f + t0 * 14f);
            }

            // Bukit di daratan & sedikit gundukan karang di dasar laut dangkal
            float landMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.seaLevel - 5f, s.seaLevel + 8f, cont));
            float h = cont + Fbm(hillN, x * s.hillScale, 41.7f, z * s.hillScale, 4) * s.hillAmplitude * Mathf.Lerp(0.18f, 1f, landMask);

            // Pantai landai di sekitar permukaan laut, dasar laut diperdalam
            float d = h - s.seaLevel;
            float t = Mathf.Clamp01(Mathf.Abs(d) / Mathf.Max(0.01f, s.beachWidth));
            float slope = Mathf.Lerp(s.beachFlatness, 1f, t);
            if (d < 0f) slope *= Mathf.Lerp(1f, s.oceanDepth, t);

            return Mathf.Max(s.seaLevel + d * slope, s.floorY + 3f);
        }

        public float Get(float x, float y, float z)
        {
            float density = SurfaceHeight(x, z) - y;
            if (s.overhang > 0f)
                density += Fbm(detailN, x * 0.05f, y * 0.05f, z * 0.05f, 2) * s.overhang;

            return Mathf.Max(density, s.floorY - y);
        }
    }
}
