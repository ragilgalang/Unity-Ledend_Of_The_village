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
        "/gamerule", "/heal", "/feed", "/xp", "/seed", "/locate", "/story"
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
        { "rawagoblin", new Vector3(-360f, 0f, -605f) }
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
            pool = new[] { "peaceful", "easy", "normal", "hard" };
        }
        else if (cmd == "/summon" && argIdx == 1)
        {
            pool = new[] { "cow", "sheep", "pig", "chicken", "camel", "goblin", "raja_goblin", "sapi", "domba", "babi", "ayam", "unta" };
        }
        else if (cmd == "/kill" && argIdx == 1)
        {
            pool = new[] { "@s", "@e", "@e[type=cow]", "@e[type=sheep]", "@e[type=pig]", "@e[type=chicken]", "@e[type=camel]", "@e[type=goblin]" };
        }
        else if (cmd == "/gamerule")
        {
            if (argIdx == 1) pool = GameRuleNames;
            else if (argIdx == 2) pool = new[] { "true", "false" };
        }
        else if (cmd == "/tp" || cmd == "/teleport" || cmd == "/locate")
        {
            if (argIdx == 1 || (argIdx == 2 && IsSelfSelector(tokens[1])))
                pool = new[] { "desa", "palegarden", "desert", "oasis", "ocean", "jungle", "cherry", "goblin", "~ ~ ~" };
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
            sb.AppendLine("<color=#D8EEFF>/difficulty <peaceful|easy|normal|hard></color> — Ganti tingkat kesulitan");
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
        switch (d)
        {
            case "peaceful": case "p": case "0": case "damai":  next = 0; break;
            case "easy":     case "e": case "1": case "mudah":  next = 1; break;
            case "normal":   case "n": case "2":                next = 2; break;
            case "hard":     case "h": case "3": case "sulit":  next = 3; break;
            default:
                return Fail($"Kesulitan tidak valid: '{d}'. Gunakan peaceful, easy, normal, atau hard.");
        }

        world.difficulty = next;
        EldaraWorldStore.SaveWorld(world);
        EldaraPeacefulSupervisor.RefreshNow();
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
            dest.y = SampleSafeGroundY(dest.x, dest.z, 2f) + 0.15f;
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

            float worldLimit = Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize - 15f;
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

        if (target == "@s" || target == "@p" || target == "player")
        {
            var h = FindPlayerHealth();
            if (h == null) return Fail("Komponen Health pemain tidak ditemukan.");
            h.ForceKill();
            return Ok("Ki Wira telah dieliminasi.");
        }

        if (target.StartsWith("@e"))
        {
            string typeFilter = null;
            int eq = target.IndexOf("type=", StringComparison.OrdinalIgnoreCase);
            if (eq >= 0)
            {
                int end = target.IndexOf(']', eq);
                typeFilter = (end > eq ? target.Substring(eq + 5, end - eq - 5) : target.Substring(eq + 5)).Trim();
                if (typeFilter.StartsWith("minecraft:")) typeFilter = typeFilter.Substring("minecraft:".Length);
            }

            int killed = 0;

            // 1. Ternak (Sapi, Domba, Babi, Ayam, Unta)
            if (string.IsNullOrEmpty(typeFilter) || typeFilter == "cow" || typeFilter == "sapi" ||
                typeFilter == "sheep" || typeFilter == "domba" || typeFilter == "pig" || typeFilter == "babi" ||
                typeFilter == "chicken" || typeFilter == "ayam" || typeFilter == "camel" || typeFilter == "unta" || typeFilter == "livestock")
            {
                var animals = UnityEngine.Object.FindObjectsByType<EldaraLivestockAI>(FindObjectsSortMode.None);
                for (int i = 0; i < animals.Length; i++)
                {
                    var a = animals[i];
                    if (a == null) continue;
                    if (!MatchesLivestockFilter(a.species, typeFilter)) continue;
                    a.TakeDamage(9999f);
                    killed++;
                }
            }

            // 2. Goblin / Musuh
            if (string.IsNullOrEmpty(typeFilter) || typeFilter == "goblin" || typeFilter == "enemy" || typeFilter == "mob")
            {
                var goblins = UnityEngine.Object.FindObjectsByType<GoblinAI>(FindObjectsSortMode.None);
                for (int i = 0; i < goblins.Length; i++)
                {
                    var g = goblins[i];
                    if (g == null) continue;
                    var gh = g.GetComponent<Health>();
                    if (gh != null) gh.Damage(9999f);
                    else UnityEngine.Object.Destroy(g.gameObject);
                    killed++;
                }
                var wildGoblins = UnityEngine.Object.FindObjectsByType<GoblinWildAI>(FindObjectsSortMode.None);
                for (int i = 0; i < wildGoblins.Length; i++)
                {
                    if (wildGoblins[i] != null) { wildGoblins[i].TakeDamage(9999f); killed++; }
                }
            }

            return killed > 0
                ? Ok($"Mengeliminasi {killed} entitas ({target}).")
                : Fail($"Tidak ada entitas yang cocok dengan selector '{target}'.");
        }

        return Fail("Gunakan selector @s, @e, atau @e[type=cow|sheep|pig|chicken|goblin].");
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
