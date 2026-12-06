using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eldara
{
    /// <summary>
    /// Generator Dunia Terbuka bergaya Minecraft versi 3D Halus (100% Tanpa Kotak / Non-Voxel).
    /// - Desa Eldara, sungai desa, Jungle Biome, & jalan raya utama tetap rata dan nyaman dilalui.
    /// - Langsung di luar batas desa menjulang jelas perbukitan hijau berlapis (+14m..+32m) dan
    ///   barisan pegunungan megah bersalju (+38m..+66m) di sisi lembah (tanpa celah V tajam di tengah jalan!).
    /// </summary>
    public static class SmoothMinecraftWorldGenerator
    {
        public const string TerrainRootName = "--- MINECRAFT SMOOTH TERRAIN ---";
        public const string LakesRootName   = "--- MINECRAFT NATURAL LAKES ---";
        public const float WorldHalfSize       = 500f;
        public const int   ChunksPerAxis       = 8;     // 8x8 = 64 chunk @ 125m x 125m
        public const int   QuadsPerChunk       = 50;    // Resolusi 2.5m mulus tanpa kotak
        public const float VillageLakeMaxDepth = 5.60f; // Kedalaman cekungan Danau Desa Eldara (dalam & luas untuk berenang)

        public struct CaveEntranceSpec
        {
            public string id;
            public string displayName;
            public Vector2 entranceXZ;
            public Vector2 inwardDirXZ;
            public float holeRadius;
            public Color themeColor;
        }

        public struct RavineSpec
        {
            public string id;
            public string displayName;
            public Vector2[] spineXZ;
            public float halfWidth;
            public float floorY;
            public int walkableRampEnd; // 0 = landai dari awal spline, 1 = dari akhir spline
            public Color accentColor;
        }

        public struct SinkholeSpec
        {
            public string id;
            public string displayName;
            public Vector2 centerXZ;
            public float radius;
            public float bottomY;
            public Color sunTint;
            public int linkedCaveIndex; // -1 = sumur gua mandiri berspiral jalan kaki
        }

        // Mulut Goa Lereng Alami (di luar zona datar desa & bebas jalan raya)
        public static readonly CaveEntranceSpec[] CaveEntrances = new CaveEntranceSpec[]
        {
            new CaveEntranceSpec
            {
                id          = "Cave_EastForest",
                displayName = "Goa Tambang Rimba Timur",
                entranceXZ  = new Vector2(102f, 34f),
                inwardDirXZ = new Vector2(0.86f, 0.51f).normalized,
                holeRadius  = 3.4f,
                themeColor  = new Color(1.00f, 0.72f, 0.28f)
            },
            new CaveEntranceSpec
            {
                id          = "Cave_WestBirch",
                displayName = "Goa Kristal Lembah Birch",
                entranceXZ  = new Vector2(-98f, 38f),
                inwardDirXZ = new Vector2(-0.84f, 0.54f).normalized,
                holeRadius  = 3.5f,
                themeColor  = new Color(0.56f, 0.42f, 1.00f)
            }
        };

        // Jurang & Ngarai Alami Menganga ke Langit (tanpa kotak, bertebing strata, & terhubung lorong gua)
        public static readonly RavineSpec[] Ravines = new RavineSpec[]
        {
            new RavineSpec
            {
                id              = "Ravine_NgaraiTenggara",
                displayName     = "Jurang Ngarai Tenggara",
                spineXZ         = new[] { new Vector2(94f, -40f), new Vector2(110f, -50f), new Vector2(126f, -62f), new Vector2(144f, -74f), new Vector2(160f, -86f) },
                halfWidth       = 4.6f,
                floorY          = -15.5f,
                walkableRampEnd = 0,
                accentColor     = new Color(1.00f, 0.68f, 0.26f)
            },
            new RavineSpec
            {
                id              = "Ravine_LembahBirch",
                displayName     = "Jurang Lumut Lembah Birch",
                spineXZ         = new[] { new Vector2(-100f, -40f), new Vector2(-116f, -52f), new Vector2(-132f, -66f), new Vector2(-146f, -82f) },
                halfWidth       = 4.4f,
                floorY          = -14.5f,
                walkableRampEnd = 0,
                accentColor     = new Color(0.30f, 0.92f, 0.72f)
            }
        };

        // Lubang Atas Alami (Sinkhole / Skylight) menembus bukit & atap kubah gua bawah tanah
        public static readonly SinkholeSpec[] Sinkholes = new SinkholeSpec[]
        {
            new SinkholeSpec
            {
                id              = "Sinkhole_RimbaTimur",
                displayName     = "Lubang Langit Goa Timur",
                centerXZ        = new Vector2(134f, 54f),
                radius          = 7.2f,
                bottomY         = -13.5f,
                sunTint         = new Color(1.00f, 0.92f, 0.72f),
                linkedCaveIndex = 0
            },
            new SinkholeSpec
            {
                id              = "Sinkhole_NgaraiTenggara",
                displayName     = "Lubang Atas Ngarai Emas",
                centerXZ        = new Vector2(146f, -52f),
                radius          = 6.6f,
                bottomY         = -15.5f,
                sunTint         = new Color(1.00f, 0.84f, 0.56f),
                linkedCaveIndex = 1
            },
            new SinkholeSpec
            {
                id              = "Sinkhole_KristalBarat",
                displayName     = "Lubang Cahaya Kubah Kristal",
                centerXZ        = new Vector2(-132f, 52f),
                radius          = 6.8f,
                bottomY         = -14.5f,
                sunTint         = new Color(0.76f, 0.92f, 1.00f),
                linkedCaveIndex = 2
            },
            new SinkholeSpec
            {
                id              = "Sinkhole_BukitSelatan",
                displayName     = "Sumur Langit Bukit Selatan",
                centerXZ        = new Vector2(62f, -96f),
                radius          = 6.4f,
                bottomY         = -12.0f,
                sunTint         = new Color(0.95f, 0.96f, 0.76f),
                linkedCaveIndex = -1
            }
        };

        public struct NaturalLakeSpec
        {
            public string name;
            public Vector2 centerXZ;
            public float radius;
            public float waterY;
            public float bedDepth;
        }

        public static readonly NaturalLakeSpec[] NaturalLakes = new NaturalLakeSpec[]
        {
            new NaturalLakeSpec { name = "Lake_BirchForest_NW",    centerXZ = new Vector2(-148f,  148f), radius = 23f, waterY = -0.55f, bedDepth = 5.8f },
            new NaturalLakeSpec { name = "Oasis_DesertSavanna_SE", centerXZ = new Vector2( 156f, -152f), radius = 20f, waterY = -0.50f, bedDepth = 5.0f },
            new NaturalLakeSpec { name = "Lake_TaigaFoothills_NE", centerXZ = new Vector2( 146f,  150f), radius = 21f, waterY = -0.55f, bedDepth = 5.4f },
            new NaturalLakeSpec { name = "Lake_MeadowValley_SW",   centerXZ = new Vector2(-146f, -146f), radius = 22f, waterY = -0.55f, bedDepth = 5.5f },
        };

        // Puncak-puncak bukit & gunung utama yang membingkai Desa Eldara dari 4 penjuru (di luar jalur jalan raya sehingga tidak pernah terbelah V!)
        private struct LandmarkPeak
        {
            public Vector2 center;
            public float radius;
            public float height;
        }

        private static readonly LandmarkPeak[] ScenicPeaks = new LandmarkPeak[]
        {
            // Pegunungan Salju Megah di Utara (mengapit kiri & kanan belakang Balai Desa, terlihat jelas dari tengah desa!)
            new LandmarkPeak { center = new Vector2(-76f,  142f), radius = 64f, height = 46f },
            new LandmarkPeak { center = new Vector2( 82f,  148f), radius = 68f, height = 52f },
            new LandmarkPeak { center = new Vector2(-145f, 225f), radius = 78f, height = 58f },
            new LandmarkPeak { center = new Vector2( 148f, 232f), radius = 82f, height = 62f },
            new LandmarkPeak { center = new Vector2(-72f,  290f), radius = 74f, height = 56f },
            new LandmarkPeak { center = new Vector2( 78f,  295f), radius = 76f, height = 60f },

            // Perbukitan Hijau & Tebing Timur (terlihat jelas di belakang Bengkel Pandai Besi & Rumah Pohon)
            new LandmarkPeak { center = new Vector2( 118f,  54f), radius = 52f, height = 28f },
            new LandmarkPeak { center = new Vector2( 122f, -56f), radius = 50f, height = 25f },
            new LandmarkPeak { center = new Vector2( 235f,  75f), radius = 68f, height = 38f },
            new LandmarkPeak { center = new Vector2( 240f, -72f), radius = 66f, height = 35f },

            // Perbukitan Hutan Birch Barat (terlihat jelas di seberang Sungai Eldara)
            new LandmarkPeak { center = new Vector2(-118f,  58f), radius = 54f, height = 27f },
            new LandmarkPeak { center = new Vector2(-116f, -58f), radius = 52f, height = 24f },
            new LandmarkPeak { center = new Vector2(-235f,  95f), radius = 70f, height = 34f },
            new LandmarkPeak { center = new Vector2(-230f, -92f), radius = 68f, height = 32f },

            // Bukit Padang Rumput & Gumuk Gurun Selatan
            new LandmarkPeak { center = new Vector2(-68f, -112f), radius = 48f, height = 21f },
            new LandmarkPeak { center = new Vector2( 88f, -112f), radius = 52f, height = 23f },
        };

        private static readonly Vector2[][] NorthBendSegments = new Vector2[][]
        {
            new[] { new Vector2( 4.2f, 36f), new Vector2(14f,  46f) },
            new[] { new Vector2(14f,  46f),  new Vector2(14f,  88f) },
            new[] { new Vector2(14f,  88f),  new Vector2( 0f, 105f) },
        };

        public enum BiomeKind
        {
            Plains,
            BirchForest,
            TaigaSnow,
            DesertSavanna,
            SwampWetland,
            BadlandsMesa
        }

        public static bool IsInsideFlatVillageCore(float x, float z)
        {
            return x >= -94f && x <= 78f && z >= -60f && z <= 60f;
        }

        /// <summary>
        /// Domain-warp Perlin 2D bersama untuk seluruh bukaan permukaan (mulut gua, jurang, sinkhole)
        /// agar bibir terrain dan dinding batu SurfaceNets selalu 100% presisi sejajar tanpa celah/tumpang tindih.
        /// </summary>
        public static Vector2 WarpOpeningXZ(float x, float z)
        {
            float n1x = (Mathf.PerlinNoise(4100f + x * 0.085f, 5200f + z * 0.085f) - 0.5f) * 2.4f;
            float n1z = (Mathf.PerlinNoise(6300f + x * 0.085f, 7400f + z * 0.085f) - 0.5f) * 2.4f;
            float n2x = (Mathf.PerlinNoise(8500f + x * 0.210f, 9600f + z * 0.210f) - 0.5f) * 0.95f;
            float n2z = (Mathf.PerlinNoise(1900f + x * 0.210f, 2800f + z * 0.210f) - 0.5f) * 0.95f;
            return new Vector2(x + n1x + n2x, z + n1z + n2z);
        }

        public static float EvaluateSinkholeSdf(int sinkIndex, float x, float z)
        {
            Vector2 warped = WarpOpeningXZ(x, z);
            return EvaluateSinkholeSdfWarped(sinkIndex, warped);
        }

        private static float EvaluateSinkholeSdfWarped(int sinkIndex, Vector2 warped)
        {
            var sk = Sinkholes[sinkIndex];
            float ang = Mathf.Atan2(warped.y - sk.centerXZ.y, warped.x - sk.centerXZ.x);
            float lobe = 1f + 0.16f * Mathf.Sin(ang * 3f + sinkIndex * 1.3f) + 0.10f * Mathf.Cos(ang * 5f - sinkIndex * 0.8f);
            return Vector2.Distance(warped, sk.centerXZ) - (sk.radius * lobe);
        }

        public static float EvaluateRavineSdf(int ravineIndex, float x, float z)
        {
            Vector2 warped = WarpOpeningXZ(x, z);
            return EvaluateRavineSdfWarped(ravineIndex, warped);
        }

        private static float EvaluateRavineSdfWarped(int ravineIndex, Vector2 warped)
        {
            var rv = Ravines[ravineIndex];
            float bestSegDist = 999f;
            int segCount = rv.spineXZ.Length - 1;
            for (int s = 0; s < segCount; s++)
            {
                float sd = DistPointToSegment(warped, rv.spineXZ[s], rv.spineXZ[s + 1]);
                if (sd < bestSegDist) bestSegDist = sd;
            }
            float widthVar = 0.82f + 0.34f * Mathf.PerlinNoise(3300f + warped.x * 0.075f, 4400f + warped.y * 0.075f);
            return bestSegDist - rv.halfWidth * widthVar;
        }

        /// <summary>
        /// Jarak bertanda 2D organik (negatif = di dalam lubang permukaan, 0 = bibir tebing melengkung)
        /// untuk seluruh Mulut Gua Lereng, Jurang Terbuka (Ravine), dan Lubang Atas (Sinkhole).
        /// Memakai domain-warp Perlin multi-oktaf agar bibir tebing 100% alami tanpa kotak/lingkaran kaku.
        /// </summary>
        public static float EvaluateSurfaceOpeningSdf(float x, float z)
        {
            Vector2 warped = WarpOpeningXZ(x, z);
            Vector2 raw = new Vector2(x, z);

            float minSdf = 999f;

            // 1. Mulut gua di lereng bukit
            for (int i = 0; i < CaveEntrances.Length; i++)
            {
                var ce = CaveEntrances[i];
                Vector2 a = ce.entranceXZ + ce.inwardDirXZ * 1.4f;
                Vector2 b = ce.entranceXZ + ce.inwardDirXZ * 6.2f;
                Vector2 mouthWarp = Vector2.Lerp(raw, warped, 0.55f);
                float d = DistPointToSegment(mouthWarp, a, b) - ce.holeRadius;
                if (d < minSdf) minSdf = d;
            }

            // 2. Lubang Atas (Sinkhole / Skylight) berbentuk kawah karst organik
            for (int i = 0; i < Sinkholes.Length; i++)
            {
                float d = EvaluateSinkholeSdfWarped(i, warped);
                if (d < minSdf) minSdf = d;
            }

            // 3. Jurang terbuka memanjang berkelok (Ravine)
            for (int i = 0; i < Ravines.Length; i++)
            {
                float d = EvaluateRavineSdfWarped(i, warped);
                if (d < minSdf) minSdf = d;
            }

            return minSdf;
        }

        public static float SampleTerrainSurfaceWithOpeningLip(float wx, float wz, out float openSdf)
        {
            openSdf = EvaluateSurfaceOpeningSdf(wx, wz);
            float wy = SampleHeight(wx, wz);
            if (openSdf < 1.55f)
            {
                // Bibir tanah melengkung mulus masuk ke tebing batu SurfaceNets (tanpa patahan keras!)
                float tRoll = Mathf.Clamp01((1.55f - openSdf) / 2.75f);
                wy -= tRoll * tRoll * 3.15f;
            }
            return wy;
        }

        public static bool IsInsideCaveEntranceHole(float x, float z, float extraMargin = 0f)
        {
            return EvaluateSurfaceOpeningSdf(x, z) <= extraMargin;
        }

        public static float SampleVillageLakeNormDist(float x, float z)
        {
            float dx = x - (-62f);
            float dz = z;
            const float rx = 14.5f;
            const float rz = 34.0f;
            float ang = Mathf.Atan2(dz / rz, dx / rx);
            float mul = 1f
                      + 0.08f * Mathf.Sin(ang * 2f + 0.4f)
                      + 0.05f * Mathf.Cos(ang * 3f - 0.7f);
            float nx = dx / (rx * mul);
            float nz = dz / (rz * mul);
            return Mathf.Sqrt(nx * nx + nz * nz);
        }

        public static bool IsInsideNaturalLakeWater(float x, float z, float extraMargin = 1.5f)
        {
            if (SampleVillageLakeNormDist(x, z) <= 1.0f + extraMargin / 14.5f)
                return true;

            Vector2 p = new Vector2(x, z);
            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                float r = NaturalLakes[i].radius * 0.88f + extraMargin;
                if ((p - NaturalLakes[i].centerXZ).sqrMagnitude <= r * r)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Faktor kontur alam (0 = datar murni Y=0 untuk desa/jalan/hub, 1 = kontur bukit & gunung penuh).
        /// Transisi dibuat pas (22m - 28m) agar bukit langsung menjulang di sekeliling desa namun lerengnya tetap halus!
        /// </summary>
        public static float ComputeWildernessMask(float x, float z)
        {
            // 1. Cekungan Datar Desa Eldara (pas memeluk rumah terluar hingga lumbung barat -94m!)
            float villageMask = RectFlatMask(x, z, -94f, 78f, -60f, 58f, 22f);
            if (villageMask <= 0.0001f) return 0f;

            // 2. Koridor Jalan Raya & Altar Utara (0, 75): bahu rata 8.5m, lereng lembah mulus 26m
            float roadDist = Mathf.Min(Mathf.Abs(x), Mathf.Abs(z));
            for (int i = 0; i < NorthBendSegments.Length; i++)
            {
                roadDist = Mathf.Min(roadDist, DistPointToSegment(new Vector2(x, z), NorthBendSegments[i][0], NorthBendSegments[i][1]));
            }
            float roadMask = Smooth01((roadDist - 8.5f) / 26f);
            float altarMask = CircleFlatMask(x, z, 0f, 75f, 9.5f, 15f);

            // 3. Empat Hub Zona Ekspansi Menengah
            float midHubMask = 1f;
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -28f, 28f, 154f, 208f, 22f));     // Desa Gunung Utara
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -26f, 26f, -206f, -154f, 22f));   // Kemah Rawa Selatan
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -176f, -142f, -62f, 62f, 22f));   // Desa Nelayan Barat
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, 154f, 182f, -30f, 30f, 20f));     // Pos Tambang Timur

            // 4. Empat Landmark Mega Ekspansi + Kawasan Jungle Biome (350, 350)
            float megaHubMask = 1f;
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 0f, 380f, 42f, 26f));         // Kuil Es Utara
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 0f, -380f, 36f, 24f));        // Hutan Peri Selatan
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, -380f, 0f, 56f, 24f));        // Kuil Laut Barat
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 380f, 0f, 42f, 24f));         // Ngarai Api Timur
            megaHubMask = Mathf.Min(megaHubMask, RectFlatMask(x, z, 215f, 485f, 215f, 485f, 26f));  // Jungle Biome Portal Area

            return villageMask * roadMask * altarMask * midHubMask * megaHubMask;
        }

        /// <summary>
        /// Ketinggian permukaan 3D halus ala Minecraft:
        /// Menggabungkan perbukitan fBm alami + Puncak Gunung Pembingkai Lembah sehingga bukit & gunung
        /// terlihat tinggi menjulang di atas pepohonan, mulus tanpa kotak, dan bebas celah sempit di jalan!
        /// </summary>
        public static float SampleHeight(float x, float z)
        {
            // Cekungan Danau Desa Eldara (-62, 0) berdasar dalam -5.60m (lereng pantai halus lalu cekungan dalam)
            float villageLakeD = SampleVillageLakeNormDist(x, z);
            if (villageLakeD < 1.12f)
            {
                float t = Mathf.Clamp01((1.12f - villageLakeD) / 1.12f);
                return Mathf.Lerp(-0.008f, -VillageLakeMaxDepth, Smooth01(Mathf.Clamp01(t * 1.18f)));
            }

            float mask = ComputeWildernessMask(x, z);
            if (mask <= 0.0001f) return -0.008f;

            float n1 = Mathf.PerlinNoise(1000f + x * 0.0042f, 2000f + z * 0.0042f) * 2f - 1f;
            float n2 = Mathf.PerlinNoise(3100f + x * 0.0105f, 4200f + z * 0.0105f) * 2f - 1f;
            float n3 = Mathf.PerlinNoise(5300f + x * 0.0230f, 6400f + z * 0.0230f) * 2f - 1f;
            float fbm = n1 * 0.58f + n2 * 0.29f + n3 * 0.13f;

            float rRaw = 1f - Mathf.Abs(Mathf.PerlinNoise(7500f + x * 0.0052f, 8600f + z * 0.0052f) * 2f - 1f);
            float softRidge = Smooth01(rRaw);

            // Cegah puncak gunung raksasa muncul tepat di atas garis jalan (|x|<35 atau |z|<35) agar tidak terjadi belahan V sempit!
            float roadAxisClear = Smooth01((Mathf.Min(Mathf.Abs(x), Mathf.Abs(z)) - 14f) / 34f);

            float northWeight = Smooth01((z - 80f) / 115f);
            float southWeight = Smooth01((-z - 80f) / 115f);
            float eastWeight  = Smooth01((x - 82f) / 115f);
            float westWeight  = Smooth01((-x - 82f) / 115f);

            // 1. Perbukitan Hijau Mengelilingi Desa (+6m s.d. +24m — lebih tinggi dari pohon sehingga konturnya jelas terlihat!)
            float rollingHills = (Mathf.Max(0f, fbm + 0.45f) * 16f + softRidge * 9f);

            // 2. Pegunungan Salju & Taiga Utara (+18m s.d. +52m, mengapit lembah jalan utara)
            float northMountains = (softRidge * 32f + Mathf.Max(0f, fbm) * 14f + 8f) * northWeight * Mathf.Lerp(0.30f, 1.0f, roadAxisClear);

            // 3. Gumuk Pasir Gurun & Savanna Tenggara (+6m s.d. +19m)
            float desertMask = eastWeight * southWeight;
            float duneWave = Mathf.Sin(x * 0.042f + n2 * 2.2f) * 0.5f + 0.5f;
            float desertDunes = (duneWave * 9f + (fbm * 0.5f + 0.5f) * 7.5f) * desertMask;

            // 4. Dataran Tinggi Badlands / Mesa di Timur (+12m s.d. +38m)
            float badlandsMask = Smooth01((x - 165f) / 85f) * (1f - 0.65f * Mathf.Max(northWeight, southWeight));
            float softMesa = (softRidge * 24f + SmoothTerrace(fbm * 0.5f + 0.5f, 3.5f) * 14f) * badlandsMask * Mathf.Lerp(0.35f, 1.0f, roadAxisClear);

            // 5. Cekungan Rawa Selatan & Bukit Hutan Birch Barat (+8m s.d. +26m)
            float swampMask = southWeight * (1f - 0.8f * Mathf.Max(eastWeight, westWeight));
            float westForestHills = (softRidge * 15f + (fbm * 0.5f + 0.5f) * 11f) * westWeight * (1f - 0.45f * northWeight);

            float rawH = rollingHills * (1f - 0.55f * swampMask - 0.35f * desertMask)
                       + northMountains
                       + desertDunes
                       + softMesa
                       + westForestHills
                       - swampMask * 1.1f;

            // 6. Tambahkan Puncak Bukit & Gunung Ikonik (berpadu organik dengan Perlin noise agar bentuknya alami berlekuk, bukan kerucut polos!)
            Vector2 pos2 = new Vector2(x, z);
            float peakContribution = 0f;
            for (int p = 0; p < ScenicPeaks.Length; p++)
            {
                var pk = ScenicPeaks[p];
                float d = Vector2.Distance(pos2, pk.center);
                if (d < pk.radius)
                {
                    float falloff = 1f - Smooth01(d / pk.radius);
                    // Variasi punggung bukit alami pada tubuh gunung
                    float detailMod = 0.82f + 0.32f * (n2 * 0.5f + 0.5f) + 0.14f * n3;
                    peakContribution = Mathf.Max(peakContribution, pk.height * falloff * detailMod);
                }
            }
            rawH = Mathf.Max(rawH, peakContribution + rollingHills * 0.25f);

            // 7. Barisan Pegunungan Cakrawala di Tepi Dunia
            float edgeDist = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float rimFactor = Smooth01((edgeDist - 430f) / 60f);
            rawH += rimFactor * (24f + softRidge * 26f);

            float h = Mathf.Lerp(-0.008f, rawH, mask);

            // 8. Bukit Batu Alami Tempat 3 Mulut Gua Berada (transisi halus tanpa tebing potong / kawah!)
            for (int i = 0; i < CaveEntrances.Length; i++)
            {
                var ce = CaveEntrances[i];
                Vector2 rel = pos2 - ce.entranceXZ;
                float forwardProj = Vector2.Dot(rel, ce.inwardDirXZ);
                Vector2 sideVec = new Vector2(-ce.inwardDirXZ.y, ce.inwardDirXZ.x);
                float lateral = Mathf.Abs(Vector2.Dot(rel, sideVec));

                // Ratakan pelan-pelan area mulut gua (forwardProj -18m .. +7.5m, lateral 0..14m)
                // memakai Smooth01 di kedua sumbu agar tepi lubang tidak pernah setinggi 13m dan bebas celah langit!
                float fwdMask  = 1f - Smooth01((forwardProj - 1.5f) / 9.5f);
                float backMask = Smooth01((forwardProj - (-22.0f)) / 10.0f);
                float latMask  = 1f - Smooth01((lateral - 5.5f) / 11.5f);
                float plazaFlatten = fwdMask * backMask * latMask;
                if (plazaFlatten > 0.001f)
                {
                    h = Mathf.Lerp(h, -0.008f, plazaFlatten);
                }

                // Bukit gundukan di atas & belakang mulut gua (naik halus mulai forwardProj > 3.0m)
                Vector2 hillPeak = ce.entranceXZ + ce.inwardDirXZ * 18f;
                float dHill = Vector2.Distance(pos2, hillPeak);
                if (dHill < 36f)
                {
                    float mound = 1f - Smooth01(dHill / 36f);
                    float frontClear = Smooth01((forwardProj - 3.0f) / 14f);
                    h = Mathf.Max(h, mound * frontClear * 12.5f);
                }
            }

            // 9. Cekungan Danau & Oasis Alami
            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                var lk = NaturalLakes[i];
                float d = Vector2.Distance(pos2, lk.centerXZ);
                if (d < lk.radius * 1.45f)
                {
                    float lakeBlend = 1f - Smooth01(d / (lk.radius * 1.35f));
                    float bowl = -lk.bedDepth * Mathf.Cos(Mathf.Clamp01(d / lk.radius) * Mathf.PI * 0.5f);
                    if (d > lk.radius) bowl = Mathf.Lerp(0f, h, Smooth01((d - lk.radius) / (lk.radius * 0.45f)));
                    h = Mathf.Lerp(h, bowl, lakeBlend);
                }
            }

            return h;
        }

        public static BiomeKind ClassifyBiome(float x, float z)
        {
            if (IsInsideFlatVillageCore(x, z)) return BiomeKind.Plains;
            float n = (Mathf.PerlinNoise(9100f + x * 0.005f, 9400f + z * 0.005f) - 0.5f) * 42f;

            if (z + n > 105f) return BiomeKind.TaigaSnow;
            if (x + n > 175f && Mathf.Abs(z) < 120f) return BiomeKind.BadlandsMesa;
            if (x + n > 95f && z - n < -90f) return BiomeKind.DesertSavanna;
            if (z - n < -115f && Mathf.Abs(x) < 140f) return BiomeKind.SwampWetland;
            if (x - n < -95f) return BiomeKind.BirchForest;
            return BiomeKind.Plains;
        }

        public static Color SampleBiomeVertexColor(float x, float z, float y, out float nonGrassFactor)
        {
            float patch = Mathf.PerlinNoise(2200f + x * 0.015f, 3300f + z * 0.015f);

            Color villageGrassTint = Color.Lerp(new Color(0.73f, 0.89f, 0.59f), new Color(0.79f, 0.93f, 0.65f), patch);
            Color birchGrassTint   = Color.Lerp(new Color(0.64f, 0.88f, 0.58f), new Color(0.74f, 0.94f, 0.66f), patch);
            Color taigaGrassTint   = Color.Lerp(new Color(0.52f, 0.74f, 0.54f), new Color(0.62f, 0.82f, 0.62f), patch);
            Color swampGrassTint   = Color.Lerp(new Color(0.48f, 0.62f, 0.40f), new Color(0.58f, 0.70f, 0.45f), patch);
            Color savannaTint      = Color.Lerp(new Color(0.88f, 0.84f, 0.50f), new Color(0.94f, 0.88f, 0.56f), patch);

            Color snowWhite    = new Color(0.93f, 0.97f, 1.00f);
            Color desertSand   = Color.Lerp(new Color(0.84f, 0.73f, 0.46f), new Color(0.90f, 0.80f, 0.53f), patch);
            Color mesaTerracot = Color.Lerp(new Color(0.70f, 0.36f, 0.21f), new Color(0.80f, 0.50f, 0.27f), Mathf.Sin(y * 0.55f) * 0.5f + 0.5f);
            Color lakeSand     = new Color(0.76f, 0.69f, 0.49f);

            float warp = (Mathf.PerlinNoise(9100f + x * 0.006f, 9400f + z * 0.006f) - 0.5f) * 38f;
            float wNorth = Smooth01((z + warp - 85f) / 85f);
            float wSouth = Smooth01((-z - warp - 90f) / 85f);
            float wEast  = Smooth01((x + warp - 90f) / 85f);
            float wWest  = Smooth01((-x - warp - 90f) / 85f);

            Color col = villageGrassTint;
            nonGrassFactor = 0f;

            col = Color.Lerp(col, birchGrassTint, wWest * 0.85f);

            float wSwamp = wSouth * (1f - 0.85f * wEast) * (1f - 0.5f * wWest);
            col = Color.Lerp(col, swampGrassTint, wSwamp * 0.85f);

            col = Color.Lerp(col, taigaGrassTint, wNorth * 0.85f);

            float wDesert = wEast * wSouth;
            if (wDesert > 0.001f)
            {
                float deepSand = Smooth01((x - 105f + (-z - 105f)) / 80f);
                col = Color.Lerp(col, savannaTint, wDesert * (1f - deepSand));
                col = Color.Lerp(col, desertSand, wDesert * deepSand);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wDesert * deepSand);
            }

            float wMesa = Smooth01((x + warp - 170f) / 75f) * (1f - 0.7f * Mathf.Max(wNorth, wSouth));
            if (wMesa > 0.001f)
            {
                col = Color.Lerp(col, mesaTerracot, wMesa);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wMesa * 0.95f);
            }

            float ashNearVolcano = 1f - Smooth01((Vector2.Distance(new Vector2(x, z), new Vector2(380f, 0f)) - 30f) / 55f);
            if (ashNearVolcano > 0.001f)
            {
                col = Color.Lerp(col, new Color(0.26f, 0.23f, 0.22f), ashNearVolcano * 0.9f);
                nonGrassFactor = Mathf.Max(nonGrassFactor, ashNearVolcano * 0.95f);
            }

            float snowNearTemple = 1f - Smooth01((Vector2.Distance(new Vector2(x, z), new Vector2(0f, 380f)) - 45f) / 70f);
            float altSnow = wNorth * Smooth01((y - 24f) / 12f);
            float snowMask = Mathf.Max(snowNearTemple, altSnow);
            if (snowMask > 0.001f)
            {
                col = Color.Lerp(col, snowWhite, snowMask);
                nonGrassFactor = Mathf.Max(nonGrassFactor, snowMask);
            }

            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(x, z), NaturalLakes[i].centerXZ);
                float shore = 1f - Smooth01((d - NaturalLakes[i].radius * 0.85f) / 8.0f);
                if (shore > 0.001f)
                {
                    float deepT = 1f - Smooth01((d - NaturalLakes[i].radius * 0.25f) / (NaturalLakes[i].radius * 0.55f));
                    Color deepNatCol = new Color(0.15f, 0.23f, 0.22f);
                    Color natBedCol = Color.Lerp(lakeSand, deepNatCol, deepT * 0.85f);
                    col = Color.Lerp(col, natBedCol, shore * 0.94f);
                    nonGrassFactor = Mathf.Max(nonGrassFactor, shore * 0.94f);
                }
            }

            float rockAlpha = 0f;
            float openSdf = EvaluateSurfaceOpeningSdf(x, z);
            if (openSdf < 4.5f)
            {
                rockAlpha = Mathf.Max(rockAlpha, 1f - Smooth01((openSdf + 0.2f) / 4.7f));
            }
            for (int i = 0; i < CaveEntrances.Length; i++)
            {
                float dc = Vector2.Distance(new Vector2(x, z), CaveEntrances[i].entranceXZ);
                if (dc < 14f)
                {
                    rockAlpha = Mathf.Max(rockAlpha, (1f - Smooth01((dc - 4.5f) / 9.5f)) * 0.92f);
                }
            }

            float villagePure = 1f - RectFlatMask(x, z, -74f, 78f, -60f, 58f, 22f);
            if (villagePure > 0.001f)
            {
                col = Color.Lerp(col, villageGrassTint, villagePure);
                nonGrassFactor *= (1f - villagePure);
            }

            // Warna tepi pasir halus -> kerikil sungai -> dasar danau dalam biru-lumut (-62, 0)
            float vLakeD = SampleVillageLakeNormDist(x, z);
            if (vLakeD < 1.18f)
            {
                float shoreMask = Smooth01((1.18f - vLakeD) / 0.28f);
                Color midGravelCol = new Color(0.42f, 0.44f, 0.36f);
                Color deepBedCol   = new Color(0.14f, 0.22f, 0.22f);
                float midT  = Smooth01((0.96f - vLakeD) / 0.30f);
                float deepT = Smooth01((0.68f - vLakeD) / 0.38f);
                Color bedTint = Color.Lerp(lakeSand, midGravelCol, midT);
                bedTint = Color.Lerp(bedTint, deepBedCol, deepT);
                col = Color.Lerp(col, bedTint, shoreMask);
                nonGrassFactor = Mathf.Max(nonGrassFactor, shoreMask * 0.95f);
            }

            col.a = rockAlpha;
            return col;
        }

        public static Vector3 SampleNormal(float x, float z)
        {
            const float eps = 1.25f;
            float hL = SampleHeight(x - eps, z);
            float hR = SampleHeight(x + eps, z);
            float hD = SampleHeight(x, z - eps);
            float hU = SampleHeight(x, z + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        /// <summary>
        /// Mengembalikan tinggi permukaan segitiga mesh TerrainChunk_X_Z yang persis di titik (x, z)
        /// sehingga pohon, akar, semak, rumput, dan bunga tidak pernah mengambang akibat selisih lengkungan antar vertex 2.5m.
        /// </summary>
        public static float SampleMeshSurfaceHeight(float x, float z)
        {
            SampleMeshSurface(x, z, out float meshY, out _);
            return meshY;
        }

        /// <summary>
        /// Mengembalikan tinggi tepat segitiga mesh terrain beserta normal kemiringan lereng di (x, z).
        /// </summary>
        public static void SampleMeshSurface(float x, float z, out float meshY, out Vector3 meshNormal)
        {
            const float step = (WorldHalfSize * 2f) / (ChunksPerAxis * QuadsPerChunk); // 2.5m
            const int totalQuads = ChunksPerAxis * QuadsPerChunk;

            float gx = (x + WorldHalfSize) / step;
            float gz = (z + WorldHalfSize) / step;

            int ix = Mathf.Clamp(Mathf.FloorToInt(gx), 0, totalQuads - 1);
            int iz = Mathf.Clamp(Mathf.FloorToInt(gz), 0, totalQuads - 1);

            float u = Mathf.Clamp01(gx - ix);
            float v = Mathf.Clamp01(gz - iz);

            float x0 = -WorldHalfSize + ix * step;
            float z0 = -WorldHalfSize + iz * step;
            float x1 = x0 + step;
            float z1 = z0 + step;

            float h00 = SampleHeight(x0, z0);
            float h11 = SampleHeight(x1, z1);

            Vector3 triNormal;
            if (u <= v)
            {
                // Segitiga kiri-atas (v00, v01, v11)
                float h01 = SampleHeight(x0, z1);
                meshY = h00 + u * (h11 - h01) + v * (h01 - h00);
                Vector3 e1 = new Vector3(0f, h01 - h00, step);
                Vector3 e2 = new Vector3(step, h11 - h00, step);
                triNormal = Vector3.Cross(e1, e2).normalized;
            }
            else
            {
                // Segitiga kanan-bawah (v00, v11, v10)
                float h10 = SampleHeight(x1, z0);
                meshY = h00 + u * (h10 - h00) + v * (h11 - h10);
                Vector3 e1 = new Vector3(step, h11 - h00, step);
                Vector3 e2 = new Vector3(step, h10 - h00, 0f);
                triNormal = Vector3.Cross(e1, e2).normalized;
            }

            if (triNormal.y < 0f) triNormal = -triNormal;
            Vector3 smoothNormal = SampleNormal(x, z);
            meshNormal = (triNormal * 0.6f + smoothNormal * 0.4f).normalized;
        }

        /// <summary>
        /// Mengukur penurunan elevasi lereng di sekitar lingkaran tapak objek (berguna untuk membenamkan pangkal akar/batu di lereng curam).
        /// </summary>
        public static float ComputeFootprintSlopeDrop(float x, float z, float radius)
        {
            if (radius <= 0.01f) return 0f;
            float centerY = SampleMeshSurfaceHeight(x, z);
            float minY = centerY;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.PI * 0.25f);
                float sampleY = SampleMeshSurfaceHeight(x + Mathf.Cos(ang) * radius, z + Mathf.Sin(ang) * radius);
                if (sampleY < minY) minY = sampleY;
            }
            return Mathf.Max(0f, centerY - minY);
        }

        public static GameObject BuildSmoothWorldTerrain(Material terrainMat, Material waterMat)
        {
            var oldRoot = GameObject.Find(TerrainRootName);
            while (oldRoot != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(oldRoot);
                else UnityEngine.Object.DestroyImmediate(oldRoot);
                oldRoot = GameObject.Find(TerrainRootName);
            }

            var root = new GameObject(TerrainRootName);
            root.transform.position = Vector3.zero;

            float totalSize = WorldHalfSize * 2f;
            float chunkSpan = totalSize / ChunksPerAxis;
            float step = chunkSpan / QuadsPerChunk;

            for (int cz = 0; cz < ChunksPerAxis; cz++)
            {
                for (int cx = 0; cx < ChunksPerAxis; cx++)
                {
                    float startX = -WorldHalfSize + cx * chunkSpan;
                    float startZ = -WorldHalfSize + cz * chunkSpan;

                    Mesh chunkMesh = BuildSingleTerrainChunkMesh(cx, cz, startX, startZ, step, QuadsPerChunk);

                    var chunkGo = new GameObject($"TerrainChunk_{cx}_{cz}");
                    chunkGo.transform.SetParent(root.transform, false);
                    chunkGo.transform.position = Vector3.zero;
                    chunkGo.isStatic = true;

                    var mf = chunkGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = chunkMesh;

                    var mr = chunkGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = terrainMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;

                    var mc = chunkGo.AddComponent<MeshCollider>();
                    mc.sharedMesh = chunkMesh;
                }
            }

            BuildNaturalLakesVisuals(waterMat);
            return root;
        }

        private static Mesh BuildSingleTerrainChunkMesh(int cx, int cz, float startX, float startZ, float step, int quads)
        {
            int vertsPerLine = quads + 1;
            int vertCount = vertsPerLine * vertsPerLine;

            var verts  = new List<Vector3>(vertCount + 128);
            var norms  = new List<Vector3>(vertCount + 128);
            var uvs    = new List<Vector2>(vertCount + 128);
            var uv2s   = new List<Vector2>(vertCount + 128);
            var colors = new List<Color>(vertCount + 128);
            var sdfs   = new float[vertCount];
            var tris   = new List<int>(quads * quads * 6);

            void AppendSurfaceVertex(float wx, float wz, out float openSdf)
            {
                float wy = SampleTerrainSurfaceWithOpeningLip(wx, wz, out openSdf);

                Vector3 n;
                if (openSdf < 2.2f)
                {
                    const float neps = 0.35f;
                    float hL = SampleTerrainSurfaceWithOpeningLip(wx - neps, wz, out _);
                    float hR = SampleTerrainSurfaceWithOpeningLip(wx + neps, wz, out _);
                    float hD = SampleTerrainSurfaceWithOpeningLip(wx, wz - neps, out _);
                    float hU = SampleTerrainSurfaceWithOpeningLip(wx, wz + neps, out _);
                    n = new Vector3(hL - hR, 2f * neps, hD - hU).normalized;
                }
                else
                {
                    n = SampleNormal(wx, wz);
                }

                Color col = SampleBiomeVertexColor(wx, wz, wy, out float nonGrass);
                if (openSdf < 0.75f)
                {
                    float lipRock = Smooth01((0.75f - openSdf) / 1.35f);
                    col.a = Mathf.Max(col.a, lipRock);
                }

                verts.Add(new Vector3(wx, wy, wz));
                norms.Add(n);
                uvs.Add(new Vector2(wx * 0.07f, wz * 0.07f));
                uv2s.Add(new Vector2(nonGrass, 0f));
                colors.Add(col);
            }

            for (int iz = 0; iz < vertsPerLine; iz++)
            {
                float wz = startZ + iz * step;
                for (int ix = 0; ix < vertsPerLine; ix++)
                {
                    float wx = startX + ix * step;
                    AppendSurfaceVertex(wx, wz, out float openSdf);
                    sdfs[iz * vertsPerLine + ix] = openSdf;
                }
            }

            // Cache vertex tengah sisi (menjamin 100% tanpa T-junction di semua tingkat subdivisi & batas chunk!)
            var edgeMidCache = new Dictionary<long, (int idx, float sdf)>();
            (int idx, float sdf) GetOrAddEdgeMid(int a, int b)
            {
                int lo = a < b ? a : b;
                int hi = a < b ? b : a;
                long key = ((long)lo << 32) | (uint)hi;
                if (edgeMidCache.TryGetValue(key, out var cached)) return cached;

                Vector3 va = verts[a];
                Vector3 vb = verts[b];
                float mx = (va.x + vb.x) * 0.5f;
                float mz = (va.z + vb.z) * 0.5f;
                int newIdx = verts.Count;
                AppendSurfaceVertex(mx, mz, out float midSdf);
                var entry = (newIdx, midSdf);
                edgeMidCache[key] = entry;
                return entry;
            }

            void TryEmitTriIfOutside(int a, int b, int c, float sa, float sb, float sc)
            {
                if (sa < -0.95f && sb < -0.95f && sc < -0.95f) return;
                if ((sa + sb + sc) * 0.3333333f < -0.82f) return;
                tris.Add(a);
                tris.Add(b);
                tris.Add(c);
            }

            void PushSubdividedEdge(List<int> rIdx, List<float> rSdf, int a, int b, float sa, float sb, int depth)
            {
                float edgeMin = Mathf.Min(sa, sb);
                bool split = (depth == 0 && edgeMin < 4.4f) || (depth == 1 && edgeMin < 2.0f);
                if (split)
                {
                    var mid = GetOrAddEdgeMid(a, b);
                    PushSubdividedEdge(rIdx, rSdf, a, mid.idx, sa, mid.sdf, depth + 1);
                    rIdx.Add(mid.idx);
                    rSdf.Add(mid.sdf);
                    PushSubdividedEdge(rIdx, rSdf, mid.idx, b, mid.sdf, sb, depth + 1);
                }
            }

            var ringIdx = new List<int>(16);
            var ringSdf = new List<float>(16);

            void EmitAdaptiveQuad(int v00, int v10, int v01, int v11, float s00, float s10, float s01, float s11, int depth)
            {
                float maxS = Mathf.Max(Mathf.Max(s00, s10), Mathf.Max(s01, s11));
                float minS = Mathf.Min(Mathf.Min(s00, s10), Mathf.Min(s01, s11));

                // Seluruh sel di dalam rongga jurang/goa/sinkhole -> kosongkan agar terbuka mulus ke gua
                if (maxS < -1.15f) return;

                // Pecah rekursif 2 tingkat (2.5m -> 1.25m -> 0.625m) tepat di sepanjang bibir bukaan!
                bool shouldSubdivide = (depth == 0 && minS < 4.4f) || (depth == 1 && minS < 2.0f);
                if (shouldSubdivide)
                {
                    var mL = GetOrAddEdgeMid(v00, v01);
                    var mR = GetOrAddEdgeMid(v10, v11);
                    var mB = GetOrAddEdgeMid(v00, v10);
                    var mT = GetOrAddEdgeMid(v01, v11);

                    float cxW = (verts[v00].x + verts[v11].x) * 0.5f;
                    float czW = (verts[v00].z + verts[v11].z) * 0.5f;
                    int vMid = verts.Count;
                    AppendSurfaceVertex(cxW, czW, out float sMid);

                    EmitAdaptiveQuad(v00, mB.idx, mL.idx, vMid, s00, mB.sdf, mL.sdf, sMid, depth + 1);
                    EmitAdaptiveQuad(mB.idx, v10, vMid, mR.idx, mB.sdf, s10, sMid, mR.sdf, depth + 1);
                    EmitAdaptiveQuad(mL.idx, vMid, v01, mT.idx, mL.sdf, sMid, s01, mT.sdf, depth + 1);
                    EmitAdaptiveQuad(vMid, mR.idx, mT.idx, v11, sMid, mR.sdf, mT.sdf, s11, depth + 1);
                    return;
                }

                // Cek apakah salah satu sisi berbatasan dengan tetangga yang lebih halus (transisi tanpa T-junction)
                bool anyEdgeSplit = (depth == 0 && minS < 7.2f) || (depth == 1 && minS < 4.0f);
                if (!anyEdgeSplit)
                {
                    TryEmitTriIfOutside(v00, v01, v11, s00, s01, s11);
                    TryEmitTriIfOutside(v00, v11, v10, s00, s11, s10);
                    return;
                }

                ringIdx.Clear();
                ringSdf.Clear();

                ringIdx.Add(v00); ringSdf.Add(s00);
                PushSubdividedEdge(ringIdx, ringSdf, v00, v01, s00, s01, depth);
                ringIdx.Add(v01); ringSdf.Add(s01);
                PushSubdividedEdge(ringIdx, ringSdf, v01, v11, s01, s11, depth);
                ringIdx.Add(v11); ringSdf.Add(s11);
                PushSubdividedEdge(ringIdx, ringSdf, v11, v10, s11, s10, depth);
                ringIdx.Add(v10); ringSdf.Add(s10);
                PushSubdividedEdge(ringIdx, ringSdf, v10, v00, s10, s00, depth);

                if (ringIdx.Count == 4)
                {
                    TryEmitTriIfOutside(v00, v01, v11, s00, s01, s11);
                    TryEmitTriIfOutside(v00, v11, v10, s00, s11, s10);
                    return;
                }

                float fmx = (verts[v00].x + verts[v11].x) * 0.5f;
                float fmz = (verts[v00].z + verts[v11].z) * 0.5f;
                int vCenter = verts.Count;
                AppendSurfaceVertex(fmx, fmz, out float sCenter);

                int count = ringIdx.Count;
                for (int k = 0; k < count; k++)
                {
                    int next = (k + 1) % count;
                    TryEmitTriIfOutside(vCenter, ringIdx[k], ringIdx[next], sCenter, ringSdf[k], ringSdf[next]);
                }
            }

            for (int iz = 0; iz < quads; iz++)
            {
                for (int ix = 0; ix < quads; ix++)
                {
                    int v00 = iz * vertsPerLine + ix;
                    int v10 = v00 + 1;
                    int v01 = (iz + 1) * vertsPerLine + ix;
                    int v11 = v01 + 1;

                    float s00 = sdfs[v00];
                    float s10 = sdfs[v10];
                    float s01 = sdfs[v01];
                    float s11 = sdfs[v11];

                    // Quad normal jauh di luar lubang (jalur cepat)
                    if (s00 >= 7.2f && s10 >= 7.2f && s01 >= 7.2f && s11 >= 7.2f)
                    {
                        tris.Add(v00); tris.Add(v01); tris.Add(v11);
                        tris.Add(v00); tris.Add(v11); tris.Add(v10);
                        continue;
                    }

                    EmitAdaptiveQuad(v00, v10, v01, v11, s00, s10, s01, s11, depth: 0);
                }
            }

            var mesh = new Mesh
            {
                name = $"SmoothTerrain_{cx}_{cz}"
            };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv2s);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildNaturalLakesVisuals(Material waterMat)
        {
            var oldLakes = GameObject.Find(LakesRootName);
            while (oldLakes != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(oldLakes);
                else UnityEngine.Object.DestroyImmediate(oldLakes);
                oldLakes = GameObject.Find(LakesRootName);
            }

            var lakesRoot = new GameObject(LakesRootName);
            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                var lk = NaturalLakes[i];
                var disc = CreateSmoothWaterDiscMesh($"WaterDisc_{lk.name}", lk.radius * 1.06f, 48);
                var go = new GameObject(lk.name);
                go.transform.SetParent(lakesRoot.transform, false);
                go.transform.position = new Vector3(lk.centerXZ.x, lk.waterY, lk.centerXZ.y);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = disc;

                var mr = go.AddComponent<MeshRenderer>();
                if (waterMat != null) mr.sharedMaterial = waterMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;

                // Rumpun Lilypad & Teratai 3D realistis menghiasi tiap danau alami
                for (int c = 0; c < 6; c++)
                {
                    float a = (c / 6f) * Mathf.PI * 2f + i * 0.7f;
                    float r = lk.radius * (0.42f + (c % 3) * 0.14f);
                    RealisticLotusBuilder.SpawnLotusCluster(
                        go.transform,
                        new Vector3(Mathf.Cos(a) * r, 0.038f, Mathf.Sin(a) * r),
                        seed: 9100 + i * 131 + c * 29,
                        padCount: 3 + (c % 3),
                        bloomCount: 1 + (c % 2),
                        scaleMul: 1.0f + (c % 2) * 0.2f,
                        name: $"NaturalLotusCluster_{c + 1}");
                }

                // Kawanan ikan sungai realistis (Salmon, Kod, Trout) di dalam tiap danau alami yang dalam
                var natFishGroup = new GameObject("NaturalLake_Fish_School");
                natFishGroup.transform.SetParent(go.transform, false);
                RiverFishBuilder.SpawnLakeFishSchools(
                    lakeRoot: go.transform,
                    fishGroup: natFishGroup.transform,
                    boundHalfX: lk.radius * 0.68f,
                    boundHalfZ: lk.radius * 0.68f,
                    waterSurfaceLocalY: 0f,
                    maxLakeDepth: lk.bedDepth,
                    totalFishCount: 10,
                    isVillageLake: false,
                    seed: 6500 + i * 97);
            }
        }

        private static Mesh CreateSmoothWaterDiscMesh(string name, float radius, int segments)
        {
            const int rings = 14;
            int vertCount = 1 + rings * segments;
            int triCount  = segments + (rings - 1) * segments * 2;

            var mesh  = new Mesh { name = name };
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs   = new Vector2[vertCount];
            var uv1s  = new Vector2[vertCount]; // x = shoreFactor (0 dalam -> 1 tepi)
            var tris  = new int[triCount * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            uvs[0]   = new Vector2(0.5f, 0.5f);
            uv1s[0]  = Vector2.zero;

            for (int r = 1; r <= rings; r++)
            {
                float fr = r / (float)rings;
                float rr = radius * fr;
                float tShore = Mathf.Clamp01((fr - 0.62f) / 0.38f);
                float shoreFactor = tShore * tShore * (3f - 2f * tShore);

                int ringOffset = 1 + (r - 1) * segments;
                for (int s = 0; s < segments; s++)
                {
                    float ang = (s / (float)segments) * Mathf.PI * 2f;
                    float c = Mathf.Cos(ang);
                    float sn = Mathf.Sin(ang);

                    int idx = ringOffset + s;
                    verts[idx] = new Vector3(c * rr, 0f, sn * rr);
                    norms[idx] = Vector3.up;
                    uvs[idx]   = new Vector2(0.5f + c * 0.5f * fr, 0.5f + sn * 0.5f * fr);
                    uv1s[idx]  = new Vector2(shoreFactor, 0f);
                }
            }

            int ti = 0;
            for (int s = 0; s < segments; s++)
            {
                int next = (s + 1) % segments;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }

            for (int r = 1; r < rings; r++)
            {
                int innerOffset = 1 + (r - 1) * segments;
                int outerOffset = 1 + r * segments;
                for (int s = 0; s < segments; s++)
                {
                    int next = (s + 1) % segments;
                    int i00 = innerOffset + s;
                    int i01 = innerOffset + next;
                    int i10 = outerOffset + s;
                    int i11 = outerOffset + next;

                    tris[ti++] = i00;
                    tris[ti++] = i01;
                    tris[ti++] = i11;

                    tris[ti++] = i00;
                    tris[ti++] = i11;
                    tris[ti++] = i10;
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv1s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(new Vector3(1.0f, 1.0f, 1.0f));
            mesh.bounds = b;
            return mesh;
        }

        private static float RectFlatMask(float x, float z, float minX, float maxX, float minZ, float maxZ, float feather)
        {
            float dx = 0f;
            if (x < minX) dx = minX - x;
            else if (x > maxX) dx = x - maxX;

            float dz = 0f;
            if (z < minZ) dz = minZ - z;
            else if (z > maxZ) dz = z - maxZ;

            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return Smooth01(d / Mathf.Max(1f, feather));
        }

        private static float CircleFlatMask(float x, float z, float cx, float cz, float flatRadius, float feather)
        {
            float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
            return Smooth01((d - flatRadius) / Mathf.Max(1f, feather));
        }

        private static float DistPointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static float SmoothTerrace(float v, float steps)
        {
            float scaled = v * steps;
            float fl = Mathf.Floor(scaled);
            float fr = scaled - fl;
            return (fl + Smooth01(fr)) / steps;
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
