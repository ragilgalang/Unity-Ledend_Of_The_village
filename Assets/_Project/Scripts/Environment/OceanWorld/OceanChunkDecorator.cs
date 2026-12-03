using System.Collections.Generic;
using UnityEngine;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Menghias chunk OceanWorld dengan elemen khas Minecraft Aquatic versi 3D halus (tanpa kotak):
    /// - Terumbu karang warna-warni & Sea Pickle bercahaya di perairan hangat dangkal
    /// - Hutan Kelp & lamun bergoyang di perairan sejuk
    /// - Pilar Prismarine / Sea Lantern bercahaya di dasar laut dalam
    /// - Pohon palem pulau, rumput pantai, & batu alam di pulau daratan
    /// </summary>
    public static class OceanChunkDecorator
    {
        static Mesh sphereMesh, capsuleMesh, cylinderMesh, rockMesh;
        static Material[] coralMats;
        static Material kelpMat, seagrassMat, pickleGlowMat, prismarineMat, lanternGlowMat;
        static Material palmTrunkMat, palmLeafMat, rockMat;

        static void EnsureSharedAssets()
        {
            if (sphereMesh != null) return;

            var tSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = Object.Instantiate(tSphere.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(tSphere);

            var tCap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsuleMesh = Object.Instantiate(tCap.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(tCap);

            var tCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinderMesh = Object.Instantiate(tCyl.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(tCyl);

            rockMesh = BuildSmoothRockMesh();

            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            coralMats = new Material[]
            {
                MakeMat("Coral_BrainMagenta", sh, new Color(0.92f, 0.28f, 0.62f), 0.25f),
                MakeMat("Coral_FireOrange",   sh, new Color(0.96f, 0.42f, 0.16f), 0.25f),
                MakeMat("Coral_HornYellow",   sh, new Color(0.96f, 0.80f, 0.18f), 0.25f),
                MakeMat("Coral_TubeBlue",     sh, new Color(0.20f, 0.56f, 0.96f), 0.28f),
                MakeMat("Coral_BubblePurple", sh, new Color(0.62f, 0.28f, 0.92f), 0.25f)
            };

            kelpMat        = MakeMat("Ocean_Kelp",        sh, new Color(0.14f, 0.46f, 0.22f), 0.20f);
            seagrassMat    = MakeMat("Ocean_Seagrass",    sh, new Color(0.20f, 0.58f, 0.26f), 0.18f);
            pickleGlowMat  = MakeMat("Ocean_SeaPickle",   sh, new Color(0.45f, 0.95f, 0.42f), 0.40f, new Color(0.35f, 0.92f, 0.35f) * 1.6f);
            prismarineMat  = MakeMat("Ocean_Prismarine",  sh, new Color(0.22f, 0.62f, 0.58f), 0.35f);
            lanternGlowMat = MakeMat("Ocean_SeaLantern",  sh, new Color(0.65f, 0.96f, 0.92f), 0.70f, new Color(0.45f, 0.92f, 0.88f) * 2.2f);
            palmTrunkMat   = MakeMat("Ocean_PalmTrunk",   sh, new Color(0.46f, 0.32f, 0.18f), 0.08f);
            palmLeafMat    = MakeMat("Ocean_PalmLeaf",    sh, new Color(0.20f, 0.58f, 0.18f), 0.18f);
            rockMat        = MakeMat("Ocean_Rock",        sh, new Color(0.42f, 0.43f, 0.41f), 0.10f);
        }

        public static void DecorateChunk(
            Transform chunkRoot, WorldDensity density, WorldSettings s, Vector3 origin, int n)
        {
            EnsureSharedAssets();

            int cx = Mathf.RoundToInt(origin.x / n);
            int cy = Mathf.RoundToInt(origin.y / n);
            int cz = Mathf.RoundToInt(origin.z / n);

            int seed = (cx * 73856093) ^ (cy * 19349663) ^ (cz * 83492791) ^ s.seed;
            var rng = new System.Random(seed);

            // Sampel beberapa titik di dalam chunk ini (hanya jika permukaan tanah ada di dalam rentang Y chunk!)
            int samples = 7;
            for (int i = 0; i < samples; i++)
            {
                float lx = 1.5f + (float)rng.NextDouble() * (n - 3f);
                float lz = 1.5f + (float)rng.NextDouble() * (n - 3f);
                float wx = origin.x + lx;
                float wz = origin.z + lz;

                float surfY = density.SurfaceHeight(wx, wz);
                if (surfY < origin.y + 0.3f || surfY >= origin.y + n - 0.3f) continue;

                // Pastikan permukaan cukup landai (bukan tebing terjal)
                float hDx = density.SurfaceHeight(wx + 1f, wz) - surfY;
                float hDz = density.SurfaceHeight(wx, wz + 1f) - surfY;
                if (hDx * hDx + hDz * hDz > 0.85f) continue;

                float ly = surfY - origin.y;
                float depth = s.seaLevel - surfY;
                float temp = density.SampleOceanTemperature(wx, wz);

                if (depth > 1.2f)
                {
                    // ── BAWAH LAUT ──
                    if (depth > 13f && rng.NextDouble() < 0.12)
                    {
                        BuildPrismarineRuin(chunkRoot, new Vector3(lx, ly, lz), rng);
                    }
                    else if (temp > 0.50f && depth < 12f)
                    {
                        // Bioma Terumbu Karang Hangat (Warm Coral Reef)
                        if (rng.NextDouble() < 0.72)
                            BuildCoralCluster(chunkRoot, new Vector3(lx, ly, lz), rng);
                        else
                            BuildSeagrassTuft(chunkRoot, new Vector3(lx, ly, lz), rng);
                    }
                    else
                    {
                        // Bioma Hutan Kelp (Kelp Forest)
                        if (depth > 3.0f && rng.NextDouble() < 0.62)
                            BuildKelpStalk(chunkRoot, new Vector3(lx, ly, lz), depth, rng);
                        else
                            BuildSeagrassTuft(chunkRoot, new Vector3(lx, ly, lz), rng);
                    }
                }
                else if (surfY > s.seaLevel + s.beachHeight + 0.6f)
                {
                    // ── DARATAN PULAU TROPIS ──
                    double roll = rng.NextDouble();
                    if (roll < 0.28)
                        BuildSmoothPalmTree(chunkRoot, new Vector3(lx, ly, lz), rng);
                    else if (roll < 0.50)
                        BuildCoastalRock(chunkRoot, new Vector3(lx, ly, lz), rng);
                }
                else if (surfY > s.seaLevel + 0.4f && rng.NextDouble() < 0.22)
                {
                    // Batu pantai landai
                    BuildCoastalRock(chunkRoot, new Vector3(lx, ly, lz), rng);
                }
            }
        }

        static void BuildCoralCluster(Transform parent, Vector3 pos, System.Random rng)
        {
            var grp = new GameObject("CoralReefCluster");
            grp.transform.SetParent(parent, false);
            grp.transform.localPosition = pos - Vector3.up * 0.10f;

            Material mat = coralMats[rng.Next(coralMats.Length)];
            int style = rng.Next(3); // 0 = Brain Dome, 1 = Tube Branches, 2 = Fan + Pickle

            if (style == 0)
            {
                int domes = rng.Next(2, 4);
                for (int d = 0; d < domes; d++)
                {
                    float r = 0.45f + (float)rng.NextDouble() * 0.55f;
                    AddPart(grp.transform, sphereMesh, mat,
                        new Vector3((d == 0 ? 0f : ((float)rng.NextDouble() - 0.5f) * 0.9f), r * 0.35f, (d == 0 ? 0f : ((float)rng.NextDouble() - 0.5f) * 0.9f)),
                        Quaternion.Euler((float)rng.NextDouble() * 18f, (float)rng.NextDouble() * 360f, 0f),
                        new Vector3(r * 1.25f, r * 0.85f, r * 1.15f));
                }
            }
            else if (style == 1)
            {
                int tubes = rng.Next(3, 6);
                for (int t = 0; t < tubes; t++)
                {
                    float h = 0.45f + (float)rng.NextDouble() * 0.65f;
                    float w = 0.14f + (float)rng.NextDouble() * 0.12f;
                    AddPart(grp.transform, capsuleMesh, mat,
                        new Vector3(((float)rng.NextDouble() - 0.5f) * 0.7f, h * 0.45f, ((float)rng.NextDouble() - 0.5f) * 0.7f),
                        Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 28f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 28f),
                        new Vector3(w, h, w));
                }
            }
            else
            {
                // Karang kipas + Sea Pickle bercahaya
                AddPart(grp.transform, sphereMesh, mat,
                    new Vector3(0f, 0.32f, 0f), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(0.95f, 0.75f, 0.18f));
                AddPart(grp.transform, capsuleMesh, pickleGlowMat,
                    new Vector3(0.32f, 0.22f, 0.24f), Quaternion.identity,
                    new Vector3(0.14f, 0.22f, 0.14f));
            }
        }

        static void BuildKelpStalk(Transform parent, Vector3 pos, float depth, System.Random rng)
        {
            float maxH = Mathf.Clamp(depth - 1.4f, 1.5f, 8.5f);
            float h = maxH * (0.45f + (float)rng.NextDouble() * 0.45f);
            int segs = Mathf.Clamp(Mathf.RoundToInt(h / 1.4f), 2, 6);

            var grp = new GameObject("KelpStalk");
            grp.transform.SetParent(parent, false);
            grp.transform.localPosition = pos - Vector3.up * 0.15f;

            float segH = h / segs;
            float ox = 0f, oz = 0f;
            for (int i = 0; i < segs; i++)
            {
                ox += ((float)rng.NextDouble() - 0.5f) * 0.22f;
                oz += ((float)rng.NextDouble() - 0.5f) * 0.22f;
                float w = Mathf.Lerp(0.16f, 0.08f, i / (float)segs);
                AddPart(grp.transform, capsuleMesh, kelpMat,
                    new Vector3(ox, (i + 0.5f) * segH, oz),
                    Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 18f, i * 48f, ((float)rng.NextDouble() - 0.5f) * 18f),
                    new Vector3(w, segH * 0.65f, w * 0.45f));
            }
        }

        static void BuildSeagrassTuft(Transform parent, Vector3 pos, System.Random rng)
        {
            var grp = new GameObject("Seagrass");
            grp.transform.SetParent(parent, false);
            grp.transform.localPosition = pos - Vector3.up * 0.08f;

            for (int i = 0; i < 3; i++)
            {
                float ang = i * 120f + (float)rng.NextDouble() * 35f;
                float h = 0.35f + (float)rng.NextDouble() * 0.35f;
                AddPart(grp.transform, capsuleMesh, seagrassMat,
                    new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * 0.14f, h * 0.45f, Mathf.Sin(ang * Mathf.Deg2Rad) * 0.14f),
                    Quaternion.Euler(14f, ang, 0f),
                    new Vector3(0.08f, h, 0.03f));
            }
        }

        static void BuildPrismarineRuin(Transform parent, Vector3 pos, System.Random rng)
        {
            var grp = new GameObject("PrismarineRuins");
            grp.transform.SetParent(parent, false);
            grp.transform.localPosition = pos - Vector3.up * 0.25f;
            grp.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);

            AddPart(grp.transform, cylinderMesh, prismarineMat, new Vector3(0f, 0.25f, 0f), Quaternion.identity, new Vector3(2.8f, 0.25f, 2.8f));
            AddPart(grp.transform, cylinderMesh, prismarineMat, new Vector3(-0.9f, 1.35f, 0f), Quaternion.identity, new Vector3(0.55f, 1.15f, 0.55f));
            AddPart(grp.transform, cylinderMesh, prismarineMat, new Vector3( 0.9f, 1.05f, 0f), Quaternion.identity, new Vector3(0.55f, 0.85f, 0.55f));
            AddPart(grp.transform, sphereMesh, lanternGlowMat, new Vector3(0f, 0.95f, 0f), Quaternion.identity, new Vector3(0.65f, 0.65f, 0.65f));
        }

        static void BuildSmoothPalmTree(Transform parent, Vector3 pos, System.Random rng)
        {
            var grp = new GameObject("IslandPalmTree");
            grp.transform.SetParent(parent, false);
            grp.transform.localPosition = pos - Vector3.up * 0.20f;

            float yaw = (float)rng.NextDouble() * 360f;
            grp.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            float lean = 3.5f + (float)rng.NextDouble() * 5.5f;
            float segY = 0.95f;
            Vector3 top = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                float rad = Mathf.Lerp(0.24f, 0.15f, i / 3f);
                Vector3 segPos = top + new Vector3(0f, segY * 0.45f, i * 0.08f);
                AddPart(grp.transform, capsuleMesh, palmTrunkMat, segPos,
                    Quaternion.Euler(lean * (i + 1) * 0.40f, 0f, 0f),
                    new Vector3(rad, segY * 0.72f, rad));
                top = segPos + new Vector3(0f, segY * 0.42f, 0.07f);
            }

            // Mahkota daun palem melengkung (6 pelepah)
            for (int f = 0; f < 6; f++)
            {
                float ang = (f / 6f) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                AddPart(grp.transform, sphereMesh, palmLeafMat,
                    top + dir * 1.15f + Vector3.up * 0.15f,
                    Quaternion.Euler(18f, -ang * Mathf.Rad2Deg + 90f, 0f),
                    new Vector3(0.65f, 0.16f, 2.25f));
            }
        }

        static void BuildCoastalRock(Transform parent, Vector3 pos, System.Random rng)
        {
            float s = 0.65f + (float)rng.NextDouble() * 0.85f;
            var go = new GameObject("CoastalBoulder");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos - Vector3.up * (0.22f * s);
            go.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 18f, (float)rng.NextDouble() * 360f, 0f);
            go.transform.localScale = new Vector3(s * 1.25f, s * 0.78f, s * 1.05f);
            go.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
        }

        static void AddPart(Transform parent, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot, Vector3 scale)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Mesh BuildSmoothRockMesh()
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var m = Object.Instantiate(t.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(t);
            m.name = "OceanCoastalRock";
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 d = v[i].normalized;
                float n = Mathf.PerlinNoise(12.3f + d.x * 1.6f + d.y * 0.8f, 45.6f + d.z * 1.6f);
                float r = 0.72f + n * 0.35f;
                v[i] = new Vector3(d.x * r, d.y * r * (d.y < 0f ? 0.65f : 0.90f), d.z * r);
            }
            m.vertices = v;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Material MakeMat(string name, Shader shader, Color col, float smoothness, Color? emission = null)
        {
            var m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            m.enableInstancing = true;
            return m;
        }
    }
}
