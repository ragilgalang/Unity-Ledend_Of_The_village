using UnityEngine;

public enum ItemCategory
{
    Semua,
    Bahan,
    Konsumsi,
    Peralatan,
    Khusus
}

[System.Serializable]
public class ItemData
{
    public string id;
    public string name;
    public string description;
    public ItemCategory category;
    public int maxStack = 99;
    public bool isUsable;
    public float healAmount;
    public Color iconColor = Color.white;
    public string iconSymbol = "📦";

    private Sprite cachedSprite;

    public Sprite GetSprite()
    {
        if (cachedSprite != null) return cachedSprite;
        cachedSprite = CreateProceduralIcon(iconColor);
        return cachedSprite;
    }

    private static Sprite CreateProceduralIcon(Color color)
    {
        int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] cols = new Color[size * size];

        Color bgCenter = new Color(color.r * 0.9f, color.g * 0.9f, color.b * 0.9f, 0.95f);
        Color bgEdge   = new Color(color.r * 0.4f, color.g * 0.4f, color.b * 0.4f, 0.95f);
        Color border   = new Color(0.96f, 0.80f, 0.40f, 0.95f); // gold trim

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - size * 0.5f) / (size * 0.5f);
                float dy = (y - size * 0.5f) / (size * 0.5f);
                float dist = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                float radial = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist > 0.96f)
                {
                    cols[y * size + x] = Color.clear;
                }
                else if (dist > 0.86f)
                {
                    cols[y * size + x] = border;
                }
                else
                {
                    float t = Mathf.Clamp01(radial / 0.86f);
                    cols[y * size + x] = Color.Lerp(bgCenter, bgEdge, t);
                }
            }
        }

        tex.SetPixels(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
