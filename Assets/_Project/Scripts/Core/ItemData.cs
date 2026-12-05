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
    public float hungerAmount;
    public bool hasDurability;
    public float defaultDurability = 1f;
    public Color iconColor = Color.white;
    public string iconSymbol = "📦";

    private Sprite cachedSprite;

    public Sprite GetSprite()
    {
        if (cachedSprite != null) return cachedSprite;
        cachedSprite = EldaraItemIconFactory.GetItemIcon(id, iconColor);
        return cachedSprite;
    }
}
