using System;
using UnityEngine;

/// Tekstur 1024px dan 512px yang dibuat lewat kode.
public static class PaleTextures
{
    static Texture2D Finish(int size, Color[] data, TextureWrapMode wrap)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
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
        for (int i = 0; i < 5; i++)
        {
            sum += Mathf.PerlinNoise(x, y) * amp;
            x *= 2.07f; y *= 2.07f; amp *= 0.5f;
        }
        return sum;
    }

    public static Texture2D Ground()
    {
        const int size = 1024;
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float clump = Fbm(u * 14f, v * 14f);
                float fine = Mathf.PerlinNoise(u * 160f, v * 160f);
                float l = Mathf.Clamp01(0.35f + clump * 0.75f + (fine - 0.5f) * 0.45f);
                data[y * size + x] = new Color(l, l, l, 1f);
            }
        return Finish(size, data, TextureWrapMode.Mirror);
    }

    public static Texture2D Bark()
    {
        const int size = 512;
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float warp = Mathf.PerlinNoise(u * 6f, v * 6f) * 1.6f;
                float groove = Mathf.Abs(Mathf.PerlinNoise(u * 18f + warp, v * 2.5f) - 0.5f) * 2f;
                float l = Mathf.Clamp01(0.30f + Mathf.Pow(groove, 0.5f) * 0.55f + (Fbm(u * 40f, v * 40f) - 0.5f) * 0.35f);
                data[y * size + x] = new Color(l, l * 0.97f, l * 0.94f, 1f);
            }
        return Finish(size, data, TextureWrapMode.Mirror);
    }

    /// Gumpalan daun pucat (alpha dipotong).
    public static Texture2D Leaves(int seed)
    {
        const int size = 512;
        var rng = new System.Random(seed);
        var data = new Color[size * size];
        for (int i = 0; i < data.Length; i++) data[i] = new Color(0.6f, 0.62f, 0.58f, 0f);

        for (int leaf = 0; leaf < 420; leaf++)
        {
            float angle = (float)rng.NextDouble() * 6.283f;
            float dist = Mathf.Sqrt((float)rng.NextDouble()) * size * 0.43f;
            float cx = size / 2f + Mathf.Cos(angle) * dist, cy = size / 2f + Mathf.Sin(angle) * dist;
            float dir = (float)rng.NextDouble() * 6.283f, cos = Mathf.Cos(dir), sin = Mathf.Sin(dir);
            float len = 17f + 14f * (float)rng.NextDouble(), wid = len * 0.45f;
            float tone = 0.50f + 0.45f * (float)rng.NextDouble();
            for (int y = Mathf.Max(0, (int)(cy - len)); y < Mathf.Min(size, (int)(cy + len)); y++)
                for (int x = Mathf.Max(0, (int)(cx - len)); x < Mathf.Min(size, (int)(cx + len)); x++)
                {
                    float a = ((x - cx) * cos + (y - cy) * sin) / len;
                    float b = (-(x - cx) * sin + (y - cy) * cos) / wid;
                    if (Mathf.Abs(a) > 1f || Mathf.Abs(b) > 1f - a * a) continue;
                    float vein = Mathf.Abs(b) < 0.08f ? 0.12f : 0f;
                    float l = tone + vein - Mathf.Abs(b) * 0.12f;
                    data[y * size + x] = new Color(l * 0.97f, l, l * 0.95f, 1f);
                }
        }
        return Finish(size, data, TextureWrapMode.Clamp);
    }

    /// Lumut gantung atau rumput: untaian tipis. hanging = true untuk yang menjuntai.
    public static Texture2D Strands(int seed, bool hanging)
    {
        const int size = 512;
        var rng = new System.Random(seed);
        var data = new Color[size * size];
        for (int i = 0; i < data.Length; i++) data[i] = new Color(0.6f, 0.63f, 0.58f, 0f);

        for (int s = 0; s < 46; s++)
        {
            float baseX = 0.08f + 0.84f * (float)rng.NextDouble();
            float bend = ((float)rng.NextDouble() - 0.5f) * 0.22f;
            float length = 0.35f + 0.63f * (float)rng.NextDouble();
            for (int k = 0; k < (int)(length * size); k++)
            {
                float t = k / (length * size);
                float cx = (baseX + bend * t * t + Mathf.Sin(t * 14f + s) * 0.008f) * size;
                float w = Mathf.Lerp(4.5f, 0.6f, t);
                if (hanging) w += Mathf.Max(0f, Mathf.Sin(t * 60f + s * 2f)) * 3f * (1f - t);
                int y = hanging ? size - 1 - k : k;
                for (int x = Mathf.Max(0, (int)(cx - w)); x <= Mathf.Min(size - 1, (int)(cx + w)); x++)
                {
                    float l = Mathf.Lerp(0.55f, 0.95f, hanging ? 1f - t : t);
                    data[y * size + x] = new Color(l * 0.96f, l, l * 0.93f, 1f);
                }
            }
        }
        return Finish(size, data, TextureWrapMode.Clamp);
    }

    /// Bunga mata: delapan kelopak runcing dengan inti gelap.
    public static Texture2D Eyeblossom()
    {
        const int size = 256;
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float petal = 0.32f + 0.66f * Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.Atan2(dy, dx) * 4f)), 2.5f);
                Color c = Color.Lerp(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.40f, 0.05f), Mathf.Clamp01(r * 1.3f));
                if (r < 0.2f) c = new Color(0.12f, 0.05f, 0.02f);
                c.a = r < petal ? 1f : 0f;
                data[y * size + x] = c;
            }
        return Finish(size, data, TextureWrapMode.Clamp);
    }
}
