using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Mesin Eksekusi Command bergaya Minecraft untuk Legenda Desa Eldara.
/// - Seluruh perintah berawalan '/' (kecuali /help) HANYA aktif apabila fitur Cheat
///   hidup pada dunia aktif (EldaraWorldStore.IsCheatsEnabled == true).
/// - Mendukung mekanik Minecraft: selector @s / @p / @e / @e[type=...], koordinat relatif (~ ~ ~),
///   prefiks opsional minecraft:, autocomplete (TAB), serta integrasi langsung ke waktu, cuaca,
///   mode permainan, kesulitan, gamerule, inventaris, teleportasi, summon ternak, & status pemain.
/// </summary>
public static class EldaraCommandProcessor
{
    public struct CommandResult
    {
        public bool success;
        public string message;
        public bool isWarning;
    }

    public static bool AreCheatsActive => EldaraWorldStore.IsCheatsEnabled;

    private static readonly string[] AllCommands =
    {
        "/help", "/time", "/weather", "/gamemode", "/difficulty",
        "/tp", "/give", "/summon", "/clear", "/kill",
        "/gamerule", "/heal", "/feed", "/xp", "/seed", "/locate", "/structure", "/story"
    };

    private static readonly Dictionary<string, Vector3> LandmarkCoords = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase)
    {
        { "desa",       new Vector3(   0f, 0f,   -6f) },
        { "village",    new Vector3(   0f, 0f,   -6f) },
        { "palegarden", new Vector3(-240f, 0f, -320f) },
        { "tamanpucat", new Vector3(-240f, 0f, -320f) },
        { "desert",     new Vector3( 360f, 0f, -260f) },
        { "gurun",      new Vector3( 360f, 0f, -260f) },
        { "oasis",      new Vector3( 560f, 0f, -490f) },
        { "ocean",      new Vector3(-214f, 0f,   18f) },
        { "pantai",     new Vector3(-214f, 0f,   18f) },
        { "laut",       new Vector3(-214f, 0f,   18f) },
        { "sea",        new Vector3(-214f, 0f,   18f) },
        { "jungle",     new Vector3( 350f, 0f,  282f) },
        { "rimba",      new Vector3( 350f, 0f,  282f) },
        { "cherry",     new Vector3(-350f, 0f,  440f) },
        { "sakura",     new Vector3(-350f, 0f,  440f) },
        { "goblin",     new Vector3(-360f, 0f, -605f) },
        { "rawagoblin", new Vector3(-360f, 0f, -605f) },
        { "mountain",   new Vector3( 495f, 0f,   88f) },
        { "pegunungan", new Vector3( 495f, 0f,   88f) },
        { "gunung",     new Vector3( 495f, 0f,   88f) },
        { "goa",        new Vector3( 580f, -34.2f, 80f) },
        { "penyihir",   new Vector3( -40f, 0f,  -33f) }
    };

    private static readonly string[] GameRuleNames =
    {
        "keepInventory", "doDaylightCycle", "doWeatherCycle", "doMobSpawning",
        "doMobLoot", "naturalRegeneration", "showCoordinates", "showDaysPlayed",
        "doImmediateRespawn", "randomTickSpeed"
    };

    public static CommandResult Execute(string rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
            return new CommandResult { success = false, message = "" };

        string trimmed = rawInput.Trim();

        // Pesan obrolan biasa (tanpa awalan '/') selalu diizinkan seperti chat Minecraft
        if (!trimmed.StartsWith("/"))
        {
            return new CommandResult
            {
                success = true,
                message = $"<color=#F2F5FA><Ki Wira> {EscapeRichText(trimmed)}</color>"
            };
        }

        string[] parts = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string cmd = parts[0].ToLowerInvariant();

        // /help selalu bisa dilihat agar pemain tahu daftar perintah & status cheat dunia
        if (cmd == "/help" || cmd == "/?")
            return HandleHelp(parts);

        // GERBANG KETAT CHEAT: Semua command '/' hanya aktif jika fitur Cheat hidup!
        if (!AreCheatsActive)
        {
            return new CommandResult
            {
                success = false,
                isWarning = true,
                message = $"<color=#FF6B6B>[!] Command '{EscapeRichText(cmd)}' tidak dapat dijalankan karena fitur Cheat NONAKTIF di dunia ini.</color>\n" +
                          "<color=#FFD97D>Aktifkan 'Cheat' melalui Main Menu -> MAIN -> Edit Dunia / Buat Dunia Baru.</color>"
            };
        }

        return cmd switch
        {
            "/time"       => HandleTime(parts),
            "/weather"    => HandleWeather(parts),
            "/gamemode"   => HandleGameMode(parts),
            "/gm"         => HandleGameMode(parts),
            "/difficulty" => HandleDifficulty(parts),
            "/tp"         => HandleTeleport(parts),
            "/teleport"   => HandleTeleport(parts),
            "/give"       => HandleGive(parts),
            "/summon"     => HandleSummon(parts),
            "/clear"      => HandleClear(parts),
            "/kill"       => HandleKill(parts),
            "/gamerule"   => HandleGameRule(parts),
            "/heal"       => HandleHeal(parts),
            "/feed"       => HandleFeed(parts),
            "/xp"         => HandleXp(parts),
            "/experience" => HandleXp(parts),
            "/seed"       => HandleSeed(),
            "/locate"     => HandleLocate(parts),
            "/structure"  => HandleStructure(parts),
            "/story"      => HandleStory(parts),
            _             => new CommandResult
            {
                success = false,
                message = $"<color=#FF6B6B>Perintah tidak dikenal: '{EscapeRichText(cmd)}'. Ketik /help untuk melihat daftar command.</color>"
            }
        };
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  AUTOCOMPLETE (TAB) BERGAYA MINECRAFT
    // ═══════════════════════════════════════════════════════════════════════
    public static List<string> GetSuggestions(string input)
    {
        var results = new List<string>();
        if (string.IsNullOrEmpty(input)) return results;
        if (!input.StartsWith("/")) return results;

        bool endsWithSpace = input.EndsWith(" ");
        string[] tokens = input.TrimStart().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return results;

        // 1. Lengkapi nama perintah utama
        if (tokens.Length == 1 && !endsWithSpace)
        {
            string prefix = tokens[0].ToLowerInvariant();
            for (int i = 0; i < AllCommands.Length; i++)
            {
                if (AllCommands[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    results.Add(AllCommands[i]);
            }
            return results;
        }

        string cmd = tokens[0].ToLowerInvariant();
        int argIdx = endsWithSpace ? tokens.Length : tokens.Length - 1;
        string cur = endsWithSpace ? "" : tokens[tokens.Length - 1];

        string[] pool = null;
        if (cmd == "/time")
        {
            if (argIdx == 1) pool = new[] { "set", "setday", "add", "query" };
            else if (argIdx == 2 && tokens[1].Equals("set", StringComparison.OrdinalIgnoreCase))
                pool = new[] { "day", "noon", "sunset", "night", "midnight", "sunrise" };
            else if (argIdx == 2 && tokens[1].Equals("query", StringComparison.OrdinalIgnoreCase))
                pool = new[] { "daytime", "day" };
        }
        else if (cmd == "/story" && argIdx == 1)
        {
            pool = new[] { "day5", "day8", "penjaga", "serbu", "reset" };
        }
        else if (cmd == "/weather" && argIdx == 1)
        {
            pool = new[] { "clear", "rain", "thunder", "petir", "hujan", "hujan_petir", "storm", "snow", "fog", "cloudy", "query" };
        }
        else if ((cmd == "/gamemode" || cmd == "/gm") && argIdx == 1)
        {
            pool = new[] { "survival", "creative" };
        }
        else if (cmd == "/difficulty" && argIdx == 1)
        {
            pool = new[] { "mudah", "normal", "sulit", "hardcore", "damai", "easy", "hard", "peaceful" };
        }
        else if (cmd == "/summon" && argIdx == 1)
        {
            pool = new[] { "cow", "sheep", "pig", "chicken", "camel", "goblin", "raja_goblin", "sapi", "domba", "babi", "ayam", "unta" };
        }
        else if (cmd == "/kill" && argIdx == 1)
        {
            pool = new[]
            {
                "@s", "@e",
                "@e[type=kraken]", "@e[type=mini_kraken]", "@e[type=guardian]", "@e[type=elder_guardian]",
                "@e[type=goblin]", "@e[type=raja_goblin]", "@e[type=ravager]", "@e[type=spider]",
                "@e[type=husk]", "@e[type=ronin]", "@e[type=jungle_guardian]", "@e[type=slime]", "@e[type=warden]",
                "@e[type=cave_golem]", "@e[type=cave_stalker]", "@e[type=cave_mage]",
                "@e[type=cow]", "@e[type=sheep]", "@e[type=pig]", "@e[type=chicken]", "@e[type=camel]", "@e[type=hostile]"
            };
        }
        else if (cmd == "/gamerule")
        {
            if (argIdx == 1) pool = GameRuleNames;
            else if (argIdx == 2) pool = new[] { "true", "false" };
        }
        else if (cmd == "/tp" || cmd == "/teleport" || cmd == "/locate")
        {
            if (argIdx == 1 || (argIdx == 2 && IsSelfSelector(tokens[1])))
                pool = new[] { "desa", "palegarden", "desert", "oasis", "ocean", "jungle", "cherry", "goblin", "pegunungan", "gunung", "mountain", "goa", "penyihir", "~ ~ ~" };
        }
        else if (cmd == "/give")
        {
            if (argIdx == 1)
            {
                var list = new List<string> { "@s", "list" };
                foreach (var it in ItemDatabase.GetAll()) list.Add(it.id);
                pool = list.ToArray();
            }
            else if (argIdx == 2 && IsSelfSelector(tokens[1]))
            {
                var list = new List<string>();
                foreach (var it in ItemDatabase.GetAll()) list.Add(it.id);
                pool = list.ToArray();
            }
        }
        else if (cmd == "/clear" && argIdx == 1)
        {
            pool = new[] { "@s" };
        }
        else if ((cmd == "/xp" || cmd == "/experience") && argIdx == 1)
        {
            pool = new[] { "add", "100", "500" };
        }
        else if (cmd == "/structure")
        {
            if (argIdx == 1)
                pool = new[] { "list", "locate", "tp", "load", "spawn" };
            else if (argIdx == 2)
            {
                string sub = tokens.Length > 1 ? tokens[1].ToLowerInvariant() : "";
                if (sub == "load" || sub == "spawn")
                    pool = new[] { "house_desert", "house_jungle", "house_cherry", "house_pale", "watchtower", "campfire_camp", "well", "relic_altar" };
                else
                    pool = new[] { "relic_temple", "desert_temple", "desa_eldara", "desert_village", "jungle_village", "jungle_dungeon", "cherry_shrine", "ocean_shipwreck", "ocean_ruins", "pale_greattree", "palegarden_village", "oasis", "goblin_camp" };
            }
        }

        if (pool != null)
        {
            string basePrefix = endsWithSpace
                ? input.TrimEnd() + " "
                : string.Join(" ", tokens, 0, tokens.Length - 1) + " ";

            for (int i = 0; i < pool.Length; i++)
            {
                if (string.IsNullOrEmpty(cur) || pool[i].StartsWith(cur, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(basePrefix + pool[i]);
                    if (results.Count >= 8) break;
                }
            }
        }

        return results;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  IMPLEMENTASI MASING-MASING PERINTAH MINECRAFT
    // ═══════════════════════════════════════════════════════════════════════
    private static CommandResult HandleHelp(string[] parts)
    {
        int page = 1;
        if (parts.Length >= 2 && int.TryParse(parts[1], out int p)) page = Mathf.Clamp(p, 1, 2);

        string statusLine = AreCheatsActive
            ? "<color=#6BFF9E>Status Cheat: AKTIF (semua command dapat dipakai)</color>"
            : "<color=#FF7878>Status Cheat: NONAKTIF (aktifkan Cheat di Edit Dunia untuk menjalankan command)</color>";

        var sb = new StringBuilder();
        sb.AppendLine($"<color=#FFE07D>=== Daftar Command Eldara (Halaman {page}/2) ===</color>");
        sb.AppendLine(statusLine);

        if (page == 1)
        {
            sb.AppendLine("<color=#D8EEFF>/time set <day|noon|sunset|night|midnight|0..24000></color> — Ubah waktu hari");
            sb.AppendLine("<color=#D8EEFF>/weather <clear|rain|thunder|snow|fog|cloudy></color> — Ubah cuaca dunia");
            sb.AppendLine("<color=#D8EEFF>/gamemode <survival|creative></color> — Ganti mode Bertahan Hidup / Kreatif");
            sb.AppendLine("<color=#D8EEFF>/difficulty <damai|mudah|normal|sulit|hardcore></color> — Ganti tingkat kesulitan");
            sb.AppendLine("<color=#D8EEFF>/tp <x y z | ~ ~ ~ | desa/palegarden/desert/ocean/jungle/cherry></color> — Teleportasi");
            sb.AppendLine("<color=#D8EEFF>/give [@s] <item_id|list> [jumlah]</color> — Beri item ke tas pemain");
            sb.AppendLine("<color=#D8EEFF>/summon <cow|sheep|pig|chicken> [x y z] [jumlah]</color> — Munculkan hewan ternak");
            sb.Append("<color=#AAB6CC>Ketik '/help 2' untuk halaman berikutnya • Tekan TAB untuk melengkapi otomatis.</color>");
        }
        else
        {
            sb.AppendLine("<color=#D8EEFF>/gamerule <aturan> [true|false|nilai]</color> — Ubah aturan dunia (ketik /gamerule list)");
            sb.AppendLine("<color=#D8EEFF>/clear [@s] [item_id]</color> — Bersihkan isi tas pemain");
            sb.AppendLine("<color=#D8EEFF>/kill <@s|@e|@e[type=cow/sheep/pig/chicken/goblin]></color> — Eliminasi entitas");
            sb.AppendLine("<color=#D8EEFF>/heal [jumlah]</color> & <color=#D8EEFF>/feed [jumlah]</color> — Pulihkan darah & rasa lapar");
            sb.AppendLine("<color=#D8EEFF>/xp add <jumlah></color> — Tambah pengalaman (XP) pemain");
            sb.AppendLine("<color=#D8EEFF>/locate <desa|palegarden|desert|ocean|jungle|cherry></color> — Cari koordinat biome");
            sb.AppendLine("<color=#D8EEFF>/structure <list|locate|tp|load> <nama> [x y z]</color> — Cari, teleport, atau munculkan bangunan struktur");
            sb.AppendLine("<color=#D8EEFF>/story <day5|day8|reset></color> — Putar adegan Penjaga Terluka (Hari 5) / Serangan Goblin (Hari 8)");
            sb.Append("<color=#D8EEFF>/seed</color> — Lihat seed dunia saat ini");
        }

        return new CommandResult { success = true, message = sb.ToString() };
    }

    private static CommandResult HandleTime(string[] parts)
    {
        var dnc = DayNightCycle.Instance ?? UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
        if (dnc == null)
            return Fail("Sistem waktu (DayNightCycle) tidak ditemukan di scene ini.");

        if (parts.Length < 2)
            return Fail("Penggunaan: /time set <day|noon|sunset|night|midnight|ticks> atau /time add <ticks> atau /time query <daytime|day>");

        string sub = parts[1].ToLowerInvariant();
        if (sub == "query")
        {
            string q = parts.Length >= 3 ? parts[2].ToLowerInvariant() : "daytime";
            if (q == "day")
                return Ok($"Hari saat ini adalah Hari ke-{dnc.DayCount}.");
            int ticks = HourToMinecraftTicks(dnc.Hour);
            int hh = Mathf.FloorToInt(dnc.Hour);
            int mm = Mathf.FloorToInt((dnc.Hour - hh) * 60f);
            return Ok($"Waktu saat ini: {hh:00}:{mm:00} ({ticks} tick • Hari ke-{dnc.DayCount}).");
        }

        if (parts.Length < 3)
            return Fail("Masukkan nilai waktu (contoh: /time set day, /time set night, /time set 6000).");

        // Jika aturan "Selalu Siang" mengunci jam ke 12:00, nonaktifkan kunci agar /time set langsung terlihat
        if (EldaraWorldStore.ActiveWorld != null && EldaraWorldStore.ActiveWorld.daylightCycleMode == 1)
        {
            EldaraWorldStore.ActiveWorld.daylightCycleMode = 0;
            EldaraWorldStore.SaveToDisk();
        }

        if (sub == "setday")
        {
            if (!int.TryParse(parts[2], out int targetDay) || targetDay < 1)
                return Fail("Masukkan nomor hari yang valid (contoh: /time setday 5 atau /time setday 8).");
            dnc.SetTime(8.0f, targetDay);
            return Ok($"Hari dunia diubah ke Hari ke-{dnc.DayCount} (08:00).");
        }

        if (sub == "set")
        {
            string val = parts[2].ToLowerInvariant();
            float targetHour;
            switch (val)
            {
                case "day": case "pagi": case "siang": targetHour = 7f;  break;  // 1000 ticks
                case "noon": case "tengahhari":        targetHour = 12f; break;  // 6000 ticks
                case "sunset": case "dusk": case "sore": targetHour = 18f; break;// 12000 ticks
                case "night": case "malam":            targetHour = 20f; break;  // 14000 ticks
                case "midnight": case "tengahmalam":   targetHour = 0f;  break;  // 18000 ticks
                case "sunrise": case "dawn": case "subuh": targetHour = 5.5f; break;
                default:
                    if (!TryParseFloat(val, out float num))
                        return Fail($"Nilai waktu tidak valid: '{val}'. Gunakan day/noon/sunset/night/midnight atau angka.");
                    targetHour = num > 24f ? MinecraftTicksToHour(num) : Mathf.Repeat(num, 24f);
                    break;
            }

            dnc.SetTime(targetHour, dnc.DayCount);
            int hh = Mathf.FloorToInt(dnc.Hour);
            int mm = Mathf.FloorToInt((dnc.Hour - hh) * 60f);
            return Ok($"Waktu dunia diubah ke {hh:00}:{mm:00} (Hari ke-{dnc.DayCount}).");
        }

        if (sub == "add")
        {
            if (!TryParseFloat(parts[2], out float addVal))
                return Fail("Masukkan angka untuk /time add (contoh: /time add 6000 atau /time add 4).");

            float addHours = Mathf.Abs(addVal) > 48f ? (addVal / 1000f) : addVal;
            float totalH = dnc.Hour + addHours;
            int dayDelta = Mathf.FloorToInt(totalH / 24f);
            dnc.SetTime(Mathf.Repeat(totalH, 24f), Mathf.Max(1, dnc.DayCount + dayDelta));
            int hh = Mathf.FloorToInt(dnc.Hour);
            int mm = Mathf.FloorToInt((dnc.Hour - hh) * 60f);
            return Ok($"Waktu dimajukan menjadi {hh:00}:{mm:00} (Hari ke-{dnc.DayCount}).");
        }

        return Fail("Sub-perintah /time harus berupa: set, add, atau query.");
    }

    private static CommandResult HandleWeather(string[] parts)
    {
        var ws = WeatherSystem.Instance ?? UnityEngine.Object.FindFirstObjectByType<WeatherSystem>();
        if (ws == null)
            return Fail("Sistem cuaca (WeatherSystem) tidak ditemukan di scene ini.");

        if (parts.Length < 2)
            return Fail("Penggunaan: /weather <clear|rain|thunder|petir|hujan|hujan_petir|snow|fog|cloudy|query>");

        string w = parts[1].ToLowerInvariant();
        if (w == "query" || w == "status")
        {
            string curLabel = ws.Current switch
            {
                WeatherSystem.WeatherType.Rain     => "Hujan Biasa",
                WeatherSystem.WeatherType.Storm    => "Hujan Petir",
                WeatherSystem.WeatherType.Cloudy   => "Mendung",
                WeatherSystem.WeatherType.HeavyFog => "Kabut Tebal",
                WeatherSystem.WeatherType.Snow     => "Salju",
                _                                  => "Cerah"
            };
            return Ok($"Cuaca saat ini: {curLabel} (intensitas {Mathf.RoundToInt(ws.Intensity * 100f)}%).");
        }

        WeatherSystem.WeatherType target;
        string label;
        switch (w)
        {
            case "clear":  case "cerah":  target = WeatherSystem.WeatherType.Clear;    label = "Cerah"; break;
            case "cloudy": case "mendung":target = WeatherSystem.WeatherType.Cloudy;   label = "Mendung"; break;
            case "rain":   case "hujan":  case "hujan_biasa": case "gerimis":
                target = WeatherSystem.WeatherType.Rain;     label = "Hujan Biasa"; break;
            case "thunder":case "storm":  case "badai": case "petir": case "hujan_petir": case "thunderstorm":
                target = WeatherSystem.WeatherType.Storm;    label = "Hujan Petir"; break;
            case "fog":    case "kabut":  target = WeatherSystem.WeatherType.HeavyFog; label = "Kabut Tebal"; break;
            case "snow":   case "salju":  target = WeatherSystem.WeatherType.Snow;     label = "Salju"; break;
            default:
                return Fail($"Tipe cuaca tidak dikenal: '{w}'. Gunakan: clear, rain (hujan), thunder (petir/hujan_petir), snow, fog, atau cloudy.");
        }

        ws.ForceWeather(target);
        return Ok($"Mengubah cuaca menjadi {label}.");
    }

    private static CommandResult HandleGameMode(string[] parts)
    {
        if (parts.Length < 2)
            return Fail("Penggunaan: /gamemode <survival|creative|0|1>");

        var world = EldaraWorldStore.ActiveWorld;
        if (world == null)
            return Fail("Tidak ada profil dunia aktif.");

        string mode = parts[1].ToLowerInvariant();
        if (mode == "survival" || mode == "s" || mode == "0" || mode == "bertahan")
        {
            world.gameMode = 0;
            EldaraWorldStore.SaveWorld(world);
            return Ok("Mode permainan diubah ke Bertahan Hidup (Survival).");
        }
        if (mode == "creative" || mode == "c" || mode == "1" || mode == "kreatif")
        {
            world.gameMode = 1;
            EldaraWorldStore.SaveWorld(world);
            var h = FindPlayerHealth();
            if (h != null) h.SetCurrent(h.max);
            var hu = PlayerHunger.EnsureOnPlayer();
            if (hu != null) hu.ResetToFull();
            return Ok("Mode permainan diubah ke Kreatif (Creative — kebal serangan, tanpa HP/lapar, tekan 2x Spasi untuk Terbang).");
        }

        return Fail($"Mode tidak dikenal: '{mode}'. Gunakan survival (0) atau creative (1).");
    }

    private static CommandResult HandleDifficulty(string[] parts)
    {
        var world = EldaraWorldStore.ActiveWorld;
        if (world == null) return Fail("Tidak ada profil dunia aktif.");
        if (parts.Length < 2)
            return Ok($"Tingkat kesulitan saat ini: {world.GetDifficultyText()} ({world.difficulty}).");

        string d = parts[1].ToLowerInvariant();
        int next;
        bool nextHardcore = false;
        switch (d)
        {
            case "peaceful": case "p":  case "0": case "damai":    next = 0; break;
            case "easy":     case "e":  case "1": case "mudah":    next = 1; break;
            case "normal":   case "n":  case "2":                  next = 2; break;
            case "hard":     case "h":  case "3": case "sulit":    next = 3; break;
            case "hardcore": case "hc": case "4":                  next = 3; nextHardcore = true; break;
            default:
                return Fail($"Kesulitan tidak valid: '{d}'. Gunakan damai, mudah, normal, sulit, atau hardcore.");
        }

        world.difficulty = next;
        world.hardcore = nextHardcore;
        EldaraWorldStore.SaveWorld(world);
        EldaraPeacefulSupervisor.RefreshNow();
        if (nextHardcore)
            return Ok("Tingkat kesulitan dunia diubah menjadi HARDCORE (Sulit + 1 Nyawa)!");
        if (next == 0)
            return Ok("Tingkat kesulitan dunia diubah menjadi Damai (Peaceful — semua mob jahat dihilangkan, hanya mob jinak yang tersisa).");
        return Ok($"Tingkat kesulitan dunia diubah menjadi {world.GetDifficultyText()}.");
    }

    private static CommandResult HandleTeleport(string[] parts)
    {
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (player == null)
            return Fail("Pemain tidak ditemukan di scene ini.");

        int idx = 1;
        if (parts.Length > idx && IsSelfSelector(parts[idx])) idx++;

        if (parts.Length <= idx)
            return Fail("Penggunaan: /tp <x> <y> <z> (mendukung ~ ~ ~) atau /tp <desa|palegarden|desert|ocean|jungle|cherry>");

        Vector3 dest;
        string label = null;

        // 1. Cek teleport cepat ke nama biome / landmark
        if (parts.Length == idx + 1 && LandmarkCoords.TryGetValue(parts[idx], out Vector3 lm))
        {
            dest = lm;
            dest.y = lm.y < -10f ? lm.y : (SampleSafeGroundY(dest.x, dest.z, 2f) + 0.15f);
            label = parts[idx];
        }
        else if (parts.Length >= idx + 3)
        {
            Vector3 cur = player.transform.position;
            bool yWasTilde = parts[idx + 1] == "~";
            if (!TryParseCoord(parts[idx],     cur.x, out float tx) ||
                !TryParseCoord(parts[idx + 1], cur.y, out float ty) ||
                !TryParseCoord(parts[idx + 2], cur.z, out float tz))
            {
                return Fail("Koordinat tidak valid! Contoh: /tp 0 2 -6  atau  /tp ~ 10 ~  atau  /tp -160 ~ -38");
            }

            // Dunia tak terbatas: izinkan teleportasi jauh ke segala arah hingga ±100.000m
            const float worldLimit = 100000f;
            tx = Mathf.Clamp(tx, -worldLimit, worldLimit);
            tz = Mathf.Clamp(tz, -worldLimit, worldLimit);
            if (yWasTilde)
                ty = SampleSafeGroundY(tx, tz, cur.y) + 0.15f;
            ty = Mathf.Clamp(ty, -20f, 180f);
            dest = new Vector3(tx, ty, tz);
        }
        else
        {
            return Fail("Format /tp kurang lengkap. Contoh: /tp 0 1 -6  atau  /tp jungle");
        }

        if (player.IsClimbingLadder) player.DismountLadder(false);
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = dest;
        if (cc != null) cc.enabled = true;

        string placeInfo = string.IsNullOrEmpty(label) ? "" : $" ({label})";
        return Ok($"Memindahkan Ki Wira{placeInfo} ke koordinat ({dest.x:F1}, {dest.y:F1}, {dest.z:F1}).");
    }

    private static CommandResult HandleGive(string[] parts)
    {
        if (Inventory.Instance == null)
            return Fail("Sistem Inventaris tidak ditemukan.");

        int idx = 1;
        if (parts.Length > idx && IsSelfSelector(parts[idx])) idx++;

        if (parts.Length <= idx)
            return Fail("Penggunaan: /give [@s] <item_id> [jumlah] — ketik '/give list' untuk daftar item.");

        string rawItem = parts[idx].ToLowerInvariant();
        if (rawItem == "list")
        {
            var sb = new StringBuilder("<color=#FFE07D>Daftar ID Item Eldara:</color> ");
            bool first = true;
            foreach (var it in ItemDatabase.GetAll())
            {
                if (!first) sb.Append(", ");
                sb.Append(it.id);
                first = false;
            }
            return new CommandResult { success = true, message = sb.ToString() };
        }

        if (rawItem.StartsWith("minecraft:")) rawItem = rawItem.Substring("minecraft:".Length);
        if (rawItem.StartsWith("eldara:"))    rawItem = rawItem.Substring("eldara:".Length);

        int amount = 1;
        if (parts.Length > idx + 1)
        {
            if (!int.TryParse(parts[idx + 1], out amount) || amount <= 0)
                return Fail("Jumlah item harus berupa angka positif (1..999).");
            amount = Mathf.Clamp(amount, 1, 999);
        }

        // Cocokkan item di ItemDatabase (exact atau alias pendek)
        ItemData matched = null;
        foreach (var it in ItemDatabase.GetAll())
        {
            if (it.id.Equals(rawItem, StringComparison.OrdinalIgnoreCase))
            {
                matched = it;
                break;
            }
        }
        if (matched == null)
        {
            return Fail($"Item '{rawItem}' tidak ditemukan. Ketik '/give list' untuk melihat ID item yang tersedia.");
        }

        Inventory.Instance.Add(matched.id, amount, showToast: true);
        return Ok($"Memberikan {amount}x {matched.name} ({matched.id}) kepada Ki Wira.");
    }

    private static CommandResult HandleSummon(string[] parts)
    {
        if (parts.Length < 2)
            return Fail("Penggunaan: /summon <cow|sheep|pig|chicken> [x y z | ~ ~ ~] [jumlah]");

        string rawType = parts[1].ToLowerInvariant();
        if (rawType.StartsWith("minecraft:")) rawType = rawType.Substring("minecraft:".Length);
        if (rawType.StartsWith("eldara:"))    rawType = rawType.Substring("eldara:".Length);

        if (rawType == "goblin" || rawType == "goblin_warrior" || rawType == "goblin_scout" || rawType == "goblin_shaman" || rawType == "raja_goblin" || rawType == "goblin_king")
        {
            if (EldaraWorldStore.IsPeacefulMode)
                return Fail("Tidak dapat memunculkan mob jahat saat tingkat kesulitan Damai (Peaceful). Ubah dulu lewat /difficulty normal.");

            var p = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            Vector3 bp = p != null ? p.transform.position + p.transform.forward * 5.0f : Vector3.zero;
            bp.y = SampleSafeGroundY(bp.x, bp.z, bp.y);
            GoblinRole role = rawType.Contains("raja") || rawType.Contains("king") ? GoblinRole.King
                            : (rawType.Contains("shaman") ? GoblinRole.Shaman
                            : (rawType.Contains("scout") ? GoblinRole.Scout : GoblinRole.Warrior));
            int qty = (parts.Length >= 3 && int.TryParse(parts[2], out int gq)) ? Mathf.Clamp(gq, 1, 8) : 1;
            for (int i = 0; i < qty; i++)
            {
                Vector3 sp = bp + (qty == 1 ? Vector3.zero : new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), 0f, UnityEngine.Random.Range(-2.5f, 2.5f)));
                sp.y = SampleSafeGroundY(sp.x, sp.z, sp.y);
                GoblinWildAI.SpawnSingle(role, i, sp, UnityEngine.Random.Range(0f, 360f), null);
            }
            return Ok($"Memunculkan {qty}x {role} Goblin di ({bp.x:F1}, {bp.y:F1}, {bp.z:F1}).");
        }

        LivestockSpecies species;
        string indoLabel;
        switch (rawType)
        {
            case "cow":     case "sapi":  species = LivestockSpecies.Cow;     indoLabel = "Sapi"; break;
            case "sheep":   case "domba": species = LivestockSpecies.Sheep;   indoLabel = "Domba"; break;
            case "pig":     case "babi":  species = LivestockSpecies.Pig;     indoLabel = "Babi"; break;
            case "chicken": case "ayam":  species = LivestockSpecies.Chicken; indoLabel = "Ayam"; break;
            case "camel":   case "unta":  species = LivestockSpecies.Camel;   indoLabel = "Unta Gurun"; break;
            default:
                return Fail($"Entitas '{rawType}' tidak didukung. Gunakan: cow/sapi, sheep/domba, pig/babi, chicken/ayam, atau camel/unta.");
        }

        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        Vector3 basePos = player != null
            ? player.transform.position + player.transform.forward * 4.2f
            : Vector3.zero;
        int count = 1;

        if (parts.Length >= 5 && player != null &&
            TryParseCoord(parts[2], player.transform.position.x, out float sx) &&
            TryParseCoord(parts[3], player.transform.position.y, out float sy) &&
            TryParseCoord(parts[4], player.transform.position.z, out float sz))
        {
            basePos = new Vector3(sx, parts[3] == "~" ? SampleSafeGroundY(sx, sz, sy) : sy, sz);
            if (parts.Length >= 6 && int.TryParse(parts[5], out int c))
                count = Mathf.Clamp(c, 1, 10);
        }
        else if (parts.Length >= 3 && int.TryParse(parts[2], out int cShort))
        {
            count = Mathf.Clamp(cShort, 1, 10);
            basePos.y = SampleSafeGroundY(basePos.x, basePos.z, basePos.y);
        }
        else
        {
            basePos.y = SampleSafeGroundY(basePos.x, basePos.z, basePos.y);
        }

        GameObject root = GameObject.Find(EldaraLivestockSpawner.RootObjectName) ?? new GameObject(EldaraLivestockSpawner.RootObjectName);
        Transform sumParent = root.transform.Find("Summoned_By_Command");
        if (sumParent == null)
        {
            var go = new GameObject("Summoned_By_Command");
            go.transform.SetParent(root.transform, false);
            sumParent = go.transform;
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 offset = count == 1 ? Vector3.zero : new Vector3(UnityEngine.Random.Range(-2.6f, 2.6f), 0f, UnityEngine.Random.Range(-2.6f, 2.6f));
            Vector3 p = basePos + offset;
            p.y = SampleSafeGroundY(p.x, p.z, p.y);
            int variant = UnityEngine.Random.Range(0, species == LivestockSpecies.Sheep ? 4 : 3);
            EldaraLivestockSpawner.SpawnSingleLivestock(species, variant, p, UnityEngine.Random.Range(0f, 360f), sumParent, sumParent.childCount + 1);
        }

        return Ok($"Memunculkan {count}x {indoLabel} di ({basePos.x:F1}, {basePos.y:F1}, {basePos.z:F1}).");
    }

    private static CommandResult HandleClear(string[] parts)
    {
        if (Inventory.Instance == null)
            return Fail("Sistem Inventaris tidak ditemukan.");

        int idx = 1;
        if (parts.Length > idx && IsSelfSelector(parts[idx])) idx++;

        if (parts.Length > idx)
        {
            string id = parts[idx].ToLowerInvariant();
            if (id.StartsWith("minecraft:")) id = id.Substring("minecraft:".Length);
            int cnt = Inventory.Instance.Count(id);
            if (cnt <= 0) return Fail($"Tidak ada item '{id}' di dalam tas.");
            Inventory.Instance.Remove(id, cnt);
            return Ok($"Menghapus {cnt}x {id} dari tas Ki Wira.");
        }

        var snap = Inventory.Instance.Snapshot();
        int totalItems = 0;
        foreach (var kv in snap) totalItems += kv.Value;
        Inventory.Instance.Load(null, null);
        return Ok($"Tas Ki Wira dibersihkan ({totalItems} item dihapus).");
    }

    private static CommandResult HandleKill(string[] parts)
    {
        string target = parts.Length >= 2 ? parts[1].ToLowerInvariant() : "@s";

        // 1. Eliminasi Karakter Utama (/kill, /kill @s, /kill @p, /kill player)
        if (target == "@s" || target == "@p" || target == "player" || target == "me")
        {
            var h = FindPlayerHealth();
            if (h == null) return Fail("Komponen Health pemain tidak ditemukan.");
            h.ForceKill();
            return Ok("Karakter utama telah dieliminasi.");
        }

        // 2. Eliminasi Entitas / Mob (/kill @e, /kill @e[type=mob], atau /kill @e type=mob)
        if (target.StartsWith("@e"))
        {
            string combined = target;
            if (parts.Length >= 3)
                combined = target + " " + string.Join(" ", parts, 2, parts.Length - 2).ToLowerInvariant();

            string typeFilter = null;
            int eq = combined.IndexOf("type=", StringComparison.OrdinalIgnoreCase);
            if (eq >= 0)
            {
                int end = combined.IndexOfAny(new[] { ']', ' ', ',' }, eq + 5);
                typeFilter = (end > eq ? combined.Substring(eq + 5, end - eq - 5) : combined.Substring(eq + 5)).Trim();
                if (typeFilter.StartsWith("minecraft:")) typeFilter = typeFilter.Substring("minecraft:".Length);
            }

            bool allEntities = string.IsNullOrEmpty(typeFilter) || typeFilter == "all";
            bool allHostiles = allEntities || typeFilter == "mob" || typeFilter == "enemy" || typeFilter == "hostile";
            int killed = 0;
            bool krakenSetToAngry = false;

            // A. Ternak (Sapi, Domba, Babi, Ayam, Unta)
            if (allEntities || typeFilter == "cow" || typeFilter == "sapi" ||
                typeFilter == "sheep" || typeFilter == "domba" || typeFilter == "pig" || typeFilter == "babi" ||
                typeFilter == "chicken" || typeFilter == "ayam" || typeFilter == "camel" || typeFilter == "unta" || typeFilter == "livestock")
            {
                var animals = UnityEngine.Object.FindObjectsByType<EldaraLivestockAI>(FindObjectsSortMode.None);
                for (int i = 0; i < animals.Length; i++)
                {
                    var a = animals[i];
                    if (a == null) continue;
                    if (!allEntities && !MatchesLivestockFilter(a.species, typeFilter)) continue;
                    a.TakeDamage(9999f);
                    killed++;
                }
            }

            // B. Boss Kraken Samudra — KHUSUS: hanya menyisakan Mode Angry Kraken (500 Putih + 1000 HP) TANPA cutscene!
            if (allHostiles || typeFilter == "kraken")
            {
                var krakens = UnityEngine.Object.FindObjectsByType<OceanKrakenBossAI>(FindObjectsSortMode.None);
                for (int i = 0; i < krakens.Length; i++)
                {
                    if (krakens[i] != null && !krakens[i].IsMobDead)
                    {
                        krakens[i].ForceSkipToAngryModeSilent();
                        krakenSetToAngry = true;
                    }
                }
            }

            // C. Mini Kraken
            if (allHostiles || typeFilter == "mini_kraken" || typeFilter == "minikraken")
            {
                var minis = UnityEngine.Object.FindObjectsByType<MiniKrakenMinionAI>(FindObjectsSortMode.None);
                for (int i = 0; i < minis.Length; i++)
                    if (minis[i] != null && !minis[i].IsMobDead) { minis[i].TakeDamage(99999f); killed++; }
            }

            // D. Ocean Guardian & Elder Guardian
            if (allHostiles || typeFilter == "guardian" || typeFilter == "elder_guardian" || typeFilter == "ocean_guardian")
            {
                var guards = UnityEngine.Object.FindObjectsByType<OceanAbyssalGuardianAI>(FindObjectsSortMode.None);
                for (int i = 0; i < guards.Length; i++)
                {
                    if (guards[i] == null || guards[i].IsMobDead) continue;
                    bool isElder = guards[i].name.IndexOf("Elder", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (typeFilter == "elder_guardian" && !isElder) continue;
                    if (typeFilter == "guardian" && isElder) continue;
                    guards[i].TakeDamage(99999f);
                    killed++;
                }
            }

            // E. Goblin, Raja Goblin, Ravager, & Laba-Laba Goblin
            if (allHostiles || typeFilter == "goblin" || typeFilter == "raja_goblin")
            {
                var goblins = UnityEngine.Object.FindObjectsByType<GoblinAI>(FindObjectsSortMode.None);
                for (int i = 0; i < goblins.Length; i++)
                {
                    if (goblins[i] == null) continue;
                    var gh = goblins[i].GetComponent<Health>();
                    if (gh != null) gh.Damage(99999f);
                    else UnityEngine.Object.Destroy(goblins[i].gameObject);
                    killed++;
                }
                var wildGoblins = UnityEngine.Object.FindObjectsByType<GoblinWildAI>(FindObjectsSortMode.None);
                for (int i = 0; i < wildGoblins.Length; i++)
                {
                    if (wildGoblins[i] == null) continue;
                    if (typeFilter == "raja_goblin" && wildGoblins[i].role != GoblinRole.King) continue;
                    wildGoblins[i].TakeDamage(99999f);
                    killed++;
                }
            }
            if (allHostiles || typeFilter == "ravager")
            {
                var ravs = UnityEngine.Object.FindObjectsByType<GoblinRavagerAI>(FindObjectsSortMode.None);
                for (int i = 0; i < ravs.Length; i++)
                    if (ravs[i] != null && !ravs[i].IsMobDead) { ravs[i].TakeDamage(99999f); killed++; }
            }
            if (allHostiles || typeFilter == "spider" || typeFilter == "labalaba")
            {
                var spiders = UnityEngine.Object.FindObjectsByType<GoblinSpiderAI>(FindObjectsSortMode.None);
                for (int i = 0; i < spiders.Length; i++)
                    if (spiders[i] != null && !spiders[i].IsMobDead) { spiders[i].TakeDamage(99999f); killed++; }
            }

            // F. Mob Bioma: Desert Husk, Swamp Slime, Swamp Warden, Sakura Ronin, Jungle Guardian, & 3 Mob Goa Baru!
            if (allHostiles || typeFilter == "husk" || typeFilter == "desert_husk")
            {
                var husks = UnityEngine.Object.FindObjectsByType<DesertHuskAI>(FindObjectsSortMode.None);
                for (int i = 0; i < husks.Length; i++)
                    if (husks[i] != null && !husks[i].IsMobDead) { husks[i].TakeDamage(99999f); killed++; }
            }
            if (allHostiles || typeFilter == "slime" || typeFilter == "swamp_slime")
            {
                var slimes = UnityEngine.Object.FindObjectsByType<SwampSlimeAI>(FindObjectsSortMode.None);
                for (int i = 0; i < slimes.Length; i++)
                    if (slimes[i] != null && !slimes[i].IsMobDead) { slimes[i].TakeDamage(99999f); killed++; }
            }
            if (allHostiles || typeFilter == "warden" || typeFilter == "swamp_warden")
            {
                var wardens = UnityEngine.Object.FindObjectsByType<SwampBogWardenAI>(FindObjectsSortMode.None);
                for (int i = 0; i < wardens.Length; i++)
                    if (wardens[i] != null && !wardens[i].IsMobDead) { wardens[i].TakeDamage(99999f); killed++; }
            }
            if (allHostiles || typeFilter == "cave_golem" || typeFilter == "golem_goa")
            {
                var golems = UnityEngine.Object.FindObjectsByType<CaveStoneGolemAI>(FindObjectsSortMode.None);
                for (int i = 0; i < golems.Length; i++)
                    if (golems[i] != null && !golems[i].IsMobDead) { golems[i].TakeDamage(99999f); killed++; }
            }
            if (allHostiles || typeFilter == "cave_stalker" || typeFilter == "stalker")
            {
                var stalkers = UnityEngine.Object.FindObjectsByType<CaveShadowStalkerAI>(FindObjectsSortMode.None);
                for (int i = 0; i < stalkers.Length; i++)
                    if (stalkers[i] != null && !stalkers[i].IsMobDead) { stalkers[i].TakeDamage(99999f); killed++; }
            }
            if (allHostiles || typeFilter == "cave_mage" || typeFilter == "mage_goa")
            {
                var mages = UnityEngine.Object.FindObjectsByType<CaveCrystalMageAI>(FindObjectsSortMode.None);
                for (int i = 0; i < mages.Length; i++)
                    if (mages[i] != null && !mages[i].IsMobDead) { mages[i].TakeDamage(99999f); killed++; }
            }

            // G. Sisa semua HostileMobBase lain (Ronin Sakura, Penjaga Rimba, EnemyAI, dll.)
            if (allHostiles || typeFilter == "ronin" || typeFilter == "jungle_guardian")
            {
                var hostiles = UnityEngine.Object.FindObjectsByType<HostileMobBase>(FindObjectsSortMode.None);
                for (int i = 0; i < hostiles.Length; i++)
                {
                    var hm = hostiles[i];
                    if (hm == null || hm.IsMobDead) continue;
                    if (hm is OceanKrakenBossAI) continue; // Kraken sudah ditangani khusus di atas!
                    if (!allHostiles)
                    {
                        string hn = hm.GetType().Name.ToLowerInvariant();
                        if (typeFilter == "ronin" && !hn.Contains("cherry") && !hn.Contains("ronin")) continue;
                        if (typeFilter == "jungle_guardian" && !hn.Contains("jungle")) continue;
                    }
                    var dmg = hm as IDamageable;
                    if (dmg != null) { dmg.TakeDamage(99999f); killed++; }
                    else
                    {
                        var hh = hm.GetComponent<Health>();
                        if (hh != null) { hh.Damage(99999f); killed++; }
                    }
                }
            }

            if (krakenSetToAngry && killed == 0)
                return Ok("Kraken langsung masuk ke Mode Angry (500 Perisai Putih + 1000 HP) tanpa cutscene!");
            if (krakenSetToAngry && killed > 0)
                return Ok($"Mengeliminasi {killed} entitas & menyisakan Mode Angry pada Kraken (tanpa cutscene).");

            return killed > 0
                ? Ok($"Mengeliminasi {killed} entitas ({combined}).")
                : Fail($"Tidak ada entitas yang cocok dengan selector '{combined}'.");
        }

        return Fail("Gunakan: /kill @s | /kill @e | /kill @e[type=kraken|goblin|guardian|ravager|husk|slime|warden|cave_golem|cave_stalker|cave_mage|cow]");
    }

    private static CommandResult HandleGameRule(string[] parts)
    {
        var w = EldaraWorldStore.ActiveWorld;
        if (w == null) return Fail("Tidak ada profil dunia aktif.");

        if (parts.Length < 2 || parts[1].Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            return new CommandResult
            {
                success = true,
                message = "<color=#FFE07D>Aturan Dunia (/gamerule):</color> " + string.Join(", ", GameRuleNames)
            };
        }

        string rule = parts[1].ToLowerInvariant();
        bool hasVal = parts.Length >= 3;
        string valStr = hasVal ? parts[2].ToLowerInvariant() : "";

        bool TryBool(out bool b)
        {
            if (valStr == "true" || valStr == "1" || valStr == "on" || valStr == "ya") { b = true; return true; }
            if (valStr == "false" || valStr == "0" || valStr == "off" || valStr == "tidak") { b = false; return true; }
            b = false; return false;
        }

        switch (rule)
        {
            case "keepinventory":
                if (!hasVal) return Ok($"gamerule keepInventory = {w.keepInventory}");
                if (!TryBool(out bool ki)) return Fail("Nilai harus true atau false.");
                w.keepInventory = ki; break;

            case "dodaylightcycle":
                if (!hasVal) return Ok($"gamerule doDaylightCycle = {w.daylightCycleMode == 0}");
                if (!TryBool(out bool dc)) return Fail("Nilai harus true atau false.");
                w.daylightCycleMode = dc ? 0 : 1; break;

            case "doweathercycle":
                if (!hasVal) return Ok($"gamerule doWeatherCycle = {w.weatherCycle}");
                if (!TryBool(out bool wc)) return Fail("Nilai harus true atau false.");
                w.weatherCycle = wc; break;

            case "domobspawning":
                if (!hasVal) return Ok($"gamerule doMobSpawning = {w.mobSpawning}");
                if (!TryBool(out bool ms)) return Fail("Nilai harus true atau false.");
                w.mobSpawning = ms; break;

            case "domobloot":
                if (!hasVal) return Ok($"gamerule doMobLoot = {w.mobLoot}");
                if (!TryBool(out bool ml)) return Fail("Nilai harus true atau false.");
                w.mobLoot = ml; break;

            case "naturalregeneration":
                if (!hasVal) return Ok($"gamerule naturalRegeneration = {w.naturalRegeneration}");
                if (!TryBool(out bool nr)) return Fail("Nilai harus true atau false.");
                w.naturalRegeneration = nr; break;

            case "showcoordinates":
                if (!hasVal) return Ok($"gamerule showCoordinates = {w.showCoordinates}");
                if (!TryBool(out bool sc)) return Fail("Nilai harus true atau false.");
                w.showCoordinates = sc;
                CoordinatesHUD.SetEnabled(sc); break;

            case "showdaysplayed":
                if (!hasVal) return Ok($"gamerule showDaysPlayed = {w.showDaysPlayed}");
                if (!TryBool(out bool sd)) return Fail("Nilai harus true atau false.");
                w.showDaysPlayed = sd;
                CoordinatesHUD.SetDaysPlayedEnabled(sd); break;

            case "doimmediaterespawn":
                if (!hasVal) return Ok($"gamerule doImmediateRespawn = {w.immediateRespawn}");
                if (!TryBool(out bool ir)) return Fail("Nilai harus true atau false.");
                w.immediateRespawn = ir;
                var sm = UnityEngine.Object.FindFirstObjectByType<Eldara.SpawnManager>();
                if (sm != null) sm.jedaRespawn = ir ? 0.08f : 1.5f;
                break;

            case "randomtickspeed":
                if (!hasVal) return Ok($"gamerule randomTickSpeed = {w.randomTickSpeed}");
                if (!int.TryParse(valStr, out int rts) || rts < 0 || rts > 100) return Fail("Masukkan angka 0..100.");
                w.randomTickSpeed = rts; break;

            default:
                return Fail($"Aturan gamerule tidak dikenal: '{parts[1]}'. Ketik '/gamerule list'.");
        }

        EldaraWorldStore.SaveWorld(w);
        return Ok($"Aturan dunia '{parts[1]}' diubah menjadi {valStr}.");
    }

    private static CommandResult HandleHeal(string[] parts)
    {
        var h = FindPlayerHealth();
        if (h == null) return Fail("Komponen Health pemain tidak ditemukan.");

        if (parts.Length >= 2 && TryParseFloat(parts[1], out float amt) && amt > 0f)
        {
            h.Heal(amt);
            return Ok($"Memulihkan +{amt:F0} HP (HP sekarang: {h.Current:F0}/{h.max:F0}).");
        }

        h.SetCurrent(h.max);
        return Ok($"Darah Ki Wira pulih penuh ({h.Current:F0}/{h.max:F0} HP).");
    }

    private static CommandResult HandleFeed(string[] parts)
    {
        var hu = PlayerHunger.EnsureOnPlayer();
        if (hu == null) return Fail("Komponen kelaparan pemain tidak ditemukan.");

        if (parts.Length >= 2 && TryParseFloat(parts[1], out float amt) && amt > 0f)
        {
            hu.Restore(amt);
            return Ok($"Menambah +{amt:F0} kenyang (Kenyang sekarang: {hu.Current:F0}/{hu.max:F0}).");
        }

        hu.ResetToFull();
        return Ok($"Perut Ki Wira kembali kenyang penuh ({hu.Current:F0}/{hu.max:F0}).");
    }

    private static CommandResult HandleXp(string[] parts)
    {
        if (parts.Length < 2)
            return Fail("Penggunaan: /xp add <jumlah>  atau  /xp <jumlah>");

        int idx = 1;
        if (parts[idx].Equals("add", StringComparison.OrdinalIgnoreCase) || parts[idx].Equals("set", StringComparison.OrdinalIgnoreCase))
            idx++;
        if (parts.Length > idx && IsSelfSelector(parts[idx])) idx++;

        if (parts.Length <= idx || !TryParseFloat(parts[idx], out float amount) || amount <= 0f)
            return Fail("Masukkan jumlah XP positif (contoh: /xp add 100).");

        amount = Mathf.Clamp(amount, 1f, 50000f);
        HotbarHUD.AddExperience(amount);
        return Ok($"Menambahkan +{amount:F0} XP kepada Ki Wira.");
    }

    private static CommandResult HandleSeed()
    {
        string seed = EldaraWorldStore.ActiveWorld != null ? EldaraWorldStore.ActiveWorld.seed : "3257840388504953787";
        return Ok($"Seed dunia aktif: [{seed}]");
    }

    private static CommandResult HandleLocate(string[] parts)
    {
        if (parts.Length < 2)
            return Fail("Penggunaan: /locate <desa|palegarden|desert|ocean|jungle|cherry>");

        string key = parts[1].ToLowerInvariant();
        if (!LandmarkCoords.TryGetValue(key, out Vector3 target))
            return Fail($"Bioma/lokasi '{key}' tidak ditemukan. Pilihan: desa, palegarden, desert, ocean, jungle, cherry.");

        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        float dist = player != null ? Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(target.x, target.z)) : 0f;
        float ty = SampleSafeGroundY(target.x, target.z, 0f);
        return Ok($"Lokasi '{key}' berada di ({target.x:F0}, {ty:F0}, {target.z:F0}) — berjarak ~{dist:F0}m dari posisimu.");
    }

    private static CommandResult HandleStructure(string[] parts)
    {
        if (parts.Length < 2 || parts[1].Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            var sb = new StringBuilder();
            sb.AppendLine("<color=#FFE07D>=== Command /structure ===</color>");
            sb.AppendLine("<color=#D8EEFF>/structure locate <nama></color> & <color=#D8EEFF>/structure tp <nama></color>:");
            sb.AppendLine("  relic_temple, desert_temple, desa_eldara, desert_village, jungle_village, jungle_dungeon, cherry_shrine, ocean_shipwreck, ocean_ruins, pale_greattree, palegarden_village, oasis, goblin_camp");
            sb.AppendLine("<color=#D8EEFF>/structure load <nama> [x y z]</color> (memunculkan bangunan di depanmu / koordinat):");
            sb.Append("  house_desert, house_jungle, house_cherry, house_pale, watchtower, campfire_camp, well, relic_altar");
            return new CommandResult { success = true, message = sb.ToString() };
        }

        string sub = parts[1].ToLowerInvariant();
        if (sub == "locate" || sub == "tp")
        {
            if (parts.Length < 3)
                return Fail($"Penggunaan: /structure {sub} <relic_temple|desert_temple|desa_eldara|desert_village|jungle_village|jungle_dungeon|cherry_shrine|ocean_shipwreck|ocean_ruins|pale_greattree|palegarden_village|oasis|goblin_camp>");

            string rawKey = parts[2];
            string key = (rawKey.StartsWith("minecraft:", StringComparison.OrdinalIgnoreCase) ? rawKey.Substring(10) : rawKey).ToLowerInvariant();
            if (!TryResolveWorldStructurePos(key, out Vector3 targetPos, out string displayName))
                return Fail($"Struktur '{EscapeRichText(key)}' tidak ditemukan. Ketik /structure list untuk melihat daftar.");

            var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            if (sub == "locate")
            {
                float dist = player != null
                    ? Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(targetPos.x, targetPos.z))
                    : 0f;
                return Ok($"Struktur '{displayName}' ditemukan di ({targetPos.x:F0}, {targetPos.y:F0}, {targetPos.z:F0}) — berjarak ~{dist:F0}m.");
            }

            if (player == null)
                return Fail("Pemain tidak ditemukan di scene.");

            Vector3 tpPos = targetPos + new Vector3(0f, 0.25f, -12f);
            tpPos.y = SampleSafeGroundY(tpPos.x, tpPos.z, targetPos.y) + 0.25f;
            if (player.IsClimbingLadder) player.DismountLadder(false);
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = tpPos;
            if (cc != null) cc.enabled = true;
            return Ok($"Teleportasi ke struktur '{displayName}' di ({tpPos.x:F1}, {tpPos.y:F1}, {tpPos.z:F1}).");
        }

        if (sub == "load" || sub == "spawn")
        {
            if (parts.Length < 3)
                return Fail("Penggunaan: /structure load <house_desert|house_jungle|house_cherry|house_pale|watchtower|campfire_camp|well|relic_altar> [x y z]");

            var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            if (player == null)
                return Fail("Pemain tidak ditemukan di scene.");

            string rawStruct = parts[2];
            string structId = (rawStruct.StartsWith("minecraft:", StringComparison.OrdinalIgnoreCase) ? rawStruct.Substring(10) : rawStruct).ToLowerInvariant();
            Vector3 spawnPos;
            float yaw = player.transform.eulerAngles.y + 180f;

            if (parts.Length >= 6)
            {
                Vector3 cur = player.transform.position;
                bool yWasTilde = parts[4] == "~";
                if (!TryParseCoord(parts[3], cur.x, out float sx) ||
                    !TryParseCoord(parts[4], cur.y, out float sy) ||
                    !TryParseCoord(parts[5], cur.z, out float sz))
                    return Fail("Koordinat tidak valid! Contoh: /structure load watchtower ~ ~ ~");
                if (yWasTilde) sy = SampleSafeGroundY(sx, sz, cur.y);
                spawnPos = new Vector3(sx, sy, sz);
            }
            else
            {
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 ahead = player.transform.position + fwd * 11f;
                ahead.y = SampleSafeGroundY(ahead.x, ahead.z, player.transform.position.y);
                spawnPos = ahead;
            }

            if (!TrySpawnCustomStructure(structId, spawnPos, Quaternion.Euler(0f, yaw, 0f), out string label))
                return Fail($"Tipe struktur '{EscapeRichText(structId)}' tidak dikenal. Pilihan: house_desert, house_jungle, house_cherry, house_pale, watchtower, campfire_camp, well, relic_altar.");

            EldaraGameplayFx.SpawnBurst(spawnPos + Vector3.up * 2.0f,
                new Color(1.00f, 0.84f, 0.34f), new Color(0.55f, 0.90f, 1.00f), 26, 4.5f, 0.12f, 0.85f);
            return Ok($"Struktur '{label}' berhasil dimunculkan di ({spawnPos.x:F1}, {spawnPos.y:F1}, {spawnPos.z:F1}).");
        }

        return Fail("Sub-perintah /structure tidak dikenal. Gunakan: list, locate, tp, atau load.");
    }

    private static bool TryResolveWorldStructurePos(string key, out Vector3 pos, out string label)
    {
        pos = Vector3.zero;
        label = key;

        GameObject foundGo = null;
        switch (key)
        {
            case "desert_temple":
            case "temple":
            case "kuil":
                foundGo = GameObject.Find("Desert_Temple_HD");
                label = "Desert Temple";
                if (foundGo == null) { pos = new Vector3(510f, SampleSafeGroundY(510f, -330f, 16f), -330f); return true; }
                break;
            case "desa_eldara":
            case "desa":
            case "village":
                pos = new Vector3(0f, SampleSafeGroundY(0f, -6f, 0f), -6f);
                label = "Desa Eldara";
                return true;
            case "desert_village":
            case "desa_gurun":
                foundGo = GameObject.Find("Desert_Village_Plaza") ?? GameObject.Find("Desert_Village");
                label = "Desa Gurun";
                if (foundGo == null) { pos = new Vector3(355f, SampleSafeGroundY(355f, -242f, 8f), -242f); return true; }
                break;
            case "jungle_village":
            case "desa_rimba":
                foundGo = GameObject.Find("Jungle_Village_Plaza") ?? GameObject.Find("Jungle_Village");
                label = "Desa Rimba";
                if (foundGo == null) { pos = new Vector3(350f, SampleSafeGroundY(350f, 304f, 8f), 304f); return true; }
                break;
            case "palegarden_village":
            case "desa_pucat":
                foundGo = GameObject.Find("PaleGarden_Village_Plaza") ?? GameObject.Find("PaleGarden_Village");
                label = "Desa Taman Pucat";
                if (foundGo == null) { pos = new Vector3(-240f, SampleSafeGroundY(-240f, -298f, 8f), -298f); return true; }
                break;
            case "oasis":
                pos = new Vector3(560f, SampleSafeGroundY(560f, -490f, 12f), -490f);
                label = "Oasis Gurun";
                return true;
            case "goblin_camp":
            case "goblin":
                pos = new Vector3(-360f, SampleSafeGroundY(-360f, -605f, 5f), -605f);
                label = "Benteng Rawa Goblin";
                return true;
            case "jungle_dungeon":
            case "battle_tower":
            case "battletower":
                foundGo = GameObject.Find(JungleBattleTowerDungeon.RootName);
                label = "Menara Dungeon Rimba (RLCraft Battle Tower)";
                if (foundGo == null) { pos = new Vector3(JungleBattleTowerDungeon.TowerPosXZ.x, SampleSafeGroundY(JungleBattleTowerDungeon.TowerPosXZ.x, JungleBattleTowerDungeon.TowerPosXZ.y, 10f), JungleBattleTowerDungeon.TowerPosXZ.y); return true; }
                break;
            case "cherry_shrine":
            case "sakura_shrine":
            case "kuil_sakura":
                foundGo = GameObject.Find(CherryRelicShrineBuilder.RootName);
                label = "Kuil Suci Relic Sakura";
                if (foundGo == null) { pos = new Vector3(CherryRelicShrineBuilder.ShrinePosXZ.x, SampleSafeGroundY(CherryRelicShrineBuilder.ShrinePosXZ.x, CherryRelicShrineBuilder.ShrinePosXZ.y, 10f), CherryRelicShrineBuilder.ShrinePosXZ.y); return true; }
                break;
            case "ocean_shipwreck":
            case "shipwreck":
            case "bangkai_kapal":
                foundGo = GameObject.Find("Ocean_Shipwreck_HD");
                label = "Bangkai Kapal Tenggelam (Ocean)";
                if (foundGo == null) { pos = new Vector3(OceanBiomeEldaraUpgrader.ShipwreckPosXZ.x, -4f, OceanBiomeEldaraUpgrader.ShipwreckPosXZ.y); return true; }
                break;
            case "ocean_ruins":
            case "reruntuhan_samudra":
                foundGo = GameObject.Find("Ocean_PrismarineRuins_HD");
                label = "Reruntuhan Samudra Prismarin (Ocean)";
                if (foundGo == null) { pos = new Vector3(OceanBiomeEldaraUpgrader.RuinsPosXZ.x, -6f, OceanBiomeEldaraUpgrader.RuinsPosXZ.y); return true; }
                break;
            case "pale_greattree":
            case "pohon_induk":
                foundGo = GameObject.Find("Pale_GreatTree_HD");
                label = "Pohon Induk & Jantung Getah (Pale Garden)";
                if (foundGo == null) { pos = new Vector3(PaleGardenEldaraUpgrader.GreatTreePosXZ.x, SampleSafeGroundY(PaleGardenEldaraUpgrader.GreatTreePosXZ.x, PaleGardenEldaraUpgrader.GreatTreePosXZ.y, 10f), PaleGardenEldaraUpgrader.GreatTreePosXZ.y); return true; }
                break;
            case "relic_temple":
            case "kuil_relic":
            case "kuil_agung":
                foundGo = GameObject.Find(GrandBiomeRelicTempleBuilder.RootName);
                label = "Kuil Agung Altar 7 Relic Bioma";
                if (foundGo == null) { pos = new Vector3(GrandBiomeRelicTempleBuilder.TemplePosXZ.x, SampleSafeGroundY(GrandBiomeRelicTempleBuilder.TemplePosXZ.x, GrandBiomeRelicTempleBuilder.TemplePosXZ.y, 10f), GrandBiomeRelicTempleBuilder.TemplePosXZ.y); return true; }
                break;
            default:
                return false;
        }

        if (foundGo != null)
        {
            pos = foundGo.transform.position;
            return true;
        }
        return false;
    }

    private static bool TrySpawnCustomStructure(string id, Vector3 pos, Quaternion rot, out string label)
    {
        label = id;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return false;

        Material MkMat(Color col, float smooth = 0.16f, bool glow = false)
        {
            var m = new Material(lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (glow)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 2.6f);
            }
            return m;
        }

        void MkPart(Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Quaternion lr, Material m, bool col = true)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = n;
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = lr;
            g.transform.localScale = ls;
            var r = g.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = m;
            var c = g.GetComponent<Collider>();
            if (c != null && !col) UnityEngine.Object.Destroy(c);
        }

        var root = new GameObject($"Structure_{id}");
        root.transform.position = pos;
        root.transform.rotation = rot;

        switch (id)
        {
            case "house_desert":
            case "rumah_gurun":
            case "house_jungle":
            case "rumah_rimba":
            case "house_cherry":
            case "rumah_sakura":
            case "house_pale":
            case "rumah_pucat":
            {
                bool isDesert = id.Contains("desert") || id.Contains("gurun");
                bool isCherry = id.Contains("cherry") || id.Contains("sakura");
                bool isPale   = id.Contains("pale")   || id.Contains("pucat");
                label = isDesert ? "Rumah Gurun" : (isCherry ? "Paviliun Sakura" : (isPale ? "Pondok Taman Pucat" : "Rumah Rimba"));

                Material wallM  = MkMat(isDesert ? new Color(0.88f, 0.74f, 0.48f) : (isCherry ? new Color(0.92f, 0.85f, 0.80f) : (isPale ? new Color(0.74f, 0.75f, 0.78f) : new Color(0.48f, 0.33f, 0.20f))));
                Material trimM  = MkMat(isDesert ? new Color(0.66f, 0.44f, 0.24f) : (isCherry ? new Color(0.45f, 0.26f, 0.24f) : (isPale ? new Color(0.38f, 0.40f, 0.45f) : new Color(0.32f, 0.22f, 0.13f))));
                Material roofM  = MkMat(isDesert ? new Color(0.80f, 0.56f, 0.34f) : (isCherry ? new Color(0.86f, 0.44f, 0.58f) : (isPale ? new Color(0.28f, 0.30f, 0.36f) : new Color(0.24f, 0.46f, 0.20f))));
                Material glowM  = MkMat(isPale ? new Color(0.42f, 0.86f, 1f) : new Color(1f, 0.72f, 0.25f), 0.85f, true);

                MkPart(root.transform, "House_Foundation", PrimitiveType.Cube, new Vector3(0f, -1.5f, 0f), new Vector3(7.6f, 4.0f, 6.8f), Quaternion.identity, trimM);
                MkPart(root.transform, "House_Floor", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(7.2f, 0.25f, 6.4f), Quaternion.identity, wallM);
                MkPart(root.transform, "House_Wall_Back", PrimitiveType.Cube, new Vector3(0f, 2.25f, -3.05f), new Vector3(7.2f, 3.6f, 0.35f), Quaternion.identity, wallM);
                MkPart(root.transform, "House_Wall_L", PrimitiveType.Cube, new Vector3(-3.45f, 2.25f, 0f), new Vector3(0.35f, 3.6f, 6.4f), Quaternion.identity, wallM);
                MkPart(root.transform, "House_Wall_R", PrimitiveType.Cube, new Vector3( 3.45f, 2.25f, 0f), new Vector3(0.35f, 3.6f, 6.4f), Quaternion.identity, wallM);
                MkPart(root.transform, "House_Wall_FL", PrimitiveType.Cube, new Vector3(-2.3f, 2.25f, 3.05f), new Vector3(2.5f, 3.6f, 0.35f), Quaternion.identity, wallM);
                MkPart(root.transform, "House_Wall_FR", PrimitiveType.Cube, new Vector3( 2.3f, 2.25f, 3.05f), new Vector3(2.5f, 3.6f, 0.35f), Quaternion.identity, wallM);
                MkPart(root.transform, "House_Lintel", PrimitiveType.Cube, new Vector3(0f, 3.7f, 3.05f), new Vector3(2.4f, 0.7f, 0.42f), Quaternion.identity, trimM);
                MkPart(root.transform, "House_Roof", PrimitiveType.Cube, new Vector3(0f, 4.35f, 0f), new Vector3(8.2f, 0.55f, 7.4f), Quaternion.identity, roofM);
                MkPart(root.transform, "House_Lantern", PrimitiveType.Sphere, new Vector3(0f, 3.65f, 0f), new Vector3(0.42f, 0.48f, 0.42f), Quaternion.identity, glowM, false);
                return true;
            }

            case "watchtower":
            case "menara":
            {
                label = "Menara Pengawas";
                Material stoneM = MkMat(new Color(0.56f, 0.54f, 0.50f));
                Material woodM  = MkMat(new Color(0.45f, 0.30f, 0.16f));
                Material fireM  = MkMat(new Color(1f, 0.62f, 0.18f), 0.9f, true);

                MkPart(root.transform, "Tower_Base", PrimitiveType.Cube, new Vector3(0f, 2.0f, 0f), new Vector3(4.6f, 5.5f, 4.6f), Quaternion.identity, stoneM);
                MkPart(root.transform, "Tower_Mid", PrimitiveType.Cube, new Vector3(0f, 6.8f, 0f), new Vector3(3.8f, 4.5f, 3.8f), Quaternion.identity, woodM);
                MkPart(root.transform, "Tower_Deck", PrimitiveType.Cube, new Vector3(0f, 9.2f, 0f), new Vector3(5.2f, 0.5f, 5.2f), Quaternion.identity, stoneM);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        MkPart(root.transform, $"Tower_Post_{sx}_{sz}", PrimitiveType.Cube, new Vector3(sx * 2.2f, 10.6f, sz * 2.2f), new Vector3(0.45f, 2.6f, 0.45f), Quaternion.identity, woodM);
                MkPart(root.transform, "Tower_Roof", PrimitiveType.Cube, new Vector3(0f, 12.1f, 0f), new Vector3(5.8f, 0.6f, 5.8f), Quaternion.identity, stoneM);
                MkPart(root.transform, "Tower_Beacon", PrimitiveType.Sphere, new Vector3(0f, 10.2f, 0f), new Vector3(0.7f, 0.85f, 0.7f), Quaternion.identity, fireM, false);
                return true;
            }

            case "campfire_camp":
            case "kemah":
            {
                label = "Perkemahan Api Unggun";
                Material stoneM = MkMat(new Color(0.48f, 0.46f, 0.44f));
                Material woodM  = MkMat(new Color(0.46f, 0.30f, 0.16f));
                Material fireM  = MkMat(new Color(1f, 0.58f, 0.16f), 0.9f, true);

                MkPart(root.transform, "Camp_Ring", PrimitiveType.Cylinder, new Vector3(0f, 0.18f, 0f), new Vector3(2.2f, 0.18f, 2.2f), Quaternion.identity, stoneM);
                MkPart(root.transform, "Camp_Flame", PrimitiveType.Sphere, new Vector3(0f, 0.65f, 0f), new Vector3(0.75f, 1.0f, 0.75f), Quaternion.identity, fireM, false);
                MkPart(root.transform, "Camp_Bench_L", PrimitiveType.Cube, new Vector3(-2.8f, 0.35f, 0f), new Vector3(0.8f, 0.45f, 2.6f), Quaternion.identity, woodM);
                MkPart(root.transform, "Camp_Bench_R", PrimitiveType.Cube, new Vector3( 2.8f, 0.35f, 0f), new Vector3(0.8f, 0.45f, 2.6f), Quaternion.identity, woodM);
                var lGo = new GameObject("Camp_Light");
                lGo.transform.SetParent(root.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.22f); l.range = 18f; l.intensity = 2.6f; l.shadows = LightShadows.None;
                return true;
            }

            case "well":
            case "sumur":
            {
                label = "Sumur Batu";
                Material stoneM = MkMat(new Color(0.55f, 0.55f, 0.58f));
                Material woodM  = MkMat(new Color(0.46f, 0.30f, 0.16f));
                Material waterM = MkMat(new Color(0.18f, 0.56f, 0.86f), 0.85f);

                MkPart(root.transform, "Well_Base", PrimitiveType.Cylinder, new Vector3(0f, 0.55f, 0f), new Vector3(2.6f, 0.65f, 2.6f), Quaternion.identity, stoneM);
                MkPart(root.transform, "Well_Water", PrimitiveType.Cylinder, new Vector3(0f, 1.08f, 0f), new Vector3(2.0f, 0.16f, 2.0f), Quaternion.identity, waterM, false);
                MkPart(root.transform, "Well_Post_L", PrimitiveType.Cylinder, new Vector3(-1.1f, 1.9f, 0f), new Vector3(0.2f, 1.2f, 0.2f), Quaternion.identity, woodM);
                MkPart(root.transform, "Well_Post_R", PrimitiveType.Cylinder, new Vector3( 1.1f, 1.9f, 0f), new Vector3(0.2f, 1.2f, 0.2f), Quaternion.identity, woodM);
                MkPart(root.transform, "Well_Roof", PrimitiveType.Cube, new Vector3(0f, 3.2f, 0f), new Vector3(3.1f, 0.35f, 2.6f), Quaternion.identity, woodM);
                return true;
            }

            case "relic_altar":
            case "altar":
            {
                label = "Altar Relik Kuno";
                Material stoneM = MkMat(new Color(0.68f, 0.56f, 0.36f));
                Material goldM  = MkMat(new Color(0.95f, 0.76f, 0.22f), 0.85f);
                Material glowM  = MkMat(new Color(1.00f, 0.78f, 0.16f), 0.92f, true);

                MkPart(root.transform, "Altar_Base", PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(4.2f, 0.38f, 4.2f), Quaternion.identity, stoneM);
                MkPart(root.transform, "Altar_Pedestal", PrimitiveType.Cube, new Vector3(0f, 1.35f, 0f), new Vector3(1.4f, 1.5f, 1.4f), Quaternion.identity, stoneM);
                MkPart(root.transform, "Altar_Trim", PrimitiveType.Cube, new Vector3(0f, 2.15f, 0f), new Vector3(1.65f, 0.22f, 1.65f), Quaternion.identity, goldM);
                MkPart(root.transform, "Altar_Crystal", PrimitiveType.Cube, new Vector3(0f, 3.1f, 0f), new Vector3(0.85f, 0.85f, 0.85f), Quaternion.Euler(45f, 45f, 0f), glowM, false);
                var lGo = new GameObject("Altar_Light");
                lGo.transform.SetParent(root.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 3.3f, 0f);
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.78f, 0.18f); l.range = 16f; l.intensity = 2.8f; l.shadows = LightShadows.None;
                return true;
            }

            default:
                UnityEngine.Object.Destroy(root);
                return false;
        }
    }

    private static CommandResult HandleStory(string[] parts)
    {
        var raidDir = EldaraGoblinRaidDirector.EnsureExists();
        if (raidDir == null)
            return Fail("Pengarah cerita (EldaraGoblinRaidDirector) tidak tersedia di scene ini.");

        string sub = parts.Length >= 2 ? parts[1].ToLowerInvariant() : "";
        switch (sub)
        {
            case "day5":
            case "day6":
            case "penjaga":
            case "guard":
                raidDir.TriggerDay5GuardSceneImmediate();
                return Ok("Memulai adegan Hari ke-5: Penjaga Desa (Praka Raka) kembali terluka & melapor!");

            case "day8":
            case "serbu":
            case "raid":
            case "invasion":
                raidDir.TriggerDay8InvasionImmediate();
                return Ok("Memulai adegan Hari ke-8: Penyerangan besar pasukan Goblin ke Desa Eldara (3 Gelombang)!");

            case "reset":
                raidDir.ResetStoryEvents();
                return Ok("Status adegan cerita Hari ke-5/6 & Hari ke-8 telah di-reset.");

            default:
                return Fail("Penggunaan: /story <day5|day8|reset>");
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  HELPER UTILITAS
    // ═══════════════════════════════════════════════════════════════════════
    private static bool IsSelfSelector(string s)
    {
        return s.Equals("@s", StringComparison.OrdinalIgnoreCase)
            || s.Equals("@p", StringComparison.OrdinalIgnoreCase)
            || s.Equals("@a", StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesLivestockFilter(LivestockSpecies sp, string filter)
    {
        if (string.IsNullOrEmpty(filter) || filter == "livestock") return true;
        return sp switch
        {
            LivestockSpecies.Cow     => filter == "cow" || filter == "sapi",
            LivestockSpecies.Sheep   => filter == "sheep" || filter == "domba",
            LivestockSpecies.Pig     => filter == "pig" || filter == "babi",
            LivestockSpecies.Chicken => filter == "chicken" || filter == "ayam",
            LivestockSpecies.Camel   => filter == "camel" || filter == "unta",
            _ => false
        };
    }

    private static bool TryParseCoord(string token, float currentAxisVal, out float result)
    {
        result = currentAxisVal;
        if (string.IsNullOrEmpty(token)) return false;
        if (token == "~") { result = currentAxisVal; return true; }
        if (token.StartsWith("~"))
        {
            if (TryParseFloat(token.Substring(1), out float delta))
            {
                result = currentAxisVal + delta;
                return true;
            }
            return false;
        }
        return TryParseFloat(token, out result);
    }

    private static bool TryParseFloat(string s, out float val)
    {
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
    }

    private static float MinecraftTicksToHour(float ticks)
    {
        // Di Minecraft: 0 tick = 06:00, 6000 = 12:00, 12000 = 18:00, 18000 = 00:00
        return Mathf.Repeat(6f + (ticks / 1000f), 24f);
    }

    private static int HourToMinecraftTicks(float hour)
    {
        return Mathf.RoundToInt(Mathf.Repeat(hour - 6f, 24f) * 1000f);
    }

    private static float SampleSafeGroundY(float x, float z, float fallbackY)
    {
        var hits = Physics.RaycastAll(new Vector3(x, 110f, z), Vector3.down, 160f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                if (hits[i].collider.GetComponentInParent<PlayerController>() != null) continue;
                if (hits[i].normal.y < 0.45f) continue;
                return hits[i].point.y;
            }
        }
        if (SceneManager.GetActiveScene().name == "SampleScene")
            return Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(x, z);
        return fallbackY;
    }

    private static Health FindPlayerHealth()
    {
        var pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        return pc != null ? pc.GetComponent<Health>() : null;
    }

    private static CommandResult Ok(string msg) => new CommandResult { success = true, message = $"<color=#A7F3C0>{msg}</color>" };
    private static CommandResult Fail(string msg) => new CommandResult { success = false, message = $"<color=#FF7878>{msg}</color>" };

    public static string EscapeRichText(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        return raw.Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
