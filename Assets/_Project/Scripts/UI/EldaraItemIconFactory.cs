using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Generator ikon item 128x128 & sprite UI membulat (anti-aliased SDF, 100% halus tidak kotak-kotak)
/// untuk Hotbar RPG, XP Bar, dan Tas Petualang Desa Eldara.
/// Seluruh sprite di-cache otomatis di memori tanpa memerlukan asset gambar eksternal.
/// </summary>
public static class EldaraItemIconFactory
{
    private static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Sprite> uiSpriteCache = new Dictionary<string, Sprite>();

    private static TMP_FontAsset cachedTmpFont;
    private static Material cachedShadowMat;
    private static Material cachedOutlineMat;

    /// <summary>Font SDF TextMeshPro tajam (vector anti-aliased di segala resolusi & skala Game View).</summary>
    public static TMP_FontAsset GetCrispFont()
    {
        if (cachedTmpFont != null) return cachedTmpFont;
        cachedTmpFont = TMP_Settings.defaultFontAsset;
        if (cachedTmpFont == null)
            cachedTmpFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        return cachedTmpFont;
    }

    /// <summary>Material preset SDF Drop Shadow bawaan TMP agar bayangan huruf tetap tajam tanpa buram.</summary>
    public static Material GetCrispShadowMaterial()
    {
        if (cachedShadowMat != null) return cachedShadowMat;
        cachedShadowMat = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Drop Shadow");
        return cachedShadowMat;
    }

    /// <summary>Material preset SDF Outline bawaan TMP untuk angka Level & jumlah stack Hotbar/Tas.</summary>
    public static Material GetCrispOutlineMaterial()
    {
        if (cachedOutlineMat != null) return cachedOutlineMat;
        cachedOutlineMat = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
        return cachedOutlineMat;
    }

    /// <summary>Helper cepat menerapkan font SDF tajam + material shadow/outline ke TextMeshProUGUI.</summary>
    public static void ApplyCrispStyle(TextMeshProUGUI tmp, bool useShadow = true, bool useOutline = false)
    {
        if (tmp == null) return;
        var font = GetCrispFont();
        if (font != null) tmp.font = font;
        if (useOutline)
        {
            var mat = GetCrispOutlineMaterial();
            if (mat != null) tmp.fontSharedMaterial = mat;
        }
        else if (useShadow)
        {
            var mat = GetCrispShadowMaterial();
            if (mat != null) tmp.fontSharedMaterial = mat;
        }
        tmp.extraPadding = true;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  1. SPRITE UI MEMBULAT (9-SLICE ROUNDED GLASS / CAPSULE / FRAME)
    // ─────────────────────────────────────────────────────────────────────────
    public static Sprite GetRoundedPanelSprite(int radiusPx = 18, bool withTopGloss = true, bool withBorder = true, Color? borderCol = null)
    {
        Color bCol = borderCol ?? new Color(0.92f, 0.78f, 0.44f, 0.75f);
        string key = $"Panel_{radiusPx}_{withTopGloss}_{withBorder}_{ColorUtility.ToHtmlStringRGBA(bCol)}";
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int size = 96;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        float half = size * 0.5f;
        float r = Mathf.Clamp(radiusPx, 4f, half - 4f);
        float borderW = withBorder ? 2.4f : 0f;

        for (int y = 0; y < size; y++)
        {
            float fy = (y + 0.5f) / size; // 0 bawah .. 1 atas
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                float d = SdRoundBox(p, new Vector2(half - 1.5f, half - 1.5f), r);
                float alpha = SmoothStep(1.0f, -1.0f, d);
                if (alpha <= 0.001f)
                {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                // Gradien halus kaca gelap elegan (terang lembut di atas, pekat di bawah)
                float vGrad = Mathf.Lerp(0.84f, 1.08f, fy);
                Color col = new Color(vGrad, vGrad, vGrad, alpha);

                if (withTopGloss && fy > 0.56f)
                {
                    float g = Mathf.Clamp01((fy - 0.56f) / 0.44f);
                    col.r = Mathf.Clamp01(col.r + g * 0.14f);
                    col.g = Mathf.Clamp01(col.g + g * 0.14f);
                    col.b = Mathf.Clamp01(col.b + g * 0.16f);
                }

                if (withBorder)
                {
                    float bMask = SmoothStep(-borderW - 0.8f, -borderW + 0.8f, d);
                    col = Color.Lerp(col, new Color(bCol.r, bCol.g, bCol.b, bCol.a * alpha), bMask * bCol.a);
                    col.a = alpha;
                }

                px[y * size + x] = col;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        int b = Mathf.Clamp(radiusPx + 4, 8, size / 2 - 4);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        uiSpriteCache[key] = sp;
        return sp;
    }

    public static Sprite GetSelectionFrameSprite(int radiusPx = 15)
    {
        string key = $"SelFrame_{radiusPx}";
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int size = 96;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        float half = size * 0.5f;
        float r = Mathf.Clamp(radiusPx, 6f, half - 4f);
        Color outerGold = new Color(1.00f, 0.91f, 0.62f, 1f);
        Color innerIvory = new Color(1.00f, 0.99f, 0.92f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                float d = SdRoundBox(p, new Vector2(half - 3.5f, half - 3.5f), r);

                // Cahaya halo lembut di tepi luar + bingkai ganda mengkilap
                float halo = SmoothStep(4.5f, -0.5f, d) * SmoothStep(-6.0f, 0.0f, d) * 0.42f;
                float ringOuter = SmoothStep(1.2f, -0.5f, Mathf.Abs(d + 1.8f) - 1.8f);
                float ringInner = SmoothStep(0.9f, -0.4f, Mathf.Abs(d + 4.4f) - 0.75f);

                Color c = new Color(outerGold.r, outerGold.g, outerGold.b, halo);
                if (ringOuter > 0.001f)
                    c = BlendOver(c, new Color(outerGold.r, outerGold.g, outerGold.b, ringOuter));
                if (ringInner > 0.001f)
                    c = BlendOver(c, new Color(innerIvory.r, innerIvory.g, innerIvory.b, ringInner * 0.92f));

                px[y * size + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        int b = Mathf.Clamp(radiusPx + 6, 12, size / 2 - 4);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        uiSpriteCache[key] = sp;
        return sp;
    }

    public static Sprite GetCapsuleSprite()
    {
        const string key = "CapsuleSmooth";
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int w = 96;
        const int h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];

        float hw = w * 0.5f;
        float hh = h * 0.5f;
        float r = hh - 1.5f;

        for (int y = 0; y < h; y++)
        {
            float fy = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - hw, y + 0.5f - hh);
                float d = SdRoundBox(p, new Vector2(hw - 1.5f, hh - 1.5f), r);
                float a = SmoothStep(1.0f, -1.0f, d);
                if (a <= 0.001f)
                {
                    px[y * w + x] = Color.clear;
                    continue;
                }
                float sheen = Mathf.Lerp(0.82f, 1.15f, fy) + (fy > 0.58f ? (fy - 0.58f) * 0.42f : 0f);
                sheen = Mathf.Clamp01(sheen);
                px[y * w + x] = new Color(sheen, sheen, sheen, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(15, 10, 15, 10));
        uiSpriteCache[key] = sp;
        return sp;
    }

    public static Sprite GetCircleSprite()
    {
        const string key = "SoftCircle";
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int s = 48;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[s * s];
        float h = s * 0.5f;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(h, h)) - (h - 2f);
                float a = SmoothStep(1.2f, -1.0f, d);
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        uiSpriteCache[key] = sp;
        return sp;
    }

    /// <summary>Kapsul halus anti-aliased murni putih (untuk pil toggle, slider track, tombol pil modern).</summary>
    public static Sprite GetFlatCapsuleSprite()
    {
        const string key = "FlatCapsuleSmooth";
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int w = 96;
        const int h = 44;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];

        float hw = w * 0.5f;
        float hh = h * 0.5f;
        float r = hh - 1.5f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - hw, y + 0.5f - hh);
                float d = SdRoundBox(p, new Vector2(hw - 1.5f, hh - 1.5f), r);
                float a = SmoothStep(1.0f, -1.0f, d);
                px[y * w + x] = a <= 0.001f ? Color.clear : new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22, 12, 22, 12));
        uiSpriteCache[key] = sp;
        return sp;
    }

    /// <summary>Panel 9-slice dengan sudut membulat selektif (topLeft, topRight, bottomLeft, bottomRight).</summary>
    public static Sprite GetSelectiveRoundedSprite(int radiusPx, bool roundTL, bool roundTR, bool roundBL, bool roundBR)
    {
        string key = $"SelRound_{radiusPx}_{roundTL}_{roundTR}_{roundBL}_{roundBR}";
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int size = 96;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        float half = size * 0.5f;
        float r = Mathf.Clamp(radiusPx, 4f, half - 6f);
        float bw = half - 1.0f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                bool isTop = p.y >= 0f;
                bool isRight = p.x >= 0f;
                float cornerR = isTop
                    ? (isRight ? (roundTR ? r : 0.5f) : (roundTL ? r : 0.5f))
                    : (isRight ? (roundBR ? r : 0.5f) : (roundBL ? r : 0.5f));

                float d = SdRoundBox(p, new Vector2(bw, bw), cornerR);
                float a = SmoothStep(1.0f, -1.0f, d);
                px[y * size + x] = a <= 0.001f ? Color.clear : new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        int b = Mathf.Clamp(radiusPx + 4, 8, size / 2 - 4);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        uiSpriteCache[key] = sp;
        return sp;
    }

    /// <summary>Ikon vektor anti-aliased 64x64 untuk sidebar & header panel Pengaturan modern.</summary>
    public static Sprite GetSettingsCategoryIcon(string iconKey)
    {
        string key = "SetIcon_" + (iconKey ?? "all").ToLowerInvariant();
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] buf = new Color[s * s];

        Color white = Color.white;
        Color softWhite = new Color(0.86f, 0.90f, 0.96f, 1f);
        Color darkInk = new Color(0.18f, 0.21f, 0.26f, 1f);

        switch ((iconKey ?? "all").ToLowerInvariant())
        {
            case "back":
                PaintShadedCapsule(buf, s, new Vector2(0.22f, 0.52f), new Vector2(-0.28f, 0.0f), 0.11f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(-0.28f, 0.0f), new Vector2(0.22f, -0.52f), 0.11f, white, softWhite);
                break;

            case "camera":
                // Ikon Mouse / Kontrol Kamera membulat elegan
                PaintShadedRoundBox(buf, s, new Vector2(0f, -0.02f), new Vector2(0.46f, 0.68f), 0.36f, 0f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(0f, 0.38f), new Vector2(0f, 0.14f), 0.075f, darkInk, darkInk);
                PaintShadedCapsule(buf, s, new Vector2(-0.36f, 0.04f), new Vector2(0.36f, 0.04f), 0.04f, darkInk, darkInk);
                break;

            case "video":
                // Ikon Monitor / Grafis halus
                PaintShadedRoundBox(buf, s, new Vector2(0f, 0.14f), new Vector2(0.68f, 0.46f), 0.14f, 0f, white, softWhite);
                PaintShadedRoundBox(buf, s, new Vector2(0f, 0.14f), new Vector2(0.50f, 0.30f), 0.07f, 0f, darkInk, darkInk);
                PaintShadedCapsule(buf, s, new Vector2(0f, -0.32f), new Vector2(0f, -0.56f), 0.09f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(-0.32f, -0.58f), new Vector2(0.32f, -0.58f), 0.08f, white, softWhite);
                break;

            case "hud":
                // Ikon Kompas / HUD membulat
                PaintShadedCircle(buf, s, Vector2.zero, 0.68f, white, softWhite);
                PaintShadedCircle(buf, s, Vector2.zero, 0.48f, darkInk, darkInk);
                PaintShadedCapsule(buf, s, new Vector2(-0.22f, -0.22f), new Vector2(0.26f, 0.26f), 0.11f, white, softWhite);
                PaintShadedCircle(buf, s, Vector2.zero, 0.11f, darkInk, darkInk);
                break;

            case "audio":
                // Ikon Speaker + gelombang suara melengkung halus
                PaintShadedRoundBox(buf, s, new Vector2(-0.44f, 0f), new Vector2(0.18f, 0.22f), 0.07f, 0f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(-0.32f, 0.16f), new Vector2(0.02f, 0.44f), 0.11f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(-0.32f, -0.16f), new Vector2(0.02f, -0.44f), 0.11f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(0.02f, 0.42f), new Vector2(0.02f, -0.42f), 0.10f, white, softWhite);
                PaintCurvedArc(buf, s, new Vector2(0.26f, 0.28f), new Vector2(0.46f, 0f), new Vector2(0.26f, -0.28f), 0.07f, white, softWhite);
                PaintCurvedArc(buf, s, new Vector2(0.46f, 0.48f), new Vector2(0.76f, 0f), new Vector2(0.46f, -0.48f), 0.07f, white, softWhite);
                break;

            case "storage":
                // Ikon Folder / Penyimpanan lokal membulat halus
                PaintShadedRoundBox(buf, s, new Vector2(-0.24f, 0.36f), new Vector2(0.32f, 0.16f), 0.08f, 0f, white, softWhite);
                PaintShadedRoundBox(buf, s, new Vector2(0f, -0.06f), new Vector2(0.66f, 0.48f), 0.14f, 0f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(-0.34f, -0.06f), new Vector2(0.34f, -0.06f), 0.065f, darkInk, darkInk);
                PaintShadedCircle(buf, s, new Vector2(0.34f, -0.28f), 0.085f, darkInk, darkInk);
                break;

            default: // "all" — 3 garis equalizer slider modern
                PaintShadedCapsule(buf, s, new Vector2(-0.56f, 0.40f), new Vector2(0.56f, 0.40f), 0.08f, white, softWhite);
                PaintShadedCircle(buf, s, new Vector2(-0.20f, 0.40f), 0.16f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(-0.56f, 0.00f), new Vector2(0.56f, 0.00f), 0.08f, white, softWhite);
                PaintShadedCircle(buf, s, new Vector2(0.24f, 0.00f), 0.16f, white, softWhite);
                PaintShadedCapsule(buf, s, new Vector2(-0.56f, -0.40f), new Vector2(0.56f, -0.40f), 0.08f, white, softWhite);
                PaintShadedCircle(buf, s, new Vector2(-0.08f, -0.40f), 0.16f, white, softWhite);
                break;
        }

        tex.SetPixels(buf);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        uiSpriteCache[key] = sp;
        return sp;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  1B. IKON STATUS HUD REALISTIS (128x128 HATI RUBI & PAHA PANGGANG HUNGER)
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Ikon Hati HP 128x128 anti-aliased berkilau (state: 0 = Kosong, 1 = Setengah, 2 = Penuh).
    /// </summary>
    public static Sprite GetHeartIcon(int state)
    {
        int clamped = Mathf.Clamp(state, 0, 2);
        string key = "HudHeart_" + clamped;
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int s = 128;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] buf = new Color[s * s];

        float aa = 2.6f / s;
        const float outlineW = 0.088f;

        Color rimCol      = new Color(0.12f, 0.03f, 0.05f, 0.96f);
        Color emptyTop    = new Color(0.20f, 0.14f, 0.17f, 0.80f);
        Color emptyBot    = new Color(0.09f, 0.06f, 0.08f, 0.84f);
        Color rubyLight   = new Color(1.00f, 0.30f, 0.36f, 1.00f);
        Color rubyMid     = new Color(0.86f, 0.10f, 0.18f, 1.00f);
        Color rubyDark    = new Color(0.50f, 0.04f, 0.09f, 1.00f);
        Color specCol     = new Color(1.00f, 0.86f, 0.90f, 0.86f);

        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;

                // Bayangan lembut di bawah hati
                float dShadow = SdHeartNormalized(new Vector2(nx, ny + 0.08f));
                Color c = Color.clear;
                if (dShadow < outlineW + 0.10f)
                {
                    float shA = SmoothStep(outlineW + 0.10f, -0.02f, dShadow) * 0.42f;
                    c = new Color(0.02f, 0.01f, 0.02f, shA);
                }

                float d = SdHeartNormalized(new Vector2(nx, ny));
                float outerMask = SmoothStep(outlineW + aa, outlineW - aa, d);
                if (outerMask > 0.001f)
                {
                    c = BlendOver(c, new Color(rimCol.r, rimCol.g, rimCol.b, rimCol.a * outerMask));
                }

                float innerMask = SmoothStep(aa, -aa, d);
                if (innerMask > 0.001f)
                {
                    // Kiri ke kanan: penuh jika state==2, separuh kiri jika state==1
                    float fillRatio = clamped == 2 ? 1f : (clamped == 0 ? 0f : SmoothStep(0.018f, -0.018f, nx));

                    // Isi kosong (kaca gelap lembut)
                    float eGrad = Mathf.Clamp01((ny + 0.72f) / 1.44f);
                    Color emptyFill = Color.Lerp(emptyBot, emptyTop, eGrad);
                    float eRim = SmoothStep(-0.09f, -0.01f, d) * 0.20f;
                    emptyFill = new Color(emptyFill.r + eRim, emptyFill.g + eRim * 0.7f, emptyFill.b + eRim * 0.8f, emptyFill.a);

                    // Isi rubi penuh berkilau
                    float gLight = Mathf.Clamp01(0.55f + (-nx * 0.36f + ny * 0.62f));
                    Color fullFill = gLight > 0.55f
                        ? Color.Lerp(rubyMid, rubyLight, (gLight - 0.55f) / 0.45f)
                        : Color.Lerp(rubyDark, rubyMid, gLight / 0.55f);

                    // Kilau pinggir dalam halus (velvet bevel)
                    float innerBevel = SmoothStep(-0.10f, -0.015f, d) * Mathf.Clamp01(ny * 0.8f + 0.5f) * 0.26f;
                    fullFill = new Color(
                        Mathf.Clamp01(fullFill.r + innerBevel),
                        Mathf.Clamp01(fullFill.g + innerBevel * 0.42f),
                        Mathf.Clamp01(fullFill.b + innerBevel * 0.48f),
                        1f);

                    // Sorotan kaca glossy pada cuping kiri atas
                    float sp1 = SdRotatedEllipse(new Vector2(nx, ny) - new Vector2(-0.34f, 0.30f), new Vector2(0.18f, 0.10f), 0.52f);
                    float sp1A = SmoothStep(0.04f, -0.03f, sp1) * 0.82f;
                    float sp2 = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.46f, 0.11f)) - 0.055f;
                    float sp2A = SmoothStep(0.03f, -0.02f, sp2) * 0.55f;
                    float specA = Mathf.Clamp01(sp1A + sp2A);
                    if (specA > 0.001f)
                        fullFill = BlendOver(fullFill, new Color(specCol.r, specCol.g, specCol.b, specCol.a * specA));

                    Color fill = Color.Lerp(emptyFill, fullFill, fillRatio);
                    fill.a *= innerMask;
                    c = BlendOver(c, fill);
                }

                buf[y * s + x] = c;
            }
        }

        tex.SetPixels(buf);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        uiSpriteCache[key] = sp;
        return sp;
    }

    /// <summary>
    /// Ikon Kelaparan (Paha Panggang / Hunger Drumstick) 128x128 anti-aliased realistis
    /// (state: 0 = Kosong, 1 = Setengah kanan terisi, 2 = Penuh).
    /// </summary>
    public static Sprite GetHungerIcon(int state)
    {
        int clamped = Mathf.Clamp(state, 0, 2);
        string key = "HudHunger_" + clamped;
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int s = 128;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] buf = new Color[s * s];

        float aa = 2.6f / s;
        const float outlineW = 0.088f;

        Color rimCol      = new Color(0.11f, 0.05f, 0.03f, 0.96f);
        Color emptyMeat   = new Color(0.17f, 0.13f, 0.11f, 0.80f);
        Color emptyBone   = new Color(0.24f, 0.21f, 0.19f, 0.82f);
        Color meatLight   = new Color(0.95f, 0.58f, 0.24f, 1.00f);
        Color meatMid     = new Color(0.75f, 0.33f, 0.12f, 1.00f);
        Color meatDark    = new Color(0.42f, 0.15f, 0.05f, 1.00f);
        Color boneLight   = new Color(0.97f, 0.94f, 0.88f, 1.00f);
        Color boneDark    = new Color(0.76f, 0.70f, 0.62f, 1.00f);
        Color glazeSpec   = new Color(1.00f, 0.88f, 0.68f, 0.80f);

        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;
                Vector2 p = new Vector2(nx, ny);

                // Bayangan lembut di bawah ikon
                EvaluateDrumstickSdf(p + new Vector2(0f, 0.08f), out float shMeat, out float shBone);
                float dShadow = Mathf.Min(shMeat, shBone);
                Color c = Color.clear;
                if (dShadow < outlineW + 0.10f)
                {
                    float shA = SmoothStep(outlineW + 0.10f, -0.02f, dShadow) * 0.42f;
                    c = new Color(0.02f, 0.01f, 0.01f, shA);
                }

                EvaluateDrumstickSdf(p, out float dMeat, out float dBone);
                float dUnion = Mathf.Min(dMeat, dBone);

                // Garis tepi espresso gelap mengitari daging & tulang
                float outerMask = SmoothStep(outlineW + aa, outlineW - aa, dUnion);
                if (outerMask > 0.001f)
                {
                    c = BlendOver(c, new Color(rimCol.r, rimCol.g, rimCol.b, rimCol.a * outerMask));
                }

                // Bar kelaparan kanan atas mengosong dari kiri ke kanan -> setengah terisi di sisi kanan (nx >= 0)
                float fillRatio = clamped == 2 ? 1f : (clamped == 0 ? 0f : SmoothStep(-0.018f, 0.018f, nx));

                // 1. Tulang gading di kanan bawah
                float boneMask = SmoothStep(aa, -aa, dBone);
                if (boneMask > 0.001f)
                {
                    float bShade = Mathf.Clamp01(0.55f + (-nx * 0.4f + ny * 0.5f));
                    Color fullB = Color.Lerp(boneDark, boneLight, bShade);
                    Color bCol = Color.Lerp(emptyBone, fullB, fillRatio);
                    bCol.a *= boneMask;
                    c = BlendOver(c, bCol);
                }

                // 2. Daging panggang bulat mengilap di kiri atas (menindih pangkal tulang)
                float meatRim = SmoothStep(0.032f + aa, 0.032f - aa, dMeat);
                if (meatRim > 0.001f && dBone < 0.03f)
                {
                    // Garis tipis pemisah pangkal tulang dan daging
                    c = BlendOver(c, new Color(rimCol.r, rimCol.g, rimCol.b, 0.55f * meatRim));
                }

                float meatMask = SmoothStep(aa, -aa, dMeat);
                if (meatMask > 0.001f)
                {
                    float mShade = Mathf.Clamp01(0.52f + (-nx * 0.48f + ny * 0.58f));
                    Color fullM = mShade > 0.55f
                        ? Color.Lerp(meatMid, meatLight, (mShade - 0.55f) / 0.45f)
                        : Color.Lerp(meatDark, meatMid, mShade / 0.55f);

                    // Sorotan saus panggang glossy pada lengkung atas daging
                    float gl = SdRotatedEllipse(p - new Vector2(-0.34f, 0.36f), new Vector2(0.20f, 0.075f), -0.78f);
                    float glA = SmoothStep(0.04f, -0.03f, gl) * 0.72f;
                    if (glA > 0.001f)
                        fullM = BlendOver(fullM, new Color(glazeSpec.r, glazeSpec.g, glazeSpec.b, glazeSpec.a * glA));

                    Color mCol = Color.Lerp(emptyMeat, fullM, fillRatio);
                    mCol.a *= meatMask;
                    c = BlendOver(c, mCol);
                }

                buf[y * s + x] = c;
            }
        }

        tex.SetPixels(buf);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        uiSpriteCache[key] = sp;
        return sp;
    }

    /// <summary>
    /// Ikon fase waktu 128x128 anti-aliased realistis untuk jam RPG (Day = Matahari, Dawn = Fajar, Dusk = Senja, Night = Bulan Sabit & Bintang).
    /// </summary>
    public static Sprite GetTimePhaseIcon(TimePhase phase)
    {
        string key = "HudPhase_" + phase;
        if (uiSpriteCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int s = 128;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] buf = new Color[s * s];

        float aa = 2.8f / s;

        if (phase == TimePhase.Day)
        {
            // Matahari keemasan bercahaya dengan 8 sinar elegan meruncing halus
            Color glowCol = new Color(1.00f, 0.86f, 0.36f, 0.52f);
            Color rayCol  = new Color(1.00f, 0.88f, 0.42f, 0.96f);
            Color sunTop  = new Color(1.00f, 0.97f, 0.72f, 1.00f);
            Color sunMid  = new Color(1.00f, 0.80f, 0.24f, 1.00f);
            Color sunBot  = new Color(0.94f, 0.56f, 0.12f, 1.00f);

            for (int y = 0; y < s; y++)
            {
                float ny = ((y + 0.5f) / s) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = ((x + 0.5f) / s) * 2f - 1f;
                    Vector2 p = new Vector2(nx, ny);
                    float r = p.magnitude;

                    Color c = Color.clear;

                    // Halo cahaya lembut matahari
                    float halo = SmoothStep(0.95f, 0.25f, r);
                    if (halo > 0.001f)
                        c = new Color(glowCol.r, glowCol.g, glowCol.b, glowCol.a * halo * halo);

                    // 8 sinar halus mengelilingi cakram matahari
                    float ang = Mathf.Atan2(ny, nx);
                    float sector = Mathf.Repeat(ang + Mathf.PI / 8f, Mathf.PI / 4f) - Mathf.PI / 8f;
                    float rayLen = 0.86f;
                    float rayHalfAng = Mathf.Lerp(0.16f, 0.015f, Mathf.Clamp01((r - 0.46f) / (rayLen - 0.46f)));
                    if (r > 0.44f && r < rayLen + 0.05f)
                    {
                        float dAng = (Mathf.Abs(sector) - rayHalfAng) * r;
                        float dTip = r - rayLen;
                        float dRay = Mathf.Max(dAng, dTip);
                        float rayMask = SmoothStep(aa * 1.4f, -aa * 1.4f, dRay) * SmoothStep(0.44f, 0.54f, r);
                        if (rayMask > 0.001f)
                        {
                            float tipFade = Mathf.Lerp(1.0f, 0.78f, Mathf.Clamp01((r - 0.50f) / 0.36f));
                            c = BlendOver(c, new Color(rayCol.r, rayCol.g, rayCol.b, rayCol.a * rayMask * tipFade));
                        }
                    }

                    // Cakram inti matahari berkilau
                    float dCore = r - 0.43f;
                    float coreMask = SmoothStep(aa, -aa, dCore);
                    if (coreMask > 0.001f)
                    {
                        float grad = Mathf.Clamp01(0.55f + (-nx * 0.35f + ny * 0.65f));
                        Color core = grad > 0.55f
                            ? Color.Lerp(sunMid, sunTop, (grad - 0.55f) / 0.45f)
                            : Color.Lerp(sunBot, sunMid, grad / 0.55f);
                        core.a = coreMask;
                        c = BlendOver(c, core);
                    }

                    buf[y * s + x] = c;
                }
            }
        }
        else if (phase == TimePhase.Night)
        {
            // Bulan sabit perak-gading bercahaya + 3 bintang kilau 4 sudut
            Color moonGlow = new Color(0.58f, 0.80f, 1.00f, 0.42f);
            Color moonHi   = new Color(0.98f, 0.99f, 1.00f, 1.00f);
            Color moonMid  = new Color(0.84f, 0.90f, 0.98f, 1.00f);
            Color moonLow  = new Color(0.58f, 0.70f, 0.88f, 1.00f);
            Color starCol  = new Color(1.00f, 0.96f, 0.78f, 1.00f);

            Vector2 moonCenter = new Vector2(-0.08f, -0.02f);
            Vector2 cutCenter  = new Vector2(0.24f, 0.16f);

            for (int y = 0; y < s; y++)
            {
                float ny = ((y + 0.5f) / s) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = ((x + 0.5f) / s) * 2f - 1f;
                    Vector2 p = new Vector2(nx, ny);

                    Color c = Color.clear;

                    float dOuter = Vector2.Distance(p, moonCenter) - 0.62f;
                    float dCut   = Vector2.Distance(p, cutCenter) - 0.52f;
                    float dCrescent = Mathf.Max(dOuter, -dCut);

                    // Halo cahaya bulan dingin
                    float halo = SmoothStep(0.36f, -0.08f, dCrescent);
                    if (halo > 0.001f)
                        c = new Color(moonGlow.r, moonGlow.g, moonGlow.b, moonGlow.a * halo * halo);

                    float mMask = SmoothStep(aa, -aa, dCrescent);
                    if (mMask > 0.001f)
                    {
                        float shade = Mathf.Clamp01(0.52f + (-nx * 0.45f + ny * 0.45f));
                        Color mc = shade > 0.55f
                            ? Color.Lerp(moonMid, moonHi, (shade - 0.55f) / 0.45f)
                            : Color.Lerp(moonLow, moonMid, shade / 0.55f);
                        mc.a = mMask;
                        c = BlendOver(c, mc);
                    }

                    // 3 bintang kilau lembut di rongga kanan atas bulan
                    c = BlendOver(c, EvalStarSparkle(p, new Vector2(0.42f, 0.44f), 0.20f, starCol));
                    c = BlendOver(c, EvalStarSparkle(p, new Vector2(0.60f, 0.10f), 0.13f, starCol));
                    c = BlendOver(c, EvalStarSparkle(p, new Vector2(0.16f, 0.62f), 0.11f, starCol));

                    buf[y * s + x] = c;
                }
            }
        }
        else
        {
            // Fajar (Dawn) atau Senja (Dusk): Matahari terbit/terbenam di atas garis cakrawala berkilau
            bool isDawn = phase == TimePhase.Dawn;
            Color glowCol    = isDawn ? new Color(1.00f, 0.78f, 0.48f, 0.55f) : new Color(1.00f, 0.45f, 0.24f, 0.58f);
            Color sunTop     = isDawn ? new Color(1.00f, 0.95f, 0.76f, 1.00f) : new Color(1.00f, 0.76f, 0.36f, 1.00f);
            Color sunBot     = isDawn ? new Color(1.00f, 0.60f, 0.34f, 1.00f) : new Color(0.88f, 0.24f, 0.16f, 1.00f);
            Color horizonCol = isDawn ? new Color(0.98f, 0.80f, 0.56f, 0.95f) : new Color(0.95f, 0.52f, 0.34f, 0.95f);

            const float horizonY = -0.22f;
            Vector2 sunPos = new Vector2(0f, isDawn ? -0.14f : -0.20f);

            for (int y = 0; y < s; y++)
            {
                float ny = ((y + 0.5f) / s) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = ((x + 0.5f) / s) * 2f - 1f;
                    Vector2 p = new Vector2(nx, ny);
                    Color c = Color.clear;

                    // Hanya bagian atas cakrawala yang memancarkan sinar matahari
                    float aboveHorizon = SmoothStep(horizonY - aa, horizonY + aa, ny);
                    if (aboveHorizon > 0.001f)
                    {
                        float r = Vector2.Distance(p, sunPos);
                        float halo = SmoothStep(0.96f, 0.24f, r) * aboveHorizon;
                        if (halo > 0.001f)
                            c = new Color(glowCol.r, glowCol.g, glowCol.b, glowCol.a * halo * halo);

                        // Sinar kipas lembut ke atas
                        float ang = Mathf.Atan2(ny - sunPos.y, nx - sunPos.x);
                        if (ang > 0.10f && ang < Mathf.PI - 0.10f && r > 0.44f && r < 0.88f)
                        {
                            float sector = Mathf.Repeat(ang, Mathf.PI / 5f) - Mathf.PI / 10f;
                            float dAng = (Mathf.Abs(sector) - 0.06f) * r;
                            float rayM = SmoothStep(aa * 1.5f, -aa * 1.5f, dAng) * SmoothStep(0.88f, 0.58f, r) * aboveHorizon;
                            if (rayM > 0.001f)
                                c = BlendOver(c, new Color(sunTop.r, sunTop.g, sunTop.b, 0.72f * rayM));
                        }

                        // Setengah cakram matahari di cakrawala
                        float dSun = r - 0.46f;
                        float sMask = SmoothStep(aa, -aa, dSun) * aboveHorizon;
                        if (sMask > 0.001f)
                        {
                            float u = Mathf.Clamp01((ny - horizonY) / 0.50f);
                            Color sc = Color.Lerp(sunBot, sunTop, u);
                            sc.a = sMask;
                            c = BlendOver(c, sc);
                        }
                    }

                    // Garis cakrawala berkilau + pantulan lembut di bawah
                    float dBar = SdRoundBox(p - new Vector2(0f, horizonY - 0.04f), new Vector2(0.76f, 0.045f), 0.04f);
                    float barM = SmoothStep(aa, -aa, dBar);
                    if (barM > 0.001f)
                        c = BlendOver(c, new Color(horizonCol.r, horizonCol.g, horizonCol.b, horizonCol.a * barM));

                    float dSub = SdRoundBox(p - new Vector2(0f, horizonY - 0.20f), new Vector2(0.46f, 0.032f), 0.03f);
                    float subM = SmoothStep(aa, -aa, dSub);
                    if (subM > 0.001f)
                        c = BlendOver(c, new Color(horizonCol.r, horizonCol.g, horizonCol.b, 0.58f * subM));

                    buf[y * s + x] = c;
                }
            }
        }

        tex.SetPixels(buf);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        uiSpriteCache[key] = sp;
        return sp;
    }

    private static Color EvalStarSparkle(Vector2 p, Vector2 center, float size, Color col)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y));
        float cross = Mathf.Min(
            Mathf.Max(d.x / (size * 0.24f), d.y / size),
            Mathf.Max(d.x / size, d.y / (size * 0.24f)));
        float radial = d.magnitude / (size * 0.42f);
        float shape = Mathf.Min(cross, radial);
        float a = SmoothStep(1.05f, 0.25f, shape);
        return a > 0.001f ? new Color(col.r, col.g, col.b, col.a * a) : Color.clear;
    }

    private static float SdHeartNormalized(Vector2 p)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x) * 0.78f, (p.y + 0.70f) * 0.78f);
        float d;
        if (q.y + q.x > 1.0f)
        {
            Vector2 c = q - new Vector2(0.25f, 0.75f);
            d = Mathf.Sqrt(c.x * c.x + c.y * c.y) - 0.35355339f;
        }
        else
        {
            Vector2 a = q - new Vector2(0f, 1.0f);
            Vector2 b = q - 0.5f * Mathf.Max(q.x + q.y, 0f) * Vector2.one;
            d = Mathf.Sqrt(Mathf.Min(a.x * a.x + a.y * a.y, b.x * b.x + b.y * b.y)) * Mathf.Sign(q.x - q.y);
        }
        return d / 0.78f;
    }

    private static void EvaluateDrumstickSdf(Vector2 p, out float dMeat, out float dBone)
    {
        // Batang tulang + dua bonggol tulang bulat di ujung kanan bawah
        float shaft = SdSegment(p, new Vector2(-0.02f, 0.02f), new Vector2(0.49f, -0.49f)) - 0.105f;
        float knob1 = Vector2.Distance(p, new Vector2(0.57f, -0.39f)) - 0.145f;
        float knob2 = Vector2.Distance(p, new Vector2(0.39f, -0.57f)) - 0.145f;
        dBone = SmoothMin(shaft, Mathf.Min(knob1, knob2), 0.055f);

        // Badan paha daging panggang montok di kiri atas meruncing halus ke arah tulang
        float bulb = SdRotatedEllipse(p - new Vector2(-0.25f, 0.25f), new Vector2(0.47f, 0.35f), -0.785398f);
        float neck = Vector2.Distance(p, new Vector2(0.05f, -0.05f)) - 0.20f;
        dMeat = SmoothMin(bulb, neck, 0.15f);
    }

    private static float SdSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude;
    }

    private static float SdRotatedEllipse(Vector2 p, Vector2 radii, float angleRad)
    {
        float c = Mathf.Cos(-angleRad), s = Mathf.Sin(-angleRad);
        Vector2 r = new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        Vector2 q = new Vector2(r.x / Mathf.Max(0.001f, radii.x), r.y / Mathf.Max(0.001f, radii.y));
        float len = q.magnitude;
        if (len <= 0.0001f) return -Mathf.Min(radii.x, radii.y);
        return (len - 1f) * Mathf.Min(radii.x, radii.y);
    }

    private static float SmoothMin(float a, float b, float k)
    {
        float h = Mathf.Clamp(0.5f + 0.5f * (b - a) / Mathf.Max(0.0001f, k), 0f, 1f);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  2. IKON ITEM 128x128 ANTI-ALIASED REALISTIS (TIDAK KOTAK-KOTAK!)
    // ─────────────────────────────────────────────────────────────────────────
    public static Sprite GetItemIcon(string id, Color fallbackColor)
    {
        string key = string.IsNullOrEmpty(id) ? "generic_" + ColorUtility.ToHtmlStringRGB(fallbackColor) : id.ToLowerInvariant();
        if (iconCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] buf = new Color[size * size];

        // Render ilustrasi vektor halus berdasarkan ID item
        switch (key)
        {
            case "torch":            DrawTorch(buf, size, new Color(1.00f, 0.58f, 0.14f), new Color(1.00f, 0.88f, 0.36f)); break;
            case "soul_torch":       DrawTorch(buf, size, new Color(0.18f, 0.82f, 1.00f), new Color(0.70f, 0.96f, 1.00f)); break;
            case "copper_torch":     DrawTorch(buf, size, new Color(0.22f, 0.92f, 0.50f), new Color(0.76f, 1.00f, 0.80f)); break;
            case "redstone_torch":   DrawTorch(buf, size, new Color(0.96f, 0.16f, 0.16f), new Color(1.00f, 0.56f, 0.44f)); break;
            case "bow_hunter":       DrawBow(buf, size); break;
            case "crossbow":         DrawCrossbow(buf, size); break;
            case "mace":             DrawMace(buf, size); break;
            case "shield":           DrawShield(buf, size); break;
            case "shears":           DrawShears(buf, size); break;
            case "fishing_rod":      DrawFishingRod(buf, size); break;
            case "flint_and_steel":  DrawFlintAndSteel(buf, size); break;
            case "spyglass":         DrawSpyglass(buf, size); break;
            case "brush":            DrawBrush(buf, size); break;
            case "arrow":            DrawArrow(buf, size); break;
            case "wheat_seeds":      DrawWheatSeeds(buf, size); break;
            case "sapling":
            case "sapling_oak":      DrawSapling(buf, size, 0); break;
            case "sapling_pine":     DrawSapling(buf, size, 1); break;
            case "sapling_birch":    DrawSapling(buf, size, 2); break;
            case "sapling_autumn":   DrawSapling(buf, size, 3); break;
            case "sapling_jungle":    DrawSapling(buf, size, 4); break;
            case "sapling_sakura":    DrawSapling(buf, size, 5); break;
            case "sapling_pale_oak":  DrawSapling(buf, size, 6); break;
            case "sapling_swamp":     DrawSapling(buf, size, 7); break;
            case "sapling_goblin":    DrawSapling(buf, size, 8); break;
            case "sapling_palm":      DrawTropicalPalmSapling(buf, size); break;
            case "sapling_date_palm": DrawDatePalmSapling(buf, size); break;
            case "date_fruit":        DrawDateFruit(buf, size); break;
            case "cocoa_beans":       DrawCocoaBeans(buf, size); break;
            case "melon_slice":       DrawMelonSlice(buf, size); break;
            case "melon_seeds":       DrawMelonSeeds(buf, size); break;
            case "bamboo":           DrawBambooItem(buf, size); break;
            case "apple":            DrawApple(buf, size, false); break;
            case "golden_apple":     DrawApple(buf, size, true); break;
            case "golden_dandelion": DrawGoldenDandelion(buf, size); break;
            case "gold_ingot":       DrawIngot(buf, size, new Color(0.98f, 0.80f, 0.22f), new Color(0.62f, 0.38f, 0.04f)); break;
            case "iron_ingot":       DrawIngot(buf, size, new Color(0.86f, 0.90f, 0.96f), new Color(0.42f, 0.46f, 0.54f)); break;
            case "copper_ingot":     DrawIngot(buf, size, new Color(0.94f, 0.54f, 0.28f), new Color(0.56f, 0.24f, 0.10f)); break;
            case "netherite_ingot":  DrawIngot(buf, size, new Color(0.44f, 0.40f, 0.48f), new Color(0.18f, 0.15f, 0.20f)); break;
            case "netherite_scrap":  DrawNugget(buf, size, new Color(0.54f, 0.36f, 0.32f), new Color(0.24f, 0.14f, 0.14f)); break;
            case "gold_nugget":      DrawNugget(buf, size, new Color(1.00f, 0.86f, 0.26f), new Color(0.62f, 0.40f, 0.06f)); break;
            case "iron_nugget":      DrawNugget(buf, size, new Color(0.84f, 0.88f, 0.94f), new Color(0.42f, 0.46f, 0.52f)); break;
            case "copper_nugget":    DrawNugget(buf, size, new Color(0.94f, 0.54f, 0.28f), new Color(0.54f, 0.24f, 0.10f)); break;
            case "wood":             DrawWoodLogs(buf, size); break;
            case "planks":           DrawCubeBlock(buf, size, new Color(0.80f, 0.58f, 0.32f), new Color(0.52f, 0.34f, 0.16f), true); break;
            case "poplar_planks":    DrawCubeBlock(buf, size, new Color(0.90f, 0.84f, 0.68f), new Color(0.64f, 0.58f, 0.44f), true); break;
            case "stick":            DrawStick(buf, size); break;
            case "string_item":      DrawWoolBall(buf, size); break;
            case "paper":            DrawPaper(buf, size); break;
            case "book":             DrawBook(buf, size); break;
            case "stone":            DrawStoneCluster(buf, size, false); break;
            case "sand":             DrawCubeBlock(buf, size, new Color(0.96f, 0.86f, 0.58f), new Color(0.76f, 0.64f, 0.36f), false); break;
            case "iron_ore":         DrawStoneCluster(buf, size, true); break;
            case "copper_ore":       DrawStoneCluster(buf, size, true, new Color(0.96f, 0.54f, 0.24f), new Color(0.22f, 0.68f, 0.54f)); break;
            case "coal":             DrawStoneCluster(buf, size, true, new Color(0.26f, 0.27f, 0.30f), new Color(0.08f, 0.08f, 0.10f)); break;
            case "charcoal":         DrawNugget(buf, size, new Color(0.28f, 0.28f, 0.30f), new Color(0.08f, 0.08f, 0.10f)); break;
            case "gold_ore":         DrawStoneCluster(buf, size, true, new Color(1.00f, 0.86f, 0.28f), new Color(0.68f, 0.48f, 0.08f)); break;
            case "diamond":          DrawCrystalShard(buf, size, new Color(0.30f, 0.92f, 1.00f)); break;
            case "emerald":          DrawCrystalShard(buf, size, new Color(0.22f, 0.90f, 0.44f)); break;
            case "lapis_lazuli":     DrawCrystalShard(buf, size, new Color(0.18f, 0.42f, 0.96f)); break;
            case "cobweb":           DrawDustPile(buf, size, new Color(0.95f, 0.96f, 0.98f), new Color(0.68f, 0.72f, 0.78f)); break;
            case "spider_eye":       DrawOrb(buf, size, new Color(0.92f, 0.16f, 0.24f), new Color(0.42f, 0.04f, 0.12f)); break;
            case "quartz_crystal":   DrawCrystalShard(buf, size, new Color(0.96f, 0.94f, 0.90f)); break;
            case "breeze_rod":       DrawRod(buf, size, new Color(0.72f, 0.90f, 1.00f), new Color(0.32f, 0.54f, 0.84f)); break;
            case "wind_charge":      DrawOrb(buf, size, new Color(0.84f, 0.95f, 1.00f), new Color(0.40f, 0.64f, 0.88f)); break;
            case "redstone_dust":    DrawDustPile(buf, size, new Color(1.00f, 0.22f, 0.20f), new Color(0.56f, 0.04f, 0.06f)); break;
            case "gunpowder":        DrawDustPile(buf, size, new Color(0.54f, 0.54f, 0.58f), new Color(0.22f, 0.22f, 0.26f)); break;
            case "sugar":            DrawDustPile(buf, size, new Color(1.00f, 1.00f, 1.00f), new Color(0.76f, 0.78f, 0.84f)); break;
            case "flint":            DrawNugget(buf, size, new Color(0.38f, 0.40f, 0.46f), new Color(0.12f, 0.13f, 0.16f)); break;
            case "wheat":            DrawWheatSheaf(buf, size); break;
            case "bread":            DrawBreadLoaf(buf, size); break;
            case "cookie":           DrawCookie(buf, size); break;
            case "cake":             DrawCake(buf, size); break;
            case "pumpkin_pie":      DrawCake(buf, size); break;
            case "suspicious_stew":  DrawBowlStew(buf, size); break;
            case "fish":             DrawRiverFish(buf, size); break;
            case "cooked_fish":      DrawRiverFish(buf, size); break;
            case "rare_herb":        DrawHerbLeaves(buf, size); break;
            case "health_potion":    DrawPotionFlask(buf, size); break;
            case "bucket":
            case "water_bucket":     DrawWaterBucket(buf, size); break;
            case "milk_bucket":      DrawMilkBucket(buf, size); break;
            case "goblin_tooth":     DrawGoblinTooth(buf, size); break;
            case "relic_shard":      DrawCrystalShard(buf, size, new Color(0.82f, 0.36f, 0.98f)); break;
            case "relic_desert":     DrawCrystalShard(buf, size, new Color(1.00f, 0.78f, 0.14f)); break;
            case "relic_swamp":      DrawCrystalShard(buf, size, new Color(0.18f, 0.94f, 0.76f)); break;
            case "relic_goblin":     DrawCrystalShard(buf, size, new Color(0.94f, 0.22f, 0.86f)); break;
            case "relic_jungle":     DrawCrystalShard(buf, size, new Color(0.28f, 0.96f, 0.42f)); break;
            case "relic_sakura":     DrawCrystalShard(buf, size, new Color(1.00f, 0.54f, 0.80f)); break;
            case "relic_ocean":      DrawCrystalShard(buf, size, new Color(0.18f, 0.90f, 1.00f)); break;
            case "relic_pale":       DrawCrystalShard(buf, size, new Color(1.00f, 0.54f, 0.14f)); break;
            case "relic_eldara_grand": DrawCrystalShard(buf, size, new Color(1.00f, 0.88f, 0.26f)); break;
            case "turtle_scute":     DrawCrystalShard(buf, size, new Color(0.26f, 0.76f, 0.42f)); break;
            case "crystal":
            case "crystal_ore":      DrawCrystalShard(buf, size, new Color(0.70f, 0.36f, 0.96f)); break;
            case "raw_beef":         DrawMeatCut(buf, size, new Color(0.86f, 0.22f, 0.22f), new Color(0.56f, 0.10f, 0.12f), new Color(0.98f, 0.86f, 0.82f)); break;
            case "cooked_beef":      DrawMeatCut(buf, size, new Color(0.58f, 0.30f, 0.14f), new Color(0.32f, 0.15f, 0.06f), new Color(0.84f, 0.64f, 0.42f)); break;
            case "raw_camel_meat":   DrawMeatCut(buf, size, new Color(0.80f, 0.22f, 0.18f), new Color(0.48f, 0.10f, 0.10f), new Color(0.96f, 0.84f, 0.72f)); break;
            case "cooked_camel_meat":DrawMeatCut(buf, size, new Color(0.54f, 0.25f, 0.11f), new Color(0.28f, 0.12f, 0.05f), new Color(0.88f, 0.68f, 0.40f)); break;
            case "raw_mutton":       DrawMeatCut(buf, size, new Color(0.88f, 0.34f, 0.36f), new Color(0.60f, 0.18f, 0.20f), new Color(0.96f, 0.90f, 0.84f)); break;
            case "cooked_mutton":    DrawMeatCut(buf, size, new Color(0.64f, 0.36f, 0.18f), new Color(0.38f, 0.18f, 0.08f), new Color(0.88f, 0.72f, 0.50f)); break;
            case "raw_porkchop":     DrawMeatCut(buf, size, new Color(0.96f, 0.58f, 0.58f), new Color(0.76f, 0.34f, 0.36f), new Color(0.98f, 0.88f, 0.86f)); break;
            case "cooked_porkchop":  DrawMeatCut(buf, size, new Color(0.82f, 0.50f, 0.26f), new Color(0.50f, 0.26f, 0.12f), new Color(0.92f, 0.78f, 0.54f)); break;
            case "raw_chicken":      DrawChickenMeat(buf, size, new Color(0.96f, 0.74f, 0.68f), new Color(0.78f, 0.48f, 0.44f)); break;
            case "cooked_chicken":   DrawChickenMeat(buf, size, new Color(0.88f, 0.52f, 0.18f), new Color(0.56f, 0.26f, 0.08f)); break;
            case "wool":             DrawWoolBall(buf, size); break;
            case "leather":          DrawLeatherHide(buf, size); break;
            case "feather":          DrawFeather(buf, size); break;
            case "egg":              DrawEgg(buf, size); break;
            case "bundle":           DrawBundle(buf, size); break;
            case "name_tag":         DrawNameTag(buf, size); break;
            case "harness":          DrawHarness(buf, size); break;
            case "compass":          DrawCompassClock(buf, size, true); break;
            case "clock":            DrawCompassClock(buf, size, false); break;
            case "empty_map":        DrawPaper(buf, size); break;
            case "lead":             DrawRopeLead(buf, size); break;
            case "lantern":          DrawLantern(buf, size, new Color(0.52f, 0.56f, 0.64f), new Color(1.00f, 0.76f, 0.26f)); break;
            case "copper_lantern":   DrawLantern(buf, size, new Color(0.86f, 0.48f, 0.24f), new Color(0.36f, 0.96f, 0.58f)); break;
            case "campfire":         DrawCampfire(buf, size); break;
            case "chest":            DrawChest(buf, size, new Color(0.74f, 0.50f, 0.22f), new Color(0.40f, 0.24f, 0.10f)); break;
            case "copper_chest":     DrawChest(buf, size, new Color(0.92f, 0.52f, 0.26f), new Color(0.54f, 0.24f, 0.10f)); break;
            case "barrel":           DrawChest(buf, size, new Color(0.66f, 0.44f, 0.24f), new Color(0.36f, 0.22f, 0.10f)); break;
            case "bed_wool":         DrawBed(buf, size, new Color(0.88f, 0.24f, 0.24f)); break;
            case "straw_bed":        DrawBed(buf, size, new Color(0.90f, 0.76f, 0.28f)); break;
            case "cushion":          DrawCubeBlock(buf, size, new Color(0.94f, 0.68f, 0.36f), new Color(0.68f, 0.42f, 0.18f), false); break;
            case "tnt":              DrawCubeBlock(buf, size, new Color(0.92f, 0.26f, 0.22f), new Color(0.56f, 0.10f, 0.10f), true); break;
            default:
            {
                Color tierLight = EldaraMinecraftCatalog.GetTierMetalColor(key);
                Color tierDark  = Color.Lerp(tierLight * 0.48f, Color.black, 0.18f);
                tierDark.a = 1f;

                if (key.StartsWith("sword_"))           DrawSword(buf, size, tierLight, new Color(0.92f, 0.72f, 0.24f));
                else if (key.StartsWith("pickaxe_"))    DrawPickaxe(buf, size, tierLight, tierDark);
                else if (key.StartsWith("axe_"))        DrawAxeTinted(buf, size, tierLight, tierDark);
                else if (key.StartsWith("shovel_"))     DrawShovel(buf, size, tierLight, tierDark);
                else if (key.StartsWith("hoe_"))        DrawHoeTinted(buf, size, tierLight, tierDark);
                else if (key.StartsWith("spear_"))      DrawSpear(buf, size, tierLight, tierDark);
                else if (key.StartsWith("helmet_"))     DrawArmorPiece(buf, size, 0, tierLight, tierDark);
                else if (key.StartsWith("chestplate_")) DrawArmorPiece(buf, size, 1, tierLight, tierDark);
                else if (key.StartsWith("leggings_"))   DrawArmorPiece(buf, size, 2, tierLight, tierDark);
                else if (key.StartsWith("boots_"))      DrawArmorPiece(buf, size, 3, tierLight, tierDark);
                else if (fallbackColor.maxColorComponent > 0.05f)
                    DrawCubeBlock(buf, size, Color.Lerp(fallbackColor, Color.white, 0.22f), fallbackColor * 0.56f, true);
                else
                    DrawGenericEmblem(buf, size, fallbackColor);
                break;
            }
        }

        tex.SetPixels(buf);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        iconCache[key] = sp;
        return sp;
    }

    // ── GAMBAR IKON SATU PER SATU (KOORDINAT NORMALISASI -1 .. +1) ──
    private static void DrawMeatCut(Color[] buf, int s, Color meatLight, Color meatDark, Color fatRim)
    {
        // Potongan daging organik dengan tepi lemak & tulang kecil bulat
        PaintShadedEllipse(buf, s, new Vector2(0.02f, -0.02f), new Vector2(0.68f, 0.48f), 0.35f, fatRim, fatRim * 0.80f);
        PaintShadedEllipse(buf, s, new Vector2(0.02f, -0.02f), new Vector2(0.58f, 0.38f), 0.35f, meatLight, meatDark);
        PaintShadedCapsule(buf, s, new Vector2(-0.22f, -0.06f), new Vector2(0.18f, 0.14f), 0.045f, fatRim, fatRim * 0.85f);
        PaintShadedCircle(buf, s, new Vector2(0.28f, -0.06f), 0.12f, new Color(0.98f, 0.96f, 0.90f), new Color(0.76f, 0.72f, 0.64f));
    }

    private static void DrawChickenMeat(Color[] buf, int s, Color meatLight, Color meatDark)
    {
        // Paha ayam lembut lengkap dengan tulang bulat putih di ujungnya
        PaintShadedCapsule(buf, s, new Vector2(-0.56f, -0.44f), new Vector2(-0.14f, -0.10f), 0.075f,
            new Color(0.98f, 0.96f, 0.90f), new Color(0.76f, 0.72f, 0.64f));
        PaintShadedCircle(buf, s, new Vector2(-0.58f, -0.38f), 0.085f, new Color(0.98f, 0.96f, 0.90f), new Color(0.76f, 0.72f, 0.64f));
        PaintShadedCircle(buf, s, new Vector2(-0.48f, -0.50f), 0.085f, new Color(0.98f, 0.96f, 0.90f), new Color(0.76f, 0.72f, 0.64f));
        PaintShadedEllipse(buf, s, new Vector2(0.16f, 0.14f), new Vector2(0.46f, 0.36f), 0.45f, meatLight, meatDark);
        PaintShadedCircle(buf, s, new Vector2(0.26f, 0.24f), 0.12f, Color.Lerp(meatLight, Color.white, 0.35f), meatLight);
    }

    private static void DrawWoolBall(Color[] buf, int s)
    {
        Color wLight = new Color(0.98f, 0.97f, 0.92f);
        Color wDark  = new Color(0.74f, 0.71f, 0.64f);
        PaintShadedCircle(buf, s, new Vector2( 0.00f,  0.00f), 0.50f, wLight, wDark);
        PaintShadedCircle(buf, s, new Vector2(-0.34f,  0.14f), 0.28f, wLight, wDark);
        PaintShadedCircle(buf, s, new Vector2( 0.34f,  0.12f), 0.28f, wLight, wDark);
        PaintShadedCircle(buf, s, new Vector2( 0.00f,  0.34f), 0.28f, wLight, wDark);
        PaintShadedCircle(buf, s, new Vector2(-0.24f, -0.26f), 0.27f, wLight, wDark);
        PaintShadedCircle(buf, s, new Vector2( 0.26f, -0.24f), 0.27f, wLight, wDark);
    }

    private static void DrawLeatherHide(Color[] buf, int s)
    {
        Color lLight = new Color(0.76f, 0.48f, 0.24f);
        Color lDark  = new Color(0.44f, 0.24f, 0.10f);
        PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.48f, 0.54f), 0.18f, 0.08f, lLight, lDark);
        PaintShadedCircle(buf, s, new Vector2(-0.42f,  0.46f), 0.16f, lLight, lDark);
        PaintShadedCircle(buf, s, new Vector2( 0.42f,  0.46f), 0.16f, lLight, lDark);
        PaintShadedCircle(buf, s, new Vector2(-0.40f, -0.46f), 0.16f, lLight, lDark);
        PaintShadedCircle(buf, s, new Vector2( 0.40f, -0.46f), 0.16f, lLight, lDark);
        PaintShadedEllipse(buf, s, new Vector2(0.02f, 0.06f), new Vector2(0.28f, 0.32f), 0.08f, lLight * 1.12f, lLight);
    }

    private static void DrawFeather(Color[] buf, int s)
    {
        Color fLight = new Color(0.99f, 0.98f, 0.95f);
        Color fDark  = new Color(0.72f, 0.74f, 0.78f);
        PaintShadedEllipse(buf, s, new Vector2(0.10f, 0.14f), new Vector2(0.26f, 0.56f), -0.62f, fLight, fDark);
        PaintShadedCapsule(buf, s, new Vector2(-0.56f, -0.60f), new Vector2(0.48f, 0.54f), 0.042f,
            new Color(0.92f, 0.88f, 0.78f), new Color(0.58f, 0.54f, 0.46f));
    }

    private static void DrawEgg(Color[] buf, int s)
    {
        Color eLight = new Color(0.98f, 0.93f, 0.82f);
        Color eDark  = new Color(0.76f, 0.65f, 0.50f);
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.06f), new Vector2(0.46f, 0.56f), 0f, eLight, eDark);
        PaintShadedEllipse(buf, s, new Vector2(0f,  0.14f), new Vector2(0.36f, 0.44f), 0f, eLight, eDark);
        PaintShadedCircle(buf, s, new Vector2(-0.16f, 0.22f), 0.10f, Color.white, eLight);
    }

    private static void DrawMilkBucket(Color[] buf, int s)
    {
        Color ironLight = new Color(0.82f, 0.86f, 0.92f);
        Color ironDark  = new Color(0.42f, 0.46f, 0.54f);
        PaintCurvedArc(buf, s, new Vector2(-0.42f, 0.32f), new Vector2(0f, 0.76f), new Vector2(0.42f, 0.32f), 0.055f, ironLight, ironDark);
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.14f), new Vector2(0.42f, 0.44f), 0.12f, 0f, ironLight, ironDark);
        PaintShadedEllipse(buf, s, new Vector2(0f, 0.28f), new Vector2(0.44f, 0.14f), 0f, Color.white, new Color(0.86f, 0.90f, 0.94f));
    }

    private static void DrawTorch(Color[] buf, int s, Color flameOuter, Color flameInner)
    {
        // Halo hangat api
        PaintRadialGlow(buf, s, new Vector2(0.08f, 0.42f), 0.68f, new Color(flameOuter.r, flameOuter.g, flameOuter.b, 0.45f));
        // Gagang kayu miring halus
        PaintShadedCapsule(buf, s, new Vector2(-0.34f, -0.74f), new Vector2(0.06f, 0.18f), 0.105f,
            new Color(0.58f, 0.35f, 0.17f), new Color(0.28f, 0.16f, 0.08f));
        // Cincin besi pengikat obor
        PaintShadedCapsule(buf, s, new Vector2(-0.04f, 0.10f), new Vector2(0.14f, 0.16f), 0.125f,
            new Color(0.60f, 0.62f, 0.68f), new Color(0.24f, 0.26f, 0.32f));
        // Lidah api luar -> tengah -> inti terang
        PaintTeardrop(buf, s, new Vector2(0.08f, 0.32f), 0.28f, 0.48f, flameOuter, flameInner);
        PaintTeardrop(buf, s, new Vector2(0.08f, 0.30f), 0.18f, 0.34f, flameInner, new Color(1f, 0.98f, 0.88f));
        PaintShadedCircle(buf, s, new Vector2(0.08f, 0.32f), 0.10f, new Color(1f, 1f, 0.95f), flameInner);
    }

    private static void DrawSword(Color[] buf, int s, Color bladeLight, Color guardGold)
    {
        // Bilah baja panjang melengkung runcing diagonal
        PaintShadedCapsule(buf, s, new Vector2(-0.24f, -0.24f), new Vector2(0.68f, 0.68f), 0.115f, bladeLight, new Color(0.42f, 0.48f, 0.58f));
        // Kilau garis tengah bilah (fuller highlight)
        PaintShadedCapsule(buf, s, new Vector2(-0.14f, -0.14f), new Vector2(0.62f, 0.62f), 0.032f, Color.white, bladeLight);
        // Gagang kulit
        PaintShadedCapsule(buf, s, new Vector2(-0.62f, -0.62f), new Vector2(-0.28f, -0.28f), 0.078f,
            new Color(0.48f, 0.28f, 0.14f), new Color(0.24f, 0.13f, 0.06f));
        // Pelindung tangan emas melengkung (crossguard)
        PaintShadedCapsule(buf, s, new Vector2(-0.46f, -0.02f), new Vector2(-0.02f, -0.46f), 0.075f,
            guardGold, new Color(0.55f, 0.38f, 0.10f));
        // Pommel emas + permata delima
        PaintShadedCircle(buf, s, new Vector2(-0.66f, -0.66f), 0.11f, guardGold, new Color(0.52f, 0.35f, 0.08f));
        PaintShadedCircle(buf, s, new Vector2(-0.66f, -0.66f), 0.055f, new Color(1f, 0.28f, 0.32f), new Color(0.55f, 0.08f, 0.12f));
    }

    private static void DrawPickaxe(Color[] buf, int s, Color headLight, Color headDark)
    {
        // Gagang kayu diagonal
        PaintShadedCapsule(buf, s, new Vector2(-0.66f, -0.66f), new Vector2(0.36f, 0.36f), 0.075f,
            new Color(0.64f, 0.41f, 0.20f), new Color(0.32f, 0.18f, 0.08f));
        // Kepala beliung melengkung organik (2 bilah lengkung + kerah tengah)
        PaintCurvedArc(buf, s, new Vector2(-0.18f, 0.56f), new Vector2(0.34f, 0.38f), new Vector2(0.62f, -0.16f), 0.095f, headLight, headDark);
        // Cincin pengikat tengah
        PaintShadedCircle(buf, s, new Vector2(0.32f, 0.34f), 0.135f, headLight, headDark);
        PaintShadedCircle(buf, s, new Vector2(0.32f, 0.34f), 0.06f, new Color(0.42f, 0.25f, 0.12f), new Color(0.22f, 0.12f, 0.05f));
    }

    private static void DrawAxeTinted(Color[] buf, int s, Color headLight, Color headDark)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.62f, -0.68f), new Vector2(0.34f, 0.44f), 0.078f,
            new Color(0.62f, 0.38f, 0.18f), new Color(0.30f, 0.16f, 0.07f));
        PaintShadedEllipse(buf, s, new Vector2(0.42f, 0.18f), new Vector2(0.28f, 0.36f), -0.45f, headLight, headDark);
        PaintCurvedArc(buf, s, new Vector2(0.58f, 0.44f), new Vector2(0.68f, 0.14f), new Vector2(0.40f, -0.16f), 0.036f,
            Color.Lerp(headLight, Color.white, 0.55f), headLight);
        PaintShadedCircle(buf, s, new Vector2(0.26f, 0.32f), 0.125f, headLight, headDark);
    }

    private static void DrawHoeTinted(Color[] buf, int s, Color headLight, Color headDark)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.66f, -0.66f), new Vector2(0.38f, 0.42f), 0.072f,
            new Color(0.64f, 0.41f, 0.20f), new Color(0.32f, 0.18f, 0.08f));
        PaintCurvedArc(buf, s, new Vector2(0.32f, 0.44f), new Vector2(0.58f, 0.26f), new Vector2(0.54f, -0.22f), 0.10f, headLight, headDark);
        PaintShadedCircle(buf, s, new Vector2(0.34f, 0.38f), 0.12f, headLight, headDark);
    }

    private static void DrawShovel(Color[] buf, int s, Color headLight, Color headDark)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.66f, -0.66f), new Vector2(0.26f, 0.26f), 0.072f,
            new Color(0.64f, 0.41f, 0.20f), new Color(0.32f, 0.18f, 0.08f));
        PaintShadedEllipse(buf, s, new Vector2(0.46f, 0.46f), new Vector2(0.24f, 0.32f), -0.785f, headLight, headDark);
        PaintShadedEllipse(buf, s, new Vector2(0.48f, 0.48f), new Vector2(0.11f, 0.18f), -0.785f, Color.Lerp(headLight, Color.white, 0.45f), headLight);
    }

    private static void DrawSpear(Color[] buf, int s, Color tipLight, Color tipDark)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.74f, -0.74f), new Vector2(0.34f, 0.34f), 0.056f,
            new Color(0.64f, 0.41f, 0.20f), new Color(0.30f, 0.17f, 0.08f));
        PaintShadedCircle(buf, s, new Vector2(0.28f, 0.28f), 0.10f, new Color(0.86f, 0.68f, 0.28f), new Color(0.46f, 0.32f, 0.10f));
        PaintShadedEllipse(buf, s, new Vector2(0.54f, 0.54f), new Vector2(0.13f, 0.32f), -0.785f, tipLight, tipDark);
        PaintShadedCapsule(buf, s, new Vector2(0.36f, 0.36f), new Vector2(0.74f, 0.74f), 0.030f, Color.white, tipLight);
    }

    private static void DrawMace(Color[] buf, int s)
    {
        PaintRadialGlow(buf, s, new Vector2(0.36f, 0.36f), 0.64f, new Color(0.45f, 0.78f, 1.0f, 0.35f));
        PaintShadedCapsule(buf, s, new Vector2(-0.68f, -0.68f), new Vector2(0.26f, 0.26f), 0.082f,
            new Color(0.68f, 0.88f, 1.00f), new Color(0.26f, 0.46f, 0.72f));
        PaintShadedRoundBox(buf, s, new Vector2(0.38f, 0.38f), new Vector2(0.34f, 0.34f), 0.08f, -0.785f,
            new Color(0.62f, 0.68f, 0.78f), new Color(0.24f, 0.28f, 0.36f));
        PaintShadedCircle(buf, s, new Vector2(0.38f, 0.38f), 0.14f, new Color(0.84f, 0.96f, 1.0f), new Color(0.34f, 0.64f, 0.94f));
    }

    private static void DrawCrossbow(Color[] buf, int s)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.58f, -0.58f), new Vector2(0.44f, 0.44f), 0.085f,
            new Color(0.62f, 0.38f, 0.18f), new Color(0.32f, 0.18f, 0.08f));
        PaintCurvedArc(buf, s, new Vector2(-0.24f, 0.64f), new Vector2(0.36f, 0.36f), new Vector2(0.64f, -0.24f), 0.075f,
            new Color(0.80f, 0.86f, 0.92f), new Color(0.40f, 0.44f, 0.52f));
        PaintShadedCapsule(buf, s, new Vector2(-0.24f, 0.64f), new Vector2(0.64f, -0.24f), 0.025f,
            new Color(0.96f, 0.94f, 0.86f), new Color(0.64f, 0.60f, 0.52f));
    }

    private static void DrawShield(Color[] buf, int s)
    {
        PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.56f, 0.70f), 0.18f, 0f,
            new Color(0.84f, 0.88f, 0.94f), new Color(0.42f, 0.46f, 0.52f));
        PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.44f, 0.58f), 0.14f, 0f,
            new Color(0.72f, 0.48f, 0.24f), new Color(0.42f, 0.26f, 0.12f));
        PaintShadedCircle(buf, s, Vector2.zero, 0.16f, new Color(0.96f, 0.80f, 0.30f), new Color(0.56f, 0.38f, 0.10f));
    }

    private static void DrawShears(Color[] buf, int s)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.20f, -0.22f), new Vector2(0.46f, 0.56f), 0.085f,
            new Color(0.88f, 0.92f, 0.96f), new Color(0.44f, 0.48f, 0.56f));
        PaintShadedCapsule(buf, s, new Vector2(-0.22f, 0.20f), new Vector2(0.56f, -0.46f), 0.085f,
            new Color(0.84f, 0.88f, 0.94f), new Color(0.42f, 0.46f, 0.54f));
        PaintShadedCircle(buf, s, new Vector2(-0.42f, -0.42f), 0.17f, new Color(0.74f, 0.78f, 0.84f), new Color(0.32f, 0.36f, 0.42f));
    }

    private static void DrawFishingRod(Color[] buf, int s)
    {
        PaintCurvedArc(buf, s, new Vector2(-0.68f, -0.68f), new Vector2(-0.10f, 0.20f), new Vector2(0.56f, 0.64f), 0.055f,
            new Color(0.68f, 0.44f, 0.22f), new Color(0.34f, 0.20f, 0.08f));
        PaintShadedCapsule(buf, s, new Vector2(0.56f, 0.64f), new Vector2(0.56f, -0.46f), 0.022f,
            Color.white, new Color(0.72f, 0.78f, 0.86f));
        PaintShadedCircle(buf, s, new Vector2(0.56f, -0.50f), 0.11f, new Color(0.96f, 0.26f, 0.24f), new Color(0.64f, 0.10f, 0.10f));
    }

    private static void DrawFlintAndSteel(Color[] buf, int s)
    {
        PaintShadedEllipse(buf, s, new Vector2(0.24f, -0.14f), new Vector2(0.30f, 0.34f), 0.3f,
            new Color(0.36f, 0.38f, 0.44f), new Color(0.14f, 0.15f, 0.18f));
        PaintCurvedArc(buf, s, new Vector2(-0.46f, 0.46f), new Vector2(-0.62f, -0.10f), new Vector2(-0.12f, -0.56f), 0.095f,
            new Color(0.86f, 0.90f, 0.96f), new Color(0.42f, 0.46f, 0.54f));
        PaintShadedCircle(buf, s, new Vector2(0f, 0.36f), 0.14f, new Color(1.0f, 0.80f, 0.20f), new Color(1.0f, 0.38f, 0.06f));
    }

    private static void DrawSpyglass(Color[] buf, int s)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.56f, -0.56f), new Vector2(0.42f, 0.42f), 0.12f,
            new Color(0.92f, 0.52f, 0.26f), new Color(0.54f, 0.24f, 0.10f));
        PaintShadedCircle(buf, s, new Vector2(0.48f, 0.48f), 0.17f, new Color(0.78f, 0.52f, 0.98f), new Color(0.38f, 0.18f, 0.62f));
    }

    private static void DrawBrush(Color[] buf, int s)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.64f, -0.64f), new Vector2(0.12f, 0.12f), 0.075f,
            new Color(0.88f, 0.50f, 0.24f), new Color(0.48f, 0.22f, 0.10f));
        PaintShadedEllipse(buf, s, new Vector2(0.40f, 0.40f), new Vector2(0.18f, 0.32f), -0.785f,
            new Color(0.94f, 0.84f, 0.54f), new Color(0.62f, 0.48f, 0.22f));
    }

    private static void DrawArmorPiece(Color[] buf, int s, int slot, Color hi, Color lo)
    {
        if (slot == 0) // Helmet
        {
            PaintShadedRoundBox(buf, s, new Vector2(0f, 0.12f), new Vector2(0.54f, 0.48f), 0.26f, 0f, hi, lo);
            PaintShadedRoundBox(buf, s, new Vector2(0f, -0.20f), new Vector2(0.24f, 0.22f), 0.05f, 0f, new Color(0.08f, 0.10f, 0.16f), Color.black);
        }
        else if (slot == 1) // Chestplate
        {
            PaintShadedRoundBox(buf, s, new Vector2(0f, -0.04f), new Vector2(0.44f, 0.60f), 0.14f, 0f, hi, lo);
            PaintShadedEllipse(buf, s, new Vector2(-0.46f, 0.32f), new Vector2(0.22f, 0.24f), 0.3f, hi, lo);
            PaintShadedEllipse(buf, s, new Vector2( 0.46f, 0.32f), new Vector2(0.22f, 0.24f), -0.3f, hi, lo);
        }
        else if (slot == 2) // Leggings
        {
            PaintShadedRoundBox(buf, s, new Vector2(0f, 0.42f), new Vector2(0.48f, 0.20f), 0.08f, 0f, hi, lo);
            PaintShadedCapsule(buf, s, new Vector2(-0.24f, 0.34f), new Vector2(-0.30f, -0.58f), 0.17f, hi, lo);
            PaintShadedCapsule(buf, s, new Vector2( 0.24f, 0.34f), new Vector2( 0.30f, -0.58f), 0.17f, hi, lo);
        }
        else // Boots
        {
            PaintShadedRoundBox(buf, s, new Vector2(-0.32f, -0.18f), new Vector2(0.24f, 0.34f), 0.10f, 0f, hi, lo);
            PaintShadedRoundBox(buf, s, new Vector2( 0.32f, -0.18f), new Vector2(0.24f, 0.34f), 0.10f, 0f, hi, lo);
        }
    }

    private static void DrawBow(Color[] buf, int s)
    {
        // Tali busur tegang tipis gading
        PaintShadedCapsule(buf, s, new Vector2(-0.46f, 0.62f), new Vector2(0.56f, -0.52f), 0.024f,
            new Color(0.95f, 0.92f, 0.84f), new Color(0.68f, 0.64f, 0.56f));
        // Busur kayu lengkung recurve elegan
        PaintCurvedArc(buf, s, new Vector2(-0.46f, 0.62f), new Vector2(-0.34f, -0.34f), new Vector2(0.56f, -0.52f), 0.095f,
            new Color(0.76f, 0.48f, 0.22f), new Color(0.38f, 0.20f, 0.08f));
        // Balutan pegangan kulit & cincin emas tengah
        PaintShadedCircle(buf, s, new Vector2(-0.18f, -0.14f), 0.115f,
            new Color(0.96f, 0.78f, 0.30f), new Color(0.54f, 0.36f, 0.10f));
        // Ujung nock emas
        PaintShadedCircle(buf, s, new Vector2(-0.46f, 0.62f), 0.065f,
            new Color(0.96f, 0.82f, 0.40f), new Color(0.55f, 0.38f, 0.12f));
        PaintShadedCircle(buf, s, new Vector2(0.56f, -0.52f), 0.065f,
            new Color(0.96f, 0.82f, 0.40f), new Color(0.55f, 0.38f, 0.12f));
    }

    private static void DrawArrow(Color[] buf, int s)
    {
        // Bulu penstabil merah-putih di ekor kiri bawah
        PaintShadedEllipse(buf, s, new Vector2(-0.56f, -0.44f), new Vector2(0.22f, 0.10f), 0.35f,
            new Color(0.96f, 0.28f, 0.28f), new Color(0.56f, 0.10f, 0.12f));
        PaintShadedEllipse(buf, s, new Vector2(-0.44f, -0.56f), new Vector2(0.22f, 0.10f), 1.22f,
            new Color(0.96f, 0.94f, 0.88f), new Color(0.68f, 0.64f, 0.56f));
        // Batang panah kayu ramping
        PaintShadedCapsule(buf, s, new Vector2(-0.58f, -0.58f), new Vector2(0.52f, 0.52f), 0.052f,
            new Color(0.76f, 0.54f, 0.28f), new Color(0.42f, 0.26f, 0.11f));
        // Mata anak panah baja runcing di ujung kanan atas
        PaintShadedCapsule(buf, s, new Vector2(0.42f, 0.42f), new Vector2(0.74f, 0.74f), 0.095f,
            new Color(0.92f, 0.95f, 1.00f), new Color(0.44f, 0.50f, 0.60f));
        PaintShadedCapsule(buf, s, new Vector2(0.32f, 0.56f), new Vector2(0.74f, 0.74f), 0.058f,
            new Color(0.86f, 0.90f, 0.96f), new Color(0.40f, 0.46f, 0.56f));
        PaintShadedCapsule(buf, s, new Vector2(0.56f, 0.32f), new Vector2(0.74f, 0.74f), 0.058f,
            new Color(0.86f, 0.90f, 0.96f), new Color(0.40f, 0.46f, 0.56f));
    }

    private static void DrawWheatSeeds(Color[] buf, int s)
    {
        // Sekelompok 5 biji gandum montok hijau-keemasan + tunas mungil segar
        Vector2[] pts =
        {
            new Vector2(-0.34f, -0.18f),
            new Vector2( 0.04f, -0.32f),
            new Vector2( 0.36f, -0.06f),
            new Vector2(-0.12f,  0.18f),
            new Vector2( 0.20f,  0.26f)
        };
        float[] rots = { 0.45f, -0.30f, 0.75f, -0.55f, 0.25f };
        for (int i = 0; i < pts.Length; i++)
        {
            PaintShadedEllipse(buf, s, pts[i], new Vector2(0.22f, 0.13f), rots[i],
                new Color(0.88f, 0.92f, 0.42f), new Color(0.42f, 0.56f, 0.16f));
            PaintShadedEllipse(buf, s, pts[i] + new Vector2(-0.04f, 0.04f), new Vector2(0.10f, 0.04f), rots[i],
                new Color(1.00f, 0.98f, 0.72f), new Color(0.86f, 0.90f, 0.46f));
        }
    }

    private static void DrawApple(Color[] buf, int s, bool isGolden)
    {
        if (isGolden)
            PaintRadialGlow(buf, s, Vector2.zero, 0.85f, new Color(1.0f, 0.86f, 0.24f, 0.42f));

        // Tangkai & daun hijau segar di atas apel
        PaintShadedCapsule(buf, s, new Vector2(0.0f, 0.42f), new Vector2(0.08f, 0.74f), 0.05f,
            new Color(0.54f, 0.34f, 0.16f), new Color(0.28f, 0.16f, 0.06f));
        PaintShadedEllipse(buf, s, new Vector2(0.28f, 0.62f), new Vector2(0.24f, 0.12f), 0.42f,
            new Color(0.36f, 0.88f, 0.34f), new Color(0.14f, 0.48f, 0.16f));
        // Badan buah apel rubi atau emas berkilau
        Color hi = isGolden ? new Color(1.00f, 0.90f, 0.30f) : new Color(0.98f, 0.24f, 0.24f);
        Color lo = isGolden ? new Color(0.64f, 0.42f, 0.06f) : new Color(0.56f, 0.06f, 0.09f);
        PaintShadedEllipse(buf, s, new Vector2(-0.18f, -0.06f), new Vector2(0.42f, 0.48f), 0.12f, hi, lo);
        PaintShadedEllipse(buf, s, new Vector2(0.18f, -0.06f), new Vector2(0.42f, 0.48f), -0.12f, hi * 0.96f, lo);
        // Sorotan kilau buah apel
        PaintShadedEllipse(buf, s, new Vector2(-0.26f, 0.16f), new Vector2(0.14f, 0.08f), 0.60f,
            Color.white, Color.Lerp(hi, Color.white, 0.4f));
    }

    private static void DrawGoldenDandelion(Color[] buf, int s)
    {
        PaintRadialGlow(buf, s, new Vector2(0f, 0.25f), 0.78f, new Color(1.0f, 0.86f, 0.22f, 0.44f));
        PaintShadedCapsule(buf, s, new Vector2(-0.06f, -0.72f), new Vector2(0.02f, 0.16f), 0.055f,
            new Color(0.38f, 0.82f, 0.28f), new Color(0.16f, 0.44f, 0.12f));
        for (int i = 0; i < 8; i++)
        {
            float a = (i / 8f) * Mathf.PI * 2f;
            PaintShadedEllipse(buf, s, new Vector2(Mathf.Cos(a) * 0.26f, 0.28f + Mathf.Sin(a) * 0.26f),
                new Vector2(0.20f, 0.12f), a, new Color(1.00f, 0.92f, 0.34f), new Color(0.76f, 0.52f, 0.08f));
        }
        PaintShadedCircle(buf, s, new Vector2(0f, 0.28f), 0.17f, new Color(1.0f, 0.76f, 0.18f), new Color(0.68f, 0.42f, 0.06f));
    }

    private static void DrawSapling(Color[] buf, int s, int species)
    {
        // species: 0=Oak, 1=Pine, 2=Birch, 3=AutumnOak, 4=Jungle, 5=Sakura, 6=PaleOak, 7=Swamp, 8=Goblin
        Color soilLight = species == 6 ? new Color(0.54f, 0.56f, 0.54f)
                        : species == 7 ? new Color(0.32f, 0.34f, 0.20f)
                        : species == 8 ? new Color(0.30f, 0.22f, 0.36f)
                        : new Color(0.48f, 0.32f, 0.18f);
        Color soilDark  = species == 6 ? new Color(0.28f, 0.30f, 0.30f)
                        : species == 7 ? new Color(0.14f, 0.17f, 0.10f)
                        : species == 8 ? new Color(0.14f, 0.09f, 0.18f)
                        : new Color(0.24f, 0.15f, 0.08f);

        Color barkLight = species switch
        {
            2 => new Color(0.92f, 0.91f, 0.88f),
            4 => new Color(0.42f, 0.30f, 0.18f),
            5 => new Color(0.36f, 0.20f, 0.19f),
            6 => new Color(0.72f, 0.72f, 0.70f),
            7 => new Color(0.36f, 0.32f, 0.22f),
            8 => new Color(0.32f, 0.22f, 0.38f),
            _ => new Color(0.60f, 0.38f, 0.20f)
        };
        Color barkDark  = species switch
        {
            2 => new Color(0.48f, 0.48f, 0.50f),
            4 => new Color(0.20f, 0.14f, 0.08f),
            5 => new Color(0.16f, 0.08f, 0.08f),
            6 => new Color(0.36f, 0.37f, 0.36f),
            7 => new Color(0.16f, 0.14f, 0.09f),
            8 => new Color(0.13f, 0.08f, 0.17f),
            _ => new Color(0.30f, 0.17f, 0.08f)
        };

        Color leafHi = species switch
        {
            1 => new Color(0.28f, 0.72f, 0.36f),
            2 => new Color(0.58f, 0.92f, 0.38f),
            3 => new Color(1.00f, 0.70f, 0.22f),
            4 => new Color(0.24f, 0.82f, 0.28f),
            5 => new Color(1.00f, 0.78f, 0.89f),
            6 => new Color(0.84f, 0.87f, 0.84f),
            7 => new Color(0.42f, 0.60f, 0.24f),
            8 => new Color(0.58f, 0.34f, 0.82f),
            _ => new Color(0.42f, 0.88f, 0.32f)
        };
        Color leafLo = species switch
        {
            1 => new Color(0.09f, 0.34f, 0.16f),
            2 => new Color(0.20f, 0.54f, 0.16f),
            3 => new Color(0.62f, 0.24f, 0.06f),
            4 => new Color(0.06f, 0.40f, 0.11f),
            5 => new Color(0.82f, 0.36f, 0.58f),
            6 => new Color(0.46f, 0.50f, 0.48f),
            7 => new Color(0.15f, 0.28f, 0.10f),
            8 => new Color(0.20f, 0.09f, 0.34f),
            _ => new Color(0.14f, 0.46f, 0.14f)
        };

        // Gundukan tanah mungil di akar sapling
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.66f), new Vector2(0.42f, 0.15f), 0f, soilLight, soilDark);

        // Batang muda utama melengkung organik
        PaintCurvedArc(buf, s, new Vector2(-0.02f, -0.64f), new Vector2(-0.08f, -0.18f), new Vector2(0.03f, 0.28f),
            species == 4 ? 0.090f : 0.072f, barkLight, barkDark);

        // Ranting samping mungil
        PaintShadedCapsule(buf, s, new Vector2(-0.02f, -0.20f), new Vector2(0.30f, 0.06f), 0.044f, barkLight, barkDark);

        if (species == 1)
        {
            // Pinus: 3 susun tajuk cemara kerucut berjarum halus
            PaintShadedEllipse(buf, s, new Vector2(0.02f, -0.02f), new Vector2(0.46f, 0.22f), 0f, leafHi, leafLo);
            PaintShadedEllipse(buf, s, new Vector2(0.02f,  0.22f), new Vector2(0.36f, 0.22f), 0f, leafHi, leafLo);
            PaintShadedEllipse(buf, s, new Vector2(0.02f,  0.48f), new Vector2(0.20f, 0.24f), 0f, leafHi * 1.06f, leafLo);
        }
        else if (species == 4)
        {
            // Jungle: tajuk payung tropis lebar hijau zamrud pekat + ranting sulur
            PaintShadedEllipse(buf, s, new Vector2(-0.24f, 0.24f), new Vector2(0.30f, 0.20f),  0.15f, leafHi, leafLo);
            PaintShadedEllipse(buf, s, new Vector2( 0.26f, 0.22f), new Vector2(0.30f, 0.20f), -0.15f, leafHi, leafLo);
            PaintShadedEllipse(buf, s, new Vector2( 0.00f, 0.38f), new Vector2(0.40f, 0.24f),  0.00f, leafHi * 1.06f, leafLo);
        }
        else if (species == 5)
        {
            // Sakura: tajuk kelopak bunga merah muda mekar + kelopak berguguran
            PaintRadialGlow(buf, s, new Vector2(0f, 0.24f), 0.62f, new Color(1f, 0.62f, 0.80f, 0.22f));
            PaintShadedCircle(buf, s, new Vector2(-0.28f, 0.20f), 0.24f, leafHi, leafLo);
            PaintShadedCircle(buf, s, new Vector2( 0.28f, 0.14f), 0.22f, leafHi, leafLo);
            PaintShadedCircle(buf, s, new Vector2( 0.00f, 0.38f), 0.30f, new Color(1f, 0.88f, 0.94f), leafLo);
            PaintShadedCircle(buf, s, new Vector2(-0.36f, -0.22f), 0.055f, new Color(1f, 0.82f, 0.92f), leafLo);
            PaintShadedCircle(buf, s, new Vector2( 0.38f, -0.14f), 0.050f, new Color(1f, 0.82f, 0.92f), leafLo);
        }
        else if (species == 6 || species == 7)
        {
            // Pale Oak & Swamp Willow: tajuk melebar + sulur lumut / sulur rawa menggantung
            PaintShadedEllipse(buf, s, new Vector2(-0.24f, 0.22f), new Vector2(0.28f, 0.20f),  0.10f, leafHi, leafLo);
            PaintShadedEllipse(buf, s, new Vector2( 0.26f, 0.20f), new Vector2(0.28f, 0.20f), -0.10f, leafHi, leafLo);
            PaintShadedEllipse(buf, s, new Vector2( 0.00f, 0.38f), new Vector2(0.38f, 0.24f),  0.00f, leafHi * 1.04f, leafLo);
            PaintShadedCapsule(buf, s, new Vector2(-0.32f, 0.14f), new Vector2(-0.34f, -0.24f), 0.045f, leafHi, leafLo);
            PaintShadedCapsule(buf, s, new Vector2( 0.32f, 0.12f), new Vector2( 0.35f, -0.22f), 0.042f, leafHi, leafLo);
            PaintShadedCapsule(buf, s, new Vector2( 0.12f, 0.10f), new Vector2( 0.14f, -0.16f), 0.036f, leafHi, leafLo);
        }
        else if (species == 8)
        {
            // Goblin Cursed Tree: tajuk ungu gelap + pendaran spora hijau-zamrud beracun
            PaintRadialGlow(buf, s, new Vector2(0f, 0.26f), 0.65f, new Color(0.28f, 0.92f, 0.48f, 0.22f));
            PaintShadedCircle(buf, s, new Vector2(-0.26f, 0.18f), 0.24f, leafHi, leafLo);
            PaintShadedCircle(buf, s, new Vector2( 0.26f, 0.16f), 0.22f, leafHi, leafLo);
            PaintShadedCircle(buf, s, new Vector2( 0.00f, 0.38f), 0.28f, new Color(0.32f, 0.90f, 0.50f), new Color(0.18f, 0.10f, 0.32f));
        }
        else
        {
            // Oak / Birch / Autumn: 4 gumpalan daun rimbun + tunas pucuk bercahaya
            PaintShadedCircle(buf, s, new Vector2(-0.24f, 0.16f), 0.24f, leafHi, leafLo);
            PaintShadedCircle(buf, s, new Vector2( 0.28f, 0.12f), 0.23f, leafHi, leafLo);
            PaintShadedCircle(buf, s, new Vector2( 0.02f, 0.36f), 0.28f, leafHi * 1.05f, leafLo);
            PaintShadedEllipse(buf, s, new Vector2(-0.18f, 0.48f), new Vector2(0.14f, 0.08f), -0.4f,
                Color.Lerp(leafHi, Color.white, 0.38f), leafHi);
        }
    }

    private static void DrawTropicalPalmSapling(Color[] buf, int s)
    {
        Color stemHi = new Color(0.62f, 0.44f, 0.24f);
        Color stemLo = new Color(0.32f, 0.20f, 0.10f);
        Color frondHi = new Color(0.34f, 0.86f, 0.32f);
        Color frondLo = new Color(0.10f, 0.48f, 0.16f);
        Color cocoHi = new Color(0.54f, 0.34f, 0.16f);
        Color cocoLo = new Color(0.24f, 0.14f, 0.06f);

        // Gundukan pasir pantai + batang kelapa melengkung
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.62f), new Vector2(0.44f, 0.14f), 0f, new Color(0.86f, 0.78f, 0.54f), new Color(0.56f, 0.48f, 0.28f));
        PaintCurvedArc(buf, s, new Vector2(-0.04f, -0.58f), new Vector2(-0.10f, -0.14f), new Vector2(0.04f, 0.20f), 0.082f, stemHi, stemLo);

        // 5 pelepah daun kelapa melengkung lebar
        PaintShadedEllipse(buf, s, new Vector2(-0.34f,  0.26f), new Vector2(0.38f, 0.11f),  0.46f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.36f,  0.28f), new Vector2(0.38f, 0.11f), -0.42f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2(-0.20f,  0.50f), new Vector2(0.32f, 0.10f),  0.90f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.24f,  0.52f), new Vector2(0.32f, 0.10f), -0.86f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.03f,  0.56f), new Vector2(0.12f, 0.28f),  0.04f, frondHi, frondLo);

        // 2 buah kelapa mungil di pangkal pelepah
        PaintShadedCircle(buf, s, new Vector2(-0.07f, 0.10f), 0.095f, cocoHi, cocoLo);
        PaintShadedCircle(buf, s, new Vector2( 0.10f, 0.12f), 0.090f, cocoHi, cocoLo);
    }

    private static void DrawCocoaBeans(Color[] buf, int s)
    {
        Color hi = new Color(0.68f, 0.34f, 0.16f);
        Color lo = new Color(0.28f, 0.12f, 0.04f);
        PaintRadialGlow(buf, s, Vector2.zero, 0.72f, new Color(0.75f, 0.38f, 0.14f, 0.25f));
        PaintShadedEllipse(buf, s, new Vector2(-0.24f, -0.06f), new Vector2(0.22f, 0.34f),  0.42f, hi, lo);
        PaintShadedEllipse(buf, s, new Vector2( 0.24f,  0.12f), new Vector2(0.20f, 0.31f), -0.45f, hi, lo);
        PaintShadedEllipse(buf, s, new Vector2( 0.04f, -0.22f), new Vector2(0.22f, 0.32f), -0.12f, Color.Lerp(hi, Color.white, 0.12f), lo);
        PaintShadedEllipse(buf, s, new Vector2(-0.02f, -0.18f), new Vector2(0.06f, 0.18f), -0.12f, Color.Lerp(hi, new Color(1f, 0.85f, 0.65f), 0.5f), hi);
    }

    private static void DrawDatePalmSapling(Color[] buf, int s)
    {
        Color stemHi = new Color(0.64f, 0.48f, 0.28f);
        Color stemLo = new Color(0.34f, 0.22f, 0.12f);
        Color frondHi = new Color(0.46f, 0.84f, 0.28f);
        Color frondLo = new Color(0.16f, 0.48f, 0.14f);
        Color dateGold = new Color(0.95f, 0.68f, 0.18f);

        // Gundukan tanah oasis + batang palem kurma mungil
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.62f), new Vector2(0.44f, 0.14f), 0f, new Color(0.44f, 0.34f, 0.20f), new Color(0.22f, 0.16f, 0.09f));
        PaintShadedCapsule(buf, s, new Vector2(-0.02f, -0.58f), new Vector2(0.03f, 0.16f), 0.09f, stemHi, stemLo);

        // Pelepah daun kurma melengkung 5 arah
        PaintShadedEllipse(buf, s, new Vector2(-0.34f,  0.26f), new Vector2(0.36f, 0.11f),  0.48f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.36f,  0.28f), new Vector2(0.36f, 0.11f), -0.44f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2(-0.22f,  0.50f), new Vector2(0.30f, 0.10f),  0.92f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.24f,  0.52f), new Vector2(0.30f, 0.10f), -0.88f, frondHi, frondLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.02f,  0.56f), new Vector2(0.12f, 0.28f),  0.04f, frondHi, frondLo);

        // Titik buah kurma mungil di pangkal pelepah
        PaintShadedEllipse(buf, s, new Vector2(-0.08f, 0.06f), new Vector2(0.08f, 0.10f), 0.15f, dateGold, new Color(0.56f, 0.28f, 0.08f));
        PaintShadedEllipse(buf, s, new Vector2( 0.10f, 0.08f), new Vector2(0.08f, 0.10f), -0.15f, dateGold, new Color(0.56f, 0.28f, 0.08f));
    }

    private static void DrawDateFruit(Color[] buf, int s)
    {
        Color stemHi = new Color(0.86f, 0.70f, 0.24f);
        Color stemLo = new Color(0.54f, 0.38f, 0.10f);
        Color dateHi = new Color(0.84f, 0.44f, 0.14f);
        Color dateLo = new Color(0.38f, 0.15f, 0.04f);
        Color spec   = new Color(1.00f, 0.84f, 0.50f);

        PaintRadialGlow(buf, s, Vector2.zero, 0.74f, new Color(0.95f, 0.62f, 0.20f, 0.26f));
        // Tangkai tandan kurma keemasan di atas
        PaintShadedCapsule(buf, s, new Vector2(0f, 0.64f), new Vector2(-0.22f, 0.26f), 0.045f, stemHi, stemLo);
        PaintShadedCapsule(buf, s, new Vector2(0f, 0.64f), new Vector2( 0.22f, 0.26f), 0.045f, stemHi, stemLo);
        PaintShadedCapsule(buf, s, new Vector2(0f, 0.64f), new Vector2( 0.00f, 0.14f), 0.045f, stemHi, stemLo);

        // 4 butir buah kurma lonjong mengkilap
        PaintShadedEllipse(buf, s, new Vector2(-0.28f,  0.04f), new Vector2(0.19f, 0.28f),  0.22f, dateHi, dateLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.28f,  0.06f), new Vector2(0.19f, 0.28f), -0.22f, dateHi, dateLo);
        PaintShadedEllipse(buf, s, new Vector2(-0.08f, -0.26f), new Vector2(0.20f, 0.30f),  0.10f, Color.Lerp(dateHi, spec, 0.18f), dateLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.16f, -0.22f), new Vector2(0.19f, 0.28f), -0.14f, dateHi, dateLo);
        // Kilau madu kurma
        PaintShadedEllipse(buf, s, new Vector2(-0.14f, -0.20f), new Vector2(0.05f, 0.13f),  0.10f, spec, dateHi);
    }

    private static void DrawMelonSlice(Color[] buf, int s)
    {
        Color rindDark  = new Color(0.12f, 0.44f, 0.14f);
        Color rindLight = new Color(0.32f, 0.72f, 0.26f);
        Color pithCol   = new Color(0.78f, 0.94f, 0.68f);
        Color fleshHi   = new Color(0.98f, 0.32f, 0.34f);
        Color fleshLo   = new Color(0.76f, 0.12f, 0.18f);
        Color seedCol   = new Color(0.14f, 0.10f, 0.08f);

        PaintRadialGlow(buf, s, new Vector2(0f, -0.04f), 0.78f, new Color(0.96f, 0.30f, 0.34f, 0.24f));

        // Kulit hijau gelap luar melengkung (bawah) & lapisan putih pucat tipis
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.10f), new Vector2(0.74f, 0.46f), -0.12f, rindLight, rindDark);
        PaintShadedEllipse(buf, s, new Vector2(-0.01f, -0.05f), new Vector2(0.68f, 0.40f), -0.12f, pithCol, rindLight);

        // Daging buah merah semangka berbentuk irisan penuh
        for (int y = 0; y < s; y++)
        {
            float ny = (y / (float)(s - 1)) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = (x / (float)(s - 1)) * 2f - 1f;
                // Putar ringan -0.12 rad agar irisan tampak dinamis
                float ca = Mathf.Cos(0.12f);
                float sa = Mathf.Sin(0.12f);
                float rx = nx * ca - ny * sa;
                float ry = nx * sa + ny * ca;

                // Potongan segitiga bulat di bagian atas (puncak y = +0.52, dasar busur di bawah)
                if (ry > 0.50f || ry < -0.44f) continue;
                float widthAtY = Mathf.Lerp(0.06f, 0.65f, Mathf.InverseLerp(0.50f, -0.32f, ry));
                if (Mathf.Abs(rx) > widthAtY) continue;

                float radial = Mathf.Sqrt(rx * rx + (ry + 0.14f) * (ry + 0.14f));
                if (ry < -0.18f && radial > 0.56f) continue;

                float shade = Mathf.Clamp01(0.62f - rx * 0.25f + (ry + 0.2f) * 0.35f);
                Color col = Color.Lerp(fleshLo, fleshHi, shade);
                buf[y * s + x] = Color.Lerp(buf[y * s + x], new Color(col.r, col.g, col.b, 1f), 0.96f);
            }
        }

        // Biji-biji hitam kecil & kilau segar berair
        PaintShadedEllipse(buf, s, new Vector2(-0.22f,  0.00f), new Vector2(0.036f, 0.056f),  0.30f, new Color(0.28f, 0.22f, 0.18f), seedCol);
        PaintShadedEllipse(buf, s, new Vector2(-0.04f,  0.14f), new Vector2(0.034f, 0.054f),  0.05f, new Color(0.28f, 0.22f, 0.18f), seedCol);
        PaintShadedEllipse(buf, s, new Vector2( 0.16f,  0.04f), new Vector2(0.036f, 0.056f), -0.25f, new Color(0.28f, 0.22f, 0.18f), seedCol);
        PaintShadedEllipse(buf, s, new Vector2( 0.04f, -0.10f), new Vector2(0.035f, 0.055f),  0.12f, new Color(0.28f, 0.22f, 0.18f), seedCol);
        PaintShadedEllipse(buf, s, new Vector2(-0.14f,  0.22f), new Vector2(0.05f,  0.11f),   0.35f, new Color(1.00f, 0.80f, 0.82f), fleshHi);
    }

    private static void DrawMelonSeeds(Color[] buf, int s)
    {
        Color seedHi = new Color(0.32f, 0.24f, 0.14f);
        Color seedLo = new Color(0.10f, 0.08f, 0.05f);
        Color leafHi = new Color(0.40f, 0.84f, 0.28f);
        Color leafLo = new Color(0.16f, 0.46f, 0.12f);

        PaintRadialGlow(buf, s, Vector2.zero, 0.72f, new Color(0.36f, 0.78f, 0.28f, 0.20f));
        // Helai daun sulur mungil di pojok atas
        PaintShadedEllipse(buf, s, new Vector2( 0.28f, 0.36f), new Vector2(0.22f, 0.10f), -0.45f, leafHi, leafLo);
        PaintShadedEllipse(buf, s, new Vector2(-0.24f, 0.34f), new Vector2(0.18f, 0.09f),  0.55f, leafHi, leafLo);

        // 5 butir benih semangka pipih berujung lancip
        PaintShadedEllipse(buf, s, new Vector2(-0.28f,  0.02f), new Vector2(0.11f, 0.19f),  0.34f, seedHi, seedLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.26f,  0.04f), new Vector2(0.11f, 0.19f), -0.32f, seedHi, seedLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.00f,  0.14f), new Vector2(0.11f, 0.20f),  0.04f, seedHi, seedLo);
        PaintShadedEllipse(buf, s, new Vector2(-0.12f, -0.26f), new Vector2(0.11f, 0.19f),  0.22f, seedHi, seedLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.15f, -0.24f), new Vector2(0.11f, 0.19f), -0.20f, seedHi, seedLo);
    }

    private static void DrawBambooItem(Color[] buf, int s)
    {
        Color stalkHi = new Color(0.56f, 0.86f, 0.28f);
        Color stalkLo = new Color(0.20f, 0.46f, 0.10f);
        Color nodeCol = new Color(0.14f, 0.30f, 0.06f);
        Color leafHi  = new Color(0.42f, 0.88f, 0.26f);
        Color leafLo  = new Color(0.14f, 0.44f, 0.10f);

        // Dua batang bambu beruas miring + helai daun bambu lancip
        for (int i = 0; i < 3; i++)
        {
            float y0 = -0.58f + i * 0.40f;
            float x0 = -0.14f + i * 0.10f;
            PaintShadedCapsule(buf, s, new Vector2(x0, y0), new Vector2(x0 + 0.08f, y0 + 0.34f), 0.10f, stalkHi, stalkLo);
            PaintShadedCapsule(buf, s, new Vector2(x0 - 0.02f, y0 + 0.34f), new Vector2(x0 + 0.10f, y0 + 0.38f), 0.03f, stalkHi * 1.1f, nodeCol);
        }
        PaintShadedEllipse(buf, s, new Vector2( 0.26f,  0.22f), new Vector2(0.28f, 0.09f),  0.42f, leafHi, leafLo);
        PaintShadedEllipse(buf, s, new Vector2(-0.34f, -0.02f), new Vector2(0.26f, 0.08f), -0.45f, leafHi, leafLo);
        PaintShadedEllipse(buf, s, new Vector2( 0.22f,  0.50f), new Vector2(0.22f, 0.08f),  0.65f, leafHi, leafLo);
    }

    private static void DrawIngot(Color[] buf, int s, Color hi, Color lo)
    {
        PaintRadialGlow(buf, s, new Vector2(0f, 0.04f), 0.80f, new Color(hi.r, hi.g, hi.b, 0.28f));
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.06f), new Vector2(0.66f, 0.34f), 0.14f, -0.22f, hi, lo);
        PaintShadedRoundBox(buf, s, new Vector2(-0.02f, 0.04f), new Vector2(0.54f, 0.22f), 0.11f, -0.22f, Color.Lerp(hi, Color.white, 0.42f), hi);
        PaintShadedCapsule(buf, s, new Vector2(-0.28f, 0.16f), new Vector2(0.18f, 0.04f), 0.045f, Color.white, Color.Lerp(hi, Color.white, 0.3f));
    }

    private static void DrawNugget(Color[] buf, int s, Color hi, Color lo)
    {
        PaintShadedEllipse(buf, s, new Vector2(-0.18f, -0.10f), new Vector2(0.28f, 0.22f), 0.3f, hi, lo);
        PaintShadedEllipse(buf, s, new Vector2( 0.22f,  0.14f), new Vector2(0.26f, 0.20f), -0.4f, hi, lo);
        PaintShadedEllipse(buf, s, new Vector2( 0.04f, -0.24f), new Vector2(0.22f, 0.16f), 0.1f, hi * 0.95f, lo);
    }

    private static void DrawStick(Color[] buf, int s)
    {
        PaintShadedCapsule(buf, s, new Vector2(-0.62f, -0.62f), new Vector2(0.62f, 0.62f), 0.095f,
            new Color(0.72f, 0.48f, 0.24f), new Color(0.36f, 0.20f, 0.09f));
        PaintShadedCapsule(buf, s, new Vector2(-0.40f, -0.26f), new Vector2(0.40f, 0.54f), 0.075f,
            new Color(0.66f, 0.42f, 0.20f), new Color(0.32f, 0.18f, 0.08f));
    }

    private static void DrawPaper(Color[] buf, int s)
    {
        PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.56f, 0.68f), 0.12f, -0.08f,
            new Color(0.98f, 0.96f, 0.90f), new Color(0.74f, 0.70f, 0.62f));
        for (int i = -1; i <= 1; i++)
            PaintShadedCapsule(buf, s, new Vector2(-0.32f, i * 0.22f), new Vector2(0.30f, i * 0.22f - 0.04f), 0.03f,
                new Color(0.58f, 0.56f, 0.52f), new Color(0.42f, 0.40f, 0.36f));
    }

    private static void DrawBook(Color[] buf, int s)
    {
        PaintShadedRoundBox(buf, s, new Vector2(0.04f, -0.04f), new Vector2(0.54f, 0.66f), 0.10f, 0f,
            new Color(0.95f, 0.92f, 0.84f), new Color(0.72f, 0.68f, 0.58f));
        PaintShadedRoundBox(buf, s, new Vector2(-0.04f, 0.02f), new Vector2(0.52f, 0.64f), 0.10f, 0f,
            new Color(0.72f, 0.42f, 0.20f), new Color(0.40f, 0.20f, 0.08f));
        PaintShadedCapsule(buf, s, new Vector2(-0.18f, 0.24f), new Vector2(0.24f, 0.24f), 0.045f,
            new Color(0.96f, 0.80f, 0.30f), new Color(0.62f, 0.44f, 0.12f));
    }

    private static void DrawCubeBlock(Color[] buf, int s, Color hi, Color lo, bool border)
    {
        if (border)
            PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.66f, 0.66f), 0.14f, 0f, lo, Color.Lerp(lo, Color.black, 0.35f));
        PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.58f, 0.58f), 0.12f, 0f, hi, lo);
        PaintShadedCapsule(buf, s, new Vector2(-0.42f, 0.36f), new Vector2(0.42f, 0.36f), 0.055f,
            Color.Lerp(hi, Color.white, 0.32f), hi);
    }

    private static void DrawRod(Color[] buf, int s, Color hi, Color lo)
    {
        PaintRadialGlow(buf, s, Vector2.zero, 0.80f, new Color(hi.r, hi.g, hi.b, 0.34f));
        PaintShadedCapsule(buf, s, new Vector2(-0.62f, -0.62f), new Vector2(0.62f, 0.62f), 0.10f, hi, lo);
        PaintShadedCircle(buf, s, new Vector2(0f, 0f), 0.18f, Color.white, hi);
    }

    private static void DrawOrb(Color[] buf, int s, Color hi, Color lo)
    {
        PaintRadialGlow(buf, s, Vector2.zero, 0.88f, new Color(hi.r, hi.g, hi.b, 0.40f));
        PaintShadedCircle(buf, s, Vector2.zero, 0.56f, hi, lo);
        PaintShadedEllipse(buf, s, new Vector2(-0.16f, 0.22f), new Vector2(0.20f, 0.10f), 0.45f, Color.white, hi);
    }

    private static void DrawDustPile(Color[] buf, int s, Color hi, Color lo)
    {
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.20f), new Vector2(0.62f, 0.32f), 0f, hi, lo);
        PaintShadedEllipse(buf, s, new Vector2(0f, 0.08f), new Vector2(0.40f, 0.28f), 0f, Color.Lerp(hi, Color.white, 0.22f), lo);
    }

    private static void DrawCookie(Color[] buf, int s)
    {
        PaintShadedCircle(buf, s, Vector2.zero, 0.58f, new Color(0.86f, 0.60f, 0.30f), new Color(0.54f, 0.32f, 0.12f));
        Vector2[] chips = { new(-0.22f, 0.18f), new(0.24f, 0.22f), new(-0.08f, -0.24f), new(0.26f, -0.14f), new(0f, 0.04f) };
        for (int i = 0; i < chips.Length; i++)
            PaintShadedCircle(buf, s, chips[i], 0.08f, new Color(0.32f, 0.16f, 0.08f), new Color(0.16f, 0.08f, 0.04f));
    }

    private static void DrawCake(Color[] buf, int s)
    {
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.18f), new Vector2(0.68f, 0.36f), 0.12f, 0f,
            new Color(0.88f, 0.62f, 0.32f), new Color(0.56f, 0.34f, 0.14f));
        PaintShadedRoundBox(buf, s, new Vector2(0f, 0.12f), new Vector2(0.64f, 0.22f), 0.10f, 0f,
            new Color(1.00f, 0.98f, 0.95f), new Color(0.84f, 0.80f, 0.76f));
        PaintShadedCircle(buf, s, new Vector2(-0.22f, 0.36f), 0.10f, new Color(0.96f, 0.20f, 0.24f), new Color(0.58f, 0.06f, 0.08f));
        PaintShadedCircle(buf, s, new Vector2( 0.20f, 0.36f), 0.10f, new Color(0.96f, 0.20f, 0.24f), new Color(0.58f, 0.06f, 0.08f));
    }

    private static void DrawBowlStew(Color[] buf, int s)
    {
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.16f), new Vector2(0.64f, 0.42f), 0f,
            new Color(0.64f, 0.40f, 0.20f), new Color(0.32f, 0.18f, 0.08f));
        PaintShadedEllipse(buf, s, new Vector2(0f, 0.04f), new Vector2(0.54f, 0.24f), 0f,
            new Color(0.48f, 0.84f, 0.38f), new Color(0.24f, 0.52f, 0.18f));
    }

    private static void DrawBundle(Color[] buf, int s)
    {
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.12f), new Vector2(0.54f, 0.58f), 0f,
            new Color(0.76f, 0.48f, 0.24f), new Color(0.42f, 0.24f, 0.10f));
        PaintShadedCapsule(buf, s, new Vector2(-0.32f, 0.26f), new Vector2(0.32f, 0.26f), 0.06f,
            new Color(0.94f, 0.86f, 0.64f), new Color(0.64f, 0.52f, 0.30f));
        PaintShadedEllipse(buf, s, new Vector2(0f, 0.46f), new Vector2(0.34f, 0.16f), 0f,
            new Color(0.84f, 0.54f, 0.28f), new Color(0.50f, 0.28f, 0.12f));
    }

    private static void DrawNameTag(Color[] buf, int s)
    {
        PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.64f, 0.38f), 0.10f, 0.42f,
            new Color(0.92f, 0.86f, 0.72f), new Color(0.62f, 0.54f, 0.40f));
        PaintShadedCircle(buf, s, new Vector2(0.32f, 0.16f), 0.09f, new Color(0.76f, 0.80f, 0.88f), new Color(0.36f, 0.40f, 0.46f));
    }

    private static void DrawHarness(Color[] buf, int s)
    {
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.06f), new Vector2(0.64f, 0.44f), 0.16f, 0f,
            new Color(0.76f, 0.44f, 0.22f), new Color(0.42f, 0.22f, 0.10f));
        PaintShadedRoundBox(buf, s, new Vector2(-0.24f, 0.16f), new Vector2(0.18f, 0.14f), 0.04f, 0f,
            new Color(0.72f, 0.94f, 1.0f), new Color(0.34f, 0.64f, 0.86f));
        PaintShadedRoundBox(buf, s, new Vector2( 0.24f, 0.16f), new Vector2(0.18f, 0.14f), 0.04f, 0f,
            new Color(0.72f, 0.94f, 1.0f), new Color(0.34f, 0.64f, 0.86f));
    }

    private static void DrawCompassClock(Color[] buf, int s, bool isCompass)
    {
        Color ringHi = isCompass ? new Color(0.84f, 0.88f, 0.94f) : new Color(1.00f, 0.84f, 0.24f);
        Color ringLo = isCompass ? new Color(0.42f, 0.46f, 0.54f) : new Color(0.62f, 0.40f, 0.06f);
        PaintShadedCircle(buf, s, Vector2.zero, 0.64f, ringHi, ringLo);
        PaintShadedCircle(buf, s, Vector2.zero, 0.46f,
            isCompass ? new Color(0.16f, 0.20f, 0.28f) : new Color(0.24f, 0.52f, 0.92f),
            isCompass ? new Color(0.06f, 0.08f, 0.12f) : new Color(0.08f, 0.14f, 0.34f));
        if (isCompass)
            PaintShadedCapsule(buf, s, new Vector2(-0.18f, -0.18f), new Vector2(0.26f, 0.26f), 0.055f, new Color(1f, 0.24f, 0.24f), new Color(0.62f, 0.06f, 0.08f));
        else
            PaintShadedCircle(buf, s, new Vector2(0.12f, 0.16f), 0.14f, new Color(1.0f, 0.92f, 0.34f), new Color(0.92f, 0.64f, 0.12f));
    }

    private static void DrawRopeLead(Color[] buf, int s)
    {
        PaintCurvedArc(buf, s, new Vector2(-0.52f, 0.44f), new Vector2(0f, -0.44f), new Vector2(0.52f, 0.44f), 0.075f,
            new Color(0.84f, 0.66f, 0.38f), new Color(0.48f, 0.34f, 0.16f));
        PaintShadedCircle(buf, s, new Vector2(0f, 0.18f), 0.18f, new Color(0.88f, 0.70f, 0.42f), new Color(0.50f, 0.36f, 0.18f));
    }

    private static void DrawLantern(Color[] buf, int s, Color frameCol, Color flameCol)
    {
        PaintRadialGlow(buf, s, Vector2.zero, 0.80f, new Color(flameCol.r, flameCol.g, flameCol.b, 0.36f));
        PaintCurvedArc(buf, s, new Vector2(-0.18f, 0.42f), new Vector2(0f, 0.72f), new Vector2(0.18f, 0.42f), 0.045f, frameCol, frameCol * 0.5f);
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.06f), new Vector2(0.44f, 0.56f), 0.10f, 0f, frameCol, frameCol * 0.45f);
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.06f), new Vector2(0.30f, 0.38f), 0.06f, 0f, flameCol, flameCol * 0.65f);
    }

    private static void DrawCampfire(Color[] buf, int s)
    {
        PaintRadialGlow(buf, s, new Vector2(0f, 0.18f), 0.78f, new Color(1.0f, 0.50f, 0.12f, 0.42f));
        PaintShadedCapsule(buf, s, new Vector2(-0.58f, -0.48f), new Vector2(0.58f, -0.26f), 0.10f, new Color(0.54f, 0.34f, 0.16f), new Color(0.28f, 0.16f, 0.06f));
        PaintShadedCapsule(buf, s, new Vector2(-0.58f, -0.26f), new Vector2(0.58f, -0.48f), 0.10f, new Color(0.54f, 0.34f, 0.16f), new Color(0.28f, 0.16f, 0.06f));
        PaintTeardrop(buf, s, new Vector2(0f, 0.08f), 0.34f, 0.54f, new Color(1.0f, 0.42f, 0.08f), new Color(1.0f, 0.88f, 0.28f));
    }

    private static void DrawChest(Color[] buf, int s, Color hi, Color lo)
    {
        PaintShadedRoundBox(buf, s, Vector2.zero, new Vector2(0.66f, 0.58f), 0.12f, 0f, hi, lo);
        PaintShadedCapsule(buf, s, new Vector2(-0.60f, 0.10f), new Vector2(0.60f, 0.10f), 0.045f, lo, Color.black);
        PaintShadedRoundBox(buf, s, new Vector2(0f, 0.06f), new Vector2(0.14f, 0.18f), 0.04f, 0f,
            new Color(0.94f, 0.88f, 0.74f), new Color(0.58f, 0.52f, 0.40f));
    }

    private static void DrawBed(Color[] buf, int s, Color blanketCol)
    {
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.24f), new Vector2(0.70f, 0.24f), 0.08f, 0f,
            new Color(0.64f, 0.42f, 0.20f), new Color(0.36f, 0.22f, 0.10f));
        PaintShadedRoundBox(buf, s, new Vector2(-0.42f, 0.04f), new Vector2(0.20f, 0.16f), 0.06f, 0f,
            Color.white, new Color(0.76f, 0.78f, 0.84f));
        PaintShadedRoundBox(buf, s, new Vector2(0.16f, 0.02f), new Vector2(0.48f, 0.20f), 0.08f, 0f,
            blanketCol, blanketCol * 0.58f);
    }

    private static void DrawWoodLogs(Color[] buf, int s)
    {
        // 3 batang kayu bulat tersusun piramida dengan penampang serat kayu halus
        Vector2[] centers = { new Vector2(-0.28f, -0.22f), new Vector2(0.26f, -0.22f), new Vector2(-0.01f, 0.20f) };
        for (int i = 0; i < centers.Length; i++)
        {
            Vector2 c = centers[i];
            PaintShadedCapsule(buf, s, c + new Vector2(-0.24f, -0.10f), c + new Vector2(0.24f, 0.10f), 0.23f,
                new Color(0.56f, 0.35f, 0.18f), new Color(0.28f, 0.16f, 0.07f));
            // Penampang potong kayu (lingkaran pucat + cincin dalam)
            PaintShadedCircle(buf, s, c + new Vector2(0.22f, 0.09f), 0.21f, new Color(0.88f, 0.72f, 0.48f), new Color(0.62f, 0.44f, 0.24f));
            PaintShadedCircle(buf, s, c + new Vector2(0.22f, 0.09f), 0.10f, new Color(0.72f, 0.52f, 0.30f), new Color(0.54f, 0.36f, 0.18f));
        }
    }

    private static void DrawStoneCluster(Color[] buf, int s, bool hasIronVeins, Color? oreLightCol = null, Color? oreDarkCol = null)
    {
        Color light = hasIronVeins ? new Color(0.58f, 0.60f, 0.65f) : new Color(0.72f, 0.74f, 0.78f);
        Color dark  = hasIronVeins ? new Color(0.25f, 0.27f, 0.32f) : new Color(0.36f, 0.38f, 0.43f);
        PaintShadedEllipse(buf, s, new Vector2(-0.18f, -0.12f), new Vector2(0.46f, 0.42f), 0.25f, light, dark);
        PaintShadedEllipse(buf, s, new Vector2(0.24f, -0.18f), new Vector2(0.38f, 0.34f), -0.30f, light * 0.92f, dark);
        PaintShadedEllipse(buf, s, new Vector2(0.06f, 0.22f), new Vector2(0.42f, 0.36f), 0.12f, light * 1.05f, dark);

        if (hasIronVeins)
        {
            Color ol = oreLightCol ?? new Color(0.95f, 0.74f, 0.50f);
            Color od = oreDarkCol  ?? new Color(0.58f, 0.36f, 0.20f);
            // Urat bijih mineral berkilau tertanam alami pada batu
            Vector2[] nuggets = { new Vector2(-0.22f, -0.02f), new Vector2(0.18f, 0.24f), new Vector2(0.24f, -0.18f), new Vector2(-0.04f, -0.28f) };
            for (int i = 0; i < nuggets.Length; i++)
            {
                PaintShadedEllipse(buf, s, nuggets[i], new Vector2(0.13f, 0.09f), i * 0.7f, ol, od);
            }
        }
    }

    private static void DrawWheatSheaf(Color[] buf, int s)
    {
        for (int i = -2; i <= 2; i++)
        {
            float spread = i * 0.16f;
            PaintShadedCapsule(buf, s, new Vector2(spread * 0.55f, -0.68f), new Vector2(spread * 1.15f, 0.52f), 0.042f,
                new Color(0.95f, 0.80f, 0.28f), new Color(0.64f, 0.48f, 0.12f));
            // Bulir gandum keemasan di pucuk
            PaintShadedEllipse(buf, s, new Vector2(spread * 1.25f, 0.48f - Mathf.Abs(i) * 0.04f), new Vector2(0.10f, 0.24f), -spread * 0.5f,
                new Color(1.0f, 0.90f, 0.38f), new Color(0.76f, 0.56f, 0.14f));
        }
        // Pita merah pengikat berkas gandum
        PaintShadedCapsule(buf, s, new Vector2(-0.26f, -0.18f), new Vector2(0.26f, -0.18f), 0.068f,
            new Color(0.88f, 0.24f, 0.20f), new Color(0.48f, 0.10f, 0.08f));
    }

    private static void DrawBreadLoaf(Color[] buf, int s)
    {
        PaintShadedEllipse(buf, s, new Vector2(0f, -0.06f), new Vector2(0.68f, 0.44f), -0.18f,
            new Color(0.94f, 0.68f, 0.30f), new Color(0.54f, 0.30f, 0.10f));
        // Guratan panggangan roti hangat
        for (int i = -1; i <= 1; i++)
        {
            Vector2 c = new Vector2(i * 0.24f, 0.04f - i * 0.04f);
            PaintShadedCapsule(buf, s, c + new Vector2(-0.08f, -0.14f), c + new Vector2(0.10f, 0.14f), 0.036f,
                new Color(1.0f, 0.90f, 0.62f), new Color(0.72f, 0.46f, 0.18f));
        }
    }

    private static void DrawRiverFish(Color[] buf, int s)
    {
        // Sirip ekor
        PaintShadedEllipse(buf, s, new Vector2(-0.56f, -0.12f), new Vector2(0.22f, 0.30f), 0.35f,
            new Color(0.82f, 0.46f, 0.38f), new Color(0.44f, 0.22f, 0.18f));
        // Sirip punggung
        PaintShadedEllipse(buf, s, new Vector2(-0.04f, 0.28f), new Vector2(0.22f, 0.14f), -0.3f,
            new Color(0.78f, 0.42f, 0.34f), new Color(0.42f, 0.20f, 0.16f));
        // Badan ikan salmon melengkung ramping (perak-kebiruan + garis koral)
        PaintShadedEllipse(buf, s, new Vector2(0.06f, 0.02f), new Vector2(0.60f, 0.30f), 0.22f,
            new Color(0.46f, 0.78f, 0.94f), new Color(0.18f, 0.38f, 0.56f));
        PaintShadedEllipse(buf, s, new Vector2(0.08f, -0.04f), new Vector2(0.46f, 0.14f), 0.22f,
            new Color(0.95f, 0.66f, 0.56f), new Color(0.72f, 0.44f, 0.38f));
        // Mata ikan berkilau
        PaintShadedCircle(buf, s, new Vector2(0.44f, 0.14f), 0.068f, Color.white, new Color(0.8f, 0.85f, 0.9f));
        PaintShadedCircle(buf, s, new Vector2(0.46f, 0.14f), 0.036f, new Color(0.06f, 0.08f, 0.12f), Color.black);
    }

    private static void DrawHerbLeaves(Color[] buf, int s)
    {
        PaintRadialGlow(buf, s, Vector2.zero, 0.78f, new Color(0.28f, 0.92f, 0.42f, 0.28f));
        PaintShadedCapsule(buf, s, new Vector2(-0.12f, -0.66f), new Vector2(0.02f, 0.10f), 0.045f,
            new Color(0.32f, 0.72f, 0.26f), new Color(0.14f, 0.38f, 0.12f));
        PaintShadedEllipse(buf, s, new Vector2(-0.26f, 0.08f), new Vector2(0.24f, 0.42f), 0.62f,
            new Color(0.36f, 0.88f, 0.42f), new Color(0.14f, 0.48f, 0.20f));
        PaintShadedEllipse(buf, s, new Vector2(0.26f, 0.18f), new Vector2(0.26f, 0.46f), -0.52f,
            new Color(0.44f, 0.94f, 0.46f), new Color(0.16f, 0.52f, 0.22f));
        PaintShadedEllipse(buf, s, new Vector2(0.02f, 0.42f), new Vector2(0.20f, 0.34f), 0.05f,
            new Color(0.56f, 0.98f, 0.54f), new Color(0.20f, 0.60f, 0.24f));
        PaintShadedCircle(buf, s, new Vector2(0.22f, 0.26f), 0.065f, Color.white, new Color(0.75f, 0.98f, 1f));
    }

    private static void DrawPotionFlask(Color[] buf, int s)
    {
        PaintRadialGlow(buf, s, new Vector2(0f, -0.14f), 0.82f, new Color(1f, 0.18f, 0.28f, 0.34f));
        // Sumbat gabus
        PaintShadedRoundBox(buf, s, new Vector2(0f, 0.62f), new Vector2(0.15f, 0.14f), 0.04f, 0f,
            new Color(0.76f, 0.52f, 0.28f), new Color(0.44f, 0.26f, 0.12f));
        // Leher botol kaca
        PaintShadedRoundBox(buf, s, new Vector2(0f, 0.38f), new Vector2(0.18f, 0.22f), 0.06f, 0f,
            new Color(0.84f, 0.94f, 1.0f), new Color(0.46f, 0.58f, 0.70f));
        // Bibir botol kaca
        PaintShadedCapsule(buf, s, new Vector2(-0.18f, 0.48f), new Vector2(0.18f, 0.48f), 0.055f,
            new Color(0.92f, 0.97f, 1.0f), new Color(0.52f, 0.64f, 0.76f));
        // Tubuh botol bulat kaca + cairan ramuan merah menyala
        PaintShadedCircle(buf, s, new Vector2(0f, -0.16f), 0.50f, new Color(0.82f, 0.92f, 0.98f), new Color(0.40f, 0.50f, 0.62f));
        PaintShadedCircle(buf, s, new Vector2(0f, -0.20f), 0.42f, new Color(1.0f, 0.24f, 0.32f), new Color(0.58f, 0.04f, 0.12f));
        // Kilau kaca putih melengkung
        PaintShadedEllipse(buf, s, new Vector2(-0.20f, -0.02f), new Vector2(0.08f, 0.22f), 0.32f,
            new Color(1f, 1f, 1f, 0.85f), new Color(1f, 0.85f, 0.90f, 0.5f));
    }

    private static void DrawWaterBucket(Color[] buf, int s)
    {
        // Gagang kawat lengkung atas
        PaintCurvedArc(buf, s, new Vector2(-0.46f, 0.28f), new Vector2(0f, 0.78f), new Vector2(0.46f, 0.28f), 0.042f,
            new Color(0.84f, 0.88f, 0.94f), new Color(0.42f, 0.46f, 0.54f));
        // Badan ember baja
        PaintShadedRoundBox(buf, s, new Vector2(0f, -0.16f), new Vector2(0.46f, 0.46f), 0.14f, 0f,
            new Color(0.82f, 0.86f, 0.92f), new Color(0.38f, 0.42f, 0.48f));
        // Bibir atas ember & permukaan air biru jernih berkilau
        PaintShadedEllipse(buf, s, new Vector2(0f, 0.24f), new Vector2(0.50f, 0.18f), 0f,
            new Color(0.90f, 0.93f, 0.98f), new Color(0.46f, 0.50f, 0.58f));
        PaintShadedEllipse(buf, s, new Vector2(0f, 0.24f), new Vector2(0.42f, 0.13f), 0f,
            new Color(0.24f, 0.76f, 1.0f), new Color(0.08f, 0.36f, 0.78f));
        PaintShadedEllipse(buf, s, new Vector2(-0.12f, 0.26f), new Vector2(0.14f, 0.04f), 0f, Color.white, new Color(0.7f, 0.95f, 1f));
    }

    private static void DrawGoblinTooth(Color[] buf, int s)
    {
        PaintCurvedArc(buf, s, new Vector2(-0.42f, 0.48f), new Vector2(0f, 0.72f), new Vector2(0.42f, 0.48f), 0.040f,
            new Color(0.56f, 0.36f, 0.18f), new Color(0.28f, 0.16f, 0.07f));
        PaintCurvedArc(buf, s, new Vector2(-0.12f, 0.48f), new Vector2(0.10f, -0.05f), new Vector2(-0.18f, -0.62f), 0.16f,
            new Color(0.98f, 0.95f, 0.84f), new Color(0.66f, 0.58f, 0.44f));
    }

    private static void DrawCrystalShard(Color[] buf, int s, Color tint)
    {
        PaintRadialGlow(buf, s, Vector2.zero, 0.85f, new Color(tint.r, tint.g, tint.b, 0.42f));
        Color bright = Color.Lerp(tint, Color.white, 0.45f);
        Color deep = tint * 0.42f; deep.a = 1f;
        PaintShadedEllipse(buf, s, new Vector2(-0.24f, -0.14f), new Vector2(0.18f, 0.42f), 0.36f, tint, deep);
        PaintShadedEllipse(buf, s, new Vector2(0.26f, -0.16f), new Vector2(0.16f, 0.38f), -0.40f, tint, deep);
        PaintShadedEllipse(buf, s, new Vector2(0f, 0.06f), new Vector2(0.24f, 0.62f), 0.04f, bright, deep);
        PaintShadedCapsule(buf, s, new Vector2(-0.04f, 0.38f), new Vector2(-0.02f, -0.12f), 0.045f, Color.white, bright);
    }

    private static void DrawGenericEmblem(Color[] buf, int s, Color c)
    {
        Color bright = Color.Lerp(c, Color.white, 0.32f);
        Color dark = c * 0.45f; dark.a = 1f;
        PaintShadedCircle(buf, s, Vector2.zero, 0.62f, new Color(0.95f, 0.80f, 0.40f), new Color(0.54f, 0.38f, 0.10f));
        PaintShadedCircle(buf, s, Vector2.zero, 0.50f, bright, dark);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PRIMITIF SDF ANTI-ALIASED (HALUS & BERCAHAYA)
    // ─────────────────────────────────────────────────────────────────────────
    private static void PaintRadialGlow(Color[] buf, int s, Vector2 center, float radius, Color col)
    {
        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;
                float d = Vector2.Distance(new Vector2(nx, ny), center) / radius;
                if (d >= 1f) continue;
                float f = (1f - d);
                f = f * f;
                buf[y * s + x] = BlendOver(buf[y * s + x], new Color(col.r, col.g, col.b, col.a * f));
            }
        }
    }

    private static void PaintShadedCircle(Color[] buf, int s, Vector2 center, float radius, Color lightCol, Color darkCol)
    {
        float aa = 2.6f / s;
        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;
                Vector2 p = new Vector2(nx, ny) - center;
                float d = p.magnitude - radius;
                if (d > aa) continue;
                float alpha = SmoothStep(aa, -aa, d);
                float shade = Mathf.Clamp01(0.55f + (-p.x * 0.45f + p.y * 0.65f) / Mathf.Max(0.01f, radius));
                Color c = Color.Lerp(darkCol, lightCol, shade);
                c.a = alpha * lightCol.a;
                buf[y * s + x] = BlendOver(buf[y * s + x], c);
            }
        }
    }

    private static void PaintShadedEllipse(Color[] buf, int s, Vector2 center, Vector2 radii, float rotRad, Color lightCol, Color darkCol)
    {
        float cosR = Mathf.Cos(-rotRad), sinR = Mathf.Sin(-rotRad);
        float aa = 2.6f / s;
        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;
                Vector2 d0 = new Vector2(nx, ny) - center;
                Vector2 p = new Vector2(d0.x * cosR - d0.y * sinR, d0.x * sinR + d0.y * cosR);
                float k = new Vector2(p.x / radii.x, p.y / radii.y).magnitude;
                float dist = (k - 1f) * Mathf.Min(radii.x, radii.y);
                if (dist > aa) continue;
                float alpha = SmoothStep(aa, -aa, dist);
                float shade = Mathf.Clamp01(0.52f + (-d0.x * 0.45f + d0.y * 0.65f) / Mathf.Max(0.05f, Mathf.Max(radii.x, radii.y)));
                Color c = Color.Lerp(darkCol, lightCol, shade);
                c.a = alpha * lightCol.a;
                buf[y * s + x] = BlendOver(buf[y * s + x], c);
            }
        }
    }

    private static void PaintShadedCapsule(Color[] buf, int s, Vector2 a, Vector2 b, float radius, Color lightCol, Color darkCol)
    {
        Vector2 ba = b - a;
        float baDot = Mathf.Max(0.0001f, Vector2.Dot(ba, ba));
        Vector2 perp = new Vector2(-ba.y, ba.x).normalized;
        float aa = 2.6f / s;

        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;
                Vector2 pa = new Vector2(nx, ny) - a;
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / baDot);
                Vector2 diff = pa - ba * h;
                float d = diff.magnitude - radius;
                if (d > aa) continue;
                float alpha = SmoothStep(aa, -aa, d);
                float side = Vector2.Dot(diff, perp) / Mathf.Max(0.01f, radius);
                float shade = Mathf.Clamp01(0.55f + side * 0.45f);
                Color c = Color.Lerp(darkCol, lightCol, shade);
                c.a = alpha * lightCol.a;
                buf[y * s + x] = BlendOver(buf[y * s + x], c);
            }
        }
    }

    private static void PaintShadedRoundBox(Color[] buf, int s, Vector2 center, Vector2 halfSize, float radius, float rotRad, Color lightCol, Color darkCol)
    {
        float cosR = Mathf.Cos(-rotRad), sinR = Mathf.Sin(-rotRad);
        float aa = 2.6f / s;
        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;
                Vector2 d0 = new Vector2(nx, ny) - center;
                Vector2 p = new Vector2(d0.x * cosR - d0.y * sinR, d0.x * sinR + d0.y * cosR);
                float d = SdRoundBox(p, halfSize, radius);
                if (d > aa) continue;
                float alpha = SmoothStep(aa, -aa, d);
                float shade = Mathf.Clamp01(0.55f + (-d0.x * 0.35f + d0.y * 0.70f) / Mathf.Max(0.1f, halfSize.y * 1.4f));
                Color c = Color.Lerp(darkCol, lightCol, shade);
                c.a = alpha * lightCol.a;
                buf[y * s + x] = BlendOver(buf[y * s + x], c);
            }
        }
    }

    private static void PaintCurvedArc(Color[] buf, int s, Vector2 p0, Vector2 p1, Vector2 p2, float radius, Color lightCol, Color darkCol)
    {
        const int segs = 12;
        Vector2 prev = p0;
        for (int i = 1; i <= segs; i++)
        {
            float t = i / (float)segs;
            float inv = 1f - t;
            Vector2 cur = inv * inv * p0 + 2f * inv * t * p1 + t * t * p2;
            float taper = Mathf.Lerp(0.45f, 1.0f, Mathf.Sin(t * Mathf.PI));
            PaintShadedCapsule(buf, s, prev, cur, radius * taper, lightCol, darkCol);
            prev = cur;
        }
    }

    private static void PaintTeardrop(Color[] buf, int s, Vector2 baseCenter, float halfW, float height, Color botCol, Color topCol)
    {
        float aa = 2.6f / s;
        for (int y = 0; y < s; y++)
        {
            float ny = ((y + 0.5f) / s) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = ((x + 0.5f) / s) * 2f - 1f;
                Vector2 p = new Vector2(nx, ny) - baseCenter;
                float u = Mathf.Clamp01((p.y + halfW * 0.7f) / (height + halfW * 0.7f));
                float wAtY = halfW * Mathf.Sin(u * Mathf.PI) * Mathf.Lerp(1.15f, 0.55f, u);
                float d = (p.y < -halfW * 0.7f || p.y > height) ? 1f : (Mathf.Abs(p.x) - wAtY);
                if (d > aa) continue;
                float alpha = SmoothStep(aa, -aa, d);
                Color c = Color.Lerp(botCol, topCol, u);
                c.a = alpha;
                buf[y * s + x] = BlendOver(buf[y * s + x], c);
            }
        }
    }

    private static float SdRoundBox(Vector2 p, Vector2 b, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - (b - new Vector2(r, r));
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    private static float SmoothStep(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static Color BlendOver(Color dst, Color src)
    {
        float outA = src.a + dst.a * (1f - src.a);
        if (outA <= 0.0001f) return Color.clear;
        return new Color(
            (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
            (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
            (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
            outA
        );
    }
}
