using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Komponen rumah hunian penduduk Desa Eldara:
/// - Menyimpan titik teras depan (PorchEntryPos), ambang pintu (DoorThresholdPos), dan ruang dalam (GetInteriorRestPos)
///   agar seluruh penduduk desa (NpcMover) dapat berjalan masuk rumah saat malam &amp; keluar lagi saat pagi!
/// - Otomatis menyalakan cahaya jendela &amp; lampu dalam rumah dengan hangat saat malam hari.
/// </summary>
public class VillageHouseHome : MonoBehaviour
{
    public static readonly List<VillageHouseHome> AllHomes = new List<VillageHouseHome>();

    public string houseTitle = "Rumah Warga";
    public Vector3 PorchEntryPos { get; private set; }
    public Vector3 DoorThresholdPos { get; private set; }
    public float FloorY { get; private set; }
    public int MaxOccupants = 3;

    private readonly List<NpcMover> occupants = new List<NpcMover>();
    private Renderer[] windowRenderers;
    private Light interiorLight;
    private Light porchLight;
    private Material windowNightMat;
    private Material windowDayMat;
    private bool lastNightState = false;
    private float nextLightCheck;

    public int OccupantCount
    {
        get
        {
            for (int i = occupants.Count - 1; i >= 0; i--)
                if (occupants[i] == null) occupants.RemoveAt(i);
            return occupants.Count;
        }
    }

    public void ConfigureHome(string title, Vector3 porchWorld, Vector3 doorWorld, float floorY,
                              Renderer[] windows, Light intLight, Light pLight, Material dayWinMat, Material nightWinMat)
    {
        houseTitle = title;
        PorchEntryPos = porchWorld;
        DoorThresholdPos = doorWorld;
        FloorY = floorY;
        windowRenderers = windows;
        interiorLight = intLight;
        porchLight = pLight;
        windowDayMat = dayWinMat;
        windowNightMat = nightWinMat;
        ApplyDayNightLighting(force: true);
    }

    public bool TryClaimSlot(NpcMover villager, out int slotIndex)
    {
        slotIndex = occupants.IndexOf(villager);
        if (slotIndex >= 0) return true;
        if (OccupantCount >= MaxOccupants) return false;
        occupants.Add(villager);
        slotIndex = occupants.Count - 1;
        return true;
    }

    public Vector3 GetInteriorRestPos(int slotIndex)
    {
        // Posisi ruang dalam rumah (sedikit menyebar kiri/tengah/kanan agar warga tidak saling bertumpuk di dalam rumah)
        float lateral = slotIndex == 0 ? -1.15f : (slotIndex == 1 ? 1.15f : 0f);
        float depth = slotIndex == 2 ? -0.95f : -0.35f;
        Vector3 local = new Vector3(lateral, 0f, depth);
        Vector3 world = transform.TransformPoint(local);
        world.y = FloorY;
        return world;
    }

    public static VillageHouseHome ClaimNearestHome(NpcMover villager, out int slotIndex)
    {
        slotIndex = 0;
        if (villager == null || AllHomes.Count == 0) return null;

        VillageHouseHome best = null;
        float bestDistSq = float.MaxValue;
        Vector3 pos = villager.transform.position;

        // 1. Cari rumah terdekat yang masih punya slot kosong
        for (int i = 0; i < AllHomes.Count; i++)
        {
            var h = AllHomes[i];
            if (h == null || !h.gameObject.activeInHierarchy) continue;
            if (h.OccupantCount >= h.MaxOccupants) continue;
            float dSq = (h.PorchEntryPos - pos).sqrMagnitude;
            if (dSq < bestDistSq) { bestDistSq = dSq; best = h; }
        }

        // 2. Jika semua rumah penuh, tetap izinkan masuk rumah terdekat
        if (best == null)
        {
            for (int i = 0; i < AllHomes.Count; i++)
            {
                var h = AllHomes[i];
                if (h == null || !h.gameObject.activeInHierarchy) continue;
                float dSq = (h.PorchEntryPos - pos).sqrMagnitude;
                if (dSq < bestDistSq) { bestDistSq = dSq; best = h; }
            }
        }

        if (best != null)
        {
            if (!best.TryClaimSlot(villager, out slotIndex))
                slotIndex = Random.Range(0, 3);
        }
        return best;
    }

    private void OnEnable()
    {
        if (!AllHomes.Contains(this)) AllHomes.Add(this);
    }

    private void OnDisable()
    {
        AllHomes.Remove(this);
    }

    private void Update()
    {
        if (Time.time < nextLightCheck) return;
        nextLightCheck = Time.time + 1.2f;
        ApplyDayNightLighting(force: false);
    }

    private void ApplyDayNightLighting(bool force)
    {
        bool isNight = DayNightCycle.Instance != null &&
                       (DayNightCycle.Instance.Hour >= 17.75f || DayNightCycle.Instance.Hour < 6.0f);
        if (!force && isNight == lastNightState) return;
        lastNightState = isNight;

        if (windowRenderers != null)
        {
            Material m = isNight ? windowNightMat : windowDayMat;
            for (int i = 0; i < windowRenderers.Length; i++)
                if (windowRenderers[i] != null && m != null)
                    windowRenderers[i].sharedMaterial = m;
        }
        if (interiorLight != null) interiorLight.intensity = isNight ? 2.8f : 0.45f;
        if (porchLight != null)    porchLight.intensity    = isNight ? 3.2f : 0.25f;
    }
}

/// <summary>
/// Upgrader Runtime Rumah Desa Eldara HD &amp; Tata Letak Rapi Anti-Tumpang Tindih:
/// - Mengganti rumah lama di SampleScene dengan desain rumah kayu-batu half-timbered HD
///   (fondasi batu kokoh, dinding plester bertekstur, balok kayu jati, jendela bercahaya malam,
///    atap genteng terakota/slate bertingkat, cerobong asap, teras &amp; pintu terbuka yang bisa dimasuki warga!).
/// - Menata ulang seluruh rumah dengan jarak minimum >= 19m agar 100% rapi, sejajar jalan, dan tidak tumpang tindih.
/// </summary>
public class EldaraVillageHouseHDUpgrader : MonoBehaviour
{
    public const string RootName = "--- ELDARA VILLAGE HOUSES HD ---";

    private struct HouseLayoutSpec
    {
        public string legacyName;
        public string yardName;
        public string title;
        public Vector2 posXZ;
        public float yawDeg;
        public int roofPalette; // 0=Terracotta, 1=ForestSlate, 2=WarmCedar, 3=RoyalIndigo
        public float scale;
    }

    private static readonly HouseLayoutSpec[] MasterLayout =
    {
        // Poros Utara (Pemerintahan & Adat — jarak minimum > 28m!)
        new HouseLayoutSpec { legacyName = "Bld_TownHall",            yardName = "",                  title = "Balai Desa Agung",       posXZ = new Vector2(  0f,  44f), yawDeg =  180f, roofPalette = 3, scale = 1.24f },
        new HouseLayoutSpec { legacyName = "House_KepalaDesa_Gadang", yardName = "Yard_Gadang",       title = "Rumah Kepala Desa",      posXZ = new Vector2(-28f,  34f), yawDeg =  145f, roofPalette = 3, scale = 1.12f },
        new HouseLayoutSpec { legacyName = "Pavilion_Joglo",          yardName = "Yard_Joglo",        title = "Pendopo Joglo Eldara",   posXZ = new Vector2( 28f,  34f), yawDeg = -145f, roofPalette = 2, scale = 1.12f },

        // Poros Barat (Pertanian & Lembah — jarak antar rumah >= 20m!)
        new HouseLayoutSpec { legacyName = "House_Petani_Panggung",   yardName = "Yard_Petani",       title = "Rumah Petani Eldara",    posXZ = new Vector2(-34f,  15f), yawDeg =  180f, roofPalette = 1, scale = 1.00f },
        new HouseLayoutSpec { legacyName = "House_WargaBarat_Chalet", yardName = "Yard_ChaletBarat",  title = "Rumah Warga Barat",      posXZ = new Vector2(-34f, -17f), yawDeg =    0f, roofPalette = 0, scale = 1.00f },

        // Poros Timur (Pandai Besi & Saudagar — sejajar rapi utara-selatan Jalan Timur, jarak >= 19m!)
        new HouseLayoutSpec { legacyName = "House_PandaiBesi",        yardName = "Yard_PandaiBesi",   title = "Bengkel Pandai Besi",    posXZ = new Vector2( 34f,  15f), yawDeg =  180f, roofPalette = 0, scale = 1.04f },
        new HouseLayoutSpec { legacyName = "Storage_PandaiBesi",      yardName = "Yard_StorageTimur", title = "Rumah Pengrajin Timur",  posXZ = new Vector2( 53f,  15f), yawDeg =  180f, roofPalette = 2, scale = 0.98f },
        new HouseLayoutSpec { legacyName = "House_WargaTimur_Cabin",  yardName = "Yard_CabinTimur",   title = "Rumah Pengrajin Kayu",   posXZ = new Vector2( 34f, -15f), yawDeg =    0f, roofPalette = 1, scale = 1.00f },
        new HouseLayoutSpec { legacyName = "Villa_Modern",            yardName = "",                  title = "Villa Saudagar Eldara",  posXZ = new Vector2( 53f, -15f), yawDeg =    0f, roofPalette = 0, scale = 1.06f },

        // Poros Selatan (Pemukiman & Gerbang Selatan — mengapit jalan selatan rapi, jarak >= 19m!)
        new HouseLayoutSpec { legacyName = "House_AFrame_Singgah",    yardName = "Yard_AFrame",       title = "Penginapan Pengelana",   posXZ = new Vector2(-18f, -32f), yawDeg =   90f, roofPalette = 2, scale = 1.00f },
        new HouseLayoutSpec { legacyName = "House_Dukun_Minka",       yardName = "",                  title = "Rumah Tabib Desa",       posXZ = new Vector2( 18f, -32f), yawDeg =  -90f, roofPalette = 1, scale = 1.00f },
        new HouseLayoutSpec { legacyName = "House_Gerbang_Kiri",      yardName = "Yard_GerbangKiri",  title = "Rumah Penjaga Barat",    posXZ = new Vector2(-18f, -51f), yawDeg =   90f, roofPalette = 0, scale = 0.96f },
        new HouseLayoutSpec { legacyName = "House_Gerbang_Kanan",     yardName = "Yard_GerbangKanan", title = "Rumah Penjaga Timur",    posXZ = new Vector2( 18f, -51f), yawDeg =  -90f, roofPalette = 0, scale = 0.96f }
    };

    private static Material matStone, matPlaster, matWoodDark, matWoodWarm, matDoorWood, matFloorWood;
    private static Material matWinDay, matWinNight, matLanternGlow, matFlowerRed, matFlowerGold, matLeafBox, matChimney;
    private static Material[] matRoofs;
    private static bool sMatsBuilt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        TrySpawnInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && (scene.name == "SampleScene" || scene.name == "MainWorld"))
            TrySpawnInActiveScene();
    }

    private static void TrySpawnInActiveScene()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene != "SampleScene" && scene != "MainWorld") return;
        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            // Jika sudah dibangun di Edit Mode lewat Setup Prototype Scene, tidak perlu bangun ulang!
            if (existing.transform.childCount >= MasterLayout.Length) return;
            Destroy(existing);
        }
        var go = new GameObject(RootName);
        go.AddComponent<EldaraVillageHouseHDUpgrader>();
    }

    /// <summary>Dipanggil langsung oleh SceneSetupTool (Edit Mode) agar rumah HD &amp; tata letak rapi langsung terlihat di Scene View!</summary>
    public static void BuildAllNowInEditor()
    {
        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing);
            else DestroyImmediate(existing);
        }
        var go = new GameObject(RootName);
        var comp = go.AddComponent<EldaraVillageHouseHDUpgrader>();
        comp.BuildAllVillageHousesImmediate();
    }

    private void Start()
    {
        if (!Application.isPlaying) return;
        // Selalu bangun ulang tekstur & rumah HD bersih saat Play Mode dimulai (karena tekstur prosedural tidak tersimpan di disk)
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
        StartCoroutine(BuildAllVillageHousesRoutine());
    }

    private System.Collections.IEnumerator BuildAllVillageHousesRoutine()
    {
        yield return null;
        BuildAllVillageHousesImmediate();
    }

    public void BuildAllVillageHousesImmediate()
    {
        EnsureMaterials();

        // 1. Bersihkan seluruh rumah & yard lama Desa Eldara agar tidak ada satupun bangunan tumpang tindih
        var legacySet = new HashSet<string>();
        for (int i = 0; i < MasterLayout.Length; i++)
        {
            legacySet.Add(MasterLayout[i].legacyName);
            if (!string.IsNullOrEmpty(MasterLayout[i].yardName))
                legacySet.Add(MasterLayout[i].yardName);
        }

        var allTr = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTr.Length; i++)
        {
            var t = allTr[i];
            if (t == null || t.IsChildOf(transform)) continue;
            if (legacySet.Contains(t.name))
            {
                if (Application.isPlaying) Destroy(t.gameObject);
                else DestroyImmediate(t.gameObject);
            }
        }

        // 2. Bangun 13 Rumah Desa Eldara HD dengan tata letak rapi dan jarak aman >= 19m
        for (int i = 0; i < MasterLayout.Length; i++)
        {
            BuildHDVillageHouse(MasterLayout[i]);
        }

        Debug.Log($"[EldaraVillageHouseHD] Built {MasterLayout.Length} HD Village Houses with non-overlapping layout & walkable interiors.");
    }

    private void BuildHDVillageHouse(HouseLayoutSpec spec)
    {
        float gy = SampleVillageGroundY(spec.posXZ.x, spec.posXZ.y);
        var root = new GameObject(spec.legacyName);
        root.transform.SetParent(transform, false);
        root.transform.position = new Vector3(spec.posXZ.x, gy, spec.posXZ.y);
        root.transform.rotation = Quaternion.Euler(0f, spec.yawDeg, 0f);
        root.transform.localScale = Vector3.one * spec.scale;

        float w = 7.6f; // lebar X
        float d = 6.2f; // panjang Z (depan di +Z!)
        float h = 3.5f; // tinggi dinding
        float floorY = 0.42f;
        Material roofM = matRoofs[Mathf.Clamp(spec.roofPalette, 0, matRoofs.Length - 1)];

        // 1. Fondasi batu belah dalam (-2.0m anti-melayang) + pelataran teras batu
        Box(root.transform, "Foundation", new Vector3(0f, -0.78f, 0f), new Vector3(w + 0.5f, 2.40f, d + 0.5f), Quaternion.identity, matStone, true);
        Box(root.transform, "Floor_Wood", new Vector3(0f, floorY - 0.08f, 0f), new Vector3(w - 0.25f, 0.16f, d - 0.25f), Quaternion.identity, matFloorWood, true);

        // Teras depan & 2 anak tangga batu di depan pintu (+Z)
        Box(root.transform, "Porch_Deck",  new Vector3(0f, floorY - 0.14f, d * 0.5f + 0.85f), new Vector3(3.4f, 0.28f, 1.55f), Quaternion.identity, matStone, true);
        Box(root.transform, "Porch_Step1", new Vector3(0f, 0.10f,          d * 0.5f + 1.80f), new Vector3(2.8f, 0.20f, 0.55f), Quaternion.identity, matStone, true);

        // 2. Dinding Plester Bertekstur dengan Pintu Terbuka (1.7m lebar agar warga bisa masuk & keluar dengan mulus!)
        float wallY = floorY + h * 0.5f;
        Box(root.transform, "Wall_Back",  new Vector3(0f, wallY, -d * 0.5f + 0.16f), new Vector3(w, h, 0.32f), Quaternion.identity, matPlaster, true);
        Box(root.transform, "Wall_Left",  new Vector3(-w * 0.5f + 0.16f, wallY, 0f), new Vector3(0.32f, h, d), Quaternion.identity, matPlaster, true);
        Box(root.transform, "Wall_Right", new Vector3( w * 0.5f - 0.16f, wallY, 0f), new Vector3(0.32f, h, d), Quaternion.identity, matPlaster, true);

        // Dinding depan terpisah kiri & kanan (celah pintu tengah 1.70m terbuka penuh!)
        float doorHalfW = 0.88f;
        float sideW = (w * 0.5f) - doorHalfW;
        Box(root.transform, "Wall_FrontL", new Vector3(-(doorHalfW + sideW * 0.5f), wallY, d * 0.5f - 0.16f), new Vector3(sideW, h, 0.32f), Quaternion.identity, matPlaster, true);
        Box(root.transform, "Wall_FrontR", new Vector3( (doorHalfW + sideW * 0.5f), wallY, d * 0.5f - 0.16f), new Vector3(sideW, h, 0.32f), Quaternion.identity, matPlaster, true);
        // Ambang atas pintu (tinggi bukaan pintu 2.45m!)
        Box(root.transform, "Wall_DoorHeader", new Vector3(0f, floorY + 2.98f, d * 0.5f - 0.16f), new Vector3(doorHalfW * 2f + 0.1f, 1.04f, 0.34f), Quaternion.identity, matPlaster, true);

        // Kusen Pintu Kayu Jati + Daun Pintu Terbuka Rapi ke Dalam + Kanopi Teras
        Box(root.transform, "DoorFrame_L", new Vector3(-doorHalfW, floorY + 1.24f, d * 0.5f - 0.08f), new Vector3(0.18f, 2.48f, 0.40f), Quaternion.identity, matWoodDark, false);
        Box(root.transform, "DoorFrame_R", new Vector3( doorHalfW, floorY + 1.24f, d * 0.5f - 0.08f), new Vector3(0.18f, 2.48f, 0.40f), Quaternion.identity, matWoodDark, false);
        Box(root.transform, "DoorFrame_T", new Vector3(0f, floorY + 2.48f, d * 0.5f - 0.08f), new Vector3(doorHalfW * 2f + 0.28f, 0.22f, 0.44f), Quaternion.identity, matWoodDark, false);
        // Daun pintu kayu jati terbuka ke samping dalam (tidak menghalangi warga masuk!)
        Box(root.transform, "DoorLeaf_Open", new Vector3(-doorHalfW + 0.18f, floorY + 1.18f, d * 0.5f - 0.72f), new Vector3(0.10f, 2.34f, 1.18f), Quaternion.Euler(0f, 8f, 0f), matDoorWood, false);

        // Tiang & Kanopi Teras Depan
        Box(root.transform, "PorchPost_L", new Vector3(-1.45f, floorY + 1.38f, d * 0.5f + 1.35f), new Vector3(0.20f, 2.76f, 0.20f), Quaternion.identity, matWoodDark, true);
        Box(root.transform, "PorchPost_R", new Vector3( 1.45f, floorY + 1.38f, d * 0.5f + 1.35f), new Vector3(0.20f, 2.76f, 0.20f), Quaternion.identity, matWoodDark, true);
        Box(root.transform, "PorchAwning", new Vector3(0f, floorY + 2.86f, d * 0.5f + 0.85f), new Vector3(3.6f, 0.16f, 1.95f), Quaternion.Euler(14f, 0f, 0f), roofM, false);

        // 3. Rangka Kayu Half-Timbered (Tiang Sudut, Balok Tengah, & Sabuk Bawah)
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Box(root.transform, $"TimberCorner_{sx}_{sz}",
                    new Vector3(sx * (w * 0.5f + 0.02f), wallY, sz * (d * 0.5f + 0.02f)),
                    new Vector3(0.30f, h + 0.12f, 0.30f), Quaternion.identity, matWoodDark, false);
            }
        }
        // Balok sabuk horizontal atas & tengah
        Box(root.transform, "Beam_TopF", new Vector3(0f, floorY + h - 0.06f,  d * 0.5f + 0.04f), new Vector3(w + 0.30f, 0.24f, 0.22f), Quaternion.identity, matWoodDark, false);
        Box(root.transform, "Beam_TopB", new Vector3(0f, floorY + h - 0.06f, -d * 0.5f - 0.04f), new Vector3(w + 0.30f, 0.24f, 0.22f), Quaternion.identity, matWoodDark, false);
        Box(root.transform, "Beam_TopL", new Vector3(-w * 0.5f - 0.04f, floorY + h - 0.06f, 0f), new Vector3(0.22f, 0.24f, d + 0.30f), Quaternion.identity, matWoodDark, false);
        Box(root.transform, "Beam_TopR", new Vector3( w * 0.5f + 0.04f, floorY + h - 0.06f, 0f), new Vector3(0.22f, 0.24f, d + 0.30f), Quaternion.identity, matWoodDark, false);

        // 4. Jendela Kaca Bercahaya + Daun Jendela Kayu + Kotak Bunga Depan
        var winList = new List<Renderer>(6);
        AddWindowWithShutters(root.transform, new Vector3(-2.35f, floorY + 1.85f,  d * 0.5f + 0.04f), 0f, winList, withFlowerBox: true);
        AddWindowWithShutters(root.transform, new Vector3( 2.35f, floorY + 1.85f,  d * 0.5f + 0.04f), 0f, winList, withFlowerBox: true);
        AddWindowWithShutters(root.transform, new Vector3(-w * 0.5f - 0.04f, floorY + 1.85f, 0f), -90f, winList, withFlowerBox: false);
        AddWindowWithShutters(root.transform, new Vector3( w * 0.5f + 0.04f, floorY + 1.85f, 0f),  90f, winList, withFlowerBox: false);
        AddWindowWithShutters(root.transform, new Vector3(0f, floorY + 1.85f, -d * 0.5f - 0.04f), 180f, winList, withFlowerBox: false);

        // 5. Atap Pelana Genteng HD Bertingkat + Balok Bubungan + Cerobong Asap Batu
        float roofBaseY = floorY + h;
        // Dinding segitiga gable depan & belakang (disusun bertingkat rapi)
        for (int tier = 0; tier < 4; tier++)
        {
            float frac = tier / 4f;
            float tw = Mathf.Lerp(w - 0.2f, 1.3f, frac);
            float ty = roofBaseY + 0.28f + tier * 0.52f;
            Box(root.transform, $"GableF_{tier}", new Vector3(0f, ty,  d * 0.5f - 0.16f), new Vector3(tw, 0.56f, 0.28f), Quaternion.identity, matPlaster, false);
            Box(root.transform, $"GableB_{tier}", new Vector3(0f, ty, -d * 0.5f + 0.16f), new Vector3(tw, 0.56f, 0.28f), Quaternion.identity, matPlaster, false);
        }
        // Bidang atap miring kiri & kanan dengan overstek lebar
        Box(root.transform, "Roof_SlopeL", new Vector3(-2.32f, roofBaseY + 1.15f, 0f), new Vector3(5.45f, 0.30f, d + 1.55f), Quaternion.Euler(0f, 0f,  31f), roofM, true);
        Box(root.transform, "Roof_SlopeR", new Vector3( 2.32f, roofBaseY + 1.15f, 0f), new Vector3(5.45f, 0.30f, d + 1.55f), Quaternion.Euler(0f, 0f, -31f), roofM, true);
        // Balok bubungan kayu di puncak atap
        Box(root.transform, "Roof_Ridge",  new Vector3(0f, roofBaseY + 2.46f, 0f), new Vector3(0.46f, 0.40f, d + 1.85f), Quaternion.identity, matWoodDark, false);
        // Cerobong asap batu di sisi kanan-belakang atap
        Box(root.transform, "Chimney_Shaft", new Vector3(2.15f, roofBaseY + 1.95f, -1.35f), new Vector3(0.86f, 2.55f, 0.86f), Quaternion.identity, matChimney, false);
        Box(root.transform, "Chimney_Cap",   new Vector3(2.15f, roofBaseY + 3.25f, -1.35f), new Vector3(1.06f, 0.22f, 1.06f), Quaternion.identity, matStone, false);

        // 6. Perabot Interior Sederhana (Meja Kayu, Tempat Tidur Hangat, & Lampu Gantung)
        Box(root.transform, "Interior_Table", new Vector3(-2.25f, floorY + 0.42f, -1.55f), new Vector3(1.35f, 0.84f, 0.95f), Quaternion.identity, matWoodWarm, false);
        Box(root.transform, "Interior_Bed",   new Vector3( 2.15f, floorY + 0.30f, -1.45f), new Vector3(1.35f, 0.56f, 2.10f), Quaternion.identity, roofM, false);
        Box(root.transform, "Interior_Pillow",new Vector3( 2.15f, floorY + 0.62f, -2.15f), new Vector3(1.05f, 0.20f, 0.52f), Quaternion.identity, matPlaster, false);

        // Lentera Teras Depan + Lampu Interior
        var porchLamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        porchLamp.name = "PorchLantern";
        porchLamp.transform.SetParent(root.transform, false);
        porchLamp.transform.localPosition = new Vector3(1.12f, floorY + 2.38f, d * 0.5f + 0.95f);
        porchLamp.transform.localScale = new Vector3(0.24f, 0.30f, 0.24f);
        SafeDestroy(porchLamp.GetComponent<Collider>());
        porchLamp.GetComponent<Renderer>().sharedMaterial = matLanternGlow;

        var pLightGo = new GameObject("PorchLight");
        pLightGo.transform.SetParent(root.transform, false);
        pLightGo.transform.localPosition = new Vector3(0f, floorY + 2.35f, d * 0.5f + 1.25f);
        var pLight = pLightGo.AddComponent<Light>();
        pLight.type = LightType.Point; pLight.color = new Color(1f, 0.78f, 0.42f); pLight.range = 11f; pLight.intensity = 2.4f; pLight.shadows = LightShadows.None;

        var iLightGo = new GameObject("InteriorLight");
        iLightGo.transform.SetParent(root.transform, false);
        iLightGo.transform.localPosition = new Vector3(0f, floorY + 2.65f, 0f);
        var iLight = iLightGo.AddComponent<Light>();
        iLight.type = LightType.Point; iLight.color = new Color(1f, 0.72f, 0.35f); iLight.range = 9f; iLight.intensity = 1.6f; iLight.shadows = LightShadows.None;

        // 7. Daftarkan VillageHouseHome agar penduduk desa bisa masuk ke rumah ini saat malam!
        var home = root.AddComponent<VillageHouseHome>();
        Vector3 porchWorld = root.transform.TransformPoint(new Vector3(0f, 0f, d * 0.5f + 2.55f));
        porchWorld.y = SampleVillageGroundY(porchWorld.x, porchWorld.z);
        Vector3 doorWorld = root.transform.TransformPoint(new Vector3(0f, floorY, d * 0.5f + 0.15f));
        home.ConfigureHome(spec.title, porchWorld, doorWorld, gy + floorY * spec.scale,
            winList.ToArray(), iLight, pLight, matWinDay, matWinNight);
    }

    private void AddWindowWithShutters(Transform parent, Vector3 localPos, float yawDeg, List<Renderer> winList, bool withFlowerBox)
    {
        var grp = new GameObject("WindowGroup").transform;
        grp.SetParent(parent, false);
        grp.localPosition = localPos;
        grp.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        // Bingkai kayu & kaca jendela
        Box(grp, "WinFrame", Vector3.zero, new Vector3(1.18f, 1.18f, 0.14f), Quaternion.identity, matWoodDark, false);
        var glass = Box(grp, "WinGlass", new Vector3(0f, 0f, 0.05f), new Vector3(0.94f, 0.94f, 0.08f), Quaternion.identity, matWinDay, false);
        winList.Add(glass.GetComponent<Renderer>());
        // Teralis silang jendela
        Box(grp, "MullionV", new Vector3(0f, 0f, 0.08f), new Vector3(0.08f, 0.96f, 0.08f), Quaternion.identity, matWoodDark, false);
        Box(grp, "MullionH", new Vector3(0f, 0f, 0.08f), new Vector3(0.96f, 0.08f, 0.08f), Quaternion.identity, matWoodDark, false);
        // Daun jendela kayu terbuka di kiri & kanan
        Box(grp, "ShutterL", new Vector3(-0.74f, 0f, 0.06f), new Vector3(0.32f, 1.12f, 0.08f), Quaternion.identity, matWoodWarm, false);
        Box(grp, "ShutterR", new Vector3( 0.74f, 0f, 0.06f), new Vector3(0.32f, 1.12f, 0.08f), Quaternion.identity, matWoodWarm, false);

        if (withFlowerBox)
        {
            Box(grp, "FlowerBox",  new Vector3(0f, -0.72f, 0.22f), new Vector3(1.32f, 0.26f, 0.34f), Quaternion.identity, matWoodDark, false);
            Box(grp, "FlowerLeaf", new Vector3(0f, -0.54f, 0.22f), new Vector3(1.18f, 0.16f, 0.26f), Quaternion.identity, matLeafBox, false);
            Box(grp, "FlowerA",    new Vector3(-0.34f, -0.44f, 0.24f), new Vector3(0.18f, 0.16f, 0.18f), Quaternion.identity, matFlowerRed, false);
            Box(grp, "FlowerB",    new Vector3( 0.02f, -0.42f, 0.22f), new Vector3(0.18f, 0.18f, 0.18f), Quaternion.identity, matFlowerGold, false);
            Box(grp, "FlowerC",    new Vector3( 0.36f, -0.44f, 0.24f), new Vector3(0.18f, 0.16f, 0.18f), Quaternion.identity, matFlowerRed, false);
        }
    }

    private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool keepCollider)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = scale;
        if (!keepCollider) SafeDestroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.On;
        r.receiveShadows = true;
        return g;
    }

    private static void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    private static float SampleVillageGroundY(float wx, float wz)
    {
        var hits = Physics.RaycastAll(new Vector3(wx, 40f, wz), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            string n = c.name.ToLowerInvariant();
            if (c is TerrainCollider || n.Contains("terrain") || n.Contains("chunk") || n.Contains("ground"))
                if (hits[i].point.y > best) best = hits[i].point.y;
        }
        if (best > float.NegativeInfinity) return best;
        return EldaraGoblinRaidDirector.SampleSafeGroundY(wx, wz);
    }

    private static void EnsureMaterials()
    {
        if (sMatsBuilt && matStone != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        matStone       = MakeMat(sh, "M_HouseStone_HD",   Color.white, 0.22f, 0f, null, MakeStoneTex(256));
        matPlaster     = MakeMat(sh, "M_HousePlaster_HD", Color.white, 0.14f, 0f, null, MakePlasterTex(256));
        matWoodDark    = MakeMat(sh, "M_HouseWoodDark",   Color.white, 0.24f, 0f, null, MakeWoodTex(256, new Color(0.24f, 0.15f, 0.09f), new Color(0.16f, 0.10f, 0.06f)));
        matWoodWarm    = MakeMat(sh, "M_HouseWoodWarm",   Color.white, 0.26f, 0f, null, MakeWoodTex(256, new Color(0.46f, 0.28f, 0.14f), new Color(0.32f, 0.19f, 0.09f)));
        matDoorWood    = MakeMat(sh, "M_HouseDoorWood",   Color.white, 0.28f, 0f, null, MakeWoodTex(128, new Color(0.36f, 0.20f, 0.10f), new Color(0.22f, 0.12f, 0.06f)));
        matFloorWood   = MakeMat(sh, "M_HouseFloorWood",  Color.white, 0.22f, 0f, null, MakeWoodTex(128, new Color(0.50f, 0.34f, 0.19f), new Color(0.38f, 0.24f, 0.12f)));
        matChimney     = MakeMat(sh, "M_HouseChimney",    new Color(0.52f, 0.48f, 0.44f), 0.18f, 0f, null, MakeStoneTex(128));
        matWinDay      = MakeMat(sh, "M_HouseWinDay",     new Color(0.52f, 0.74f, 0.88f), 0.82f, 0.1f, new Color(0.18f, 0.24f, 0.30f));
        matWinNight    = MakeMat(sh, "M_HouseWinNight",   new Color(1.00f, 0.84f, 0.42f), 0.75f, 0f,   new Color(1.00f, 0.74f, 0.28f) * 2.4f);
        matLanternGlow = MakeMat(sh, "M_HouseLantern",    new Color(1.00f, 0.88f, 0.46f), 0.8f,  0f,   new Color(1.00f, 0.78f, 0.30f) * 3.0f);
        matFlowerRed   = MakeMat(sh, "M_HouseFlowerRed",  new Color(0.92f, 0.24f, 0.28f), 0.2f, 0f);
        matFlowerGold  = MakeMat(sh, "M_HouseFlowerGold", new Color(0.98f, 0.78f, 0.18f), 0.2f, 0f);
        matLeafBox     = MakeMat(sh, "M_HouseLeafBox",    new Color(0.22f, 0.56f, 0.18f), 0.2f, 0f);

        matRoofs = new[]
        {
            MakeMat(sh, "M_Roof_Terracotta", Color.white, 0.24f, 0f, null, MakeRoofTileTex(256, new Color(0.68f, 0.26f, 0.16f), new Color(0.46f, 0.16f, 0.10f))),
            MakeMat(sh, "M_Roof_Slate",      Color.white, 0.28f, 0f, null, MakeRoofTileTex(256, new Color(0.22f, 0.38f, 0.32f), new Color(0.13f, 0.24f, 0.20f))),
            MakeMat(sh, "M_Roof_Cedar",      Color.white, 0.22f, 0f, null, MakeRoofTileTex(256, new Color(0.56f, 0.36f, 0.18f), new Color(0.36f, 0.22f, 0.10f))),
            MakeMat(sh, "M_Roof_Royal",      Color.white, 0.32f, 0f, null, MakeRoofTileTex(256, new Color(0.24f, 0.28f, 0.48f), new Color(0.14f, 0.16f, 0.32f)))
        };

        sMatsBuilt = true;
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Color? emission = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = name, enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    private static Texture2D MakeStoneTex(int s)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            int row = Mathf.FloorToInt(v * 6f);
            float uOff = (row % 2 == 0) ? 0f : 0.5f;
            float gx = (u * 4f + uOff) % 1f;
            float gy = (v * 6f) % 1f;
            bool mortar = gx < 0.06f || gy < 0.08f;
            float n = Mathf.PerlinNoise(u * 18f + 1.2f, v * 18f + 3.4f);
            Color c = mortar ? new Color(0.32f, 0.31f, 0.29f) : Color.Lerp(new Color(0.46f, 0.45f, 0.42f), new Color(0.62f, 0.60f, 0.56f), n);
            px[y * s + x] = c;
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }

    private static Texture2D MakePlasterTex(int s)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            float n = Mathf.PerlinNoise(u * 12f + 2.1f, v * 12f + 4.3f) * 0.7f + Mathf.PerlinNoise(u * 34f, v * 34f) * 0.3f;
            px[y * s + x] = Color.Lerp(new Color(0.84f, 0.80f, 0.72f), new Color(0.95f, 0.92f, 0.85f), n);
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }

    private static Texture2D MakeWoodTex(int s, Color hi, Color lo)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            float grain = Mathf.PerlinNoise(u * 6f + 1.5f, v * 36f + 2.8f);
            px[y * s + x] = Color.Lerp(lo, hi, grain);
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }

    private static Texture2D MakeRoofTileTex(int s, Color hi, Color lo)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            int row = Mathf.FloorToInt(v * 10f);
            float tx = (u * 8f + (row % 2) * 0.5f) % 1f;
            float ty = (v * 10f) % 1f;
            float shade = Mathf.Lerp(0.74f, 1.08f, ty) * (tx < 0.08f ? 0.72f : 1f);
            float n = Mathf.PerlinNoise(u * 20f, v * 20f);
            px[y * s + x] = Color.Lerp(lo, hi, n) * shade;
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }
}
