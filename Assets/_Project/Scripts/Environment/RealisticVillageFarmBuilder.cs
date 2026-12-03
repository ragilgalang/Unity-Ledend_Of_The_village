using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Eldara
{
    /// <summary>
    /// Builder Sawah / Ladang Villager bergaya Minecraft versi 3D Realistis & 100% Organik (tanpa kotak/silinder kaku):
    /// - Bingkai balok kayu ek alami (log bergelombang + pasak sudut berujung bulat) dengan pintu masuk terbuka
    /// - Saluran air irigasi tengah khas sawah villager Minecraft (air mengalir animasi + dasar kerikil + jembatan papan + pancuran kayu)
    /// - 2 petak tanah bajakan bergelombang (guludan lembap gelap di dekat air -> cokelat hangat di puncak guludan)
    /// - 5 tanaman 3D organik melambai ditiup angin: Gandum Emas Matang, Gandum Muda, Wortel, Kentang Berbunga, & Bit Merah
    /// - Properti khas Petani Minecraft: Tong Kompos (Composter), Tumpukan Jerami Terikat Tali, Keranjang Panen, & Tiang Lentera Kebun
    /// </summary>
    public static class RealisticVillageFarmBuilder
    {
        private const string AssetDir = "Assets/_Project/Art/Environment/Farm";
        private const string MeshDir  = AssetDir + "/Meshes";
        private const string MatDir   = AssetDir + "/Materials";

        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        public static GameObject BuildRealisticMinecraftFarm(Transform parent, Vector3 worldPos)
        {
            var root = new GameObject("Station_Farmer_CropField");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.localPosition = worldPos;
            root.transform.localRotation = Quaternion.identity;

            Material matCropSway  = GetOrCreateCropSwayMaterial();
            Material matSoil      = GetOrCreateVertexColorLitMaterial("M_Farm_TilledSoil", smoothness: 0.08f);
            Material matTimber    = GetOrCreateVertexColorLitMaterial("M_Farm_OrganicWood", smoothness: 0.16f);
            Material matStone     = GetOrCreateVertexColorLitMaterial("M_Farm_CanalStone", smoothness: 0.22f);
            Material matWater     = GetOrCreateCanalWaterMaterial();
            Material matIron      = GetOrCreateSolidLitMaterial("M_Farm_IronBand", new Color(0.22f, 0.24f, 0.27f), 0.65f, 0.82f);
            Material matFireGlow  = GetOrCreateEmissiveMaterial("M_Farm_LanternGlow", new Color(1.0f, 0.72f, 0.28f), new Color(1.0f, 0.62f, 0.16f) * 2.8f);

            // ── 1. DUA PETAK TANAH BAJAKAN BERGELOMBANG (GULUDAN) ──────────────────
            // Utara (Z = +0.52 .. +2.92) & Selatan (Z = -2.92 .. -0.52), panjang X = -4.15 .. +4.15
            Mesh soilBedMesh = GetOrCreateMesh("Farm_TilledSoilBed", () => BuildTilledSoilBedMesh(8.30f, 2.40f, 3));
            SpawnMeshObj("Farmland_NorthBed", root.transform, soilBedMesh, matSoil, new Vector3(0f, 0f,  1.72f), Quaternion.identity, Vector3.one, addMeshCol: false, castShadows: false);
            SpawnMeshObj("Farmland_SouthBed", root.transform, soilBedMesh, matSoil, new Vector3(0f, 0f, -1.72f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, addMeshCol: false, castShadows: false);

            // ── 2. SALURAN AIR IRIGASI TENGAH (IKONIK SAWAH VILLAGER MINECRAFT) ─────
            Mesh canalTroughMesh = GetOrCreateMesh("Farm_IrrigationTrough", () => BuildIrrigationTroughMesh(8.40f, 0.96f));
            SpawnMeshObj("Irrigation_StoneTrough", root.transform, canalTroughMesh, matStone, new Vector3(0f, 0f, 0f), Quaternion.identity, Vector3.one, addMeshCol: false, castShadows: false);

            Mesh canalWaterMesh = GetOrCreateMesh("Farm_IrrigationWater", () => BuildCanalWaterStripMesh(8.16f, 0.78f));
            SpawnMeshObj("Irrigation_WaterSurface", root.transform, canalWaterMesh, matWater, new Vector3(0f, 0.115f, 0f), Quaternion.identity, Vector3.one, addMeshCol: false, castShadows: false);

            // Jembatan papan kayu kecil melintasi tengah saluran air (X = 0)
            Mesh footbridgeMesh = GetOrCreateMesh("Farm_CanalFootbridge", BuildCanalFootbridgeMesh);
            SpawnMeshObj("Irrigation_Footbridge", root.transform, footbridgeMesh, matTimber, new Vector3(0f, 0.155f, 0f), Quaternion.identity, Vector3.one, addMeshCol: true, castShadows: true);

            // Pancuran kayu sederhana di ujung barat saluran (mengalirkan air ke parit irigasi)
            Mesh spoutMesh = GetOrCreateMesh("Farm_WaterSpout", BuildWaterSpoutMesh);
            SpawnMeshObj("Irrigation_WaterSpout", root.transform, spoutMesh, matTimber, new Vector3(-4.18f, 0f, 0f), Quaternion.identity, Vector3.one, addMeshCol: true, castShadows: true);

            // ── 3. BINGKAI BALOK KAYU EK ALAMI (PERIMETER KHAS SAWAH MINECRAFT) ────
            BuildOrganicLogBorder(root.transform, matTimber);

            // ── 4. TANAMAN 3D ORGANIK MELAMBAI (GANDUM, WORTEL, KENTANG, BIT) ──────
            BuildRealisticCropRows(root.transform, matCropSway);

            // ── 5. PROPERTI PETANI MINECRAFT: COMPOSTER, JERAMI, LENTERA, KERANJANG ─
            // Tong Kompos (Composter — job site utama Farmer Minecraft!) di sudut Barat Laut
            Mesh composterMesh = GetOrCreateMesh("Farm_ComposterBody", BuildComposterBodyMesh);
            var composterGo = SpawnMeshObj("Farmer_Composter", root.transform, composterMesh, matTimber, new Vector3(-4.72f, 0f, 2.38f), Quaternion.Euler(0f, 18f, 0f), Vector3.one, addMeshCol: true, castShadows: true);
            Mesh composterBandsMesh = GetOrCreateMesh("Farm_ComposterBands", BuildComposterBandsMesh);
            SpawnMeshObj("Composter_IronBands", composterGo.transform, composterBandsMesh, matIron, Vector3.zero, Quaternion.identity, Vector3.one, addMeshCol: false, castShadows: true);

            // Tumpukan Jerami Bulat Alami Terikat Tali (pengganti silinder kuning kaku) di sudut Barat Daya
            Mesh hayMesh = GetOrCreateMesh("Farm_TiedHayBale", BuildTiedHayBaleMesh);
            SpawnMeshObj("Farm_HayBale_Main",  root.transform, hayMesh, matTimber, new Vector3(-4.85f, 0.36f, -2.05f), Quaternion.Euler(0f,  14f, 0f), new Vector3(1.05f, 1.05f, 1.05f), addMeshCol: true, castShadows: true);
            SpawnMeshObj("Farm_HayBale_Side",  root.transform, hayMesh, matTimber, new Vector3(-4.88f, 0.31f, -3.05f), Quaternion.Euler(0f, -22f, 0f), new Vector3(0.88f, 0.88f, 0.88f), addMeshCol: true, castShadows: true);
            SpawnMeshObj("Farm_HayBale_Upper", root.transform, hayMesh, matTimber, new Vector3(-4.86f, 0.90f, -2.55f), Quaternion.Euler(0f,   5f, 0f), new Vector3(0.84f, 0.84f, 0.84f), addMeshCol: false, castShadows: true);

            // Tiang Lentera Kebun Kayu Alami di sisi utara-barat dekat Composter
            BuildFarmLanternPost(root.transform, new Vector3(-4.65f, 0f, 3.25f), matTimber, matIron, matFireGlow);

            // Keranjang Panen berisi Gandum & Wortel segar di tepi pintu masuk utara (interaktif!)
            Mesh basketMesh = GetOrCreateMesh("Farm_HarvestBasket", BuildHarvestBasketMesh);
            var basketGo = SpawnMeshObj("Farm_HarvestBasket", root.transform, basketMesh, matTimber, new Vector3(-1.85f, 0f, 3.45f), Quaternion.Euler(0f, 24f, 0f), Vector3.one, addMeshCol: true, castShadows: true);
            var basketPickup = basketGo.AddComponent<ResourcePickup>();
            basketPickup.itemId = "wheat";
            basketPickup.amount = 2;
            basketPickup.prompt = "Tekan E untuk mengambil Hasil Panen Gandum";

#if UNITY_EDITOR
            AssetDatabase.SaveAssets();
#endif
            return root;
        }

        // ═════════════════════════════════════════════════════════════════════════
        //  1. TANAH BAJAKAN BERGELOMBANG (GULUDAN ORGANIK)
        // ═════════════════════════════════════════════════════════════════════════
        private static Mesh BuildTilledSoilBedMesh(float lengthX, float widthZ, int furrowCount)
        {
            const int segX = 36;
            const int segZ = 20;
            int cols = segX + 1;
            int rows = segZ + 1;

            var verts  = new Vector3[cols * rows];
            var uvs    = new Vector2[cols * rows];
            var colors = new Color[cols * rows];
            var tris   = new int[segX * segZ * 6];

            Color wetDarkSoil  = new Color(0.18f, 0.115f, 0.068f); // Tanah lembap gelap dekat saluran air
            Color moistSoil    = new Color(0.25f, 0.165f, 0.098f);
            Color warmRidgeCol = new Color(0.35f, 0.240f, 0.145f); // Puncak guludan terkena matahari

            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ; // 0 = sisi dekat saluran air, 1 = sisi luar bingkai
                float z  = (vz - 0.5f) * widthZ;

                // Profil tepi membulat halus di sisi dalam & luar agar menyatu alami (tidak kotak tajam!)
                float edgeMaskZ = Smooth01(Mathf.Min(vz / 0.10f, (1f - vz) / 0.10f));

                // 3 guludan (furrow ridges) bulat memanjang sepanjang sumbu X
                float furrowPhase = vz * furrowCount * Mathf.PI * 2f;
                float ridge = (1f - Mathf.Cos(furrowPhase)) * 0.5f; // 0 di lembah parit, 1 di puncak guludan

                for (int ix = 0; ix <= segX; ix++)
                {
                    float vx = ix / (float)segX;
                    float x  = (vx - 0.5f) * lengthX;
                    float edgeMaskX = Smooth01(Mathf.Min(vx / 0.045f, (1f - vx) / 0.045f));
                    float mask = edgeMaskX * edgeMaskZ;

                    // Sedikit gumpalan tanah mikro organik
                    float clod = (Mathf.Sin(x * 3.7f + z * 5.3f) * 0.5f + Mathf.Cos(x * 7.1f - z * 4.2f) * 0.5f) * 0.014f;
                    float y = Mathf.Lerp(-0.015f, 0.095f + ridge * 0.095f + clod, mask);

                    int idx = iz * cols + ix;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx]   = new Vector2(vx, vz);

                    // Dekat air (vz kecil) tanah lebih basah gelap; di puncak guludan lebih cokelat gembur
                    float dryT = Mathf.Clamp01(vz * 0.55f + ridge * 0.45f);
                    Color c = (dryT < 0.48f)
                        ? Color.Lerp(wetDarkSoil, moistSoil, dryT / 0.48f)
                        : Color.Lerp(moistSoil, warmRidgeCol, (dryT - 0.48f) / 0.52f);
                    c *= (0.94f + 0.12f * Mathf.Sin(x * 5.1f + z * 6.7f));
                    colors[idx] = c;
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int i00 = iz * cols + ix;
                    int i01 = i00 + 1;
                    int i10 = i00 + cols;
                    int i11 = i10 + 1;
                    // Winding +Y ke atas
                    tris[ti++] = i00; tris[ti++] = i10; tris[ti++] = i11;
                    tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i01;
                }
            }

            var mesh = new Mesh { name = "Farm_TilledSoilBed" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ═════════════════════════════════════════════════════════════════════════
        //  2. SALURAN AIR IRIGASI TENGAH + JEMBATAN PAPAN + PANCURAN KAYU
        // ═════════════════════════════════════════════════════════════════════════
        private static Mesh BuildIrrigationTroughMesh(float lengthX, float totalWidthZ)
        {
            // Penampang melintang cekungan parit berbibir batu-kayu alami (11 titik profil x 28 segmen panjang)
            float[] profZ = { -0.52f, -0.46f, -0.40f, -0.36f, -0.26f,  0.00f,  0.26f,  0.36f,  0.40f,  0.46f,  0.52f };
            float[] profY = { -0.02f,  0.14f,  0.155f, 0.04f, -0.06f, -0.08f, -0.06f,  0.04f,  0.155f, 0.14f, -0.02f };

            const int segX = 28;
            int pCount = profZ.Length;
            var verts  = new List<Vector3>((segX + 1) * pCount + 120);
            var colors = new List<Color>((segX + 1) * pCount + 120);
            var tris   = new List<int>(segX * (pCount - 1) * 6 + 240);

            Color stoneRim   = new Color(0.47f, 0.45f, 0.40f);
            Color mossyStone = new Color(0.34f, 0.39f, 0.30f);
            Color wetBed     = new Color(0.16f, 0.15f, 0.12f);

            float scaleZ = totalWidthZ / 1.04f;
            for (int ix = 0; ix <= segX; ix++)
            {
                float vx = ix / (float)segX;
                float x  = (vx - 0.5f) * lengthX;
                bool isEnd = (ix == 0 || ix == segX);

                for (int ip = 0; ip < pCount; ip++)
                {
                    float wobble = (ip == 1 || ip == 2 || ip == 8 || ip == 9)
                        ? Mathf.Sin(x * 2.8f + ip * 1.4f) * 0.015f
                        : 0f;
                    float z = profZ[ip] * scaleZ + wobble * 0.5f;
                    float y = isEnd ? Mathf.Max(profY[ip], 0.12f) : (profY[ip] + wobble);

                    verts.Add(new Vector3(x, y, z));

                    bool isFloor = (ip >= 4 && ip <= 6);
                    float moss = Mathf.Sin(x * 1.9f + ip * 2.1f) * 0.5f + 0.5f;
                    Color c = isFloor ? wetBed : Color.Lerp(stoneRim, mossyStone, moss * 0.55f);
                    colors.Add(c);
                }
            }

            for (int ix = 0; ix < segX; ix++)
            {
                int r0 = ix * pCount;
                int r1 = (ix + 1) * pCount;
                for (int ip = 0; ip < pCount - 1; ip++)
                {
                    int i00 = r0 + ip;
                    int i01 = r0 + ip + 1;
                    int i10 = r1 + ip;
                    int i11 = r1 + ip + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            // Tambahkan kerikil sungai bulat halus di sepanjang dasar saluran air
            var rng = new System.Random(5101);
            for (int p = 0; p < 22; p++)
            {
                float px = Mathf.Lerp(-lengthX * 0.45f, lengthX * 0.45f, (float)rng.NextDouble());
                float pz = ((float)rng.NextDouble() - 0.5f) * 0.44f;
                float pr = 0.045f + (float)rng.NextDouble() * 0.055f;
                Color pCol = Color.Lerp(new Color(0.32f, 0.31f, 0.28f), new Color(0.46f, 0.43f, 0.36f), (float)rng.NextDouble());
                AppendEllipsoid(verts, colors, tris, new Vector3(px, -0.055f, pz), new Vector3(pr * 1.3f, pr * 0.52f, pr), 6, 5, pCol);
            }

            var mesh = new Mesh { name = "Farm_IrrigationTrough" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCanalWaterStripMesh(float lengthX, float widthZ)
        {
            const int segX = 24;
            const int segZ = 4;
            int cols = segX + 1;
            int rows = segZ + 1;

            var verts = new Vector3[cols * rows];
            var norms = new Vector3[cols * rows];
            var uvs   = new Vector2[cols * rows];
            var uv1s  = new Vector2[cols * rows];
            var tris  = new int[segX * segZ * 6];

            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ;
                float z  = (vz - 0.5f) * widthZ;
                // Tepi parit mendapat shoreFactor tinggi (busa tipis jernih), tengah parit dalam jernih
                float shoreZ = Mathf.Pow(Mathf.Abs(vz * 2f - 1f), 2.2f) * 0.72f;

                for (int ix = 0; ix <= segX; ix++)
                {
                    float vx = ix / (float)segX;
                    float x  = (vx - 0.5f) * lengthX;
                    float shoreX = Mathf.Pow(Mathf.Abs(vx * 2f - 1f), 5.0f) * 0.65f;

                    int idx = iz * cols + ix;
                    verts[idx] = new Vector3(x, 0f, z);
                    norms[idx] = Vector3.up;
                    uvs[idx]   = new Vector2(vx * 4f, vz);
                    uv1s[idx]  = new Vector2(Mathf.Max(shoreZ, shoreX), 0f);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int i00 = iz * cols + ix;
                    int i01 = i00 + 1;
                    int i10 = i00 + cols;
                    int i11 = i10 + 1;
                    tris[ti++] = i00; tris[ti++] = i10; tris[ti++] = i11;
                    tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i01;
                }
            }

            var mesh = new Mesh { name = "Farm_IrrigationWater" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv1s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(new Vector3(0.4f, 0.4f, 0.4f));
            mesh.bounds = b;
            return mesh;
        }

        private static Mesh BuildCanalFootbridgeMesh()
        {
            var verts  = new List<Vector3>();
            var colors = new List<Color>();
            var tris   = new List<int>();

            Color plankLight = new Color(0.55f, 0.36f, 0.19f);
            Color plankDark  = new Color(0.42f, 0.26f, 0.13f);
            Color beamCol    = new Color(0.31f, 0.19f, 0.09f);

            // 2 balok penyangga membulat di bawah papan
            AppendOrganicLog(verts, colors, tris, new Vector3(-0.32f, -0.02f, -0.58f), new Vector3(-0.32f, -0.02f, 0.58f), 0.045f, 0.045f, 6, 8, beamCol, beamCol, 0.004f, 11);
            AppendOrganicLog(verts, colors, tris, new Vector3( 0.32f, -0.02f, -0.58f), new Vector3( 0.32f, -0.02f, 0.58f), 0.045f, 0.045f, 6, 8, beamCol, beamCol, 0.004f, 17);

            // 4 papan kayu tumpul dengan tepi membulat yang melengkung sangat lembut di atas saluran air
            for (int i = 0; i < 4; i++)
            {
                float px = -0.39f + i * 0.26f;
                Color pCol = (i % 2 == 0) ? plankLight : plankDark;
                AppendRoundedPlank(verts, colors, tris, new Vector3(px, 0.03f, 0f), 0.23f, 0.055f, 1.18f, pCol);
            }

            var mesh = new Mesh { name = "Farm_CanalFootbridge" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildWaterSpoutMesh()
        {
            var verts  = new List<Vector3>();
            var colors = new List<Color>();
            var tris   = new List<int>();

            Color barkCol = new Color(0.32f, 0.20f, 0.10f);
            Color woodEnd = new Color(0.56f, 0.40f, 0.22f);
            Color bamboo  = new Color(0.45f, 0.42f, 0.22f);

            // 2 tiang penyangga kayu alami di ujung parit
            AppendOrganicLog(verts, colors, tris, new Vector3(-0.12f, -0.05f, -0.26f), new Vector3(-0.12f, 0.62f, -0.22f), 0.068f, 0.056f, 6, 8, barkCol, woodEnd, 0.007f, 31);
            AppendOrganicLog(verts, colors, tris, new Vector3(-0.12f, -0.05f,  0.26f), new Vector3(-0.12f, 0.62f,  0.22f), 0.068f, 0.056f, 6, 8, barkCol, woodEnd, 0.007f, 37);
            // Pipa bambu/kayu pancuran miring ke saluran air
            AppendOrganicLog(verts, colors, tris, new Vector3(-0.42f, 0.58f, 0f), new Vector3(0.36f, 0.34f, 0f), 0.075f, 0.062f, 8, 10, bamboo, woodEnd, 0.005f, 43);

            var mesh = new Mesh { name = "Farm_WaterSpout" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ═════════════════════════════════════════════════════════════════════════
        //  3. BINGKAI BALOK KAYU EK ALAMI (NON-KOTAK, KHAS SAWAH VILLAGER MINECRAFT)
        // ═════════════════════════════════════════════════════════════════════════
        private static void BuildOrganicLogBorder(Transform parent, Material matTimber)
        {
            Mesh borderMesh = GetOrCreateMesh("Farm_OrganicOakLogBorder", () =>
            {
                var verts  = new List<Vector3>();
                var colors = new List<Color>();
                var tris   = new List<int>();

                Color oakBark  = new Color(0.31f, 0.20f, 0.11f);
                Color oakInner = new Color(0.60f, 0.44f, 0.24f);
                Color postBark = new Color(0.27f, 0.17f, 0.09f);

                float hx = 4.28f;
                float hz = 3.04f;
                float rLog = 0.145f;

                // Balok gelondongan pembatas keliling (dengan bukaan jalan masuk rapi di sisi Utara X = -0.85..+0.85!)
                // Sisi Selatan penuh (X = -hx .. +hx)
                AppendOrganicLog(verts, colors, tris, new Vector3(-hx, rLog * 0.72f, -hz), new Vector3( hx, rLog * 0.72f, -hz), rLog, rLog * 0.96f, 16, 10, oakBark, oakInner, 0.014f, 101);
                // Sisi Utara terbagi 2 segmen kiri & kanan pintu masuk kebun
                AppendOrganicLog(verts, colors, tris, new Vector3(-hx, rLog * 0.72f,  hz), new Vector3(-0.95f, rLog * 0.72f, hz), rLog, rLog * 0.98f, 10, 10, oakBark, oakInner, 0.014f, 107);
                AppendOrganicLog(verts, colors, tris, new Vector3( 0.95f, rLog * 0.72f, hz), new Vector3( hx, rLog * 0.72f,  hz), rLog, rLog * 0.98f, 10, 10, oakBark, oakInner, 0.014f, 113);
                // Sisi Barat & Timur penuh
                AppendOrganicLog(verts, colors, tris, new Vector3(-hx, rLog * 0.72f, -hz), new Vector3(-hx, rLog * 0.72f,  hz), rLog, rLog * 0.98f, 12, 10, oakBark, oakInner, 0.014f, 127);
                AppendOrganicLog(verts, colors, tris, new Vector3( hx, rLog * 0.72f, -hz), new Vector3( hx, rLog * 0.72f,  hz), rLog, rLog * 0.98f, 12, 10, oakBark, oakInner, 0.014f, 131);

                // Pasak sudut kokoh + pasak pengapit gerbang masuk (tinggi rendah rapi 0.62m..0.76m agar petani terlihat jelas!)
                Vector3[] cornerPosts =
                {
                    new Vector3(-hx, 0f, -hz),
                    new Vector3( hx, 0f, -hz),
                    new Vector3(-hx, 0f,  hz),
                    new Vector3( hx, 0f,  hz),
                    new Vector3( 0f, 0f, -hz),
                    new Vector3(-hx, 0f,  0f),
                    new Vector3( hx, 0f,  0f),
                };
                for (int i = 0; i < cornerPosts.Length; i++)
                {
                    Vector3 cp = cornerPosts[i];
                    AppendOrganicLog(verts, colors, tris, cp + Vector3.down * 0.06f, cp + Vector3.up * 0.62f, 0.115f, 0.095f, 6, 10, postBark, oakInner, 0.009f, 200 + i * 7);
                }
                // Dua tiang pendek pengapit pintu masuk utara
                AppendOrganicLog(verts, colors, tris, new Vector3(-0.98f, -0.06f, hz), new Vector3(-0.98f, 0.74f, hz), 0.11f, 0.092f, 6, 10, postBark, oakInner, 0.008f, 271);
                AppendOrganicLog(verts, colors, tris, new Vector3( 0.98f, -0.06f, hz), new Vector3( 0.98f, 0.74f, hz), 0.11f, 0.092f, 6, 10, postBark, oakInner, 0.008f, 277);

                // Rel pagar rendah alami hanya di sudut belakang selatan & barat (tetap terbuka & lapang seperti sawah Minecraft!)
                AppendOrganicLog(verts, colors, tris, new Vector3(-hx, 0.44f, -hz), new Vector3(0f, 0.44f, -hz), 0.055f, 0.052f, 8, 8, oakBark, oakInner, 0.008f, 301);
                AppendOrganicLog(verts, colors, tris, new Vector3( 0f, 0.44f, -hz), new Vector3(hx, 0.44f, -hz), 0.055f, 0.052f, 8, 8, oakBark, oakInner, 0.008f, 307);
                AppendOrganicLog(verts, colors, tris, new Vector3(-hx, 0.44f, -hz), new Vector3(-hx, 0.44f, 0f), 0.055f, 0.052f, 6, 8, oakBark, oakInner, 0.008f, 311);
                AppendOrganicLog(verts, colors, tris, new Vector3(-hx, 0.44f,  0f), new Vector3(-hx, 0.44f, hz), 0.055f, 0.052f, 6, 8, oakBark, oakInner, 0.008f, 317);

                // Batu pijak kayu datar di gerbang masuk utara
                AppendRoundedPlank(verts, colors, tris, new Vector3(0f, 0.04f, hz + 0.06f), 1.65f, 0.07f, 0.42f, new Color(0.50f, 0.34f, 0.18f));

                var mesh = new Mesh { name = "Farm_OrganicOakLogBorder" };
                mesh.SetVertices(verts);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            });

            SpawnMeshObj("Farm_OakLogBorder", parent, borderMesh, matTimber, Vector3.zero, Quaternion.identity, Vector3.one, addMeshCol: false, castShadows: true);

            // Collider border rendah hanya di tepi selatan & barat agar pemain bisa berjalan bebas ke dalam sawah
            var colS = new GameObject("FarmBorder_SouthCol");
            colS.transform.SetParent(parent, false);
            colS.transform.localPosition = new Vector3(0f, 0.25f, -3.04f);
            colS.AddComponent<BoxCollider>().size = new Vector3(8.6f, 0.55f, 0.32f);

            var colW = new GameObject("FarmBorder_WestCol");
            colW.transform.SetParent(parent, false);
            colW.transform.localPosition = new Vector3(-4.28f, 0.25f, 0f);
            colW.AddComponent<BoxCollider>().size = new Vector3(0.32f, 0.55f, 6.2f);
        }

        // ═════════════════════════════════════════════════════════════════════════
        //  4. 5 TANAMAN 3D ORGANIK KHAS SAWAH VILLAGER MINECRAFT (MELAMBAI DI GPU)
        // ═════════════════════════════════════════════════════════════════════════
        private static void BuildRealisticCropRows(Transform parent, Material matCropSway)
        {
            var cropsGroup = new GameObject("Farm_RealisticCrops");
            cropsGroup.transform.SetParent(parent, false);

            Mesh mWheatMature = GetOrCreateMesh("Farm_Crop_WheatMature", () => BuildWheatTuftMesh(mature: true));
            Mesh mWheatYoung  = GetOrCreateMesh("Farm_Crop_WheatYoung",  () => BuildWheatTuftMesh(mature: false));
            Mesh mCarrot      = GetOrCreateMesh("Farm_Crop_Carrot",      BuildCarrotClusterMesh);
            Mesh mPotato      = GetOrCreateMesh("Farm_Crop_Potato",      BuildPotatoBushMesh);
            Mesh mBeetroot    = GetOrCreateMesh("Farm_Crop_Beetroot",    BuildBeetrootClusterMesh);

            var rng = new System.Random(8842);

            // 3 baris guludan di petak Utara & 3 baris guludan di petak Selatan (tepat di puncak guludan!)
            float[] northRowZ = {  0.92f,  1.72f,  2.52f };
            float[] southRowZ = { -0.92f, -1.72f, -2.52f };
            const int colsPerRow = 9;

            // PETAK UTARA: Separuh Barat = Gandum Emas & Muda, Separuh Timur = Wortel (2 baris) & Bit Merah (baris belakang)
            for (int r = 0; r < northRowZ.Length; r++)
            {
                for (int c = 0; c < colsPerRow; c++)
                {
                    float cx = Mathf.Lerp(-3.65f, 3.65f, c / (float)(colsPerRow - 1));
                    float jx = ((float)rng.NextDouble() - 0.5f) * 0.14f;
                    float jz = ((float)rng.NextDouble() - 0.5f) * 0.10f;
                    Vector3 p = new Vector3(cx + jx, 0.155f, northRowZ[r] + jz);

                    // Sisakan sedikit celah kecil tepat di jalur jalan tengah gerbang utara (r==2, X dekat 0)
                    if (r == 2 && Mathf.Abs(cx) < 0.55f) continue;

                    Mesh chosenMesh;
                    string label;
                    float sc;
                    if (c <= 4)
                    {
                        bool mature = ((r + c) % 3 != 1);
                        chosenMesh = mature ? mWheatMature : mWheatYoung;
                        label = mature ? "Wheat_Golden" : "Wheat_Ripening";
                        sc = 0.90f + (float)rng.NextDouble() * 0.22f;
                    }
                    else if (r < 2)
                    {
                        chosenMesh = mCarrot;
                        label = "Carrot_Cluster";
                        sc = 0.88f + (float)rng.NextDouble() * 0.24f;
                    }
                    else
                    {
                        chosenMesh = mBeetroot;
                        label = "Beetroot_Cluster";
                        sc = 0.90f + (float)rng.NextDouble() * 0.22f;
                    }

                    SpawnMeshObj($"{label}_N{r}_{c}", cropsGroup.transform, chosenMesh, matCropSway,
                        p, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * sc,
                        addMeshCol: false, castShadows: true);
                }
            }

            // PETAK SELATAN: Separuh Barat = Gandum Emas Panen (dengan ResourcePickup!), Separuh Timur = Kentang Berbunga & Wortel
            for (int r = 0; r < southRowZ.Length; r++)
            {
                for (int c = 0; c < colsPerRow; c++)
                {
                    float cx = Mathf.Lerp(-3.65f, 3.65f, c / (float)(colsPerRow - 1));
                    float jx = ((float)rng.NextDouble() - 0.5f) * 0.14f;
                    float jz = ((float)rng.NextDouble() - 0.5f) * 0.10f;
                    Vector3 p = new Vector3(cx + jx, 0.155f, southRowZ[r] + jz);

                    Mesh chosenMesh;
                    string label;
                    float sc;
                    if (c <= 4)
                    {
                        bool mature = ((r * 2 + c) % 4 != 0);
                        chosenMesh = mature ? mWheatMature : mWheatYoung;
                        label = mature ? "Wheat_Golden" : "Wheat_Ripening";
                        sc = 0.92f + (float)rng.NextDouble() * 0.24f;
                    }
                    else if (r <= 1)
                    {
                        chosenMesh = mPotato;
                        label = "Potato_Plant";
                        sc = 0.90f + (float)rng.NextDouble() * 0.22f;
                    }
                    else
                    {
                        chosenMesh = mCarrot;
                        label = "Carrot_Cluster";
                        sc = 0.88f + (float)rng.NextDouble() * 0.24f;
                    }

                    var cropGo = SpawnMeshObj($"{label}_S{r}_{c}", cropsGroup.transform, chosenMesh, matCropSway,
                        p, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * sc,
                        addMeshCol: false, castShadows: true);

                    // Titik panen gandum interaktif (ResourcePickup) yang mudah dijangkau dari tepi sawah
                    if (r == 0 && (c == 1 || c == 3))
                    {
                        var bc = cropGo.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, 0.42f, 0f);
                        bc.size   = new Vector3(1.1f, 0.95f, 1.1f);
                        bc.isTrigger = true;
                        var pickup = cropGo.AddComponent<ResourcePickup>();
                        pickup.itemId = "wheat";
                        pickup.amount = 1;
                        pickup.prompt = "Tekan E untuk memanen Gandum Eldara";
                    }
                }
            }
        }

        // Gandum 3D organik: 16 tangkai melengkung anggun + daun pita + bulir gandum emas bertingkat
        private static Mesh BuildWheatTuftMesh(bool mature)
        {
            var verts  = new List<Vector3>(900);
            var colors = new List<Color>(900);
            var uvs    = new List<Vector2>(900);
            var tris   = new List<int>(1600);

            var rng = new System.Random(mature ? 3101 : 3209);
            Color baseCol  = mature ? new Color(0.46f, 0.48f, 0.16f) : new Color(0.18f, 0.44f, 0.13f);
            Color stalkCol = mature ? new Color(0.76f, 0.62f, 0.20f) : new Color(0.36f, 0.64f, 0.18f);
            Color headCol  = mature ? new Color(0.95f, 0.77f, 0.24f) : new Color(0.68f, 0.78f, 0.22f);
            Color tipCol   = mature ? new Color(0.99f, 0.87f, 0.42f) : new Color(0.84f, 0.88f, 0.34f);

            const int stalkCount = 16;
            for (int i = 0; i < stalkCount; i++)
            {
                float ang  = (i / (float)stalkCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.35f;
                float dist = (i < 4) ? 0.04f + (float)rng.NextDouble() * 0.08f : 0.10f + (float)rng.NextDouble() * 0.22f;
                Vector3 rootPos = new Vector3(Mathf.Cos(ang) * dist, -0.02f, Mathf.Sin(ang) * dist);
                Vector3 outDir  = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 sideDir = new Vector3(-outDir.z, 0f, outDir.x);

                float height = (mature ? 0.76f : 0.58f) + (float)rng.NextDouble() * 0.24f;
                float droop  = (mature ? 0.26f : 0.14f) + (float)rng.NextDouble() * 0.14f;

                // Tangkai ramping melengkung (5 segmen vertikal x 2 sisi silang agar tampak penuh dari semua sudut)
                const int segs = 5;
                int vStart = verts.Count;
                for (int s = 0; s <= segs; s++)
                {
                    float fy = s / (float)segs;
                    float y  = fy * height - (fy > 0.72f ? Mathf.Pow((fy - 0.72f) / 0.28f, 2f) * (mature ? 0.08f : 0.03f) : 0f);
                    float outOff = Mathf.Pow(fy, 1.75f) * droop;
                    Vector3 cp = rootPos + new Vector3(0f, y, 0f) + outDir * outOff;

                    // Bagian atas (fy > 0.65) melebar menjadi bulir gandum (wheat ear) berisi!
                    float w;
                    if (fy < 0.62f)
                        w = Mathf.Lerp(0.014f, 0.008f, fy / 0.62f);
                    else if (fy < 0.92f)
                        w = 0.032f * Mathf.Sin(((fy - 0.60f) / 0.34f) * Mathf.PI * 0.85f) + 0.012f;
                    else
                        w = 0.004f; // Ujung janggut bulir (awn)

                    Color c = (fy < 0.35f) ? Color.Lerp(baseCol, stalkCol, fy / 0.35f)
                            : (fy < 0.68f) ? stalkCol
                            : (fy < 0.90f) ? Color.Lerp(stalkCol, headCol, (fy - 0.68f) / 0.22f)
                            : tipCol;

                    verts.Add(cp - sideDir * w);
                    colors.Add(c);
                    uvs.Add(new Vector2(fy, 0.90f));

                    verts.Add(cp + sideDir * w);
                    colors.Add(c);
                    uvs.Add(new Vector2(fy, 0.90f));
                }
                for (int s = 0; s < segs; s++)
                {
                    int i0 = vStart + s * 2;
                    tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                    tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0 + 3);
                }

                // Bidang silang kedua pada bagian bulir gandum atas agar bulir tampak padat 3D dari segala arah
                int hStart = verts.Count;
                for (int s = 0; s <= 3; s++)
                {
                    float fy = Mathf.Lerp(0.62f, 1.0f, s / 3f);
                    float y  = fy * height - (fy > 0.72f ? Mathf.Pow((fy - 0.72f) / 0.28f, 2f) * (mature ? 0.08f : 0.03f) : 0f);
                    float outOff = Mathf.Pow(fy, 1.75f) * droop;
                    Vector3 cp = rootPos + new Vector3(0f, y, 0f) + outDir * outOff;
                    float w = (s == 3) ? 0.004f : (0.030f * Mathf.Sin((s / 3f) * Mathf.PI * 0.85f) + 0.012f);
                    Color c = (s == 3) ? tipCol : headCol;

                    verts.Add(cp - outDir * w);
                    colors.Add(c);
                    uvs.Add(new Vector2(fy, 0.90f));

                    verts.Add(cp + outDir * w);
                    colors.Add(c);
                    uvs.Add(new Vector2(fy, 0.90f));
                }
                for (int s = 0; s < 3; s++)
                {
                    int i0 = hStart + s * 2;
                    tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                    tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0 + 3);
                }

                // Daun panjang melengkung keluar dari setengah bawah tiap 2 tangkai
                if (i % 2 == 0)
                {
                    Vector3 leafDir = Quaternion.Euler(0f, 35f, 0f) * outDir;
                    Vector3 leafSide = new Vector3(-leafDir.z, 0f, leafDir.x);
                    AppendCurvedLeafBlade(verts, colors, uvs, tris,
                        rootPos + Vector3.up * 0.06f, leafDir, leafSide,
                        length: 0.36f, maxWidth: 0.034f, archUp: 0.16f, droopEnd: 0.08f,
                        baseCol, stalkCol, swayWeight: 0.65f);
                }
            }

            var mesh = new Mesh { name = mature ? "Farm_Crop_WheatMature" : "Farm_Crop_WheatYoung" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(new Vector3(0.25f, 0.25f, 0.25f));
            mesh.bounds = b;
            return mesh;
        }

        // Wortel 3D organik: 3 bahu umbi oranye menyembul dari tanah + tajuk daun hijau berbulu lebat
        private static Mesh BuildCarrotClusterMesh()
        {
            var verts  = new List<Vector3>(600);
            var colors = new List<Color>(600);
            var uvs    = new List<Vector2>(600);
            var tris   = new List<int>(1000);

            Color carrotOrange = new Color(0.95f, 0.44f, 0.07f);
            Color carrotTop    = new Color(0.84f, 0.36f, 0.05f);
            Color frondBase    = new Color(0.14f, 0.46f, 0.13f);
            Color frondTip     = new Color(0.32f, 0.72f, 0.22f);

            Vector3[] offsets =
            {
                new Vector3( 0.00f, 0f,  0.02f),
                new Vector3(-0.15f, 0f, -0.09f),
                new Vector3( 0.14f, 0f, -0.08f)
            };

            for (int c = 0; c < offsets.Length; c++)
            {
                Vector3 op = offsets[c];
                float rScale = (c == 0) ? 1.0f : 0.84f;

                // Umbi wortel oranye yang menyembul 5–6 cm di atas tanah gembur
                AppendTaperedRootBulb(verts, colors, uvs, tris,
                    op + new Vector3(0f, -0.02f, 0f), radius: 0.056f * rScale, height: 0.095f * rScale,
                    carrotOrange, carrotTop);

                // 7 tangkai daun wortel melengkung keluar seperti kipas hijau segar
                for (int f = 0; f < 7; f++)
                {
                    float a = (f / 7f) * Mathf.PI * 2f + c * 0.9f;
                    Vector3 dir  = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                    AppendCurvedLeafBlade(verts, colors, uvs, tris,
                        op + new Vector3(0f, 0.065f * rScale, 0f), dir, side,
                        length: (0.28f + (f % 2) * 0.07f) * rScale,
                        maxWidth: 0.055f * rScale,
                        archUp: 0.22f * rScale,
                        droopEnd: 0.09f * rScale,
                        frondBase, frondTip, swayWeight: 0.85f);
                }
            }

            var mesh = new Mesh { name = "Farm_Crop_Carrot" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var b = mesh.bounds; b.Expand(new Vector3(0.2f, 0.2f, 0.2f)); mesh.bounds = b;
            return mesh;
        }

        // Kentang 3D organik: rumpun daun rimbun bertingkat + bunga kentang putih mungil + umbi kentang di pangkal
        private static Mesh BuildPotatoBushMesh()
        {
            var verts  = new List<Vector3>(700);
            var colors = new List<Color>(700);
            var uvs    = new List<Vector2>(700);
            var tris   = new List<int>(1100);

            Color leafDark   = new Color(0.13f, 0.38f, 0.12f);
            Color leafBright = new Color(0.26f, 0.58f, 0.18f);
            Color potatoSkin = new Color(0.74f, 0.58f, 0.34f);
            Color flowerCol  = new Color(0.96f, 0.95f, 0.92f);
            Color flowerMid  = new Color(0.96f, 0.80f, 0.20f);

            // 2 umbi kentang setengah menyembul di pangkal tanah
            AppendTaperedRootBulb(verts, colors, uvs, tris, new Vector3( 0.10f, -0.01f,  0.06f), 0.055f, 0.062f, potatoSkin, potatoSkin * 0.9f);
            AppendTaperedRootBulb(verts, colors, uvs, tris, new Vector3(-0.09f, -0.01f, -0.08f), 0.048f, 0.056f, potatoSkin, potatoSkin * 0.88f);

            // 2 tingkat daun lebar rimbun (bawah 9 daun, atas 7 daun)
            for (int tier = 0; tier < 2; tier++)
            {
                int count = (tier == 0) ? 9 : 7;
                float y0  = (tier == 0) ? 0.06f : 0.19f;
                float len = (tier == 0) ? 0.34f : 0.25f;
                float wid = (tier == 0) ? 0.095f : 0.082f;
                for (int i = 0; i < count; i++)
                {
                    float a = (i / (float)count) * Mathf.PI * 2f + tier * 0.45f;
                    Vector3 dir  = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                    AppendCurvedLeafBlade(verts, colors, uvs, tris,
                        new Vector3(dir.x * 0.04f, y0, dir.z * 0.04f), dir, side,
                        length: len, maxWidth: wid, archUp: 0.16f + tier * 0.06f, droopEnd: 0.08f,
                        leafDark, leafBright, swayWeight: 0.72f);
                }
            }

            // 3 bunga kentang putih mungil berpusat kuning di puncak rumpun
            Vector3[] flPos = { new Vector3(0.02f, 0.39f, 0.04f), new Vector3(-0.11f, 0.34f, -0.06f), new Vector3(0.12f, 0.33f, -0.05f) };
            for (int f = 0; f < flPos.Length; f++)
            {
                for (int p = 0; p < 5; p++)
                {
                    float a = (p / 5f) * Mathf.PI * 2f + f;
                    Vector3 dir  = new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)).normalized;
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x).normalized;
                    AppendCurvedLeafBlade(verts, colors, uvs, tris,
                        flPos[f], dir, side, length: 0.042f, maxWidth: 0.024f, archUp: 0.012f, droopEnd: 0.005f,
                        flowerMid, flowerCol, swayWeight: 0.90f);
                }
            }

            var mesh = new Mesh { name = "Farm_Crop_Potato" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var b = mesh.bounds; b.Expand(new Vector3(0.2f, 0.2f, 0.2f)); mesh.bounds = b;
            return mesh;
        }

        // Bit Merah (Beetroot) 3D organik: 3 umbi merah-magenta bulat + daun hijau bertangkai merah
        private static Mesh BuildBeetrootClusterMesh()
        {
            var verts  = new List<Vector3>(600);
            var colors = new List<Color>(600);
            var uvs    = new List<Vector2>(600);
            var tris   = new List<int>(1000);

            Color beetRed   = new Color(0.58f, 0.08f, 0.20f);
            Color beetDark  = new Color(0.42f, 0.05f, 0.16f);
            Color stemRed   = new Color(0.66f, 0.14f, 0.24f);
            Color leafGreen = new Color(0.18f, 0.50f, 0.16f);

            Vector3[] offsets =
            {
                new Vector3( 0.00f, 0f,  0.03f),
                new Vector3(-0.15f, 0f, -0.08f),
                new Vector3( 0.15f, 0f, -0.07f)
            };

            for (int c = 0; c < offsets.Length; c++)
            {
                Vector3 op = offsets[c];
                float sc = (c == 0) ? 1.0f : 0.86f;

                AppendTaperedRootBulb(verts, colors, uvs, tris,
                    op + new Vector3(0f, -0.015f, 0f), radius: 0.072f * sc, height: 0.095f * sc,
                    beetRed, beetDark);

                for (int f = 0; f < 6; f++)
                {
                    float a = (f / 6f) * Mathf.PI * 2f + c * 1.1f;
                    Vector3 dir  = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                    AppendCurvedLeafBlade(verts, colors, uvs, tris,
                        op + new Vector3(0f, 0.065f * sc, 0f), dir, side,
                        length: 0.27f * sc, maxWidth: 0.085f * sc, archUp: 0.20f * sc, droopEnd: 0.07f * sc,
                        stemRed, leafGreen, swayWeight: 0.80f);
                }
            }

            var mesh = new Mesh { name = "Farm_Crop_Beetroot" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var b = mesh.bounds; b.Expand(new Vector3(0.2f, 0.2f, 0.2f)); mesh.bounds = b;
            return mesh;
        }

        // ═════════════════════════════════════════════════════════════════════════
        //  5. PROPERTI PETANI MINECRAFT: COMPOSTER, JERAMI TERIKAT, LENTERA, KERANJANG
        // ═════════════════════════════════════════════════════════════════════════
        private static Mesh BuildComposterBodyMesh()
        {
            var verts  = new List<Vector3>();
            var colors = new List<Color>();
            var tris   = new List<int>();

            Color staveA   = new Color(0.48f, 0.30f, 0.15f);
            Color staveB   = new Color(0.39f, 0.24f, 0.11f);
            Color compost1 = new Color(0.22f, 0.15f, 0.08f);
            Color compost2 = new Color(0.32f, 0.27f, 0.12f); // Serpihan jerami & daun kompos

            // 14 papan lengkung melingkar membentuk tong kompos bulat realistis (berongga di atas!)
            const int staves = 14;
            const float rBot = 0.40f, rMid = 0.44f, rTop = 0.42f, h = 0.88f, thick = 0.055f;
            for (int s = 0; s < staves; s++)
            {
                float a0 = (s / (float)staves) * Mathf.PI * 2f;
                float a1 = ((s + 0.94f) / (float)staves) * Mathf.PI * 2f;
                Color c = (s % 2 == 0) ? staveA : staveB;

                // 3 cincin vertikal (bawah, perut tong sedikit cembung, atas)
                float[] ry = { 0f, h * 0.50f, h };
                float[] rr = { rBot, rMid, rTop };
                int vBase = verts.Count;
                for (int iy = 0; iy < 3; iy++)
                {
                    float rOut = rr[iy];
                    float rIn  = rOut - thick;
                    verts.Add(new Vector3(Mathf.Cos(a0) * rOut, ry[iy], Mathf.Sin(a0) * rOut)); colors.Add(c);
                    verts.Add(new Vector3(Mathf.Cos(a1) * rOut, ry[iy], Mathf.Sin(a1) * rOut)); colors.Add(c);
                    verts.Add(new Vector3(Mathf.Cos(a1) * rIn,  ry[iy], Mathf.Sin(a1) * rIn));  colors.Add(c * 0.82f);
                    verts.Add(new Vector3(Mathf.Cos(a0) * rIn,  ry[iy], Mathf.Sin(a0) * rIn));  colors.Add(c * 0.82f);
                }
                for (int iy = 0; iy < 2; iy++)
                {
                    int b0 = vBase + iy * 4;
                    int b1 = vBase + (iy + 1) * 4;
                    // Dinding luar
                    tris.Add(b0 + 0); tris.Add(b1 + 0); tris.Add(b1 + 1);
                    tris.Add(b0 + 0); tris.Add(b1 + 1); tris.Add(b0 + 1);
                    // Dinding dalam
                    tris.Add(b0 + 2); tris.Add(b1 + 2); tris.Add(b1 + 3);
                    tris.Add(b0 + 2); tris.Add(b1 + 3); tris.Add(b0 + 3);
                }
                // Bibir atas papan tong
                int top = vBase + 8;
                tris.Add(top + 0); tris.Add(top + 3); tris.Add(top + 2);
                tris.Add(top + 0); tris.Add(top + 2); tris.Add(top + 1);
            }

            // Gundukan tanah kompos organik bergelombang di dalam tong (Y = 0.72m)
            AppendEllipsoid(verts, colors, tris, new Vector3(0f, 0.70f, 0f), new Vector3(0.36f, 0.11f, 0.36f), 10, 6, compost1);
            AppendEllipsoid(verts, colors, tris, new Vector3( 0.10f, 0.77f,  0.07f), new Vector3(0.11f, 0.05f, 0.09f), 6, 4, compost2);
            AppendEllipsoid(verts, colors, tris, new Vector3(-0.12f, 0.76f, -0.06f), new Vector3(0.10f, 0.045f, 0.10f), 6, 4, new Color(0.22f, 0.42f, 0.14f));

            var mesh = new Mesh { name = "Farm_ComposterBody" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildComposterBandsMesh()
        {
            var verts  = new List<Vector3>();
            var colors = new List<Color>();
            var tris   = new List<int>();
            Color iron = new Color(0.24f, 0.26f, 0.29f);

            float[] bandY = { 0.18f, 0.70f };
            float[] bandR = { 0.432f, 0.440f };
            const int segs = 20;
            for (int b = 0; b < bandY.Length; b++)
            {
                int vStart = verts.Count;
                float y0 = bandY[b] - 0.028f;
                float y1 = bandY[b] + 0.028f;
                float r  = bandR[b];
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, y0, Mathf.Sin(a) * r)); colors.Add(iron);
                    verts.Add(new Vector3(Mathf.Cos(a) * r, y1, Mathf.Sin(a) * r)); colors.Add(iron);
                }
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    int i0 = vStart + s * 2;
                    int i1 = vStart + sn * 2;
                    tris.Add(i0); tris.Add(i0 + 1); tris.Add(i1 + 1);
                    tris.Add(i0); tris.Add(i1 + 1); tris.Add(i1);
                }
            }

            var mesh = new Mesh { name = "Farm_ComposterBands" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Tumpukan jerami gulung alami bertekstur kasar & diikat 2 tali rami gelap
        private static Mesh BuildTiedHayBaleMesh()
        {
            var verts  = new List<Vector3>();
            var colors = new List<Color>();
            var tris   = new List<int>();

            Color strawGold = new Color(0.84f, 0.68f, 0.23f);
            Color strawDark = new Color(0.68f, 0.51f, 0.16f);
            Color ropeCol   = new Color(0.44f, 0.16f, 0.10f); // Tali pengikat merah-cokelat khas Hay Bale Minecraft!

            const int rings = 12;
            const int segs  = 16;
            const float halfLen = 0.46f;
            const float baseR   = 0.34f;

            int vStart = verts.Count;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float x = Mathf.Lerp(-halfLen, halfLen, t);
                // Sedikit mengerut tepat di posisi 2 tali ikatan (t = 0.28 & t = 0.72), mengembang lembut di ujung
                float cinch1 = Mathf.Exp(-Mathf.Pow((t - 0.28f) / 0.06f, 2f));
                float cinch2 = Mathf.Exp(-Mathf.Pow((t - 0.72f) / 0.06f, 2f));
                float cinch  = Mathf.Max(cinch1, cinch2);
                bool isRope  = cinch > 0.78f;

                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float rough = Mathf.Sin(a * 5f + t * 14f) * 0.016f + Mathf.Cos(a * 3f - t * 9f) * 0.010f;
                    float rad = baseR * (1f - cinch * 0.07f) + (isRope ? 0.012f : rough);
                    verts.Add(new Vector3(x, Mathf.Sin(a) * rad, Mathf.Cos(a) * rad));
                    Color c = isRope ? ropeCol : Color.Lerp(strawDark, strawGold, 0.5f + 0.5f * Mathf.Sin(a * 4f + t * 18f));
                    colors.Add(c);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                int r0 = vStart + r * segs;
                int r1 = vStart + (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    tris.Add(r0 + s); tris.Add(r1 + s); tris.Add(r1 + sn);
                    tris.Add(r0 + s); tris.Add(r1 + sn); tris.Add(r0 + sn);
                }
            }

            // Tutup kedua ujung gulungan jerami dengan pusaran warna jerami alami
            int leftCenter = verts.Count;
            verts.Add(new Vector3(-halfLen - 0.025f, 0f, 0f)); colors.Add(strawDark);
            int rightCenter = verts.Count;
            verts.Add(new Vector3( halfLen + 0.025f, 0f, 0f)); colors.Add(strawDark);
            int lastRing = vStart + rings * segs;
            for (int s = 0; s < segs; s++)
            {
                int sn = (s + 1) % segs;
                tris.Add(leftCenter);  tris.Add(vStart + s);    tris.Add(vStart + sn);
                tris.Add(rightCenter); tris.Add(lastRing + sn); tris.Add(lastRing + s);
            }

            var mesh = new Mesh { name = "Farm_TiedHayBale" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildHarvestBasketMesh()
        {
            var verts  = new List<Vector3>();
            var colors = new List<Color>();
            var tris   = new List<int>();

            Color wickerA = new Color(0.62f, 0.44f, 0.22f);
            Color wickerB = new Color(0.50f, 0.33f, 0.16f);
            Color wheatC  = new Color(0.94f, 0.76f, 0.24f);
            Color carrotC = new Color(0.95f, 0.44f, 0.07f);
            Color leafC   = new Color(0.24f, 0.58f, 0.18f);

            // Keranjang anyaman bulat melebar ke atas
            const int segs = 14;
            float[] ry = { 0f, 0.18f, 0.42f };
            float[] rr = { 0.24f, 0.30f, 0.33f };
            int vStart = verts.Count;
            for (int iy = 0; iy < 3; iy++)
            {
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rr[iy], ry[iy], Mathf.Sin(a) * rr[iy]));
                    colors.Add(((s + iy) % 2 == 0) ? wickerA : wickerB);
                }
            }
            for (int iy = 0; iy < 2; iy++)
            {
                int r0 = vStart + iy * segs;
                int r1 = vStart + (iy + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    tris.Add(r0 + s); tris.Add(r1 + s); tris.Add(r1 + sn);
                    tris.Add(r0 + s); tris.Add(r1 + sn); tris.Add(r0 + sn);
                }
            }
            // Isi keranjang: tumpukan hasil panen gandum emas & wortel segar
            AppendEllipsoid(verts, colors, tris, new Vector3(0f, 0.36f, 0f), new Vector3(0.29f, 0.11f, 0.29f), 10, 5, wheatC);
            AppendEllipsoid(verts, colors, tris, new Vector3( 0.10f, 0.44f,  0.06f), new Vector3(0.11f, 0.045f, 0.055f), 6, 4, carrotC);
            AppendEllipsoid(verts, colors, tris, new Vector3(-0.08f, 0.45f, -0.04f), new Vector3(0.10f, 0.045f, 0.055f), 6, 4, carrotC);
            AppendEllipsoid(verts, colors, tris, new Vector3( 0.16f, 0.47f,  0.07f), new Vector3(0.06f, 0.045f, 0.06f), 5, 4, leafC);

            var mesh = new Mesh { name = "Farm_HarvestBasket" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildFarmLanternPost(Transform parent, Vector3 localPos, Material matTimber, Material matIron, Material matGlow)
        {
            var postRoot = new GameObject("Farm_LanternPost");
            postRoot.transform.SetParent(parent, false);
            postRoot.transform.localPosition = localPos;

            Mesh postMesh = GetOrCreateMesh("Farm_LanternPostTimber", () =>
            {
                var verts = new List<Vector3>();
                var colors = new List<Color>();
                var tris = new List<int>();
                Color bark = new Color(0.30f, 0.19f, 0.10f);
                Color cut  = new Color(0.56f, 0.40f, 0.22f);
                // Tiang kayu alami + lengan gantung + siku penyangga
                AppendOrganicLog(verts, colors, tris, new Vector3(0f, -0.05f, 0f), new Vector3(0.02f, 2.35f, 0f), 0.085f, 0.068f, 8, 8, bark, cut, 0.008f, 401);
                AppendOrganicLog(verts, colors, tris, new Vector3(-0.05f, 2.22f, 0f), new Vector3(0.68f, 2.26f, 0f), 0.055f, 0.045f, 6, 8, bark, cut, 0.005f, 409);
                AppendOrganicLog(verts, colors, tris, new Vector3(0.03f, 1.72f, 0f), new Vector3(0.42f, 2.20f, 0f), 0.042f, 0.038f, 5, 6, bark, cut, 0.004f, 419);

                var m = new Mesh { name = "Farm_LanternPostTimber" };
                m.SetVertices(verts); m.SetColors(colors); m.SetTriangles(tris, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            });
            SpawnMeshObj("PostTimber", postRoot.transform, postMesh, matTimber, Vector3.zero, Quaternion.identity, Vector3.one, addMeshCol: true, castShadows: true);

            // Rantai & rangka lentera besi + inti kaca berpendar hangat
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "LanternCap";
            cap.transform.SetParent(postRoot.transform, false);
            cap.transform.localPosition = new Vector3(0.56f, 2.10f, 0f);
            cap.transform.localScale = new Vector3(0.22f, 0.04f, 0.22f);
            DestroyCol(cap);
            cap.GetComponent<Renderer>().sharedMaterial = matIron;

            var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glass.name = "LanternCore";
            glass.transform.SetParent(postRoot.transform, false);
            glass.transform.localPosition = new Vector3(0.56f, 1.94f, 0f);
            glass.transform.localScale = new Vector3(0.16f, 0.13f, 0.16f);
            DestroyCol(glass);
            glass.GetComponent<Renderer>().sharedMaterial = matGlow;

            var lGo = new GameObject("FarmLanternLight");
            lGo.transform.SetParent(postRoot.transform, false);
            lGo.transform.localPosition = new Vector3(0.56f, 1.88f, 0f);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.74f, 0.34f);
            lt.intensity = 1.9f;
            lt.range = 10.5f;
            lt.shadows = LightShadows.None;
        }

        // ═════════════════════════════════════════════════════════════════════════
        //  HELPER GEOMETRI ORGANIK (NON-KOTAK)
        // ═════════════════════════════════════════════════════════════════════════
        private static void AppendOrganicLog(
            List<Vector3> verts, List<Color> colors, List<int> tris,
            Vector3 p0, Vector3 p1, float r0, float r1, int lenSegs, int radSegs,
            Color barkCol, Color endCol, float barkNoise, int seed)
        {
            Vector3 axis = p1 - p0;
            float len = axis.magnitude;
            if (len < 0.001f) return;
            Vector3 dir = axis / len;
            Vector3 upRef = (Mathf.Abs(dir.y) < 0.9f) ? Vector3.up : Vector3.right;
            Vector3 t1 = Vector3.Cross(upRef, dir).normalized;
            Vector3 t2 = Vector3.Cross(dir, t1).normalized;

            int vStart = verts.Count;
            for (int il = 0; il <= lenSegs; il++)
            {
                float fl = il / (float)lenSegs;
                float rBase = Mathf.Lerp(r0, r1, fl);
                // Lengkungan alami halus di tengah batang kayu
                float bend = Mathf.Sin(fl * Mathf.PI) * barkNoise * 1.4f;
                Vector3 center = Vector3.Lerp(p0, p1, fl) + t1 * bend;

                for (int ir = 0; ir < radSegs; ir++)
                {
                    float a = (ir / (float)radSegs) * Mathf.PI * 2f;
                    float flute = Mathf.Sin(a * 4f + fl * 5f + seed) * barkNoise
                                + Mathf.Cos(a * 7f - fl * 3f + seed * 0.5f) * (barkNoise * 0.5f);
                    float r = Mathf.Max(0.01f, rBase + flute);
                    Vector3 offset = (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * r;
                    verts.Add(center + offset);
                    float shade = 0.88f + 0.22f * Mathf.Sin(a * 4f + fl * 7f + seed);
                    colors.Add(barkCol * shade);
                }
            }

            for (int il = 0; il < lenSegs; il++)
            {
                int row0 = vStart + il * radSegs;
                int row1 = vStart + (il + 1) * radSegs;
                for (int ir = 0; ir < radSegs; ir++)
                {
                    int next = (ir + 1) % radSegs;
                    tris.Add(row0 + ir); tris.Add(row0 + next); tris.Add(row1 + next);
                    tris.Add(row0 + ir); tris.Add(row1 + next); tris.Add(row1 + ir);
                }
            }

            // Tutup kedua ujung kayu dengan warna lingkar serat kayu
            int c0 = verts.Count; verts.Add(p0 - dir * (r0 * 0.18f)); colors.Add(endCol);
            int c1 = verts.Count; verts.Add(p1 + dir * (r1 * 0.18f)); colors.Add(endCol);
            int lastRow = vStart + lenSegs * radSegs;
            for (int ir = 0; ir < radSegs; ir++)
            {
                int next = (ir + 1) % radSegs;
                tris.Add(c0); tris.Add(vStart + next); tris.Add(vStart + ir);
                tris.Add(c1); tris.Add(lastRow + ir);  tris.Add(lastRow + next);
            }
        }

        private static void AppendRoundedPlank(
            List<Vector3> verts, List<Color> colors, List<int> tris,
            Vector3 center, float sx, float sy, float sz, Color col)
        {
            // Papan membulat halus (ellipsoid gepeng berujung tumpul 10x6 agar tidak tajam kotak)
            AppendEllipsoid(verts, colors, tris, center, new Vector3(sx * 0.52f, sy * 0.58f, sz * 0.52f), 10, 6, col);
        }

        private static void AppendEllipsoid(
            List<Vector3> verts, List<Color> colors, List<int> tris,
            Vector3 center, Vector3 radii, int segLon, int segLat, Color col)
        {
            int topIdx = verts.Count;
            verts.Add(center + new Vector3(0f, radii.y, 0f));
            colors.Add(col * 1.06f);

            int ringStart = verts.Count;
            for (int lat = 1; lat < segLat; lat++)
            {
                float phi = (lat / (float)segLat) * Mathf.PI;
                float sinP = Mathf.Sin(phi);
                float cosP = Mathf.Cos(phi);
                Color ringCol = col * Mathf.Lerp(0.86f, 1.06f, cosP * 0.5f + 0.5f);

                for (int lon = 0; lon < segLon; lon++)
                {
                    float th = (lon / (float)segLon) * Mathf.PI * 2f;
                    verts.Add(center + new Vector3(Mathf.Cos(th) * sinP * radii.x, cosP * radii.y, Mathf.Sin(th) * sinP * radii.z));
                    colors.Add(ringCol);
                }
            }

            int botIdx = verts.Count;
            verts.Add(center + new Vector3(0f, -radii.y, 0f));
            colors.Add(col * 0.82f);

            for (int lon = 0; lon < segLon; lon++)
            {
                int next = (lon + 1) % segLon;
                tris.Add(topIdx); tris.Add(ringStart + next); tris.Add(ringStart + lon);
            }
            for (int lat = 0; lat < segLat - 2; lat++)
            {
                int r0 = ringStart + lat * segLon;
                int r1 = ringStart + (lat + 1) * segLon;
                for (int lon = 0; lon < segLon; lon++)
                {
                    int next = (lon + 1) % segLon;
                    tris.Add(r0 + lon); tris.Add(r0 + next); tris.Add(r1 + next);
                    tris.Add(r0 + lon); tris.Add(r1 + next); tris.Add(r1 + lon);
                }
            }
            int lastRing = ringStart + (segLat - 2) * segLon;
            for (int lon = 0; lon < segLon; lon++)
            {
                int next = (lon + 1) % segLon;
                tris.Add(botIdx); tris.Add(lastRing + lon); tris.Add(lastRing + next);
            }
        }

        private static void AppendTaperedRootBulb(
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris,
            Vector3 basePos, float radius, float height, Color mainCol, Color shoulderCol)
        {
            const int segs = 10;
            const int rings = 4;
            int vStart = verts.Count;
            for (int r = 0; r <= rings; r++)
            {
                float fr = r / (float)rings;
                float y  = fr * height;
                float rad = radius * Mathf.Sin(Mathf.Clamp01(0.18f + fr * 0.80f) * Mathf.PI);
                Color c = Color.Lerp(mainCol, shoulderCol, fr);
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(basePos + new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                    colors.Add(c);
                    uvs.Add(new Vector2(0f, 0.10f)); // Umbi di tanah tidak ikut bergoyang angin
                }
            }
            for (int r = 0; r < rings; r++)
            {
                int r0 = vStart + r * segs;
                int r1 = vStart + (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    tris.Add(r0 + s); tris.Add(r1 + s);  tris.Add(r1 + sn);
                    tris.Add(r0 + s); tris.Add(r1 + sn); tris.Add(r0 + sn);
                }
            }
        }

        private static void AppendCurvedLeafBlade(
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris,
            Vector3 origin, Vector3 outDir, Vector3 sideDir,
            float length, float maxWidth, float archUp, float droopEnd,
            Color baseCol, Color tipCol, float swayWeight)
        {
            const int segs = 4;
            int vStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float f = i / (float)segs;
                float y = Mathf.Sin(f * Mathf.PI * 0.78f) * archUp - f * f * droopEnd;
                Vector3 center = origin + outDir * (f * length) + Vector3.up * y;
                float hw = maxWidth * 0.5f * Mathf.Sin(Mathf.Clamp01(0.08f + f * 0.92f) * Mathf.PI);
                Color c = Color.Lerp(baseCol, tipCol, f);

                verts.Add(center - sideDir * hw); colors.Add(c); uvs.Add(new Vector2(f * swayWeight, 0.90f));
                verts.Add(center + sideDir * hw); colors.Add(c); uvs.Add(new Vector2(f * swayWeight, 0.90f));
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = vStart + i * 2;
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0 + 3);
            }
        }

        // ═════════════════════════════════════════════════════════════════════════
        //  HELPER PERSISTENSI ASET & MATERIAL
        // ═════════════════════════════════════════════════════════════════════════
        private static GameObject SpawnMeshObj(
            string name, Transform parent, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale,
            bool addMeshCol, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale    = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            if (addMeshCol)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            return go;
        }

        private static Mesh GetOrCreateMesh(string key, System.Func<Mesh> builder)
        {
#if UNITY_EDITOR
            EnsureFolders();
            string path = MeshDir + "/" + key + ".asset";
            Mesh built = builder();
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                built.name = key;
                AssetDatabase.CreateAsset(built, path);
                MeshCache[key] = built;
                return built;
            }
            EditorUtility.CopySerialized(built, existing);
            existing.name = key;
            EditorUtility.SetDirty(existing);
            MeshCache[key] = existing;
            return existing;
#else
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached) && cached != null) return cached;
            Mesh built = builder();
            built.name = key;
            MeshCache[key] = built;
            return built;
#endif
        }

        private static Material GetOrCreateCropSwayMaterial()
        {
            var sh = Shader.Find("Eldara/RealisticLotus") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return LoadOrCreateMat("M_Farm_CropsSway", sh, mat =>
            {
                mat.enableInstancing = true;
                if (mat.HasProperty("_LeafGloss"))         mat.SetFloat("_LeafGloss", 0.36f);
                if (mat.HasProperty("_PetalTranslucency")) mat.SetFloat("_PetalTranslucency", 0.48f);
                if (mat.HasProperty("_BobAmplitude"))      mat.SetFloat("_BobAmplitude", 0.0f);  // Akar menancap stabil di tanah!
                if (mat.HasProperty("_BobSpeed"))          mat.SetFloat("_BobSpeed", 1.35f);
                if (mat.HasProperty("_PetalSway"))         mat.SetFloat("_PetalSway", 0.022f);   // Gandum & daun melambai lembut
                if (mat.HasProperty("_BaseColor"))         mat.SetColor("_BaseColor", Color.white);
            });
        }

        private static Material GetOrCreateVertexColorLitMaterial(string matName, float smoothness)
        {
            var sh = Shader.Find("Eldara/VertexColorLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return LoadOrCreateMat(matName, sh, mat =>
            {
                mat.enableInstancing = true;
                if (mat.HasProperty("_BaseColor"))   mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Smoothness"))  mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_GrainAmount")) mat.SetFloat("_GrainAmount", 0.09f);
            });
        }

        private static Material GetOrCreateCanalWaterMaterial()
        {
            var sh = Shader.Find("Eldara/RealisticWater") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return LoadOrCreateMat("M_Farm_IrrigationWater", sh, mat =>
            {
                if (sh != null && sh.name == "Eldara/RealisticWater")
                {
                    mat.SetColor("_DeepColor",    new Color(0.05f, 0.34f, 0.46f, 0.78f));
                    mat.SetColor("_ShallowColor", new Color(0.16f, 0.66f, 0.72f, 0.46f));
                    mat.SetColor("_FresnelColor", new Color(0.78f, 0.91f, 1.00f, 1.00f));
                    mat.SetColor("_FoamColor",    new Color(0.95f, 0.99f, 1.00f, 1.00f));
                    mat.SetFloat("_Smoothness",   0.96f);
                    mat.SetFloat("_WaveSpeed",    1.30f);
                    mat.SetFloat("_WaveScale",    1.15f);
                    mat.SetFloat("_WaveStrength", 0.55f);
                    mat.SetFloat("_WaveHeight",   0.006f);
                    mat.SetFloat("_FoamAmount",   0.45f);
                }
            });
        }

        private static Material GetOrCreateSolidLitMaterial(string matName, Color col, float smoothness, float metallic)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return LoadOrCreateMat(matName, sh, mat =>
            {
                if (mat.HasProperty("_BaseColor"))  mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color"))      mat.SetColor("_Color", col);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic", metallic);
            });
        }

        private static Material GetOrCreateEmissiveMaterial(string matName, Color col, Color emission)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return LoadOrCreateMat(matName, sh, mat =>
            {
                if (mat.HasProperty("_BaseColor"))     mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color"))         mat.SetColor("_Color", col);
                if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emission); }
            });
        }

        private static Material LoadOrCreateMat(string matName, Shader sh, System.Action<Material> configure)
        {
#if UNITY_EDITOR
            EnsureFolders();
            string path = MatDir + "/" + matName + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh) { name = matName };
                configure(mat);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                if (sh != null && mat.shader != sh) mat.shader = sh;
                configure(mat);
                EditorUtility.SetDirty(mat);
            }
            return mat;
#else
            var mat = new Material(sh) { name = matName };
            configure(mat);
            return mat;
#endif
        }

        private static void DestroyCol(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Object.Destroy(c);
            else Object.DestroyImmediate(c);
        }

        private static float Smooth01(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }

#if UNITY_EDITOR
        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art")) AssetDatabase.CreateFolder("Assets/_Project", "Art");
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Environment")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Environment");
            if (!AssetDatabase.IsValidFolder(AssetDir)) AssetDatabase.CreateFolder("Assets/_Project/Art/Environment", "Farm");
            if (!AssetDatabase.IsValidFolder(MeshDir))  AssetDatabase.CreateFolder(AssetDir, "Meshes");
            if (!AssetDatabase.IsValidFolder(MatDir))   AssetDatabase.CreateFolder(AssetDir, "Materials");
        }
#endif
    }
}
