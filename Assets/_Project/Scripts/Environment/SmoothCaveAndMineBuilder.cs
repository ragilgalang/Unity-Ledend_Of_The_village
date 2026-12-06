using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eldara
{
    /// <summary>
    /// Pembangun Jaringan Gua Alami, Jurang Ngarai (Ravine), dan Lubang Langit (Sinkhole)
    /// bergaya Minecraft versi 3D Halus Realistis (100% Non-Kotak / Non-Sphere Blob):
    /// - Memakai Surface Nets resolusi tinggi (cellSize 0.72m) bertekstur lapisan batuan strata sedimen + noise 3D.
    /// - 2 Jaringan Gua Lereng dengan ruang kubah, lorong cabang, obor tambang, stalaktit beralur, & kolam gua.
    /// - 2 Jurang Ngarai (Ravine) memanjang menganga ke langit dengan tebing berundak, jembatan kayu/lengkung batu, & jalan turun alami.
    /// - 4 Lubang Atas (Sinkhole / Skylight) menembus atap bukit dengan pancaran sinar matahari, tanaman gantung, & jalur keluar berjalan kaki.
    /// - Urat bijih tambang (coal, iron_ore, gold_ore, diamond, emerald, crystal_ore) interaktif [E] maupun Beliung!
    /// </summary>
    public static class SmoothCaveAndMineBuilder
    {
        public const string CavesRootName = "--- MINECRAFT SMOOTH CAVES ---";
        private const float CellSize = 0.72f;
        private const int ChunkCells = 16; // 16 * 0.72m = 11.52m per chunk

        public static GameObject BuildAllUndergroundCaves(Material caveRockMat, Material waterMat)
        {
            var old = GameObject.Find(CavesRootName);
            while (old != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(old);
                else UnityEngine.Object.DestroyImmediate(old);
                old = GameObject.Find(CavesRootName);
            }

            if (SmoothMinecraftWorldGenerator.CaveEntrances.Length == 0
                && SmoothMinecraftWorldGenerator.Ravines.Length == 0
                && SmoothMinecraftWorldGenerator.Sinkholes.Length == 0)
            {
                return null;
            }

            var root = new GameObject(CavesRootName);
            root.transform.position = Vector3.zero;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            if (caveRockMat == null)
            {
                var smoothSh = Shader.Find("Eldara/MinecraftSmoothTerrainURP") ?? litShader;
                caveRockMat = MakeLitMat("M_RuntimeCaveStone", smoothSh, new Color(0.42f, 0.41f, 0.39f), 0.08f, 0f, Color.black);
            }

            Material matDarkRock  = MakeLitMat("M_CaveBoulderDark", litShader, new Color(0.39f, 0.38f, 0.36f), 0.14f, 0.02f, Color.black);
            Material matMossRock  = MakeLitMat("M_CaveMossStone", litShader, new Color(0.31f, 0.43f, 0.26f), 0.16f, 0f, Color.black);
            Material matDripstone = MakeLitMat("M_CaveDripstone", litShader, new Color(0.49f, 0.44f, 0.38f), 0.22f, 0f, new Color(0.02f, 0.015f, 0.01f));
            Material matTimber    = MakeLitMat("M_CaveMineTimber", litShader, new Color(0.38f, 0.25f, 0.14f), 0.10f, 0f, Color.black);
            Material matVine      = MakeLitMat("M_CaveHangingVine", litShader, new Color(0.25f, 0.56f, 0.20f), 0.18f, 0f, new Color(0.02f, 0.06f, 0.01f));
            Material matTorchGlow = MakeLitMat("M_CaveTorchGlow", unlitShader, new Color(1.0f, 0.72f, 0.25f), 0f, 0f, new Color(1.0f, 0.58f, 0.16f) * 2.4f);

            Material matCoal      = MakeLitMat("M_OreCoal", litShader, new Color(0.11f, 0.12f, 0.13f), 0.32f, 0.15f, Color.black);
            Material matIron      = MakeLitMat("M_OreIron", litShader, new Color(0.72f, 0.54f, 0.43f), 0.45f, 0.45f, new Color(0.08f, 0.04f, 0.02f));
            Material matGold      = MakeLitMat("M_OreGold", litShader, new Color(0.96f, 0.78f, 0.22f), 0.72f, 0.75f, new Color(0.22f, 0.15f, 0.02f));
            Material matDiamond   = MakeLitMat("M_OreDiamond", litShader, new Color(0.30f, 0.90f, 0.98f), 0.92f, 0.25f, new Color(0.14f, 0.54f, 0.68f) * 1.4f);
            Material matEmerald   = MakeLitMat("M_OreEmerald", litShader, new Color(0.20f, 0.88f, 0.42f), 0.90f, 0.20f, new Color(0.08f, 0.45f, 0.18f) * 1.3f);
            Material matAmethyst  = MakeLitMat("M_OreAmethyst", litShader, new Color(0.68f, 0.34f, 0.95f), 0.88f, 0.20f, new Color(0.38f, 0.14f, 0.65f) * 1.4f);

            var sharedMats = new CaveMaterialPack
            {
                rock = caveRockMat,
                darkRock = matDarkRock,
                mossRock = matMossRock,
                dripstone = matDripstone,
                timber = matTimber,
                vine = matVine,
                water = waterMat,
                torchFlame = matTorchGlow,
                coal = matCoal,
                iron = matIron,
                gold = matGold,
                diamond = matDiamond,
                emerald = matEmerald,
                amethyst = matAmethyst,
                sunbeamShader = unlitShader
            };

            // 1. Dua Jaringan Gua Lereng + Kubah Lubang Langit (EastForest + WestBirch)
            for (int i = 0; i < SmoothMinecraftWorldGenerator.CaveEntrances.Length; i++)
            {
                var spec = SmoothMinecraftWorldGenerator.CaveEntrances[i];
                var rng = new System.Random(20261205 + i * 313);
                BuildHillsideCaveWithSkylight(root.transform, i == 0 ? 0 : 2, spec, sharedMats, rng);
            }

            // 2. Dua Jurang Ngarai Terbuka (Ravines) lengkap dengan jembatan & gua dinding
            for (int r = 0; r < SmoothMinecraftWorldGenerator.Ravines.Length; r++)
            {
                var rv = SmoothMinecraftWorldGenerator.Ravines[r];
                var rng = new System.Random(20267700 + r * 521);
                BuildRavineSystem(root.transform, r, rv, sharedMats, rng);
            }

            // 3. Lubang Atas Mandiri berspiral jalan kaki (Sinkhole_BukitSelatan)
            for (int s = 0; s < SmoothMinecraftWorldGenerator.Sinkholes.Length; s++)
            {
                var sk = SmoothMinecraftWorldGenerator.Sinkholes[s];
                if (sk.linkedCaveIndex < 0)
                {
                    var rng = new System.Random(20269900 + s * 177);
                    BuildStandaloneSpiralSinkhole(root.transform, s, sk, sharedMats, rng);
                }
            }

            Physics.SyncTransforms();
            return root;
        }

        private struct CaveMaterialPack
        {
            public Material rock;
            public Material darkRock;
            public Material mossRock;
            public Material dripstone;
            public Material timber;
            public Material vine;
            public Material water;
            public Material torchFlame;
            public Material coal;
            public Material iron;
            public Material gold;
            public Material diamond;
            public Material emerald;
            public Material amethyst;
            public Shader sunbeamShader;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  1. JARINGAN GUA LERENG + LUBANG ATAS (SKYLIGHT CENOTE)
        // ─────────────────────────────────────────────────────────────────────────
        private static void BuildHillsideCaveWithSkylight(
            Transform parent, int themeIndex,
            SmoothMinecraftWorldGenerator.CaveEntranceSpec spec,
            CaveMaterialPack mats, System.Random rng)
        {
            var caveGroup = new GameObject(spec.id);
            caveGroup.transform.SetParent(parent, false);

            Vector3 dir = new Vector3(spec.inwardDirXZ.x, 0f, spec.inwardDirXZ.y).normalized;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            Vector2 mouth2 = spec.entranceXZ;
            float mouthGroundY = SmoothMinecraftWorldGenerator.SampleHeight(mouth2.x, mouth2.y);

            // Cari sinkhole pasangan jika ada
            int sinkIndex = -1;
            SmoothMinecraftWorldGenerator.SinkholeSpec sinkSpec = default;
            for (int i = 0; i < SmoothMinecraftWorldGenerator.Sinkholes.Length; i++)
            {
                if (SmoothMinecraftWorldGenerator.Sinkholes[i].linkedCaveIndex == themeIndex)
                {
                    sinkIndex = i;
                    sinkSpec = SmoothMinecraftWorldGenerator.Sinkholes[i];
                    break;
                }
            }
            bool hasSinkhole = sinkIndex >= 0;

            Vector3 domeCenter = hasSinkhole
                ? new Vector3(sinkSpec.centerXZ.x, sinkSpec.bottomY, sinkSpec.centerXZ.y)
                : new Vector3(mouth2.x + dir.x * 32f, -13.5f, mouth2.y + dir.z * 32f);

            // Spine organik berkelok dari mulut lereng turun landai ke aula kubah utama -> ruang bijih belakang
            Vector3 p0 = new Vector3(mouth2.x - dir.x * 1.5f, mouthGroundY + 0.95f, mouth2.y - dir.z * 1.5f);
            Vector3 p1 = new Vector3(mouth2.x + dir.x * 8.5f, mouthGroundY - 1.6f, mouth2.y + dir.z * 8.5f) + side * 2.0f;
            Vector3 p3 = new Vector3(domeCenter.x, domeCenter.y + 2.4f, domeCenter.z);
            Vector3 p2 = Vector3.Lerp(p1, p3, 0.52f) - side * 2.6f;
            Vector3 p4 = p3 + dir * 16.5f + side * (themeIndex == 0 ? 5.2f : -5.2f) - Vector3.up * 2.4f;
            Vector3[] tunnelPts = new[] { p0, p1, p2, p3, p4 };
            float[] tunnelRadii = new[] { 3.55f, 3.30f, 3.45f, 5.20f, 4.10f };

            // Cabang lorong samping untuk eksplorasi tambahan
            Vector3 b0 = Vector3.Lerp(p2, p3, 0.5f);
            Vector3 b1 = b0 - side * (themeIndex == 0 ? 11.5f : -11.5f) + dir * 5.0f - Vector3.up * 1.8f;

            Vector3 boundsMin = new Vector3(
                Mathf.Min(p0.x, Mathf.Min(domeCenter.x, Mathf.Min(p4.x, b1.x))) - 14f,
                Mathf.Min(domeCenter.y, p4.y) - 6.5f,
                Mathf.Min(p0.z, Mathf.Min(domeCenter.z, Mathf.Min(p4.z, b1.z))) - 14f);
            Vector3 boundsMax = new Vector3(
                Mathf.Max(p0.x, Mathf.Max(domeCenter.x, Mathf.Max(p4.x, b1.x))) + 14f,
                Mathf.Max(mouthGroundY, SmoothMinecraftWorldGenerator.SampleHeight(domeCenter.x, domeCenter.z)) + 4.5f,
                Mathf.Max(p0.z, Mathf.Max(domeCenter.z, Mathf.Max(p4.z, b1.z))) + 14f);

            var settings = new CaveSettings
            {
                seed = 31000 + themeIndex * 197,
                floorY = Mathf.Min(domeCenter.y, p4.y) - 4.2f,
                cheeseScale = 0.055f,
                cheeseThreshold = 0.24f,
                cheeseVerticalSquash = 1.25f,
                tunnelScale = 0.040f,
                tunnelThickness = 0.08f,
                caveStrength = 14f
            };

            CaveDensity density = null;
            density = new CaveDensity(settings, (x, y, z) =>
            {
                Vector3 p = new Vector3(x, y, z);
                float surfH = SmoothMinecraftWorldGenerator.SampleHeight(x, z);
                float lipY = SmoothMinecraftWorldGenerator.SampleTerrainSurfaceWithOpeningLip(x, z, out float openSdf);

                // Tutup atas bersembunyi tepat di bawah bibir melengkung terrain (bebas celah & tidak menembus rumput!)
                float rimRaise = 1f - SmoothStep01(Mathf.Clamp01((openSdf - 0.1f) / 3.0f));
                float capTopY = lipY - Mathf.Lerp(1.65f, 0.06f, rimRaise);
                float capDensity = capTopY - y;

                // Pembatas volume luar agar mesh Chunk gua berakhir rapi di balik tanah
                float boxEdgeX = Mathf.Min(x - boundsMin.x - 1.5f, boundsMax.x - 1.5f - x);
                float boxEdgeZ = Mathf.Min(z - boundsMin.z - 1.5f, boundsMax.z - 1.5f - z);
                float volWall = Mathf.Min(boxEdgeX, boxEdgeZ);

                // 1) Lorong melengkung + ruang bijih belakang (< 0 berarti ruang kosong / udara gua)
                float dTunnel = SampleWalkableTunnelSdf(p, tunnelPts, tunnelRadii);
                float dBranch = SampleWalkableTunnelSdf(p, new[] { b0, b1 }, new[] { 3.0f, 3.7f });
                float tunnelCarve = Mathf.Min(dTunnel, dBranch);

                // 2) Kubah gua megah di ruang utama
                Vector3 domeRel = new Vector3((x - domeCenter.x) / 1.15f, (y - (domeCenter.y + 4.2f)) / 0.88f, (z - domeCenter.z) / 1.15f);
                float dDome = domeRel.magnitude - 9.8f;
                float dDeepDome = new Vector3(x - p4.x, (y - (p4.y + 2.8f)) / 0.85f, z - p4.z).magnitude - 5.6f;

                float carve = Mathf.Min(tunnelCarve, Mathf.Min(dDome, dDeepDome));

                // 3) Lubang Atas (Skylight Sinkhole) memakai SDF warped yang 100% identik dengan bukaan terrain!
                if (hasSinkhole)
                {
                    float sinkSdf = SmoothMinecraftWorldGenerator.EvaluateSinkholeSdf(sinkIndex, x, z);
                    float depthFlare = Mathf.Clamp01((surfH - 2.6f - y) / 11f) * 1.45f;
                    float dSkyShaft = Mathf.Max(sinkSdf - depthFlare, y - (surfH + 3.0f));
                    if (y < domeCenter.y + 1.2f) dSkyShaft = Mathf.Max(dSkyShaft, (domeCenter.y + 0.15f) - y);
                    carve = Mathf.Min(carve, dSkyShaft);
                }

                // 4) Lekuk batu strata + pahatan dinding gua 3D alami (tanpa mengganggu kesejajaran bibir atas!)
                float rimCalm = Mathf.Clamp01((surfH - 1.4f - y) / 2.2f);
                float rockDetail = density.SampleOverhangNoise(x * 1.4f, y * 1.4f, z * 1.4f) * 0.18f * rimCalm;
                float strata = Mathf.Sin(y * 1.55f + Mathf.PerlinNoise(x * 0.12f, z * 0.12f) * 3.4f) * 0.24f * rimCalm;

                // Lantai datar alami di dalam kubah agar nyaman dijelajahi (tanpa parit atau tonjolan berlebih)
                float domeDist2D = Vector2.Distance(new Vector2(x, z), new Vector2(domeCenter.x, domeCenter.z));
                float detailMask = (domeDist2D < 10.5f && y < domeCenter.y + 1.2f) ? 0.15f : 1.0f;
                carve += (rockDetail + strata * 0.55f) * detailMask;

                if (domeDist2D < 10.5f && y < domeCenter.y + 0.35f)
                {
                    float floorRipple = (Mathf.PerlinNoise(x * 0.22f + 11f, z * 0.22f + 23f) - 0.5f) * 0.32f;
                    carve = Mathf.Max(carve, (domeCenter.y + floorRipple) - y);
                }

                // Padat (>0) bila di bawah capTopY DAN di luar rongga carve (carve > 0), atau di bawah lantai dasar
                float body = Mathf.Min(capDensity, carve);
                body = Mathf.Max(body, settings.floorY - y);
                return Mathf.Min(body, volWall);
            });

            List<Collider> caveColliders = BuildSurfaceNetsVolume(
                caveGroup.transform, $"{spec.id}_SurfaceNets",
                density, boundsMin, boundsMax, mats.rock, castShadows: true);

            // Hiasan alami di mulut gua (batu terukir melengkung + lentera kayu penambang — bebas sphere/cube!)
            BuildSculptedCaveMouthDetails(caveGroup.transform, p0, dir, side, mats, spec.themeColor, rng);

            // Pasang penyangga kayu penambang & obor hangat sepanjang lorong utama
            for (int step = 1; step <= 4; step++)
            {
                float f = step / 5f;
                Vector3 pos = Vector3.Lerp(p0 + dir * 3f, p2, f);
                float wallSign = (step % 2 == 0) ? 1f : -1f;
                Vector3 rayFrom = pos + Vector3.up * 0.8f;
                if (TryRaycastSideWall(rayFrom, side * wallSign, 6.0f, caveColliders, out RaycastHit wHit))
                {
                    BuildMinerWallTorch(caveGroup.transform, wHit.point + wHit.normal * 0.12f, wHit.normal, mats.timber, mats.torchFlame);
                }

                if (step == 2 || step == 4)
                {
                    Vector3 floorPt = RaycastSurfaceDown(pos + Vector3.up * 1.5f, caveColliders, pos - Vector3.up * 1.2f);
                    BuildWoodenMineBrace(caveGroup.transform, floorPt, dir, side, mats.timber);
                }

                // Urat bijih tambang menempel di dinding/lantai lorong
                if (TryRaycastSideWall(rayFrom, -side * wallSign, 6.0f, caveColliders, out RaycastHit oreHit))
                {
                    SpawnRealisticOreVein(caveGroup.transform, $"Tunnel_{themeIndex}_{step}", oreHit.point, oreHit.normal,
                        themeIndex == 0 ? (step % 2 == 0 ? "coal" : "iron_ore") : "crystal_ore", mats, rng);
                }
            }

            // Dekorasi aula kubah utama + kolam bawah tanah + pancaran sinar Lubang Langit
            Vector3 poolFloor = RaycastSurfaceDown(domeCenter + Vector3.up * 3.5f, caveColliders, domeCenter);
            BuildOrganicWaterPool(caveGroup.transform, "CaveDome_Lagoon", poolFloor + Vector3.up * 0.14f, 6.2f, mats.water, rng);

            if (hasSinkhole)
            {
                float rimY = SmoothMinecraftWorldGenerator.SampleHeight(sinkSpec.centerXZ.x, sinkSpec.centerXZ.y);
                Vector3 rimCenter = new Vector3(sinkSpec.centerXZ.x, rimY, sinkSpec.centerXZ.y);
                BuildSunbeamGodRays(caveGroup.transform, rimCenter + Vector3.up * 0.5f, poolFloor, sinkSpec.radius * 0.72f, sinkSpec.sunTint, mats.sunbeamShader);
                BuildSinkholeRimProps(caveGroup.transform, sinkSpec.centerXZ, sinkSpec.radius, mats, rng);
            }

            // Stalaktit & stalagmit beralur + kristal berkilau di aula kubah & ruang bijih dalam
            ScatterDripstonesAndMinerals(caveGroup.transform, domeCenter, 9.5f, themeIndex, caveColliders, mats, rng);
            ScatterDripstonesAndMinerals(caveGroup.transform, p4, 6.0f, themeIndex, caveColliders, mats, rng);
            ScatterDripstonesAndMinerals(caveGroup.transform, b1, 4.5f, themeIndex, caveColliders, mats, rng);

            var ambientGo = new GameObject("CaveDome_AmbientLight");
            ambientGo.transform.SetParent(caveGroup.transform, false);
            ambientGo.transform.position = poolFloor + Vector3.up * 4.5f;
            var lt = ambientGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = hasSinkhole ? Color.Lerp(spec.themeColor, sinkSpec.sunTint, 0.55f) : spec.themeColor;
            lt.intensity = 2.4f;
            lt.range = 28f;
            lt.shadows = LightShadows.None;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  2. JURANG NGARAI TERBUKA (RAVINES / CHASMS + JEMBATAN + GUA DINDING)
        // ─────────────────────────────────────────────────────────────────────────
        private static void BuildRavineSystem(
            Transform parent, int ravineIdx,
            SmoothMinecraftWorldGenerator.RavineSpec rv,
            CaveMaterialPack mats, System.Random rng)
        {
            var ravineGroup = new GameObject(rv.id);
            ravineGroup.transform.SetParent(parent, false);

            Vector2 minXZ = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 maxXZ = new Vector2(float.MinValue, float.MinValue);
            float maxSurfY = 0f;
            for (int i = 0; i < rv.spineXZ.Length; i++)
            {
                Vector2 pt = rv.spineXZ[i];
                if (pt.x < minXZ.x) minXZ.x = pt.x;
                if (pt.y < minXZ.y) minXZ.y = pt.y;
                if (pt.x > maxXZ.x) maxXZ.x = pt.x;
                if (pt.y > maxXZ.y) maxXZ.y = pt.y;
                maxSurfY = Mathf.Max(maxSurfY, SmoothMinecraftWorldGenerator.SampleHeight(pt.x, pt.y));
            }

            // Sinkhole & ruang tambang cabang khusus pada Jurang 0 (Ngarai Tenggara)
            int linkedSinkIndex = -1;
            SmoothMinecraftWorldGenerator.SinkholeSpec linkedSink = default;
            for (int i = 0; i < SmoothMinecraftWorldGenerator.Sinkholes.Length; i++)
            {
                if (SmoothMinecraftWorldGenerator.Sinkholes[i].linkedCaveIndex == 1 && ravineIdx == 0)
                {
                    linkedSinkIndex = i;
                    linkedSink = SmoothMinecraftWorldGenerator.Sinkholes[i];
                    minXZ = Vector2.Min(minXZ, linkedSink.centerXZ - Vector2.one * 8f);
                    maxXZ = Vector2.Max(maxXZ, linkedSink.centerXZ + Vector2.one * 8f);
                    maxSurfY = Mathf.Max(maxSurfY, SmoothMinecraftWorldGenerator.SampleHeight(linkedSink.centerXZ.x, linkedSink.centerXZ.y));
                    break;
                }
            }
            bool hasLinkedSinkhole = linkedSinkIndex >= 0;

            Vector2 midSpine = Vector2.Lerp(rv.spineXZ[Mathf.Min(2, rv.spineXZ.Length - 1)], rv.spineXZ[Mathf.Min(3, rv.spineXZ.Length - 1)], 0.5f);
            Vector2 spineDir = (rv.spineXZ[rv.spineXZ.Length - 1] - rv.spineXZ[0]).normalized;
            Vector2 spinePerp = new Vector2(-spineDir.y, spineDir.x);

            // Cabang gua samping di dasar dinding jurang agar penjelajah dapat menambang bijih langka
            Vector3 sideCaveStart = new Vector3(midSpine.x, rv.floorY + 2.2f, midSpine.y);
            Vector3 sideCaveEnd = hasLinkedSinkhole
                ? new Vector3(linkedSink.centerXZ.x, rv.floorY + 2.0f, linkedSink.centerXZ.y)
                : sideCaveStart + new Vector3(spinePerp.x, 0f, spinePerp.y) * 16f;

            Vector3 boundsMin = new Vector3(minXZ.x - 16f, rv.floorY - 4.5f, minXZ.y - 16f);
            Vector3 boundsMax = new Vector3(maxXZ.x + 16f, maxSurfY + 4.5f, maxXZ.y + 16f);

            var settings = new CaveSettings
            {
                seed = 45000 + ravineIdx * 233,
                floorY = rv.floorY - 3.6f,
                cheeseScale = 0.052f,
                cheeseThreshold = 0.25f,
                cheeseVerticalSquash = 1.15f,
                tunnelScale = 0.036f,
                tunnelThickness = 0.08f,
                caveStrength = 14f
            };

            float totalLen = ComputePolylineLength(rv.spineXZ);
            CaveDensity density = null;
            density = new CaveDensity(settings, (x, y, z) =>
            {
                Vector3 p = new Vector3(x, y, z);
                float surfH = SmoothMinecraftWorldGenerator.SampleHeight(x, z);
                float lipY = SmoothMinecraftWorldGenerator.SampleTerrainSurfaceWithOpeningLip(x, z, out float openSdf);

                float rimRaise = 1f - SmoothStep01(Mathf.Clamp01((openSdf - 0.1f) / 3.0f));
                float capTopY = lipY - Mathf.Lerp(1.65f, 0.06f, rimRaise);
                float capDensity = capTopY - y;

                // Domain-warp Perlin bersama agar dinding jurang 100% sejajar dengan bibir terrain
                Vector2 wp = SmoothMinecraftWorldGenerator.WarpOpeningXZ(x, z);

                float segDist = DistanceToPolyline(wp, rv.spineXZ, out float along01);
                if (rv.walkableRampEnd != 0) along01 = 1f - along01;

                // Profil lantai jurang: landai berjalan kaki dari mulut awal (along01: 0 -> 0.42) lalu mendatar dalam!
                float startSurfY = SmoothMinecraftWorldGenerator.SampleHeight(rv.spineXZ[0].x, rv.spineXZ[0].y);
                float rampFrac = SmoothStep01(Mathf.Clamp01(along01 / 0.42f));
                float localFloorY = Mathf.Lerp(startSurfY - 0.25f, rv.floorY, rampFrac);

                // Variasi lebar vertikal tebing: pas dengan bibir atas, lalu berteras strata batu ke dalam jurang
                float widthNoise = 0.82f + 0.34f * Mathf.PerlinNoise(3300f + wp.x * 0.075f, 4400f + wp.y * 0.075f);
                float depthBelowLip = Mathf.Clamp01((surfH - 2.2f - y) / 9f);
                float wallStrataShelf = Mathf.Sin(y * 1.45f + Mathf.PerlinNoise(x * 0.09f, z * 0.09f) * 3.0f) * 0.42f * depthBelowLip;
                float rWidth = rv.halfWidth * widthNoise + depthBelowLip * 0.55f + wallStrataShelf * 0.38f;

                float ravineDist2D = segDist - Mathf.Max(2.2f, rWidth);
                float ravineCarve = Mathf.Max(ravineDist2D, Mathf.Max(localFloorY - y, y - (surfH + 3.2f)));

                // Gua samping dinding ngarai (cabang tambang kaya mineral)
                float sideTunnelCarve = SampleWalkableTunnelSdf(p, new[] { sideCaveStart, sideCaveEnd }, new[] { 3.4f, 5.2f });

                float carve = Mathf.Min(ravineCarve, sideTunnelCarve);

                // Lubang langit terhubung (Sinkhole_NgaraiTenggara) sejajar 1:1 dengan bukaan terrain
                if (hasLinkedSinkhole)
                {
                    float sinkSdf = SmoothMinecraftWorldGenerator.EvaluateSinkholeSdf(linkedSinkIndex, x, z);
                    float depthFlare = Mathf.Clamp01((surfH - 2.6f - y) / 10f) * 1.25f;
                    float dSky = Mathf.Max(sinkSdf - depthFlare, Mathf.Max(rv.floorY - 0.4f - y, y - (surfH + 3.0f)));
                    float dChamber = new Vector3(x - linkedSink.centerXZ.x, (y - (rv.floorY + 3.8f)) / 0.85f, z - linkedSink.centerXZ.y).magnitude - 8.2f;
                    carve = Mathf.Min(carve, Mathf.Min(dSky, dChamber));
                }

                float floorFlat = Mathf.Clamp01((y - localFloorY) / 2.2f) * Mathf.Clamp01((surfH - 1.5f - y) / 2.0f);
                float rockDetail = density.SampleOverhangNoise(x * 1.3f, y * 1.3f, z * 1.3f) * 0.18f * floorFlat;
                carve += rockDetail;

                float boxEdgeX = Mathf.Min(x - boundsMin.x - 1.2f, boundsMax.x - 1.2f - x);
                float boxEdgeZ = Mathf.Min(z - boundsMin.z - 1.2f, boundsMax.z - 1.2f - z);
                float volWall = Mathf.Min(boxEdgeX, boxEdgeZ);

                float body = Mathf.Min(capDensity, carve);
                body = Mathf.Max(body, settings.floorY - y);
                return Mathf.Min(body, volWall);
            });

            List<Collider> ravineCols = BuildSurfaceNetsVolume(
                ravineGroup.transform, $"{rv.id}_SurfaceNets",
                density, boundsMin, boundsMax, mats.rock, castShadows: true);

            // Hiasan tebing jurang: batu terjal, sulur tanaman gantung, jembatan penyeberangan alami, aliran sungai dasar, bijih!
            BuildRavineProps(ravineGroup.transform, ravineIdx, rv, ravineCols, mats, rng,
                hasLinkedSinkhole, linkedSink, sideCaveEnd, spinePerp);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  3. LUBANG ATAS MANDIRI BERSPIRAL JALAN KAKI (SINKHOLE)
        // ─────────────────────────────────────────────────────────────────────────
        private static void BuildStandaloneSpiralSinkhole(
            Transform parent, int sinkIndex, SmoothMinecraftWorldGenerator.SinkholeSpec sk,
            CaveMaterialPack mats, System.Random rng)
        {
            var sinkGroup = new GameObject(sk.id);
            sinkGroup.transform.SetParent(parent, false);

            float rimH = SmoothMinecraftWorldGenerator.SampleHeight(sk.centerXZ.x, sk.centerXZ.y);
            Vector3 boundsMin = new Vector3(sk.centerXZ.x - 21f, sk.bottomY - 5f, sk.centerXZ.y - 21f);
            Vector3 boundsMax = new Vector3(sk.centerXZ.x + 21f, rimH + 5f, sk.centerXZ.y + 21f);

            var settings = new CaveSettings
            {
                seed = 59000 + Mathf.RoundToInt(Mathf.Abs(sk.centerXZ.x)),
                floorY = sk.bottomY - 3.8f,
                cheeseScale = 0.055f,
                cheeseThreshold = 0.24f,
                cheeseVerticalSquash = 1.2f,
                tunnelScale = 0.04f,
                tunnelThickness = 0.08f,
                caveStrength = 12f
            };

            // Jalur spiral di dinding luar tebing (tengah lubang tetap 100% terbuka lebar ke langit & kolam!)
            const int rampPts = 14;
            var spiralSpine = new Vector3[rampPts];
            var spiralRadii = new float[rampPts];
            FindOpeningContourPoint(sk.centerXZ, 0f, sk.radius, 0.2f, out Vector2 rimEntryXZ);
            float entryRimY = SmoothMinecraftWorldGenerator.SampleHeight(rimEntryXZ.x, rimEntryXZ.y);
            for (int i = 0; i < rampPts; i++)
            {
                float t = i / (float)(rampPts - 1);
                float theta = t * Mathf.PI * 2.2f;
                float rad = Mathf.Lerp(sk.radius + 1.35f, sk.radius * 0.95f, t);
                float px = sk.centerXZ.x + Mathf.Cos(theta) * rad;
                float pz = sk.centerXZ.y + Mathf.Sin(theta) * rad;
                float py = Mathf.Lerp(entryRimY + 0.65f, sk.bottomY + 1.95f, t);
                spiralSpine[i] = new Vector3(px, py, pz);
                spiralRadii[i] = 2.65f;
            }

            CaveDensity density = null;
            density = new CaveDensity(settings, (x, y, z) =>
            {
                Vector3 p = new Vector3(x, y, z);
                float surfH = SmoothMinecraftWorldGenerator.SampleHeight(x, z);
                float lipY = SmoothMinecraftWorldGenerator.SampleTerrainSurfaceWithOpeningLip(x, z, out float openSdf);

                float rimRaise = 1f - SmoothStep01(Mathf.Clamp01((openSdf - 0.1f) / 3.0f));
                float capTopY = lipY - Mathf.Lerp(1.65f, 0.06f, rimRaise);
                float capDensity = capTopY - y;

                // Poros lubang memakai EvaluateSinkholeSdf persis sama dengan Terrain -> 100% rapat & terbuka luas!
                float sinkSdf = SmoothMinecraftWorldGenerator.EvaluateSinkholeSdf(sinkIndex, x, z);
                float depthFlare = Mathf.Clamp01((surfH - 2.6f - y) / 10f) * 1.45f;
                float dShaft = Mathf.Max(sinkSdf - depthFlare, Mathf.Max(sk.bottomY - y, y - (surfH + 3.0f)));

                float d2D = Vector2.Distance(new Vector2(x, z), sk.centerXZ);
                float dBottomChamber = new Vector3(x - sk.centerXZ.x, (y - (sk.bottomY + 3.2f)) / 0.85f, z - sk.centerXZ.y).magnitude - (sk.radius + 3.8f);
                if (y < sk.bottomY + 0.2f) dBottomChamber = Mathf.Max(dBottomChamber, sk.bottomY - y);

                float dSpiralRamp = SampleWalkableTunnelSdf(p, spiralSpine, spiralRadii);
                float carve = Mathf.Min(dShaft, Mathf.Min(dBottomChamber, dSpiralRamp));

                float rimCalm = Mathf.Clamp01((surfH - 1.5f - y) / 2.2f);
                float floorMask = (d2D < sk.radius + 2.5f && y < sk.bottomY + 1.2f) ? 0.15f : 1.0f;
                float rockDetail = density.SampleOverhangNoise(x * 1.3f, y * 1.3f, z * 1.3f) * 0.18f * floorMask * rimCalm;
                float strata = Mathf.Sin(y * 1.5f + Mathf.PerlinNoise(x * 0.1f, z * 0.1f) * 3.2f) * 0.22f * floorMask * rimCalm;
                carve += rockDetail + strata * 0.5f;

                if (d2D < sk.radius + 2.5f && y < sk.bottomY + 0.25f)
                {
                    float floorRipple = (Mathf.PerlinNoise(x * 0.20f + 5f, z * 0.20f + 9f) - 0.5f) * 0.28f;
                    carve = Mathf.Max(carve, (sk.bottomY + floorRipple) - y);
                }

                float boxEdgeX = Mathf.Min(x - boundsMin.x - 1.2f, boundsMax.x - 1.2f - x);
                float boxEdgeZ = Mathf.Min(z - boundsMin.z - 1.2f, boundsMax.z - 1.2f - z);
                float volWall = Mathf.Min(boxEdgeX, boxEdgeZ);

                float body = Mathf.Min(capDensity, carve);
                body = Mathf.Max(body, settings.floorY - y);
                return Mathf.Min(body, volWall);
            });

            List<Collider> sinkCols = BuildSurfaceNetsVolume(
                sinkGroup.transform, $"{sk.id}_SurfaceNets",
                density, boundsMin, boundsMax, mats.rock, castShadows: true);

            Vector3 floorCenter = new Vector3(sk.centerXZ.x, sk.bottomY, sk.centerXZ.y);
            Vector3 poolPos = RaycastSurfaceDown(floorCenter + Vector3.up * 3.5f, sinkCols, floorCenter);
            BuildOrganicWaterPool(sinkGroup.transform, "Sinkhole_Lagoon", poolPos + Vector3.up * 0.14f, 4.4f, mats.water, rng);
            BuildSunbeamGodRays(sinkGroup.transform, new Vector3(sk.centerXZ.x, rimH + 0.5f, sk.centerXZ.y), poolPos, sk.radius * 0.68f, sk.sunTint, mats.sunbeamShader);
            BuildSinkholeRimProps(sinkGroup.transform, sk.centerXZ, sk.radius, mats, rng);
            ScatterDripstonesAndMinerals(sinkGroup.transform, floorCenter, sk.radius + 1.5f, 1, sinkCols, mats, rng);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  HELPER VOLUME BUILDER & SDF
        // ─────────────────────────────────────────────────────────────────────────
        private static List<Collider> BuildSurfaceNetsVolume(
            Transform parent, string containerName, CaveDensity density,
            Vector3 minW, Vector3 maxW, Material caveMat, bool castShadows)
        {
            float span = ChunkCells * CellSize;
            int minCX = Mathf.FloorToInt(minW.x / span);
            int maxCX = Mathf.FloorToInt(maxW.x / span);
            int minCY = Mathf.FloorToInt(minW.y / span);
            int maxCY = Mathf.FloorToInt(maxW.y / span);
            int minCZ = Mathf.FloorToInt(minW.z / span);
            int maxCZ = Mathf.FloorToInt(maxW.z / span);

            var root = new GameObject(containerName);
            root.transform.SetParent(parent, false);

            var colliders = new List<Collider>();
            for (int cx = minCX; cx <= maxCX; cx++)
            {
                for (int cz = minCZ; cz <= maxCZ; cz++)
                {
                    for (int cy = minCY; cy <= maxCY; cy++)
                    {
                        var coord = new Vector3Int(cx, cy, cz);
                        var chunkGo = new GameObject($"CaveChunk_{cx}_{cy}_{cz}");
                        chunkGo.transform.SetParent(root.transform, false);
                        chunkGo.transform.localPosition = new Vector3(cx * span, cy * span, cz * span);

                        var chunk = chunkGo.AddComponent<CaveChunk>();
                        if (!chunk.Build(density, coord, ChunkCells, caveMat, addVertexColors: true, cellSize: CellSize, castShadows: castShadows))
                        {
                            if (Application.isPlaying) UnityEngine.Object.Destroy(chunkGo);
                            else UnityEngine.Object.DestroyImmediate(chunkGo);
                        }
                        else
                        {
                            var mc = chunkGo.GetComponent<MeshCollider>();
                            if (mc != null) colliders.Add(mc);
                        }
                    }
                }
            }
            Physics.SyncTransforms();
            return colliders;
        }

        private static float SampleWalkableTunnelSdf(Vector3 p, Vector3[] pts, float[] radii)
        {
            float minD = 999f;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = pts[i];
                Vector3 b = pts[i + 1];
                Vector3 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-5f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq) : 0f;
                Vector3 closest = a + ab * t;

                float r = Mathf.Lerp(radii[i], radii[Mathf.Min(i + 1, radii.Length - 1)], t);
                Vector3 delta = p - closest;
                // Kubah melengkung agak tinggi di atap dan sedikit lebih landai di lantai agar lega & mudah dilalui
                float archYScale = delta.y >= 0f ? 0.85f : 1.35f;
                float ellipDist = Mathf.Sqrt(delta.x * delta.x + (delta.y * archYScale) * (delta.y * archYScale) + delta.z * delta.z);
                float d = ellipDist - r;
                if (d < minD) minD = d;
            }
            return minD;
        }

        private static float DistanceToPolyline(Vector2 p, Vector2[] pts, out float along01)
        {
            float total = ComputePolylineLength(pts);
            float accum = 0f;
            float bestDist = float.MaxValue;
            float bestAlong = 0f;

            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[i + 1];
                Vector2 ab = b - a;
                float segLen = ab.magnitude;
                float t = segLen > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / (segLen * segLen)) : 0f;
                float d = Vector2.Distance(p, a + ab * t);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestAlong = total > 1e-4f ? (accum + segLen * t) / total : 0f;
                }
                accum += segLen;
            }
            along01 = bestAlong;
            return bestDist;
        }

        private static float ComputePolylineLength(Vector2[] pts)
        {
            float len = 0f;
            for (int i = 0; i < pts.Length - 1; i++) len += Vector2.Distance(pts[i], pts[i + 1]);
            return len;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  DEKORASI & MESH ORGANIK REALISTIS (100% NON-KOTAK & NON-BOLA POLOS)
        // ─────────────────────────────────────────────────────────────────────────
        private static void BuildSculptedCaveMouthDetails(
            Transform parent, Vector3 mouthPos, Vector3 dir, Vector3 side,
            CaveMaterialPack mats, Color glowColor, System.Random rng)
        {
            var root = new GameObject("CaveMouth_NaturalOutcrops");
            root.transform.SetParent(parent, false);
            root.transform.position = mouthPos;

            // 8 bongkah batu terjal terukir alami di kiri-kanan & atas bibir mulut gua (bukan PrimitiveType.Sphere!)
            for (int i = 0; i < 8; i++)
            {
                float frac = i / 7f;
                float ang = Mathf.Lerp(-0.04f, Mathf.PI + 0.04f, frac);
                Vector3 pos = mouthPos + side * (Mathf.Cos(ang) * 4.1f) + Vector3.up * Mathf.Max(-0.35f, Mathf.Sin(ang) * 3.2f) + dir * RandomRange(rng, 0.2f, 2.2f);
                pos.y = Mathf.Min(pos.y, SmoothMinecraftWorldGenerator.SampleHeight(pos.x, pos.z) + 0.55f);
                Mesh rockMesh = CreateSculptedBoulderMesh($"CaveMouthRock_{i}", 800 + i * 37,
                    RandomRange(rng, 1.35f, 1.95f), RandomRange(rng, 1.0f, 1.5f), RandomRange(rng, 1.4f, 2.1f));

                var go = new GameObject($"CaveMouthRock_{i}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(RandomRange(rng, -15f, 15f), RandomRange(rng, 0f, 360f), RandomRange(rng, -12f, 12f));
                go.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = (i % 3 == 0) ? mats.mossRock : mats.darkRock;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }

            // Gerbang penambang kayu alami + dua lentera di depan mulut gua agar jelas dari luar
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 postBase = mouthPos - dir * 1.8f + side * (s * 4.0f);
                float gY = SmoothMinecraftWorldGenerator.SampleHeight(postBase.x, postBase.z);
                postBase.y = gY;
                BuildMinerTorchPost(root.transform, postBase, dir, mats.timber, mats.torchFlame, glowColor);
            }

            // Sulur tanaman gantung di tepi lengkung atas mulut gua
            for (int v = 0; v < 5; v++)
            {
                float lat = Mathf.Lerp(-2.6f, 2.6f, v / 4f);
                Vector3 vinePos = mouthPos + side * lat + dir * 1.2f;
                vinePos.y = SmoothMinecraftWorldGenerator.SampleHeight(vinePos.x, vinePos.z) + 0.12f;
                BuildHangingVine(root.transform, vinePos, RandomRange(rng, 1.1f, 2.2f), mats.vine, 910 + v * 17);
            }
        }

        private static void BuildRavineProps(
            Transform parent, int ravineIdx, SmoothMinecraftWorldGenerator.RavineSpec rv,
            List<Collider> ravineCols, CaveMaterialPack mats, System.Random rng,
            bool hasLinkedSinkhole, SmoothMinecraftWorldGenerator.SinkholeSpec linkedSink,
            Vector3 sideCaveEnd, Vector2 spinePerp)
        {
            var decorRoot = new GameObject($"{rv.id}_GeologyAndProps");
            decorRoot.transform.SetParent(parent, false);

            // 1. Batang jembatan penyeberangan di tengah jurang agar bisa dilintasi dari atas maupun dilihat dari dasar!
            int midIdx = rv.spineXZ.Length / 2;
            Vector2 bridgeA2 = rv.spineXZ[midIdx - 1];
            Vector2 bridgeB2 = rv.spineXZ[midIdx];
            Vector2 bridgeCenter2 = Vector2.Lerp(bridgeA2, bridgeB2, 0.5f);
            Vector2 canyonDir = (bridgeB2 - bridgeA2).normalized;
            Vector2 spanAcross = new Vector2(-canyonDir.y, canyonDir.x);

            float hLeft = SmoothMinecraftWorldGenerator.SampleHeight(bridgeCenter2.x - spanAcross.x * (rv.halfWidth + 2f), bridgeCenter2.y - spanAcross.y * (rv.halfWidth + 2f));
            float hRight = SmoothMinecraftWorldGenerator.SampleHeight(bridgeCenter2.x + spanAcross.x * (rv.halfWidth + 2f), bridgeCenter2.y + spanAcross.y * (rv.halfWidth + 2f));
            Vector3 bridgeMid = new Vector3(bridgeCenter2.x, Mathf.Max(hLeft, hRight) - 0.1f, bridgeCenter2.y);

            if (ravineIdx == 0)
                BuildRavineLogFootbridge(decorRoot.transform, bridgeMid, new Vector3(spanAcross.x, 0f, spanAcross.y), rv.halfWidth * 2.55f, mats);
            else
                BuildNaturalStoneArchBridge(decorRoot.transform, bridgeMid, new Vector3(spanAcross.x, 0f, spanAcross.y), rv.halfWidth * 2.45f, mats, rng);

            // 2. Kolam / aliran sungai jernih di dasar jurang
            Vector2 poolPt2 = rv.spineXZ[rv.spineXZ.Length - 1];
            Vector3 ravinePoolPt = RaycastSurfaceDown(new Vector3(poolPt2.x, rv.floorY + 4f, poolPt2.y), ravineCols, new Vector3(poolPt2.x, rv.floorY, poolPt2.y));
            BuildOrganicWaterPool(decorRoot.transform, "Ravine_CanyonStreamPool", ravinePoolPt + Vector3.up * 0.12f, 5.2f, mats.water, rng);

            // 3. Bibir batu terukir & sulur tanaman gantung sepanjang tebing jurang atas
            for (int i = 1; i < rv.spineXZ.Length; i++)
            {
                Vector2 pt = rv.spineXZ[i];
                Vector2 segDir = (rv.spineXZ[i] - rv.spineXZ[i - 1]).normalized;
                Vector2 sideN = new Vector2(-segDir.y, segDir.x);

                foreach (float sideSign in new[] { -1f, 1f })
                {
                    float rimAng = Mathf.Atan2(sideN.y * sideSign, sideN.x * sideSign);
                    if (rng.NextDouble() < 0.78)
                    {
                        FindOpeningContourPoint(pt, rimAng, rv.halfWidth, RandomRange(rng, 2.0f, 3.2f), out Vector2 rockXZ);
                        float ry = SmoothMinecraftWorldGenerator.SampleTerrainSurfaceWithOpeningLip(rockXZ.x, rockXZ.y, out _);
                        float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(rockXZ.x, rockXZ.y, 1.2f);
                        Mesh rockMesh = CreateSculptedBoulderMesh($"RimBoulder_{i}_{sideSign}", 1400 + i * 29 + (int)sideSign,
                            RandomRange(rng, 0.95f, 1.55f), RandomRange(rng, 0.50f, 0.88f), RandomRange(rng, 1.0f, 1.6f));
                        var go = new GameObject($"RavineRimBoulder_{i}");
                        go.transform.SetParent(decorRoot.transform, false);
                        go.transform.position = new Vector3(rockXZ.x, ry - 0.30f - slopeDrop * 0.55f, rockXZ.y);
                        go.transform.rotation = Quaternion.Euler(RandomRange(rng, -6f, 6f), RandomRange(rng, 0f, 360f), RandomRange(rng, -6f, 6f));
                        go.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                        go.AddComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? mats.mossRock : mats.darkRock;
                    }

                    FindOpeningContourPoint(pt, rimAng, rv.halfWidth, -0.35f, out Vector2 vineXZ);
                    float vy = SmoothMinecraftWorldGenerator.SampleTerrainSurfaceWithOpeningLip(vineXZ.x, vineXZ.y, out _);
                    BuildHangingVine(decorRoot.transform, new Vector3(vineXZ.x, vy - 0.12f, vineXZ.y),
                        RandomRange(rng, 2.2f, 4.2f), mats.vine, 2000 + i * 31 + (sideSign > 0 ? 1 : 0));
                }

                // Obor & tambang di dasar dinding jurang
                Vector3 floorProbe = new Vector3(pt.x, rv.floorY + 2f, pt.y);
                Vector3 floorPt = RaycastSurfaceDown(floorProbe, ravineCols, floorProbe - Vector3.up * 2f);
                if (TryRaycastSideWall(floorPt + Vector3.up * 1.1f, new Vector3(sideN.x, 0f, sideN.y), 7f, ravineCols, out RaycastHit wHit))
                {
                    if (i % 2 == 1)
                        BuildMinerWallTorch(decorRoot.transform, wHit.point + wHit.normal * 0.10f, wHit.normal, mats.timber, mats.torchFlame);
                    SpawnRealisticOreVein(decorRoot.transform, $"Ravine_{ravineIdx}_{i}", wHit.point, wHit.normal,
                        ravineIdx == 0 ? (i >= 3 ? "gold_ore" : "iron_ore") : "coal", mats, rng);
                }
            }

            // 4. Ruang bawah tanah terhubung (Sinkhole_NgaraiTenggara atau grotto cabang)
            if (hasLinkedSinkhole)
            {
                float skRimY = SmoothMinecraftWorldGenerator.SampleHeight(linkedSink.centerXZ.x, linkedSink.centerXZ.y);
                Vector3 skFloor = RaycastSurfaceDown(new Vector3(linkedSink.centerXZ.x, rv.floorY + 3f, linkedSink.centerXZ.y), ravineCols, sideCaveEnd);
                BuildSunbeamGodRays(decorRoot.transform, new Vector3(linkedSink.centerXZ.x, skRimY + 0.5f, linkedSink.centerXZ.y), skFloor, linkedSink.radius * 0.7f, linkedSink.sunTint, mats.sunbeamShader);
                BuildSinkholeRimProps(decorRoot.transform, linkedSink.centerXZ, linkedSink.radius, mats, rng);
                ScatterDripstonesAndMinerals(decorRoot.transform, sideCaveEnd, 7.5f, 1, ravineCols, mats, rng);
            }
            else
            {
                ScatterDripstonesAndMinerals(decorRoot.transform, sideCaveEnd, 6.0f, 2, ravineCols, mats, rng);
            }
        }

        private static void FindOpeningContourPoint(Vector2 centerXZ, float ang, float approxRadius, float targetSdf, out Vector2 result)
        {
            float cosA = Mathf.Cos(ang);
            float sinA = Mathf.Sin(ang);
            float rLo = Mathf.Max(1.0f, approxRadius * 0.35f);
            float rHi = approxRadius * 2.15f + 5.0f;
            for (int iter = 0; iter < 10; iter++)
            {
                float rMid = (rLo + rHi) * 0.5f;
                float sdf = SmoothMinecraftWorldGenerator.EvaluateSurfaceOpeningSdf(centerXZ.x + cosA * rMid, centerXZ.y + sinA * rMid);
                if (sdf < targetSdf) rLo = rMid;
                else rHi = rMid;
            }
            float rFinal = (rLo + rHi) * 0.5f;
            result = new Vector2(centerXZ.x + cosA * rFinal, centerXZ.y + sinA * rFinal);
        }

        private static void BuildSinkholeRimProps(
            Transform parent, Vector2 centerXZ, float radius, CaveMaterialPack mats, System.Random rng)
        {
            var root = new GameObject("Sinkhole_RimGeology");
            root.transform.SetParent(parent, false);

            int rimRocks = 9;
            for (int i = 0; i < rimRocks; i++)
            {
                float ang = (i / (float)rimRocks) * Mathf.PI * 2f + RandomRange(rng, -0.18f, 0.18f);

                // Tempatkan bongkah batu kokoh di atas tanah mantap DI LUAR lengkungan bibir lubang (openSdf +1.9 .. +3.2m)
                FindOpeningContourPoint(centerXZ, ang, radius, RandomRange(rng, 1.9f, 3.2f), out Vector2 rockXZ);
                float y = SmoothMinecraftWorldGenerator.SampleTerrainSurfaceWithOpeningLip(rockXZ.x, rockXZ.y, out _);
                float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(rockXZ.x, rockXZ.y, 1.1f);

                float rx = RandomRange(rng, 0.85f, 1.45f);
                float ry = RandomRange(rng, 0.45f, 0.80f);
                float rz = RandomRange(rng, 0.90f, 1.50f);
                Mesh rockMesh = CreateSculptedBoulderMesh($"SinkRimRock_{i}", 3100 + i * 43, rx, ry, rz);

                var go = new GameObject($"SinkRimRock_{i}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(rockXZ.x, y - 0.28f - slopeDrop * 0.55f, rockXZ.y);
                go.transform.rotation = Quaternion.Euler(RandomRange(rng, -8f, 8f), RandomRange(rng, 0f, 360f), RandomRange(rng, -8f, 8f));
                go.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = (i % 2 == 0) ? mats.mossRock : mats.darkRock;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                // Sulur hijau halus menjuntai tepat dari bibir dalam tebing batu (openSdf = -0.35m) ke dalam lubang
                if (i % 2 == 0)
                {
                    FindOpeningContourPoint(centerXZ, ang + 0.15f, radius, -0.35f, out Vector2 vineXZ);
                    float vy = SmoothMinecraftWorldGenerator.SampleTerrainSurfaceWithOpeningLip(vineXZ.x, vineXZ.y, out _);
                    BuildHangingVine(root.transform, new Vector3(vineXZ.x, vy - 0.12f, vineXZ.y), RandomRange(rng, 2.2f, 4.4f), mats.vine, 3400 + i);
                }
            }
        }

        private static void ScatterDripstonesAndMinerals(
            Transform parent, Vector3 center, float radius, int themeIndex,
            List<Collider> caveColliders, CaveMaterialPack mats, System.Random rng)
        {
            var group = new GameObject("Cavern_DripstonesAndMinerals");
            group.transform.SetParent(parent, false);

            // 1. Stalaktit beralur dari langit-langit & stalagmit dari lantai (tanpa bola-bola bertumpuk!)
            for (int i = 0; i < 12; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rad = RandomRange(rng, 2.4f, radius * 0.92f);
                Vector3 probe = center + new Vector3(Mathf.Cos(ang) * rad, 3.5f, Mathf.Sin(ang) * rad);

                if (TryRaycastCeiling(probe, 11f, caveColliders, out RaycastHit ceilHit) && ceilHit.normal.y < -0.45f)
                {
                    float len = RandomRange(rng, 1.15f, 2.75f);
                    Mesh stalMesh = CreateTaperedDripstoneMesh(5000 + i * 29, len, RandomRange(rng, 0.22f, 0.42f), hangingDown: true);
                    var go = new GameObject($"Stalactite_{i}");
                    go.transform.SetParent(group.transform, false);
                    go.transform.position = ceilHit.point + Vector3.up * 0.14f;
                    go.AddComponent<MeshFilter>().sharedMesh = stalMesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mats.dripstone;
                }

                if (i % 2 == 0 && TryRaycastFloorHit(probe, 9f, caveColliders, out RaycastHit flHit) && flHit.normal.y > 0.72f)
                {
                    float len = RandomRange(rng, 0.85f, 1.95f);
                    Mesh stagMesh = CreateTaperedDripstoneMesh(5600 + i * 31, len, RandomRange(rng, 0.24f, 0.44f), hangingDown: false);
                    var go = new GameObject($"Stalagmite_{i}");
                    go.transform.SetParent(group.transform, false);
                    go.transform.position = flHit.point - Vector3.up * 0.12f;
                    go.AddComponent<MeshFilter>().sharedMesh = stagMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mats.dripstone;
                }
            }

            // 2. Urat bijih tambang realistis + klaster kristal berfaset tajam (heksagonal)
            string[] themeOres = themeIndex switch
            {
                0 => new[] { "coal", "iron_ore", "gold_ore" },
                1 => new[] { "iron_ore", "gold_ore", "diamond" },
                _ => new[] { "emerald", "crystal_ore", "iron_ore" }
            };

            for (int k = 0; k < 6; k++)
            {
                float ang = (k / 6f) * Mathf.PI * 2f + 0.35f;
                Vector3 dirOut = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 rayFrom = center + Vector3.up * 1.4f + dirOut * 2.0f;

                Vector3 spawnPos;
                Vector3 spawnNorm;
                if (TryRaycastSideWall(rayFrom, dirOut, radius + 3f, caveColliders, out RaycastHit wHit))
                {
                    spawnPos = wHit.point;
                    spawnNorm = wHit.normal;
                }
                else
                {
                    Vector3 fProbe = center + dirOut * (radius * 0.65f) + Vector3.up * 3f;
                    spawnPos = RaycastSurfaceDown(fProbe, caveColliders, center + dirOut * (radius * 0.65f));
                    spawnNorm = Vector3.up;
                }

                string itemId = themeOres[k % themeOres.Length];
                SpawnRealisticOreVein(group.transform, $"Dome_{themeIndex}_{k}", spawnPos, spawnNorm, itemId, mats, rng);

                if (k % 2 == 0)
                {
                    Material gemMat = themeIndex == 0 ? mats.iron : (themeIndex == 1 ? mats.diamond : (k % 4 == 0 ? mats.emerald : mats.amethyst));
                    BuildCrystalCluster(group.transform, spawnPos + spawnNorm * 0.08f, spawnNorm, gemMat, 6100 + k * 41, rng);
                }
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  PROSEDURAL MESH GENERATORS (BATU TERUKIR, STALAKTIT, KRISTAL, KOLAM, SULUR)
        // ─────────────────────────────────────────────────────────────────────────

        /// <summary>Bongkah batu terukir dari oktahedron tesselasi + displacement Voronoi/Perlin kasar.</summary>
        private static Mesh CreateSculptedBoulderMesh(string name, int seed, float rx, float ry, float rz)
        {
            // Bangun grid silinder-kutub halus atau subdivided box-sphere lalu deformasi organik tajam
            const int segsU = 12;
            const int segsV = 8;
            var rawVerts = new Vector3[(segsV + 1) * (segsU + 1)];
            var verts = new List<Vector3>(segsV * segsU * 6);
            var tris = new List<int>(segsV * segsU * 6);
            var uvs = new List<Vector2>(segsV * segsU * 6);

            for (int v = 0; v <= segsV; v++)
            {
                float phi = (v / (float)segsV) * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);
                for (int u = 0; u <= segsU; u++)
                {
                    float theta = (u / (float)segsU) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(sinPhi * Mathf.Cos(theta), cosPhi, sinPhi * Mathf.Sin(theta));

                    // Noise 3D-pseudo beroktaf sehingga tidak menyerupai bola mulus
                    float n1 = Mathf.PerlinNoise(seed * 0.13f + dir.x * 1.9f + dir.y * 1.1f, seed * 0.29f + dir.z * 1.9f - dir.y * 0.9f);
                    float n2 = Mathf.PerlinNoise(seed * 0.41f + dir.x * 4.2f, seed * 0.57f + dir.z * 4.2f + dir.y * 3.5f);
                    float ridge = 1f - Mathf.Abs(n1 * 2f - 1f);
                    float disp = 0.72f + ridge * 0.34f + (n2 - 0.5f) * 0.22f;

                    Vector3 p = new Vector3(dir.x * rx * disp, dir.y * ry * disp, dir.z * rz * disp);
                    // Datarkan sedikit bagian alas bawah batu agar kokoh tertanam
                    if (p.y < -ry * 0.45f) p.y = Mathf.Lerp(p.y, -ry * 0.45f, 0.55f);
                    rawVerts[v * (segsU + 1) + u] = p;
                }
            }

            // Faceted geological faces (winding CW outward + kutub atas & bawah tertutup rapat 100% kedap!)
            for (int v = 0; v < segsV; v++)
            {
                for (int u = 0; u < segsU; u++)
                {
                    Vector3 a = rawVerts[v * (segsU + 1) + u];
                    Vector3 b = rawVerts[(v + 1) * (segsU + 1) + u];
                    Vector3 c = rawVerts[(v + 1) * (segsU + 1) + (u + 1)];
                    Vector3 d = rawVerts[v * (segsU + 1) + (u + 1)];

                    if (v < segsV - 1) AddFlatTri(verts, uvs, tris, a, c, b);
                    if (v > 0) AddFlatTri(verts, uvs, tris, a, d, c);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Stalaktit/Stalagmit limestone beralur panjang meruncing organik (tanpa bola bertumpuk).</summary>
        private static Mesh CreateTaperedDripstoneMesh(int seed, float length, float baseRadius, bool hangingDown)
        {
            const int rings = 7;
            const int radSegs = 9;
            float dirY = hangingDown ? -1f : 1f;

            var verts = new Vector3[(rings + 1) * (radSegs + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new List<int>(rings * radSegs * 6);

            float bendX = ((seed % 7) - 3) * 0.025f;
            float bendZ = (((seed / 7) % 7) - 3) * 0.025f;

            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float y = dirY * t * length;
                float taper = Mathf.Pow(1f - t * 0.94f, 1.35f);
                float offsetX = bendX * (t * t) * length;
                float offsetZ = bendZ * (t * t) * length;

                for (int s = 0; s <= radSegs; s++)
                {
                    float a = (s / (float)radSegs) * Mathf.PI * 2f;
                    // Alur vertikal khas batu tetes kapur (dripstone flutes)
                    float flute = 1f + 0.16f * Mathf.Sin(a * 4f + seed) + 0.12f * (Mathf.PerlinNoise(seed * 0.2f + t * 2.5f, a) - 0.5f);
                    float rad = baseRadius * taper * flute;
                    int idx = r * (radSegs + 1) + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rad + offsetX, y, Mathf.Sin(a) * rad + offsetZ);
                    uvs[idx] = new Vector2(s / (float)radSegs, t);
                }
            }

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < radSegs; s++)
                {
                    int i00 = r * (radSegs + 1) + s;
                    int i01 = i00 + 1;
                    int i10 = (r + 1) * (radSegs + 1) + s;
                    int i11 = i10 + 1;

                    if (hangingDown)
                    {
                        tris.Add(i00); tris.Add(i01); tris.Add(i11);
                        tris.Add(i00); tris.Add(i11); tris.Add(i10);
                    }
                    else
                    {
                        tris.Add(i00); tris.Add(i10); tris.Add(i11);
                        tris.Add(i00); tris.Add(i11); tris.Add(i01);
                    }
                }
            }

            var mesh = new Mesh { name = hangingDown ? "Dripstone_Stalactite" : "Dripstone_Stalagmite" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Prisma kristal kuarsa berfaset 6 sisi dengan ujung piramida tajam (flat-shaded berkilau).</summary>
        private static Mesh CreateFacetedCrystalMesh(float height, float radius)
        {
            const int sides = 6;
            float shoulderY = height * 0.72f;
            float topRad = radius * 0.78f;

            var verts = new List<Vector3>(sides * 9);
            var uvs = new List<Vector2>(sides * 9);
            var tris = new List<int>(sides * 9);

            Vector3 tip = new Vector3(0f, height, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRad, shoulderY, Mathf.Sin(a0) * topRad);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRad, shoulderY, Mathf.Sin(a1) * topRad);

                AddFlatTri(verts, uvs, tris, b0, t0, t1);
                AddFlatTri(verts, uvs, tris, b0, t1, b1);
                AddFlatTri(verts, uvs, tris, t0, tip, t1);
            }

            var mesh = new Mesh { name = "CrystalPrismMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildCrystalCluster(Transform parent, Vector3 pos, Vector3 normal, Material gemMat, int seed, System.Random rng)
        {
            var cluster = new GameObject("CaveCrystalCluster");
            cluster.transform.SetParent(parent, false);
            cluster.transform.position = pos;
            cluster.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);

            int shards = 4;
            for (int i = 0; i < shards; i++)
            {
                float h = i == 0 ? RandomRange(rng, 1.0f, 1.55f) : RandomRange(rng, 0.45f, 0.95f);
                float r = h * RandomRange(rng, 0.16f, 0.22f);
                var shard = new GameObject($"CrystalShard_{i}");
                shard.transform.SetParent(cluster.transform, false);
                float ang = (i / (float)shards) * Mathf.PI * 2f + (seed % 7);
                shard.transform.localPosition = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(ang) * 0.22f, -0.04f, Mathf.Sin(ang) * 0.22f);
                shard.transform.localRotation = Quaternion.Euler(i == 0 ? 6f : RandomRange(rng, 18f, 38f), ang * Mathf.Rad2Deg, 0f);
                shard.AddComponent<MeshFilter>().sharedMesh = CreateFacetedCrystalMesh(h, r);
                shard.AddComponent<MeshRenderer>().sharedMaterial = gemMat;
            }
        }

        private static void SpawnRealisticOreVein(
            Transform parent, string suffix, Vector3 pos, Vector3 normal, string itemId, CaveMaterialPack mats, System.Random rng)
        {
            (string prompt, Material oreMat, bool crystal) info = itemId switch
            {
                "coal"        => ("Tekan E / Tahan Klik Kiri (Beliung): Tambang Batu Bara", mats.coal, false),
                "iron_ore"    => ("Tekan E / Tahan Klik Kiri (Beliung): Tambang Bijih Besi", mats.iron, false),
                "gold_ore"    => ("Tekan E / Tahan Klik Kiri (Beliung): Tambang Bijih Emas", mats.gold, false),
                "diamond"     => ("Tekan E / Tahan Klik Kiri (Beliung): Tambang Berlian Biru", mats.diamond, true),
                "emerald"     => ("Tekan E / Tahan Klik Kiri (Beliung): Tambang Zamrud Hijau", mats.emerald, true),
                _             => ("Tekan E / Tahan Klik Kiri (Beliung): Tambang Kristal Amethyst", mats.amethyst, true)
            };

            var host = new GameObject($"OreVein_{itemId}_{suffix}");
            host.transform.SetParent(parent, false);
            host.transform.position = pos + normal * 0.14f;
            host.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, RandomRange(rng, 0f, 360f), 0f);

            Mesh rockHost = CreateSculptedBoulderMesh($"OreHost_{suffix}", (suffix.GetHashCode() & 0x7FFFFFFF) % 9973, 0.72f, 0.52f, 0.68f);
            host.AddComponent<MeshFilter>().sharedMesh = rockHost;
            host.AddComponent<MeshRenderer>().sharedMaterial = mats.darkRock;
            var mc = host.AddComponent<MeshCollider>();
            mc.sharedMesh = rockHost;

            int nuggets = info.crystal ? 4 : 5;
            for (int n = 0; n < nuggets; n++)
            {
                float a = (n / (float)nuggets) * Mathf.PI * 2f;
                var nug = new GameObject("OreDeposit");
                nug.transform.SetParent(host.transform, false);
                nug.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.28f, 0.24f + (n % 2) * 0.08f, Mathf.Sin(a) * 0.28f);
                nug.transform.localRotation = Quaternion.Euler(info.crystal ? 24f : 12f * n, n * 71f, info.crystal ? 14f : 0f);
                Mesh nugMesh = info.crystal
                    ? CreateFacetedCrystalMesh(RandomRange(rng, 0.34f, 0.54f), 0.11f)
                    : CreateSculptedBoulderMesh($"OreChunk_{n}", 8000 + n * 53, 0.19f, 0.15f, 0.18f);
                nug.AddComponent<MeshFilter>().sharedMesh = nugMesh;
                nug.AddComponent<MeshRenderer>().sharedMaterial = info.oreMat;
            }

            var pickup = host.AddComponent<ResourcePickup>();
            pickup.itemId = itemId;
            pickup.amount = info.crystal ? 1 : 2;
            pickup.prompt = info.prompt;
        }

        /// <summary>Kolam air bertepi Perlin organik (tanpa silinder kaku).</summary>
        private static void BuildOrganicWaterPool(Transform parent, string name, Vector3 pos, float baseRadius, Material waterMat, System.Random rng)
        {
            const int rings = 6;
            const int segs = 28;
            int seed = rng.Next(1, 9000);

            var verts = new Vector3[1 + rings * segs];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var uv1s = new Vector2[verts.Length];
            var tris = new List<int>(segs * 3 + (rings - 1) * segs * 6);

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);
            uv1s[0] = Vector2.zero;

            for (int r = 1; r <= rings; r++)
            {
                float fr = r / (float)rings;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float warp = 0.78f + 0.36f * Mathf.PerlinNoise(seed * 0.1f + Mathf.Cos(a) * 1.4f, seed * 0.1f + Mathf.Sin(a) * 1.4f);
                    float rad = baseRadius * fr * warp;
                    int idx = 1 + (r - 1) * segs + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f * fr, 0.5f + Mathf.Sin(a) * 0.5f * fr);
                    uv1s[idx] = new Vector2(Mathf.Clamp01((fr - 0.55f) / 0.45f), 0f);
                }
            }

            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                tris.Add(0); tris.Add(1 + next); tris.Add(1 + s);
            }
            for (int r = 1; r < rings; r++)
            {
                int off0 = 1 + (r - 1) * segs;
                int off1 = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int next = (s + 1) % segs;
                    tris.Add(off0 + s); tris.Add(off0 + next); tris.Add(off1 + next);
                    tris.Add(off0 + s); tris.Add(off1 + next); tris.Add(off1 + s);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv1s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (waterMat != null) mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildRavineLogFootbridge(Transform parent, Vector3 midPos, Vector3 spanDir, float length, CaveMaterialPack mats)
        {
            var bridge = new GameObject("Ravine_TimberBridge");
            bridge.transform.SetParent(parent, false);
            bridge.transform.position = midPos;
            Vector3 fwd = new Vector3(spanDir.x, 0f, spanDir.z).normalized;
            bridge.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

            // Dua batang kayu bundar utama (Cylinder murni bukan kubus papan biasa)
            foreach (float sx in new[] { -0.82f, 0.82f })
            {
                var logGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                logGo.name = "BridgeStringerLog";
                logGo.transform.SetParent(bridge.transform, false);
                logGo.transform.localPosition = new Vector3(sx, -0.06f, 0f);
                logGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                logGo.transform.localScale = new Vector3(0.32f, length * 0.52f, 0.32f);
                logGo.GetComponent<Renderer>().sharedMaterial = mats.timber;
                UnityEngine.Object.DestroyImmediate(logGo.GetComponent<Collider>());
            }

            // Susunan belahan kayu gelondongan melintang mengikuti sedikit lengkungan alami + 1 BoxCollider rata agar nyaman dilewati!
            int planks = Mathf.Max(10, Mathf.RoundToInt(length / 0.58f));
            for (int i = 0; i < planks; i++)
            {
                float t = i / (float)(planks - 1);
                float z = Mathf.Lerp(-length * 0.48f, length * 0.48f, t);
                float archY = Mathf.Sin(t * Mathf.PI) * 0.35f;
                var slat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                slat.name = $"BridgeLog_{i}";
                slat.transform.SetParent(bridge.transform, false);
                slat.transform.localPosition = new Vector3(0f, archY + 0.08f, z);
                slat.transform.localRotation = Quaternion.Euler(0f, (i % 3 - 1) * 2.5f, 90f);
                slat.transform.localScale = new Vector3(0.18f, 1.15f, 0.28f);
                slat.GetComponent<Renderer>().sharedMaterial = (i % 4 == 0) ? mats.mossRock : mats.timber;
                UnityEngine.Object.DestroyImmediate(slat.GetComponent<Collider>());
            }

            var walkCol = bridge.AddComponent<BoxCollider>();
            walkCol.center = new Vector3(0f, 0.26f, 0f);
            walkCol.size = new Vector3(2.25f, 0.45f, length);
        }

        private static void BuildNaturalStoneArchBridge(Transform parent, Vector3 midPos, Vector3 spanDir, float length, CaveMaterialPack mats, System.Random rng)
        {
            var arch = new GameObject("Ravine_NaturalStoneArch");
            arch.transform.SetParent(parent, false);
            arch.transform.position = midPos;
            Vector3 fwd = new Vector3(spanDir.x, 0f, spanDir.z).normalized;
            arch.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

            int stones = 11;
            for (int i = 0; i < stones; i++)
            {
                float t = i / (float)(stones - 1);
                float z = Mathf.Lerp(-length * 0.48f, length * 0.48f, t);
                float archY = Mathf.Sin(t * Mathf.PI) * 0.95f - 0.15f;
                float thick = Mathf.Lerp(1.5f, 0.95f, Mathf.Sin(t * Mathf.PI));
                Mesh stoneMesh = CreateSculptedBoulderMesh($"ArchRib_{i}", 7100 + i * 29, 1.55f, thick, 1.35f);

                var sg = new GameObject($"ArchRib_{i}");
                sg.transform.SetParent(arch.transform, false);
                sg.transform.localPosition = new Vector3(0f, archY, z);
                sg.transform.localRotation = Quaternion.Euler(RandomRange(rng, -5f, 5f), i * 33f, RandomRange(rng, -4f, 4f));
                sg.AddComponent<MeshFilter>().sharedMesh = stoneMesh;
                sg.AddComponent<MeshRenderer>().sharedMaterial = (i % 3 == 0) ? mats.mossRock : mats.darkRock;
                var mc = sg.AddComponent<MeshCollider>();
                mc.sharedMesh = stoneMesh;
            }
        }

        private static void BuildHangingVine(Transform parent, Vector3 topPos, float length, Material vineMat, int seed)
        {
            // Rumpun 3 untai sulur ramping berdaun organik (tanpa pita hitam lebar & tanpa bayangan kasar!)
            var verts = new List<Vector3>(180);
            var uvs = new List<Vector2>(180);
            var tris = new List<int>(320);

            void AddDoubleSidedQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            }

            for (int strand = 0; strand < 3; strand++)
            {
                float strandLen = length * (strand == 0 ? 1.0f : (strand == 1 ? 0.72f : 0.54f));
                float offX = (strand - 1) * 0.22f;
                float offZ = ((strand % 2) * 2 - 1) * 0.14f;
                int segs = 7;

                Vector3 prevL = Vector3.zero, prevR = Vector3.zero;
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float w = Mathf.Lerp(0.032f, 0.012f, t);
                    float sx = offX + Mathf.Sin(t * 4.5f + seed + strand * 1.9f) * 0.07f;
                    float sz = offZ + Mathf.Cos(t * 3.8f + seed + strand * 1.3f) * 0.07f;
                    float sy = -t * strandLen;
                    Vector3 curL = new Vector3(sx - w, sy, sz);
                    Vector3 curR = new Vector3(sx + w, sy, sz);

                    if (s > 0)
                    {
                        AddDoubleSidedQuad(prevL, prevR, curR, curL);
                        // Helai daun kecil berselang-seling kiri & kanan di sepanjang batang sulur
                        float leafSide = ((s + strand) % 2 == 0) ? 1f : -1f;
                        Vector3 stem = new Vector3(sx, sy + 0.06f, sz);
                        Vector3 tip  = stem + new Vector3(leafSide * 0.16f, -0.14f, (strand - 1) * 0.05f);
                        Vector3 upE  = stem + new Vector3(leafSide * 0.08f, -0.02f, 0.05f);
                        Vector3 dnE  = stem + new Vector3(leafSide * 0.08f, -0.11f, -0.05f);
                        AddDoubleSidedQuad(stem, upE, tip, dnE);
                    }
                    prevL = curL;
                    prevR = curR;
                }
            }

            var mesh = new Mesh { name = "HangingVineCluster" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("HangingVine");
            go.transform.SetParent(parent, false);
            go.transform.position = topPos;
            go.transform.rotation = Quaternion.Euler(0f, (seed * 53) % 360, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = vineMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void BuildSunbeamGodRays(
            Transform parent, Vector3 topPos, Vector3 bottomPos, float topRadius, Color sunTint, Shader shader)
        {
            // Pencahayaan lubang langit alami tanpa kerucut/silinder kuning kaku:
            // cahaya matahari asli menembus lubang terbuka, diperkaya pantulan lembut di dasar kubah & air kolam!
            var bounceGo = new GameObject("Skylight_BounceLight");
            bounceGo.transform.SetParent(parent, false);
            bounceGo.transform.position = bottomPos + Vector3.up * 4.2f;
            var lt = bounceGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = Color.Lerp(Color.white, sunTint, 0.45f);
            lt.intensity = 2.6f;
            lt.range = 26f;
            lt.shadows = LightShadows.None;

            var waterGlowGo = new GameObject("Skylight_LagoonReflectLight");
            waterGlowGo.transform.SetParent(parent, false);
            waterGlowGo.transform.position = bottomPos + Vector3.up * 1.4f;
            var wlt = waterGlowGo.AddComponent<Light>();
            wlt.type = LightType.Point;
            wlt.color = new Color(0.55f, 0.88f, 0.96f);
            wlt.intensity = 1.15f;
            wlt.range = 16f;
            wlt.shadows = LightShadows.None;
        }

        private static void BuildMinerTorchPost(Transform parent, Vector3 basePos, Vector3 dir, Material timberMat, Material flameMat, Color glowColor)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "CaveEntrance_TorchPost";
            post.transform.SetParent(parent, false);
            post.transform.position = basePos + Vector3.up * 1.1f;
            post.transform.localScale = new Vector3(0.16f, 1.15f, 0.16f);
            post.GetComponent<Renderer>().sharedMaterial = timberMat;

            var flame = new GameObject("TorchFlameMesh");
            flame.transform.SetParent(parent, false);
            flame.transform.position = basePos + Vector3.up * 2.25f;
            flame.AddComponent<MeshFilter>().sharedMesh = CreateFacetedCrystalMesh(0.42f, 0.14f);
            flame.AddComponent<MeshRenderer>().sharedMaterial = flameMat;

            var lGo = new GameObject("MouthTorchLight");
            lGo.transform.SetParent(parent, false);
            lGo.transform.position = basePos + Vector3.up * 2.5f;
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = Color.Lerp(new Color(1f, 0.64f, 0.22f), glowColor, 0.25f);
            lt.intensity = 2.0f;
            lt.range = 16f;
            lt.shadows = LightShadows.None;
        }

        private static void BuildMinerWallTorch(Transform parent, Vector3 pos, Vector3 wallNormal, Material timberMat, Material flameMat)
        {
            var holder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            holder.name = "WallTorch";
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.LookRotation(wallNormal, Vector3.up) * Quaternion.Euler(28f, 0f, 0f);
            holder.transform.localScale = new Vector3(0.08f, 0.36f, 0.08f);
            holder.GetComponent<Renderer>().sharedMaterial = timberMat;
            UnityEngine.Object.DestroyImmediate(holder.GetComponent<Collider>());

            Vector3 tipPos = pos + Vector3.up * 0.28f + wallNormal * 0.16f;
            var ember = new GameObject("TorchEmber");
            ember.transform.SetParent(parent, false);
            ember.transform.position = tipPos;
            ember.AddComponent<MeshFilter>().sharedMesh = CreateFacetedCrystalMesh(0.30f, 0.10f);
            ember.AddComponent<MeshRenderer>().sharedMaterial = flameMat;

            var lGo = new GameObject("CaveTorchLight");
            lGo.transform.SetParent(parent, false);
            lGo.transform.position = tipPos + wallNormal * 0.22f;
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.65f, 0.24f);
            lt.intensity = 1.65f;
            lt.range = 15f;
            lt.shadows = LightShadows.None;
        }

        private static void BuildWoodenMineBrace(Transform parent, Vector3 floorPos, Vector3 dir, Vector3 side, Material timberMat)
        {
            var brace = new GameObject("MinerTimberBrace");
            brace.transform.SetParent(parent, false);
            brace.transform.position = floorPos;
            brace.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            foreach (float s in new[] { -2.15f, 2.15f })
            {
                var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                col.name = "MinePost";
                col.transform.SetParent(brace.transform, false);
                col.transform.localPosition = new Vector3(s, 1.8f, 0f);
                col.transform.localScale = new Vector3(0.20f, 1.85f, 0.20f);
                col.GetComponent<Renderer>().sharedMaterial = timberMat;
            }
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "MineCrossBeam";
            beam.transform.SetParent(brace.transform, false);
            beam.transform.localPosition = new Vector3(0f, 3.6f, 0f);
            beam.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            beam.transform.localScale = new Vector3(0.22f, 2.35f, 0.22f);
            beam.GetComponent<Renderer>().sharedMaterial = timberMat;
            UnityEngine.Object.DestroyImmediate(beam.GetComponent<Collider>());
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  RAYCAST & GEOMETRY UTILITIES
        // ─────────────────────────────────────────────────────────────────────────
        private static void AddFlatTri(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            uvs.Add(new Vector2(a.x * 0.5f, a.z * 0.5f));
            uvs.Add(new Vector2(b.x * 0.5f, b.z * 0.5f));
            uvs.Add(new Vector2(c.x * 0.5f, c.z * 0.5f));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private static Vector3 RaycastSurfaceDown(Vector3 origin, List<Collider> colliders, Vector3 fallback)
        {
            return TryRaycastFloorHit(origin, 16f, colliders, out RaycastHit hit) ? hit.point : fallback;
        }

        private static bool TryRaycastFloorHit(Vector3 origin, float maxDist, List<Collider> colliders, out RaycastHit bestHit)
        {
            var ray = new Ray(origin, Vector3.down);
            bestHit = default;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < colliders.Count; i++)
            {
                if (colliders[i] == null) continue;
                if (colliders[i].Raycast(ray, out RaycastHit hit, maxDist) && hit.distance < best)
                {
                    best = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private static bool TryRaycastCeiling(Vector3 origin, float maxDist, List<Collider> colliders, out RaycastHit bestHit)
        {
            var ray = new Ray(origin, Vector3.up);
            bestHit = default;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < colliders.Count; i++)
            {
                if (colliders[i] == null) continue;
                if (colliders[i].Raycast(ray, out RaycastHit hit, maxDist) && hit.distance < best)
                {
                    best = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private static bool TryRaycastSideWall(Vector3 origin, Vector3 dir, float maxDist, List<Collider> colliders, out RaycastHit bestHit)
        {
            var ray = new Ray(origin, dir.normalized);
            bestHit = default;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < colliders.Count; i++)
            {
                if (colliders[i] == null) continue;
                if (colliders[i].Raycast(ray, out RaycastHit hit, maxDist) && hit.distance < best)
                {
                    best = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private static Material MakeLitMat(string name, Shader shader, Color albedo, float smooth, float metal, Color emission)
        {
            var m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", albedo);
            if (m.HasProperty("_Color")) m.SetColor("_Color", albedo);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (emission.maxColorComponent > 0.01f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            m.enableInstancing = true;
            return m;
        }

        private static float SmoothStep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float RandomRange(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
