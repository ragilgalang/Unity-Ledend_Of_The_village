using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Penyelaras Peran &amp; Percakapan Penduduk Desa Eldara:
/// - Memastikan hanya ada SATU Kepala Desa resmi (Ki Ageng Wiradarma — Kepala Desa Eldara) dan
///   tidak ada peran yang saling menimpa / ganda di antara seluruh NPC desa.
/// - Memperbarui seluruh dialog penduduk desa menjadi percakapan 2–3 baris yang hidup, alami,
///   dan sesuai dunia Eldara terkini (7 Relic Bioma, Kuil Agung, Raid Goblin Hari ke-8, Raja Goblin &amp;
///   Portal Rawa, Kraken Samudra, Taman Pucat, Golem Penjaga, &amp; Crafting).
/// </summary>
public class EldaraVillageNpcDialogueUpgrader : MonoBehaviour
{
    private struct VillagerProfile
    {
        public string speaker;
        public string role;
        public string[] lines;
    }

    // Daftar peran unik cadangan bila ditemukan peran yang sama/menimpa di scene
    private static readonly VillagerProfile[] UniqueRolePool =
    {
        new VillagerProfile
        {
            speaker = "Pak Hadi", role = "Sekretaris Balai Desa",
            lines = new[]
            {
                "Salam, Ki Wira! Aku mencatat stok lumbung dan laporan patroli untuk Kepala Desa Ki Ageng Wiradarma.",
                "Kabar terbaru: para pengintai melihat pergerakan pasukan Goblin menuju desa menjelang Hari ke-8. Pastikan senjata & ramuanmu siap!"
            }
        },
        new VillagerProfile
        {
            speaker = "Mbah Danu", role = "Saudagar & Bendahara Desa",
            lines = new[]
            {
                "Selamat datang, petualang! Emas, besi, dan batu bara dari tambang sekitar desa sangat berharga di masa genting ini.",
                "Ingat, tekan tombol C untuk membuka Kerajinan atau letakkan Meja Kerajinan dengan Klik Kanan untuk membuat senjata & zirah kuat!"
            }
        },
        new VillagerProfile
        {
            speaker = "Pak Darto", role = "Petani Gandum Utama",
            lines = new[]
            {
                "Panen gandum di sisi barat sedang subur! Kamu bisa membajak tanah rumput dengan Cangkul dan menyiramnya memakai Ember Air.",
                "Kalau kamu menebang pohon di berbagai bioma, bibitnya sekarang bisa ditanam kembali—termasuk Bibit Kelapa & Kurma di pasir pantai!"
            }
        },
        new VillagerProfile
        {
            speaker = "Bu Lilis", role = "Pengelola Lumbung Padi",
            lines = new[]
            {
                "Malam hari kami semua segera masuk ke dalam rumah supaya aman dari serangan monster liar.",
                "Jangan lupa bawa roti, buah kurma, atau apel saat menjelajah jauh supaya tenagamu tidak habis!"
            }
        },
        new VillagerProfile
        {
            speaker = "Empu Bima", role = "Pandai Besi Utama",
            lines = new[]
            {
                "Baja Eldara tak pernah mengecewakan! Jika Golem Penjaga Desa terluka usai menahan Raid Goblin, dekati dan tekan E sambil membawa Batangan Besi untuk memperbaikinya.",
                "Saat serbuan besar Goblin nanti, hati-hati dengan Ravager raksasa yang ditunggangi Pemanah Goblin!"
            }
        },
        new VillagerProfile
        {
            speaker = "Guntur", role = "Penempa Zirah & Perisai",
            lines = new[]
            {
                "Beliung batu dan besi sangat penting kalau kamu ingin menambang urat Emas, Emerald, Diamond, dan Lapis Lazuli di bioma jauh.",
                "Jangan terburu-buru masuk ke Benteng Goblin sebelum zirahmu kuat!"
            }
        },
        new VillagerProfile
        {
            speaker = "Mbah Karsa", role = "Tabib & Peramal Kuno",
            lines = new[]
            {
                "Tujuh Relic Bioma tersebar di seluruh penjuru dunia—Gurun, Rimba, Hutan Sakura, Samudra, Taman Pucat, Rawa, dan Lembah Goblin.",
                "Jika ketujuh Relic itu diletakkan di Kuil Agung di utara Hutan Sakura, Relic Agung Eldara dan 5 Portal Agung akan bangkit!"
            }
        },
        new VillagerProfile
        {
            speaker = "Nenek Warti", role = "Peracik Jamu & Herbal",
            lines = new[]
            {
                "Daun herbal langka dari rawa dan hutan bisa diracik menjadi Ramuan Pemulih yang menyelamatkan nyawa di tengah pertempuran.",
                "Jika kamu menyelam ke Taman Pucat di selatan, jangan pukul Penjaga Akarnya—tebanglah Jantung Inti oranye yang tersembunyi di dalam batang pohon!"
            }
        },
        new VillagerProfile
        {
            speaker = "Sari", role = "Penenun Batik Eldara",
            lines = new[]
            {
                "Rumah-rumah desa kita sekarang tampak rapi dan hangat saat lentera jalan menyala di malam hari.",
                "Semoga kedamaian Desa Eldara bisa terus kita jaga bersama, Ki Wira!"
            }
        },
        new VillagerProfile
        {
            speaker = "Pak Rahmat", role = "Tukang Kayu & Arsitek",
            lines = new[]
            {
                "Setiap jenis pohon—Sakura, Oak Pucat, Kelapa Pantai, Rimba, hingga Rawa—menghasilkan bibitnya sendiri bila ditebang.",
                "Kamu bisa langsung mengolah 1 Kayu menjadi 4 Papan Kayu lewat tombol C di mana saja!"
            }
        },
        new VillagerProfile
        {
            speaker = "Rina", role = "Pengrajin Perabot Kayu",
            lines = new[]
            {
                "Kalau kamu membuat Meja Kerajinan, pegang di tangan lalu Klik Kanan di tanah datar untuk meletakkannya.",
                "Setelah diletakkan, tinggal tekan E atau Klik Kanan pada mejanya untuk merakit senjata & peralatan lengkap!"
            }
        },
        new VillagerProfile
        {
            speaker = "Pak Raka", role = "Nelayan Dermaga Danau",
            lines = new[]
            {
                "Berhati-hatilah bila berenang terlalu jauh ke Samudra Barat! Para pelaut bercerita tentang Kraken raksasa yang bersembunyi di palung laut dalam.",
                "Di dasar samudra juga ada Bangkai Kapal dan Reruntuhan Prismarine yang dijaga Elder Guardian putih!"
            }
        },
        new VillagerProfile
        {
            speaker = "Bu Sinta", role = "Penjual Ikan & Hasil Laut",
            lines = new[]
            {
                "Air laut di barat sekarang sangat dalam dan penuh terumbu karang, penyu, paus, hingga ubur-ubur bercahaya.",
                "Saat menyelam, tahan Spasi untuk naik ke permukaan mengambil napas ya!"
            }
        },
        new VillagerProfile
        {
            speaker = "Bang Jaka", role = "Pengintai Perbatasan Selatan",
            lines = new[]
            {
                "Portal Rawa sekarang masih tersegel rapat! Hanya dengan mengalahkan Raja Goblin di Biome Goblin segel portal itu bisa terbuka.",
                "Waspadalah di Biome Goblin—pasukan patroli mereka kini membawa Pemanah Goblin dan pohon terkutuk berjaring laba-laba!"
            }
        },
        new VillagerProfile
        {
            speaker = "Bram", role = "Penambang Bijih Timur",
            lines = new[]
            {
                "Di Gurun Pasir sebelah timur banyak urat Tembaga, Besi, dan Emas yang mencuat di permukaan. Bawa Beliung terbaikmu!",
                "Hati-hati di Kuil Gurun—katanya ada ruang rahasia di bawah altarnya!"
            }
        },
        new VillagerProfile
        {
            speaker = "Nadia", role = "Ahli Peta & Ekspedisi",
            lines = new[]
            {
                "Tekan M kapan saja untuk membuka Peta Dunia Eldara dan melihat arah ke Hutan Sakura, Gurun, Rimba, Samudra, Taman Pucat, dan Lembah Goblin.",
                "Jika tersesat jauh, kamu selalu bisa kembali ke Alun-Alun Desa dengan mengikuti poros jalan batu utama."
            }
        },
        new VillagerProfile
        {
            speaker = "Damar", role = "Pengumpul Rempah Rimba",
            lines = new[]
            {
                "Di Hutan Rimba timur laut ada kuil kecil tempat Relic Rimba berada, tapi begitu didekati penjaga rimbanya langsung muncul!",
                "Saat malam hari di Rimba juga jauh lebih berbahaya, jadi bawalah obor dan pedang tajam."
            }
        },
        new VillagerProfile
        {
            speaker = "Wulan", role = "Penjaga Taman Sakura",
            lines = new[]
            {
                "Hutan Sakura di utara sangat indah dengan kelopak berguguran, tapi hati-hati dengan Ronin Sakura yang menjaga Kuil Relic di sana!",
                "Di sebelah timur Hutan Sakura berdirilah Kuil Agung tempat meletakkan ketujuh Relic Bioma."
            }
        },
        new VillagerProfile
        {
            speaker = "Ayu", role = "Penjual Roti & Bekal",
            lines = new[]
            {
                "Pagi yang cerah di Desa Eldara! Sebelum berpetualang, pastikan tasmu penuh bekal makanan dan ramuan.",
                "Kalau hujan turun, jangan khawatir—para warga dan hewan ternak tetap aman di sekitar desa."
            }
        },
        new VillagerProfile
        {
            speaker = "Raka Kecil", role = "Kurir Pesan Desa",
            lines = new[]
            {
                "Kak Ki Wira! Kata orang-orang di Rawa ada monster Slime hijau kenyal yang bisa membelah diri kalau dipukul!",
                "Suatu hari aku ingin jadi petualang pemberani seperti Kakak!"
            }
        }
    };

    private static readonly VillagerProfile SoleVillageChief = new VillagerProfile
    {
        speaker = "Ki Ageng Wiradarma",
        role = "Kepala Desa Eldara",
        lines = new[]
        {
            "Selamat datang di Desa Eldara, Ki Wira. Aku Ki Ageng Wiradarma, Kepala Desa yang menjaga tanah warisan ini.",
            "Ancaman Goblin kian nyata—serbuan besar mereka diperkirakan tiba pada Hari ke-8. Persiapkan dirimu bersama Golem Penjaga Desa!",
            "Untuk membuka Portal Rawa, kalahkan Raja Goblin di Biome Goblin. Lalu satukan 7 Relic Bioma di Kuil Agung utara Hutan Sakura!"
        }
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => TryRunInSampleScene();

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && (scene.name == "SampleScene" || scene.name == "MainWorld"))
            TryRunInSampleScene();
    }

    private static void TryRunInSampleScene()
    {
        string sc = SceneManager.GetActiveScene().name;
        if (sc != "SampleScene" && sc != "MainWorld") return;
        if (GameObject.Find("[EldaraVillageNpcDialogueUpgrader]") != null) return;
        var go = new GameObject("[EldaraVillageNpcDialogueUpgrader]");
        go.AddComponent<EldaraVillageNpcDialogueUpgrader>();
    }

    private void Start()
    {
        StartCoroutine(NormalizeAllVillageNpcsRoutine());
    }

    private System.Collections.IEnumerator NormalizeAllVillageNpcsRoutine()
    {
        yield return null;
        yield return null;

        var allNpcs = FindObjectsByType<NpcDialogue>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (allNpcs == null || allNpcs.Length == 0) yield break;

        // 1. Pilih SATU Kepala Desa resmi (prioritaskan Ki Ageng Wiradarma di dekat sumur Alun-Alun)
        NpcDialogue officialChief = null;
        for (int i = 0; i < allNpcs.Length; i++)
        {
            var n = allNpcs[i];
            if (n == null) continue;
            string goName = n.gameObject.name.ToLowerInvariant();
            string spk = (n.dialogue != null && n.dialogue.lines != null && n.dialogue.lines.Length > 0)
                ? (n.dialogue.lines[0].speaker ?? "").ToLowerInvariant() : "";
            if (goName.Contains("leader") || goName.Contains("wiradarma") || spk.Contains("wiradarma") || spk.Contains("pemimpin desa"))
            {
                officialChief = n;
                break;
            }
        }
        if (officialChief == null)
        {
            for (int i = 0; i < allNpcs.Length; i++)
            {
                var n = allNpcs[i];
                if (n == null) continue;
                if (n.gameObject.name.ToLowerInvariant().Contains("kepaladesa"))
                {
                    officialChief = n;
                    break;
                }
            }
        }

        // 2. Tetapkan peran & dialog unik ke setiap penduduk desa (tidak ada satu pun peran ganda/menimpa!)
        var usedPoolIndices = new HashSet<int>();
        int nextFallbackIdx = 0;
        int updated = 0;

        for (int i = 0; i < allNpcs.Length; i++)
        {
            var npc = allNpcs[i];
            if (npc == null) continue;
            // Jangan ubah NPC desa bioma lain yang jauh di luar Desa Eldara (> 115m dari pusat Alun-Alun)
            if (new Vector2(npc.transform.position.x, npc.transform.position.z).magnitude > 115f)
                continue;

            VillagerProfile prof;
            if (npc == officialChief)
            {
                prof = SoleVillageChief;
            }
            else
            {
                int preferred = MatchPreferredProfileIndex(npc.gameObject.name, npc.dialogue);
                if (preferred >= 0 && !usedPoolIndices.Contains(preferred))
                {
                    usedPoolIndices.Add(preferred);
                    prof = UniqueRolePool[preferred];
                }
                else
                {
                    while (nextFallbackIdx < UniqueRolePool.Length && usedPoolIndices.Contains(nextFallbackIdx))
                        nextFallbackIdx++;

                    if (nextFallbackIdx < UniqueRolePool.Length)
                    {
                        usedPoolIndices.Add(nextFallbackIdx);
                        prof = UniqueRolePool[nextFallbackIdx];
                        nextFallbackIdx++;
                    }
                    else
                    {
                        prof = new VillagerProfile
                        {
                            speaker = $"Warga Eldara #{i + 1}",
                            role = "Penduduk Desa",
                            lines = new[]
                            {
                                "Salam hangat, Ki Wira! Semoga perjalananmu menjelajahi bioma Eldara berjalan lancar.",
                                "Jangan lupa kembali ke desa saat malam bila butuh beristirahat di dekat lentera jalan yang aman."
                            }
                        };
                    }
                }
            }

            ApplyProfileToNpc(npc, prof);
            updated++;
        }

        Debug.Log($"[EldaraVillageNpcDialogue] Unified {updated} village NPCs with unique non-overlapping roles & updated dialogues.");
    }

    private static int MatchPreferredProfileIndex(string goName, DialogueData existing)
    {
        string s = (goName ?? "").ToLowerInvariant();
        if (existing != null && existing.lines != null && existing.lines.Length > 0 && !string.IsNullOrEmpty(existing.lines[0].speaker))
            s += " " + existing.lines[0].speaker.ToLowerInvariant();

        if (s.Contains("lurah") || s.Contains("kepaladesa")) return 0; // Sekretaris Balai Desa (bukan Kepala Desa ganda!)
        if (s.Contains("saudagar") || s.Contains("merchant")) return 1;
        if (s.Contains("darto") || s.Contains("petani") || s.Contains("farmer")) return 2;
        if (s.Contains("lilis") || s.Contains("gandum")) return 3;
        if (s.Contains("pandaibesi") || s.Contains("blacksmith")) return 4;
        if (s.Contains("guntur") || s.Contains("asisten")) return 5;
        if (s.Contains("dukun") || s.Contains("wizard")) return 6;
        if (s.Contains("jamu") || s.Contains("warti") || s.Contains("herbal")) return 7;
        if (s.Contains("penenun") || s.Contains("woman")) return 8;
        if (s.Contains("rahmat") || s.Contains("penebang") || s.Contains("woodcutter")) return 9;
        if (s.Contains("rina") || s.Contains("tukang")) return 10;
        if (s.Contains("raka") && s.Contains("nelayan")) return 11;
        if (s.Contains("nelayan") || s.Contains("fisherman") || s.Contains("sari")) return 12;
        if (s.Contains("pemburu") || s.Contains("jaka") || s.Contains("hunter")) return 13;
        if (s.Contains("bram") || s.Contains("tambang") || s.Contains("miner")) return 14;
        if (s.Contains("nadia")) return 15;
        if (s.Contains("damar") || s.Contains("rempah")) return 16;
        if (s.Contains("wulan") || s.Contains("beri")) return 17;
        if (s.Contains("ayu")) return 18;
        if (s.Contains("pemuda") || s.Contains("anak") || s.Contains("raka")) return 19;
        return -1;
    }

    private static void ApplyProfileToNpc(NpcDialogue npc, VillagerProfile prof)
    {
        var data = ScriptableObject.CreateInstance<DialogueData>();
        data.lines = new DialogueData.Line[prof.lines.Length];
        string fullSpeaker = $"{prof.speaker} ({prof.role})";
        for (int i = 0; i < prof.lines.Length; i++)
        {
            data.lines[i] = new DialogueData.Line
            {
                speaker = fullSpeaker,
                text = prof.lines[i]
            };
        }
        npc.dialogue = data;
        npc.prompt = $"Tekan E — Bicara dengan {prof.speaker} ({prof.role})";
    }
}
