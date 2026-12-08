using UnityEngine;

/// <summary>
/// Katalog lengkap item &amp; perlengkapan ala permainan blok bertahan hidup hingga pembaruan terbaru (v26.66):
/// - Seluruh tingkatan material: Kayu, Batu, Tembaga (Copper Age), Besi, Emas, Berlian, Kristal, &amp; Netherite
/// - Senjata &amp; alat lengkap: Pedang, Kapak, Beliung, Sekop, Cangkul, Tombak (Spear), Gada (Mace), Busur Silang, Perisai
/// - Zirah penuh: Helm, Baju Zirah, Celana Zirah, Sepatu Bot (Kulit, Tembaga, Besi, Emas, Berlian, Netherite)
/// - Blok bangunan, pencahayaan, penyimpanan (Peti Tembaga, Rak Pajangan/Shelf), mekanisme Redstone &amp; Crafter
/// - Item terbaru v26.x / v26.66: Golden Dandelion, Name Tag rakitan, Bundle, Harness, Dried Ghast,
///   Tangga/Lempeng Wol, Tempat Tidur Jerami, Bantal Duduk, Kayu Poplar, Wind Charge, Resin Brick, &amp; Lentera Tembaga
/// </summary>
public static class EldaraMinecraftCatalog
{
    private static bool registered;

    public static void RegisterAll()
    {
        if (registered) return;
        registered = true;

        // ── 1. BAHAN DASAR, BIJIH, LOGAM, BONGKAH (NUGGET), & BAHAN KHUSUS ──
        Mat("planks",          "Papan Kayu Rimba",        "Papan kayu olahan serbaguna untuk meja, peti, pintu, tangga, & alat.", 64, new Color(0.74f, 0.54f, 0.30f));
        Mat("poplar_planks",   "Papan Kayu Poplar",       "Papan kayu putih pucat bertekstur halus dari hutan Poplar (v26).", 64, new Color(0.86f, 0.80f, 0.64f));
        Mat("stick",           "Tongkat Kayu",            "Tangkai kayu ramping untuk gagang senjata, beliung, tombak, pagar, & obor.", 64, new Color(0.62f, 0.42f, 0.20f));
        Mat("string_item",     "Benang Serat Kuat",       "Benang halus dari pintalan wol atau jaring untuk busur, joran, & bundel.", 64, new Color(0.92f, 0.92f, 0.90f));
        Mat("paper",           "Kertas Gulung",           "Lembaran kertas bersih untuk buku, peta penjelajah, & label nama.", 64, new Color(0.95f, 0.94f, 0.88f));
        Mat("book",            "Buku Catatan",            "Buku bersampul kulit untuk rak perpustakaan & meja sihir.", 64, new Color(0.68f, 0.44f, 0.22f));
        Mat("charcoal",        "Arang Kayu Bakar",        "Arang hasil pembakaran kayu di tungku. Setara batu bara untuk bahan bakar & obor.", 64, new Color(0.20f, 0.20f, 0.22f));
        Mat("copper_ore",      "Bijih Tembaga",           "Urat mineral tembaga jingga-kehijauan dari bebatuan perbukitan.", 64, new Color(0.84f, 0.48f, 0.26f));
        Mat("copper_ingot",    "Batangan Tembaga",        "Logam tembaga murni hasil peleburan tungku untuk alat, zirah, lentera, & peti tembaga.", 64, new Color(0.86f, 0.46f, 0.24f));
        Mat("iron_ingot",      "Batangan Besi",           "Logam besi tempa murni hasil peleburan bijih besi di tungku.", 64, new Color(0.82f, 0.86f, 0.92f));
        Mat("copper_nugget",   "Bongkah Tembaga",         "Kepingan kecil tembaga untuk rantai, terali, & kerajinan presisi.", 64, new Color(0.88f, 0.50f, 0.28f));
        Mat("iron_nugget",     "Bongkah Besi",            "Kepingan besi kecil untuk rantai besi, lentera, & label nama.", 64, new Color(0.76f, 0.80f, 0.86f));
        Mat("gold_nugget",     "Bongkah Emas",            "Kepingan emas berkilau untuk apel/wortel emas & Dandelion Emas.", 64, new Color(0.98f, 0.82f, 0.22f));
        Mat("netherite_scrap", "Serpihan Netherite",      "Pecahan logam purba sangat langka dan tahan panas ekstrem.", 64, new Color(0.42f, 0.28f, 0.26f));
        Mat("netherite_ingot", "Batangan Netherite",      "Logam paduan terkuat dari serpihan purba & emas untuk perlengkapan tingkat tertinggi.", 64, new Color(0.32f, 0.29f, 0.34f));
        Mat("redstone_dust",   "Bubuk Redstone",          "Mineral penghantar energi merah menyala untuk sirkuit & mekanisme otomatis.", 64, new Color(0.92f, 0.14f, 0.16f));
        Mat("quartz_crystal",  "Kristal Kuarsa",          "Mineral kuarsa putih bening untuk pengamat (Observer) & detektor cahaya.", 64, new Color(0.94f, 0.92f, 0.88f));
        Mat("flint",           "Batu Api (Flint)",        "Batu pecah tajam penghasil percikan api untuk anak panah & pemantik.", 64, new Color(0.28f, 0.30f, 0.34f));
        Mat("gunpowder",       "Bubuk Mesiu",             "Bubuk mudah meledak hasil olahan batu bara & batu api untuk bahan TNT.", 64, new Color(0.42f, 0.42f, 0.45f));
        Mat("breeze_rod",      "Tongkat Angin (Breeze)",  "Batang energi pusaran angin untuk meracik Wind Charge & Gada Berat (Mace).", 64, new Color(0.56f, 0.78f, 0.98f));
        Mat("wind_charge",     "Muatan Angin",            "Bola energi angin yang memantul dan melontarkan musuh.", 64, new Color(0.72f, 0.90f, 1.00f));
        Mat("heavy_core",      "Inti Besi Berat",         "Blok inti padat luar biasa berat sebagai kepala Gada (Mace).", 64, new Color(0.34f, 0.38f, 0.44f));
        Mat("resin_brick",     "Bata Resin Pucat",        "Bata jingga mengilap hasil peleburan getah resin hutan pucat.", 64, new Color(0.92f, 0.44f, 0.14f));
        Mat("glass",           "Blok Kaca Bening",        "Kaca transparan hasil peleburan di tungku untuk jendela, botol, & pelana terbang.", 64, new Color(0.74f, 0.92f, 0.98f));
        Mat("brick",           "Bata Merah Bakar",        "Bata tanah liat matang untuk pot bunga dan dinding kokoh.", 64, new Color(0.76f, 0.32f, 0.24f));
        Mat("obsidian",        "Batu Obsidian Hitam",     "Batu vulkanik super keras ungu-hitam untuk meja sihir & portal.", 64, new Color(0.18f, 0.12f, 0.28f));

        // ── 2. ALAT & SENJATA SEMUA TINGKATAN (WOOD, STONE, COPPER, IRON, GOLD, DIAMOND, NETHERITE) ──
        RegisterToolTier("wood",      "Kayu",      0.55f, new Color(0.68f, 0.48f, 0.26f));
        RegisterToolTier("stone",     "Batu",      0.68f, new Color(0.60f, 0.62f, 0.66f));
        RegisterToolTier("copper",    "Tembaga",   0.78f, new Color(0.88f, 0.48f, 0.24f));
        // Besi: sword_iron, pickaxe_iron, axe_iron, hoe_iron sudah ada; lengkapi Sekop & Tombak Besi
        Tool("shovel_iron", "Sekop Besi",       "Sekop besi kokoh untuk menggali tanah, pasir, & kerikil dengan cepat.", 1f, new Color(0.76f, 0.82f, 0.88f));
        Tool("spear_iron",  "Tombak Besi",      "Tombak berjangkauan jauh dengan daya tusuk tinggi saat berlari.", 1f, new Color(0.80f, 0.86f, 0.92f));
        RegisterToolTier("gold",      "Emas",      0.62f, new Color(0.98f, 0.80f, 0.20f));
        RegisterToolTier("diamond",   "Berlian",   0.98f, new Color(0.30f, 0.92f, 0.98f));
        RegisterToolTier("netherite", "Netherite", 1.00f, new Color(0.36f, 0.32f, 0.38f));

        // Senjata & Alat Khusus Lainya
        Tool("crossbow",        "Busur Silang (Crossbow)", "Busur silang mekanis bertenaga besar dengan tembakan anak panah berkecepatan tinggi.", 0.96f, new Color(0.58f, 0.38f, 0.20f));
        Tool("mace",            "Gada Berat (Mace)",       "Senjata penghancur berat dari Inti Berat & Tongkat Angin — serangan terjun berdaya hancur besar!", 1.0f, new Color(0.54f, 0.72f, 0.92f));
        Tool("shield",          "Perisai Pelindung",       "Perisai kayu berlapis besi untuk menahan serangan panah & tebasan musuh.", 1.0f, new Color(0.66f, 0.48f, 0.26f));
        Tool("shears",          "Gunting Wol Besi",        "Alat cukur wol domba tanpa melukai ternak serta pemotong dedaunan.", 0.90f, new Color(0.80f, 0.84f, 0.88f));
        Tool("fishing_rod",     "Joran Pancing Kayu",      "Alat pancing ikan sungai & danau memakai benang serat kuat.", 0.85f, new Color(0.64f, 0.42f, 0.20f));
        Tool("flint_and_steel", "Pemantik Api Besi",       "Pemantik api baja & batu api untuk menyalakan api unggun & portal.", 0.80f, new Color(0.78f, 0.80f, 0.84f));
        Tool("spyglass",        "Teropong Tembaga Kristal","Teropong penjelajah dari tembaga & kristal amethyst untuk melihat jarak jauh.", 1.0f, new Color(0.86f, 0.50f, 0.26f));
        Tool("brush",           "Kuas Arkeologi",          "Kuas halus berbahan bulu & tembaga untuk menyikat pasir kuno.", 0.85f, new Color(0.84f, 0.62f, 0.30f));

        // ── 3. ZIRAH / ARMOR SEMUA TINGKATAN (LEATHER, COPPER, IRON, GOLD, DIAMOND, NETHERITE) ──
        RegisterArmorTier("leather",   "Kulit",     0.65f, new Color(0.68f, 0.42f, 0.22f));
        RegisterArmorTier("copper",    "Tembaga",   0.78f, new Color(0.88f, 0.48f, 0.24f));
        RegisterArmorTier("iron",      "Besi",      0.88f, new Color(0.80f, 0.85f, 0.90f));
        RegisterArmorTier("gold",      "Emas",      0.74f, new Color(0.98f, 0.80f, 0.20f));
        RegisterArmorTier("diamond",   "Berlian",   0.96f, new Color(0.30f, 0.92f, 0.98f));
        RegisterArmorTier("netherite", "Netherite", 1.00f, new Color(0.36f, 0.32f, 0.38f));

        // ── 4. BLOK KERAJINAN, PENYIMPANAN, PENCAHAYAAN, & FURNITUR (TERMASUK v26) ──
        Mat("crafting_table",   "Meja Kerajinan",         "Meja kerja kayu 3x3 untuk merakit alat, senjata, zirah, & blok.", 64, new Color(0.72f, 0.48f, 0.26f));
        Mat("furnace_block",    "Tungku Batu (Furnace)",  "Tungku batu untuk memanggang daging/ikan & melebur bijih menjadi logam (+XP).", 64, new Color(0.50f, 0.52f, 0.56f));
        Mat("blast_furnace",    "Tungku Pelebur Cepat",   "Tungku lapis besi untuk melebur bijih mineral dua kali lebih cepat.", 64, new Color(0.46f, 0.48f, 0.54f));
        Mat("smoker_block",     "Tungku Pengasap",        "Tungku khusus memasak bahan makanan dan daging secara cepat.", 64, new Color(0.58f, 0.42f, 0.28f));
        Mat("smithing_table",   "Meja Tempa (Smithing)",  "Meja pengrajin besi untuk meningkatkan perlengkapan ke tingkat Netherite.", 64, new Color(0.38f, 0.40f, 0.46f));
        Mat("anvil_block",      "Paron Besi",             "Paron tempa berat untuk memperbaiki senjata dan menggabungkan perlengkapan.", 64, new Color(0.32f, 0.34f, 0.38f));
        Mat("stonecutter",      "Pemotong Batu",          "Meja gergaji putar presisi untuk membentuk tangga & dinding batu.", 64, new Color(0.62f, 0.64f, 0.68f));
        Mat("grindstone",       "Batu Asah (Grindstone)", "Batu asah berputar untuk memperbaiki keawetan alat.", 64, new Color(0.64f, 0.64f, 0.66f));
        Mat("enchanting_table", "Meja Sihir Kuno",        "Meja obsidian bertatah berlian dan buku sakral untuk memberkati senjata.", 64, new Color(0.54f, 0.24f, 0.72f));

        Mat("chest",            "Peti Penyimpanan Kayu",  "Peti kayu luas untuk menyimpan perlengkapan dan harta petualang.", 64, new Color(0.74f, 0.50f, 0.22f));
        Mat("copper_chest",     "Peti Tembaga (v26)",     "Peti berpelindung pelat tembaga yang dapat berpatina alami.", 64, new Color(0.86f, 0.48f, 0.24f));
        Mat("barrel",           "Tong Penyimpanan",       "Tong kayu kokoh bergaya dermaga nelayan untuk penyimpanan kompak.", 64, new Color(0.64f, 0.42f, 0.22f));
        Mat("bookshelf",        "Rak Buku Kayu",          "Rak buku bertingkat untuk dekorasi ruangan dan penguat meja sihir.", 64, new Color(0.72f, 0.50f, 0.28f));
        Mat("oak_shelf",        "Rak Pajangan Kayu (v26)","Rak dinding serbaguna (Shelf) untuk memajang alat & koleksi item.", 64, new Color(0.76f, 0.56f, 0.32f));

        Mat("bed_wool",         "Tempat Tidur Wol",       "Kasur hangat dari kayu dan wol domba untuk beristirahat melewati malam.", 1, new Color(0.86f, 0.26f, 0.26f));
        Mat("straw_bed",        "Tempat Tidur Jerami (v26)","Tempat tidur alami berlapis jerami gandum lembut (v26).", 1, new Color(0.88f, 0.74f, 0.30f));
        Mat("cushion",          "Bantal Duduk (v26)",     "Bantal empuk berlapis wol dan bulu untuk dekorasi kursi & ruang santai.", 64, new Color(0.90f, 0.64f, 0.34f));

        Mat("wooden_door",      "Pintu Kayu",             "Pintu papan kayu dua engsel untuk jalan masuk rumah & kandang.", 64, new Color(0.68f, 0.46f, 0.22f));
        Mat("wooden_fence",     "Pagar Kayu",             "Pagar pembatas pekarangan dan kandang ternak desa.", 64, new Color(0.70f, 0.48f, 0.26f));
        Mat("wooden_stairs",    "Tangga Kayu",            "Blok tangga papan kayu untuk naik antar lantai bangunan.", 64, new Color(0.72f, 0.52f, 0.28f));
        Mat("wooden_slab",      "Lempeng Kayu (Slab)",    "Lempeng papan kayu tipis untuk atap, jalan setapak, & dekorasi.", 64, new Color(0.74f, 0.54f, 0.30f));
        Mat("wool_stairs",      "Tangga Wol (v26)",       "Blok tangga berbahan wol lembut untuk interior penuh warna.", 64, new Color(0.92f, 0.88f, 0.82f));
        Mat("wool_slab",        "Lempeng Wol (v26)",      "Lempeng wol lembut setengah blok untuk karpet tebal & sofa.", 64, new Color(0.92f, 0.90f, 0.84f));
        Mat("ladder",           "Tangga Panjat Kayu",     "Tangga vertikal untuk memanjat menara pengawas & tambang.", 64, new Color(0.68f, 0.48f, 0.24f));
        Mat("cobblestone_wall", "Dinding Batu Pertahanan","Tembok batu gunung pembatas benteng dan menara desa.", 64, new Color(0.56f, 0.58f, 0.62f));
        Mat("stone_bricks",     "Bata Batu Halus",        "Blok batu pahat halus untuk kastil, kuil, dan jembatan.", 64, new Color(0.60f, 0.62f, 0.66f));
        Mat("iron_bars",        "Terali Besi",            "Jeruji besi tempa untuk jendela bengkel & benteng.", 64, new Color(0.70f, 0.74f, 0.80f));
        Mat("copper_bars",      "Terali Tembaga (v26)",   "Jeruji arsitektural berbahan batangan tembaga hangat.", 64, new Color(0.86f, 0.48f, 0.26f));
        Mat("iron_chain",       "Rantai Besi",            "Rantai besi gantung untuk lentera & jembatan.", 64, new Color(0.54f, 0.58f, 0.64f));
        Mat("copper_chain",     "Rantai Tembaga (v26)",   "Rantai logam tembaga dekoratif untuk lentera gantung.", 64, new Color(0.86f, 0.48f, 0.26f));

        Mat("soul_torch",       "Obor Jiwa Biru",         "Obor mistis berapi biru terang penanda jalur aman.", 64, new Color(0.32f, 0.88f, 1.00f));
        Mat("copper_torch",     "Obor Tembaga Hijau (v26)","Obor berapi zamrud-hijau dari bongkah tembaga & batu bara.", 64, new Color(0.30f, 0.94f, 0.58f));
        Mat("lantern",          "Lentera Besi Gantung",   "Lentera kaca berbingkai besi yang memancarkan cahaya hangat stabil.", 64, new Color(1.00f, 0.72f, 0.24f));
        Mat("copper_lantern",   "Lentera Tembaga (v26)",  "Lentera logam tembaga dengan pendar cahaya api zamrud-emas.", 64, new Color(0.36f, 0.90f, 0.56f));
        Mat("campfire",         "Api Unggun Hangat",      "Api unggun kayu & batu bara untuk penerangan kemah & menghangatkan suasana.", 64, new Color(1.00f, 0.48f, 0.14f));

        Mat("copper_block",     "Blok Tembaga Padat",     "Blok logam tembaga padat — bahan inti bangunan & Golem Tembaga.", 64, new Color(0.86f, 0.46f, 0.24f));
        Mat("iron_block",       "Blok Besi Padat",        "Blok logam besi padat untuk konstruksi paron dan suar.", 64, new Color(0.82f, 0.86f, 0.92f));
        Mat("gold_block",       "Blok Emas Murni",        "Blok emas berkilau mewah bernilai tinggi.", 64, new Color(0.98f, 0.82f, 0.20f));
        Mat("diamond_block",    "Blok Berlian Murni",     "Blok permata berlian biru yang sangat berharga.", 64, new Color(0.32f, 0.92f, 1.00f));
        Mat("emerald_block",    "Blok Zamrud Murni",      "Blok permata zamrud hijau cerah.", 64, new Color(0.22f, 0.90f, 0.44f));
        Mat("coal_block",       "Blok Batu Bara",         "Blok batu bara padat tahan bakar 9x lebih lama.", 64, new Color(0.18f, 0.19f, 0.22f));
        Mat("hay_bale",         "Balok Jerami (Hay)",     "Ikatan jerami gandum padat untuk kandang ternak & atap lumbung.", 64, new Color(0.88f, 0.74f, 0.26f));

        // ── 5. MEKANISME & REDSTONE ──
        Mat("crafter_block",    "Perakit Otomatis (Crafter)", "Meja mekanis berdaya Redstone yang dapat merakit resep secara otomatis.", 64, new Color(0.64f, 0.48f, 0.36f));
        Mat("redstone_torch",   "Obor Redstone",          "Sumber daya sinyal Redstone konstan & pembalik logika.", 64, new Color(0.96f, 0.20f, 0.18f));
        Mat("lever",            "Tuas Saklar (Lever)",    "Saklar tuas batu-kayu untuk mengaktifkan pintu, lampu, & piston.", 64, new Color(0.64f, 0.56f, 0.46f));
        Mat("pressure_plate",   "Pelat Tekan Batu",       "Pelat pijakan otomatis yang mengirim sinyal saat diinjak.", 64, new Color(0.60f, 0.62f, 0.66f));
        Mat("piston",           "Piston Pendorong",       "Mekanisme pendorong blok berdaya Redstone.", 64, new Color(0.66f, 0.56f, 0.42f));
        Mat("hopper",           "Corong Penyalur (Hopper)", "Corong besi penyalur otomatis barang ke peti & tungku.", 64, new Color(0.46f, 0.48f, 0.54f));
        Mat("observer",         "Blok Pengamat (Observer)", "Sensor mekanis pendeteksi perubahan blok di depannya.", 64, new Color(0.44f, 0.46f, 0.50f));
        Mat("tnt",              "Blok Peledak TNT",       "Bahan peledak kuat dari bubuk mesiu untuk penggalian cepat.", 64, new Color(0.88f, 0.24f, 0.20f));
        Mat("rail",             "Rel Tambang Besi",       "Jalur rel besi-kayu untuk kereta tambang cepat.", 64, new Color(0.72f, 0.74f, 0.78f));
        Mat("minecart",         "Kereta Tambang Besi",    "Kereta besi untuk berkendara dan mengangkut hasil tambang di rel.", 1, new Color(0.62f, 0.66f, 0.72f));
        Mat("boat_oak",         "Perahu Kayu Dayung",     "Perahu kayu untuk berlayar menyusuri danau dan sungai.", 1, new Color(0.68f, 0.46f, 0.24f));

        // ── 6. UTILITAS, NAVIGASI, & ITEM KHAS PEMBARUAN v26.x / v26.66 ──
        Tool("bucket",          "Ember Besi Kosong",      "Ember besi untuk mengambil air sumur atau memerah susu sapi.", 1.0f, new Color(0.78f, 0.82f, 0.88f), stack: 16);
        Tool("compass",         "Kompas Penunjuk Desa",   "Jarum magnetik penunjuk arah titik awal & desa.", 1.0f, new Color(0.84f, 0.28f, 0.28f), stack: 64);
        Tool("clock",           "Jam Saku Emas",          "Penunjuk waktu siang & malam dari emas dan redstone.", 1.0f, new Color(0.98f, 0.82f, 0.22f), stack: 64);
        Tool("empty_map",       "Peta Penjelajah Kosong", "Gulungan peta kertas dengan kompas untuk memetakan wilayah baru.", 1.0f, new Color(0.88f, 0.82f, 0.64f), stack: 64);
        Tool("lead",            "Tali Penuntun Ternak",   "Tali benang kuat untuk menuntun dan menambatkan hewan ternak.", 1.0f, new Color(0.76f, 0.60f, 0.36f), stack: 64);
        Tool("bundle",          "Kantong Bundel (Bundle)","Tas kecil kulit & benang untuk merapikan bermacam item dalam satu slot.", 1.0f, new Color(0.72f, 0.46f, 0.24f), stack: 1);
        Tool("name_tag",        "Label Nama (v26)",       "Label nama dari kertas & kepingan logam (v26.1) untuk menamai ternak/hewan.", 1.0f, new Color(0.88f, 0.84f, 0.72f), stack: 64);
        Tool("harness",         "Pelana Terbang (Harness)","Pelana kulit, kaca, & wol lembut untuk menunggangi Happy Ghast di udara.", 1.0f, new Color(0.78f, 0.44f, 0.22f), stack: 1);
        Mat("dried_ghast",      "Blok Dried Ghast",       "Makhluk Ghast kering kuno; rendam di air untuk menumbuhkan sahabat terbang.", 64, new Color(0.84f, 0.82f, 0.80f));
        Mat("copper_golem_kit", "Inti Golem Tembaga (v26)","Komponen perakitan Golem Tembaga pembantu penyortir peti.", 64, new Color(0.88f, 0.50f, 0.26f));
        Mat("flower_pot",       "Pot Bunga Bata",         "Pot keramik bata untuk menanam bunga hias di dalam rumah.", 64, new Color(0.74f, 0.36f, 0.24f));
        Mat("painting",         "Lukisan Dinding Berbingkai","Kanvas wol berbingkai tongkat kayu untuk hiasan dinding rumah.", 64, new Color(0.78f, 0.62f, 0.34f));
        Mat("armor_stand",      "Penyangga Zirah Kayu",   "Patung penyangga dari tongkat & batu untuk memajang set zirah lengkap.", 16, new Color(0.72f, 0.56f, 0.36f));
        Mat("banner_village",   "Panji Bendera Desa",     "Panji kehormatan wol berujung tinggi bertiang kayu.", 16, new Color(0.92f, 0.30f, 0.28f));

        // ── 7. MAKANAN & KHUSUS v26 ──
        Food("cooked_fish",     "Ikan Sungai Bakar",      "Ikan sungai panggang hangat hasil olahan tungku (+40 Kenyang & +28 HP).", 28f, 40f, 64, new Color(0.88f, 0.64f, 0.34f));
        Food("sugar",           "Gula Halus",             "Bahan pemanis dari gandum/tebu untuk membuat kue kering & kue tart.", 2f, 6f, 64, new Color(0.96f, 0.96f, 0.98f));
        Food("cookie",          "Kue Kering Gandum",      "Kue kering manis bertekstur renyah (isi 8 buah).", 8f, 16f, 64, new Color(0.78f, 0.52f, 0.26f));
        Food("cake",            "Kue Tart Desa Eldara",   "Kue bertingkat krim susu, telur, gula, & gandum yang sangat mengenyangkan!", 40f, 70f, 1, new Color(0.98f, 0.90f, 0.84f));
        Food("pumpkin_pie",     "Pai Apel Gula Hangat",   "Pai panggang manis berbahan apel, gula, & telur.", 24f, 46f, 64, new Color(0.86f, 0.48f, 0.18f));
        Food("golden_apple",    "Apel Emas Berkilau",     "Apel sakral berlapis emas murni yang memulihkan HP besar & penuh energi!", 85f, 55f, 64, new Color(1.00f, 0.84f, 0.20f));
        Food("golden_dandelion","Dandelion Emas (v26)",   "Bunga emas (v26.1) — disukai lebah & dapat mengatur tumbuh-kembang bayi ternak!", 12f, 20f, 64, new Color(1.00f, 0.88f, 0.24f));
        Food("suspicious_stew", "Sup Herbal Misterius",   "Semangkuk sup hangat berbahan daun herbal & jamur/bunga.", 38f, 42f, 1, new Color(0.52f, 0.84f, 0.44f));
    }

    private static void RegisterToolTier(string tierId, string tierLabel, float dur, Color col)
    {
        Tool($"sword_{tierId}",   $"Pedang {tierLabel}",  $"Pedang tempur berbahan {tierLabel} yang tajam dan andal.", dur, col);
        Tool($"pickaxe_{tierId}", $"Beliung {tierLabel}", $"Beliung penambang batu dan bijih berbahan {tierLabel}.", dur, col);
        Tool($"axe_{tierId}",     $"Kapak {tierLabel}",   $"Kapak penebang pohon berbahan {tierLabel}.", dur, col);
        Tool($"shovel_{tierId}",  $"Sekop {tierLabel}",   $"Sekop penggalian tanah dan pasir berbahan {tierLabel}.", dur, col);
        Tool($"hoe_{tierId}",     $"Cangkul {tierLabel}", $"Cangkul pengolah lahan kebun berbahan {tierLabel}.", dur, col);
        Tool($"spear_{tierId}",   $"Tombak {tierLabel}",  $"Tombak panjang {tierLabel} untuk serangan tusuk & jarak jangkau ekstra.", dur, col);
    }

    private static void RegisterArmorTier(string tierId, string tierLabel, float dur, Color col)
    {
        Tool($"helmet_{tierId}",     $"Helm {tierLabel}",        $"Pelindung kepala berbahan {tierLabel}.", dur, col);
        Tool($"chestplate_{tierId}", $"Baju Zirah {tierLabel}",  $"Pelindung dada kokoh berbahan {tierLabel}.", dur, col);
        Tool($"leggings_{tierId}",   $"Celana Zirah {tierLabel}",$"Pelindung kaki berbahan {tierLabel}.", dur, col);
        Tool($"boots_{tierId}",      $"Sepatu Bot {tierLabel}",  $"Sepatu pelindung berbahan {tierLabel}.", dur, col);
    }

    private static void Mat(string id, string name, string desc, int stack, Color col)
    {
        ItemDatabase.Register(new ItemData
        {
            id = id,
            name = name,
            description = desc,
            category = ItemCategory.Bahan,
            maxStack = stack,
            iconColor = col,
            iconSymbol = ""
        });
    }

    private static void Tool(string id, string name, string desc, float dur, Color col, int stack = 1)
    {
        ItemDatabase.Register(new ItemData
        {
            id = id,
            name = name,
            description = desc,
            category = ItemCategory.Peralatan,
            maxStack = stack,
            hasDurability = stack == 1,
            defaultDurability = dur,
            iconColor = col,
            iconSymbol = ""
        });
    }

    private static void Food(string id, string name, string desc, float heal, float hunger, int stack, Color col)
    {
        ItemDatabase.Register(new ItemData
        {
            id = id,
            name = name,
            description = desc,
            category = ItemCategory.Konsumsi,
            isUsable = true,
            healAmount = heal,
            hungerAmount = hunger,
            maxStack = stack,
            iconColor = col,
            iconSymbol = ""
        });
    }

    // ── HELPER GAMEPLAY UNTUK SEMUA TINGKATAN ALAT & SENJATA ──
    public static bool IsSword(string id)    => !string.IsNullOrEmpty(id) && id.StartsWith("sword_");
    public static bool IsPickaxe(string id)  => !string.IsNullOrEmpty(id) && id.StartsWith("pickaxe_");
    public static bool IsAxe(string id)      => !string.IsNullOrEmpty(id) && id.StartsWith("axe_");
    public static bool IsShovel(string id)   => !string.IsNullOrEmpty(id) && id.StartsWith("shovel_");
    public static bool IsHoe(string id)      => !string.IsNullOrEmpty(id) && id.StartsWith("hoe_");
    public static bool IsSpear(string id)    => !string.IsNullOrEmpty(id) && id.StartsWith("spear_");
    public static bool IsMace(string id)     => id == "mace";
    public static bool IsRangedBow(string id)=> id == "bow_hunter" || id == "crossbow";

    public static int GetTierRank(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        if (id.EndsWith("_netherite")) return 7;
        if (id.EndsWith("_crystal"))   return 6;
        if (id.EndsWith("_diamond"))   return 6;
        if (id.EndsWith("_iron"))      return 4;
        if (id.EndsWith("_copper"))    return 3;
        if (id.EndsWith("_gold"))      return 3;
        if (id.EndsWith("_stone"))     return 2;
        if (id.EndsWith("_wood"))      return 1;
        return 0;
    }

    public static Color GetTierMetalColor(string id)
    {
        if (string.IsNullOrEmpty(id)) return new Color(0.80f, 0.85f, 0.90f);
        if (id.EndsWith("_netherite")) return new Color(0.36f, 0.32f, 0.38f);
        if (id.EndsWith("_diamond"))   return new Color(0.28f, 0.92f, 0.98f);
        if (id.EndsWith("_crystal"))   return new Color(0.32f, 0.94f, 0.92f);
        if (id.EndsWith("_gold"))      return new Color(0.98f, 0.80f, 0.22f);
        if (id.EndsWith("_copper"))    return new Color(0.88f, 0.48f, 0.24f);
        if (id.EndsWith("_stone"))     return new Color(0.58f, 0.60f, 0.64f);
        if (id.EndsWith("_wood"))      return new Color(0.68f, 0.46f, 0.24f);
        if (id.EndsWith("_leather"))   return new Color(0.68f, 0.42f, 0.22f);
        return new Color(0.84f, 0.89f, 0.95f);
    }

    public static float GetMeleeDamage(string heldId, float fallbackUnarmed)
    {
        if (string.IsNullOrEmpty(heldId)) return fallbackUnarmed;
        if (heldId == "mace") return 46f;

        int tier = GetTierRank(heldId);
        if (IsSword(heldId))
        {
            return tier switch
            {
                1 => 18f,
                2 => 22f,
                3 => 26f,
                4 => 30f,
                6 => 38f,
                7 => 44f,
                _ => 28f
            };
        }
        if (IsSpear(heldId))
        {
            return tier switch
            {
                1 => 17f,
                2 => 21f,
                3 => 25f,
                4 => 29f,
                6 => 36f,
                7 => 42f,
                _ => 26f
            };
        }
        if (IsAxe(heldId))
        {
            return tier switch
            {
                1 => 15f,
                2 => 18f,
                3 => 20f,
                4 => 22f,
                6 => 28f,
                7 => 34f,
                _ => 20f
            };
        }
        if (IsPickaxe(heldId))
        {
            return tier switch
            {
                1 => 11f,
                2 => 13f,
                3 => 14f,
                4 => 15f,
                6 => 19f,
                7 => 22f,
                _ => 15f
            };
        }
        if (IsShovel(heldId) || IsHoe(heldId))
        {
            return 11f + tier * 1.4f;
        }
        return fallbackUnarmed;
    }

    public static float GetAxeChopDuration(string heldId)
    {
        return GetTierRank(heldId) switch
        {
            7 => 0.62f,
            6 => 0.75f,
            4 => 1.05f,
            3 => 1.28f,
            2 => 1.55f,
            1 => 1.95f,
            _ => 3.00f
        };
    }

    public static float GetPickaxeMineDuration(string heldId)
    {
        return GetTierRank(heldId) switch
        {
            7 => 0.60f,
            6 => 0.78f,
            4 => 1.15f,
            3 => 1.40f,
            2 => 1.75f,
            1 => 2.25f,
            _ => 3.40f
        };
    }
}
