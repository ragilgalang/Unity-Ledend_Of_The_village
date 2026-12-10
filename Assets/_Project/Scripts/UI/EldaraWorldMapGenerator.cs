using System.Collections;
using UnityEngine;

namespace Eldara
{
    /// <summary>
    /// Generator Tekstur Peta Topografi HD &amp; Ikon Anti-Aliased untuk Sistem Peta Legenda Desa Eldara.
    /// - Untuk SampleScene (1800m x 1800m): menghasilkan pratinjau instan (96x96) lalu memperhalus
    ///   secara progresif menjadi peta topografi HD 384x384 bergaya kartografi RPG modern dengan
    ///   perpaduan bioma mulus organik (tanpa garis patah), Sobel hillshading lembut, kontur elevasi,
    ///   garis pantai ombak, Danau Desa, 5 Danau Alami/Oasis, jalan batu &amp; atap Desa Eldara.
    /// - Untuk scene sekunder (SwampBiome, OceanWorld, dll.): menghasilkan peta tematik bergaya radar topografi.
    /// - Menyediakan sprite ikon peta HD prosedural (panah pemain, kerucut pandang lembut, pin waypoint,
    ///   landmark, portal, NPC, dan panah kompas Utara).
    /// </summary>
    public static class EldaraWorldMapGenerator
    {
        public const int PreviewResolution = 96;
        public const int FullResolution    = 384;

        private static Texture2D cachedSampleMapTex;
        private static bool sampleMapFullReady;

        private static Sprite cachedPlayerArrowSprite;
        private static Sprite cachedVisionConeSprite;
        private static Sprite cachedWaypointPinSprite;
        private static Sprite cachedMarkerDotSprite;
        private static Sprite cachedPortalRingSprite;
        private static Sprite cachedStarMarkerSprite;
        private static Sprite cachedNorthArrowSprite;

        public static bool IsSampleMapFullReady => sampleMapFullReady && cachedSampleMapTex != null;

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            return Smooth01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
        }

        public static Texture2D GetOrCreateSamplePreviewTexture()
        {
            if (cachedSampleMapTex != null) return cachedSampleMapTex;

            var tex = new Texture2D(PreviewResolution, PreviewResolution, TextureFormat.RGBA32, false)
            {
                name = "Eldara_WorldMap_Preview",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float[] heights = new float[PreviewResolution * PreviewResolution];
            Color[] colors  = new Color[PreviewResolution * PreviewResolution];

            float half = SmoothMinecraftWorldGenerator.WorldHalfSize;
            float span = half * 2f;

            for (int y = 0; y < PreviewResolution; y++)
            {
                float wz = -half + ((y + 0.5f) / PreviewResolution) * span;
                int rowOff = y * PreviewResolution;
                for (int x = 0; x < PreviewResolution; x++)
                {
                    float wx = -half + ((x + 0.5f) / PreviewResolution) * span;
                    heights[rowOff + x] = SmoothMinecraftWorldGenerator.SampleHeight(wx, wz);
                }
            }

            float cellWorldSize = span / PreviewResolution;
            for (int y = 0; y < PreviewResolution; y++)
            {
                float wz = -half + ((y + 0.5f) / PreviewResolution) * span;
                int rowOff = y * PreviewResolution;
                for (int x = 0; x < PreviewResolution; x++)
                {
                    float wx = -half + ((x + 0.5f) / PreviewResolution) * span;
                    colors[rowOff + x] = ShadeSampleWorldPixel(wx, wz, x, y, PreviewResolution, heights, cellWorldSize);
                }
            }

            tex.SetPixels(colors);
            tex.Apply(false, false);
            cachedSampleMapTex = tex;
            sampleMapFullReady = false;
            return cachedSampleMapTex;
        }

        public static IEnumerator GenerateFullSampleMapRoutine(System.Action<Texture2D> onReady)
        {
            if (sampleMapFullReady && cachedSampleMapTex != null)
            {
                onReady?.Invoke(cachedSampleMapTex);
                yield break;
            }

            const int N = FullResolution;
            float half = SmoothMinecraftWorldGenerator.WorldHalfSize;
            float span = half * 2f;
            float cellWorldSize = span / N;

            float[] heights = new float[N * N];
            Color[] colors  = new Color[N * N];

            const int rowsPerFrameHeight = 24;
            for (int y = 0; y < N; y++)
            {
                float wz = -half + ((y + 0.5f) / N) * span;
                int rowOff = y * N;
                for (int x = 0; x < N; x++)
                {
                    float wx = -half + ((x + 0.5f) / N) * span;
                    heights[rowOff + x] = SmoothMinecraftWorldGenerator.SampleHeight(wx, wz);
                }

                if ((y + 1) % rowsPerFrameHeight == 0)
                    yield return null;
            }

            const int rowsPerFrameShade = 24;
            for (int y = 0; y < N; y++)
            {
                float wz = -half + ((y + 0.5f) / N) * span;
                int rowOff = y * N;
                for (int x = 0; x < N; x++)
                {
                    float wx = -half + ((x + 0.5f) / N) * span;
                    colors[rowOff + x] = ShadeSampleWorldPixel(wx, wz, x, y, N, heights, cellWorldSize);
                }

                if ((y + 1) % rowsPerFrameShade == 0)
                    yield return null;
            }

            var hdTex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "Eldara_WorldMap_HD_384",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            hdTex.SetPixels(colors);
            hdTex.Apply(false, false);

            if (cachedSampleMapTex != null && cachedSampleMapTex != hdTex)
            {
                Object.Destroy(cachedSampleMapTex);
            }
            cachedSampleMapTex = hdTex;
            sampleMapFullReady = true;
            onReady?.Invoke(cachedSampleMapTex);
        }

        private static Color ShadeSampleWorldPixel(
            float wx, float wz, int px, int py, int res, float[] heights, float cellWorldSize)
        {
            float h = heights[py * res + px];

            // 1. Samudra Barat — gradasi terumbu toska -> biru samudra dalam + garis buih pantai lembut
            float oceanZWin = SmoothMinecraftWorldGenerator.GetOceanZWindow(wz);
            float coastX    = SmoothMinecraftWorldGenerator.GetOceanCoastlineX(wz);
            if (oceanZWin > 0.14f && wx <= coastX + 24f && h < SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.10f)
            {
                float depth = Mathf.Max(0f, SmoothMinecraftWorldGenerator.OceanSeaLevel - h);
                Color foamCol    = new Color(0.68f, 0.90f, 0.93f, 1f);
                Color shallowCol = new Color(0.16f, 0.58f, 0.68f, 1f);
                Color midSeaCol  = new Color(0.09f, 0.36f, 0.56f, 1f);
                Color deepSeaCol = new Color(0.05f, 0.19f, 0.37f, 1f);

                Color wCol;
                if (depth < 0.55f)
                    wCol = Color.Lerp(foamCol, shallowCol, Smooth01(depth / 0.55f));
                else if (depth < 4.8f)
                    wCol = Color.Lerp(shallowCol, midSeaCol, Smooth01((depth - 0.55f) / 4.25f));
                else
                    wCol = Color.Lerp(midSeaCol, deepSeaCol, Smooth01((depth - 4.8f) / 8.2f));

                // Gelombang halus kartografi bahari + kisi lembut
                float wave = Mathf.Sin(wx * 0.045f + wz * 0.025f) * 0.022f;
                wCol.r = Mathf.Clamp01(wCol.r + wave);
                wCol.g = Mathf.Clamp01(wCol.g + wave);
                wCol.b = Mathf.Clamp01(wCol.b + wave * 1.15f);
                return ApplySubtleMapGrid(wCol, wx, wz, cellWorldSize, 0.06f);
            }

            // 2. Danau Desa Eldara (-62, 0) + Jembatan Barat
            float vLakeD = SmoothMinecraftWorldGenerator.SampleVillageLakeNormDist(wx, wz);
            if (vLakeD <= 1.04f)
            {
                if (Mathf.Abs(wz) < 3.4f)
                    return new Color(0.68f, 0.54f, 0.37f, 1f);

                float edgeT = Smooth01((1.04f - vLakeD) / 0.30f);
                Color rimWater = new Color(0.32f, 0.72f, 0.78f, 1f);
                Color deepLake = new Color(0.10f, 0.40f, 0.58f, 1f);
                return Color.Lerp(rimWater, deepLake, edgeT);
            }

            // 3. 5 Danau Alami & Oasis
            var lakes = SmoothMinecraftWorldGenerator.NaturalLakes;
            for (int i = 0; i < lakes.Length; i++)
            {
                float dx = wx - lakes[i].centerXZ.x;
                float dz = wz - lakes[i].centerXZ.y;
                float d2 = dx * dx + dz * dz;
                float r  = lakes[i].radius * 0.94f;
                if (d2 <= r * r)
                {
                    float t = Smooth01(1f - Mathf.Sqrt(d2) / r);
                    bool isGoblinSwamp = lakes[i].name.Contains("Goblin");
                    Color shoreW = isGoblinSwamp ? new Color(0.24f, 0.56f, 0.34f, 1f) : new Color(0.28f, 0.74f, 0.76f, 1f);
                    Color deepW  = isGoblinSwamp ? new Color(0.08f, 0.24f, 0.16f, 1f) : new Color(0.09f, 0.42f, 0.58f, 1f);
                    return Color.Lerp(shoreW, deepW, Mathf.Pow(t, 0.78f));
                }
            }

            // 4. Kolam Teratai Jungle Sanctuary (350, 318)
            {
                float jdx = wx - 350f;
                float jdz = wz - 318f;
                if (jdx * jdx + jdz * jdz < 14f * 14f)
                    return new Color(0.17f, 0.58f, 0.62f, 1f);
            }

            // 5. Warna Bioma 100% HALUS ORGANIK (tanpa garis lurus patah antar bioma!)
            Color baseCol = SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(wx, wz, h, out _, out _);

            float warp = (Mathf.PerlinNoise(9100f + wx * 0.005f, 9400f + wz * 0.005f) - 0.5f) * 56f;
            float bwx = wx + warp;
            float bwz = wz - warp * 0.7f;

            float jWestMap = Mathf.Lerp(2f, -142f, Smooth01((bwz - 95f) / 150f));
            float wJungle = Smooth01((bwx - jWestMap) / 96f) * Smooth01((bwz + 108f) / 98f);
            float wDesert = Smooth01((bwx - 8f) / 92f) * (1f - Smooth01((bwz + 98f) / 92f));
            float wGoblin = Smooth01((-bwz - 435f) / 76f) * (1f - wDesert);
            float wPale   = Smooth01((-bwz - 55f) / 98f) * (1f - wDesert) * (1f - wGoblin) * (1f - wJungle);
            float wOcean  = Smooth01((coastX + 58f - wx) / 68f) * oceanZWin;
            float wCherry = Mathf.Max(Smooth01((bwz - 55f) / 98f), Smooth01((-bwx - 85f) / 98f)) * (1f - wJungle) * (1f - wOcean * 0.92f);

            // Perkaya karakter warna kartografi secara halus mengikuti bobot bioma
            float treeNoise = Mathf.PerlinNoise(4300f + wx * 0.032f, 5700f + wz * 0.032f);
            if (wJungle > 0.001f)
            {
                Color canopyLush = Color.Lerp(new Color(0.18f, 0.48f, 0.21f, 1f), new Color(0.28f, 0.62f, 0.27f, 1f), treeNoise);
                baseCol = Color.Lerp(baseCol, canopyLush, wJungle * 0.56f);
            }
            if (wCherry > 0.001f)
            {
                Color sakuraCanopy = Color.Lerp(new Color(0.56f, 0.74f, 0.48f, 1f), new Color(0.90f, 0.62f, 0.76f, 1f), SmoothRange(0.28f, 0.76f, treeNoise));
                baseCol = Color.Lerp(baseCol, sakuraCanopy, wCherry * 0.45f);
            }
            if (wDesert > 0.001f)
            {
                Color duneGold = Color.Lerp(new Color(0.84f, 0.71f, 0.44f, 1f), new Color(0.93f, 0.81f, 0.52f, 1f), treeNoise);
                baseCol = Color.Lerp(baseCol, duneGold, wDesert * 0.34f);
            }
            if (wPale > 0.001f)
            {
                Color paleMist = Color.Lerp(new Color(0.38f, 0.43f, 0.46f, 1f), new Color(0.54f, 0.58f, 0.60f, 1f), treeNoise);
                baseCol = Color.Lerp(baseCol, paleMist, wPale * 0.48f);
            }
            if (wGoblin > 0.001f)
            {
                Color goblinDark = Color.Lerp(new Color(0.14f, 0.25f, 0.16f, 1f), new Color(0.24f, 0.36f, 0.20f, 1f), treeNoise);
                baseCol = Color.Lerp(baseCol, goblinDark, wGoblin * 0.65f);
            }

            // 6. Sobel 3x3 Hillshading lembut (menghilangkan bayangan kasar kotak di sekitar dataran rata!)
            int xl = px > 0 ? px - 1 : px;
            int xr = px < res - 1 ? px + 1 : px;
            int yd = py > 0 ? py - 1 : py;
            int yu = py < res - 1 ? py + 1 : py;

            float hTL = heights[yu * res + xl], hT = heights[yu * res + px], hTR = heights[yu * res + xr];
            float hL  = heights[py * res + xl],                              hR  = heights[py * res + xr];
            float hBL = heights[yd * res + xl], hB = heights[yd * res + px], hBR = heights[yd * res + xr];

            float dHdX = ((hTR + 2f * hR + hBR) - (hTL + 2f * hL + hBL)) / (8f * cellWorldSize);
            float dHdZ = ((hTL + 2f * hT + hTR) - (hBL + 2f * hB + hBR)) / (8f * cellWorldSize);

            // Redam gradien tebing agar tidak membentuk garis bingkai gelap di batas dataran sanctuary
            dHdX = Mathf.Clamp(dHdX, -0.45f, 0.45f);
            dHdZ = Mathf.Clamp(dHdZ, -0.45f, 0.45f);

            Vector3 nrm = new Vector3(-dHdX * 1.15f, 1f, -dHdZ * 1.15f).normalized;
            Vector3 sun = new Vector3(-0.56f, 0.72f, 0.42f).normalized;
            float ndl = Vector3.Dot(nrm, sun);
            float shade = Mathf.Lerp(0.80f, 1.14f, Smooth01((ndl + 0.15f) / 1.05f));

            // Puncak tinggi lembut
            if (h > 24f)
            {
                float peakT = Smooth01((h - 24f) / 28f);
                Color ridgeTint = wDesert > 0.5f
                    ? new Color(0.96f, 0.87f, 0.66f, 1f)
                    : new Color(0.76f, 0.79f, 0.77f, 1f);
                baseCol = Color.Lerp(baseCol, ridgeTint, peakT * 0.28f);
            }

            Color col = new Color(
                Mathf.Clamp01(baseCol.r * shade),
                Mathf.Clamp01(baseCol.g * shade),
                Mathf.Clamp01(baseCol.b * shade),
                1f);

            // 7. Garis Kontur Elevasi Halus setiap 10 meter
            if (h > 2.5f)
            {
                float mod = Mathf.Repeat(h, 10f);
                if (mod < 0.35f || mod > 9.65f)
                {
                    col = Color.Lerp(col, new Color(0.10f, 0.13f, 0.11f, 1f), 0.10f);
                }
            }

            // 8. Jalan Raya Utama & Alun-Alun Desa Eldara
            float maxAbs = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));
            bool onEastWestRoad   = Mathf.Abs(wz) < 4.5f && wx > coastX + 26f && wx < 425f;
            bool onNorthSouthRoad = Mathf.Abs(wx) < 4.5f && wz > -420f && wz < 420f;
            bool inPlaza          = (wx * wx + (wz + 2f) * (wz + 2f)) < 16f * 16f;
            if (inPlaza || (maxAbs < 435f && (onEastWestRoad || onNorthSouthRoad)))
            {
                Color roadCol = inPlaza ? new Color(0.84f, 0.78f, 0.64f, 1f) : new Color(0.76f, 0.69f, 0.55f, 1f);
                col = Color.Lerp(col, roadCol, 0.70f);
            }

            return ApplySubtleMapGrid(col, wx, wz, cellWorldSize, 0.055f);
        }

        private static Color ApplySubtleMapGrid(Color col, float wx, float wz, float cellWorldSize, float strength)
        {
            const float gridStep = 200f;
            float gx = Mathf.Abs(Mathf.Repeat(wx + gridStep * 0.5f, gridStep) - gridStep * 0.5f);
            float gz = Mathf.Abs(Mathf.Repeat(wz + gridStep * 0.5f, gridStep) - gridStep * 0.5f);
            float lineHalf = Mathf.Max(1.6f, cellWorldSize * 0.42f);
            if (gx < lineHalf || gz < lineHalf)
            {
                return Color.Lerp(col, new Color(0.95f, 0.92f, 0.80f, 1f), strength);
            }
            return col;
        }

        public static Texture2D CreateSecondarySceneMapTexture(string sceneName)
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Eldara_SecondaryMap_" + sceneName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            bool isOcean = sceneName.IndexOf("Ocean", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isSwamp = sceneName.IndexOf("Swamp", System.StringComparison.OrdinalIgnoreCase) >= 0;

            Color cA = isOcean ? new Color(0.07f, 0.28f, 0.46f, 1f)
                     : isSwamp ? new Color(0.13f, 0.22f, 0.18f, 1f)
                               : new Color(0.20f, 0.28f, 0.22f, 1f);
            Color cB = isOcean ? new Color(0.14f, 0.50f, 0.65f, 1f)
                     : isSwamp ? new Color(0.22f, 0.34f, 0.25f, 1f)
                               : new Color(0.32f, 0.42f, 0.30f, 1f);
            Color gridCol = new Color(0.90f, 0.84f, 0.64f, 1f);

            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = y / (float)S;
                for (int x = 0; x < S; x++)
                {
                    float nx = x / (float)S;
                    float n1 = Mathf.PerlinNoise(nx * 5.5f + 11.2f, ny * 5.5f + 7.4f);
                    float n2 = Mathf.PerlinNoise(nx * 14f + 3.1f, ny * 14f + 19.7f);
                    float t = n1 * 0.68f + n2 * 0.32f;
                    Color col = Color.Lerp(cA, cB, t);

                    float contour = Mathf.Repeat(t * 7f, 1f);
                    if (contour < 0.05f) col = Color.Lerp(col, Color.black, 0.14f);

                    if (x % 32 == 0 || y % 32 == 0)
                        col = Color.Lerp(col, gridCol, 0.10f);

                    px[y * S + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  SPRITE IKON PETA HD ANTI-ALIASED (64x64 / 96x96)
        // ═══════════════════════════════════════════════════════════════════════
        public static Sprite GetPlayerArrowSprite()
        {
            if (cachedPlayerArrowSprite != null) return cachedPlayerArrowSprite;
            const int S = 64;
            var tex = NewTex(S);
            var px = new Color[S * S];
            float half = S * 0.5f;

            Vector2 tip   = new Vector2(0f,  23f);
            Vector2 left  = new Vector2(-16.5f, -18f);
            Vector2 notch = new Vector2(0f,  -8.5f);
            Vector2 right = new Vector2(16.5f, -18f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float d1 = SdTriangle(p, tip, left, notch);
                    float d2 = SdTriangle(p, tip, notch, right);
                    float d  = Mathf.Min(d1, d2);

                    float outer = Mathf.Clamp01(0.85f - (d - 2.8f));
                    if (outer <= 0.001f) { px[y * S + x] = Color.clear; continue; }

                    float inner = Mathf.Clamp01(0.85f - d);
                    Color border = new Color(0.05f, 0.07f, 0.12f, 0.98f);
                    Color fill   = p.x < 0f
                        ? new Color(1.00f, 0.95f, 0.72f, 1f)
                        : new Color(0.98f, 0.77f, 0.26f, 1f);

                    Color c = Color.Lerp(border, fill, inner);
                    c.a *= outer;
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedPlayerArrowSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return cachedPlayerArrowSprite;
        }

        /// <summary>
        /// Kerucut pandang (FOV radar wedge) transparan lembut menghadap ke atas (+Y).
        /// </summary>
        public static Sprite GetVisionConeSprite()
        {
            if (cachedVisionConeSprite != null) return cachedVisionConeSprite;
            const int S = 96;
            var tex = NewTex(S);
            var px = new Color[S * S];
            float half = S * 0.5f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float r = p.magnitude;
                    if (p.y <= 0f || r < 4f || r > half - 2f)
                    {
                        px[y * S + x] = Color.clear;
                        continue;
                    }

                    // Menggunakan SmoothRange (GLSL-style) agar gradasi sudut & jarak benar-benar halus [0..1]
                    float ang = Mathf.Abs(Mathf.Atan2(p.x, p.y)) * Mathf.Rad2Deg;
                    float angFade = 1f - SmoothRange(20f, 36f, ang);
                    float radFade = (1f - SmoothRange(10f, half - 3f, r)) * SmoothRange(4f, 12f, r);
                    float a = Mathf.Clamp01(angFade * radFade) * 0.34f;
                    px[y * S + x] = new Color(1.00f, 0.90f, 0.52f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedVisionConeSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return cachedVisionConeSprite;
        }

        public static Sprite GetNorthArrowSprite()
        {
            if (cachedNorthArrowSprite != null) return cachedNorthArrowSprite;
            const int S = 48;
            var tex = NewTex(S);
            var px = new Color[S * S];
            float half = S * 0.5f;

            Vector2 top = new Vector2(0f, 18f);
            Vector2 bl  = new Vector2(-12f, -14f);
            Vector2 br  = new Vector2( 12f, -14f);
            Vector2 mid = new Vector2(0f, -6f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float d = Mathf.Min(SdTriangle(p, top, bl, mid), SdTriangle(p, top, mid, br));
                    float cov = Mathf.Clamp01(0.8f - d);
                    if (cov <= 0.001f) { px[y * S + x] = Color.clear; continue; }
                    Color c = p.x < 0f ? new Color(1.00f, 0.44f, 0.38f, 1f) : new Color(0.92f, 0.28f, 0.24f, 1f);
                    c.a *= cov;
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedNorthArrowSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return cachedNorthArrowSprite;
        }

        public static Sprite GetWaypointPinSprite()
        {
            if (cachedWaypointPinSprite != null) return cachedWaypointPinSprite;
            const int S = 64;
            var tex = NewTex(S);
            var px = new Color[S * S];
            float half = S * 0.5f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float dHead = (p - new Vector2(0f, 9f)).magnitude - 15.5f;
                    float dTail = SdTriangle(p, new Vector2(-13.5f, 3f), new Vector2(13.5f, 3f), new Vector2(0f, -24f));
                    float dPin  = Mathf.Min(dHead, dTail);

                    float outer = Mathf.Clamp01(0.8f - (dPin - 2.6f));
                    if (outer <= 0.001f) { px[y * S + x] = Color.clear; continue; }

                    float inner = Mathf.Clamp01(0.8f - dPin);
                    float hole  = Mathf.Clamp01(0.8f - ((p - new Vector2(0f, 9f)).magnitude - 6.0f));

                    Color border = new Color(0.10f, 0.06f, 0.04f, 0.96f);
                    Color body   = Color.Lerp(new Color(0.96f, 0.30f, 0.24f, 1f), new Color(1.00f, 0.72f, 0.24f, 1f), Mathf.Clamp01((p.y + 18f) / 38f));
                    Color c = Color.Lerp(border, body, inner);
                    c = Color.Lerp(c, new Color(1.00f, 0.97f, 0.88f, 1f), hole);
                    c.a *= outer;
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedWaypointPinSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.14f), 100f);
            return cachedWaypointPinSprite;
        }

        public static Sprite GetMarkerDotSprite()
        {
            if (cachedMarkerDotSprite != null) return cachedMarkerDotSprite;
            const int S = 48;
            var tex = NewTex(S);
            var px = new Color[S * S];
            float half = S * 0.5f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float r = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                    float outer = Mathf.Clamp01(0.8f - (r - 19f));
                    if (outer <= 0.001f) { px[y * S + x] = Color.clear; continue; }

                    float ring  = Mathf.Clamp01(0.8f - (r - 14.5f));
                    float gloss = Mathf.Clamp01(0.8f - (new Vector2(x + 0.5f - half + 4.5f, y + 0.5f - half - 4.5f).magnitude - 5f));

                    Color border = new Color(0.06f, 0.08f, 0.13f, 0.95f);
                    Color c = Color.Lerp(border, Color.white, ring);
                    c = Color.Lerp(c, new Color(1f, 1f, 1f, 1f), gloss * 0.35f);
                    c.a *= outer;
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedMarkerDotSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return cachedMarkerDotSprite;
        }

        public static Sprite GetPortalRingSprite()
        {
            if (cachedPortalRingSprite != null) return cachedPortalRingSprite;
            const int S = 48;
            var tex = NewTex(S);
            var px = new Color[S * S];
            float half = S * 0.5f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float r = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                    float outer = Mathf.Clamp01(0.8f - (r - 20f));
                    if (outer <= 0.001f) { px[y * S + x] = Color.clear; continue; }

                    float core  = Mathf.Clamp01(0.8f - (r - 9f));
                    float ring  = Mathf.Clamp01(0.8f - (Mathf.Abs(r - 14.5f) - 2.6f));
                    Color bg    = new Color(0.14f, 0.06f, 0.24f, 0.92f);
                    Color ringC = new Color(0.76f, 0.45f, 1.00f, 1f);
                    Color coreC = new Color(0.52f, 0.95f, 1.00f, 1f);
                    Color c = Color.Lerp(bg, ringC, ring);
                    c = Color.Lerp(c, coreC, core);
                    c.a *= outer;
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedPortalRingSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return cachedPortalRingSprite;
        }

        public static Sprite GetStarMarkerSprite()
        {
            if (cachedStarMarkerSprite != null) return cachedStarMarkerSprite;
            const int S = 56;
            var tex = NewTex(S);
            var px = new Color[S * S];
            float half = S * 0.5f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float dDiamond = (Mathf.Abs(p.x) + Mathf.Abs(p.y)) - 19f;
                    float dCircle  = p.magnitude - 13.5f;
                    float d = Mathf.Min(dDiamond, dCircle);

                    float outer = Mathf.Clamp01(0.8f - (d - 2.5f));
                    if (outer <= 0.001f) { px[y * S + x] = Color.clear; continue; }

                    float inner = Mathf.Clamp01(0.8f - d);
                    float dot   = Mathf.Clamp01(0.8f - (p.magnitude - 5.2f));
                    Color c = Color.Lerp(new Color(0.08f, 0.09f, 0.14f, 0.95f), Color.white, inner);
                    c = Color.Lerp(c, new Color(0.10f, 0.12f, 0.18f, 0.55f), dot * 0.35f);
                    c.a *= outer;
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedStarMarkerSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return cachedStarMarkerSprite;
        }

        private static Texture2D NewTex(int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private static float SdTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(1e-5f, Vector2.Dot(e0, e0)));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(1e-5f, Vector2.Dot(e1, e1)));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(1e-5f, Vector2.Dot(e2, e2)));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(new Vector2(pq0.sqrMagnitude, s * (v0.x * e0.y - v0.y * e0.x)),
                            new Vector2(pq1.sqrMagnitude, s * (v1.x * e1.y - v1.y * e1.x))),
                            new Vector2(pq2.sqrMagnitude, s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }
    }
}
