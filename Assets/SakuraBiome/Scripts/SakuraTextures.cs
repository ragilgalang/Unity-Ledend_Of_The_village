using System;
using UnityEngine;

/// Semua tekstur dibuat lewat kode, jadi tidak perlu aset eksternal.
public static class SakuraTextures
{
    static Texture2D Make(int size, TextureWrapMode wrap, Func<float, float, Color> pixel)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                data[y * size + x] = pixel((x + 0.5f) / size, (y + 0.5f) / size);
        tex.SetPixels(data);
        tex.wrapMode = wrap;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 8;
        tex.Apply(true);
        return tex;
    }

    static float Fbm(float x, float y)
    {
        float sum = 0f, amp = 0.5f;
        for (int i = 0; i < 4; i++)
        {
            sum += Mathf.PerlinNoise(x, y) * amp;
            x *= 2.03f; y *= 2.03f; amp *= 0.5f;
        }
        return sum;
    }

    public static Texture2D Ground()
    {
        return Make(512, TextureWrapMode.Mirror, (u, v) =>
        {
            float a = Fbm(u * 9f, v * 9f);
            float b = Mathf.PerlinNoise(u * 90f, v * 140f);
            float l = 0.62f + a * 0.45f + (b - 0.5f) * 0.3f;
            return new Color(l, l, l, 1f);
        });
    }

    public static Texture2D Bark()
    {
        return Make(512, TextureWrapMode.Repeat, (u, v) =>
        {
            float ridge = Fbm(u * 24f, v * 3f);
            float lenticel = Mathf.PerlinNoise(u * 6f, v * 48f) > 0.68f ? 0.16f : 0f;
            var c = Color.Lerp(new Color(0.13f, 0.08f, 0.08f), new Color(0.40f, 0.27f, 0.24f), ridge);
            c += new Color(lenticel, lenticel * 0.8f, lenticel * 0.7f, 0f);
            c.a = 1f;
            return c;
        });
    }

    public static Texture2D Stone()
    {
        return Make(256, TextureWrapMode.Mirror, (u, v) =>
        {
            float a = Fbm(u * 7f, v * 7f);
            float l = 0.25f + a * 0.5f;
            return new Color(l, l * 0.98f, l * 0.96f, 1f);
        });
    }

    /// Satu kelopak sakura (dengan takik di ujung). p dalam ruang lokal, panjang 0..1 pada sumbu y.
    static bool InPetal(Vector2 p, out float t)
    {
        t = p.y;
        if (p.y <= 0f || p.y >= 1f) return false;
        float half = 0.42f * Mathf.Sin(Mathf.PI * Mathf.Pow(p.y, 0.8f)) + (p.y > 0.6f ? 0.08f * (p.y - 0.6f) : 0f);
        if (Mathf.Abs(p.x) > half) return false;
        return !(p.y > 0.86f && Mathf.Abs(p.x) < (p.y - 0.86f) * 0.9f); // takik
    }

    static void PaintBlossom(Color[] data, int size, Vector2 center, float radius, float angle, Color tint)
    {
        int minX = Mathf.Max(0, (int)(center.x - radius)), maxX = Mathf.Min(size - 1, (int)(center.x + radius));
        int minY = Mathf.Max(0, (int)(center.y - radius)), maxY = Mathf.Min(size - 1, (int)(center.y + radius));
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 d = (new Vector2(x, y) - center) / radius;
                float r = d.magnitude;
                if (r > 1f) continue;
                float a = Mathf.Atan2(d.y, d.x) - angle;
                float sector = Mathf.PI * 2f / 5f;
                float local = Mathf.Repeat(a + sector * 0.5f, sector) - sector * 0.5f;
                var p = new Vector2(Mathf.Sin(local) * r, Mathf.Cos(local) * r);
                if (!InPetal(p, out float t)) continue;
                Color c = Color.Lerp(new Color(0.93f, 0.45f, 0.62f), tint, Mathf.Clamp01(t * 1.6f));
                if (r < 0.14f) c = new Color(0.72f, 0.16f, 0.36f);
                else if (r < 0.3f && Mathf.PerlinNoise(x * 0.45f, y * 0.45f) > 0.62f) c = new Color(1f, 0.82f, 0.35f);
                c.a = 1f;
                data[y * size + x] = c;
            }
    }

    public static Texture2D BlossomCluster(int seed)
    {
        const int size = 512;
        var rng = new System.Random(seed);
        var data = new Color[size * size];
        for (int i = 0; i < data.Length; i++) data[i] = new Color(0.97f, 0.66f, 0.78f, 0f); // warna dasar mencegah tepi gelap

        for (int i = 0; i < 95; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = Mathf.Sqrt((float)rng.NextDouble()) * size * 0.40f;
            var c = new Vector2(size / 2f + Mathf.Cos(ang) * dist, size / 2f + Mathf.Sin(ang) * dist);
            var tint = Color.Lerp(new Color(1f, 0.70f, 0.82f), new Color(1f, 0.95f, 0.97f), (float)rng.NextDouble());
            PaintBlossom(data, size, c, size * (0.055f + 0.035f * (float)rng.NextDouble()), (float)rng.NextDouble() * 6.28f, tint);
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.SetPixels(data);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 4;
        tex.Apply(true);
        return tex;
    }

    public static Texture2D Petal()
    {
        return Make(128, TextureWrapMode.Clamp, (u, v) =>
        {
            bool inside = InPetal(new Vector2(u - 0.5f, v), out float t);
            var c = Color.Lerp(new Color(0.95f, 0.55f, 0.70f), new Color(1f, 0.90f, 0.94f), t);
            c.a = inside ? 1f : 0f;
            return c;
        });
    }

    public static Texture2D GrassTuft(int seed)
    {
        const int size = 256;
        var rng = new System.Random(seed);
        var data = new Color[size * size];
        for (int i = 0; i < data.Length; i++) data[i] = new Color(0.45f, 0.62f, 0.25f, 0f);

        for (int blade = 0; blade < 34; blade++)
        {
            float baseX = 0.12f + 0.76f * (float)rng.NextDouble();
            float bend = ((float)rng.NextDouble() - 0.5f) * 0.35f;
            float height = 0.45f + 0.5f * (float)rng.NextDouble();
            for (int y = 0; y < (int)(height * size); y++)
            {
                float t = y / (height * size);
                float cx = (baseX + bend * t * t) * size;
                float w = Mathf.Lerp(4.2f, 0.5f, t);
                for (int x = Mathf.Max(0, (int)(cx - w)); x <= Mathf.Min(size - 1, (int)(cx + w)); x++)
                {
                    var c = Color.Lerp(new Color(0.24f, 0.40f, 0.14f), new Color(0.66f, 0.80f, 0.36f), t);
                    c.a = 1f;
                    data[y * size + x] = c;
                }
            }
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.SetPixels(data);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply(true);
        return tex;
    }

    /// <summary>Karpet bunga Pink Petals ala Minecraft Cherry Grove versi HD (3-5 bunga 5-kelopak berputik kuning + daun hijau kecil).</summary>
    public static Texture2D PinkPetalCarpet(int seed)
    {
        const int size = 256;
        var rng = new System.Random(seed);
        var data = new Color[size * size];
        for (int i = 0; i < data.Length; i++) data[i] = new Color(0.98f, 0.72f, 0.84f, 0f);

        // Daun hijau kecil di bawah bunga
        for (int l = 0; l < 6; l++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = (0.14f + 0.22f * (float)rng.NextDouble()) * size;
            var lc = new Vector2(size * 0.5f + Mathf.Cos(ang) * dist, size * 0.5f + Mathf.Sin(ang) * dist);
            float lr = size * (0.07f + 0.04f * (float)rng.NextDouble());
            int minX = Mathf.Max(0, (int)(lc.x - lr)), maxX = Mathf.Min(size - 1, (int)(lc.x + lr));
            int minY = Mathf.Max(0, (int)(lc.y - lr)), maxY = Mathf.Min(size - 1, (int)(lc.y + lr));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 d = (new Vector2(x, y) - lc) / lr;
                    if (d.x * d.x * 1.4f + d.y * d.y * 0.8f < 1f)
                    {
                        float shade = 0.75f + 0.25f * (1f - d.magnitude);
                        data[y * size + x] = new Color(0.28f * shade, 0.56f * shade, 0.20f * shade, 1f);
                    }
                }
        }

        // 4-6 bunga sakura pink 5-kelopak berputik kuning cerah (seperti Pink Petals Minecraft!)
        int count = rng.Next(4, 7);
        for (int i = 0; i < count; i++)
        {
            float ang = (i / (float)count) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.7f;
            float dist = (i == 0 ? 0.06f : (0.18f + 0.16f * (float)rng.NextDouble())) * size;
            var c = new Vector2(size * 0.5f + Mathf.Cos(ang) * dist, size * 0.5f + Mathf.Sin(ang) * dist);
            float rad = size * (0.14f + 0.07f * (float)rng.NextDouble());
            var tint = Color.Lerp(new Color(1f, 0.68f, 0.84f), new Color(1f, 0.94f, 0.98f), (float)rng.NextDouble());
            PaintBlossom(data, size, c, rad, (float)rng.NextDouble() * 6.28f, tint);

            // Putik kuning cerah di tengah setiap bunga agar menonjol dari jauh seperti Pink Petals Minecraft
            float coreR = rad * 0.24f;
            int minX = Mathf.Max(0, (int)(c.x - coreR)), maxX = Mathf.Min(size - 1, (int)(c.x + coreR));
            int minY = Mathf.Max(0, (int)(c.y - coreR)), maxY = Mathf.Min(size - 1, (int)(c.y + coreR));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                    if ((new Vector2(x, y) - c).sqrMagnitude <= coreR * coreR)
                        data[y * size + x] = new Color(1.00f, 0.86f, 0.28f, 1f);
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.SetPixels(data);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 6;
        tex.Apply(true);
        return tex;
    }

    /// <summary>Rumpun bunga taman tegak (tangkai hijau + kelopak pink sakura, daisy putih, dandelion kuning) untuk Cherry Grove.</summary>
    public static Texture2D SpringWildflowers(int seed)
    {
        const int size = 256;
        var rng = new System.Random(seed);
        var data = new Color[size * size];
        for (int i = 0; i < data.Length; i++) data[i] = new Color(0.45f, 0.65f, 0.28f, 0f);

        Color[] palettes =
        {
            new Color(1.00f, 0.72f, 0.86f), // pink sakura
            new Color(1.00f, 0.92f, 0.96f), // putih-pink daisy
            new Color(1.00f, 0.86f, 0.28f), // kuning dandelion
            new Color(0.95f, 0.52f, 0.76f), // magenta sakura
        };

        int stems = 5;
        for (int s = 0; s < stems; s++)
        {
            float baseX = 0.20f + 0.60f * (s / (float)(stems - 1)) + ((float)rng.NextDouble() - 0.5f) * 0.08f;
            float bend = ((float)rng.NextDouble() - 0.5f) * 0.22f;
            float height = 0.52f + 0.30f * (float)rng.NextDouble();
            int topY = (int)(height * size);
            float topX = (baseX + bend) * size;

            // Tangkai hijau melengkung
            for (int y = 0; y <= topY; y++)
            {
                float t = y / (float)Mathf.Max(1, topY);
                float cx = (baseX + bend * t * t) * size;
                float w = Mathf.Lerp(3.2f, 1.4f, t);
                for (int x = Mathf.Max(0, (int)(cx - w)); x <= Mathf.Min(size - 1, (int)(cx + w)); x++)
                {
                    var gc = Color.Lerp(new Color(0.20f, 0.42f, 0.14f), new Color(0.46f, 0.72f, 0.24f), t);
                    gc.a = 1f;
                    data[y * size + x] = gc;
                }
            }

            // Kepala bunga 5 kelopak di ujung tangkai
            Color flowerTint = palettes[rng.Next(palettes.Length)];
            float rad = size * (0.095f + 0.035f * (float)rng.NextDouble());
            var fc = new Vector2(Mathf.Clamp(topX, rad + 2f, size - rad - 2f), Mathf.Clamp(topY, rad + 2f, size - rad - 2f));
            PaintBlossom(data, size, fc, rad, (float)rng.NextDouble() * 6.28f, flowerTint);
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.SetPixels(data);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 6;
        tex.Apply(true);
        return tex;
    }
}
