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
            healAmount = 20f,
            hungerAmount = 30f,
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
            hungerAmount = 15f,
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
            hungerAmount = 10f,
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
            healAmount = 15f,
            hungerAmount = 35f,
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
            hasDurability = true,
            defaultDurability = 0.94f,
            iconColor = new Color(0.70f, 0.78f, 0.88f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "pickaxe_iron",
            name = "Beliung Besi Eldara",
            description = "Beliung tempa kokoh untuk menambang batu gunung dan urat bijih besi di perbukitan timur Eldara.",
            category = ItemCategory.Peralatan,
            maxStack = 1,
            hasDurability = true,
            defaultDurability = 0.82f,
            iconColor = new Color(0.76f, 0.82f, 0.90f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "pickaxe_crystal",
            name = "Beliung Kristal Biru",
            description = "Beliung bermata kristal langka berkilau biru kehijauan yang sangat tajam dan tahan lama.",
            category = ItemCategory.Peralatan,
            maxStack = 1,
            hasDurability = true,
            defaultDurability = 0.96f,
            iconColor = new Color(0.28f, 0.90f, 0.88f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "axe_iron",
            name = "Kapak Rimba Tempa",
            description = "Kapak baja berbilah melengkung untuk menebang pohon rimba 3x lebih cepat dan membelah balok kayu.",
            category = ItemCategory.Peralatan,
            maxStack = 1,
            hasDurability = true,
            defaultDurability = 1.0f,
            iconColor = new Color(0.74f, 0.80f, 0.86f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "hoe_iron",
            name = "Cangkul Besi Petani",
            description = "Cangkul besi kokoh untuk membajak tanah rumput menjadi lahan kebun subur siap tanam (Klik Kanan pada tanah).",
            category = ItemCategory.Peralatan,
            maxStack = 1,
            hasDurability = true,
            defaultDurability = 1.0f,
            iconColor = new Color(0.72f, 0.76f, 0.82f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "bow_hunter",
            name = "Busur Pemburu Eldara",
            description = "Busur kayu lengkung lentur dengan tali kuat. Tahan Klik Kanan atau Klik Kiri untuk menarik busur dan lepaskan untuk memanah.",
            category = ItemCategory.Peralatan,
            maxStack = 1,
            hasDurability = true,
            defaultDurability = 1.0f,
            iconColor = new Color(0.76f, 0.50f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "arrow",
            name = "Anak Panah Rimba",
            description = "Anak panah bermata besi tajam dengan bulu penstabil merah. Digunakan sebagai amunisi Busur Pemburu.",
            category = ItemCategory.Peralatan,
            maxStack = 64,
            iconColor = new Color(0.86f, 0.78f, 0.62f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "wheat_seeds",
            name = "Benih Gandum Eldara",
            description = "Biji gandum pilihan dari semak rimba & panen desa. Klik Kanan pada Lahan Kebun yang sudah dicangkul untuk menanam.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.74f, 0.86f, 0.34f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "apple",
            name = "Apel Segar Rimba",
            description = "Buah apel merah manis yang sesekali jatuh dari pohon oak saat ditebang. Segar untuk mengisi perut di perjalanan.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 12f,
            hungerAmount = 22f,
            maxStack = 64,
            iconColor = new Color(0.92f, 0.20f, 0.22f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "torch",
            name = "Obor Api Desa",
            description = "Obor kayu berbalut kain minyak yang memancarkan cahaya hangat untuk menerangi perjalanan malam hari.",
            category = ItemCategory.Peralatan,
            maxStack = 64,
            iconColor = new Color(1.0f, 0.65f, 0.20f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "water_bucket",
            name = "Ember Air Jernih",
            description = "Ember besi berisi air segar dari sumur batu alun-alun Desa Eldara.",
            category = ItemCategory.Peralatan,
            maxStack = 1,
            iconColor = new Color(0.25f, 0.72f, 0.98f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "gold_ingot",
            name = "Batangan Emas Murni",
            description = "Emas hasil leburan bijih perbukitan timur Eldara yang bernilai tinggi di pasar desa.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.98f, 0.80f, 0.22f),
            iconSymbol = ""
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
