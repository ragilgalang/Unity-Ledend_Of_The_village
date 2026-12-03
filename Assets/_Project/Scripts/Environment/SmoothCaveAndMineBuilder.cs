using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eldara
{
    /// <summary>
    /// Membangun jaringan Gua Alami & Tambang Bawah Tanah 3D Halus (100% Tanpa Kotak / Non-Voxel)
    /// ala dunia Minecraft yang menembus dari lereng bukit permukaan (Y = 0) turun ke lapisan batu dalam (Y = -23m).
    /// Lengkap dengan stalaktit, stalagmit, obor penambang, kristal bercahaya, kolam bawah tanah,
    /// serta urat bijih tambang interaktif (Batu Bara, Besi, Emas, Berlian, Zamrud, Amethyst).
    /// </summary>
    public static class SmoothCaveAndMineBuilder
    {
        public const string CavesRootName = "--- MINECRAFT SMOOTH CAVES ---";

        public static GameObject BuildAllUndergroundCaves(Material caveRockMat, Material waterMat)
        {
            var old = GameObject.Find(CavesRootName);
            while (old != null)
            {
                if (Application.isPlaying) Object.Destroy(old);
                else Object.DestroyImmediate(old);
                old = GameObject.Find(CavesRootName);
            }

            // Semua goa dihilangkan sesuai permintaan pemain — tidak membuat objek/mesh goa baru.
            return null;
        }

        private static void BuildSingleCaveNetwork(
            Transform parent, int caveIndex, SmoothMinecraftWorldGenerator.CaveEntranceSpec spec, System.Random rng,
            Material caveRockMat, Material matDarkRock, Material matTimber, Material waterMat,
            Material matCoal, Material matIron, Material matGold, Material matDiamond, Material matEmerald, Material matAmethyst, Material matTorchGlow)
        {
            var caveGroup = new GameObject(spec.id);
            caveGroup.transform.SetParent(parent, false);

            Vector3 dir = new Vector3(spec.inwardDirXZ.x, 0f, spec.inwardDirXZ.y).normalized;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            Vector3 mouthBase = new Vector3(spec.entranceXZ.x, 0f, spec.entranceXZ.y);

            // 1. Gerbang Batu Alami Melengkung (Archway) di Mulut Gua Permukaan + Obor Penanda
            BuildNaturalArchMouth(caveGroup.transform, mouthBase, dir, side, matDarkRock, matTimber, matTorchGlow, spec.themeColor);

            // 2. Bangun Gua 3D Volumetrik Halus memakai Surface Nets (CaveSettings + CaveDensity + CaveChunk)
            var settings = new CaveSettings
            {
                seed = 12345 + caveIndex * 101,
                floorY = -28f,
                cheeseScale = 0.042f,
                cheeseThreshold = 0.18f,
                cheeseVerticalSquash = 1.45f,
                tunnelScale = 0.028f,
                tunnelThickness = 0.11f,
                caveStrength = 26f
            };

            Vector3 zoneCenter = mouthBase + dir * 24f;
            Vector2 zoneCenterXZ = new Vector2(zoneCenter.x, zoneCenter.z);
            Vector3 rampA = mouthBase - dir * 0.5f + Vector3.up * 2.35f;
            Vector3 rampB = mouthBase + dir * 24.0f - Vector3.up * 11.5f;

            CaveDensity baseDensity = null;
            baseDensity = new CaveDensity(settings, (x, y, z) =>
            {
                Vector3 p = new Vector3(x, y, z);
                float terrainH = SmoothMinecraftWorldGenerator.SampleHeight(x, z);

                // Semua batas memakai fungsi jarak kontinu (tanpa if-jump) agar Surface Nets 100% mulus!
                float dZone = Vector2.Distance(new Vector2(x, z), zoneCenterXZ);
                float zoneWall = (dZone - 29f) * 1.2f;             // > 0 di luar radius 29m
                float surfaceCap = (terrainH - 0.35f) - y;         // <= 0 di atas permukaan tanah (bebas dinding penutup di mulut!)
                float ceilingWall = (y - (terrainH - 2.2f)) * 1.4f; // > 0 di atas langit-langit gua bawah tanah

                // Terowongan masuk landai (radius 2.85m, lantai di Y ~ -0.4m menyambung mulus ke Y=0)
                float dRamp = DistancePointToSegment(p, rampA, rampB) - 2.85f;

                // Gua besar (cheese caves) + lorong berkelok (spaghetti tunnels) di bawah tanah
                float caveNoise = baseDensity.SampleCaveCarve(x, y, z);
                float caveBody = Mathf.Max(caveNoise, Mathf.Max(zoneWall, ceilingWall));

                float density = Mathf.Min(surfaceCap, Mathf.Min(dRamp, caveBody));
                return Mathf.Max(density, settings.floorY - y);
            });

            // Lantai batu penghubung di ambang mulut gua agar pemain tidak pernah jatuh di celah sambungan terrain
            var entryFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            entryFloor.name = $"{spec.id}_EntryRampFloor";
            entryFloor.transform.SetParent(caveGroup.transform, false);
            entryFloor.transform.position = mouthBase + dir * 2.2f - Vector3.up * 0.35f;
            entryFloor.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(18f, 0f, 0f);
            entryFloor.transform.localScale = new Vector3(5.6f, 0.8f, 7.2f);
            entryFloor.GetComponent<Renderer>().sharedMaterial = matDarkRock;

            // Bangun chunk Surface Nets (ukuran 16x16x16) melingkupi seluruh volume gua ini
            const int chunkSize = 16;
            int minCX = Mathf.FloorToInt((zoneCenter.x - 34f) / chunkSize);
            int maxCX = Mathf.FloorToInt((zoneCenter.x + 34f) / chunkSize);
            int minCZ = Mathf.FloorToInt((zoneCenter.z - 34f) / chunkSize);
            int maxCZ = Mathf.FloorToInt((zoneCenter.z + 34f) / chunkSize);
            int minCY = -2; // -32m
            int maxCY = 0;  // +16m

            var chunksRoot = new GameObject($"{spec.id}_SurfaceNetsChunks");
            chunksRoot.transform.SetParent(caveGroup.transform, false);

            var chunkColliders = new List<Collider>();
            for (int cx = minCX; cx <= maxCX; cx++)
            {
                for (int cz = minCZ; cz <= maxCZ; cz++)
                {
                    for (int cy = minCY; cy <= maxCY; cy++)
                    {
                        var coord = new Vector3Int(cx, cy, cz);
                        var chunkGo = new GameObject($"CaveChunk_{cx}_{cy}_{cz}");
                        chunkGo.transform.SetParent(chunksRoot.transform, false);
                        chunkGo.transform.localPosition = new Vector3(cx * chunkSize, cy * chunkSize, cz * chunkSize);

                        var chunk = chunkGo.AddComponent<CaveChunk>();
                        if (!chunk.Build(baseDensity, coord, chunkSize, caveRockMat, addVertexColors: true))
                        {
                            Object.DestroyImmediate(chunkGo);
                        }
                        else
                        {
                            var mc = chunkGo.GetComponent<MeshCollider>();
                            if (mc != null) chunkColliders.Add(mc);
                        }
                    }
                }
            }

            Physics.SyncTransforms();

            // 3. Hiasi lorong & ruang gua Surface Nets dengan obor penambang & urat bijih tambang!
            for (int step = 1; step <= 6; step++)
            {
                float t = step / 6.5f;
                Vector3 probe = Vector3.Lerp(rampA, rampB, t);
                if (step % 2 == 1)
                {
                    float wallSign = (step % 4 == 1) ? 1f : -1f;
                    Vector3 torchPos = probe + side * (wallSign * 2.4f) + Vector3.up * 0.6f;
                    BuildMinerWallTorch(caveGroup.transform, torchPos, -side * wallSign, matTimber, matTorchGlow);
                }

                Vector3 oreProbe = probe + side * ((step % 2 == 0 ? 1f : -1f) * 2.2f);
                Vector3 orePos = RaycastCaveFloor(oreProbe + Vector3.up * 1.5f, chunkColliders, oreProbe - Vector3.up * 1.4f);
                SpawnCaveOreClusterByTheme(caveGroup.transform, caveIndex, step * 3, orePos, rng,
                    matDarkRock, matCoal, matIron, matGold, matDiamond, matEmerald, matAmethyst);
            }

            // Sebar bijih tambang tambahan di dalam ruang cheese caves & spaghetti tunnels bawah tanah
            int extraOres = 0;
            for (int attempt = 0; attempt < 40 && extraOres < 8; attempt++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rad = 6f + (float)rng.NextDouble() * 20f;
                float rx = zoneCenter.x + Mathf.Cos(ang) * rad;
                float rz = zoneCenter.z + Mathf.Sin(ang) * rad;
                float ry = -8f - (float)rng.NextDouble() * 14f;
                if (baseDensity.Get(rx, ry, rz) <= -0.3f)
                {
                    Vector3 floorHit = RaycastCaveFloor(new Vector3(rx, ry + 2f, rz), chunkColliders, new Vector3(rx, ry - 2f, rz));
                    SpawnCaveOreClusterByTheme(caveGroup.transform, caveIndex, 20 + extraOres, floorHit, rng,
                        matDarkRock, matCoal, matIron, matGold, matDiamond, matEmerald, matAmethyst);
                    extraOres++;
                }
            }

            // 4. Landmark Cahaya & Kolam Mata Air di Ujung Jalur Masuk
            BuildCavernGrandFeature(caveGroup.transform, caveIndex, rampB - Vector3.up * 1.2f, waterMat, matDarkRock,
                matCoal, matIron, matGold, matDiamond, matEmerald, matAmethyst, spec.themeColor, rng);
        }

        private static float DistancePointToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
            return Vector3.Distance(p, a + ab * t);
        }

        private static Vector3 RaycastCaveFloor(Vector3 origin, List<Collider> caveColliders, Vector3 fallback)
        {
            var ray = new Ray(origin, Vector3.down);
            float bestDist = float.MaxValue;
            Vector3 bestHit = fallback;
            for (int i = 0; i < caveColliders.Count; i++)
            {
                if (caveColliders[i] == null) continue;
                if (caveColliders[i].Raycast(ray, out RaycastHit hit, 12f) && hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    bestHit = hit.point;
                }
            }
            return bestHit;
        }

        private static Mesh GenerateSmoothCaveTubeMesh(string meshName, List<(Vector3 center, float radiusW, float radiusH)> spine, float noiseSeed)
        {
            const int radialSegs = 20;
            int ringCount = spine.Count;
            int vertsPerRing = radialSegs + 1;

            var vertices = new Vector3[ringCount * vertsPerRing];
            var uvs      = new Vector2[ringCount * vertsPerRing];
            var colors   = new Color[ringCount * vertsPerRing];
            var tris     = new List<int>((ringCount - 1) * radialSegs * 6);

            for (int r = 0; r < ringCount; r++)
            {
                Vector3 c = spine[r].center;
                float rw = spine[r].radiusW;
                float rh = spine[r].radiusH;

                Vector3 tangent;
                if (r == 0) tangent = spine[1].center - spine[0].center;
                else if (r == ringCount - 1) tangent = spine[r].center - spine[r - 1].center;
                else tangent = spine[r + 1].center - spine[r - 1].center;

                Vector3 horizFwd = new Vector3(tangent.x, 0f, tangent.z);
                if (horizFwd.sqrMagnitude < 0.0001f) horizFwd = Vector3.forward;
                horizFwd.Normalize();
                Vector3 right = new Vector3(-horizFwd.z, 0f, horizFwd.x);
                Vector3 up = Vector3.up;

                for (int s = 0; s <= radialSegs; s++)
                {
                    float frac = s / (float)radialSegs;
                    float theta = frac * Mathf.PI * 2f; // 0 = kanan, pi/2 = atap, pi = kiri, 3pi/2 = lantai bawah
                    float cosT = Mathf.Cos(theta);
                    float sinT = Mathf.Sin(theta);

                    // Bentuk profil gua organik:
                    // - Bagian bawah (sinT < 0) diratakan lembut agar lantai gua sangat nyaman dipijak pemain!
                    // - Bagian atas & samping melengkung kubah dengan lekuk batu Perlin halus (tanpa kotak).
                    float localX = cosT * rw;
                    float localY;
                    if (sinT >= 0f)
                    {
                        float bump = (Mathf.PerlinNoise(noiseSeed + r * 0.38f, s * 0.42f) - 0.5f) * 0.24f * (r <= 1 ? 0.1f : 1f);
                        localY = rh * (sinT + bump * sinT);
                    }
                    else
                    {
                        // Lantai gua cekung tipis alami (0 .. -0.35m dari spine.center.y), di mulut gua (r<=2) rata penuh
                        float floorDish = (r <= 2) ? 0.02f : 0.32f;
                        localY = sinT * floorDish;
                    }

                    float wallWobble = (r <= 1 || r >= ringCount - 2)
                        ? 0f
                        : (Mathf.PerlinNoise(noiseSeed + 50f + r * 0.45f, s * 0.35f) - 0.5f) * 0.55f * Mathf.Abs(cosT);

                    Vector3 worldPos = c + right * (localX + wallWobble) + up * localY;
                    int idx = r * vertsPerRing + s;
                    vertices[idx] = worldPos;
                    uvs[idx] = new Vector2(frac * 4f, r * 0.6f);

                    // Warna batu gua gradasi semakin gelap & sejuk di kedalaman, alpha = 1.0 (batu murni di shader)
                    float depthFactor = Mathf.Clamp01(-worldPos.y / 24f);
                    Color rockTint = Color.Lerp(new Color(0.44f, 0.42f, 0.39f, 1f), new Color(0.26f, 0.27f, 0.30f, 1f), depthFactor);
                    if (sinT < -0.25f) rockTint = Color.Lerp(rockTint, new Color(0.34f, 0.29f, 0.24f, 1f), 0.5f); // jejak tanah di lantai
                    colors[idx] = rockTint;
                }
            }

            // Winding menghadap KE DALAM lorong gua agar dinding, lantai, & atap terlihat solid dari dalam!
            for (int r = 0; r < ringCount - 1; r++)
            {
                for (int s = 0; s < radialSegs; s++)
                {
                    int i00 = r * vertsPerRing + s;
                    int i01 = i00 + 1;
                    int i10 = (r + 1) * vertsPerRing + s;
                    int i11 = i10 + 1;

                    tris.Add(i00);
                    tris.Add(i01);
                    tris.Add(i11);

                    tris.Add(i00);
                    tris.Add(i11);
                    tris.Add(i10);
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildNaturalArchMouth(
            Transform parent, Vector3 mouthBase, Vector3 inwardDir, Vector3 sideDir,
            Material rockMat, Material timberMat, Material flameMat, Color accentGlow)
        {
            var archRoot = new GameObject("CaveMouth_NaturalArch");
            archRoot.transform.SetParent(parent, false);
            archRoot.transform.position = mouthBase;

            // Susunan batu bulat-lonjong organik (bukan kotak!) membingkai seluruh lingkar bukaan lereng bukit & ambang lorong
            int archStones = 15;
            for (int i = 0; i < archStones; i++)
            {
                float frac = i / (float)(archStones - 1);
                float ang = Mathf.Lerp(-0.08f, Mathf.PI + 0.08f, frac);
                float rx = Mathf.Cos(ang) * 4.65f;
                float ry = Mathf.Sin(ang) * 4.55f;

                var boulder = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                boulder.name = $"ArchBoulder_{i}";
                boulder.transform.SetParent(archRoot.transform, false);
                boulder.transform.position = mouthBase + sideDir * rx + Vector3.up * Mathf.Max(0.35f, ry) - inwardDir * 0.6f;
                boulder.transform.rotation = Quaternion.Euler(i * 23f, i * 47f, i * 19f);
                boulder.transform.localScale = new Vector3(2.8f, 2.2f, 3.6f);
                boulder.GetComponent<Renderer>().sharedMaterial = rockMat;
            }

            // Cincin batu penutup bagian belakang & atas bukaan lubang bukit (4 lapis kedalaman)
            // agar seluruh tepi potongan terrain 100% tertutup batu dan bebas celah langit/void!
            float[] collarDepths = new float[] { 1.4f, 3.4f, 5.4f, 7.4f };
            for (int dIdx = 0; dIdx < collarDepths.Length; dIdx++)
            {
                float depth = collarDepths[dIdx];
                float ringRadX = 4.9f + dIdx * 0.45f;
                float ringRadY = 4.8f + dIdx * 0.70f;
                for (int j = 0; j < 11; j++)
                {
                    float ang = Mathf.Lerp(-0.08f, Mathf.PI + 0.08f, j / 10f);
                    Vector3 capPos = mouthBase
                                   + inwardDir * depth
                                   + sideDir * (Mathf.Cos(ang) * ringRadX)
                                   + Vector3.up * (Mathf.Sin(ang) * ringRadY + 0.9f);
                    var capRock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    capRock.name = $"HillCollarBoulder_{dIdx}_{j}";
                    capRock.transform.SetParent(archRoot.transform, false);
                    capRock.transform.position = capPos;
                    capRock.transform.rotation = Quaternion.Euler(dIdx * 17f + j * 19f, j * 37f, 0f);
                    capRock.transform.localScale = new Vector3(4.2f, 3.6f, 4.8f);
                    capRock.GetComponent<Renderer>().sharedMaterial = rockMat;
                }
            }

            // Dua lentera/obor kayu penanda mulut gua di kiri & kanan agar mudah ditemukan pemain dari kejauhan
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 postPos = mouthBase - inwardDir * 2.2f + sideDir * (s * 4.2f);
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "CaveEntrance_TorchPost";
                post.transform.SetParent(archRoot.transform, false);
                post.transform.position = postPos + Vector3.up * 1.15f;
                post.transform.localScale = new Vector3(0.18f, 1.15f, 0.18f);
                post.GetComponent<Renderer>().sharedMaterial = timberMat;

                var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flame.name = "TorchFlame";
                flame.transform.SetParent(archRoot.transform, false);
                flame.transform.position = postPos + Vector3.up * 2.42f;
                flame.transform.localScale = new Vector3(0.32f, 0.45f, 0.32f);
                flame.GetComponent<Renderer>().sharedMaterial = flameMat;
                Object.DestroyImmediate(flame.GetComponent<Collider>());

                var lGo = new GameObject("MouthTorchLight");
                lGo.transform.SetParent(archRoot.transform, false);
                lGo.transform.position = postPos + Vector3.up * 2.55f;
                var lt = lGo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = Color.Lerp(new Color(1f, 0.62f, 0.22f), accentGlow, 0.25f);
                lt.intensity = 2.0f;
                lt.range = 16f;
                lt.shadows = LightShadows.None;
            }
        }

        private static void BuildMinerWallTorch(Transform parent, Vector3 pos, Vector3 normalInward, Material timberMat, Material flameMat)
        {
            var holder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            holder.name = "WallTorch";
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.LookRotation(normalInward, Vector3.up) * Quaternion.Euler(28f, 0f, 0f);
            holder.transform.localScale = new Vector3(0.09f, 0.38f, 0.09f);
            holder.GetComponent<Renderer>().sharedMaterial = timberMat;
            Object.DestroyImmediate(holder.GetComponent<Collider>());

            var ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ember.name = "TorchEmber";
            ember.transform.SetParent(parent, false);
            ember.transform.position = pos + Vector3.up * 0.32f + normalInward * 0.16f;
            ember.transform.localScale = new Vector3(0.22f, 0.30f, 0.22f);
            ember.GetComponent<Renderer>().sharedMaterial = flameMat;
            Object.DestroyImmediate(ember.GetComponent<Collider>());

            var lGo = new GameObject("CaveTorchLight");
            lGo.transform.SetParent(parent, false);
            lGo.transform.position = ember.transform.position + normalInward * 0.25f;
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.64f, 0.24f);
            lt.intensity = 1.65f;
            lt.range = 15f;
            lt.shadows = LightShadows.None;
        }

        private static void BuildSmoothStalactite(Transform parent, Vector3 basePos, float length, bool hangingDown, Material rockMat)
        {
            // Susun 3 elipsoid meruncing halus (100% mulus tanpa kotak)
            float dirY = hangingDown ? -1f : 1f;
            for (int seg = 0; seg < 3; seg++)
            {
                float f = seg / 3f;
                float w = Mathf.Lerp(0.55f, 0.14f, f) * Mathf.Clamp(length * 0.55f, 0.5f, 1.4f);
                float segH = length * 0.42f;
                var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                part.name = hangingDown ? "Stalactite" : "Stalagmite";
                part.transform.SetParent(parent, false);
                part.transform.position = basePos + Vector3.up * (dirY * length * (f * 0.72f + 0.18f));
                part.transform.localScale = new Vector3(w, segH, w);
                part.GetComponent<Renderer>().sharedMaterial = rockMat;
                Object.DestroyImmediate(part.GetComponent<Collider>());
            }
        }

        private static void SpawnCaveOreClusterByTheme(
            Transform parent, int caveIndex, int ringIdx, Vector3 pos, System.Random rng,
            Material rockMat, Material matCoal, Material matIron, Material matGold,
            Material matDiamond, Material matEmerald, Material matAmethyst)
        {
            string itemId;
            string prompt;
            Material oreMat;
            bool isCrystal = false;

            double roll = rng.NextDouble();
            if (caveIndex == 0)
            {
                if (roll < 0.48)
                {
                    itemId = "coal"; prompt = "Tekan E untuk menambang Batu Bara"; oreMat = matCoal;
                }
                else
                {
                    itemId = "iron_ore"; prompt = "Tekan E untuk menambang Bijih Besi"; oreMat = matIron;
                }
            }
            else if (caveIndex == 1)
            {
                if (ringIdx >= 18 && roll < 0.45)
                {
                    itemId = "diamond"; prompt = "Tekan E untuk menambang Kristal Berlian"; oreMat = matDiamond; isCrystal = true;
                }
                else if (roll < 0.78)
                {
                    itemId = "gold_ore"; prompt = "Tekan E untuk menambang Bijih Emas"; oreMat = matGold;
                }
                else
                {
                    itemId = "iron_ore"; prompt = "Tekan E untuk menambang Bijih Besi"; oreMat = matIron;
                }
            }
            else
            {
                if (roll < 0.48)
                {
                    itemId = "emerald"; prompt = "Tekan E untuk menambang Zamrud Hijau"; oreMat = matEmerald; isCrystal = true;
                }
                else
                {
                    itemId = "crystal_ore"; prompt = "Tekan E untuk menambang Kristal Amethyst"; oreMat = matAmethyst; isCrystal = true;
                }
            }

            var host = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            host.name = $"OreVein_{itemId}_{ringIdx}";
            host.transform.SetParent(parent, false);
            host.transform.position = pos;
            host.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 360f, 0f);
            host.transform.localScale = new Vector3(1.55f, 1.15f, 1.35f);
            host.GetComponent<Renderer>().sharedMaterial = rockMat;

            int nuggets = isCrystal ? 5 : 6;
            for (int n = 0; n < nuggets; n++)
            {
                float a = (n / (float)nuggets) * Mathf.PI * 2f;
                var nugget = GameObject.CreatePrimitive(isCrystal ? PrimitiveType.Capsule : PrimitiveType.Sphere);
                nugget.name = "OreNugget";
                nugget.transform.SetParent(host.transform, false);
                nugget.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.34f, 0.26f + (n % 2) * 0.14f, Mathf.Sin(a) * 0.34f);
                nugget.transform.localRotation = Quaternion.Euler(isCrystal ? 22f * (n - 2) : 0f, n * 67f, isCrystal ? 18f : 0f);
                nugget.transform.localScale = isCrystal ? new Vector3(0.20f, 0.48f, 0.20f) : new Vector3(0.32f, 0.26f, 0.30f);
                nugget.GetComponent<Renderer>().sharedMaterial = oreMat;
                Object.DestroyImmediate(nugget.GetComponent<Collider>());
            }

            var pickup = host.AddComponent<ResourcePickup>();
            pickup.itemId = itemId;
            pickup.amount = 2;
            pickup.prompt = prompt;
        }

        private static void BuildCavernGrandFeature(
            Transform parent, int caveIndex, Vector3 center, Material waterMat, Material rockMat,
            Material matCoal, Material matIron, Material matGold, Material matDiamond, Material matEmerald, Material matAmethyst,
            Color glowColor, System.Random rng)
        {
            var hub = new GameObject("GrandCavern_Heart");
            hub.transform.SetParent(parent, false);
            hub.transform.position = center;

            // Kolam mata air bawah tanah jernih di aula gua dalam
            var pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pool.name = "Underground_SpringPool";
            pool.transform.SetParent(hub.transform, false);
            pool.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            pool.transform.localScale = new Vector3(9.5f, 0.08f, 8.2f);
            if (waterMat != null) pool.GetComponent<Renderer>().sharedMaterial = waterMat;
            Object.DestroyImmediate(pool.GetComponent<Collider>());

            // Pilar kristal / urat bijih raksasa bercahaya di tepi kolam gua
            Material mainGemMat = (caveIndex == 0) ? matIron : (caveIndex == 1 ? matDiamond : matAmethyst);
            Material subGemMat  = (caveIndex == 0) ? matGold : (caveIndex == 1 ? matGold : matEmerald);

            for (int k = 0; k < 7; k++)
            {
                float ang = (k / 7f) * Mathf.PI * 2f;
                Vector3 cPos = center + new Vector3(Mathf.Cos(ang) * 6.2f, 0.2f, Mathf.Sin(ang) * 5.6f);
                SpawnCaveOreClusterByTheme(hub.transform, caveIndex, 22 + k, cPos, rng,
                    rockMat, matCoal, matIron, matGold, matDiamond, matEmerald, matAmethyst);

                // Pucuk kristal mulus tinggi di aula kubah
                var spire = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                spire.name = $"CavernCrystalSpire_{k}";
                spire.transform.SetParent(hub.transform, false);
                float h = 1.4f + (float)rng.NextDouble() * 1.8f;
                spire.transform.position = cPos + new Vector3(0f, h * 0.55f, 0f);
                spire.transform.rotation = Quaternion.Euler(RandomRange(rng, -18f, 18f), k * 52f, RandomRange(rng, -18f, 18f));
                spire.transform.localScale = new Vector3(0.48f, h, 0.48f);
                spire.GetComponent<Renderer>().sharedMaterial = (k % 2 == 0) ? mainGemMat : subGemMat;
                Object.DestroyImmediate(spire.GetComponent<Collider>());
            }

            // Cahaya atmosferik lembut menerangi seluruh kubah bawah tanah
            var glowGo = new GameObject("Cavern_CrystalAmbientLight");
            glowGo.transform.SetParent(hub.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 4.2f, 0f);
            var lt = glowGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = glowColor;
            lt.intensity = 2.6f;
            lt.range = 24f;
            lt.shadows = LightShadows.None;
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
