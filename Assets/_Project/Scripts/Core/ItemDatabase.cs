using System.Collections.Generic;
using UnityEngine;

public static class ItemDatabase
{
    private static readonly Dictionary<string, ItemData> registry = new();

    static ItemDatabase()
    {
        Register(new ItemData
        {
            id = "wood",
            name = "Balok Kayu Rimba",
            description = "Kayu berkualitas tinggi dari hutan rimba Eldara. Bahan baku utama untuk konstruksi bangunan, perbaikan jembatan, dan benteng desa.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.62f, 0.42f, 0.22f),
            iconSymbol = "🪵"
        });

        Register(new ItemData
        {
            id = "stone",
            name = "Batu Gunung Eldara",
            description = "Batu alam padat yang digali dari perbukitan sekitar. Digunakan untuk memperkuat fondasi bangunan dan tungku pandai besi.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.55f, 0.55f, 0.58f),
            iconSymbol = "🪨"
        });

        Register(new ItemData
        {
            id = "iron_ore",
            name = "Bijih Besi Murni",
            description = "Mineral besi mentah berkualitas tinggi. Dapat ditempa oleh Pandai Besi Arya menjadi senjata tajam dan perlengkapan pelindung.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.78f, 0.65f, 0.52f),
            iconSymbol = "⛏️"
        });

        Register(new ItemData
        {
            id = "wheat",
            name = "Gandum Eldara Emas",
            description = "Tangkai gandum segar hasil panen lahan subur Pak Tani Broto. Bahan dasar untuk memanggang roti ransum petualang.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.96f, 0.82f, 0.28f),
            iconSymbol = "🌾"
        });

        Register(new ItemData
        {
            id = "fish",
            name = "Ikan Sungai Segar",
            description = "Ikan air tawar gurih hasil tangkapan di Sungai Eldara. Dapat dimakan langsung untuk memulihkan tenaga dan menyembuhkan luka.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 25f,
            maxStack = 99,
            iconColor = new Color(0.25f, 0.68f, 0.92f),
            iconSymbol = "🐟"
        });

        Register(new ItemData
        {
            id = "rare_herb",
            name = "Ramuan Daun Obat",
            description = "Racikan dedaunan herbal langka warisan Nenek Jamu Sari. Menyegarkan stamina dan menyembuhkan luka fisik secara cepat.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 35f,
            maxStack = 99,
            iconColor = new Color(0.30f, 0.82f, 0.38f),
            iconSymbol = "🌿"
        });

        Register(new ItemData
        {
            id = "health_potion",
            name = "Ramuan Pemulih Jiwa",
            description = "Eliksir mistis berkilau merah racikan Dukun Minka. Berkhasiat memulihkan separuh darah pemain dalam sekejap.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 50f,
            maxStack = 99,
            iconColor = new Color(0.95f, 0.22f, 0.28f),
            iconSymbol = "🧪"
        });

        Register(new ItemData
        {
            id = "bread",
            name = "Roti Gandum Hangat",
            description = "Roti desa beraroma sedap yang baru keluar dari tungku perapian. Mengenyangkan dan memulihkan kesehatan petualang.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 20f,
            maxStack = 99,
            iconColor = new Color(0.85f, 0.58f, 0.25f),
            iconSymbol = "🍞"
        });

        Register(new ItemData
        {
            id = "sword_iron",
            name = "Pedang Besi Tempa",
            description = "Pedang tajam seimbang tempaan Pandai Besi Arya. Senjata andalan prajurit benteng untuk menghadapi serangan monster malam.",
            category = ItemCategory.Peralatan,
            maxStack = 1,
            iconColor = new Color(0.70f, 0.78f, 0.88f),
            iconSymbol = "⚔️"
        });

        Register(new ItemData
        {
            id = "goblin_tooth",
            name = "Taring Goblin Lembah",
            description = "Taring tajam peninggalan goblin di Lembah Bayangan. Bukti penjelajahan bernilai tinggi bagi penjaga gerbang Ki Wira.",
            category = ItemCategory.Khusus,
            maxStack = 99,
            iconColor = new Color(0.60f, 0.82f, 0.35f),
            iconSymbol = "🦷"
        });

        Register(new ItemData
        {
            id = "relic_shard",
            name = "Pecahan Relik Eldara",
            description = "Pecahan batu suci kuno yang bergetar dengan energi sakral. Dibutuhkan untuk memulihkan segel Altar Kuno Desa.",
            category = ItemCategory.Khusus,
            maxStack = 99,
            iconColor = new Color(0.85f, 0.45f, 0.95f),
            iconSymbol = "💎"
        });
    }

    public static void Register(ItemData item)
    {
        if (item != null && !string.IsNullOrEmpty(item.id))
            registry[item.id] = item;
    }

    public static ItemData Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (registry.TryGetValue(id, out var item)) return item;

        // Dynamic fallback definition for any unregistered ID
        string formattedName = char.ToUpper(id[0]) + id.Substring(1).Replace('_', ' ');
        var fallback = new ItemData
        {
            id = id,
            name = formattedName,
            description = $"Barang petualang: {formattedName}.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.6f, 0.6f, 0.65f),
            iconSymbol = "📦"
        };
        registry[id] = fallback;
        return fallback;
    }

    public static IEnumerable<ItemData> GetAll() => registry.Values;
}
