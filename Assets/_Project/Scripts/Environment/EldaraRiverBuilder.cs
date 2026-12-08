using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Eldara
{
    /// <summary>
    /// Builder & Pengelola Sungai Desa Eldara (Elder River) lengkap dengan:
    /// - Aliran sungai luas & dalam (lebar 14m, panjang 112m) di sisi barat desa
    /// - Tanggul batu alam, vegetasi air (teratai & alang-alang), jembatan kayu lengkung, dermaga nelayan, & sampan kayu
    /// - Kawanan ikan 3D realistis (Ikan Mas, Ikan Sungai Perak, Ikan Patin) yang berenang hidup di dalam sungai
    /// - Kompatibel langsung dengan NPC Nelayan (NpcStyle.Fisherman) & sistem ResourcePickup
    /// </summary>
    public static class EldaraRiverBuilder
    {
        public static GameObject BuildEldaraRiver(Transform parent, Vector3 riverCenter, float width = 14f, float length = 112f, int fishCount = 24)
        {
            // Hapus sungai / danau lama jika sudah ada untuk mencegah duplikasi
            foreach (string oldName in new[] { "Eldara_Grand_River", "Eldara_Grand_Lake" })
            {
                var oldObj = GameObject.Find(oldName);
                while (oldObj != null)
                {
                    if (Application.isPlaying) Object.Destroy(oldObj);
                    else Object.DestroyImmediate(oldObj);
                    oldObj = GameObject.Find(oldName);
                }
            }

            var riverRoot = new GameObject("Eldara_Grand_Lake");
            if (parent != null) riverRoot.transform.SetParent(parent, false);
            riverRoot.transform.position = riverCenter;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material matWater    = GetOrCreateWaterMat();
            Material matRiverBed = MakeMat("RiverBed", shader, new Color(0.24f, 0.27f, 0.24f), 0.10f);
            Material matSandBank = MakeMat("LakeSandBank", shader, new Color(0.58f, 0.54f, 0.40f), 0.08f);
            Material matStone    = MakeMat("RiverStone", shader, new Color(0.46f, 0.45f, 0.42f), 0.15f);
            Material matTimber   = MakeMat("RiverTimber", shader, new Color(0.36f, 0.21f, 0.11f), 0.25f);
            Material matDeck     = MakeMat("RiverDeck", shader, new Color(0.46f, 0.28f, 0.14f), 0.25f);
            Material matReed     = MakeMat("RiverReed", shader, new Color(0.18f, 0.46f, 0.16f), 0.15f);

            // Ukuran danau luas & dalam (~29m lebar x ~68m panjang, dasar terrain digali sedalam -5.60m)
            float radiusX = 14.5f;
            float radiusZ = 34.0f;
            float maxLakeDepth = SmoothMinecraftWorldGenerator.VillageLakeMaxDepth;

            // Fungsi bentuk garis pantai organik danau (selaras dengan SmoothMinecraftWorldGenerator)
            float LakeRadiusMul(float angle)
            {
                return 1f
                     + 0.08f * Mathf.Sin(angle * 2f + 0.4f)
                     + 0.05f * Mathf.Cos(angle * 3f - 0.7f);
            }

            // 1. Permukaan Air Danau Jernih di Y = 0.025m (menutup penuh sampai bibir rumput pantai ld = 1.08 tanpa celah kering!)
            BuildOrganicLakeDisc(riverRoot.transform, "Lake_WaterSurface", matWater, radiusX * EldaraLakeLayout.WaterRimLd, radiusZ * EldaraLakeLayout.WaterRimLd, 0.025f, 0.025f, LakeRadiusMul);

            // Batu-batu kerikil, batu besar, & rumpun rumput air melambai di dasar cekungan danau yang dalam
            var rng = new System.Random(2026);
            Material matDeepStone = MakeMat("DeepRiverStone", shader, new Color(0.32f, 0.35f, 0.32f), 0.18f);
            for (int r = 0; r < 38; r++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float frac = Mathf.Sqrt((float)rng.NextDouble()) * 0.68f;
                float mul = LakeRadiusMul(ang) * frac;
                float rx = Mathf.Cos(ang) * radiusX * mul;
                float rz = Mathf.Sin(ang) * radiusZ * mul;
                float rs = 0.42f + (float)rng.NextDouble() * 0.78f;
                float bedY = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(riverCenter.x + rx, riverCenter.z + rz) - riverCenter.y;
                Material bMat = (bedY < -2.6f) ? matDeepStone : matStone;
                Part(PrimitiveType.Sphere, "LakeBedBoulder", riverRoot.transform, bMat,
                    new Vector3(rx, bedY - rs * 0.04f, rz), new Vector3(rs * 1.35f, rs * 0.46f, rs * 1.12f), false,
                    new Vector3(((float)rng.NextDouble() - 0.5f) * 14f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 14f));
            }

            // Rumpun tanaman air (rumput sungai / kelp organik melambai) di dasar danau dalam
            BuildDeepLakeUnderwaterFlora(riverRoot.transform, riverCenter, radiusX, radiusZ, LakeRadiusMul, rng);

            // 2. Bebatuan & Alang-alang Alami Mengelilingi Garis Pantai Danau (tepat di tanah tepi ld >= 1.11 agar 100% menapak & tidak pernah melayang!)
            const int shorePts = 36;
            for (int s = 0; s < shorePts; s++)
            {
                float ang = (s / (float)shorePts) * Mathf.PI * 2f;
                float mul = LakeRadiusMul(ang);
                float dirX = Mathf.Cos(ang);
                float dirZ = Mathf.Sin(ang);
                float sx = dirX * radiusX * 1.115f * mul;
                float sz = dirZ * radiusZ * 1.115f * mul;

                // Kosongkan jalur jembatan jalan raya barat (Z sekitar -3.6 .. +3.6), dermaga timur, & dermaga Pondok Danau barat
                if (Mathf.Abs(sz) < 3.6f) continue;
                if (sx > 0f && Mathf.Abs(sz + 12f) < 3.2f) continue;
                if (sx < 0f && sz > -22.5f && sz < -12.5f) continue;

                // Gugus batu tepi danau — tanam kuat ke permukaan terrain aktual (cek sisi tepi & sisi dalam agar bebas celah)
                if (s % 2 == 0 || rng.NextDouble() < 0.60)
                {
                    float bs = 0.50f + (float)rng.NextDouble() * 0.56f;
                    float wx = riverCenter.x + sx;
                    float wz = riverCenter.z + sz;
                    float groundY = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(wx, wz) - riverCenter.y;
                    float innerY  = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(wx - dirX * (bs * 0.55f), wz - dirZ * (bs * 0.55f)) - riverCenter.y;
                    float anchorY = Mathf.Min(groundY, innerY + 0.12f);
                    // Jika tanah tepi kebetulan turun terlalu curam, geser sedikit lebih ke darat
                    if (anchorY < -0.25f)
                    {
                        sx = dirX * radiusX * 1.15f * mul;
                        sz = dirZ * radiusZ * 1.15f * mul;
                        anchorY = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(riverCenter.x + sx, riverCenter.z + sz) - riverCenter.y;
                    }
                    Part(PrimitiveType.Sphere, $"LakeShoreBoulder_{s}", riverRoot.transform, matStone,
                        new Vector3(sx, anchorY - bs * 0.08f, sz), new Vector3(bs * 1.30f, bs * 0.55f, bs * 1.10f), true,
                        new Vector3((float)rng.NextDouble() * 10f, ang * Mathf.Rad2Deg, (float)rng.NextDouble() * 10f));
                }

                // Rumpun alang-alang tepi danau — menancap ke ketinggian permukaan tanah sebenarnya
                if (rng.NextDouble() < 0.50)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float rx = sx + ((float)rng.NextDouble() - 0.5f) * 0.70f;
                        float rz = sz + ((float)rng.NextDouble() - 0.5f) * 0.70f;
                        float reedGroundY = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(riverCenter.x + rx, riverCenter.z + rz) - riverCenter.y;
                        if (reedGroundY < -0.45f) continue;
                        float rh = 0.50f + (float)rng.NextDouble() * 0.42f;
                        Part(PrimitiveType.Cylinder, "LakeReed", riverRoot.transform, matReed,
                            new Vector3(rx, reedGroundY + rh * 0.34f, rz), new Vector3(0.055f, rh * 0.48f, 0.055f), false,
                            new Vector3(((float)rng.NextDouble() - 0.5f) * 14f, 0f, ((float)rng.NextDouble() - 0.5f) * 14f));
                    }
                }
            }

            // 3. Jembatan Kayu Lengkung Utama Melintasi Tengah Danau di Z = 0
            float bridgeSpanX = radiusX * (LakeRadiusMul(0f) + LakeRadiusMul(Mathf.PI)) + 3.2f;
            BuildArchedRiverBridge(riverRoot.transform, bridgeSpanX, 4.6f, matTimber, matDeck);

            // 4. Dermaga Kayu Nelayan (Fishing Pier) di Tepi Timur Danau (Z = -12m)
            // Pangkal dermaga dihitung presisi di bibir cekungan (ld = 1.07) oleh EldaraLakeLayout agar sama persis dengan titik berdiri nelayan
            float dockShoreX = EldaraLakeLayout.EastDockLocalX();
            BuildFishingDock(riverRoot.transform, new Vector3(dockShoreX, 0f, EldaraLakeLayout.EastDockWorldZ), matTimber, matDeck);

            // 5. Perahu Sampan Kayu Tertambat Rapi di Samping Dermaga
            Material matBoatWood = MakeMat("BoatWood", shader, new Color(0.64f, 0.45f, 0.26f), 0.22f);
            BuildWoodenRowboat(riverRoot.transform, new Vector3(dockShoreX - 3.6f, 0.02f, -15.8f), 22f, matTimber, matBoatWood);

            // 6. Tanaman Air Realistis: Rumpun Daun Lilypad (belahan V + urat daun) & Bunga Teratai 3D Multi-Kelopak
            var lotusGroup = new GameObject("Lake_Lotus_Gardens");
            lotusGroup.transform.SetParent(riverRoot.transform, false);

            int clusterIdx = 0;
            for (int p = 0; p < 22 && clusterIdx < 16; p++)
            {
                float ang  = (float)rng.NextDouble() * Mathf.PI * 2f;
                float frac = 0.36f + (float)rng.NextDouble() * 0.44f;
                float mul  = LakeRadiusMul(ang) * frac;
                float px   = Mathf.Cos(ang) * radiusX * mul;
                float pz   = Mathf.Sin(ang) * radiusZ * mul;

                // Hindari kolong jembatan (Z sekitar -4.6..+4.6) dan dermaga kayu (timur Z = -12)
                if (Mathf.Abs(pz) < 4.6f) continue;
                if (px > 7.2f && Mathf.Abs(pz + 12.0f) < 4.8f) continue;

                int padCount   = rng.Next(3, 6);
                int bloomCount = (clusterIdx % 4 == 3) ? 1 : rng.Next(1, 3);
                float sc       = 0.92f + (float)rng.NextDouble() * 0.34f;
                RealisticLotusBuilder.SpawnLotusCluster(
                    lotusGroup.transform,
                    new Vector3(px, 0.044f, pz),
                    seed: 4100 + p * 37,
                    padCount: padCount,
                    bloomCount: bloomCount,
                    scaleMul: sc,
                    name: $"LotusCluster_{clusterIdx + 1}");
                clusterIdx++;
            }

            // 7. Kawanan Ikan Sungai Realistis (non-kotak, animasi renang GPU) ala Sungai Minecraft:
            //    Salmon Sungai (Kecil, Sedang, Besar), Salmon Perak, Kod Sungai, & Trout Sungai
            var fishGroup = new GameObject("Lake_Fish_School");
            fishGroup.transform.SetParent(riverRoot.transform, false);

            float swimHalfX = radiusX * 0.72f;
            float swimHalfZ = radiusZ * 0.74f;
            int actualFishCount = Mathf.Max(36, fishCount);
            RiverFishBuilder.SpawnLakeFishSchools(
                lakeRoot: riverRoot.transform,
                fishGroup: fishGroup.transform,
                boundHalfX: swimHalfX,
                boundHalfZ: swimHalfZ,
                waterSurfaceLocalY: 0.025f,
                maxLakeDepth: maxLakeDepth,
                totalFishCount: actualFishCount,
                isVillageLake: true,
                seed: 4027);

            return riverRoot;
        }

        private static void BuildOrganicLakeDisc(
            Transform parent, string name, Material mat,
            float radiusX, float radiusZ, float centerY, float edgeY, System.Func<float, float> radiusMulFn)
        {
            const int rings = 18;
            const int segs  = 64;
            int vertCount   = 1 + rings * segs;
            int triCount    = segs + (rings - 1) * segs * 2;

            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs   = new Vector2[vertCount];
            var uv1s  = new Vector2[vertCount]; // x = shoreFactor (0 tengah dalam -> 1 tepi pantai dangkal)
            var tris  = new int[triCount * 3];

            verts[0] = new Vector3(0f, centerY, 0f);
            norms[0] = Vector3.up;
            uvs[0]   = new Vector2(0.5f, 0.5f);
            uv1s[0]  = Vector2.zero;

            for (int r = 1; r <= rings; r++)
            {
                float fr = r / (float)rings;
                float y  = Mathf.Lerp(centerY, edgeY, fr);
                float tShore = Mathf.Clamp01((fr - 0.62f) / 0.38f);
                float shoreFactor = tShore * tShore * (3f - 2f * tShore);

                int ringOffset = 1 + (r - 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    float mul = radiusMulFn(ang) * fr;
                    float x = Mathf.Cos(ang) * radiusX * mul;
                    float z = Mathf.Sin(ang) * radiusZ * mul;

                    int idx = ringOffset + s;
                    verts[idx] = new Vector3(x, y, z);
                    norms[idx] = Vector3.up;
                    uvs[idx]   = new Vector2(0.5f + x / (radiusX * 2.2f), 0.5f + z / (radiusZ * 2.2f));
                    uv1s[idx]  = new Vector2(shoreFactor, 0f);
                }
            }

            int ti = 0;
            // Kipas tengah (ring 0 -> ring 1, normal +Y ke atas)
            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }

            // Cincin konsentris luar (normal +Y ke atas) agar gelombang 3D mengalir halus ke seluruh danau
            for (int r = 1; r < rings; r++)
            {
                int innerOffset = 1 + (r - 1) * segs;
                int outerOffset = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int next = (s + 1) % segs;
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

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv1s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(new Vector3(1.0f, 1.0f, 1.0f));
            mesh.bounds = b;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void BuildDeepLakeUnderwaterFlora(
            Transform parent, Vector3 riverCenter, float radiusX, float radiusZ,
            System.Func<float, float> radiusMulFn, System.Random rng)
        {
            var floraRoot = new GameObject("Lake_Underwater_Flora");
            floraRoot.transform.SetParent(parent, false);

            Mesh kelpMesh = GetOrCreateRiverKelpMesh();
            Material kelpMat = GetOrCreateRiverKelpMaterial();

            for (int i = 0; i < 36; i++)
            {
                float ang  = (float)rng.NextDouble() * Mathf.PI * 2f;
                float frac = 0.14f + Mathf.Sqrt((float)rng.NextDouble()) * 0.56f;
                float mul  = radiusMulFn(ang) * frac;
                float kx   = Mathf.Cos(ang) * radiusX * mul;
                float kz   = Mathf.Sin(ang) * radiusZ * mul;

                float bedY = SmoothMinecraftWorldGenerator.SampleHeight(riverCenter.x + kx, riverCenter.z + kz) - riverCenter.y;
                if (bedY > -1.25f) continue; // Hanya tumbuh di area cukup dalam

                float availHeight = Mathf.Max(0.6f, (-bedY) - 0.65f);
                float deepBonus = bedY < -4.5f ? 0.85f : 0f;
                float hScale = Mathf.Min(availHeight, 1.00f + deepBonus + (float)rng.NextDouble() * 1.85f);
                float wScale = 0.78f + (float)rng.NextDouble() * 0.45f;

                var go = new GameObject($"RiverSeagrass_{i + 1}");
                go.transform.SetParent(floraRoot.transform, false);
                go.transform.localPosition = new Vector3(kx, bedY - 0.05f, kz);
                go.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                go.transform.localScale = new Vector3(wScale, hScale, wScale);

                go.AddComponent<MeshFilter>().sharedMesh = kelpMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kelpMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        private static Mesh GetOrCreateRiverKelpMesh()
        {
            const string assetPath = "Assets/_Project/Art/Environment/RiverFish/Lake_RiverKelp.asset";
#if UNITY_EDITOR
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) return existing;
#endif
            var verts  = new List<Vector3>();
            var colors = new List<Color>();
            var uvs    = new List<Vector2>();
            var tris   = new List<int>();

            const int blades = 7;
            const int segsY  = 6;
            Color colRoot = new Color(0.08f, 0.24f, 0.12f);
            Color colMid  = new Color(0.16f, 0.44f, 0.19f);
            Color colTip  = new Color(0.32f, 0.64f, 0.25f);

            for (int b = 0; b < blades; b++)
            {
                float bAng = (b / (float)blades) * Mathf.PI * 2f + b * 0.37f;
                float rOff = (b == 0) ? 0f : 0.12f + (b % 3) * 0.06f;
                float bx0  = Mathf.Cos(bAng) * rOff;
                float bz0  = Mathf.Sin(bAng) * rOff;
                float bHeight = 0.72f + ((b * 37) % 10) * 0.032f;
                float halfW0  = 0.062f + (b % 2) * 0.015f;

                Vector3 outDir  = new Vector3(Mathf.Cos(bAng), 0f, Mathf.Sin(bAng));
                Vector3 sideDir = new Vector3(-outDir.z, 0f, outDir.x);

                int baseStart = verts.Count;
                for (int iy = 0; iy <= segsY; iy++)
                {
                    float fy = iy / (float)segsY;
                    float y  = fy * bHeight;
                    float wave = Mathf.Sin(fy * Mathf.PI * 1.4f + b * 1.1f) * 0.08f * fy;
                    float lean = fy * fy * 0.14f;
                    float hw = halfW0 * (1f - Mathf.Pow(fy, 1.35f) * 0.92f);

                    Vector3 center = new Vector3(bx0, y, bz0) + outDir * lean + sideDir * wave;
                    Color c = (fy < 0.5f) ? Color.Lerp(colRoot, colMid, fy * 2f) : Color.Lerp(colMid, colTip, (fy - 0.5f) * 2f);

                    verts.Add(center - sideDir * hw);
                    colors.Add(c);
                    uvs.Add(new Vector2(fy, 0.90f)); // uv.y = 0.90 mengaktifkan goyangan arus halus di RealisticLotus shader

                    verts.Add(center + sideDir * hw);
                    colors.Add(c);
                    uvs.Add(new Vector2(fy, 0.90f));
                }

                for (int iy = 0; iy < segsY; iy++)
                {
                    int i0 = baseStart + iy * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "Lake_RiverKelp" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var bnd = mesh.bounds;
            bnd.Expand(new Vector3(0.3f, 0.3f, 0.3f));
            mesh.bounds = bnd;

#if UNITY_EDITOR
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Environment/RiverFish"))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Art")) AssetDatabase.CreateFolder("Assets/_Project", "Art");
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Environment")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Environment");
                AssetDatabase.CreateFolder("Assets/_Project/Art/Environment", "RiverFish");
            }
            AssetDatabase.CreateAsset(mesh, assetPath);
#endif
            return mesh;
        }

        private static Material GetOrCreateRiverKelpMaterial()
        {
            const string matPath = "Assets/_Project/Art/Environment/RiverFish/M_Lake_RiverKelp.mat";
            var sh = Shader.Find("Eldara/RealisticLotus") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
#if UNITY_EDITOR
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sh) { name = "M_Lake_RiverKelp" };
                ConfigureKelpMat(mat);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                if (sh != null && mat.shader != sh) mat.shader = sh;
                ConfigureKelpMat(mat);
                EditorUtility.SetDirty(mat);
            }
            return mat;
#else
            var mat = new Material(sh) { name = "M_Lake_RiverKelp" };
            ConfigureKelpMat(mat);
            return mat;
#endif
        }

        private static void ConfigureKelpMat(Material mat)
        {
            if (mat == null) return;
            mat.enableInstancing = true;
            if (mat.HasProperty("_LeafGloss"))         mat.SetFloat("_LeafGloss", 0.35f);
            if (mat.HasProperty("_PetalTranslucency")) mat.SetFloat("_PetalTranslucency", 0.55f);
            if (mat.HasProperty("_BobAmplitude"))      mat.SetFloat("_BobAmplitude", 0.0f);  // Akar tetap menancap di dasar danau!
            if (mat.HasProperty("_BobSpeed"))          mat.SetFloat("_BobSpeed", 1.15f);
            if (mat.HasProperty("_PetalSway"))         mat.SetFloat("_PetalSway", 0.036f);   // Helai daun melambai lembut mengikuti arus
            if (mat.HasProperty("_BaseColor"))         mat.SetColor("_BaseColor", new Color(0.16f, 0.42f, 0.18f));
        }

        private static void BuildArchedRiverBridge(Transform parent, float spanX, float widthZ, Material matTimber, Material matDeck)
        {
            var bridge = new GameObject("Eldara_River_Bridge");
            bridge.transform.SetParent(parent, false);

            // Perhitungan geometri dinamis agar panjang dek & sudut ramp selalu pas menyentuh tanah (Y = 0)
            float midLen = Mathf.Max(6.0f, spanX * 0.52f);
            float rampLenX = (spanX - midLen) * 0.5f + 0.08f;
            float deckY = 0.42f;
            float slopeAngle = Mathf.Atan2(deckY, rampLenX) * Mathf.Rad2Deg;
            float rampLenSlope = rampLenX / Mathf.Cos(slopeAngle * Mathf.Deg2Rad);
            float rampCenterX = midLen * 0.5f + rampLenX * 0.5f;
            float rampCenterY = deckY * 0.5f;

            // 1. Dek tengah datar
            Part(PrimitiveType.Cube, "Deck_Center", bridge.transform, matDeck,
                new Vector3(0f, deckY, 0f), new Vector3(midLen + 0.1f, 0.14f, widthZ), true);

            // 2. Ramp Timur (sloping DOWN ke arah +X menuju jalan poros timur)
            Part(PrimitiveType.Cube, "Ramp_East", bridge.transform, matDeck,
                new Vector3(rampCenterX, rampCenterY, 0f), new Vector3(rampLenSlope, 0.14f, widthZ), true,
                new Vector3(0f, 0f, -slopeAngle));

            // 3. Ramp Barat (sloping DOWN ke arah -X menuju jalan poros barat)
            Part(PrimitiveType.Cube, "Ramp_West", bridge.transform, matDeck,
                new Vector3(-rampCenterX, rampCenterY, 0f), new Vector3(rampLenSlope, 0.14f, widthZ), true,
                new Vector3(0f, 0f, slopeAngle));

            // 4. Smooth Incline Transition Colliders di ujung jalan untuk memastikan CharacterController berjalan 100% mulus
            var transE = new GameObject("SmoothRamp_East");
            transE.transform.SetParent(bridge.transform, false);
            transE.transform.localPosition = new Vector3(rampCenterX + 2.0f, 0.04f, 0f);
            transE.transform.localRotation = Quaternion.Euler(0f, 0f, -slopeAngle);
            var boxE = transE.AddComponent<BoxCollider>();
            boxE.size = new Vector3(1.8f, 0.10f, widthZ);

            var transW = new GameObject("SmoothRamp_West");
            transW.transform.SetParent(bridge.transform, false);
            transW.transform.localPosition = new Vector3(-rampCenterX - 2.0f, 0.04f, 0f);
            transW.transform.localRotation = Quaternion.Euler(0f, 0f, slopeAngle);
            var boxW = transW.AddComponent<BoxCollider>();
            boxW.size = new Vector3(1.8f, 0.10f, widthZ);

            // 5. Tiang pancang jembatan otomatis mengikuti kedalaman dasar danau baru (menancap 0.9m ke tanah dasar, ujung atas rapi di bawah dek!)
            Vector3 lakeOrigin = parent.position;
            float pileTopY = deckY - 0.06f;
            foreach (float px in new[] { -midLen * 0.42f, 0f, midLen * 0.42f })
            {
                foreach (float pz in new[] { -widthZ * 0.44f, widthZ * 0.44f })
                {
                    float bedLocalY = SmoothMinecraftWorldGenerator.SampleHeight(lakeOrigin.x + px, lakeOrigin.z + pz) - lakeOrigin.y;
                    float pileBottomY = Mathf.Min(bedLocalY - 0.90f, -2.5f);
                    float halfH = (pileTopY - pileBottomY) * 0.5f;
                    float centerY = (pileTopY + pileBottomY) * 0.5f;
                    Part(PrimitiveType.Cylinder, "BridgePiling", bridge.transform, matTimber,
                        new Vector3(px, centerY, pz), new Vector3(0.30f, halfH, 0.30f), false);
                }
            }

            // 6. Pagar pembatas & railing yang mengikuti kontur jembatan secara natural
            foreach (float sz in new[] { -1f, 1f })
            {
                float pz = sz * (widthZ * 0.5f - 0.12f);

                // Railing tengah datar
                Part(PrimitiveType.Cube, "Handrail_Mid", bridge.transform, matTimber,
                    new Vector3(0f, deckY + 0.88f, pz), new Vector3(midLen, 0.10f, 0.12f), false);

                // Railing ramp timur melandai
                Part(PrimitiveType.Cube, "Handrail_East", bridge.transform, matTimber,
                    new Vector3(rampCenterX, rampCenterY + 0.88f, pz), new Vector3(rampLenSlope, 0.10f, 0.12f), false,
                    new Vector3(0f, 0f, -slopeAngle));

                // Railing ramp barat melandai
                Part(PrimitiveType.Cube, "Handrail_West", bridge.transform, matTimber,
                    new Vector3(-rampCenterX, rampCenterY + 0.88f, pz), new Vector3(rampLenSlope, 0.10f, 0.12f), false,
                    new Vector3(0f, 0f, slopeAngle));

                // Tiang-tiang pagar penyangga
                float[] postX = { -spanX * 0.48f, -spanX * 0.32f, -midLen * 0.5f, 0f, midLen * 0.5f, spanX * 0.32f, spanX * 0.48f };
                foreach (float px in postX)
                {
                    float py = (Mathf.Abs(px) <= midLen * 0.5f) ? (deckY + 0.44f) : (deckY + 0.44f - Mathf.Abs(px - Mathf.Sign(px) * midLen * 0.5f) * Mathf.Tan(slopeAngle * Mathf.Deg2Rad));
                    Part(PrimitiveType.Cube, "RailPost", bridge.transform, matTimber,
                        new Vector3(px, py, pz), new Vector3(0.16f, 0.95f, 0.16f), false);
                }

                // Barrier collider di sisi samping jembatan agar pemain tidak terpeleset jatuh ke sungai
                var barrier = new GameObject("SideBarrier");
                barrier.transform.SetParent(bridge.transform, false);
                barrier.transform.localPosition = new Vector3(0f, 0.75f, sz * (widthZ * 0.5f));
                var barCol = barrier.AddComponent<BoxCollider>();
                barCol.size = new Vector3(spanX + 0.2f, 1.2f, 0.15f);

                // Lentera gantung di 4 sudut tiang masuk jembatan
                AddBridgeLantern(bridge.transform, new Vector3( spanX * 0.48f, 1.05f, pz), new Color(1f, 0.78f, 0.35f));
                AddBridgeLantern(bridge.transform, new Vector3(-spanX * 0.48f, 1.05f, pz), new Color(1f, 0.78f, 0.35f));
            }
        }

        private static void BuildFishingDock(Transform parent, Vector3 localPos, Material matTimber, Material matDeck)
        {
            var dock = new GameObject("Fisherman_Wooden_Dock");
            dock.transform.SetParent(parent, false);
            dock.transform.localPosition = localPos;

            // Papan dermaga menjorok 4.5 meter ke atas air sungai
            Part(PrimitiveType.Cube, "Dock_Platform", dock.transform, matDeck, new Vector3(-2.0f, 0.26f, 0f), new Vector3(4.6f, 0.16f, 2.8f), true);

            // Tiang pancang kayu otomatis menancap penuh ke lereng dasar danau baru (ujung atas rapi di bawah papan dermaga!)
            Vector3 dockWorldBase = parent.position + localPos;
            float dockPileTopY = 0.22f;
            foreach (float px in new[] { -0.4f, -2.2f, -4.0f })
            {
                foreach (float pz in new[] { -1.2f, 1.2f })
                {
                    float bedLocalY = SmoothMinecraftWorldGenerator.SampleHeight(dockWorldBase.x + px, dockWorldBase.z + pz) - dockWorldBase.y;
                    float pileBottomY = Mathf.Min(bedLocalY - 0.85f, -2.2f);
                    float halfH = (dockPileTopY - pileBottomY) * 0.5f;
                    float centerY = (dockPileTopY + pileBottomY) * 0.5f;
                    Part(PrimitiveType.Cylinder, "DockPiling", dock.transform, matTimber,
                        new Vector3(px, centerY, pz), new Vector3(0.24f, halfH, 0.24f), false);
                }
            }

            // Tambatan tali & bakul ikan hasil tangkapan di ujung dermaga
            Part(PrimitiveType.Cylinder, "MooringPost", dock.transform, matTimber, new Vector3(-4.0f, 0.65f, -1.2f), new Vector3(0.24f, 0.45f, 0.24f), true);
            var catchBasket = Part(PrimitiveType.Cylinder, "FreshFishBasket", dock.transform, matDeck, new Vector3(-3.4f, 0.48f, 0.85f), new Vector3(0.65f, 0.30f, 0.65f), true);

            // Tambahkan komponen ResourcePickup agar pemain bisa mengambil ikan segar dari dermaga
            var pickup = catchBasket.AddComponent<ResourcePickup>();
            pickup.itemId = "fish";
            pickup.amount = 1;
            pickup.prompt = "Tekan E untuk mengambil Ikan Sungai Segar";
        }

        private static void BuildWoodenRowboat(Transform parent, Vector3 localPos, float yawDeg, Material matTimber, Material matDeck)
        {
            var boat = new GameObject("Wooden_Fishing_Boat");
            boat.transform.SetParent(parent, false);
            boat.transform.localPosition = localPos;
            boat.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Lambung perahu kayu
            Part(PrimitiveType.Cube, "HullBase", boat.transform, matTimber, new Vector3(0f, 0.05f, 0f), new Vector3(1.15f, 0.14f, 3.2f), false);
            Part(PrimitiveType.Cube, "Side_L", boat.transform, matDeck, new Vector3(-0.56f, 0.22f, 0f), new Vector3(0.10f, 0.36f, 3.3f), false, new Vector3(0f, 0f, 14f));
            Part(PrimitiveType.Cube, "Side_R", boat.transform, matDeck, new Vector3( 0.56f, 0.22f, 0f), new Vector3(0.10f, 0.36f, 3.3f), false, new Vector3(0f, 0f, -14f));
            Part(PrimitiveType.Cube, "Bow", boat.transform, matTimber, new Vector3(0f, 0.24f,  1.65f), new Vector3(0.75f, 0.38f, 0.35f), false, new Vector3(-20f, 0f, 0f));
            Part(PrimitiveType.Cube, "Stern", boat.transform, matTimber, new Vector3(0f, 0.24f, -1.65f), new Vector3(0.85f, 0.38f, 0.25f), false, new Vector3(15f, 0f, 0f));
            // Bangku dayung
            Part(PrimitiveType.Cube, "Seat_F", boat.transform, matTimber, new Vector3(0f, 0.25f,  0.55f), new Vector3(1.05f, 0.06f, 0.28f), false);
            Part(PrimitiveType.Cube, "Seat_B", boat.transform, matTimber, new Vector3(0f, 0.25f, -0.55f), new Vector3(1.05f, 0.06f, 0.28f), false);
        }

        private static Material GetOrCreateWaterMat()
        {
            var shader = Shader.Find("Eldara/RealisticWater") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "M_River_WaterSurface" };
            if (shader.name == "Eldara/RealisticWater")
            {
                mat.SetColor("_DeepColor",    new Color(0.03f, 0.22f, 0.36f, 0.80f));
                mat.SetColor("_ShallowColor", new Color(0.12f, 0.58f, 0.66f, 0.36f));
                mat.SetColor("_FresnelColor", new Color(0.76f, 0.90f, 1.00f, 1.00f));
                mat.SetColor("_FoamColor",    new Color(0.94f, 0.98f, 1.00f, 1.00f));
                mat.SetFloat("_Smoothness",   0.96f);
                mat.SetFloat("_WaveSpeed",    1.15f);
                mat.SetFloat("_WaveScale",    0.65f);
                mat.SetFloat("_WaveStrength", 0.62f);
                mat.SetFloat("_WaveHeight",   0.042f);
                mat.SetFloat("_FoamAmount",   0.85f);
            }
            else
            {
                Color waterCol = new Color(0.15f, 0.58f, 0.80f, 0.55f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", waterCol);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", waterCol);
                if (mat.HasProperty("_Surface"))
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.renderQueue = 3000;
                }
            }
            return mat;
        }

        private static void AddBridgeLantern(Transform parent, Vector3 localPos, Color color, float range = 8f)
        {
            var lantern = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lantern.name = "BridgeLantern";
            lantern.transform.SetParent(parent, false);
            lantern.transform.localPosition = localPos;
            lantern.transform.localScale = new Vector3(0.18f, 0.28f, 0.18f);
            var col = lantern.GetComponent<Collider>();
            if (col) Object.DestroyImmediate(col);

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = MakeMat("BridgeLanternGlow", shader, color, 0.9f, 0f, color * 2.5f);
            lantern.GetComponent<Renderer>().sharedMaterial = mat;

            var light = lantern.AddComponent<Light>();
            light.color = color;
            light.range = range;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;
        }

        private static Material MakeMat(string name, Shader shader, Color col, float smoothness, float metallic = 0f, Color? emission = null)
        {
            var m = new Material(shader) { name = $"M_River_{name}" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Material mat,
            Vector3 pos, Vector3 scale, bool collider, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler != default) go.transform.localRotation = Quaternion.Euler(euler);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null)
                {
                    if (Application.isPlaying) Object.Destroy(c);
                    else Object.DestroyImmediate(c);
                }
            }
            return go;
        }
    }

    /// <summary>
    /// Komponen animasi & navigasi renang ikan sungai 3D realistis di dalam Danau & Sungai Eldara:
    /// - Menyimpan seluruh parameter secara serialisasi agar selalu terjaga saat scene disimpan & dimuat ulang
    /// - Menggerakkan animasi liukan tubuh/ekor GPU (shader "Eldara/OceanFish") via MaterialPropertyBlock
    /// - Berenang berkelok halus di berbagai kedalaman danau sambil menghindari dasar lereng & permukaan air
    /// </summary>
    public class RiverFishSwimmer : MonoBehaviour
    {
        private static readonly int PropPhaseOffset = Shader.PropertyToID("_PhaseOffset");
        private static readonly int PropSwimSpeed   = Shader.PropertyToID("_SwimSpeed");
        private static readonly int PropSwimAmp     = Shader.PropertyToID("_SwimAmp");

        [SerializeField] private Transform riverOrigin;
        [SerializeField] private float boundHalfX = 10.5f;
        [SerializeField] private float boundHalfZ = 24.5f;
        [SerializeField] private float baseDepthY = -1.6f;
        [SerializeField] private float swimSpeed = 2.0f;
        [SerializeField] private float phaseOffset = 0f;
        [SerializeField] private float waterSurfaceY = 0.025f;
        [SerializeField] private float maxLakeDepth = 5.60f;
        [SerializeField] private bool  isVillageLake = true;
        [SerializeField] private float baseSwimFreq = 8.2f;
        [SerializeField] private float baseSwimAmp = 0.085f;

        private Transform tailPivot;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock mpb;
        private Vector3 targetLocalPos;
        private float retargetTimer;
        private float currentRoll;

        public void Configure(Transform origin, float halfX, float halfZ, float depthY, float speed, float offset)
        {
            Configure(origin, halfX, halfZ, depthY, speed, offset, 0.025f, SmoothMinecraftWorldGenerator.VillageLakeMaxDepth, true, 8.2f, 0.085f);
        }

        public void Configure(
            Transform origin, float halfX, float halfZ, float depthY, float speed, float offset,
            float waterSurfY, float maxDepth, bool villageLake, float gpuSwimFreq, float gpuSwimAmp)
        {
            riverOrigin   = origin;
            boundHalfX    = Mathf.Max(2.0f, halfX);
            boundHalfZ    = Mathf.Max(2.0f, halfZ);
            baseDepthY    = depthY;
            swimSpeed     = Mathf.Max(0.8f, speed);
            phaseOffset   = offset;
            waterSurfaceY = waterSurfY;
            maxLakeDepth  = Mathf.Max(1.5f, maxDepth);
            isVillageLake = villageLake;
            baseSwimFreq  = Mathf.Max(3.0f, gpuSwimFreq);
            baseSwimAmp   = Mathf.Clamp(gpuSwimAmp, 0.03f, 0.14f);

            ApplyGpuSwimParams(baseSwimFreq, baseSwimAmp);
            PickNextTarget();
        }

        void OnEnable()
        {
            ApplyGpuSwimParams(baseSwimFreq, baseSwimAmp);
        }

        void Start()
        {
            tailPivot = transform.Find("TailPivot");
            if (riverOrigin == null && transform.parent != null)
                riverOrigin = transform.parent.parent != null ? transform.parent.parent : transform.parent;
            if (boundHalfX <= 0f) boundHalfX = 10.5f;
            if (boundHalfZ <= 0f) boundHalfZ = 24.5f;
            if (swimSpeed <= 0.1f) swimSpeed = 2.0f;

            ApplyGpuSwimParams(baseSwimFreq, baseSwimAmp);
            PickNextTarget();
        }

        private void ApplyGpuSwimParams(float freq, float amp)
        {
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetFloat(PropPhaseOffset, phaseOffset);
            mpb.SetFloat(PropSwimSpeed, freq);
            mpb.SetFloat(PropSwimAmp, amp);
            meshRenderer.SetPropertyBlock(mpb);
        }

        void PickNextTarget()
        {
            float ang  = Random.Range(0f, Mathf.PI * 2f);
            float frac = Mathf.Sqrt(Random.value) * 0.84f;
            float nx   = Mathf.Cos(ang) * boundHalfX * frac;
            float nz   = Mathf.Sin(ang) * boundHalfZ * frac;

            float floorY = RiverFishBuilder.SampleLocalLakeFloorY(
                riverOrigin, nx, nz, waterSurfaceY, maxLakeDepth, isVillageLake, boundHalfX, boundHalfZ);
            float minY = floorY + 0.55f;
            float maxY = waterSurfaceY - 0.50f;
            if (minY > maxY) minY = maxY;

            float ny = Mathf.Clamp(baseDepthY + Random.Range(-0.75f, 0.75f), minY, maxY);
            targetLocalPos = new Vector3(nx, ny, nz);
            retargetTimer  = Random.Range(3.2f, 7.2f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            retargetTimer -= dt;
            Vector3 localPos = transform.localPosition;
            Vector3 toTarget = targetLocalPos - localPos;
            if (retargetTimer <= 0f || toTarget.sqrMagnitude < 1.6f)
            {
                PickNextTarget();
                toTarget = targetLocalPos - localPos;
            }

            float turnIntensity = 0f;
            if (toTarget.sqrMagnitude > 0.002f)
            {
                Vector3 desiredDir = toTarget.normalized;
                // Batasi sudut naik-turun ikan agar tampak anggun & alami (tidak menukik vertikal)
                desiredDir.y = Mathf.Clamp(desiredDir.y, -0.36f, 0.36f);
                desiredDir.Normalize();

                Quaternion currentRot = transform.localRotation;
                Quaternion targetRot  = Quaternion.LookRotation(desiredDir, Vector3.up);
                float angleDelta = Quaternion.Angle(currentRot, targetRot);
                turnIntensity = Mathf.Clamp01(angleDelta / 65f);

                // Hitung arah belok kiri/kanan untuk sedikit miring tubuh alami (banking)
                Vector3 curFwd = currentRot * Vector3.forward;
                float crossY = Vector3.Cross(curFwd, desiredDir).y;
                float targetRoll = Mathf.Clamp(-crossY * 26f, -14f, 14f);
                currentRoll = Mathf.Lerp(currentRoll, targetRoll, dt * 3.5f);

                Quaternion smoothed = Quaternion.Slerp(currentRot, targetRot, dt * 2.2f);
                Vector3 eul = smoothed.eulerAngles;
                transform.localRotation = Quaternion.Euler(eul.x, eul.y, currentRoll);
            }

            // Sedikit variasi dorongan ekor dinamis (lebih cepat saat berbelok, meluncur mulus saat lurus)
            float speedMul = 1.0f + 0.16f * Mathf.Sin(Time.time * 1.15f + phaseOffset) + 0.22f * turnIntensity;
            localPos += (transform.localRotation * Vector3.forward) * (swimSpeed * speedMul * dt);

            // Jaga ikan tetap berada aman di dalam badan air & selalu di atas dasar lereng danau
            float floorHere = RiverFishBuilder.SampleLocalLakeFloorY(
                riverOrigin, localPos.x, localPos.z, waterSurfaceY, maxLakeDepth, isVillageLake, boundHalfX, boundHalfZ);
            float safeMinY = floorHere + 0.45f;
            float safeMaxY = waterSurfaceY - 0.42f;
            if (localPos.y < safeMinY) localPos.y = Mathf.Lerp(localPos.y, safeMinY, dt * 6f);
            if (localPos.y > safeMaxY) localPos.y = Mathf.Lerp(localPos.y, safeMaxY, dt * 6f);

            transform.localPosition = localPos;

            // Update kecepatan kibasan ekor GPU sesuai dinamika renang
            if (meshRenderer != null)
            {
                ApplyGpuSwimParams(baseSwimFreq * (0.95f + 0.45f * turnIntensity), baseSwimAmp * (0.95f + 0.28f * turnIntensity));
            }
            else if (tailPivot != null)
            {
                float wave = Mathf.Sin((Time.time + phaseOffset) * swimSpeed * 4.5f);
                tailPivot.localRotation = Quaternion.Euler(0f, wave * 26f, 0f);
            }
        }
    }
}
