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
            id = "sand",
            name = "Pasir Gurun",
            description = "Pasir halus keemasan yang digali dari Padang Pasir Eldara. Dapat dilebur di Tungku menjadi Kaca.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.94f, 0.82f, 0.52f),
            iconSymbol = "⏳"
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
            id = "coal",
            name = "Batu Bara Gua",
            description = "Bongkahan batu bara hitam pekat dari dinding gua dan jurang Eldara. Cocok untuk bahan bakar tungku dan membuat obor.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.22f, 0.23f, 0.26f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "gold_ore",
            name = "Bijih Emas Ngarai",
            description = "Urat emas murni yang berkilauan di dinding ngarai dan gua dalam Eldara.",
            category = ItemCategory.Bahan,
            maxStack = 99,
            iconColor = new Color(0.98f, 0.80f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "diamond",
            name = "Berlian Biru Kedalaman",
            description = "Permata berlian langka berkilau biru jernih yang hanya ditemukan di kedalaman gua & ngarai batu.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.32f, 0.92f, 1.00f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "emerald",
            name = "Zamrud Hijau Rimba",
            description = "Batu permata hijau bercahaya dari gua kristal Lembah Birch.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.22f, 0.90f, 0.44f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "lapis_lazuli",
            name = "Lapis Lazuli",
            description = "Permata biru tua berkilau mistis yang ditambang dari Urat Lapis Lazuli di Rawa Goblin dan pedalaman Portal Rawa.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.18f, 0.42f, 0.96f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "cobweb",
            name = "Jaring Laba-Laba",
            description = "Sutra jaring kuat yang diambil dari Pohon Kutukan di Bioma Goblin. Hati-hati, mengambilnya akan memancing amarah laba-laba penjaganya!",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.92f, 0.94f, 0.96f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "spider_eye",
            name = "Mata Laba-Laba Rawa",
            description = "Mata berbisa milik Laba-Laba Raksasa Bioma Goblin. Berguna sebagai bahan ramuan langka.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.86f, 0.16f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "crystal_ore",
            name = "Kristal Amethyst Gua",
            description = "Kristal ungu berkilau dari kubah bawah tanah Desa Eldara yang memancarkan energi alam.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.72f, 0.36f, 0.96f),
            iconSymbol = ""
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
            id = "sapling_oak",
            name = "Bibit Pohon Oak",
            description = "Anakan pohon Oak hasil tebangan rimba Eldara. Klik Kanan pada tanah rumput yang subur untuk menanam pohon baru.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.30f, 0.72f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_pine",
            name = "Bibit Pohon Pinus",
            description = "Tunas cemara rimba pegunungan Eldara yang harum. Klik Kanan pada tanah rumput untuk menanam pohon pinus tinggi.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.20f, 0.56f, 0.28f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_birch",
            name = "Bibit Pohon Birch",
            description = "Bibit pohon berbatang putih cerah dengan daun hijau musim semi. Klik Kanan pada tanah rumput untuk menanamnya.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.44f, 0.84f, 0.38f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_autumn",
            name = "Bibit Pohon Oak Gugur",
            description = "Anakan pohon Oak berdaun keemasan hangat. Klik Kanan pada tanah rumput untuk menanam pohon musim gugur yang indah.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.92f, 0.54f, 0.16f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_jungle",
            name = "Bibit Pohon Rimba",
            description = "Tunas pohon raksasa hutan hujan tropis. Klik Kanan pada tanah rumput untuk menanam Pohon Rimba berakar banir.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.14f, 0.62f, 0.20f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_date_palm",
            name = "Bibit Pohon Kurma",
            description = "Bibit Pohon Kurma Gurun dari Oasis Eldara. Klik Kanan pada tanah subur atau tepi hijau Oasis (tidak bisa ditanam di pasir kering).",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.32f, 0.72f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_sakura",
            name = "Bibit Pohon Sakura",
            description = "Tunas pohon Sakura bermahkota kelopak merah muda lembut dari Hutan Sakura (Cherry Grove). Klik Kanan pada tanah subur untuk menanamnya.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.98f, 0.62f, 0.78f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_pale_oak",
            name = "Bibit Pohon Oak Pucat",
            description = "Bibit pohon berkulit abu-abu pucat dengan lumut menggantung dari Taman Pucat (Pale Garden). Klik Kanan pada tanah untuk menanamnya.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.72f, 0.76f, 0.72f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_palm",
            name = "Bibit Pohon Kelapa",
            description = "Tunas pohon kelapa pantai berpelepah hijau segar dari pesisir Samudra Eldara. Klik Kanan pada tanah atau pantai untuk menanamnya.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.28f, 0.78f, 0.28f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_swamp",
            name = "Bibit Pohon Rawa",
            description = "Anakan pohon willow rawa berdaun hijau zaitun lebat dengan sulur gantung dari Biome Rawa (Swamp). Klik Kanan pada tanah untuk menanamnya.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.32f, 0.48f, 0.22f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling_goblin",
            name = "Bibit Pohon Goblin",
            description = "Bibit pohon terkutuk berbatang gelap dan daun bercahaya mistis dari wilayah Goblin. Klik Kanan pada tanah untuk menanamnya.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.46f, 0.26f, 0.66f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "date_fruit",
            name = "Buah Kurma",
            description = "Buah kurma manis keemasan dari Pohon Kurma Oasis Gurun. Dapat dimakan langsung untuk memulihkan rasa lapar dan kesehatan.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 14f,
            hungerAmount = 22f,
            maxStack = 64,
            iconColor = new Color(0.76f, 0.44f, 0.14f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "bamboo",
            name = "Bambu Rimba",
            description = "Batang bambu hijau segar dari Bioma Jungle. Dapat ditanam langsung di tanah atau dirakit menjadi tongkat & perancah.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.38f, 0.72f, 0.22f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "cocoa_beans",
            name = "Biji Coklat (Kakao)",
            description = "Biji kakao tropis yang tumbuh di batang Pohon Rimba. Klik Kanan batang Pohon Rimba untuk menanamnya, atau olah jadi kue coklat!",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.48f, 0.24f, 0.11f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "melon_slice",
            name = "Potongan Semangka Segar",
            description = "Irisan semangka merah manis berair dari Bioma Jungle. Memulihkan rasa lapar dan menyegarkan petualang!",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 10f,
            hungerAmount = 20f,
            maxStack = 64,
            iconColor = new Color(0.94f, 0.26f, 0.30f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "melon_seeds",
            name = "Benih Semangka",
            description = "Biji tumbuhan semangka tropis. Klik Kanan pada tanah subur di desa atau mana saja (kecuali pasir) untuk menanamnya!",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.24f, 0.36f, 0.16f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "sapling",
            name = "Bibit Pohon (Sapling)",
            description = "Bibit pohon muda siap tanam. Klik Kanan pada tanah rumput untuk menumbuhkan pohon rimba.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.30f, 0.72f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "apple",
            name = "Apel Segar Rimba",
            description = "Buah apel merah manis yang sesekali (peluang kecil) jatuh dari pohon Oak saat ditebang. Segar untuk mengisi perut di perjalanan.",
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

        Register(new ItemData
        {
            id = "relic_desert",
            name = "Relic Desert",
            description = "Relik Suci Padang Pasir yang terjaga di ruang bawah tanah Kuil Gurun Eldara. Memancarkan kekuatan matahari purba.",
            category = ItemCategory.Khusus,
            maxStack = 16,
            iconColor = new Color(1.00f, 0.78f, 0.16f),
            iconSymbol = "☀"
        });

        Register(new ItemData
        {
            id = "relic_swamp",
            name = "Relic Rawa",
            description = "Relik Suci Rawa Berkabut yang tersimpan di dalam Kuil Purba jauh di pedalaman portal rawa. Memancarkan energi zamrud kuno.",
            category = ItemCategory.Khusus,
            maxStack = 16,
            iconColor = new Color(0.18f, 0.94f, 0.76f),
            iconSymbol = "❖"
        });

        Register(new ItemData
        {
            id = "relic_goblin",
            name = "Relic Goblin",
            description = "Relik Suci Kerajaan Goblin yang melayang dan berkeliaran di sekitar Desa & Benteng Goblin. Memancarkan aura sihir merah-ungu purba.",
            category = ItemCategory.Khusus,
            maxStack = 16,
            iconColor = new Color(0.94f, 0.22f, 0.86f),
            iconSymbol = "✦"
        });

        Register(new ItemData
        {
            id = "relic_jungle",
            name = "Relic Rimba",
            description = "Relik Suci Hutan Rimba yang tersimpan di peti legendaris puncak Menara Dungeon Rimba (RLCraft Battle Tower).",
            category = ItemCategory.Khusus,
            maxStack = 16,
            iconColor = new Color(0.28f, 0.96f, 0.42f),
            iconSymbol = "❋"
        });

        Register(new ItemData
        {
            id = "relic_sakura",
            name = "Relic Sakura",
            description = "Relik Suci Kuil Sakura yang dijaga oleh Ksatria Ronin Sakura Terkutuk di perbukitan Bioma Cherry Grove.",
            category = ItemCategory.Khusus,
            maxStack = 16,
            iconColor = new Color(1.00f, 0.56f, 0.80f),
            iconSymbol = "✿"
        });

        Register(new ItemData
        {
            id = "relic_ocean",
            name = "Relic Samudra",
            description = "Relik Suci Reruntuhan Prismarin di dasar Samudra Barat yang dijaga oleh Penjaga Samudra (Abyssal Guardian).",
            category = ItemCategory.Khusus,
            maxStack = 16,
            iconColor = new Color(0.18f, 0.88f, 1.00f),
            iconSymbol = "❖"
        });

        Register(new ItemData
        {
            id = "relic_pale",
            name = "Relic Taman Pucat",
            description = "Relik Suci Pohon Induk Pale Garden yang tersegel oleh Jantung Inti (Creaking Heart) dan dijaga oleh Penjaga Akar.",
            category = ItemCategory.Khusus,
            maxStack = 16,
            iconColor = new Color(1.00f, 0.54f, 0.14f),
            iconSymbol = "◈"
        });

        Register(new ItemData
        {
            id = "relic_eldara_grand",
            name = "Relic Agung Eldara",
            description = "Relik Tertinggi yang lahir dari penyatuan seluruh 7 Relic Bioma di Kuil Agung Eldara. Simbol kemenangan abadi pelindung Eldara!",
            category = ItemCategory.Khusus,
            maxStack = 1,
            iconColor = new Color(1.00f, 0.88f, 0.28f),
            iconSymbol = "★"
        });

        Register(new ItemData
        {
            id = "turtle_scute",
            name = "Sisik Kura-kura Laut",
            description = "Keping cangkang alami yang dijatuhkan Tukik (bayi kura-kura laut) saat tumbuh dewasa di pantai Ocean.",
            category = ItemCategory.Khusus,
            maxStack = 64,
            iconColor = new Color(0.28f, 0.76f, 0.42f),
            iconSymbol = "🐢"
        });

        // ── HASIL TERNAK DESA ELDARA (SAPI, DOMBA, BABI, AYAM) ──
        Register(new ItemData
        {
            id = "raw_beef",
            name = "Daging Sapi Mentah",
            description = "Potongan daging sapi segar. Bisa dimakan darurat atau dipanggang di menu Kerajinan [C] menjadi Steak Sapi yang jauh lebih mengenyangkan.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 6f,
            hungerAmount = 16f,
            maxStack = 64,
            iconColor = new Color(0.84f, 0.24f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "cooked_beef",
            name = "Steak Sapi Panggang",
            description = "Steak sapi empuk beraroma sedap hasil panggangan kayu desa. Memulihkan banyak energi dan kesehatan.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 26f,
            hungerAmount = 48f,
            maxStack = 64,
            iconColor = new Color(0.56f, 0.28f, 0.14f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "raw_camel_meat",
            name = "Daging Unta Mentah",
            description = "Potongan daging unta gurun segar kaya protein. Panggang di Tungku [C] menjadi Daging Unta Panggang yang sangat mengenyangkan.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 8f,
            hungerAmount = 18f,
            maxStack = 64,
            iconColor = new Color(0.78f, 0.22f, 0.20f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "cooked_camel_meat",
            name = "Daging Unta Panggang",
            description = "Daging unta gurun panggang berbumbu rempah oasis yang empuk. Memulihkan banyak energi dan kesehatan petualang.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 30f,
            hungerAmount = 52f,
            maxStack = 64,
            iconColor = new Color(0.52f, 0.24f, 0.11f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "leather",
            name = "Kulit Lembut",
            description = "Lembaran kulit tebal berkualitas dari Sapi dan Unta Gurun untuk bahan zirah, pelana, dan kerajinan.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.68f, 0.42f, 0.22f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "milk_bucket",
            name = "Ember Susu Segar",
            description = "Susu sapi murni yang baru diperah. Menyegarkan tubuh dan memulihkan tenaga petualang.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 22f,
            hungerAmount = 28f,
            maxStack = 16,
            iconColor = new Color(0.95f, 0.96f, 0.98f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "raw_mutton",
            name = "Daging Domba Mentah",
            description = "Potongan daging domba segar. Panggang di menu Kerajinan [C] untuk memulihkan rasa lapar jauh lebih banyak.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 5f,
            hungerAmount = 14f,
            maxStack = 64,
            iconColor = new Color(0.86f, 0.34f, 0.36f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "cooked_mutton",
            name = "Daging Domba Panggang",
            description = "Daging domba panggang gurih khas Desa Eldara yang menghangatkan badan.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 22f,
            hungerAmount = 42f,
            maxStack = 64,
            iconColor = new Color(0.62f, 0.34f, 0.18f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "wool",
            name = "Wol Domba Halus",
            description = "Gulungan wol lembut hasil cukuran domba padang rumput Desa Eldara. Berguna untuk kain, tenda, dan kerajinan.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.94f, 0.92f, 0.86f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "raw_porkchop",
            name = "Daging Babi Mentah",
            description = "Potongan daging babi segar. Bisa dipanggang lewat menu Kerajinan [C] untuk hidangan yang jauh lebih lezat.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 6f,
            hungerAmount = 16f,
            maxStack = 64,
            iconColor = new Color(0.94f, 0.56f, 0.56f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "cooked_porkchop",
            name = "Daging Babi Panggang",
            description = "Daging panggang renyah dan gurih yang memulihkan rasa lapar secara cepat.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 25f,
            hungerAmount = 46f,
            maxStack = 64,
            iconColor = new Color(0.76f, 0.46f, 0.24f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "raw_chicken",
            name = "Daging Ayam Mentah",
            description = "Daging ayam kampung segar. Panggang di menu Kerajinan [C] menjadi Ayam Panggang Gurih.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 5f,
            hungerAmount = 12f,
            maxStack = 64,
            iconColor = new Color(0.95f, 0.72f, 0.66f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "cooked_chicken",
            name = "Ayam Panggang Gurih",
            description = "Ayam panggang keemasan renyah khas Desa Eldara untuk bekal penjelajahan.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 20f,
            hungerAmount = 38f,
            maxStack = 64,
            iconColor = new Color(0.84f, 0.50f, 0.20f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "feather",
            name = "Bulu Ayam Halus",
            description = "Bulu unggas ringan untuk membuat anak panah yang melesat lebih stabil.",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.95f, 0.94f, 0.90f),
            iconSymbol = ""
        });

        Register(new ItemData
        {
            id = "egg",
            name = "Telur Ayam Kampung",
            description = "Telur segar yang dihasilkan ayam di sekitar padang rumput desa. Praktis untuk menambah energi.",
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = 8f,
            hungerAmount = 16f,
            maxStack = 16,
            iconColor = new Color(0.94f, 0.87f, 0.74f),
            iconSymbol = ""
        });

        // Daftarkan seluruh katalog item & perlengkapan lengkap hingga pembaruan v26.66
        EldaraMinecraftCatalog.RegisterAll();

        // ── ORE LANGKA GOA PEGUNUNGAN ──
        Register(new ItemData
        {
            id = "mythril_ore",
            name = "Bijih Mythril Langka",
            description = "Ore langka berkilau ungu-perak dari kedalaman Goa Pegunungan Bebatuan. Dapat digunakan untuk membeli Ramuan & Buku Sihir di Rumah Penyihir Desa!",
            category = ItemCategory.Bahan,
            maxStack = 64,
            iconColor = new Color(0.86f, 0.34f, 1.00f),
            iconSymbol = "💎"
        });

        // ── RAMUAN POSITIF REFERENSI MINECRAFT (TANPA EFEK NEGATIF) ──
        RegisterMagicPotion("potion_healing",         "Ramuan Penyembuhan",       "Langsung memulihkan +65 HP secara instan.",                                  new Color(1.00f, 0.28f, 0.42f));
        RegisterMagicPotion("potion_regeneration",    "Ramuan Regenerasi",        "Memulihkan +5 HP/detik secara terus-menerus selama 45 detik.",               new Color(1.00f, 0.48f, 0.78f));
        RegisterMagicPotion("potion_swiftness",       "Ramuan Kecepatan",         "Meningkatkan kecepatan berjalan & berlari +40% selama 90 detik.",            new Color(0.45f, 0.88f, 1.00f));
        RegisterMagicPotion("potion_strength",        "Ramuan Kekuatan",          "Meningkatkan damage serangan senjata +45% selama 90 detik.",                 new Color(1.00f, 0.42f, 0.24f));
        RegisterMagicPotion("potion_leaping",         "Ramuan Lompatan",          "Memberikan dorongan lompatan tinggi selama 90 detik.",                       new Color(0.44f, 0.98f, 0.46f));
        RegisterMagicPotion("potion_water_breathing", "Ramuan Napas Air",         "Bernapas tak terbatas di dalam air selama 3 menit (gelembung penuh).",       new Color(0.24f, 0.82f, 1.00f));
        RegisterMagicPotion("potion_night_vision",    "Ramuan Penglihatan Malam", "Menerangi kegelapan gua bawah tanah & malam hari selama 3 menit.",           new Color(0.42f, 0.60f, 1.00f));
        RegisterMagicPotion("potion_fire_resistance", "Ramuan Tahan Api",         "Melindungi dari panas & api selama 3 menit.",                                new Color(1.00f, 0.66f, 0.18f));
        RegisterMagicPotion("potion_resistance",      "Ramuan Ketahanan",         "Mengurangi semua kerusakan yang diterima sebesar 35% selama 90 detik.",      new Color(0.72f, 0.56f, 1.00f));
        RegisterMagicPotion("potion_health_boost",    "Ramuan Vitalitas",         "Memulihkan +45 HP serta mengaktifkan Regenerasi & Ketahanan sementara.",     new Color(1.00f, 0.84f, 0.26f));

        // ── BUKU SIHIR POSITIF REFERENSI MINECRAFT (ENCHANTED BOOKS) ──
        RegisterMagicBook("book_sharpness",       "Buku Sihir: Sharpness V",       "Mantra ketajaman senjata: +35% damage serangan selama 5 menit.",             new Color(0.86f, 0.42f, 1.00f));
        RegisterMagicBook("book_protection",      "Buku Sihir: Protection IV",     "Mantra pelindung zirah: -30% damage diterima selama 5 menit.",               new Color(0.54f, 0.76f, 1.00f));
        RegisterMagicBook("book_efficiency",      "Buku Sihir: Efficiency V",      "Mantra penambang cepat: +50% kecepatan tambang ore selama 5 menit.",         new Color(1.00f, 0.84f, 0.34f));
        RegisterMagicBook("book_fortune",         "Buku Sihir: Fortune III",       "Mantra keberuntungan: peluang 2× hasil tambang ore selama 5 menit.",         new Color(0.32f, 0.98f, 0.56f));
        RegisterMagicBook("book_looting",         "Buku Sihir: Looting III",       "Mantra jarahan: +50% bonus XP saat mengalahkan monster selama 5 menit.",     new Color(1.00f, 0.72f, 0.32f));
        RegisterMagicBook("book_depth_strider",   "Buku Sihir: Depth Strider III", "Mantra penyelam: +45% kecepatan berenang di air selama 5 menit.",            new Color(0.26f, 0.90f, 1.00f));
        RegisterMagicBook("book_mending",         "Buku Sihir: Mending",           "Mantra pemulihan: memulihkan +14 HP setiap mengalahkan monster (5 menit).",  new Color(0.46f, 1.00f, 0.62f));
        RegisterMagicBook("book_feather_falling", "Buku Sihir: Feather Falling IV","Mantra bulu ringan: melindungi dari luka jatuh selama 5 menit.",              new Color(0.86f, 0.94f, 1.00f));
    }

    private static void RegisterMagicPotion(string id, string name, string desc, Color col)
    {
        Register(new ItemData
        {
            id = id,
            name = name,
            description = desc,
            category = ItemCategory.Konsumsi,
            isUsable = true,
            maxStack = 16,
            iconColor = col,
            iconSymbol = "🧪"
        });
    }

    private static void RegisterMagicBook(string id, string name, string desc, Color col)
    {
        Register(new ItemData
        {
            id = id,
            name = name,
            description = desc,
            category = ItemCategory.Konsumsi,
            isUsable = true,
            maxStack = 8,
            iconColor = col,
            iconSymbol = "📖"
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
