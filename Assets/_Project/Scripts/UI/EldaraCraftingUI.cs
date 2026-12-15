using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

/// <summary>
/// Menu Kerajinan Cepat & Tungku Desa Eldara beresolusi tinggi dengan teks TextMeshPro SDF tajam,
/// filter kategori, pencarian instan, filter "Siap Buat", serta daftar gulir (ScrollRect).
/// - Dibuka dengan tombol [C] atau tombol "Kerajinan [C]" di jendela Tas Petualang.
/// - Resep Meja Kerajinan memberikan 0 XP; memasak & melebur di Tungku memberikan XP.
/// </summary>
public class EldaraCraftingUI : MonoBehaviour
{
    public static EldaraCraftingUI Instance { get; private set; }

    public bool IsOpen { get; private set; }

    private enum CraftCategory
    {
        All = 0,
        ToolsWeapons = 1,
        Armor = 2,
        BlocksDecor = 3,
        Mechanisms = 4,
        MaterialsFood = 5,
        LatestV26 = 6
    }

    private struct RecipeIngredient
    {
        public string itemId;
        public int count;
        public RecipeIngredient(string id, int qty) { itemId = id; count = qty; }
    }

    private enum CraftStationTier
    {
        Hand = 0,          // Kerajinan Tangan 2x2 (selalu terbuka: papan, tangkai, obor, meja kerajinan)
        CraftingTable = 1, // Meja Kerajinan 3x3 (alat kayu->berlian, zirah, tungku, meja tempa, blok)
        Furnace = 2,       // Tungku Peleburan (lebur bijih, panggang daging, kaca, bata + XP)
        SmithingTable = 3  // Meja Tempa Relik Eldara (Netherite, Gada Berat, Kristal & Relik Gurun)
    }

    private struct CraftRecipe
    {
        public string outputId;
        public int outputQty;
        public string subtitle;
        public RecipeIngredient[] inputs;
        public CraftCategory category;
        public bool isLatestV26;
        public bool isFurnaceRecipe;
        public float furnaceXp;
        public CraftStationTier requiredStation;
    }

    private static CraftStationTier InferStationTier(string outputId, bool isFurnace)
    {
        if (isFurnace) return CraftStationTier.Furnace;

        switch (outputId)
        {
            // Tahap 1: Kerajinan Tangan (2x2) seperti Minecraft — selalu bisa dibuat tanpa meja
            case "planks":
            case "poplar_planks":
            case "stick":
            case "crafting_table":
            case "torch":
            case "soul_torch":
            case "copper_torch":
            case "string_item":
            case "flint":
            case "sugar":
            case "melon_seeds":
            case "bundle":
            case "copper_nugget":
            case "iron_nugget":
            case "gold_nugget":
                return CraftStationTier.Hand;

            // Tahap 4: Meja Tempa & Relik Eldara (tier puncak khas Eldara)
            case "netherite_scrap":
            case "netherite_ingot":
            case "sword_netherite":
            case "pickaxe_netherite":
            case "axe_netherite":
            case "shovel_netherite":
            case "hoe_netherite":
            case "spear_netherite":
            case "helmet_netherite":
            case "chestplate_netherite":
            case "leggings_netherite":
            case "boots_netherite":
            case "mace":
            case "heavy_core":
            case "breeze_rod":
            case "pickaxe_crystal":
            case "enchanting_table":
                return CraftStationTier.SmithingTable;

            // Tahap 2: Meja Kerajinan (3x3)
            default:
                return CraftStationTier.CraftingTable;
        }
    }

    private static CraftRecipe R(
        string outputId, int qty, string subtitle, CraftCategory cat,
        bool v26, params RecipeIngredient[] inputs)
    {
        return new CraftRecipe
        {
            outputId = outputId,
            outputQty = qty,
            subtitle = subtitle,
            category = cat,
            isLatestV26 = v26,
            requiredStation = InferStationTier(outputId, false),
            inputs = inputs
        };
    }

    private static CraftRecipe Smelt(
        string outputId, int qty, string subtitle, float xp, bool v26, params RecipeIngredient[] inputs)
    {
        return new CraftRecipe
        {
            outputId = outputId,
            outputQty = qty,
            subtitle = subtitle,
            category = CraftCategory.MaterialsFood,
            isLatestV26 = v26,
            isFurnaceRecipe = true,
            furnaceXp = xp,
            requiredStation = CraftStationTier.Furnace,
            inputs = inputs
        };
    }

    private static RecipeIngredient In(string id, int qty) => new RecipeIngredient(id, qty);

    private static readonly CraftRecipe[] Recipes =
    {
        // ═══════════════════════════════════════════════════════════════════════
        // TAB 1: MEJA KERAJINAN (0 XP) — BAHAN DASAR & KOMPONEN
        // ═══════════════════════════════════════════════════════════════════════
        R("planks",         4, "Olahan kayu gelondong jadi 4 papan",     CraftCategory.MaterialsFood, false, In("wood", 1)),
        R("poplar_planks",  4, "Papan kayu putih pucat (v26)",           CraftCategory.MaterialsFood, true,  In("wood", 1)),
        R("stick",          4, "Tangkai gagang alat & tombak (4 buah)",  CraftCategory.MaterialsFood, false, In("planks", 2)),
        R("stick",          2, "Tangkai dari 2 batang Bambu Rimba",       CraftCategory.MaterialsFood, true,  In("bamboo", 2)),
        R("string_item",    4, "Pintalan serat benang dari wol",         CraftCategory.MaterialsFood, false, In("wool", 1)),
        R("paper",          3, "Lembaran kertas tulis dari serat gandum",CraftCategory.MaterialsFood, false, In("wheat", 3)),
        R("book",           1, "Buku bersampul kulit untuk rak & sihir", CraftCategory.MaterialsFood, false, In("paper", 3), In("leather", 1)),
        R("copper_nugget",  9, "Pecah batangan tembaga jadi 9 keping",   CraftCategory.MaterialsFood, true,  In("copper_ingot", 1)),
        R("iron_nugget",    9, "Pecah batangan besi jadi 9 keping",      CraftCategory.MaterialsFood, false, In("iron_ingot", 1)),
        R("gold_nugget",    9, "Pecah batangan emas jadi 9 keping",      CraftCategory.MaterialsFood, false, In("gold_ingot", 1)),
        R("flint",          2, "Serpihan batu tajam pemicu percikan",    CraftCategory.MaterialsFood, false, In("stone", 2)),
        R("gunpowder",      2, "Campuran batu bara & batu api untuk TNT",CraftCategory.MaterialsFood, false, In("coal", 1), In("flint", 1)),
        R("redstone_dust",  4, "Serbuk energi merah dari kristal & batu",CraftCategory.MaterialsFood, false, In("crystal_ore", 1), In("stone", 1)),
        R("quartz_crystal", 2, "Kristal putih untuk pengamat & mekanisme",CraftCategory.MaterialsFood,false, In("crystal_ore", 1), In("stone", 1)),
        R("breeze_rod",     2, "Tongkat pusaran angin dari relik kuno",  CraftCategory.MaterialsFood, false, In("relic_shard", 2), In("feather", 2)),
        R("wind_charge",    4, "Bola energi angin pelontar musuh",       CraftCategory.ToolsWeapons,  false, In("breeze_rod", 1)),
        R("heavy_core",     1, "Blok inti besi padat untuk merakit Mace",CraftCategory.MaterialsFood, false, In("iron_block", 1), In("relic_shard", 2)),
        R("netherite_scrap",1, "Serpihan logam purba tahan panas (Meja Tempa)", CraftCategory.MaterialsFood, false, In("obsidian", 1), In("relic_shard", 2)),
        R("netherite_ingot",1, "Paduan terkuat dari serpihan & emas (Meja Tempa)", CraftCategory.MaterialsFood, false, In("netherite_scrap", 4), In("gold_ingot", 4)),
        R("netherite_ingot",2, "Tempa Relik Gurun Eldara -> 2 Netherite (Meja Tempa)", CraftCategory.MaterialsFood, true, In("relic_desert", 1), In("gold_ingot", 4)),
        R("obsidian",       2, "Batu vulkanik hitam dari batu & air",    CraftCategory.MaterialsFood, false, In("stone", 4), In("water_bucket", 1)),

        // ── MAKANAN & RAMUAN v26 ──
        R("bread",            1, "Memulihkan +35 Kenyang & +15 HP",        CraftCategory.MaterialsFood, false, In("wheat", 3)),
        R("sugar",            2, "Pemanis halus dari gandum pilihan",      CraftCategory.MaterialsFood, false, In("wheat", 2)),
        R("cookie",           8, "Kue kering coklat renyah (Biji Coklat)",  CraftCategory.MaterialsFood, false, In("wheat", 2), In("cocoa_beans", 1)),
        R("melon_seeds",      2, "Ekstrak 2 Benih Semangka siap tanam",     CraftCategory.MaterialsFood, false, In("melon_slice", 1)),
        R("cookie",           8, "Kue kering manis (Gandum + Gula)",        CraftCategory.MaterialsFood, false, In("wheat", 2), In("sugar", 1)),
        R("pumpkin_pie",      1, "Pai panggang hangat apel, gula & telur", CraftCategory.MaterialsFood, false, In("apple", 2), In("sugar", 1), In("egg", 1)),
        R("cake",             1, "Kue tart pesta krim susu, telur & gula", CraftCategory.MaterialsFood, false, In("milk_bucket", 1), In("sugar", 2), In("egg", 1), In("wheat", 3)),
        R("golden_apple",     1, "Apel emas pemulih +85 HP & +55 Kenyang", CraftCategory.MaterialsFood, false, In("apple", 1), In("gold_ingot", 8)),
        R("golden_dandelion", 1, "Bunga emas (v26.1) pakan khusus ternak", CraftCategory.MaterialsFood, true,  In("rare_herb", 1), In("gold_nugget", 8)),
        R("suspicious_stew",  1, "Sup herbal hangat pemulih stamina",      CraftCategory.MaterialsFood, false, In("rare_herb", 2), In("planks", 2)),
        R("health_potion",    1, "Ramuan penyembuh +55 HP instan",         CraftCategory.MaterialsFood, false, In("rare_herb", 2), In("glass", 1)),

        // ═══════════════════════════════════════════════════════════════════════
        // ALAT & SENJATA SEMUA TIER (KAYU -> BATU -> TEMBAGA -> BESI -> EMAS -> BERLIAN -> NETHERITE -> KRISTAL)
        // ═══════════════════════════════════════════════════════════════════════
        // Tier Kayu
        R("sword_wood",   1, "Pedang kayu pemula (18 DMG)",              CraftCategory.ToolsWeapons, false, In("planks", 2), In("stick", 1)),
        R("pickaxe_wood", 1, "Beliung kayu penambang batu & bijih awal", CraftCategory.ToolsWeapons, false, In("planks", 3), In("stick", 2)),
        R("axe_wood",     1, "Kapak kayu penebang pohon awal",           CraftCategory.ToolsWeapons, false, In("planks", 3), In("stick", 2)),
        R("shovel_wood",  1, "Sekop kayu penggalian tanah & pasir",      CraftCategory.ToolsWeapons, false, In("planks", 1), In("stick", 2)),
        R("hoe_wood",     1, "Cangkul kayu pembajak lahan kebun",        CraftCategory.ToolsWeapons, false, In("planks", 2), In("stick", 2)),
        R("spear_wood",   1, "Tombak kayu jangkauan ekstra (v26)",       CraftCategory.ToolsWeapons, true,  In("planks", 1), In("stick", 2)),

        // Tier Batu
        R("sword_stone",   1, "Pedang batu tajam (22 DMG)",              CraftCategory.ToolsWeapons, false, In("stone", 2), In("stick", 1)),
        R("pickaxe_stone", 1, "Beliung batu kuat menambang besi",        CraftCategory.ToolsWeapons, false, In("stone", 3), In("stick", 2)),
        R("axe_stone",     1, "Kapak batu penebang cepat",               CraftCategory.ToolsWeapons, false, In("stone", 3), In("stick", 2)),
        R("shovel_stone",  1, "Sekop batu kokoh",                        CraftCategory.ToolsWeapons, false, In("stone", 1), In("stick", 2)),
        R("hoe_stone",     1, "Cangkul batu tahan lama",                 CraftCategory.ToolsWeapons, false, In("stone", 2), In("stick", 2)),
        R("spear_stone",   1, "Tombak batu bertusuk tajam (v26)",        CraftCategory.ToolsWeapons, true,  In("stone", 1), In("stick", 2)),

        // Tier Tembaga (Copper Age / v26)
        R("sword_copper",   1, "Pedang tembaga seimbang (26 DMG • v26)", CraftCategory.ToolsWeapons, true, In("copper_ingot", 2), In("stick", 1)),
        R("pickaxe_copper", 1, "Beliung tembaga cepat & awet (v26)",     CraftCategory.ToolsWeapons, true, In("copper_ingot", 3), In("stick", 2)),
        R("axe_copper",     1, "Kapak tembaga penebang efisien (v26)",   CraftCategory.ToolsWeapons, true, In("copper_ingot", 3), In("stick", 2)),
        R("shovel_copper",  1, "Sekop tembaga menggali cepat (v26)",     CraftCategory.ToolsWeapons, true, In("copper_ingot", 1), In("stick", 2)),
        R("hoe_copper",     1, "Cangkul tembaga pengolah kebun (v26)",   CraftCategory.ToolsWeapons, true, In("copper_ingot", 2), In("stick", 2)),
        R("spear_copper",   1, "Tombak tembaga jangkauan jauh (v26)",    CraftCategory.ToolsWeapons, true, In("copper_ingot", 1), In("stick", 2)),

        // Tier Besi
        R("sword_iron",   1, "Pedang besi tangguh (30 DMG)",             CraftCategory.ToolsWeapons, false, In("iron_ingot", 2), In("stick", 1)),
        R("pickaxe_iron", 1, "Beliung besi penambang berlian & emas",    CraftCategory.ToolsWeapons, false, In("iron_ingot", 3), In("stick", 2)),
        R("axe_iron",     1, "Kapak besi tebang 3x lebih cepat",         CraftCategory.ToolsWeapons, false, In("iron_ingot", 3), In("stick", 2)),
        R("shovel_iron",  1, "Sekop besi penggalian cepat",              CraftCategory.ToolsWeapons, false, In("iron_ingot", 1), In("stick", 2)),
        R("hoe_iron",     1, "Cangkul besi membajak lahan kebun",        CraftCategory.ToolsWeapons, false, In("iron_ingot", 2), In("stick", 2)),
        R("spear_iron",   1, "Tombak besi daya tusuk tinggi (v26)",      CraftCategory.ToolsWeapons, true,  In("iron_ingot", 1), In("stick", 2)),

        // Tier Emas
        R("sword_gold",   1, "Pedang emas berkilau (26 DMG)",            CraftCategory.ToolsWeapons, false, In("gold_ingot", 2), In("stick", 1)),
        R("pickaxe_gold", 1, "Beliung emas penambang kilat",             CraftCategory.ToolsWeapons, false, In("gold_ingot", 3), In("stick", 2)),
        R("axe_gold",     1, "Kapak emas tebang kilat",                  CraftCategory.ToolsWeapons, false, In("gold_ingot", 3), In("stick", 2)),
        R("shovel_gold",  1, "Sekop emas galian kilat",                  CraftCategory.ToolsWeapons, false, In("gold_ingot", 1), In("stick", 2)),
        R("hoe_gold",     1, "Cangkul emas berkilau",                    CraftCategory.ToolsWeapons, false, In("gold_ingot", 2), In("stick", 2)),
        R("spear_gold",   1, "Tombak emas kilat (v26)",                  CraftCategory.ToolsWeapons, true,  In("gold_ingot", 1), In("stick", 2)),

        // Tier Berlian & Kristal Eldara
        R("sword_diamond",   1, "Pedang berlian super tajam (38 DMG)",   CraftCategory.ToolsWeapons, false, In("diamond", 2), In("stick", 1)),
        R("pickaxe_diamond", 1, "Beliung berlian menambang obsidian",    CraftCategory.ToolsWeapons, false, In("diamond", 3), In("stick", 2)),
        R("axe_diamond",     1, "Kapak berlian tebang instan & kuat",    CraftCategory.ToolsWeapons, false, In("diamond", 3), In("stick", 2)),
        R("shovel_diamond",  1, "Sekop berlian super cepat",             CraftCategory.ToolsWeapons, false, In("diamond", 1), In("stick", 2)),
        R("hoe_diamond",     1, "Cangkul berlian nyaris tak rusak",      CraftCategory.ToolsWeapons, false, In("diamond", 2), In("stick", 2)),
        R("spear_diamond",   1, "Tombak berlian mematikan (v26)",        CraftCategory.ToolsWeapons, true,  In("diamond", 1), In("stick", 2)),
        R("pickaxe_crystal", 1, "Beliung kristal Eldara peluang bijih tinggi", CraftCategory.ToolsWeapons, false, In("crystal_ore", 3), In("stick", 2)),

        // Tier Netherite (Upgrade)
        R("sword_netherite",   1, "Pedang terkuat Netherite (44 DMG)",   CraftCategory.ToolsWeapons, false, In("sword_diamond", 1), In("netherite_ingot", 1)),
        R("pickaxe_netherite", 1, "Beliung tercepat & anti panas",       CraftCategory.ToolsWeapons, false, In("pickaxe_diamond", 1), In("netherite_ingot", 1)),
        R("axe_netherite",     1, "Kapak terkuat Netherite (34 DMG)",    CraftCategory.ToolsWeapons, false, In("axe_diamond", 1), In("netherite_ingot", 1)),
        R("shovel_netherite",  1, "Sekop puncak Netherite",              CraftCategory.ToolsWeapons, false, In("shovel_diamond", 1), In("netherite_ingot", 1)),
        R("hoe_netherite",     1, "Cangkul abadi Netherite",             CraftCategory.ToolsWeapons, false, In("hoe_diamond", 1), In("netherite_ingot", 1)),
        R("spear_netherite",   1, "Tombak Netherite terkuat (42 DMG • v26)", CraftCategory.ToolsWeapons, true, In("spear_diamond", 1), In("netherite_ingot", 1)),

        // Senjata & Perkakas Khusus
        R("bow_hunter",      1, "Busur pemburu jarak jauh",              CraftCategory.ToolsWeapons, false, In("stick", 3), In("string_item", 3)),
        R("crossbow",        1, "Busur silang bertenaga tembak tinggi",  CraftCategory.ToolsWeapons, false, In("stick", 3), In("string_item", 2), In("iron_ingot", 1)),
        R("arrow",           4, "Anak panah bulu tajam (isi 4 buah)",    CraftCategory.ToolsWeapons, false, In("flint", 1), In("stick", 1), In("feather", 1)),
        R("mace",            1, "Gada Berat (46 DMG • Kritis Terjun 2x!)",CraftCategory.ToolsWeapons, false, In("heavy_core", 1), In("breeze_rod", 1)),
        R("shield",          1, "Perisai kayu berlapis besi pelindung",  CraftCategory.ToolsWeapons, false, In("planks", 6), In("iron_ingot", 1)),
        R("shears",          1, "Gunting wol domba tanpa melukai ternak",CraftCategory.ToolsWeapons, false, In("iron_ingot", 2)),
        R("fishing_rod",     1, "Joran pancing ikan danau & sungai",     CraftCategory.ToolsWeapons, false, In("stick", 3), In("string_item", 2)),
        R("flint_and_steel", 1, "Pemantik api baja & batu api",          CraftCategory.ToolsWeapons, false, In("iron_ingot", 1), In("flint", 1)),
        R("spyglass",        1, "Teropong jarak jauh tembaga & kristal", CraftCategory.ToolsWeapons, false, In("copper_ingot", 2), In("crystal_ore", 1)),
        R("brush",           1, "Kuas arkeologi bulu & tembaga",         CraftCategory.ToolsWeapons, false, In("feather", 1), In("copper_ingot", 1), In("stick", 1)),
        R("bucket",          1, "Ember besi untuk mengambil air & susu", CraftCategory.ToolsWeapons, false, In("iron_ingot", 3)),
        R("compass",         1, "Kompas magnetik penunjuk arah desa",    CraftCategory.ToolsWeapons, false, In("iron_ingot", 4), In("redstone_dust", 1)),
        R("clock",           1, "Jam saku emas penunjuk siang & malam",  CraftCategory.ToolsWeapons, false, In("gold_ingot", 4), In("redstone_dust", 1)),
        R("empty_map",       1, "Peta penjelajah kosong",                CraftCategory.ToolsWeapons, false, In("paper", 8), In("compass", 1)),
        R("lead",            2, "Tali penuntun & penambat ternak",       CraftCategory.ToolsWeapons, false, In("string_item", 5)),
        R("bundle",          1, "Kantong Bundel penyimpan banyak item",  CraftCategory.ToolsWeapons, false, In("leather", 1), In("string_item", 1)),
        R("name_tag",        1, "Label Nama ternak/hewan (v26.1)",       CraftCategory.ToolsWeapons, true,  In("paper", 1), In("iron_nugget", 1)),
        R("harness",         1, "Pelana terbang Happy Ghast (v26)",      CraftCategory.ToolsWeapons, true,  In("leather", 3), In("glass", 2), In("wool", 1)),

        // ═══════════════════════════════════════════════════════════════════════
        // ZIRAH LENGKAP (KULIT, TEMBAGA v26, BESI, EMAS, BERLIAN, NETHERITE)
        // ═══════════════════════════════════════════════════════════════════════
        R("helmet_leather",     1, "Helm kulit ringan petualang",        CraftCategory.Armor, false, In("leather", 5)),
        R("chestplate_leather", 1, "Baju zirah kulit hangat",            CraftCategory.Armor, false, In("leather", 8)),
        R("leggings_leather",   1, "Celana kulit fleksibel",             CraftCategory.Armor, false, In("leather", 7)),
        R("boots_leather",      1, "Sepatu bot kulit perjalanan",        CraftCategory.Armor, false, In("leather", 4)),

        R("helmet_copper",      1, "Helm tembaga berkilau (v26)",        CraftCategory.Armor, true,  In("copper_ingot", 5)),
        R("chestplate_copper",  1, "Baju zirah tembaga tangguh (v26)",   CraftCategory.Armor, true,  In("copper_ingot", 8)),
        R("leggings_copper",    1, "Celana zirah tembaga (v26)",         CraftCategory.Armor, true,  In("copper_ingot", 7)),
        R("boots_copper",       1, "Sepatu bot tembaga (v26)",           CraftCategory.Armor, true,  In("copper_ingot", 4)),

        R("helmet_iron",        1, "Helm besi prajurit desa",            CraftCategory.Armor, false, In("iron_ingot", 5)),
        R("chestplate_iron",    1, "Baju zirah besi pelindung kuat",     CraftCategory.Armor, false, In("iron_ingot", 8)),
        R("leggings_iron",      1, "Celana zirah besi kokoh",            CraftCategory.Armor, false, In("iron_ingot", 7)),
        R("boots_iron",         1, "Sepatu bot besi pelindung",          CraftCategory.Armor, false, In("iron_ingot", 4)),

        R("helmet_gold",        1, "Helm emas bangsawan",                CraftCategory.Armor, false, In("gold_ingot", 5)),
        R("chestplate_gold",    1, "Baju zirah emas mewah",              CraftCategory.Armor, false, In("gold_ingot", 8)),
        R("leggings_gold",      1, "Celana zirah emas",                  CraftCategory.Armor, false, In("gold_ingot", 7)),
        R("boots_gold",         1, "Sepatu bot emas",                    CraftCategory.Armor, false, In("gold_ingot", 4)),

        R("helmet_diamond",     1, "Helm berlian pelindung elite",       CraftCategory.Armor, false, In("diamond", 5)),
        R("chestplate_diamond", 1, "Baju zirah berlian pertahanan tinggi",CraftCategory.Armor, false, In("diamond", 8)),
        R("leggings_diamond",   1, "Celana zirah berlian",               CraftCategory.Armor, false, In("diamond", 7)),
        R("boots_diamond",      1, "Sepatu bot berlian",                 CraftCategory.Armor, false, In("diamond", 4)),

        R("helmet_netherite",     1, "Helm terkuat tahan api Netherite", CraftCategory.Armor, false, In("helmet_diamond", 1), In("netherite_ingot", 1)),
        R("chestplate_netherite", 1, "Baju zirah terkuat Netherite",     CraftCategory.Armor, false, In("chestplate_diamond", 1), In("netherite_ingot", 1)),
        R("leggings_netherite",   1, "Celana zirah terkuat Netherite",   CraftCategory.Armor, false, In("leggings_diamond", 1), In("netherite_ingot", 1)),
        R("boots_netherite",      1, "Sepatu bot terkuat Netherite",     CraftCategory.Armor, false, In("boots_diamond", 1), In("netherite_ingot", 1)),

        // ═══════════════════════════════════════════════════════════════════════
        // MEJA KERJA, PENYIMPANAN, PENERANGAN & BLOK DEKORASI (TERMASUK v26)
        // ═══════════════════════════════════════════════════════════════════════
        R("crafting_table",   1, "Meja kerajinan 3x3 portabel",          CraftCategory.BlocksDecor, false, In("planks", 4)),
        R("furnace_block",    1, "Tungku batu untuk memasak & melebur",  CraftCategory.BlocksDecor, false, In("stone", 8)),
        R("blast_furnace",    1, "Tungku pelebur logam 2x lebih cepat",  CraftCategory.BlocksDecor, false, In("furnace_block", 1), In("iron_ingot", 5), In("stone", 3)),
        R("smoker_block",     1, "Tungku pengasap daging & ikan cepat",  CraftCategory.BlocksDecor, false, In("furnace_block", 1), In("wood", 4)),
        R("smithing_table",   1, "Meja tempa tingkat lanjut Netherite",  CraftCategory.BlocksDecor, false, In("planks", 4), In("iron_ingot", 2)),
        R("anvil_block",      1, "Paron besi perbaikan senjata",         CraftCategory.BlocksDecor, false, In("iron_block", 3), In("iron_ingot", 4)),
        R("stonecutter",      1, "Mesin gergaji batu presisi",           CraftCategory.BlocksDecor, false, In("iron_ingot", 1), In("stone", 3)),
        R("grindstone",       1, "Batu asah perbaikan keawetan alat",    CraftCategory.BlocksDecor, false, In("stick", 2), In("stone", 1), In("planks", 2)),
        R("enchanting_table", 1, "Meja sihir obsidian bertatah berlian", CraftCategory.BlocksDecor, false, In("book", 1), In("diamond", 2), In("obsidian", 4)),

        R("chest",            1, "Peti penyimpanan kayu luas",           CraftCategory.BlocksDecor, false, In("planks", 8)),
        R("copper_chest",     1, "Peti tembaga berpatina alami (v26)",  CraftCategory.BlocksDecor, true,  In("copper_ingot", 8)),
        R("barrel",           1, "Tong penyimpanan ala dermaga",         CraftCategory.BlocksDecor, false, In("planks", 6), In("wooden_slab", 2)),
        R("bookshelf",        1, "Rak buku penguat meja sihir",          CraftCategory.BlocksDecor, false, In("planks", 6), In("book", 3)),
        R("oak_shelf",        2, "Rak pajangan dinding kayu (v26)",      CraftCategory.BlocksDecor, true,  In("wood", 6)),
        R("bed_wool",         1, "Kasur wol untuk tidur melewati malam", CraftCategory.BlocksDecor, false, In("wool", 3), In("planks", 3)),
        R("straw_bed",        1, "Tempat tidur jerami lembut (v26)",     CraftCategory.BlocksDecor, true,  In("hay_bale", 2), In("planks", 3)),
        R("cushion",          2, "Bantal duduk empuk dekorasi (v26)",    CraftCategory.BlocksDecor, true,  In("wool", 2), In("feather", 2)),
        R("wooden_door",      3, "Pintu papan kayu (isi 3 buah)",        CraftCategory.BlocksDecor, false, In("planks", 6)),
        R("wooden_fence",     3, "Pagar kayu pembatas kebun & kandang",  CraftCategory.BlocksDecor, false, In("planks", 4), In("stick", 2)),
        R("wooden_stairs",    4, "Tangga papan kayu bangunan (isi 4)",   CraftCategory.BlocksDecor, false, In("planks", 6)),
        R("wooden_slab",      6, "Lempeng papan kayu atap (isi 6)",      CraftCategory.BlocksDecor, false, In("planks", 3)),
        R("wool_stairs",      4, "Tangga wol lembut penuh warna (v26)",  CraftCategory.BlocksDecor, true,  In("wool", 6)),
        R("wool_slab",        6, "Lempeng karpet wol tebal (v26)",       CraftCategory.BlocksDecor, true,  In("wool", 3)),
        R("ladder",           3, "Tangga panjat vertikal (isi 3)",       CraftCategory.BlocksDecor, false, In("stick", 7)),
        R("cobblestone_wall", 6, "Dinding batu benteng pertahanan",      CraftCategory.BlocksDecor, false, In("stone", 6)),
        R("iron_bars",       16, "Terali besi jendela (isi 16)",         CraftCategory.BlocksDecor, false, In("iron_ingot", 6)),
        R("copper_bars",     16, "Terali tembaga (v26 • isi 16)",        CraftCategory.BlocksDecor, true,  In("copper_ingot", 6)),
        R("iron_chain",       2, "Rantai besi gantung",                  CraftCategory.BlocksDecor, false, In("iron_nugget", 2), In("iron_ingot", 1)),
        R("copper_chain",     2, "Rantai tembaga hangat (v26)",          CraftCategory.BlocksDecor, true,  In("copper_nugget", 2), In("copper_ingot", 1)),
        R("torch",            4, "Obor penerangan hangat (isi 4)",       CraftCategory.BlocksDecor, false, In("coal", 1), In("stick", 1)),
        R("soul_torch",       4, "Obor api biru penanda jalur aman",     CraftCategory.BlocksDecor, false, In("charcoal", 1), In("stick", 1), In("rare_herb", 1)),
        R("copper_torch",     4, "Obor api hijau zamrud (v26)",          CraftCategory.BlocksDecor, true,  In("copper_nugget", 1), In("coal", 1), In("stick", 1)),
        R("lantern",          1, "Lentera besi gantung tahan hujan",     CraftCategory.BlocksDecor, false, In("iron_nugget", 8), In("torch", 1)),
        R("copper_lantern",   1, "Lentera tembaga cahaya hijau (v26)",   CraftCategory.BlocksDecor, true,  In("copper_nugget", 8), In("copper_torch", 1)),
        R("campfire",         1, "Api unggun hangat penghias kemah",     CraftCategory.BlocksDecor, false, In("stick", 3), In("coal", 1), In("wood", 3)),

        // Blok Padat & Dekorasi Rumah
        R("copper_block",     1, "Blok tembaga padat konstruksi",        CraftCategory.BlocksDecor, true,  In("copper_ingot", 9)),
        R("iron_block",       1, "Blok besi padat untuk paron",          CraftCategory.BlocksDecor, false, In("iron_ingot", 9)),
        R("gold_block",       1, "Blok emas murni berkilau",             CraftCategory.BlocksDecor, false, In("gold_ingot", 9)),
        R("diamond_block",    1, "Blok permata berlian murni",           CraftCategory.BlocksDecor, false, In("diamond", 9)),
        R("emerald_block",    1, "Blok permata zamrud murni",            CraftCategory.BlocksDecor, false, In("emerald", 9)),
        R("coal_block",       1, "Blok batu bara tahan bakar lama",      CraftCategory.BlocksDecor, false, In("coal", 9)),
        R("hay_bale",         1, "Balok jerami pakan ternak & atap",     CraftCategory.BlocksDecor, false, In("wheat", 9)),
        R("flower_pot",       1, "Pot bunga bata merah hias",            CraftCategory.BlocksDecor, false, In("brick", 3)),
        R("painting",         1, "Lukisan berbingkai hiasan dinding",    CraftCategory.BlocksDecor, false, In("stick", 8), In("wool", 1)),
        R("armor_stand",      1, "Patung penyangga pemajang zirah",      CraftCategory.BlocksDecor, false, In("stick", 6), In("stone", 1)),
        R("banner_village",   1, "Panji bendera kehormatan desa",        CraftCategory.BlocksDecor, false, In("wool", 6), In("stick", 1)),
        R("dried_ghast",      1, "Blok Dried Ghast (v26 — rendam air!)", CraftCategory.BlocksDecor, true,  In("obsidian", 1), In("feather", 4)),
        R("copper_golem_kit", 1, "Inti Golem Tembaga penyortir peti (v26)",CraftCategory.BlocksDecor, true, In("copper_block", 1), In("redstone_dust", 2)),

        // ═══════════════════════════════════════════════════════════════════════
        // MEKANISME REDSTONE & TRANSPORTASI
        // ═══════════════════════════════════════════════════════════════════════
        R("crafter_block",  1, "Perakit otomatis berdaya Redstone",      CraftCategory.Mechanisms, false, In("iron_ingot", 5), In("crafting_table", 1), In("redstone_dust", 2)),
        R("redstone_torch", 1, "Obor sumber sinyal Redstone konstan",    CraftCategory.Mechanisms, false, In("redstone_dust", 1), In("stick", 1)),
        R("lever",          1, "Tuas saklar mekanis batu & kayu",        CraftCategory.Mechanisms, false, In("stick", 1), In("stone", 1)),
        R("pressure_plate", 1, "Pelat tekan batu pemicu sinyal",         CraftCategory.Mechanisms, false, In("stone", 2)),
        R("piston",         1, "Piston pendorong blok mekanis",          CraftCategory.Mechanisms, false, In("planks", 3), In("stone", 4), In("iron_ingot", 1), In("redstone_dust", 1)),
        R("hopper",         1, "Corong penyalur barang otomatis ke peti",CraftCategory.Mechanisms, false, In("iron_ingot", 5), In("chest", 1)),
        R("observer",       1, "Blok pengamat detektor perubahan blok",  CraftCategory.Mechanisms, false, In("stone", 6), In("redstone_dust", 2), In("quartz_crystal", 1)),
        R("tnt",            1, "Blok peledak kuat penggalian",           CraftCategory.Mechanisms, false, In("gunpowder", 5), In("stone", 4)),
        R("rail",          16, "Jalur rel kereta tambang (isi 16)",      CraftCategory.Mechanisms, false, In("iron_ingot", 6), In("stick", 1)),
        R("minecart",       1, "Kereta tambang pengangkut barang",       CraftCategory.Mechanisms, false, In("iron_ingot", 5)),
        R("boat_oak",       1, "Perahu dayung penjelajah danau",         CraftCategory.Mechanisms, false, In("planks", 5)),

        // ═══════════════════════════════════════════════════════════════════════
        // TAB 2: TUNGKU / FURNACE (MEMASAK & MELEBUR -> MEMBERIKAN XP!)
        // ═══════════════════════════════════════════════════════════════════════
        Smelt("cooked_beef",      1, "Panggang Daging Sapi (+48 Kenyang • +8 XP)",   8f,  false, In("raw_beef", 1)),
        Smelt("cooked_camel_meat",1, "Panggang Daging Unta (+52 Kenyang • +10 XP)", 10f,  true,  In("raw_camel_meat", 1)),
        Smelt("cooked_porkchop", 1, "Panggang Daging Babi (+46 Kenyang • +8 XP)",  8f,  false, In("raw_porkchop", 1)),
        Smelt("cooked_mutton",   1, "Panggang Daging Domba (+42 Kenyang • +7 XP)", 7f,  false, In("raw_mutton", 1)),
        Smelt("cooked_chicken",  1, "Panggang Daging Ayam (+38 Kenyang • +7 XP)",  7f,  false, In("raw_chicken", 1)),
        Smelt("cooked_fish",     1, "Bakar Ikan Sungai (+40 Kenyang • +7 XP)",     7f,  false, In("fish", 1)),
        Smelt("copper_ingot",    1, "Lebur Bijih Tembaga (v26 • +10 XP)",          10f, true,  In("copper_ore", 1)),
        Smelt("iron_ingot",      1, "Lebur Bijih Besi jadi Batangan Besi (+10 XP)",10f, false, In("iron_ore", 1)),
        Smelt("gold_ingot",      1, "Lebur Bijih Emas jadi Batangan Emas (+12 XP)",12f, false, In("gold_ore", 1)),
        Smelt("charcoal",        1, "Bakar Kayu menjadi Arang Bahan Bakar (+5 XP)", 5f, false, In("wood", 1)),
        Smelt("glass",           2, "Lebur Pasir Gurun menjadi Kaca (+6 XP)",    6f,  false, In("sand", 2)),
        Smelt("glass",           2, "Lebur Batu Halus menjadi Kaca (+6 XP)",     6f,  false, In("stone", 2)),
        Smelt("stone_bricks",    2, "Pahat & bakar Batu Halus Istana (+6 XP)",     6f,  false, In("stone", 2)),
        Smelt("brick",           2, "Bakar Tanah/Batu jadi Bata Merah (+6 XP)",    6f,  false, In("stone", 1)),
        Smelt("resin_brick",     2, "Lebur Resin Pucat jadi Bata Jingga (+8 XP)",  8f,  false, In("wood", 1), In("rare_herb", 1))
    };

    private class RecipeRowVisual
    {
        public int recipeIndex;
        public CraftRecipe recipe;
        public GameObject cardGo;
        public Image iconImg;
        public bool iconLoaded;
        public TextMeshProUGUI reqText;
        public Button craftBtn;
        public Image craftBtnBg;
        public TextMeshProUGUI craftBtnLabel;
    }

    private struct CategoryTabVisual
    {
        public CraftCategory cat;
        public Image bg;
        public TextMeshProUGUI label;
    }

    private GameObject canvasGo;
    private GameObject dimmer;
    private GameObject windowRoot;
    private TextMeshProUGUI headerTitleText;
    private TextMeshProUGUI tipBarText;
    private Image tabCraftBg;
    private Image tabFurnaceBg;
    private TextMeshProUGUI tabCraftLabel;
    private TextMeshProUGUI tabFurnaceLabel;
    private GameObject categoryRowGo;
    private GameObject furnaceNoteGo;
    private TextMeshProUGUI furnaceNoteText;
    private TMP_InputField searchInput;
    private Image readyOnlyBg;
    private TextMeshProUGUI readyOnlyLabel;
    private ScrollRect scrollRect;
    private RectTransform gridContentRt;
    private bool showingFurnaceTab;
    private bool uiBuilt;
    private CraftCategory activeCategory = CraftCategory.All;
    private bool readyOnlyFilter;
    private string searchQuery = "";
    private readonly List<RecipeRowVisual> rowVisuals = new List<RecipeRowVisual>();
    private readonly List<CategoryTabVisual> catTabs = new List<CategoryTabVisual>();
    private readonly Queue<RecipeRowVisual> pendingIconQueue = new Queue<RecipeRowVisual>();

    private readonly Color goldColor = new Color(0.96f, 0.81f, 0.42f, 1f);
    private readonly Color cardColor = new Color(0.055f, 0.075f, 0.125f, 0.96f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        EnsureExists();
        EldaraFurnaceStation.EnsureOnVillageForge();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (Instance != null)
            {
                Instance.SetOpen(false);
                if (Instance.canvasGo != null) Instance.canvasGo.SetActive(false);
            }
            return;
        }
        EnsureExists();
        EldaraFurnaceStation.EnsureOnVillageForge();
    }

    public static EldaraCraftingUI EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraCraftingUI>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[EldaraCraftingUI]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraCraftingUI>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        IsOpen = false;
        // UI dan 185 ikon resep dibangun secara lazy saat pemain pertama kali membuka [C] atau Tungku
        // agar masuk Play Mode 100% instan tanpa macet!
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (IsOpen) SetOpen(false);
            return;
        }

        if ((PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) || EldaraCommandConsoleUI.IsAnyOpen)
        {
            if (IsOpen) SetOpen(false);
            return;
        }

        if (DialogueManager.Instance != null && DialogueManager.Instance.IsActive)
        {
            if (IsOpen) SetOpen(false);
            return;
        }

        var kb = Keyboard.current;
        if (kb != null)
        {
            bool typingSearch = IsOpen && searchInput != null && searchInput.isFocused;
            bool chordHeld = (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)
                          && (kb.leftAltKey.isPressed  || kb.rightAltKey.isPressed);
            if (!typingSearch && !chordHeld && EldaraInputBindings.WasPressedThisFrame(ControlAction.Crafting))
            {
                SetOpen(!IsOpen);
            }
            else if ((kb.escapeKey.wasPressedThisFrame || (!typingSearch && EldaraInputBindings.WasPressedThisFrame(ControlAction.MenuCancel))) && IsOpen)
            {
                if (typingSearch)
                {
                    if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                    searchInput.DeactivateInputField();
                }
                else
                {
                    SetOpen(false);
                }
            }
        }

        if (IsOpen)
        {
            FitWindowToCanvas();
            PumpLazyIconQueue(maxPerFrame: 14);
        }
    }

    private void PumpLazyIconQueue(int maxPerFrame)
    {
        int baked = 0;
        while (baked < maxPerFrame && pendingIconQueue.Count > 0)
        {
            var rv = pendingIconQueue.Dequeue();
            if (rv == null || rv.iconLoaded || rv.iconImg == null) continue;
            var def = ItemDatabase.Get(rv.recipe.outputId);
            rv.iconImg.sprite = def != null
                ? def.GetSprite()
                : EldaraItemIconFactory.GetItemIcon(rv.recipe.outputId, Color.white);
            rv.iconImg.color = Color.white;
            rv.iconLoaded = true;
            baked++;
        }
    }

    public void Toggle() => SetOpen(!IsOpen);
    public void Close() => SetOpen(false);

    public void OpenFurnaceTab()
    {
        showingFurnaceTab = true;
        SetOpen(true);
    }

    public void SetOpen(bool open)
    {
        if (!open && !uiBuilt)
        {
            IsOpen = false;
            return;
        }

        if (open && !uiBuilt)
        {
            BuildUI();
            uiBuilt = true;
        }

        if (open && InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
            InventoryUI.Instance.SetOpen(false);
        if (open && EldaraWorldMapUI.IsFullMapOpen)
            EldaraWorldMapUI.CloseFullMapStatic();

        IsOpen = open;
        if (canvasGo != null)
        {
            if (open && !canvasGo.activeSelf) canvasGo.SetActive(true);
            var cv = canvasGo.GetComponent<Canvas>();
            if (cv) cv.enabled = true;
        }
        if (windowRoot != null) windowRoot.SetActive(open);
        if (dimmer != null) dimmer.SetActive(open);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        bool pausedByMenu = PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused;
        bool openByInv = InventoryUI.Instance != null && InventoryUI.Instance.IsOpen;
        if (!pausedByMenu && !openByInv)
        {
            Time.timeScale = open ? 0f : 1f;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;

            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) player.inputLocked = open;
        }

        if (open)
        {
            EldaraWorldDrop.FlushPendingDrops();
            FitWindowToCanvas();
            RefreshRecipes();
            if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void FitWindowToCanvas()
    {
        if (windowRoot == null || canvasGo == null) return;
        var cRt = canvasGo.GetComponent<RectTransform>();
        if (cRt == null || cRt.rect.width <= 10f || cRt.rect.height <= 10f) return;

        float sx = (cRt.rect.width  * 0.94f) / 1260f;
        float sy = (cRt.rect.height * 0.92f) / 820f;
        float fit = Mathf.Clamp(Mathf.Min(sx, sy), 0.50f, 1.0f);
        windowRoot.transform.localScale = new Vector3(fit, fit, 1f);
    }

    private void BuildUI()
    {
        canvasGo = new GameObject("EldaraCraftingCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 96;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        dimmer = new GameObject("Dimmer", typeof(RectTransform), typeof(Image), typeof(Button));
        dimmer.transform.SetParent(canvasGo.transform, false);
        var dRt = dimmer.GetComponent<RectTransform>();
        dRt.anchorMin = Vector2.zero; dRt.anchorMax = Vector2.one;
        dRt.offsetMin = Vector2.zero; dRt.offsetMax = Vector2.zero;
        dimmer.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.05f, 0.64f);
        var dBtn = dimmer.GetComponent<Button>();
        dBtn.transition = Selectable.Transition.None;
        DisableNav(dBtn);
        dBtn.onClick.AddListener(Close);

        Sprite cardSp    = EldaraItemIconFactory.GetRoundedPanelSprite(24, true,  true, new Color(0.92f, 0.78f, 0.45f, 0.88f));
        Sprite headerSp  = EldaraItemIconFactory.GetRoundedPanelSprite(16, true,  true, new Color(0.90f, 0.76f, 0.44f, 0.62f));
        Sprite rowSp     = EldaraItemIconFactory.GetRoundedPanelSprite(16, false, true, new Color(0.52f, 0.58f, 0.72f, 0.36f));
        Sprite iconBoxSp = EldaraItemIconFactory.GetRoundedPanelSprite(13, false, true, new Color(0.88f, 0.74f, 0.42f, 0.52f));
        Sprite btnSp     = EldaraItemIconFactory.GetRoundedPanelSprite(12, true,  true, new Color(0.55f, 0.94f, 0.64f, 0.68f));
        Sprite closeSp   = EldaraItemIconFactory.GetRoundedPanelSprite(12, true,  true, new Color(1.00f, 0.58f, 0.58f, 0.72f));
        Sprite tasSp     = EldaraItemIconFactory.GetRoundedPanelSprite(12, true,  true, new Color(0.92f, 0.78f, 0.45f, 0.68f));
        Sprite pillSp    = EldaraItemIconFactory.GetRoundedPanelSprite(10, true,  true, new Color(0.68f, 0.76f, 0.92f, 0.48f));
        Sprite scrollBg  = EldaraItemIconFactory.GetRoundedPanelSprite(16, false, true, new Color(0.28f, 0.34f, 0.48f, 0.35f));

        // Kartu Utama HD (1260 x 820)
        windowRoot = MakeRoundedPanel(canvasGo.transform, "CraftingWindowCard", Vector2.zero, new Vector2(1260f, 820f), cardColor, cardSp);
        var cardShadow = windowRoot.AddComponent<Shadow>();
        cardShadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        cardShadow.effectDistance = new Vector2(0f, -10f);

        // Header Bar (Y: +352)
        var header = MakeRoundedPanel(windowRoot.transform, "HeaderBar", new Vector2(0f, 352f), new Vector2(1200f, 68f),
            new Color(0.09f, 0.125f, 0.205f, 0.96f), headerSp);

        headerTitleText = MakeCrispText(header.transform, "Title", "MEJA KERAJINAN ELDARA",
            new Vector2(-362f, 0f), new Vector2(430f, 44f), 24f, FontStyles.Bold, goldColor, TextAlignmentOptions.MidlineLeft);

        var tabCraftGo = MakeRoundedPanel(header.transform, "TabCraftingBtn", new Vector2(-10f, 0f), new Vector2(190f, 44f),
            new Color(0.20f, 0.34f, 0.56f, 0.98f), tasSp);
        tabCraftBg = tabCraftGo.GetComponent<Image>();
        var tabCraftBtn = tabCraftGo.AddComponent<Button>();
        DisableNav(tabCraftBtn);
        tabCraftBtn.onClick.AddListener(() => SelectTab(false));
        tabCraftLabel = MakeCrispText(tabCraftGo.transform, "Lbl", "Kerajinan",
            Vector2.zero, new Vector2(178f, 36f), 16.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

        var tabFurnGo = MakeRoundedPanel(header.transform, "TabFurnaceBtn", new Vector2(192f, 0f), new Vector2(196f, 44f),
            new Color(0.14f, 0.19f, 0.30f, 0.96f), tasSp);
        tabFurnaceBg = tabFurnGo.GetComponent<Image>();
        var tabFurnBtn = tabFurnGo.AddComponent<Button>();
        DisableNav(tabFurnBtn);
        tabFurnBtn.onClick.AddListener(() => SelectTab(true));
        tabFurnaceLabel = MakeCrispText(tabFurnGo.transform, "Lbl", "Tungku (+XP)",
            Vector2.zero, new Vector2(182f, 36f), 16.5f, FontStyles.Bold, new Color(1f, 0.80f, 0.45f, 1f), TextAlignmentOptions.Center, useShadow: false);

        var toBagGo = MakeRoundedPanel(header.transform, "OpenBagBtn", new Vector2(400f, 0f), new Vector2(168f, 44f),
            new Color(0.14f, 0.19f, 0.30f, 0.96f), tasSp);
        var toBagBtn = toBagGo.AddComponent<Button>();
        DisableNav(toBagBtn);
        toBagBtn.onClick.AddListener(() =>
        {
            SetOpen(false);
            if (InventoryUI.Instance != null) InventoryUI.Instance.SetOpen(true);
        });
        MakeCrispText(toBagGo.transform, "Label", "Tas [I]",
            Vector2.zero, new Vector2(154f, 36f), 16.5f, FontStyles.Bold, goldColor, TextAlignmentOptions.Center, useShadow: false);

        var closeGo = MakeRoundedPanel(header.transform, "CloseBtn", new Vector2(548f, 0f), new Vector2(46f, 46f),
            new Color(0.76f, 0.20f, 0.24f, 0.96f), closeSp);
        var closeBtn = closeGo.AddComponent<Button>();
        DisableNav(closeBtn);
        closeBtn.onClick.AddListener(Close);
        MakeCrispText(closeGo.transform, "X", "X",
            Vector2.zero, new Vector2(40f, 40f), 21f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

        // Toolbar Filter Kategori + Search + Siap Buat (Y: +292)
        var toolbarGo = new GameObject("FilterToolbar", typeof(RectTransform));
        toolbarGo.transform.SetParent(windowRoot.transform, false);
        var tbRt = toolbarGo.GetComponent<RectTransform>();
        tbRt.anchorMin = tbRt.anchorMax = tbRt.pivot = new Vector2(0.5f, 0.5f);
        tbRt.anchoredPosition = new Vector2(0f, 292f);
        tbRt.sizeDelta = new Vector2(1200f, 42f);

        categoryRowGo = new GameObject("CategoryPills", typeof(RectTransform));
        categoryRowGo.transform.SetParent(toolbarGo.transform, false);
        var crRt = categoryRowGo.GetComponent<RectTransform>();
        crRt.anchorMin = crRt.anchorMax = crRt.pivot = new Vector2(0.5f, 0.5f);
        crRt.anchoredPosition = new Vector2(-180f, 0f);
        crRt.sizeDelta = new Vector2(840f, 40f);

        (CraftCategory cat, string title, float w)[] pillDefs =
        {
            (CraftCategory.All,           "Semua",            82f),
            (CraftCategory.ToolsWeapons,  "Alat & Senjata",  134f),
            (CraftCategory.Armor,         "Zirah",            82f),
            (CraftCategory.BlocksDecor,   "Blok & Dekor",    122f),
            (CraftCategory.Mechanisms,    "Mekanisme",       108f),
            (CraftCategory.MaterialsFood, "Bahan & Pangan",  138f),
            (CraftCategory.LatestV26,     "v26.66",           86f),
        };

        catTabs.Clear();
        float px = -420f;
        for (int p = 0; p < pillDefs.Length; p++)
        {
            var pd = pillDefs[p];
            float cx = px + pd.w * 0.5f;
            var pGo = MakeRoundedPanel(categoryRowGo.transform, $"Cat_{pd.cat}", new Vector2(cx, 0f), new Vector2(pd.w, 36f),
                new Color(0.12f, 0.16f, 0.25f, 0.95f), pillSp);
            var pBtn = pGo.AddComponent<Button>();
            DisableNav(pBtn);
            CraftCategory capturedCat = pd.cat;
            pBtn.onClick.AddListener(() => SelectCategory(capturedCat));
            var pLbl = MakeCrispText(pGo.transform, "Lbl", pd.title, Vector2.zero, new Vector2(pd.w - 8f, 30f),
                13.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

            catTabs.Add(new CategoryTabVisual { cat = pd.cat, bg = pGo.GetComponent<Image>(), label = pLbl });
            px += pd.w + 8f;
        }

        furnaceNoteGo = MakeRoundedPanel(toolbarGo.transform, "FurnaceFuelInfo", new Vector2(-180f, 0f), new Vector2(832f, 36f),
            new Color(0.20f, 0.11f, 0.08f, 0.92f), pillSp);
        furnaceNoteText = MakeCrispText(furnaceNoteGo.transform, "Txt",
            "Tungku membutuhkan 1 Bahan Bakar (Batu Bara / Arang / Kayu / Papan) setiap peleburan.",
            Vector2.zero, new Vector2(812f, 30f), 14f, FontStyles.Bold, new Color(1f, 0.84f, 0.55f, 1f), TextAlignmentOptions.Center, useShadow: false);
        furnaceNoteGo.SetActive(false);

        // Search Input Field
        var searchPanel = MakeRoundedPanel(toolbarGo.transform, "SearchBox", new Vector2(364f, 0f), new Vector2(228f, 36f),
            new Color(0.08f, 0.11f, 0.18f, 0.98f), pillSp);
        searchInput = CreateSearchInput(searchPanel.transform);

        // Tombol Toggle "Siap Buat"
        var readyGo = MakeRoundedPanel(toolbarGo.transform, "ReadyToggleBtn", new Vector2(540f, 0f), new Vector2(114f, 36f),
            new Color(0.12f, 0.16f, 0.25f, 0.95f), pillSp);
        readyOnlyBg = readyGo.GetComponent<Image>();
        var readyBtn = readyGo.AddComponent<Button>();
        DisableNav(readyBtn);
        readyBtn.onClick.AddListener(ToggleReadyOnly);
        readyOnlyLabel = MakeCrispText(readyGo.transform, "Lbl", "Siap Buat", Vector2.zero, new Vector2(104f, 30f),
            13.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

        // Tip & Status Jumlah Resep Bar (Y: +252)
        tipBarText = MakeCrispText(windowRoot.transform, "TipBar",
            "Meja Kerajinan membuat alat, zirah, blok & perlengkapan v26.66 (0 XP)  •  Tungku memberi XP!",
            new Vector2(0f, 252f), new Vector2(1190f, 26f), 14.5f, FontStyles.Italic, new Color(0.78f, 0.84f, 0.94f, 0.92f), TextAlignmentOptions.Center);

        // Area Gulir (ScrollRect) untuk Grid 3 Kolom Resep (Y: -76, ukuran 1200 x 616)
        var scrollPanel = MakeRoundedPanel(windowRoot.transform, "RecipeScrollArea", new Vector2(0f, -76f), new Vector2(1200f, 616f),
            new Color(0.035f, 0.05f, 0.088f, 0.72f), scrollBg);
        scrollRect = scrollPanel.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 36f;

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
        viewportGo.transform.SetParent(scrollPanel.transform, false);
        var vpRt = viewportGo.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = new Vector2(8f, 8f);
        vpRt.offsetMax = new Vector2(-24f, -8f);
        viewportGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.005f);
        viewportGo.GetComponent<Mask>().showMaskGraphic = false;

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(viewportGo.transform, false);
        gridContentRt = contentGo.GetComponent<RectTransform>();
        gridContentRt.anchorMin = new Vector2(0f, 1f);
        gridContentRt.anchorMax = new Vector2(1f, 1f);
        gridContentRt.pivot = new Vector2(0.5f, 1f);
        gridContentRt.anchoredPosition = Vector2.zero;
        gridContentRt.sizeDelta = Vector2.zero;

        var grid = contentGo.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(374f, 174f);
        grid.spacing = new Vector2(16f, 14f);
        grid.padding = new RectOffset(6, 6, 4, 14);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.UpperLeft;

        var fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Vertical Scrollbar
        var sbGo = MakeRoundedPanel(scrollPanel.transform, "VerticalScrollbar", new Vector2(589f, 0f), new Vector2(10f, 594f),
            new Color(0.10f, 0.14f, 0.22f, 0.85f), pillSp);
        var sb = sbGo.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;

        var slideArea = new GameObject("SlidingArea", typeof(RectTransform));
        slideArea.transform.SetParent(sbGo.transform, false);
        var saRt = slideArea.GetComponent<RectTransform>();
        saRt.anchorMin = Vector2.zero; saRt.anchorMax = Vector2.one;
        saRt.offsetMin = Vector2.zero; saRt.offsetMax = Vector2.zero;

        var handleGo = MakeRoundedPanel(slideArea.transform, "Handle", Vector2.zero, new Vector2(10f, 40f),
            new Color(0.86f, 0.72f, 0.40f, 0.88f), pillSp);
        var handleRt = handleGo.GetComponent<RectTransform>();
        handleRt.anchorMin = Vector2.zero; handleRt.anchorMax = Vector2.one;
        handleRt.offsetMin = Vector2.zero; handleRt.offsetMax = Vector2.zero;

        sb.handleRect = handleRt;
        sb.targetGraphic = handleGo.GetComponent<Image>();

        scrollRect.viewport = vpRt;
        scrollRect.content = gridContentRt;
        scrollRect.verticalScrollbar = sb;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        // Bangun Kartu Resep
        rowVisuals.Clear();
        for (int i = 0; i < Recipes.Length; i++)
        {
            var recipe = Recipes[i];
            var def = ItemDatabase.Get(recipe.outputId);
            string dispName = def != null ? def.name : recipe.outputId;
            string titleStr = recipe.outputQty > 1 ? $"{dispName} (x{recipe.outputQty})" : dispName;

            var card = MakeRoundedPanel(gridContentRt, $"Recipe_{i}_{recipe.outputId}", Vector2.zero, new Vector2(374f, 174f),
                recipe.isFurnaceRecipe ? new Color(0.14f, 0.09f, 0.08f, 0.96f) : new Color(0.08f, 0.11f, 0.18f, 0.95f), rowSp);

            // Ikon item 128x128 di kiri atas kartu resep
            var iBox = MakeRoundedPanel(card.transform, "IconBox", new Vector2(-132f, 34f), new Vector2(72f, 72f),
                new Color(0.11f, 0.15f, 0.24f, 0.98f), iconBoxSp);
            var imgGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(iBox.transform, false);
            var iRt = imgGo.GetComponent<RectTransform>();
            iRt.anchorMin = iRt.anchorMax = iRt.pivot = new Vector2(0.5f, 0.5f);
            iRt.sizeDelta = new Vector2(56f, 56f);
            var icImg = imgGo.GetComponent<Image>();
            icImg.color = new Color(1f, 1f, 1f, 0.14f);
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            if (recipe.isLatestV26)
            {
                var badgeGo = MakeRoundedPanel(iBox.transform, "V26Badge", new Vector2(22f, 26f), new Vector2(36f, 16f),
                    new Color(0.84f, 0.42f, 0.14f, 0.96f), pillSp);
                MakeCrispText(badgeGo.transform, "T", "v26", Vector2.zero, new Vector2(34f, 14f),
                    10.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);
            }

            MakeCrispText(card.transform, "Name", titleStr,
                new Vector2(44f, 50f), new Vector2(252f, 28f), 16.5f, FontStyles.Bold, goldColor, TextAlignmentOptions.MidlineLeft);

            MakeCrispText(card.transform, "Desc", recipe.subtitle,
                new Vector2(44f, 18f), new Vector2(252f, 34f), 13f, FontStyles.Italic, new Color(0.80f, 0.85f, 0.93f, 0.92f), TextAlignmentOptions.TopLeft, wrap: true);

            var reqTxt = MakeCrispText(card.transform, "Req", "",
                new Vector2(0f, -22f), new Vector2(342f, 26f), 13.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);

            var btnGo = MakeRoundedPanel(card.transform, "CraftBtn", new Vector2(0f, -59f), new Vector2(342f, 38f),
                new Color(0.14f, 0.48f, 0.26f, 0.96f), btnSp);
            var btn = btnGo.AddComponent<Button>();
            DisableNav(btn);
            var btnLabel = MakeCrispText(btnGo.transform, "BtnTxt", recipe.isFurnaceRecipe ? "Masak di Tungku" : "Buat",
                Vector2.zero, new Vector2(310f, 30f), 15.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, useShadow: false);

            int capturedIndex = i;
            btn.onClick.AddListener(() => TryCraft(capturedIndex));

            rowVisuals.Add(new RecipeRowVisual
            {
                recipeIndex = i,
                recipe = recipe,
                cardGo = card,
                iconImg = icImg,
                iconLoaded = false,
                reqText = reqTxt,
                craftBtn = btn,
                craftBtnBg = btnGo.GetComponent<Image>(),
                craftBtnLabel = btnLabel
            });
        }
    }

    private TMP_InputField CreateSearchInput(Transform parent)
    {
        var inputGo = new GameObject("InputField", typeof(RectTransform), typeof(TMP_InputField));
        inputGo.transform.SetParent(parent, false);
        var rt = inputGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(12f, 4f);
        rt.offsetMax = new Vector2(-12f, -4f);

        var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        textArea.transform.SetParent(inputGo.transform, false);
        var taRt = textArea.GetComponent<RectTransform>();
        taRt.anchorMin = Vector2.zero; taRt.anchorMax = Vector2.one;
        taRt.offsetMin = Vector2.zero; taRt.offsetMax = Vector2.zero;

        var phGo = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
        phGo.transform.SetParent(textArea.transform, false);
        var phRt = phGo.GetComponent<RectTransform>();
        phRt.anchorMin = Vector2.zero; phRt.anchorMax = Vector2.one;
        phRt.offsetMin = Vector2.zero; phRt.offsetMax = Vector2.zero;
        var phTmp = phGo.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(phTmp, useShadow: false);
        phTmp.text = "Cari resep / item...";
        phTmp.fontSize = 14f;
        phTmp.fontStyle = FontStyles.Italic;
        phTmp.color = new Color(0.60f, 0.67f, 0.80f, 0.72f);
        phTmp.alignment = TextAlignmentOptions.MidlineLeft;

        var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(textArea.transform, false);
        var txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero; txtRt.offsetMax = Vector2.zero;
        var txtTmp = txtGo.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(txtTmp, useShadow: false);
        txtTmp.fontSize = 14.5f;
        txtTmp.color = Color.white;
        txtTmp.alignment = TextAlignmentOptions.MidlineLeft;

        var inp = inputGo.GetComponent<TMP_InputField>();
        inp.textViewport = taRt;
        inp.textComponent = txtTmp;
        inp.placeholder = phTmp;
        inp.caretColor = goldColor;
        inp.selectionColor = new Color(0.32f, 0.56f, 0.88f, 0.45f);
        inp.onValueChanged.AddListener(val =>
        {
            searchQuery = val ?? "";
            RefreshRecipes();
        });
        return inp;
    }

    private void SelectTab(bool furnaceTab)
    {
        showingFurnaceTab = furnaceTab;
        RefreshRecipes();
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    private void SelectCategory(CraftCategory cat)
    {
        activeCategory = cat;
        RefreshRecipes();
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    private void ToggleReadyOnly()
    {
        readyOnlyFilter = !readyOnlyFilter;
        RefreshRecipes();
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    private void RefreshRecipes()
    {
        if (headerTitleText != null)
            headerTitleText.text = showingFurnaceTab ? "TUNGKU MASAK & PELEBUR" : "MEJA KERAJINAN ELDARA";

        if (categoryRowGo != null) categoryRowGo.SetActive(!showingFurnaceTab);
        if (furnaceNoteGo != null) furnaceNoteGo.SetActive(showingFurnaceTab);

        if (tabCraftBg != null)
            tabCraftBg.color = !showingFurnaceTab ? new Color(0.18f, 0.44f, 0.28f, 0.98f) : new Color(0.13f, 0.17f, 0.27f, 0.92f);
        if (tabFurnaceBg != null)
            tabFurnaceBg.color = showingFurnaceTab ? new Color(0.62f, 0.28f, 0.12f, 0.98f) : new Color(0.13f, 0.17f, 0.27f, 0.92f);
        if (tabCraftLabel != null)
            tabCraftLabel.color = !showingFurnaceTab ? Color.white : new Color(0.75f, 0.80f, 0.88f, 0.90f);
        if (tabFurnaceLabel != null)
            tabFurnaceLabel.color = showingFurnaceTab ? Color.white : new Color(1f, 0.78f, 0.46f, 0.90f);

        for (int t = 0; t < catTabs.Count; t++)
        {
            bool sel = catTabs[t].cat == activeCategory;
            if (catTabs[t].bg != null)
                catTabs[t].bg.color = sel ? new Color(0.24f, 0.44f, 0.74f, 0.98f) : new Color(0.12f, 0.16f, 0.25f, 0.92f);
            if (catTabs[t].label != null)
                catTabs[t].label.color = sel ? Color.white : new Color(0.76f, 0.82f, 0.90f, 0.88f);
        }

        if (readyOnlyBg != null)
            readyOnlyBg.color = readyOnlyFilter ? new Color(0.16f, 0.54f, 0.30f, 0.98f) : new Color(0.12f, 0.16f, 0.25f, 0.92f);
        if (readyOnlyLabel != null)
            readyOnlyLabel.color = readyOnlyFilter ? Color.white : new Color(0.78f, 0.84f, 0.92f, 0.88f);

        int coalCount     = Inventory.Instance != null ? Inventory.Instance.Count("coal") : 0;
        int charcoalCount = Inventory.Instance != null ? Inventory.Instance.Count("charcoal") : 0;
        int woodCount     = Inventory.Instance != null ? Inventory.Instance.Count("wood") : 0;
        int planksCount   = Inventory.Instance != null ? Inventory.Instance.Count("planks") : 0;
        bool hasFuel = coalCount >= 1 || charcoalCount >= 1 || woodCount >= 1 || planksCount >= 1;

        if (furnaceNoteText != null)
        {
            string fuelCol = hasFuel ? "#68FF8A" : "#FF7070";
            furnaceNoteText.text = $"Bahan Bakar Tungku: <color={fuelCol}>Batu Bara ({coalCount}) • Arang ({charcoalCount}) • Kayu ({woodCount}) • Papan ({planksCount})</color>";
        }

        string q = string.IsNullOrWhiteSpace(searchQuery) ? "" : searchQuery.Trim().ToLowerInvariant();
        int shownCount = 0;
        pendingIconQueue.Clear();

        for (int i = 0; i < rowVisuals.Count; i++)
        {
            var rv = rowVisuals[i];
            if (rv.recipe.isFurnaceRecipe != showingFurnaceTab)
            {
                if (rv.cardGo != null) rv.cardGo.SetActive(false);
                continue;
            }

            if (!showingFurnaceTab)
            {
                if (activeCategory == CraftCategory.LatestV26)
                {
                    if (!rv.recipe.isLatestV26)
                    {
                        if (rv.cardGo != null) rv.cardGo.SetActive(false);
                        continue;
                    }
                }
                else if (activeCategory != CraftCategory.All && rv.recipe.category != activeCategory)
                {
                    if (rv.cardGo != null) rv.cardGo.SetActive(false);
                    continue;
                }
            }

            var outDef = ItemDatabase.Get(rv.recipe.outputId);
            if (!string.IsNullOrEmpty(q))
            {
                string outName = outDef != null ? outDef.name.ToLowerInvariant() : "";
                string subLow = rv.recipe.subtitle != null ? rv.recipe.subtitle.ToLowerInvariant() : "";
                string idLow = rv.recipe.outputId.ToLowerInvariant();
                if (!outName.Contains(q) && !subLow.Contains(q) && !idLow.Contains(q))
                {
                    if (rv.cardGo != null) rv.cardGo.SetActive(false);
                    continue;
                }
            }

            bool stationUnlocked = HasStationAccess(rv.recipe.requiredStation);
            bool canCraft = stationUnlocked;
            string reqLine = "";

            if (!stationUnlocked)
            {
                string stCol = rv.recipe.requiredStation == CraftStationTier.SmithingTable ? "#D89EFF" : "#FFB85C";
                reqLine = $"<color={stCol}>[🔒 Butuh {GetStationName(rv.recipe.requiredStation)}]</color>  ";
            }

            for (int j = 0; j < rv.recipe.inputs.Length; j++)
            {
                var ing = rv.recipe.inputs[j];
                int have = Inventory.Instance != null ? Inventory.Instance.Count(ing.itemId) : 0;
                bool ok = have >= ing.count;
                if (!ok) canCraft = false;

                var ingDef = ItemDatabase.Get(ing.itemId);
                string shortName = ingDef != null ? ShortIngredientName(ing.itemId, ingDef.name) : ing.itemId;
                string colHex = ok ? "#58F287" : "#FF7070";
                if (j > 0) reqLine += " + ";
                reqLine += $"<color={colHex}>{have}/{ing.count} {shortName}</color>";
            }

            if (rv.recipe.isFurnaceRecipe)
            {
                if (!hasFuel) canCraft = false;
                string fuelHex = hasFuel ? "#FFB85C" : "#FF7070";
                string fuelLabel = coalCount > 0
                    ? $"{coalCount}/1 Bara"
                    : charcoalCount > 0 ? $"{charcoalCount}/1 Arang"
                    : woodCount > 0 ? $"{woodCount}/1 Kayu"
                    : $"{planksCount}/1 Papan";
                reqLine += $" + <color={fuelHex}>{fuelLabel}</color>";
            }

            if (readyOnlyFilter && !canCraft)
            {
                if (rv.cardGo != null) rv.cardGo.SetActive(false);
                continue;
            }

            if (rv.cardGo != null) rv.cardGo.SetActive(true);
            shownCount++;

            if (!rv.iconLoaded && rv.iconImg != null)
            {
                // Segera muat 12 kartu pertama yang tampak di layar, sisanya bertahap di Update() agar 0 lag!
                if (shownCount <= 12)
                {
                    rv.iconImg.sprite = outDef != null
                        ? outDef.GetSprite()
                        : EldaraItemIconFactory.GetItemIcon(rv.recipe.outputId, Color.white);
                    rv.iconImg.color = Color.white;
                    rv.iconLoaded = true;
                }
                else
                {
                    pendingIconQueue.Enqueue(rv);
                }
            }

            rv.reqText.text = reqLine;
            rv.craftBtn.interactable = canCraft;
            rv.craftBtnBg.color = canCraft
                ? (rv.recipe.isFurnaceRecipe ? new Color(0.68f, 0.30f, 0.12f, 0.98f) : new Color(0.15f, 0.52f, 0.28f, 0.98f))
                : (!stationUnlocked ? new Color(0.26f, 0.17f, 0.14f, 0.88f) : new Color(0.16f, 0.19f, 0.26f, 0.85f));
            rv.craftBtnLabel.text = canCraft
                ? (rv.recipe.isFurnaceRecipe ? $"Masak (+{rv.recipe.furnaceXp:F0} XP)" : "Buat Sekarang")
                : (!stationUnlocked ? $"Butuh {GetStationShortName(rv.recipe.requiredStation)}" : "Bahan Belum Cukup");
            rv.craftBtnLabel.color = canCraft ? Color.white : (!stationUnlocked ? new Color(1f, 0.78f, 0.45f, 0.92f) : new Color(0.65f, 0.70f, 0.78f, 0.75f));
        }

        if (tipBarText != null)
        {
            string sTable = HasStationAccess(CraftStationTier.CraftingTable) ? "<color=#58F287>✓</color>" : "<color=#FF8866>🔒</color>";
            string sFurn  = HasStationAccess(CraftStationTier.Furnace)       ? "<color=#58F287>✓</color>" : "<color=#FF8866>🔒</color>";
            string sSmith = HasStationAccess(CraftStationTier.SmithingTable) ? "<color=#58F287>✓</color>" : "<color=#FF8866>🔒</color>";
            tipBarText.text =
                $"Jalur: <color=#58F287>✓</color> Tangan  →  {sTable} Meja Kerajinan  →  {sFurn} Tungku (+XP)  →  {sSmith} Meja Tempa Eldara  •  ({shownCount} resep)  •  [C] Tutup";
        }
    }

    private bool HasStationAccess(CraftStationTier tier)
    {
        if (tier == CraftStationTier.Hand) return true;
        if (EldaraWorldStore.IsCreativeMode) return true;

        var inv = Inventory.Instance;
        switch (tier)
        {
            case CraftStationTier.CraftingTable:
                if (inv != null && (inv.Has("crafting_table", 1) || inv.Has("crafter_block", 1)))
                    return true;
                var pcCraft = FindFirstObjectByType<PlayerController>();
                if (pcCraft != null && PlacedCraftingTable.IsPlayerNearAny(pcCraft.transform.position, 6.8f))
                    return true;
                return IsNearVillageStation();

            case CraftStationTier.Furnace:
                if (inv != null && (inv.Has("furnace_block", 1) || inv.Has("blast_furnace", 1) || inv.Has("smoker_block", 1)))
                    return true;
                return IsNearVillageStation();

            case CraftStationTier.SmithingTable:
                if (inv != null && inv.Has("smithing_table", 1))
                    return true;
                return IsNearVillageStation();

            default:
                return true;
        }
    }

    private static bool IsNearVillageStation()
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc == null) return false;
        var stations = FindObjectsByType<EldaraFurnaceStation>(FindObjectsSortMode.None);
        for (int i = 0; i < stations.Length; i++)
        {
            if (stations[i] == null) continue;
            if ((stations[i].transform.position - pc.transform.position).sqrMagnitude <= 14f * 14f)
                return true;
        }
        return false;
    }

    private static string GetStationName(CraftStationTier tier) => tier switch
    {
        CraftStationTier.CraftingTable => "Meja Kerajinan",
        CraftStationTier.Furnace       => "Tungku Peleburan",
        CraftStationTier.SmithingTable => "Meja Tempa Eldara",
        _                              => "Kerajinan Tangan"
    };

    private static string GetStationShortName(CraftStationTier tier) => tier switch
    {
        CraftStationTier.CraftingTable => "Meja Kerja",
        CraftStationTier.Furnace       => "Tungku",
        CraftStationTier.SmithingTable => "Meja Tempa",
        _                              => "Tangan"
    };

    private void TryCraft(int index)
    {
        if (Inventory.Instance == null || index < 0 || index >= Recipes.Length) return;
        var recipe = Recipes[index];

        if (!HasStationAccess(recipe.requiredStation))
        {
            InventoryUI.ShowToast($"<color=#FFB85C>Resep terkunci!</color> Buat dulu <color=#FFD166>{GetStationName(recipe.requiredStation)}</color> atau kunjungi Pandai Besi Desa.");
            RefreshRecipes();
            return;
        }

        foreach (var ing in recipe.inputs)
        {
            if (!Inventory.Instance.Has(ing.itemId, ing.count))
            {
                RefreshRecipes();
                return;
            }
        }

        string chosenFuel = null;
        if (recipe.isFurnaceRecipe)
        {
            if (Inventory.Instance.Has("coal", 1)) chosenFuel = "coal";
            else if (Inventory.Instance.Has("charcoal", 1)) chosenFuel = "charcoal";
            else if (Inventory.Instance.Has("wood", 1)) chosenFuel = "wood";
            else if (Inventory.Instance.Has("planks", 1)) chosenFuel = "planks";
            else { RefreshRecipes(); return; }
        }

        foreach (var ing in recipe.inputs)
            Inventory.Instance.Remove(ing.itemId, ing.count);
        if (!string.IsNullOrEmpty(chosenFuel))
            Inventory.Instance.Remove(chosenFuel, 1);

        Inventory.Instance.Add(recipe.outputId, recipe.outputQty, showToast: !recipe.isFurnaceRecipe);
        if (recipe.outputId == "crafting_table")
            InventoryUI.ShowToast("<color=#68FF8A>★ Jalur Kerajinan Terbuka:</color> Meja Kerajinan aktif — kini bisa membuat alat, zirah, & Tungku!");
        else if (recipe.outputId == "furnace_block" || recipe.outputId == "blast_furnace")
            InventoryUI.ShowToast("<color=#FFB85C>★ Jalur Tungku Terbuka:</color> Kini bisa melebur bijih besi/tembaga & memanggang daging (+XP)!");
        else if (recipe.outputId == "smithing_table")
            InventoryUI.ShowToast("<color=#E0A8FF>★ Jalur Puncak Terbuka:</color> Meja Tempa Eldara aktif — kini bisa menempa Netherite, Gada Berat & Relik Gurun!");
        else if (recipe.isFurnaceRecipe && recipe.furnaceXp > 0f)
        {
            HotbarHUD.AddExperience(recipe.furnaceXp);
            var outDef = ItemDatabase.Get(recipe.outputId);
            string outName = outDef != null ? outDef.name : recipe.outputId;
            InventoryUI.ShowToast($"<color=#FFB85C>Tungku:</color> +{recipe.outputQty} {outName}  •  <color=#68FF8A>+{recipe.furnaceXp:F0} XP</color>");
        }
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.68f);

        RefreshRecipes();
    }

    private static string ShortIngredientName(string id, string fullName) => id switch
    {
        "wood"            => "Kayu",
        "planks"          => "Papan",
        "poplar_planks"   => "Papan Poplar",
        "stick"           => "Tongkat",
        "string_item"     => "Benang",
        "paper"           => "Kertas",
        "book"            => "Buku",
        "stone"           => "Batu",
        "sand"            => "Pasir",
        "coal"            => "Batu Bara",
        "charcoal"        => "Arang",
        "copper_ore"      => "Bj.Tembaga",
        "copper_ingot"    => "Tembaga",
        "copper_nugget"   => "Kpg.Tembaga",
        "copper_block"    => "Blok Tembaga",
        "iron_ore"        => "Bj.Besi",
        "iron_ingot"      => "Besi",
        "iron_nugget"     => "Kpg.Besi",
        "iron_block"      => "Blok Besi",
        "gold_ore"        => "Bj.Emas",
        "gold_ingot"      => "Emas",
        "gold_nugget"     => "Kpg.Emas",
        "diamond"         => "Berlian",
        "emerald"         => "Zamrud",
        "crystal_ore"     => "Kristal",
        "netherite_scrap" => "Serp.Netherite",
        "netherite_ingot" => "Netherite",
        "redstone_dust"   => "Redstone",
        "quartz_crystal"  => "Kuarsa",
        "flint"           => "Batu Api",
        "gunpowder"       => "Mesiu",
        "breeze_rod"      => "Breeze Rod",
        "heavy_core"      => "Inti Berat",
        "obsidian"        => "Obsidian",
        "glass"           => "Kaca",
        "brick"           => "Bata",
        "wheat"           => "Gandum",
        "sugar"           => "Gula",
        "apple"           => "Apel",
        "egg"             => "Telur",
        "milk_bucket"     => "Susu",
        "water_bucket"    => "Air",
        "leather"         => "Kulit",
        "wool"            => "Wol",
        "feather"         => "Bulu",
        "rare_herb"       => "Herbal",
        "relic_shard"     => "Relik",
        "relic_desert"    => "Relic Desert",
        "fish"            => "Ikan",
        "raw_beef"        => "Daging Sapi",
        "raw_camel_meat"  => "Daging Unta",
        "raw_porkchop"    => "Daging Babi",
        "raw_mutton"      => "Daging Domba",
        "raw_chicken"     => "Daging Ayam",
        "furnace_block"   => "Tungku",
        "crafting_table"  => "Meja Kerajinan",
        "chest"           => "Peti",
        "compass"         => "Kompas",
        "hay_bale"        => "Balok Jerami",
        "wooden_slab"     => "Lempeng Kayu",
        "torch"           => "Obor",
        "copper_torch"    => "Obor Tembaga",
        "sword_diamond"   => "Pedang Berlian",
        "pickaxe_diamond" => "Beliung Berlian",
        "axe_diamond"     => "Kapak Berlian",
        "shovel_diamond"  => "Sekop Berlian",
        "hoe_diamond"     => "Cangkul Berlian",
        "spear_diamond"   => "Tombak Berlian",
        "helmet_diamond"  => "Helm Berlian",
        "chestplate_diamond" => "Zirah Berlian",
        "leggings_diamond"=> "Celana Berlian",
        "boots_diamond"   => "Sepatu Berlian",
        _                 => fullName
    };

    private static GameObject MakeRoundedPanel(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sp)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sp;
        img.type = Image.Type.Sliced;
        img.color = color;
        return go;
    }

    private static TextMeshProUGUI MakeCrispText(Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, FontStyles style, Color color, TextAlignmentOptions align, bool useShadow = true, bool wrap = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var t = go.GetComponent<TextMeshProUGUI>();
        EldaraItemIconFactory.ApplyCrispStyle(t, useShadow: useShadow);
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.richText = true;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = wrap ? TextOverflowModes.Truncate : TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void DisableNav(Selectable sel)
    {
        if (sel == null) return;
        var nav = sel.navigation;
        nav.mode = Navigation.Mode.None;
        sel.navigation = nav;
    }
}
