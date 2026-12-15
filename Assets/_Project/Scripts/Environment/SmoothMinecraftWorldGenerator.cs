using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eldara
{
    /// <summary>
    /// Generator Dunia Terbuka Skala Besar (2100m x 2100m) 3D Halus &amp; HD (100% Tanpa Kotak / Non-Voxel).
    /// - Inti Desa Eldara, Danau Desa, jalan utama, dan hub tetap rata dan nyaman dilalui.
    /// - Terdiri eksklusif dari 5 bioma utama yang berpadu mulus organik:
    ///   1. Pale Garden (Barat Daya &amp; Selatan)
    ///   2. Desert (Timur &amp; Tenggara)
    ///   3. Ocean (Pantai Pasir &amp; Laut Karang Barat)
    ///   4. Jungle (Hutan Rimba &amp; Bambu Timur Laut)
    ///   5. Cherry Grove (Dataran &amp; Bukit Sakura Utara / Barat Laut)
    /// </summary>
    public static class SmoothMinecraftWorldGenerator
    {
        public const string TerrainRootName = "--- MINECRAFT SMOOTH TERRAIN ---";
        public const string LakesRootName   = "--- MINECRAFT NATURAL LAKES ---";
        public const float WorldHalfSize       = 900f;  // 1800m x 1800m (luas & sangat cepat dimuat!)
        public const int   ChunksPerAxis       = 12;    // 12x12 = 144 chunk @ 150m x 150m
        public const int   QuadsPerChunk       = 36;    // Mesh halus ringan (~197k verts total, 4x lebih cepat load!)
        public const float VillageLakeCenterX  = -62f;
        public const float VillageLakeCenterZ  = 0f;
        public const float VillageLakeRadiusX  = 14.5f;
        public const float VillageLakeRadiusZ  = 34.0f;
        public const float VillageLakeMaxDepth = 9.50f;
        public const float OceanSeaLevel       = -0.55f;

        private struct OffshoreIsletSpec
        {
            public Vector2 centerXZ;
            public float radius;
            public float peakHeight;
        }

        private static readonly OffshoreIsletSpec[] OffshoreIslets = new OffshoreIsletSpec[]
        {
            new OffshoreIsletSpec { centerXZ = new Vector2(-495f,  -75f), radius = 44f, peakHeight = 4.2f },
            new OffshoreIsletSpec { centerXZ = new Vector2(-665f,  135f), radius = 52f, peakHeight = 5.6f },
        };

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
            public int walkableRampEnd;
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
            public int linkedCaveIndex;
        }

        public static readonly CaveEntranceSpec[] CaveEntrances = new CaveEntranceSpec[0];
        public static readonly RavineSpec[]       Ravines       = new RavineSpec[0];
        public static readonly SinkholeSpec[]     Sinkholes     = new SinkholeSpec[0];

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
            new NaturalLakeSpec { name = "Lake_CherryGrove_Inner", centerXZ = new Vector2(-175f,  210f), radius = 24f,  waterY = -0.55f, bedDepth = 6.5f },
            new NaturalLakeSpec { name = "Lake_CherryGrove_High",  centerXZ = new Vector2(-390f,  460f), radius = 28f,  waterY = 12.2f,  bedDepth = 5.8f },
            new NaturalLakeSpec { name = "Oasis_Desert_Inner",     centerXZ = new Vector2( 220f, -210f), radius = 30f,  waterY = 11.0f,  bedDepth = 4.6f },
            new NaturalLakeSpec { name = "Oasis_Desert_West",      centerXZ = new Vector2( 130f, -370f), radius = 28f,  waterY = 10.0f,  bedDepth = 4.4f },
            new NaturalLakeSpec { name = "Oasis_Desert_East",      centerXZ = new Vector2( 630f, -215f), radius = 31f,  waterY = 12.0f,  bedDepth = 4.8f },
            new NaturalLakeSpec { name = "Oasis_Desert_Deep",      centerXZ = new Vector2( 560f, -490f), radius = 36f,  waterY = 12.5f,  bedDepth = 5.2f },
            new NaturalLakeSpec { name = "Oasis_Desert_South",     centerXZ = new Vector2( 310f, -645f), radius = 32f,  waterY = 11.5f,  bedDepth = 4.8f },
            new NaturalLakeSpec { name = "Lagoon_Jungle_NE",       centerXZ = new Vector2( 460f,  460f), radius = 28f,  waterY = -0.55f, bedDepth = 6.8f },
            new NaturalLakeSpec { name = "Swamp_Goblin_Moat",      centerXZ = new Vector2(-360f, -578f), radius = 20f,  waterY =  4.2f,  bedDepth = 3.2f },
            new NaturalLakeSpec { name = "Swamp_Goblin_West",      centerXZ = new Vector2(-470f, -630f), radius = 24f,  waterY =  3.8f,  bedDepth = 3.6f },
            new NaturalLakeSpec { name = "Swamp_Goblin_East",      centerXZ = new Vector2(-245f, -700f), radius = 25f,  waterY =  4.0f,  bedDepth = 3.6f },
        };

        private struct LandmarkPeak
        {
            public Vector2 center;
            public float radius;
            public float height;
        }

        private static readonly LandmarkPeak[] ScenicPeaks = new LandmarkPeak[]
        {
            // Bukit & Teras Sakura (Cherry Grove — Utara & Barat Laut)
            new LandmarkPeak { center = new Vector2( -95f,  175f), radius = 75f,  height = 24f },
            new LandmarkPeak { center = new Vector2(  85f,  185f), radius = 78f,  height = 26f },
            new LandmarkPeak { center = new Vector2(-350f,  440f), radius = 155f, height = 28f },
            new LandmarkPeak { center = new Vector2(-150f,  610f), radius = 145f, height = 40f },
            new LandmarkPeak { center = new Vector2(-540f,  630f), radius = 150f, height = 36f },

            // Pegunungan Rimba Tropis (Jungle — Timur Laut)
            new LandmarkPeak { center = new Vector2( 260f,  280f), radius = 85f,  height = 28f },
            new LandmarkPeak { center = new Vector2( 560f,  430f), radius = 140f, height = 42f },
            new LandmarkPeak { center = new Vector2( 660f,  650f), radius = 160f, height = 48f },
            new LandmarkPeak { center = new Vector2( 310f,  660f), radius = 135f, height = 38f },

            // Gumuk & Puncak Pasir Gurun (Desert — Timur & Tenggara)
            new LandmarkPeak { center = new Vector2( 245f, -155f), radius = 76f,  height = 24f },
            new LandmarkPeak { center = new Vector2( 510f, -170f), radius = 135f, height = 30f },
            new LandmarkPeak { center = new Vector2( 670f, -340f), radius = 145f, height = 34f },
            new LandmarkPeak { center = new Vector2( 640f, -640f), radius = 155f, height = 38f },
            new LandmarkPeak { center = new Vector2( 340f, -600f), radius = 130f, height = 26f },

            // Punggungan Bukit Pale Garden (Barat Daya & Selatan)
            new LandmarkPeak { center = new Vector2( -85f, -185f), radius = 75f,  height = 22f },
            new LandmarkPeak { center = new Vector2(-280f, -390f), radius = 130f, height = 28f },
            new LandmarkPeak { center = new Vector2(-540f, -440f), radius = 145f, height = 36f },
            new LandmarkPeak { center = new Vector2(-220f, -650f), radius = 140f, height = 34f },
        };

        private static readonly Vector2[][] NorthBendSegments = new Vector2[][]
        {
            new[] { new Vector2( 4.2f, 36f), new Vector2(14f,  46f) },
            new[] { new Vector2(14f,  46f),  new Vector2(14f,  88f) },
            new[] { new Vector2(14f,  88f),  new Vector2( 0f, 105f) },
        };

        public enum BiomeKind
        {
            Plains,        // Inti Desa Eldara saja
            PaleGarden,    // Barat Daya & Selatan
            Desert,        // Timur & Tenggara
            Ocean,         // Pantai & Laut Barat
            Jungle,        // Timur Laut
            CherryGrove,    // Utara & Barat Laut
            GoblinBiome,    // Rawa & Benteng Goblin (Selatan Jauh / Barat Daya Jauh)
            RockyMountains  // Pegunungan Bebatuan & Goa Bawah Tanah Raksasa (Timur Jauh)
        }

        public static string GetBiomeDisplayName(BiomeKind biome) => biome switch
        {
            BiomeKind.Plains         => "Desa Eldara (Plains)",
            BiomeKind.PaleGarden     => "Taman Pucat (Pale Garden)",
            BiomeKind.Desert         => "Gurun Pasir (Desert)",
            BiomeKind.Ocean          => "Samudra & Pantai Karang (Ocean)",
            BiomeKind.Jungle         => "Hutan Rimba & Bambu (Jungle)",
            BiomeKind.CherryGrove    => "Hutan Sakura (Cherry Grove)",
            BiomeKind.GoblinBiome    => "Rawa & Benteng Goblin (Goblin Biome)",
            BiomeKind.RockyMountains => "Pegunungan Bebatuan (Rocky Mountains)",
            _                        => "Alam Eldara"
        };

        public static string GetBiomeDisplayNameAt(float x, float z) => GetBiomeDisplayName(ClassifyBiome(x, z));

        public static bool IsInsideFlatVillageCore(float x, float z)
        {
            return x >= -94f && x <= 78f && z >= -60f && z <= 60f;
        }

        public static Vector2 WarpOpeningXZ(float x, float z)
        {
            float n1x = (Mathf.PerlinNoise(4100f + x * 0.085f, 5200f + z * 0.085f) - 0.5f) * 2.4f;
            float n1z = (Mathf.PerlinNoise(6300f + x * 0.085f, 7400f + z * 0.085f) - 0.5f) * 2.4f;
            return new Vector2(x + n1x, z + n1z);
        }

        public static float EvaluateSinkholeSdf(int sinkIndex, float x, float z) => 999f;
        public static float EvaluateRavineSdf(int ravineIndex, float x, float z) => 999f;
        public static float EvaluateSurfaceOpeningSdf(float x, float z) => 999f;

        public static float SampleTerrainSurfaceWithOpeningLip(float wx, float wz, out float openSdf)
        {
            openSdf = 999f;
            return SampleHeight(wx, wz);
        }

        public static bool IsInsideCaveEntranceHole(float x, float z, float extraMargin = 0f) => false;

        public static float SampleVillageLakeNormDist(float x, float z)
        {
            float dx = x - VillageLakeCenterX;
            float dz = z - VillageLakeCenterZ;
            float ang = Mathf.Atan2(dz / VillageLakeRadiusZ, dx / VillageLakeRadiusX);
            float mul = 1f
                      + 0.08f * Mathf.Sin(ang * 2f + 0.4f)
                      + 0.05f * Mathf.Cos(ang * 3f - 0.7f);
            float nx = dx / (VillageLakeRadiusX * mul);
            float nz = dz / (VillageLakeRadiusZ * mul);
            return Mathf.Sqrt(nx * nx + nz * nz);
        }

        public static float EvaluateVillageLakeHeight(float x, float z, float villageLakeD)
        {
            if (villageLakeD >= 1.08f) return -0.008f;

            float r = Mathf.Clamp01(villageLakeD / 1.08f);
            float bowl = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(r, 2.65f)), 0.54f);
            float rimSmooth = Smooth01((1f - r) / 0.12f);
            float shaped = bowl * Mathf.Lerp(0.18f, 1f, rimSmooth);
            float organic = (Mathf.Sin(x * 0.22f + z * 0.16f) * 0.16f + Mathf.Cos(x * 0.14f - z * 0.19f) * 0.12f)
                          * Mathf.Sin(r * Mathf.PI) * rimSmooth;
            float y = Mathf.Lerp(-0.008f, -VillageLakeMaxDepth, shaped) + organic;
            return Mathf.Clamp(y, -VillageLakeMaxDepth - 0.20f, -0.008f);
        }

        /// <summary>
        /// Garis pantai organik Samudra Barat (teluk &amp; tanjung alami membentang luas di sisi barat Desa Eldara).
        /// Di sebelah barat nilai X ini permukaan menurun mulus menjadi perairan dangkal karang &amp; samudra luas terbuka.
        /// </summary>
        public static float GetOceanCoastlineX(float z)
        {
            float bayCurve = Mathf.Sin(z * 0.0095f + 0.4f) * 28f
                           + Mathf.Cos(z * 0.022f - 0.7f) * 14f
                           + (Mathf.PerlinNoise(8200f + z * 0.0075f, 9300f) - 0.5f) * 34f;
            float zSpread = 0f;
            if (z > 240f)  zSpread = Smooth01((z - 240f) / 250f) * 185f;
            if (z < -220f) zSpread = Smooth01((-220f - z) / 250f) * 195f;
            return Mathf.Min(-225f, -262f + bayCurve - zSpread);
        }

        public static float GetOceanZWindow(float z)
        {
            return Smooth01((z + 490f) / 145f) * (1f - Smooth01((z - 455f) / 145f));
        }

        public static bool IsInsideOceanWater(float x, float z, float extraMargin = 0f)
        {
            float zWin = GetOceanZWindow(z);
            if (zWin < 0.12f) return false;
            float coastX = GetOceanCoastlineX(z);
            if (x > coastX + extraMargin) return false;
            return SampleHeight(x, z) < OceanSeaLevel + 0.12f + extraMargin * 0.08f;
        }

        public static bool IsInsideNaturalLakeWater(float x, float z, float extraMargin = 1.5f)
        {
            if (SampleVillageLakeNormDist(x, z) <= 1.0f + extraMargin / 14.5f)
                return true;

            if (IsInsideOceanWater(x, z, extraMargin))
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

        public static float ComputeWildernessMask(float x, float z)
        {
            float villageMask = RectFlatMask(x, z, -94f, 78f, -60f, 58f, 22f);
            if (villageMask <= 0.0001f) return 0f;

            float roadDist = Mathf.Min(Mathf.Abs(x), Mathf.Abs(z));
            for (int i = 0; i < NorthBendSegments.Length; i++)
            {
                roadDist = Mathf.Min(roadDist, DistPointToSegment(new Vector2(x, z), NorthBendSegments[i][0], NorthBendSegments[i][1]));
            }
            float innerRoadCap = 1f - Smooth01((Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - 430f) / 60f);
            // Hentikan jalan poros barat tepat sebelum bibir pantai Samudra Barat agar tidak membentuk jembatan tanah di tengah laut!
            float westBeachRoadStop = 1f - Smooth01((GetOceanCoastlineX(z) + 28f - x) / 36f) * GetOceanZWindow(z);
            float roadMask = Mathf.Lerp(1f, Smooth01((roadDist - 8.5f) / 26f), innerRoadCap * westBeachRoadStop);
            float altarMask = CircleFlatMask(x, z, 0f, 75f, 9.5f, 15f);

            float midHubMask = 1f;
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -28f, 28f, 154f, 208f, 22f));
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -26f, 26f, -206f, -154f, 22f));
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -176f, -142f, -62f, 62f, 22f));
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, 154f, 182f, -30f, 30f, 20f));

            float megaHubMask = 1f;
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 0f, 380f, 42f, 26f));
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 0f, -380f, 36f, 24f));
            // Catatan: bekas hub barat (-380, 0) dihapus agar Samudra Barat 100% terbuka luas tanpa daratan datar palsu
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 380f, 0f, 42f, 24f));
            megaHubMask = Mathf.Min(megaHubMask, RectFlatMask(x, z, 198f, 502f, 198f, 502f, 28f));

            return villageMask * roadMask * altarMask * midHubMask * megaHubMask;
        }

        public static float SampleHeight(float x, float z)
        {
            float villageLakeD = SampleVillageLakeNormDist(x, z);
            if (villageLakeD < 1.08f)
            {
                return EvaluateVillageLakeHeight(x, z, villageLakeD);
            }

            float mask = ComputeWildernessMask(x, z);
            if (mask <= 0.0001f) return -0.008f;

            float n1 = Mathf.PerlinNoise(1000f + x * 0.0036f, 2000f + z * 0.0036f) * 2f - 1f;
            float n2 = Mathf.PerlinNoise(3100f + x * 0.0095f, 4200f + z * 0.0095f) * 2f - 1f;
            float n3 = Mathf.PerlinNoise(5300f + x * 0.0220f, 6400f + z * 0.0220f) * 2f - 1f;
            float fbm = n1 * 0.58f + n2 * 0.29f + n3 * 0.13f;

            float rRaw = 1f - Mathf.Abs(Mathf.PerlinNoise(7500f + x * 0.0046f, 8600f + z * 0.0046f) * 2f - 1f);
            float softRidge = Smooth01(rRaw);

            float eastWeight  = Smooth01((x - 85f) / 110f);
            float westWeight  = Smooth01((-x - 105f) / 110f);
            float northWeight = Smooth01((z - 80f) / 110f);
            float southWeight = Smooth01((-z - 80f) / 110f);

            // 1. Perbukitan Hijau / Cherry Grove / Jungle / Pale Garden bergelombang halus
            float rollingHills = Mathf.Max(0f, fbm + 0.45f) * 14f + softRidge * 11f;

            // 2. Pegunungan Rimba (Timur Laut) & Teras Sakura (Utara & Barat Laut)
            float northHills = (softRidge * 20f + Mathf.Max(0f, fbm) * 12f) * northWeight;

            // 3. Gumuk Pasir Gurun Barchan Berpunggung Alami (padang pasir diperluas ke barat & selatan, dimulai di selatan batas baru Jungle!)
            float desertEastWeight = Smooth01((x - 10f) / 96f);
            float desertMask = desertEastWeight * Smooth01((-85f - z) / 135f);
            float warpDune = Mathf.PerlinNoise(6100f + x * 0.008f, 7200f + z * 0.008f) * 3.8f;
            float ridgeA   = 1f - Mathf.Abs(Mathf.Sin(x * 0.022f + z * 0.015f + warpDune));
            float ridgeB   = 1f - Mathf.Abs(Mathf.Sin(x * 0.013f - z * 0.026f + n1 * 2.6f));
            float barchan  = Mathf.Pow(ridgeA, 1.45f) * 12.5f + Mathf.Pow(ridgeB, 1.6f) * 6.5f;
            float desertDunes = (barchan + (fbm * 0.5f + 0.5f) * 6.5f) * desertMask;

            // 4. Lembah & Punggung Pale Garden (Barat Daya & Selatan)
            float paleMask = southWeight * (1f - 0.85f * eastWeight);
            float paleHills = (softRidge * 16f + (fbm * 0.5f + 0.5f) * 10f) * paleMask;

            // 5. Kumpulkan seluruh kontur daratan (bukit, Cherry Terrace, puncak ikonik, & bingkai tepi) DAHULU
            //    SEBELUM melandaikan & memahat palung Samudra Barat agar dasar laut benar-benar di bawah muka air (-0.55m s.d. -13.5m)!
            float oceanZWin     = GetOceanZWindow(z);
            float coastX        = GetOceanCoastlineX(z);
            float coastDist     = coastX - x; // < 0 di daratan pantai, 0 di bibir air, > 0 ke arah samudra luas!
            float beachFlatten  = Smooth01((coastDist + 72f) / 88f) * oceanZWin;
            float openSeaMask   = Smooth01((coastDist + 2f) / 42f) * oceanZWin;
            float deepSeaT      = Smooth01(Mathf.Max(0f, coastDist) / 140f) * oceanZWin;

            float landH = rollingHills * (1f - 0.40f * desertMask)
                        + northHills
                        + desertDunes
                        + paleHills;

            Vector2 pos2 = new Vector2(x, z);

            // Dataran Tinggi Cherry Grove Terrace di (-390, 460)
            float cherryD = Vector2.Distance(pos2, new Vector2(-390f, 460f));
            if (cherryD < 180f)
            {
                float cBlend = 1f - Smooth01((cherryD - 65f) / 115f);
                float cPlateau = 13.0f + fbm * 3.8f;
                landH = Mathf.Lerp(landH, cPlateau, cBlend * 0.72f);
            }

            // Lembah Benteng & Kampung Rawa Goblin di (-360, -660): dataran rawa rata terapit tebing curam alami!
            float goblinD = Vector2.Distance(pos2, new Vector2(-360f, -660f));
            if (goblinD < 125f)
            {
                float gBlend = 1f - Smooth01((goblinD - 58f) / 67f);
                float gFloor = 4.65f + fbm * 0.45f;
                landH = Mathf.Lerp(landH, gFloor, gBlend);
            }

            // Puncak Bukit Ikonik
            float peakContribution = 0f;
            for (int p = 0; p < ScenicPeaks.Length; p++)
            {
                var pk = ScenicPeaks[p];
                float d = Vector2.Distance(pos2, pk.center);
                if (d < pk.radius)
                {
                    float falloff = 1f - Smooth01(d / pk.radius);
                    float detailMod = 0.82f + 0.32f * (n2 * 0.5f + 0.5f) + 0.14f * n3;
                    peakContribution = Mathf.Max(peakContribution, pk.height * falloff * detailMod);
                }
            }
            landH = Mathf.Max(landH, peakContribution + rollingHills * 0.22f);

            // Dunia tak terbatas (gaya Minecraft): tidak ada tembok gunung pembatas di tepi ±900m
            float edgeDist = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            bool isOutsideCore = edgeDist > WorldHalfSize - 24f;
            float infiniteOuterBlend = Smooth01((edgeDist - (WorldHalfSize - 60f)) / 60f);

            // 6. Pahat Pantai Pasir Landai -> Terumbu Karang Dangkal -> Palung Samudra Dalam (-52.0m)
            float beachBerm   = Mathf.Lerp(2.35f, OceanSeaLevel + 0.12f, Smooth01((coastDist + 56f) / 56f))
                              + (fbm * 0.5f + 0.5f) * 0.70f * (1f - openSeaMask);
            float seabedRip   = (fbm * 1.65f + (softRidge - 0.5f) * 2.15f) * (0.35f + 0.85f * deepSeaT);
            float oceanFloorY = Mathf.Lerp(OceanSeaLevel - 1.15f, -52.0f, Mathf.Pow(deepSeaT, 0.65f)) + seabedRip;
            float coastalTarget = Mathf.Lerp(beachBerm, oceanFloorY, Smooth01((coastDist + 6f) / 18f));

            float rawH = Mathf.Lerp(landH, coastalTarget, beachFlatten);

            // Di luar wilayah inti (±900m), bentuk kontur dunia tak terbatas mengikuti bioma yang berulang
            if (isOutsideCore)
            {
                float infOceanN = Mathf.PerlinNoise(8110f + x * 0.0011f, 1930f + z * 0.0011f);
                float infTempN  = Mathf.PerlinNoise(4210f + x * 0.00145f, 7620f + z * 0.00145f);
                float infHills  = (fbm * 0.5f + 0.5f) * 16f + softRidge * 14f;
                float infH;
                if (infOceanN < 0.28f)
                {
                    float dT = Smooth01((0.28f - infOceanN) / 0.22f);
                    infH = Mathf.Lerp(OceanSeaLevel + 0.5f, -44.0f, Mathf.Pow(dT, 0.72f)) + fbm * 2.4f;
                }
                else if (infTempN > 0.58f)
                {
                    // Gurun / Rimba berbukit
                    infH = 4.5f + infHills * 0.92f;
                }
                else
                {
                    // Dataran / Sakura / Taman Pucat / Rawa
                    infH = 3.2f + infHills * 0.78f;
                }
                rawH = Mathf.Lerp(rawH, infH, infiniteOuterBlend);
            }

            // Pulau karang tropis kecil di tengah Samudra Barat agar cakrawala laut makin hidup
            if (openSeaMask > 0.25f)
            {
                for (int k = 0; k < OffshoreIslets.Length; k++)
                {
                    var isl = OffshoreIslets[k];
                    float id = Vector2.Distance(pos2, isl.centerXZ);
                    if (id < isl.radius * 1.65f)
                    {
                        float it = 1f - Smooth01(id / (isl.radius * 1.65f));
                        float dome = Mathf.Pow(it, 1.35f) * (isl.peakHeight + 16.5f) + (fbm * 0.6f) * it;
                        rawH = Mathf.Max(rawH, -16.2f + dome);
                    }
                }
            }

            float h = Mathf.Lerp(-0.008f, rawH, mask);

            // Cekungan Danau & Oasis Alami — bertepi pantai landai + lembah transisi lebar (100% bebas lubang kawah curam!)
            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                var lk = NaturalLakes[i];
                bool isOasis = lk.name.Contains("Oasis");
                float shoreApron = isOasis ? 17f : 9f;   // tepi pantai/teras datar hijau tepat di pinggir air
                float outerBlend = isOasis ? 44f : 26f;  // lereng lembah pasir halus menuju gumuk sekitar
                float totalR = lk.radius + shoreApron + outerBlend;

                float d = Vector2.Distance(pos2, lk.centerXZ);
                if (d >= totalR) continue;

                float shoreEdgeY = lk.waterY + 0.14f;
                float terraceY   = lk.waterY + (isOasis ? 1.35f : 1.05f);

                if (d <= lk.radius)
                {
                    // Dasar danau landai bertahap dari bibir air ke tengah (enak untuk jalan masuk & berenang!)
                    float rn = Mathf.Clamp01(d / lk.radius);
                    float depthShape = Mathf.Pow(Mathf.Max(0f, 1f - rn * rn), 0.90f);
                    float organicBed = Mathf.Sin(x * 0.18f + z * 0.14f) * 0.18f * (1f - rn);
                    h = shoreEdgeY - lk.bedDepth * depthShape + organicBed;
                }
                else if (d <= lk.radius + shoreApron)
                {
                    // Pantai landai & sabuk hijau Oasis untuk tempat berdiri Pohon Kurma & Unta minum
                    float st = Smooth01((d - lk.radius) / shoreApron);
                    float gentleRip = (fbm * 0.30f) * st;
                    h = Mathf.Lerp(shoreEdgeY, terraceY, st) + gentleRip;
                }
                else
                {
                    // Transisi lembah sangat lembut menuju gumuk pasir / bukit sekitar
                    float ot = Smooth01((d - (lk.radius + shoreApron)) / outerBlend);
                    float startY = terraceY + fbm * 0.30f;
                    h = Mathf.Lerp(startY, h, ot);
                }
            }

            return h;
        }

        public static BiomeKind ClassifyBiome(float x, float z)
        {
            if (IsInsideFlatVillageCore(x, z)) return BiomeKind.Plains;

            // Di luar wilayah inti ±900m: bioma berulang tak terbatas menggunakan multi-noise ala Minecraft!
            if (Mathf.Abs(x) > WorldHalfSize || Mathf.Abs(z) > WorldHalfSize)
            {
                float infOcean = Mathf.PerlinNoise(8110f + x * 0.0011f, 1930f + z * 0.0011f);
                if (infOcean < 0.30f) return BiomeKind.Ocean;

                float infTemp  = Mathf.PerlinNoise(4210f + x * 0.00145f, 7620f + z * 0.00145f);
                float infMoist = Mathf.PerlinNoise(3170f + x * 0.00145f, 5410f + z * 0.00145f);

                if (infTemp > 0.60f && infMoist < 0.44f) return BiomeKind.Desert;
                if (infTemp > 0.55f && infMoist >= 0.44f) return BiomeKind.Jungle;
                if (infTemp < 0.43f && infMoist >= 0.40f) return BiomeKind.CherryGrove;
                if (infTemp < 0.36f && infMoist < 0.40f)  return BiomeKind.PaleGarden;
                if (infTemp >= 0.36f && infTemp <= 0.44f && infMoist > 0.68f) return BiomeKind.GoblinBiome;
                return BiomeKind.Plains;
            }

            float warp = (Mathf.PerlinNoise(9100f + x * 0.0045f, 9400f + z * 0.0045f) - 0.5f) * 60f;
            float wx = x + warp;
            float wz = z - warp * 0.7f;

            // Zona Bioma Eksklusif mengelilingi Desa Eldara:
            // 1. Ocean (Pantai Pasir & Samudra Luas Barat — mengikuti garis pantai organik!)
            float coastX = GetOceanCoastlineX(z);
            if (x < coastX + 46f && GetOceanZWindow(z) > 0.28f)
                return BiomeKind.Ocean;

            // 1B. Pegunungan Bebatuan & Goa Raksasa (Timur Jauh sekitar pusat 580, 80)
            float mtnDx = (wx - 580f) / 185f;
            float mtnDz = (wz - 80f) / 175f;
            if (mtnDx * mtnDx + mtnDz * mtnDz <= 1.0f)
                return BiomeKind.RockyMountains;

            // 2. Jungle (Timur Laut — digeser ke timur agar Bioma Cherry Grove di Utara & Barat Laut jauh lebih luas!)
            float jungleWestEdge = Mathf.Lerp(95f, 45f, Smooth01((wz - 95f) / 160f));
            if (wx > jungleWestEdge && wz > -95f)
                return BiomeKind.Jungle;

            // 3. Desert (Tenggara, Timur Selatan & Tengah Selatan — padang pasir luas!)
            if (wx > 16f && wz <= -95f)
                return BiomeKind.Desert;

            // 4. Goblin Biome (Rawa & Benteng Goblin — Selatan Jauh & Barat Daya Jauh!)
            if (wz <= -470f && wx <= 22f)
                return BiomeKind.GoblinBiome;

            // 5. Pale Garden (Barat Daya & Selatan Tengah)
            if (wz < -78f)
                return BiomeKind.PaleGarden;

            // 5. Cherry Grove (Utara, Utara-Tengah & Barat Laut — diperluas!)
            if (wz > 68f || wx < -95f)
                return BiomeKind.CherryGrove;

            return BiomeKind.Plains;
        }

        public static Color SampleBiomeVertexColor(float x, float z, float y, out float nonGrassFactor)
        {
            return SampleBiomeVertexColor(x, z, y, out nonGrassFactor, out _);
        }

        public static Color SampleBiomeVertexColor(float x, float z, float y, out float nonGrassFactor, out float surfaceMatType)
        {
            float patch = Mathf.PerlinNoise(2200f + x * 0.015f, 3300f + z * 0.015f);

            Color villageGrassTint = Color.Lerp(new Color(0.73f, 0.89f, 0.59f), new Color(0.79f, 0.93f, 0.65f), patch);
            Color cherryGrassTint  = Color.Lerp(new Color(0.68f, 0.88f, 0.58f), new Color(0.95f, 0.70f, 0.82f), Mathf.SmoothStep(0.32f, 0.84f, patch));
            Color jungleGrassTint  = Color.Lerp(new Color(0.36f, 0.78f, 0.30f), new Color(0.50f, 0.88f, 0.40f), patch);
            Color paleGardenTint   = Color.Lerp(new Color(0.50f, 0.54f, 0.52f), new Color(0.64f, 0.66f, 0.63f), patch);
            Color goblinBogTint    = Color.Lerp(new Color(0.18f, 0.28f, 0.17f), new Color(0.28f, 0.38f, 0.22f), patch);
            Color desertSand       = Color.Lerp(new Color(0.86f, 0.75f, 0.48f), new Color(0.94f, 0.84f, 0.56f), patch);
            Color coastSand        = Color.Lerp(new Color(0.84f, 0.78f, 0.56f), new Color(0.90f, 0.84f, 0.64f), patch);
            Color oceanBed         = new Color(0.16f, 0.30f, 0.32f);
            Color lakeSand         = new Color(0.76f, 0.69f, 0.49f);

            float warp = (Mathf.PerlinNoise(9100f + x * 0.005f, 9400f + z * 0.005f) - 0.5f) * 56f;
            float wx = x + warp;
            float wz = z - warp * 0.7f;

            // Bobot halus tiap bioma (100% menyatu organik, tanpa garis patah)
            float jWestCol = Mathf.Lerp(2f, -142f, Smooth01((wz - 95f) / 150f));
            float wJungle = Smooth01((wx - jWestCol) / 88f) * Smooth01((wz + 108f) / 92f);
            float wDesert = Smooth01((wx - 8f) / 90f) * (1f - Smooth01((wz + 98f) / 90f));
            float wGoblin = Smooth01((-wz - 435f) / 76f) * (1f - wDesert);
            float wPale   = Smooth01((-wz - 55f) / 95f) * (1f - wDesert) * (1f - wGoblin) * (1f - wJungle);
            float coastXForCol = GetOceanCoastlineX(z);
            float wOcean  = Smooth01((coastXForCol + 58f - x) / 68f) * GetOceanZWindow(z);
            float wCherry = Mathf.Max(Smooth01((wz - 55f) / 95f), Smooth01((-wx - 85f) / 95f)) * (1f - wJungle) * (1f - wOcean * 0.92f);

            Color col = villageGrassTint;
            nonGrassFactor = 0f;
            surfaceMatType = 0f;

            if (wCherry > 0.001f)
            {
                col = Color.Lerp(col, cherryGrassTint, wCherry);
            }
            if (wJungle > 0.001f)
            {
                col = Color.Lerp(col, jungleGrassTint, wJungle);
            }
            if (wPale > 0.001f)
            {
                col = Color.Lerp(col, paleGardenTint, wPale);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wPale * 0.62f);
                surfaceMatType = Mathf.Lerp(surfaceMatType, 1.0f, wPale * 0.8f);
            }
            if (wGoblin > 0.001f)
            {
                // Tanah rawa gambut gelap, lumut zamrud keruh & bebatuan kelam khas markas Goblin
                float mudPatch = Mathf.PerlinNoise(6400f + x * 0.025f, 7100f + z * 0.025f);
                Color bogColor = Color.Lerp(goblinBogTint, new Color(0.14f, 0.17f, 0.14f), Smooth01((mudPatch - 0.52f) / 0.35f));
                col = Color.Lerp(col, bogColor, wGoblin);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wGoblin * 0.72f);
                surfaceMatType = Mathf.Lerp(surfaceMatType, 0.65f, wGoblin * 0.75f);
            }
            if (wDesert > 0.001f)
            {
                col = Color.Lerp(col, desertSand, wDesert);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wDesert * 0.96f);
                surfaceMatType = Mathf.Lerp(surfaceMatType, 0.25f, wDesert);
            }
            if (wOcean > 0.001f)
            {
                Color dryBeachSand = Color.Lerp(new Color(0.93f, 0.86f, 0.66f), new Color(0.87f, 0.79f, 0.58f), patch);
                Color wetShoreSand = new Color(0.74f, 0.66f, 0.46f);
                Color reefTurqBed  = new Color(0.28f, 0.58f, 0.56f);
                float wetT  = Smooth01((OceanSeaLevel + 0.55f - y) / 1.15f);
                float reefT = Smooth01((OceanSeaLevel - 1.2f - y) / 6.0f);
                float deepT = Smooth01((OceanSeaLevel - 8.5f - y) / 16.0f);
                Color sandOrBed = Color.Lerp(dryBeachSand, wetShoreSand, wetT);
                sandOrBed = Color.Lerp(sandOrBed, reefTurqBed, reefT * 0.65f);
                sandOrBed = Color.Lerp(sandOrBed, oceanBed, deepT);
                col = Color.Lerp(col, sandOrBed, wOcean);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wOcean * 0.97f);
                surfaceMatType = Mathf.Lerp(surfaceMatType, 0.25f, wOcean);
            }

            // Danau Alami & Sabuk Hijau Oasis Gurun
            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(x, z), NaturalLakes[i].centerXZ);
                bool isOasis = NaturalLakes[i].name.Contains("Oasis");
                if (isOasis)
                {
                    // Sabuk rumput hijau segar mengelilingi pantai landai Oasis Gurun (radius + 1.5m s.d. radius + 20m)
                    float outerRing = 1f - Smooth01((d - (NaturalLakes[i].radius + 4.0f)) / 18.0f);
                    float innerCut  = Smooth01((d - (NaturalLakes[i].radius + 0.6f)) / 3.8f);
                    float oasisGrass = outerRing * innerCut;
                    if (oasisGrass > 0.001f)
                    {
                        Color oasisTint = Color.Lerp(new Color(0.36f, 0.72f, 0.29f), new Color(0.54f, 0.82f, 0.38f), patch);
                        col = Color.Lerp(col, oasisTint, oasisGrass * 0.90f);
                        nonGrassFactor = Mathf.Lerp(nonGrassFactor, 0.08f, oasisGrass * 0.85f);
                        surfaceMatType = Mathf.Lerp(surfaceMatType, 0.0f, oasisGrass * 0.85f);
                    }
                }
                float shore = 1f - Smooth01((d - (NaturalLakes[i].radius + 0.5f)) / 5.5f);
                if (shore > 0.001f)
                {
                    float deepT = 1f - Smooth01((d - NaturalLakes[i].radius * 0.20f) / (NaturalLakes[i].radius * 0.72f));
                    Color deepNatCol = isOasis ? new Color(0.16f, 0.44f, 0.44f) : new Color(0.14f, 0.24f, 0.24f);
                    Color natBedCol = Color.Lerp(lakeSand, deepNatCol, deepT * 0.82f);
                    col = Color.Lerp(col, natBedCol, shore * 0.92f);
                    nonGrassFactor = Mathf.Max(nonGrassFactor, shore * 0.92f);
                    surfaceMatType = Mathf.Lerp(surfaceMatType, 0.25f, shore * 0.7f);
                }
            }

            // Rumput murni untuk inti Desa Eldara
            float villagePure = 1f - RectFlatMask(x, z, -74f, 78f, -60f, 58f, 22f);
            if (villagePure > 0.001f)
            {
                col = Color.Lerp(col, villageGrassTint, villagePure);
                nonGrassFactor *= (1f - villagePure);
                surfaceMatType *= (1f - villagePure);
            }

            // Danau Desa Eldara (-62, 0)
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
                surfaceMatType = Mathf.Lerp(surfaceMatType, 0.25f, shoreMask);
            }

            col.a = 0f;
            return col;
        }

        public static Vector3 SampleNormal(float x, float z)
        {
            const float eps = 1.35f;
            float hL = SampleHeight(x - eps, z);
            float hR = SampleHeight(x + eps, z);
            float hD = SampleHeight(x, z - eps);
            float hU = SampleHeight(x, z + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        public static float SampleMeshSurfaceHeight(float x, float z)
        {
            SampleMeshSurface(x, z, out float meshY, out _);
            return meshY;
        }

        public static void SampleMeshSurface(float x, float z, out float meshY, out Vector3 meshNormal)
        {
            const float step = (WorldHalfSize * 2f) / (ChunksPerAxis * QuadsPerChunk);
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
                float h01 = SampleHeight(x0, z1);
                meshY = h00 + u * (h11 - h01) + v * (h01 - h00);
                Vector3 e1 = new Vector3(0f, h01 - h00, step);
                Vector3 e2 = new Vector3(step, h11 - h00, step);
                triNormal = Vector3.Cross(e1, e2).normalized;
            }
            else
            {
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

        public static GameObject BuildSmoothWorldTerrain(Material terrainMat, Material waterMat, Material oceanWaterMat = null)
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

            BuildNaturalLakesVisuals(waterMat, oceanWaterMat);
            return root;
        }

        /// <summary>
        /// Membangun ulang sebagian chunk terrain (mis. sisi Samudra Barat cx=0..4) tanpa menyentuh Desa maupun 4 bioma lainnya.
        /// Mengembalikan pasangan (nama mesh, Mesh baru) agar dapat disalin ke Mesh_MinecraftSmoothChunks.asset secara instan.
        /// </summary>
        public static List<(string meshName, Mesh mesh, GameObject chunkGo)> RebuildTerrainChunksRange(
            GameObject terrainRoot, Material terrainMat, int minCx, int maxCx, int minCz = 0, int maxCz = ChunksPerAxis - 1)
        {
            var rebuilt = new List<(string, Mesh, GameObject)>();
            if (terrainRoot == null) return rebuilt;

            float totalSize = WorldHalfSize * 2f;
            float chunkSpan = totalSize / ChunksPerAxis;
            float step = chunkSpan / QuadsPerChunk;

            minCx = Mathf.Clamp(minCx, 0, ChunksPerAxis - 1);
            maxCx = Mathf.Clamp(maxCx, minCx, ChunksPerAxis - 1);
            minCz = Mathf.Clamp(minCz, 0, ChunksPerAxis - 1);
            maxCz = Mathf.Clamp(maxCz, minCz, ChunksPerAxis - 1);

            for (int cz = minCz; cz <= maxCz; cz++)
            {
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    float startX = -WorldHalfSize + cx * chunkSpan;
                    float startZ = -WorldHalfSize + cz * chunkSpan;
                    Mesh newMesh = BuildSingleTerrainChunkMesh(cx, cz, startX, startZ, step, QuadsPerChunk);

                    string goName = $"TerrainChunk_{cx}_{cz}";
                    Transform existing = terrainRoot.transform.Find(goName);
                    GameObject chunkGo;
                    if (existing != null)
                    {
                        chunkGo = existing.gameObject;
                    }
                    else
                    {
                        chunkGo = new GameObject(goName);
                        chunkGo.transform.SetParent(terrainRoot.transform, false);
                        chunkGo.isStatic = true;
                    }

                    var mf = chunkGo.GetComponent<MeshFilter>() ?? chunkGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = newMesh;

                    var mr = chunkGo.GetComponent<MeshRenderer>() ?? chunkGo.AddComponent<MeshRenderer>();
                    if (terrainMat != null) mr.sharedMaterial = terrainMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;

                    var mc = chunkGo.GetComponent<MeshCollider>() ?? chunkGo.AddComponent<MeshCollider>();
                    mc.sharedMesh = newMesh;

                    rebuilt.Add((newMesh.name, newMesh, chunkGo));
                }
            }
            return rebuilt;
        }

        /// <summary>
        /// Memahat cekungan bawah tanah lokal pada chunk terrain yang berada di bawah Desert Temple
        /// agar ruang bawah tanah dan tangga dalamnya bebas dari tabrakan permukaan pasir.
        /// </summary>
        public static List<(string meshName, Mesh mesh, GameObject chunkGo)> CarveCryptPitInChunks(
            GameObject terrainRoot, Vector2 centerXZ, float pitFloorY, float innerRadius = 15f, float outerRadius = 23f)
        {
            var modified = new List<(string, Mesh, GameObject)>();
            if (terrainRoot == null) return modified;

            float totalSize = WorldHalfSize * 2f;
            float chunkSpan = totalSize / ChunksPerAxis;

            int minCx = Mathf.Clamp(Mathf.FloorToInt((centerXZ.x - outerRadius + WorldHalfSize) / chunkSpan), 0, ChunksPerAxis - 1);
            int maxCx = Mathf.Clamp(Mathf.FloorToInt((centerXZ.x + outerRadius + WorldHalfSize) / chunkSpan), 0, ChunksPerAxis - 1);
            int minCz = Mathf.Clamp(Mathf.FloorToInt((centerXZ.y - outerRadius + WorldHalfSize) / chunkSpan), 0, ChunksPerAxis - 1);
            int maxCz = Mathf.Clamp(Mathf.FloorToInt((centerXZ.y + outerRadius + WorldHalfSize) / chunkSpan), 0, ChunksPerAxis - 1);

            for (int cz = minCz; cz <= maxCz; cz++)
            {
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    string goName = $"TerrainChunk_{cx}_{cz}";
                    Transform ch = terrainRoot.transform.Find(goName);
                    if (ch == null) continue;

                    var mf = ch.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;

                    Mesh cloned = UnityEngine.Object.Instantiate(mf.sharedMesh);
                    cloned.name = mf.sharedMesh.name;
                    Vector3[] verts = cloned.vertices;
                    bool changed = false;

                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 v = verts[i];
                        float dist = Vector2.Distance(new Vector2(v.x, v.z), centerXZ);
                        if (dist >= outerRadius) continue;

                        float t = dist <= innerRadius ? 0f : Smooth01((dist - innerRadius) / Mathf.Max(0.1f, outerRadius - innerRadius));
                        float targetY = Mathf.Lerp(pitFloorY, v.y, t);
                        if (targetY < v.y)
                        {
                            v.y = targetY;
                            verts[i] = v;
                            changed = true;
                        }
                    }

                    if (!changed)
                    {
                        UnityEngine.Object.DestroyImmediate(cloned);
                        continue;
                    }

                    cloned.vertices = verts;
                    cloned.RecalculateNormals();
                    cloned.RecalculateBounds();
                    mf.sharedMesh = cloned;

                    var mc = ch.GetComponent<MeshCollider>();
                    if (mc != null)
                    {
                        mc.sharedMesh = null;
                        mc.sharedMesh = cloned;
                    }

                    modified.Add((cloned.name, cloned, ch.gameObject));
                }
            }

            return modified;
        }

        /// <summary>
        /// Membangun 1 mesh chunk terrain secara dinamis untuk wilayah dunia tak terbatas di luar ±900m.
        /// </summary>
        public static Mesh BuildInfiniteChunkMesh(float startX, float startZ, float chunkSpan, int quads, out float minY)
        {
            int vertsPerLine = quads + 1;
            int vertCount = vertsPerLine * vertsPerLine;
            float step = chunkSpan / quads;

            var verts  = new Vector3[vertCount];
            var norms  = new Vector3[vertCount];
            var uvs    = new Vector2[vertCount];
            var uv2s   = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris   = new int[quads * quads * 6];

            minY = float.MaxValue;
            int vi = 0;
            for (int iz = 0; iz <= quads; iz++)
            {
                float wz = startZ + iz * step;
                for (int ix = 0; ix <= quads; ix++)
                {
                    float wx = startX + ix * step;
                    float wy = SampleHeight(wx, wz);
                    if (wy < minY) minY = wy;

                    verts[vi]  = new Vector3(wx, wy, wz);
                    norms[vi]  = SampleNormal(wx, wz);
                    uvs[vi]    = new Vector2(wx * 0.07f, wz * 0.07f);
                    colors[vi] = SampleBiomeVertexColor(wx, wz, wy, out float nonGrass, out float matType);
                    uv2s[vi]   = new Vector2(nonGrass, matType);
                    vi++;
                }
            }

            int ti = 0;
            for (int iz = 0; iz < quads; iz++)
            {
                for (int ix = 0; ix < quads; ix++)
                {
                    int i00 = iz * vertsPerLine + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + vertsPerLine;
                    int i11 = i01 + 1;

                    tris[ti++] = i00; tris[ti++] = i01; tris[ti++] = i11;
                    tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i10;
                }
            }

            var mesh = new Mesh
            {
                name = $"InfiniteChunk_{Mathf.RoundToInt(startX)}_{Mathf.RoundToInt(startZ)}",
                indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.normals  = norms;
            mesh.uv       = uvs;
            mesh.uv2      = uv2s;
            mesh.colors   = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSingleTerrainChunkMesh(int cx, int cz, float startX, float startZ, float step, int quads)
        {
            int vertsPerLine = quads + 1;
            int vertCount = vertsPerLine * vertsPerLine;

            var verts  = new List<Vector3>(vertCount + 1024);
            var rawXZ  = new List<Vector2>(vertCount + 1024);
            var norms  = new List<Vector3>(vertCount + 1024);
            var uvs    = new List<Vector2>(vertCount + 1024);
            var uv2s   = new List<Vector2>(vertCount + 1024);
            var colors = new List<Color>(vertCount + 1024);
            var sdfs   = new float[vertCount];
            var tris   = new List<int>(quads * quads * 6);

            float ComputeSubdivMetric(float wx, float wz)
            {
                float ld = SampleVillageLakeNormDist(wx, wz);
                float lakeDistMeters = (ld - 1.16f) * VillageLakeRadiusX;
                return Mathf.Max(2.4f, lakeDistMeters);
            }

            void AppendSurfaceVertex(float wx, float wz)
            {
                float wy = SampleHeight(wx, wz);

                Vector3 n;
                float ld = SampleVillageLakeNormDist(wx, wz);
                if (ld < 1.16f)
                {
                    const float neps = 0.45f;
                    float hL = SampleHeight(wx - neps, wz);
                    float hR = SampleHeight(wx + neps, wz);
                    float hD = SampleHeight(wx, wz - neps);
                    float hU = SampleHeight(wx, wz + neps);
                    n = new Vector3(hL - hR, 2f * neps, hD - hU).normalized;
                }
                else
                {
                    n = SampleNormal(wx, wz);
                }

                Color col = SampleBiomeVertexColor(wx, wz, wy, out float nonGrass, out float matType);

                verts.Add(new Vector3(wx, wy, wz));
                rawXZ.Add(new Vector2(wx, wz));
                norms.Add(n);
                uvs.Add(new Vector2(wx * 0.07f, wz * 0.07f));
                uv2s.Add(new Vector2(nonGrass, matType));
                colors.Add(col);
            }

            for (int iz = 0; iz < vertsPerLine; iz++)
            {
                float wz = startZ + iz * step;
                for (int ix = 0; ix < vertsPerLine; ix++)
                {
                    float wx = startX + ix * step;
                    AppendSurfaceVertex(wx, wz);
                    sdfs[iz * vertsPerLine + ix] = ComputeSubdivMetric(wx, wz);
                }
            }

            var edgeMidCache = new Dictionary<long, (int idx, float sdf)>();
            (int idx, float sdf) GetOrAddEdgeMid(int a, int b)
            {
                int lo = a < b ? a : b;
                int hi = a < b ? b : a;
                long key = ((long)lo << 32) | (uint)hi;
                if (edgeMidCache.TryGetValue(key, out var cached)) return cached;

                Vector2 ra = rawXZ[a];
                Vector2 rb = rawXZ[b];
                float mx = (ra.x + rb.x) * 0.5f;
                float mz = (ra.y + rb.y) * 0.5f;
                int newIdx = verts.Count;
                AppendSurfaceVertex(mx, mz);
                var entry = (newIdx, ComputeSubdivMetric(mx, mz));
                edgeMidCache[key] = entry;
                return entry;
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
                float minS = Mathf.Min(Mathf.Min(s00, s10), Mathf.Min(s01, s11));
                bool shouldSubdivide = (depth == 0 && minS < 4.4f) || (depth == 1 && minS < 2.0f);
                if (shouldSubdivide)
                {
                    var mL = GetOrAddEdgeMid(v00, v01);
                    var mR = GetOrAddEdgeMid(v10, v11);
                    var mB = GetOrAddEdgeMid(v00, v10);
                    var mT = GetOrAddEdgeMid(v01, v11);

                    float cxW = (rawXZ[v00].x + rawXZ[v11].x) * 0.5f;
                    float czW = (rawXZ[v00].y + rawXZ[v11].y) * 0.5f;
                    int vMid = verts.Count;
                    AppendSurfaceVertex(cxW, czW);
                    float sMid = ComputeSubdivMetric(cxW, czW);

                    EmitAdaptiveQuad(v00, mB.idx, mL.idx, vMid, s00, mB.sdf, mL.sdf, sMid, depth + 1);
                    EmitAdaptiveQuad(mB.idx, v10, vMid, mR.idx, mB.sdf, s10, sMid, mR.sdf, depth + 1);
                    EmitAdaptiveQuad(mL.idx, vMid, v01, mT.idx, mL.sdf, sMid, s01, mT.sdf, depth + 1);
                    EmitAdaptiveQuad(vMid, mR.idx, mT.idx, v11, sMid, mR.sdf, mT.sdf, s11, depth + 1);
                    return;
                }

                bool anyEdgeSplit = (depth == 0 && minS < 7.2f) || (depth == 1 && minS < 4.0f);
                if (!anyEdgeSplit)
                {
                    tris.Add(v00); tris.Add(v01); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v10);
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
                    tris.Add(v00); tris.Add(v01); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v10);
                    return;
                }

                float fmx = (rawXZ[v00].x + rawXZ[v11].x) * 0.5f;
                float fmz = (rawXZ[v00].y + rawXZ[v11].y) * 0.5f;
                int vCenter = verts.Count;
                AppendSurfaceVertex(fmx, fmz);

                int count = ringIdx.Count;
                for (int k = 0; k < count; k++)
                {
                    int next = (k + 1) % count;
                    tris.Add(vCenter); tris.Add(ringIdx[k]); tris.Add(ringIdx[next]);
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

                    if (s00 >= 7.2f && s10 >= 7.2f && s01 >= 7.2f && s11 >= 7.2f)
                    {
                        tris.Add(v00); tris.Add(v01); tris.Add(v11);
                        tris.Add(v00); tris.Add(v11); tris.Add(v10);
                        continue;
                    }

                    EmitAdaptiveQuad(v00, v10, v01, v11, s00, s10, s01, s11, depth: 0);
                }
            }

            var mesh = new Mesh { name = $"SmoothTerrain_{cx}_{cz}" };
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

        public static GameObject BuildNaturalLakesVisuals(Material waterMat, Material oceanWaterMat = null)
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

                if (lk.radius < 80f)
                {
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

                    var natFishGroup = new GameObject("NaturalLake_Fish_School");
                    natFishGroup.transform.SetParent(go.transform, false);
                    RiverFishBuilder.SpawnLakeFishSchools(
                        lakeRoot: go.transform,
                        fishGroup: natFishGroup.transform,
                        boundHalfX: lk.radius * 0.65f,
                        boundHalfZ: lk.radius * 0.65f,
                        waterSurfaceLocalY: 0f,
                        maxLakeDepth: lk.bedDepth,
                        totalFishCount: 10,
                        isVillageLake: false,
                        seed: 6500 + i * 97);
                }
            }

            // Samudra Barat Terbuka Luas (Bukan piringan danau! Membentang dari garis pantai ke cakrawala barat tanpa batas!)
            Material seaMat = oceanWaterMat != null ? oceanWaterMat : waterMat;
            BuildOpenOceanSurface(lakesRoot.transform, seaMat);
            return lakesRoot;
        }

        private static void BuildOpenOceanSurface(Transform parent, Material seaMat)
        {
            // 1. Hamparan Laut Utama & Pantai Dangkal (X: -920m .. -195m, Z: -520m .. +490m)
            //    Setiap vertex menghitung kedalaman dasar laut asli sehingga busa ombak & warna toska kristal memeluk pantai & pulau!
            var mainSeaGo = new GameObject("Ocean_OpenSea_Main");
            mainSeaGo.transform.SetParent(parent, false);
            mainSeaGo.transform.position = new Vector3(0f, OceanSeaLevel, 0f);
            var mainMesh = CreateDepthAwareOceanMesh("WaterMesh_OceanOpenSea", -920f, -195f, -520f, 490f, 76, 76);
            mainSeaGo.AddComponent<MeshFilter>().sharedMesh = mainMesh;
            var mainMr = mainSeaGo.AddComponent<MeshRenderer>();
            if (seaMat != null) mainMr.sharedMaterial = seaMat;
            mainMr.shadowCastingMode = ShadowCastingMode.Off;
            mainMr.receiveShadows = true;

            // 2. Cakrawala Samudra Tak Berujung di luar batas barat (X: -2850m .. -918m, Z: -1800m .. +1800m)
            var horizonGo = new GameObject("Ocean_Horizon_Endless");
            horizonGo.transform.SetParent(parent, false);
            horizonGo.transform.position = new Vector3(0f, OceanSeaLevel, 0f);
            var horizonMesh = CreateFlatDeepOceanMesh("WaterMesh_OceanHorizon", -2850f, -918f, -1800f, 1800f, 16, 16);
            horizonGo.AddComponent<MeshFilter>().sharedMesh = horizonMesh;
            var horMr = horizonGo.AddComponent<MeshRenderer>();
            if (seaMat != null) horMr.sharedMaterial = seaMat;
            horMr.shadowCastingMode = ShadowCastingMode.Off;
            horMr.receiveShadows = false;

            // 3. Kawanan ikan tropis berenang di perairan dangkal teluk karang
            Vector2[] reefBayCenters =
            {
                new Vector2(-315f,   30f),
                new Vector2(-335f, -125f),
                new Vector2(-435f,  -55f)
            };
            for (int b = 0; b < reefBayCenters.Length; b++)
            {
                var bayAnchor = new GameObject($"OceanReef_FishBay_{b + 1}");
                bayAnchor.transform.SetParent(mainSeaGo.transform, false);
                bayAnchor.transform.localPosition = new Vector3(reefBayCenters[b].x, 0f, reefBayCenters[b].y);
                RiverFishBuilder.SpawnLakeFishSchools(
                    lakeRoot: bayAnchor.transform,
                    fishGroup: bayAnchor.transform,
                    boundHalfX: 28f,
                    boundHalfZ: 28f,
                    waterSurfaceLocalY: 0f,
                    maxLakeDepth: 4.5f,
                    totalFishCount: 12,
                    isVillageLake: false,
                    seed: 7800 + b * 113);
            }
        }

        private static Mesh CreateDepthAwareOceanMesh(
            string name, float minX, float maxX, float minZ, float maxZ, int segsX, int segsZ)
        {
            int vx = segsX + 1;
            int vz = segsZ + 1;
            int count = vx * vz;

            var verts = new Vector3[count];
            var norms = new Vector3[count];
            var uvs   = new Vector2[count];
            var uv1s  = new Vector2[count];
            var tris  = new int[segsX * segsZ * 6];

            for (int iz = 0; iz < vz; iz++)
            {
                float tz = iz / (float)segsZ;
                float wz = Mathf.Lerp(minZ, maxZ, tz);
                for (int ix = 0; ix < vx; ix++)
                {
                    float tx = ix / (float)segsX;
                    float wx = Mathf.Lerp(minX, maxX, tx);
                    int idx = iz * vx + ix;

                    float groundY = SampleHeight(wx, wz);
                    float depth = Mathf.Max(0f, OceanSeaLevel - groundY);
                    float shoreFactor = 1f - Smooth01(depth / 4.2f);

                    verts[idx] = new Vector3(wx, 0f, wz);
                    norms[idx] = Vector3.up;
                    uvs[idx]   = new Vector2(tx * 12f, tz * 12f);
                    uv1s[idx]  = new Vector2(shoreFactor, 0f);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segsZ; iz++)
            {
                for (int ix = 0; ix < segsX; ix++)
                {
                    int i00 = iz * vx + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + vx;
                    int i11 = i01 + 1;
                    tris[ti++] = i00; tris[ti++] = i01; tris[ti++] = i11;
                    tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i10;
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv1s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(new Vector3(4f, 4f, 4f));
            mesh.bounds = b;
            return mesh;
        }

        private static Mesh CreateFlatDeepOceanMesh(
            string name, float minX, float maxX, float minZ, float maxZ, int segsX, int segsZ)
        {
            int vx = segsX + 1;
            int vz = segsZ + 1;
            int count = vx * vz;

            var verts = new Vector3[count];
            var norms = new Vector3[count];
            var uvs   = new Vector2[count];
            var uv1s  = new Vector2[count];
            var tris  = new int[segsX * segsZ * 6];

            for (int iz = 0; iz < vz; iz++)
            {
                float tz = iz / (float)segsZ;
                float wz = Mathf.Lerp(minZ, maxZ, tz);
                for (int ix = 0; ix < vx; ix++)
                {
                    float tx = ix / (float)segsX;
                    float wx = Mathf.Lerp(minX, maxX, tx);
                    int idx = iz * vx + ix;

                    verts[idx] = new Vector3(wx, 0f, wz);
                    norms[idx] = Vector3.up;
                    uvs[idx]   = new Vector2(tx * 24f, tz * 24f);
                    uv1s[idx]  = Vector2.zero; // 0 = samudra biru tua dalam terbuka
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segsZ; iz++)
            {
                for (int ix = 0; ix < segsX; ix++)
                {
                    int i00 = iz * vx + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + vx;
                    int i11 = i01 + 1;
                    tris[ti++] = i00; tris[ti++] = i01; tris[ti++] = i11;
                    tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i10;
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv1s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(new Vector3(8f, 4f, 8f));
            mesh.bounds = b;
            return mesh;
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
            var uv1s  = new Vector2[vertCount];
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

                    tris[ti++] = i00; tris[ti++] = i01; tris[ti++] = i11;
                    tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i10;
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
            float dx = x < minX ? minX - x : (x > maxX ? x - maxX : 0f);
            float dz = z < minZ ? minZ - z : (z > maxZ ? z - maxZ : 0f);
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

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterInnerBarrierCleanupHook()
        {
            SceneManager.sceneLoaded -= OnAnySceneLoadedCleanupBarrier;
            SceneManager.sceneLoaded += OnAnySceneLoadedCleanupBarrier;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CleanupInnerBarriersOnStart()
        {
            var sc = SceneManager.GetActiveScene();
            if (sc.IsValid() && sc.name.Contains("SampleScene"))
            {
                RemoveLegacyInner160Barriers();
                RelocateOuterBoundaryWallsToWorldSize();
                EnsureLushOuterForestAtRuntime();
            }
        }

        private static void OnAnySceneLoadedCleanupBarrier(Scene scene, LoadSceneMode mode)
        {
            if (scene.IsValid() && scene.name.Contains("SampleScene"))
            {
                RemoveLegacyInner160Barriers();
                RelocateOuterBoundaryWallsToWorldSize();
                EnsureLushOuterForestAtRuntime();
            }
        }

        public static void RelocateOuterBoundaryWallsToWorldSize()
        {
            // Dunia tak terbatas (tanpa ujung map): nonaktifkan seluruh dinding pembatas luar!
            var colliders = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (col == null) continue;
                string nm = col.gameObject.name;
                if (nm == "Barrier_North" || nm == "Barrier_South" || nm == "Barrier_East" || nm == "Barrier_West")
                {
                    col.enabled = false;
                    col.gameObject.SetActive(false);
                }
            }
        }

        public static void EnsureLushOuterForestAtRuntime()
        {
            if (!Application.isPlaying) return;

            const string floraName = "--- MINECRAFT BIOME FLORA ---";
            GameObject floraRoot = GameObject.Find(floraName);
            // Jika flora bioma sudah dibangun oleh Editor, JANGAN gandakan pohon saat masuk Play Mode (menghindari freeze startup!)
            if (floraRoot != null && floraRoot.transform.childCount > 0) return;

            GameObject tplOak = null, tplBirch = null, tplAutumn = null;
            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null) continue;
                string n = tr.name;
                if (tplOak == null && n == "Realistic_Oak_Tree") tplOak = tr.gameObject;
                else if (tplBirch == null && n == "Realistic_Birch_Tree") tplBirch = tr.gameObject;
                else if (tplAutumn == null && n == "Realistic_Autumn_Oak") tplAutumn = tr.gameObject;
                if (tplOak != null && tplBirch != null && tplAutumn != null) break;
            }

            if (tplOak == null) tplOak = tplBirch ?? tplAutumn;
            if (tplOak == null) return;
            if (tplBirch == null) tplBirch = tplOak;
            if (tplAutumn == null) tplAutumn = tplOak;

            if (floraRoot == null) floraRoot = new GameObject(floraName);

            var chunkMap = new Dictionary<Vector2Int, Transform>();
            for (int i = 0; i < floraRoot.transform.childCount; i++)
            {
                var ch = floraRoot.transform.GetChild(i);
                if (!ch.name.StartsWith("Chunk_")) continue;
                var parts = ch.name.Split('_');
                if (parts.Length >= 3 && int.TryParse(parts[1], out int cx) && int.TryParse(parts[2], out int cz))
                    chunkMap[new Vector2Int(cx, cz)] = ch;
            }

            Transform GetChunk(float wx, float wz)
            {
                int cx = Mathf.FloorToInt(wx / 25f);
                int cz = Mathf.FloorToInt(wz / 25f);
                var key = new Vector2Int(cx, cz);
                if (!chunkMap.TryGetValue(key, out Transform tr) || tr == null)
                {
                    var go = new GameObject($"Chunk_{cx}_{cz}");
                    go.transform.SetParent(floraRoot.transform, false);
                    tr = go.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            var rng = new System.Random(27072026);
            const float step = 22f;
            float maxBound = WorldHalfSize - 50f;
            int spawned = 0;

            for (float gx = -maxBound; gx <= maxBound; gx += step)
            {
                for (float gz = -maxBound; gz <= maxBound; gz += step)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 14f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 14f;

                    if (Mathf.Abs(x) < 96f && Mathf.Abs(z) < 82f) continue;
                    if (IsInsideFlatVillageCore(x, z)) continue;
                    if (ComputeWildernessMask(x, z) < 0.52f) continue;
                    if (IsInsideNaturalLakeWater(x, z, 2.6f)) continue;

                    SampleMeshSurface(x, z, out float y, out Vector3 n);
                    if (n.y < 0.58f || y < 0.05f || y > 50f) continue;

                    float density = Mathf.PerlinNoise(300f + x * 0.015f, 500f + z * 0.015f);
                    if (density < 0.28f) continue;

                    var biome = ClassifyBiome(x, z);
                    if (biome == BiomeKind.Ocean || biome == BiomeKind.Desert) continue;

                    double roll = rng.NextDouble();
                    GameObject chosen = biome == BiomeKind.Jungle ? tplOak : (roll < 0.55 ? tplOak : tplBirch);
                    if (biome == BiomeKind.PaleGarden) chosen = roll < 0.65 ? tplOak : null;
                    if (chosen == null) continue;

                    float drop = ComputeFootprintSlopeDrop(x, z, 0.75f);
                    Vector3 spawnPos = new Vector3(x, y - drop * 0.45f, z);
                    float yaw = (float)rng.NextDouble() * 360f;
                    float scaleMul = 0.90f + (float)rng.NextDouble() * 0.45f;

                    var clone = UnityEngine.Object.Instantiate(chosen, spawnPos, Quaternion.Euler(0f, yaw, 0f), GetChunk(x, z));
                    clone.name = chosen.name;
                    clone.transform.localScale = chosen.transform.localScale * scaleMul;
                    clone.SetActive(true);
                    spawned++;
                }
            }

            if (spawned > 0 && ChunkRenderDistance.Instance != null)
            {
                ChunkRenderDistance.Instance.AutoDiscoverChunks();
                ChunkRenderDistance.Instance.UpdateAll(true);
            }
        }

        public static int RemoveLegacyInner160Barriers()
        {
            int removed = 0;
            var colliders = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var parentsToCheck = new HashSet<GameObject>();

            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (col == null) continue;
                string nm = col.gameObject.name;
                if (nm != "Barrier_West" && nm != "Barrier_East" && nm != "Barrier_North" && nm != "Barrier_South")
                    continue;

                Vector3 wp = col.transform.position;
                float maxAxis = Mathf.Max(Mathf.Abs(wp.x), Mathf.Abs(wp.z));
                if (maxAxis < 250f)
                {
                    if (col.transform.parent != null)
                        parentsToCheck.Add(col.transform.parent.gameObject);

                    if (Application.isPlaying) UnityEngine.Object.Destroy(col.gameObject);
                    else UnityEngine.Object.DestroyImmediate(col.gameObject);
                    removed++;
                }
            }

            foreach (var parentGo in parentsToCheck)
            {
                if (parentGo == null) continue;
                if ((parentGo.name == "--- MAP BOUNDARY (OUTER) ---" || parentGo.name == "--- OUTER BOUNDARY WALLS ---")
                    && parentGo.transform.childCount == 0)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(parentGo);
                    else UnityEngine.Object.DestroyImmediate(parentGo);
                }
            }

            return removed;
        }
    }
}
