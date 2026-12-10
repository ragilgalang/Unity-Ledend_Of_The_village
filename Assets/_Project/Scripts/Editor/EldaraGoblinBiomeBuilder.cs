#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembangun Bioma &amp; Benteng Rawa Goblin Ultra-HD Realistis di SampleScene:
    /// - Menyimpan seluruh mesh organik HD ke Mesh_GoblinBiomeHD.asset (GPU Instancing aktif, bebas bloat scene).
    /// - Pohon Rawa Purba berakar melilit + sulur menggantung (2 varian HD, dapat ditebang).
    /// - Jamur Raksasa Bercahaya Bioluminesen (Teal &amp; Ungu Racun) + Batu Kristal Racun (dapat ditambang).
    /// - Benteng &amp; Kampung Rawa Goblin di (-360, -660): Gerbang Palisade Berduri, 3 Menara Pengawas + AlarmBell,
    ///   6 Gubuk Perang Goblin, Kuali Racun &amp; Api Unggun Berkedip, Tahta Batu Raja Goblin, &amp; 28 Goblin + Boss Raja Goblin!
    /// </summary>
    public static class EldaraGoblinBiomeBuilder
    {
        public const string StrongholdRootName = "--- GOBLIN BIOME STRONGHOLD ---";
        private const string AssetDir          = "Assets/_Project/Art/Environment/MinecraftSmooth";
        private const string GoblinMeshAsset   = AssetDir + "/Mesh_GoblinBiomeHD.asset";
        private const string MedTexDir         = "Assets/_Project/Art/MedievalVillage/Textures";

        public static readonly Vector2 StrongholdCenter = new Vector2(-360f, -660f);

        private static Mesh cachedSwampTrunkA, cachedSwampTrunkB;
        private static Mesh cachedSwampCanopyA, cachedSwampCanopyB;
        private static Mesh cachedMushroomStem;
        private static Mesh cachedMushroomCap;
        private static Mesh cachedCrystalBase;
        private static Mesh cachedCrystalSpires;

        public struct GoblinMaterialPack
        {
            public Material swampBark;
            public Material swampFoliage;
            public Material mushStem;
            public Material mushCapTeal;
            public Material mushCapViolet;
            public Material darkStone;
            public Material toxicCrystal;
            public Material palisadeTimber;
            public Material thatchRoof;
            public Material warBanner;
            public Material ironMetal;
            public Material fireEmber;
            public Material goldTreasure;
        }

        public static void ResetCaches()
        {
            cachedSwampTrunkA = cachedSwampTrunkB = null;
            cachedSwampCanopyA = cachedSwampCanopyB = null;
            cachedMushroomStem = cachedMushroomCap = null;
            cachedCrystalBase = cachedCrystalSpires = null;
        }

        public static GoblinMaterialPack CreateOrLoadMaterials()
        {
            Shader lit     = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader vcol    = Shader.Find("Eldara/VertexColorLit") ?? lit;
            Shader foliage = Shader.Find("Eldara/RealisticFoliage") ?? lit;

            var woodBase = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_WoodTrim_BaseColor.png");
            var woodNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_WoodTrim_Normal.png");
            var rockBase = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_RockTrim_BaseColor.png");
            var rockNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MedTexDir}/T_RockTrim_Normal.png");

            return new GoblinMaterialPack
            {
                swampBark      = MakeVColMat("M_Goblin_SwampBark", vcol, Color.white, 0.14f, 0.12f),
                swampFoliage   = MakeFoliageMat("M_Goblin_SwampFoliage", foliage, Color.white, 0.22f, 0.44f),
                mushStem       = MakePbrMat("M_Goblin_MushStem", lit, new Color(0.76f, 0.78f, 0.68f), 0.24f, null, null, Vector2.one, 0f),
                mushCapTeal    = MakePbrMat("M_Goblin_MushCapTeal", lit, new Color(0.14f, 0.78f, 0.68f), 0.42f, null, null, Vector2.one, 0f, new Color(0.14f, 0.92f, 0.76f) * 1.45f),
                mushCapViolet  = MakePbrMat("M_Goblin_MushCapViolet", lit, new Color(0.56f, 0.24f, 0.86f), 0.42f, null, null, Vector2.one, 0f, new Color(0.68f, 0.28f, 1.00f) * 1.35f),
                darkStone      = MakePbrMat("M_Goblin_DarkBasalt", lit, new Color(0.24f, 0.27f, 0.25f), 0.18f, rockBase, rockNorm, new Vector2(2f, 2f), 0.95f),
                toxicCrystal   = MakePbrMat("M_Goblin_ToxicCrystal", lit, new Color(0.22f, 0.95f, 0.48f), 0.75f, null, null, Vector2.one, 0f, new Color(0.18f, 1.00f, 0.44f) * 2.1f),
                palisadeTimber = MakePbrMat("M_Goblin_Timber", lit, new Color(0.32f, 0.22f, 0.14f), 0.12f, woodBase, woodNorm, new Vector2(2f, 6f), 1.05f),
                thatchRoof     = MakePbrMat("M_Goblin_Thatch", lit, new Color(0.28f, 0.30f, 0.17f), 0.08f, woodBase, woodNorm, new Vector2(4f, 4f), 0.85f),
                warBanner      = MakePbrMat("M_Goblin_WarBanner", lit, new Color(0.62f, 0.10f, 0.12f), 0.16f, null, null, Vector2.one, 0f),
                ironMetal      = MakePbrMat("M_Goblin_Iron", lit, new Color(0.30f, 0.33f, 0.36f), 0.56f, rockBase, rockNorm, Vector2.one, 0.45f),
                fireEmber      = MakePbrMat("M_Goblin_FireEmber", lit, new Color(1.00f, 0.54f, 0.12f), 0.40f, null, null, Vector2.one, 0f, new Color(1.00f, 0.46f, 0.08f) * 2.8f),
                goldTreasure   = MakePbrMat("M_Goblin_GoldLoot", lit, new Color(0.96f, 0.76f, 0.22f), 0.78f, null, null, Vector2.one, 0f, new Color(0.28f, 0.20f, 0.03f)),
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  1. BENTENG & KAMPUNG RAWA GOBLIN DI (-360, -660)
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildGoblinStronghold(GoblinMaterialPack m)
        {
            var old = GameObject.Find(StrongholdRootName);
            while (old != null)
            {
                Object.DestroyImmediate(old);
                old = GameObject.Find(StrongholdRootName);
            }

            var root = new GameObject(StrongholdRootName);
            var rng = new System.Random(2026666);
            Vector2 ctr = StrongholdCenter;
            float baseY = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(ctr.x, ctr.y);

            // A. Lingkaran Palisade Kayu Berduri (radius 44m, bukaan gerbang lebar di Utara menghadap Desa!)
            var wallGroup = new GameObject("Stronghold_PalisadeWalls").transform;
            wallGroup.SetParent(root.transform, false);
            const int stakeCount = 92;
            const float wallR = 44f;
            for (int i = 0; i < stakeCount; i++)
            {
                float ang = (i / (float)stakeCount) * Mathf.PI * 2f;
                // Sisakan celah gerbang utama di sisi Utara (+Z: ang ≈ PI/2)
                float degFromNorth = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, 90f));
                if (degFromNorth < 12f) continue;

                float wx = ctr.x + Mathf.Cos(ang) * wallR;
                float wz = ctr.y + Mathf.Sin(ang) * wallR;
                float wy = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(wx, wz);

                var stake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stake.name = $"PalisadeLog_{i}";
                stake.transform.SetParent(wallGroup, false);
                float h = 4.6f + (float)rng.NextDouble() * 1.4f;
                stake.transform.position = new Vector3(wx, wy + h * 0.44f, wz);
                stake.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 8f, ang * Mathf.Rad2Deg, ((float)rng.NextDouble() - 0.5f) * 8f);
                stake.transform.localScale = new Vector3(0.68f, h * 0.5f, 0.68f);
                stake.GetComponent<Renderer>().sharedMaterial = m.palisadeTimber;

                // Ujung runcing kayu
                if (i % 2 == 0)
                {
                    var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tip.transform.SetParent(stake.transform, false);
                    tip.transform.localPosition = new Vector3(0f, 1.04f, 0f);
                    tip.transform.localRotation = Quaternion.Euler(0f, 45f, 45f);
                    tip.transform.localScale = new Vector3(0.55f, 0.30f, 0.55f);
                    tip.GetComponent<Renderer>().sharedMaterial = m.palisadeTimber;
                    Object.DestroyImmediate(tip.GetComponent<Collider>());
                }
            }

            // B. Gerbang Utama Benteng Goblin (Menghadap Utara di Z = -616)
            BuildGoblinEntranceGate(root.transform, new Vector3(ctr.x, SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(ctr.x, ctr.y + wallR), ctr.y + wallR), m);

            // C. 3 Menara Pengawas Kayu Tinggi + Lonceng Alarm + Obor Api Berkedip
            Vector2[] towerOffsets =
            {
                new Vector2(-14f,  42f), // Kiri Gerbang Utara
                new Vector2( 14f,  42f), // Kanan Gerbang Utara
                new Vector2(  0f, -40f)  // Belakang Tahta Raja
            };
            for (int t = 0; t < towerOffsets.Length; t++)
            {
                Vector2 tp = ctr + towerOffsets[t];
                float ty = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(tp.x, tp.y);
                BuildGoblinWatchtower(root.transform, $"Goblin_Watchtower_{t + 1}", new Vector3(tp.x, ty, tp.y), m, addBell: t < 2);
            }

            // D. 6 Gubuk Perang Goblin melingkari pelataran
            Vector2[] hutOffsets =
            {
                new Vector2(-26f,  18f),
                new Vector2( 26f,  18f),
                new Vector2(-30f,  -4f),
                new Vector2( 30f,  -4f),
                new Vector2(-22f, -24f),
                new Vector2( 22f, -24f)
            };
            for (int h = 0; h < hutOffsets.Length; h++)
            {
                Vector2 hp = ctr + hutOffsets[h];
                float hy = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(hp.x, hp.y);
                float yawToCenter = Mathf.Atan2(-hutOffsets[h].x, -hutOffsets[h].y) * Mathf.Rad2Deg;
                BuildGoblinWarHut(root.transform, $"Goblin_WarHut_{h + 1}", new Vector3(hp.x, hy, hp.y), yawToCenter, m);
            }

            // E. Tahta Batu Obsidian & Altar Raja Goblin tepat di jantung benteng (-360, -660)
            BuildGoblinKingThrone(root.transform, new Vector3(ctr.x, baseY, ctr.y), m);

            // F. 2 Kuali Racun Berbuih + Zona Gas Racun (PoisonGasZone) di sayap pelataran
            Vector2[] cauldronOffsets = { new Vector2(-14f, 6f), new Vector2(14f, 6f) };
            for (int c = 0; c < cauldronOffsets.Length; c++)
            {
                Vector2 cp = ctr + cauldronOffsets[c];
                float cy = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(cp.x, cp.y);
                BuildPoisonCauldron(root.transform, $"Goblin_PoisonCauldron_{c + 1}", new Vector3(cp.x, cy, cp.y), m);
            }

            // G. Pohon Rawa & Jamur Bercahaya dekoratif di sudut-sudut Benteng
            for (int d = 0; d < 12; d++)
            {
                float ang = (d / 12f) * Mathf.PI * 2f + 0.2f;
                float r = 34f + (d % 2) * 4f;
                float dx = ctr.x + Mathf.Cos(ang) * r;
                float dz = ctr.y + Mathf.Sin(ang) * r;
                float dy = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(dx, dz);
                BuildGiantGlowMushroom(root.transform, new Vector3(dx, dy, dz), 0.95f + (float)rng.NextDouble() * 0.65f, d % 2 == 0, rng, m);
            }

            // H. Pasukan Goblin HD (Raja Goblin + Pengawal + Dukun Racun + Pengintai + Patroli Luar)
            var armyRoot = new GameObject("Stronghold_GoblinArmy").transform;
            armyRoot.SetParent(root.transform, false);

            // 1. BOSS RAJA GOBLIN di depan Tahta Batu (-360, -654)
            Vector3 kingPos = new Vector3(ctr.x, SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(ctr.x, ctr.y + 5.5f), ctr.y + 5.5f);
            GoblinWildAI.SpawnSingle(GoblinRole.King, 0, kingPos, 0f, armyRoot, "BOSS_Raja_Goblin");

            // 2. Pengawal & Dukun di dalam Benteng
            (Vector2 off, GoblinRole role)[] garrison =
            {
                (new Vector2( -5f,  10f), GoblinRole.Warrior),
                (new Vector2(  5f,  10f), GoblinRole.Warrior),
                (new Vector2(-12f,  14f), GoblinRole.Shaman),
                (new Vector2( 12f,  14f), GoblinRole.Shaman),
                (new Vector2( -8f,  34f), GoblinRole.Scout),
                (new Vector2(  8f,  34f), GoblinRole.Scout),
                (new Vector2(-20f,   4f), GoblinRole.Warrior),
                (new Vector2( 20f,   4f), GoblinRole.Warrior),
                (new Vector2(-16f, -15f), GoblinRole.Shaman),
                (new Vector2( 16f, -15f), GoblinRole.Warrior),
                (new Vector2(  0f,  26f), GoblinRole.Warrior),
                (new Vector2( -3f,  46f), GoblinRole.Scout),
                (new Vector2(  4f,  48f), GoblinRole.Warrior),
            };
            for (int g = 0; g < garrison.Length; g++)
            {
                Vector2 gp = ctr + garrison[g].off;
                float gy = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(gp.x, gp.y);
                GoblinWildAI.SpawnSingle(garrison[g].role, g, new Vector3(gp.x, gy, gp.y), (float)rng.NextDouble() * 360f, armyRoot, $"Goblin_{garrison[g].role}_{g + 1:00}");
            }

            // 3. Patroli Goblin di Hutan Rawa sekitar 3 Kolam Rawa Goblin
            Vector2[] wildCampCenters =
            {
                new Vector2(-435f, -595f),
                new Vector2(-285f, -640f),
                new Vector2(-530f, -720f),
                new Vector2(-180f, -575f),
                new Vector2(-410f, -770f)
            };
            for (int w = 0; w < wildCampCenters.Length; w++)
            {
                for (int k = 0; k < 3; k++)
                {
                    float a = (k / 3f) * Mathf.PI * 2f + w;
                    float wx = wildCampCenters[w].x + Mathf.Cos(a) * 6.5f;
                    float wz = wildCampCenters[w].y + Mathf.Sin(a) * 6.5f;
                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 3.5f)) continue;
                    float wy = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(wx, wz);
                    GoblinRole gr = k == 0 ? GoblinRole.Warrior : (k == 1 ? GoblinRole.Scout : GoblinRole.Shaman);
                    GoblinWildAI.SpawnSingle(gr, w + k, new Vector3(wx, wy, wz), (float)rng.NextDouble() * 360f, armyRoot, $"WildGoblin_{gr}_{w + 1}_{k + 1}");
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  2. PASS HUTAN RAWA GOBLIN LUAS (POHON RAWA, JAMUR BERCAHAYA, KRISTAL)
        // ═══════════════════════════════════════════════════════════════════════
        public static void PopulateDedicatedGoblinSwampForestPass(Transform floraRoot, GoblinMaterialPack m)
        {
            if (floraRoot == null) return;

            var chunkMap = new Dictionary<Vector2Int, Transform>();
            for (int i = 0; i < floraRoot.childCount; i++)
            {
                var ch = floraRoot.GetChild(i);
                if (ch == null || !ch.name.StartsWith("Chunk_")) continue;
                var parts = ch.name.Split('_');
                if (parts.Length >= 3 && int.TryParse(parts[1], out int cx) && int.TryParse(parts[2], out int cz))
                    chunkMap[new Vector2Int(cx, cz)] = ch;
            }

            const float chunkSz = 25f;
            Transform GetChunk(float x, float z)
            {
                var key = new Vector2Int(Mathf.FloorToInt(x / chunkSz), Mathf.FloorToInt(z / chunkSz));
                if (!chunkMap.TryGetValue(key, out var tr) || tr == null)
                {
                    var go = new GameObject($"Chunk_{key.x}_{key.y}");
                    go.transform.SetParent(floraRoot, false);
                    tr = go.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            var rng = new System.Random(2026777);
            float minBound = -SmoothMinecraftWorldGenerator.WorldHalfSize + 36f;
            int treeCount = 0, mushCount = 0, crystalCount = 0;

            // A. Pohon Rawa Goblin Purba berakar melilit (grid 22m di seluruh Rawa Goblin)
            for (float gx = minBound; gx <= 18f; gx += 22f)
            {
                for (float gz = minBound; gz <= -475f; gz += 22f)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 15f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 15f;
                    if (Vector2.Distance(new Vector2(x, z), StrongholdCenter) < 52f) continue;
                    if (SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 3.2f)) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out Vector3 n);
                    if (n.y < 0.52f) continue;

                    double roll = rng.NextDouble();
                    var chTr = GetChunk(x, z);
                    if (roll < 0.62)
                    {
                        BuildTwistedSwampTree(chTr, new Vector3(x, y, z), 0.92f + (float)rng.NextDouble() * 0.58f, rng, m);
                        treeCount++;
                    }
                    else if (roll < 0.84)
                    {
                        BuildGiantGlowMushroom(chTr, new Vector3(x, y, z), 0.85f + (float)rng.NextDouble() * 0.85f, rng.NextDouble() < 0.65, rng, m);
                        mushCount++;
                    }
                    else
                    {
                        BuildToxicCrystalCrag(chTr, new Vector3(x, y, z), 0.95f + (float)rng.NextDouble() * 0.75f, rng, m);
                        crystalCount++;
                    }
                }
            }

            // B. Jamur bercahaya tambahan di tepi 3 Kolam Rawa Goblin
            var lakes = SmoothMinecraftWorldGenerator.NaturalLakes;
            for (int i = 0; i < lakes.Length; i++)
            {
                if (!lakes[i].name.Contains("Goblin")) continue;
                var lk = lakes[i];
                for (int a = 0; a < 14; a++)
                {
                    float ang = (a / 14f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.25f;
                    float r = lk.radius + 2.5f + (float)rng.NextDouble() * 6.5f;
                    float lx = lk.centerXZ.x + Mathf.Cos(ang) * r;
                    float lz = lk.centerXZ.y + Mathf.Sin(ang) * r;
                    if (Vector2.Distance(new Vector2(lx, lz), StrongholdCenter) < 47f) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(lx, lz, 1.5f)) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(lx, lz, out float ly, out _);
                    var chTr = GetChunk(lx, lz);
                    if (a % 3 == 0)
                    {
                        BuildTwistedSwampTree(chTr, new Vector3(lx, ly, lz), 1.05f + (float)rng.NextDouble() * 0.45f, rng, m);
                        treeCount++;
                    }
                    else
                    {
                        BuildGiantGlowMushroom(chTr, new Vector3(lx, ly, lz), 0.80f + (float)rng.NextDouble() * 0.70f, a % 2 == 0, rng, m);
                        mushCount++;
                    }
                }
            }

            Debug.Log($"[EldaraGoblinBiome] Hutan Rawa Goblin HD selesai: {treeCount} Pohon Rawa Purba, {mushCount} Jamur Bercahaya, {crystalCount} Kristal Racun + Benteng Raja Goblin!");
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  3. PEMBANGUN OBJEK ARSITEKTUR & FLORA HD
        // ═══════════════════════════════════════════════════════════════════════
        public static void BuildTwistedSwampTree(Transform parent, Vector3 pos, float scale, System.Random rng, GoblinMaterialPack m)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 1.1f * scale);
            float sink = Mathf.Clamp(0.28f + slopeDrop * 0.60f, 0.24f, 1.25f);
            int variant = rng.Next(0, 2);

            var root = new GameObject("Goblin_Swamp_Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var trunkGo = new GameObject("Trunk");
            trunkGo.transform.SetParent(root.transform, false);
            trunkGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateSwampTrunkMesh(variant);
            var tMr = trunkGo.AddComponent<MeshRenderer>();
            tMr.sharedMaterial = m.swampBark;
            tMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            tMr.receiveShadows = true;

            var canopyGo = new GameObject("Canopy_Foliage");
            canopyGo.transform.SetParent(root.transform, false);
            canopyGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateSwampCanopyMesh(variant);
            var cMr = canopyGo.AddComponent<MeshRenderer>();
            cMr.sharedMaterial = m.swampFoliage;
            cMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            cMr.receiveShadows = true;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 4.6f, 0f);
            col.radius = 0.62f;
            col.height = 9.2f;
        }

        public static void BuildGiantGlowMushroom(Transform parent, Vector3 pos, float scale, bool isTeal, System.Random rng, GoblinMaterialPack m)
        {
            var root = new GameObject("Goblin_GiantMushroom");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - 0.14f, pos.z);
            root.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 10f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 10f);
            root.transform.localScale = Vector3.one * scale;

            var stemGo = new GameObject("Stem");
            stemGo.transform.SetParent(root.transform, false);
            stemGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateMushroomStemMesh();
            stemGo.AddComponent<MeshRenderer>().sharedMaterial = m.mushStem;

            var capGo = new GameObject("Cap");
            capGo.transform.SetParent(root.transform, false);
            capGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateMushroomCapMesh();
            capGo.AddComponent<MeshRenderer>().sharedMaterial = isTeal ? m.mushCapTeal : m.mushCapViolet;
        }

        public static void BuildToxicCrystalCrag(Transform parent, Vector3 pos, float scale, System.Random rng, GoblinMaterialPack m)
        {
            var root = new GameObject("Goblin_ToxicCrystal_Rock");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, pos.y - 0.25f, pos.z);
            root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var rockGo = new GameObject("BasaltCrag");
            rockGo.transform.SetParent(root.transform, false);
            rockGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateCrystalBaseMesh();
            rockGo.AddComponent<MeshRenderer>().sharedMaterial = m.darkStone;

            var cryGo = new GameObject("ToxicCrystals");
            cryGo.transform.SetParent(root.transform, false);
            cryGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateCrystalSpiresMesh();
            cryGo.AddComponent<MeshRenderer>().sharedMaterial = m.toxicCrystal;

            var col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.radius = 1.25f;
        }

        private static void BuildGoblinEntranceGate(Transform parent, Vector3 pos, GoblinMaterialPack m)
        {
            var gate = new GameObject("Goblin_Stronghold_Gate").transform;
            gate.SetParent(parent, false);
            gate.position = pos;

            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cylinder, gate, new Vector3(s * 5.2f, 4.2f, 0f), Vector3.zero, new Vector3(1.1f, 4.4f, 1.1f), m.palisadeTimber, true);
                Prim(PrimitiveType.Cube, gate, new Vector3(s * 5.2f, 6.2f, 0.7f), new Vector3(0f, 0f, s * 10f), new Vector3(0.9f, 2.8f, 0.12f), m.warBanner, false);
                BuildBrazier(gate, new Vector3(s * 5.2f, 8.6f, 0f), m, withLight: true);
            }
            // Palang gerbang atas berduri
            Prim(PrimitiveType.Cylinder, gate, new Vector3(0f, 7.6f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.85f, 6.2f, 0.85f), m.palisadeTimber, false);
            Prim(PrimitiveType.Sphere, gate, new Vector3(0f, 8.2f, 0.45f), Vector3.zero, new Vector3(1.3f, 1.5f, 1.1f), m.mushStem, false);
            Prim(PrimitiveType.Sphere, gate, new Vector3(0f, 8.2f, 0.95f), Vector3.zero, new Vector3(0.32f, 0.28f, 0.32f), m.toxicCrystal, false);
        }

        private static void BuildGoblinWatchtower(Transform parent, string name, Vector3 pos, GoblinMaterialPack m, bool addBell)
        {
            var tw = new GameObject(name).transform;
            tw.SetParent(parent, false);
            tw.position = pos;

            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Prim(PrimitiveType.Cylinder, tw, new Vector3(sx * 1.9f, 4.4f, sz * 1.9f), Vector3.zero, new Vector3(0.42f, 4.6f, 0.42f), m.palisadeTimber, true);

            // Lantai dek & pagar pengawas
            Prim(PrimitiveType.Cube, tw, new Vector3(0f, 6.2f, 0f), Vector3.zero, new Vector3(4.8f, 0.38f, 4.8f), m.palisadeTimber, true);
            Prim(PrimitiveType.Cube, tw, new Vector3(0f, 9.2f, 0f), Vector3.zero, new Vector3(5.2f, 0.45f, 5.2f), m.thatchRoof, false);
            Prim(PrimitiveType.Cube, tw, new Vector3(0f, 6.9f, 2.3f), Vector3.zero, new Vector3(4.6f, 1.1f, 0.25f), m.palisadeTimber, true);
            Prim(PrimitiveType.Cube, tw, new Vector3(0f, 6.9f, -2.3f), Vector3.zero, new Vector3(4.6f, 1.1f, 0.25f), m.palisadeTimber, true);
            Prim(PrimitiveType.Cube, tw, new Vector3(0f, 4.6f, 2.4f), Vector3.zero, new Vector3(1.3f, 2.8f, 0.12f), m.warBanner, false);

            BuildBrazier(tw, new Vector3(0f, 6.8f, 0f), m, withLight: true);

            if (addBell)
            {
                var bellGo = Prim(PrimitiveType.Cylinder, tw, new Vector3(1.4f, 7.8f, 1.6f), Vector3.zero, new Vector3(0.55f, 0.38f, 0.55f), m.goldTreasure, false);
                bellGo.name = "Goblin_AlarmBell";
                var ab = bellGo.AddComponent<AlarmBell>();
                ab.alertRadius = 55f;
            }
        }

        private static void BuildGoblinWarHut(Transform parent, string name, Vector3 pos, float yaw, GoblinMaterialPack m)
        {
            var hut = new GameObject(name).transform;
            hut.SetParent(parent, false);
            hut.position = pos;
            hut.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Dinding gubuk bundar & atap jerami rawa kerucut
            Prim(PrimitiveType.Cylinder, hut, new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(5.2f, 1.65f, 5.2f), m.palisadeTimber, true);
            Prim(PrimitiveType.Sphere, hut, new Vector3(0f, 3.35f, 0f), Vector3.zero, new Vector3(6.4f, 2.8f, 6.4f), m.thatchRoof, false);
            // Pintu gelap & panji merah
            Prim(PrimitiveType.Cube, hut, new Vector3(0f, 1.25f, 2.55f), Vector3.zero, new Vector3(1.65f, 2.35f, 0.4f), m.darkStone, false);
            Prim(PrimitiveType.Cube, hut, new Vector3(2.2f, 2.0f, 2.4f), new Vector3(0f, 0f, -8f), new Vector3(0.75f, 1.85f, 0.10f), m.warBanner, false);
            // Peti rampasan di samping gubuk
            Prim(PrimitiveType.Cube, hut, new Vector3(-2.8f, 0.52f, 1.4f), new Vector3(0f, 22f, 0f), new Vector3(1.1f, 0.85f, 0.9f), m.palisadeTimber, true);
        }

        private static void BuildGoblinKingThrone(Transform parent, Vector3 pos, GoblinMaterialPack m)
        {
            var thr = new GameObject("Goblin_KingThrone").transform;
            thr.SetParent(parent, false);
            thr.position = pos;

            // Pelataran batu bertingkat 3 lapis
            Prim(PrimitiveType.Cylinder, thr, new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(16.5f, 0.35f, 16.5f), m.darkStone, true);
            Prim(PrimitiveType.Cylinder, thr, new Vector3(0f, 0.72f, -1.2f), Vector3.zero, new Vector3(10.8f, 0.35f, 10.8f), m.darkStone, true);
            Prim(PrimitiveType.Cube,     thr, new Vector3(0f, 1.35f, -3.2f), Vector3.zero, new Vector3(5.6f, 0.65f, 4.4f), m.darkStone, true);

            // Singgasana Batu Obsidian Berduri Raja Goblin
            Prim(PrimitiveType.Cube, thr, new Vector3(0f, 2.25f, -3.5f), Vector3.zero, new Vector3(2.8f, 1.15f, 2.0f), m.darkStone, true);
            Prim(PrimitiveType.Cube, thr, new Vector3(0f, 4.35f, -4.35f), new Vector3(-8f, 0f, 0f), new Vector3(3.1f, 4.6f, 0.7f), m.darkStone, true);
            Prim(PrimitiveType.Cube, thr, new Vector3(0f, 4.55f, -3.95f), new Vector3(-8f, 0f, 0f), new Vector3(1.9f, 3.6f, 0.14f), m.warBanner, false);
            Prim(PrimitiveType.Cube, thr, new Vector3(-1.35f, 2.75f, -3.2f), Vector3.zero, new Vector3(0.48f, 0.95f, 2.1f), m.ironMetal, true);
            Prim(PrimitiveType.Cube, thr, new Vector3( 1.35f, 2.75f, -3.2f), Vector3.zero, new Vector3(0.48f, 0.95f, 2.1f), m.ironMetal, true);

            // Kristal hijau di puncak singgasana + tumpukan emas rampasan
            Prim(PrimitiveType.Capsule, thr, new Vector3(0f, 6.85f, -4.5f), Vector3.zero, new Vector3(0.55f, 1.15f, 0.55f), m.toxicCrystal, false);
            Prim(PrimitiveType.Sphere, thr, new Vector3(-3.4f, 1.2f, -1.6f), Vector3.zero, new Vector3(1.5f, 0.72f, 1.3f), m.goldTreasure, false);
            Prim(PrimitiveType.Sphere, thr, new Vector3( 3.4f, 1.2f, -1.6f), Vector3.zero, new Vector3(1.4f, 0.65f, 1.2f), m.goldTreasure, false);

            // 4 Pedupaan Api Raja
            Vector3[] brazierPos =
            {
                new Vector3(-5.8f, 1.0f,  4.2f),
                new Vector3( 5.8f, 1.0f,  4.2f),
                new Vector3(-4.5f, 1.4f, -3.6f),
                new Vector3( 4.5f, 1.4f, -3.6f)
            };
            for (int b = 0; b < brazierPos.Length; b++)
                BuildBrazier(thr, brazierPos[b], m, withLight: b < 2);
        }

        private static void BuildBrazier(Transform parent, Vector3 localPos, GoblinMaterialPack m, bool withLight)
        {
            var b = new GameObject("Goblin_Brazier").transform;
            b.SetParent(parent, false);
            b.localPosition = localPos;

            Prim(PrimitiveType.Cylinder, b, new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.42f, 0.50f, 0.42f), m.ironMetal, false);
            Prim(PrimitiveType.Cylinder, b, new Vector3(0f, 0.96f, 0f), Vector3.zero, new Vector3(0.95f, 0.22f, 0.95f), m.ironMetal, false);
            Prim(PrimitiveType.Sphere,   b, new Vector3(0f, 1.22f, 0f), Vector3.zero, new Vector3(0.68f, 0.56f, 0.68f), m.fireEmber, false);

            if (withLight)
            {
                var lGo = new GameObject("BrazierLight");
                lGo.transform.SetParent(b, false);
                lGo.transform.localPosition = new Vector3(0f, 1.75f, 0f);
                var lt = lGo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = new Color(1.00f, 0.56f, 0.18f);
                lt.intensity = 5.5f;
                lt.range = 18f;
                lt.shadows = LightShadows.None;
                lGo.AddComponent<LightFlicker>();
            }
        }

        private static void BuildPoisonCauldron(Transform parent, string name, Vector3 pos, GoblinMaterialPack m)
        {
            var c = new GameObject(name).transform;
            c.SetParent(parent, false);
            c.position = pos;

            Prim(PrimitiveType.Sphere,   c, new Vector3(0f, 0.72f, 0f), Vector3.zero, new Vector3(1.85f, 1.45f, 1.85f), m.ironMetal, true);
            Prim(PrimitiveType.Cylinder, c, new Vector3(0f, 1.28f, 0f), Vector3.zero, new Vector3(1.52f, 0.08f, 1.52f), m.toxicCrystal, false);
            Prim(PrimitiveType.Sphere,   c, new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(1.25f, 0.42f, 1.25f), m.fireEmber, false);

            // Zona gas racun ringan di sekitar kuali berbuih
            var gasGo = new GameObject("PoisonGasTrigger");
            gasGo.transform.SetParent(c, false);
            var sc = gasGo.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 3.6f;
            var pgz = gasGo.AddComponent<PoisonGasZone>();
            pgz.damagePerSecond = 3.5f;
            pgz.affectGoblins = false;
        }

        private static GameObject Prim(PrimitiveType pt, Transform parent, Vector3 localPos, Vector3 euler, Vector3 scale, Material mat, bool keepCollider)
        {
            var g = GameObject.CreatePrimitive(pt);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            if (!keepCollider)
            {
                var col = g.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            var mr = g.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
            return g;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  4. GENERATOR MESH ORGANIK HD SHARED ASSET (Mesh_GoblinBiomeHD.asset)
        // ═══════════════════════════════════════════════════════════════════════
        private static Mesh GetOrCreateSwampTrunkMesh(int variant)
        {
            ref Mesh cache = ref (variant == 0 ? ref cachedSwampTrunkA : ref cachedSwampTrunkB);
            return GetOrLoadMesh($"Goblin_SwampTrunk_v{variant}", ref cache, () =>
            {
                var verts = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng = new System.Random(variant == 0 ? 7101 : 7209);

                Color rootMoss = new Color(0.16f, 0.26f, 0.15f);
                Color barkDark = new Color(0.24f, 0.18f, 0.13f);
                Color barkTip  = new Color(0.30f, 0.24f, 0.18f);

                // Batang utama melintir berotot (tinggi ~9.5m)
                var pts = new List<Vector3>();
                var rads = new List<float>();
                var pCols = new List<Color>();
                float leanX = variant == 0 ? 1.15f : -1.05f;
                float leanZ = variant == 0 ? 0.55f : -0.75f;
                for (int i = 0; i <= 12; i++)
                {
                    float t = i / 12f;
                    float y = Mathf.Lerp(-0.35f, 9.2f, t);
                    float x = Mathf.Sin(t * Mathf.PI * 1.15f) * leanX;
                    float z = Mathf.Sin(t * Mathf.PI * 1.65f) * leanZ;
                    float r = Mathf.Lerp(0.88f, 0.24f, Mathf.Pow(t, 0.72f));
                    pts.Add(new Vector3(x, y, z));
                    rads.Add(r);
                    pCols.Add(Color.Lerp(rootMoss, Color.Lerp(barkDark, barkTip, t), Mathf.Clamp01(t * 2.2f)));
                }
                AppendColoredTube(verts, cols, uvs, tris, pts, rads, pCols, sides: 9);

                // 5 Akar banir melengkung mencengkeram lumpur rawa
                for (int rIdx = 0; rIdx < 5; rIdx++)
                {
                    float ang = (rIdx / 5f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
                    float reach = 2.0f + (float)rng.NextDouble() * 1.1f;
                    var rPts = new List<Vector3>
                    {
                        new Vector3(Mathf.Cos(ang) * 0.35f, 2.2f, Mathf.Sin(ang) * 0.35f),
                        new Vector3(Mathf.Cos(ang) * (reach * 0.52f), 1.15f, Mathf.Sin(ang) * (reach * 0.52f)),
                        new Vector3(Mathf.Cos(ang) * reach, -0.30f, Mathf.Sin(ang) * reach)
                    };
                    AppendColoredTube(verts, cols, uvs, tris, rPts,
                        new List<float> { 0.32f, 0.24f, 0.14f },
                        new List<Color> { barkDark, rootMoss, rootMoss * 0.85f }, sides: 6);
                }

                // 4 Cabang rawa bengkok
                Vector3 crownBase = pts[pts.Count - 2];
                for (int b = 0; b < 4; b++)
                {
                    float ang = (b / 4f) * Mathf.PI * 2f + variant * 0.6f;
                    float outR = 3.2f + (float)rng.NextDouble() * 1.4f;
                    var bPts = new List<Vector3>
                    {
                        crownBase,
                        crownBase + new Vector3(Mathf.Cos(ang) * outR * 0.55f, 1.35f, Mathf.Sin(ang) * outR * 0.55f),
                        crownBase + new Vector3(Mathf.Cos(ang) * outR, 0.95f, Mathf.Sin(ang) * outR)
                    };
                    AppendColoredTube(verts, cols, uvs, tris, bPts,
                        new List<float> { 0.28f, 0.18f, 0.08f },
                        new List<Color> { barkDark, barkTip, rootMoss }, sides: 6);
                }

                return FinalizeMesh(verts, cols, uvs, tris);
            });
        }

        private static Mesh GetOrCreateSwampCanopyMesh(int variant)
        {
            ref Mesh cache = ref (variant == 0 ? ref cachedSwampCanopyA : ref cachedSwampCanopyB);
            return GetOrLoadMesh($"Goblin_SwampCanopy_v{variant}", ref cache, () =>
            {
                var verts = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var rng = new System.Random(variant == 0 ? 7301 : 7409);

                Color[] shades =
                {
                    new Color(0.12f, 0.30f, 0.14f),
                    new Color(0.18f, 0.38f, 0.16f),
                    new Color(0.24f, 0.44f, 0.18f),
                    new Color(0.10f, 0.24f, 0.16f),
                };

                Vector3 center = new Vector3(variant == 0 ? 0.55f : -0.50f, 9.5f, 0f);
                // 120 helai dedaunan & sulur rawa menjuntai (2-sisi)
                for (int i = 0; i < 120; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt((float)rng.NextDouble()) * 4.8f;
                    float yOff = ((float)rng.NextDouble() - 0.35f) * 2.4f;
                    Vector3 p = center + new Vector3(Mathf.Cos(a) * rad, yOff, Mathf.Sin(a) * rad);
                    float sz = 1.25f + (float)rng.NextDouble() * 1.15f;
                    Quaternion q = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 55f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 45f);
                    Color c = shades[rng.Next(shades.Length)];
                    AppendDiamondLeafQuad(verts, cols, uvs, tris, p, q, sz, sz * 0.65f, c);
                }

                // 18 sulur lumut gelap menggantung di bawah tajuk
                for (int v = 0; v < 18; v++)
                {
                    float a = (v / 18f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.3f;
                    float rad = 2.0f + (float)rng.NextDouble() * 2.6f;
                    Vector3 top = center + new Vector3(Mathf.Cos(a) * rad, -0.4f, Mathf.Sin(a) * rad);
                    float dropLen = 2.2f + (float)rng.NextDouble() * 2.4f;
                    Quaternion q = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                    AppendDiamondLeafQuad(verts, cols, uvs, tris, top + Vector3.down * (dropLen * 0.5f), q, 0.38f, dropLen, new Color(0.14f, 0.34f, 0.16f));
                }

                return FinalizeMesh(verts, cols, uvs, tris);
            });
        }

        private static Mesh GetOrCreateMushroomStemMesh()
        {
            return GetOrLoadMesh("Goblin_GlowMush_Stem", ref cachedMushroomStem, () =>
            {
                var verts = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                var pts = new List<Vector3>
                {
                    new Vector3(0f, -0.1f, 0f),
                    new Vector3(0.12f, 0.75f, 0.06f),
                    new Vector3(0.06f, 1.55f, 0.08f),
                    new Vector3(0f, 2.25f, 0f)
                };
                AppendColoredTube(verts, cols, uvs, tris, pts,
                    new List<float> { 0.38f, 0.24f, 0.20f, 0.26f },
                    new List<Color> { Color.white, Color.white, Color.white, Color.white }, sides: 10);
                return FinalizeMesh(verts, cols, uvs, tris);
            });
        }

        private static Mesh GetOrCreateMushroomCapMesh()
        {
            return GetOrLoadMesh("Goblin_GlowMush_Cap", ref cachedMushroomCap, () =>
            {
                var verts = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();

                const int segs = 16;
                const int rings = 6;
                float[] rRadii = { 1.45f, 1.38f, 1.15f, 0.80f, 0.40f, 0.02f };
                float[] rY     = { 2.05f, 2.32f, 2.68f, 2.94f, 3.12f, 3.18f };

                for (int r = 0; r < rings; r++)
                {
                    for (int s = 0; s <= segs; s++)
                    {
                        float a = (s / (float)segs) * Mathf.PI * 2f;
                        float wave = r == 0 ? Mathf.Sin(a * 6f) * 0.06f : 0f;
                        verts.Add(new Vector3(Mathf.Cos(a) * (rRadii[r] + wave), rY[r] + wave * 0.6f, Mathf.Sin(a) * (rRadii[r] + wave)));
                        cols.Add(Color.white);
                        uvs.Add(new Vector2(s / (float)segs, r / (float)(rings - 1)));
                    }
                }
                int stride = segs + 1;
                for (int r = 0; r < rings - 1; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int a = r * stride + s, b = a + 1, c = a + stride, d = c + 1;
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                }
                return FinalizeMesh(verts, cols, uvs, tris);
            });
        }

        private static Mesh GetOrCreateCrystalBaseMesh()
        {
            return GetOrLoadMesh("Goblin_Crystal_Base", ref cachedCrystalBase, () =>
            {
                var verts = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                AppendColoredTube(verts, cols, uvs, tris,
                    new List<Vector3> { new Vector3(0f, -0.2f, 0f), new Vector3(0.08f, 0.65f, 0f), new Vector3(0f, 1.35f, 0.05f) },
                    new List<float> { 1.35f, 1.05f, 0.45f },
                    new List<Color> { Color.white, Color.white, Color.white }, sides: 7);
                return FinalizeMesh(verts, cols, uvs, tris);
            });
        }

        private static Mesh GetOrCreateCrystalSpiresMesh()
        {
            return GetOrLoadMesh("Goblin_Crystal_Spires", ref cachedCrystalSpires, () =>
            {
                var verts = new List<Vector3>();
                var cols  = new List<Color>();
                var uvs   = new List<Vector2>();
                var tris  = new List<int>();
                Vector3[] tips =
                {
                    new Vector3( 0.00f, 2.75f,  0.00f),
                    new Vector3( 0.85f, 2.15f,  0.35f),
                    new Vector3(-0.78f, 2.05f,  0.42f),
                    new Vector3( 0.35f, 1.85f, -0.82f),
                    new Vector3(-0.55f, 1.75f, -0.60f)
                };
                for (int i = 0; i < tips.Length; i++)
                {
                    Vector3 b = new Vector3(tips[i].x * 0.32f, 0.45f, tips[i].z * 0.32f);
                    Vector3 mid = Vector3.Lerp(b, tips[i], 0.68f);
                    AppendColoredTube(verts, cols, uvs, tris,
                        new List<Vector3> { b, mid, tips[i] },
                        new List<float> { 0.26f, 0.22f, 0.02f },
                        new List<Color> { Color.white, Color.white, Color.white }, sides: 5);
                }
                return FinalizeMesh(verts, cols, uvs, tris);
            });
        }

        // ── Mesh Building Helpers ──
        private static void AppendColoredTube(
            List<Vector3> verts, List<Color> cols, List<Vector2> uvs, List<int> tris,
            List<Vector3> pts, List<float> rads, List<Color> pCols, int sides)
        {
            int baseV = verts.Count;
            int stride = sides + 1;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 tan = i == 0 ? (pts[1] - pts[0]) : (i == pts.Count - 1 ? (pts[i] - pts[i - 1]) : (pts[i + 1] - pts[i - 1]));
                if (tan.sqrMagnitude < 1e-6f) tan = Vector3.up;
                tan.Normalize();
                Vector3 right = Vector3.Cross(tan, Mathf.Abs(tan.y) > 0.92f ? Vector3.forward : Vector3.up).normalized;
                Vector3 fwd   = Vector3.Cross(right, tan).normalized;

                float r = rads[i];
                for (int s = 0; s <= sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f;
                    verts.Add(pts[i] + (right * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * r);
                    cols.Add(pCols[i]);
                    uvs.Add(new Vector2(s / (float)sides, i / (float)Mathf.Max(1, pts.Count - 1)));
                }
            }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = baseV + i * stride + s, b = a + 1, c = a + stride, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
        }

        private static void AppendDiamondLeafQuad(
            List<Vector3> verts, List<Color> cols, List<Vector2> uvs, List<int> tris,
            Vector3 center, Quaternion rot, float w, float h, Color c)
        {
            int b = verts.Count;
            Vector3 v0 = center + rot * new Vector3(0f, -h * 0.5f, 0f);
            Vector3 v1 = center + rot * new Vector3( w * 0.5f, 0f, 0.08f);
            Vector3 v2 = center + rot * new Vector3(0f,  h * 0.5f, 0f);
            Vector3 v3 = center + rot * new Vector3(-w * 0.5f, 0f, 0.08f);
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            cols.Add(c * 0.85f); cols.Add(c); cols.Add(c * 1.12f); cols.Add(c);
            uvs.Add(new Vector2(0.5f, 0f)); uvs.Add(new Vector2(1f, 0.5f)); uvs.Add(new Vector2(0.5f, 1f)); uvs.Add(new Vector2(0f, 0.5f));
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
        }

        private static Mesh FinalizeMesh(List<Vector3> verts, List<Color> cols, List<Vector2> uvs, List<int> tris)
        {
            var m = new Mesh();
            m.SetVertices(verts);
            m.SetColors(cols);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh GetOrLoadMesh(string meshName, ref Mesh cache, System.Func<Mesh> builder)
        {
            if (cache != null) return cache;
            var all = AssetDatabase.LoadAllAssetsAtPath(GoblinMeshAsset);
            if (all != null)
            {
                foreach (var obj in all)
                    if (obj is Mesh existing && existing.name == meshName) { cache = existing; return cache; }
            }
            Mesh created = builder();
            created.name = meshName;
            if (AssetDatabase.LoadMainAssetAtPath(GoblinMeshAsset) == null)
                AssetDatabase.CreateAsset(created, GoblinMeshAsset);
            else
                AssetDatabase.AddObjectToAsset(created, GoblinMeshAsset);
            cache = created;
            return cache;
        }

        private static Material MakeVColMat(string name, Shader sh, Color col, float smoothness, float grain)
        {
            string path = $"{AssetDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != sh) mat.shader = sh;
            if (mat.HasProperty("_BaseColor"))   mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Smoothness"))  mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_GrainAmount")) mat.SetFloat("_GrainAmount", grain);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeFoliageMat(string name, Shader sh, Color col, float smoothness, float translucency)
        {
            string path = $"{AssetDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != sh) mat.shader = sh;
            if (mat.HasProperty("_BaseColor"))    mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Smoothness"))   mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Translucency")) mat.SetFloat("_Translucency", translucency);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakePbrMat(
            string name, Shader sh, Color col, float smoothness,
            Texture2D baseTex, Texture2D normTex, Vector2 tiling, float bumpScale, Color? emission = null)
        {
            string path = $"{AssetDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != sh) mat.shader = sh;
            if (mat.HasProperty("_BaseColor"))  mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color"))      mat.SetColor("_Color", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (baseTex != null && mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", baseTex); mat.SetTextureScale("_BaseMap", tiling); }
            if (normTex != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", normTex); mat.SetTextureScale("_BumpMap", tiling); mat.EnableKeyword("_NORMALMAP"); if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale); }
            if (emission.HasValue) { mat.EnableKeyword("_EMISSION"); if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value); }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
#endif
