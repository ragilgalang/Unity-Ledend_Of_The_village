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
            new NaturalLakeSpec { name = "Lake_CherryGrove_Inner", centerXZ = new Vector2(-175f,  210f), radius = 24f,  waterY = -0.55f, bedDepth = 8.5f },
            new NaturalLakeSpec { name = "Lake_CherryGrove_High",  centerXZ = new Vector2(-390f,  460f), radius = 28f,  waterY = 12.2f,  bedDepth = 7.5f },
            new NaturalLakeSpec { name = "Oasis_Desert_Inner",     centerXZ = new Vector2( 220f, -210f), radius = 22f,  waterY = -0.50f, bedDepth = 8.2f },
            new NaturalLakeSpec { name = "Oasis_Desert_Deep",      centerXZ = new Vector2( 560f, -490f), radius = 32f,  waterY = -0.50f, bedDepth = 8.5f },
            new NaturalLakeSpec { name = "Lagoon_Jungle_NE",       centerXZ = new Vector2( 460f,  460f), radius = 28f,  waterY = -0.55f, bedDepth = 8.8f },
            new NaturalLakeSpec { name = "Ocean_WesternSea",       centerXZ = new Vector2(-690f,   40f), radius = 260f, waterY = -0.60f, bedDepth = 10.5f },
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
            new LandmarkPeak { center = new Vector2( 210f,  -45f), radius = 72f,  height = 22f },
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
            Plains,      // Inti Desa Eldara saja
            PaleGarden,  // Barat Daya & Selatan
            Desert,      // Timur & Tenggara
            Ocean,       // Pantai & Laut Barat
            Jungle,      // Timur Laut
            CherryGrove  // Utara & Barat Laut
        }

        public static string GetBiomeDisplayName(BiomeKind biome) => biome switch
        {
            BiomeKind.Plains      => "Desa Eldara (Plains)",
            BiomeKind.PaleGarden  => "Taman Pucat (Pale Garden)",
            BiomeKind.Desert      => "Gurun Pasir (Desert)",
            BiomeKind.Ocean       => "Samudra & Pantai Karang (Ocean)",
            BiomeKind.Jungle      => "Hutan Rimba & Bambu (Jungle)",
            BiomeKind.CherryGrove => "Hutan Sakura (Cherry Grove)",
            _                     => "Alam Eldara"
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
            float roadMask = Mathf.Lerp(1f, Smooth01((roadDist - 8.5f) / 26f), innerRoadCap);
            float altarMask = CircleFlatMask(x, z, 0f, 75f, 9.5f, 15f);

            float midHubMask = 1f;
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -28f, 28f, 154f, 208f, 22f));
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -26f, 26f, -206f, -154f, 22f));
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, -176f, -142f, -62f, 62f, 22f));
            midHubMask = Mathf.Min(midHubMask, RectFlatMask(x, z, 154f, 182f, -30f, 30f, 20f));

            float megaHubMask = 1f;
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 0f, 380f, 42f, 26f));
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 0f, -380f, 36f, 24f));
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, -380f, 0f, 56f, 24f));
            megaHubMask = Mathf.Min(megaHubMask, CircleFlatMask(x, z, 380f, 0f, 42f, 24f));
            megaHubMask = Mathf.Min(megaHubMask, RectFlatMask(x, z, 215f, 485f, 215f, 485f, 26f));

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

            // 3. Gumuk Pasir Gurun Barchan Berpunggung Alami (domain-warped crescent dune ridges — bukan garis sinus kaku!)
            float desertMask = eastWeight * Smooth01((85f - z) / 160f);
            float warpDune = Mathf.PerlinNoise(6100f + x * 0.008f, 7200f + z * 0.008f) * 3.8f;
            float ridgeA   = 1f - Mathf.Abs(Mathf.Sin(x * 0.022f + z * 0.015f + warpDune));
            float ridgeB   = 1f - Mathf.Abs(Mathf.Sin(x * 0.013f - z * 0.026f + n1 * 2.6f));
            float barchan  = Mathf.Pow(ridgeA, 1.45f) * 12.5f + Mathf.Pow(ridgeB, 1.6f) * 6.5f;
            float desertDunes = (barchan + (fbm * 0.5f + 0.5f) * 6.5f) * desertMask;

            // 4. Lembah & Punggung Pale Garden (Barat Daya & Selatan)
            float paleMask = southWeight * (1f - 0.85f * eastWeight);
            float paleHills = (softRidge * 16f + (fbm * 0.5f + 0.5f) * 10f) * paleMask;

            // 5. Garis Pantai Teluk Berlekuk Organik menuju Ocean Barat (aman di luar -435m)
            float coastCoveWarp = (Mathf.PerlinNoise(8200f + x * 0.009f, 9300f + z * 0.009f) - 0.5f) * 75f;
            float oceanMask = Smooth01((-x + coastCoveWarp - 435f) / 140f) * Smooth01((z + 240f) / 160f) * (1f - Smooth01((z - 340f) / 150f));

            float rawH = rollingHills * (1f - 0.40f * desertMask - 0.65f * oceanMask)
                       + northHills * (1f - oceanMask * 0.8f)
                       + desertDunes
                       + paleHills
                       - oceanMask * 9.5f;

            // Dataran Tinggi Cherry Grove Terrace di (-390, 460)
            Vector2 pos2 = new Vector2(x, z);
            float cherryD = Vector2.Distance(pos2, new Vector2(-390f, 460f));
            if (cherryD < 180f)
            {
                float cBlend = 1f - Smooth01((cherryD - 65f) / 115f);
                float cPlateau = 13.0f + fbm * 3.8f;
                rawH = Mathf.Lerp(rawH, cPlateau, cBlend * 0.72f);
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
            rawH = Mathf.Max(rawH, peakContribution + rollingHills * 0.22f);

            // Bingkai pegunungan cakrawala di tepi dunia (lewati sisi barat laut agar menghadap Ocean terbuka)
            float edgeDist = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float rimFactor = Smooth01((edgeDist - (WorldHalfSize - 85f)) / 75f) * (1f - oceanMask * 0.65f);
            rawH += rimFactor * (22f + softRidge * 24f);

            float h = Mathf.Lerp(-0.008f, rawH, mask);

            // Cekungan Danau, Oasis, & Cekungan Ocean
            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                var lk = NaturalLakes[i];
                float d = Vector2.Distance(pos2, lk.centerXZ);
                if (d < lk.radius * 1.38f)
                {
                    float lakeBlend = 1f - Smooth01(d / (lk.radius * 1.32f));
                    float rn = Mathf.Clamp01(d / lk.radius);
                    float surfaceRim = lk.waterY + 0.55f;
                    float bowl = surfaceRim - lk.bedDepth * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(rn, 2.2f)), 0.58f);
                    if (d > lk.radius) bowl = Mathf.Lerp(surfaceRim, h, Smooth01((d - lk.radius) / (lk.radius * 0.38f)));
                    h = Mathf.Lerp(h, bowl, lakeBlend);
                }
            }

            return h;
        }

        public static BiomeKind ClassifyBiome(float x, float z)
        {
            if (IsInsideFlatVillageCore(x, z)) return BiomeKind.Plains;

            float warp = (Mathf.PerlinNoise(9100f + x * 0.0045f, 9400f + z * 0.0045f) - 0.5f) * 60f;
            float wx = x + warp;
            float wz = z - warp * 0.7f;

            // Zona 5 Bioma Eksklusif mengelilingi Desa Eldara:
            // 1. Ocean (Barat: dari pantai barat sampai samudra terbuka)
            if (wx < -220f && wz >= -230f && wz <= 360f)
                return BiomeKind.Ocean;

            // 2. Jungle (Timur Laut)
            if (wx > 88f && wz > 75f)
                return BiomeKind.Jungle;

            // 3. Desert (Timur & Tenggara)
            if (wx > 88f && wz <= 75f)
                return BiomeKind.Desert;

            // 4. Pale Garden (Barat Daya & Selatan)
            if (wz < -78f)
                return BiomeKind.PaleGarden;

            // 5. Cherry Grove (Utara & Barat Laut)
            if (wz > 78f || wx < -105f)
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
            Color jungleGrassTint  = Color.Lerp(new Color(0.42f, 0.82f, 0.36f), new Color(0.54f, 0.90f, 0.44f), patch);
            Color paleGardenTint   = Color.Lerp(new Color(0.50f, 0.54f, 0.52f), new Color(0.64f, 0.66f, 0.63f), patch);
            Color desertSand       = Color.Lerp(new Color(0.86f, 0.75f, 0.48f), new Color(0.94f, 0.84f, 0.56f), patch);
            Color coastSand        = Color.Lerp(new Color(0.84f, 0.78f, 0.56f), new Color(0.90f, 0.84f, 0.64f), patch);
            Color oceanBed         = new Color(0.16f, 0.30f, 0.32f);
            Color lakeSand         = new Color(0.76f, 0.69f, 0.49f);

            float warp = (Mathf.PerlinNoise(9100f + x * 0.005f, 9400f + z * 0.005f) - 0.5f) * 56f;
            float wx = x + warp;
            float wz = z - warp * 0.7f;

            // Bobot halus tiap bioma (100% menyatu organik, tanpa garis patah)
            float wJungle = Smooth01((wx - 60f) / 95f) * Smooth01((wz - 50f) / 95f);
            float wDesert = Smooth01((wx - 60f) / 95f) * (1f - Smooth01((wz - 45f) / 95f));
            float wPale   = Smooth01((-wz - 55f) / 95f) * (1f - wDesert);
            float wOcean  = Smooth01((-wx - 190f) / 115f) * Smooth01((wz + 260f) / 120f) * (1f - Smooth01((wz - 320f) / 120f));
            float wCherry = Mathf.Max(Smooth01((wz - 55f) / 95f), Smooth01((-wx - 85f) / 95f)) * (1f - wJungle) * (1f - wOcean * 0.85f);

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
            if (wDesert > 0.001f)
            {
                col = Color.Lerp(col, desertSand, wDesert);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wDesert * 0.96f);
                surfaceMatType = Mathf.Lerp(surfaceMatType, 0.25f, wDesert);
            }
            if (wOcean > 0.001f)
            {
                float deepT = Smooth01((-y - 1.5f) / 6.5f);
                Color sandOrBed = Color.Lerp(coastSand, oceanBed, deepT);
                col = Color.Lerp(col, sandOrBed, wOcean);
                nonGrassFactor = Mathf.Max(nonGrassFactor, wOcean * 0.95f);
                surfaceMatType = Mathf.Lerp(surfaceMatType, 0.25f, wOcean);
            }

            // Danau Alami
            for (int i = 0; i < NaturalLakes.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(x, z), NaturalLakes[i].centerXZ);
                float shore = 1f - Smooth01((d - NaturalLakes[i].radius * 0.85f) / 9.0f);
                if (shore > 0.001f)
                {
                    float deepT = 1f - Smooth01((d - NaturalLakes[i].radius * 0.25f) / (NaturalLakes[i].radius * 0.55f));
                    Color deepNatCol = new Color(0.14f, 0.24f, 0.24f);
                    Color natBedCol = Color.Lerp(lakeSand, deepNatCol, deepT * 0.85f);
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
            float targetHalf = WorldHalfSize - 10f;
            const float wallThick = 6f;
            float wallCenter = targetHalf + wallThick * 0.5f;
            float wallLen = (targetHalf + wallThick) * 2f;

            var colliders = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (col == null) continue;
                string nm = col.gameObject.name;
                if (nm == "Barrier_North")
                {
                    col.transform.position = new Vector3(0f, 55f, wallCenter);
                    col.size = new Vector3(wallLen, 120f, wallThick);
                }
                else if (nm == "Barrier_South")
                {
                    col.transform.position = new Vector3(0f, 55f, -wallCenter);
                    col.size = new Vector3(wallLen, 120f, wallThick);
                }
                else if (nm == "Barrier_East")
                {
                    col.transform.position = new Vector3(wallCenter, 55f, 0f);
                    col.size = new Vector3(wallThick, 120f, wallLen);
                }
                else if (nm == "Barrier_West")
                {
                    col.transform.position = new Vector3(-wallCenter, 55f, 0f);
                    col.size = new Vector3(wallThick, 120f, wallLen);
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
