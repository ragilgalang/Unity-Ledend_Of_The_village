using System.Collections;
using UnityEngine;

/// <summary>
/// Segel Batu Kuno di tengah lantai Desert Temple yang menutup lubang tangga ke Ruang Bawah Tanah.
/// Terbuka otomatis setelah pemain mengambil 3 Relik Asli (Cahaya Emas Murni) di sekeliling ruang dalam kuil.
/// </summary>
public class DesertTempleShaftSeal : Interactable
{
    public const int RequiredTrueRelics = 3;

    [SerializeField] private Transform sealDiscRoot;
    [SerializeField] private Collider sealCollider;
    [SerializeField] private Renderer[] gemRenderers;
    [SerializeField] private Light sealLight;

    private bool isOpened;
    private bool isAnimatingOpen;
    private static AudioClip sealOpenClip;

    private void Awake()
    {
        EnsureTerrainShaftCutoutAtRuntime();
    }

    private void Start()
    {
        EnsureTerrainShaftCutoutAtRuntime();
        SetupBasementRelicAndGuardians();

        isOpened = IsSealOpened();
        if (isOpened)
        {
            ApplyOpenedImmediate();
        }
        else
        {
            RefreshVisualAndPrompt();
        }
    }

    private void SetupBasementRelicAndGuardians()
    {
        Transform templeRoot = transform.parent;
        if (templeRoot == null) return;
        Transform basement = templeRoot.Find("Temple_Basement");
        if (basement == null) return;
        Transform relicTf = basement.Find("Basement_Relic");
        if (relicTf == null) return;

        var basementRelic = relicTf.GetComponent<DesertTempleBasementRelic>();
        if (basementRelic == null)
            basementRelic = relicTf.gameObject.AddComponent<DesertTempleBasementRelic>();
        basementRelic.InitializeFromBasement(basement);
    }

    /// <summary>
    /// Pengaman runtime: memastikan lubang poros tangga spiral Desert Temple pada chunk terrain
    /// selalu bersih tanpa tertutup permukaan pasir — termasuk bila chunk terkena Static Batching
    /// atau mesh terrain terbangun ulang oleh tool lain.
    /// </summary>
    private void EnsureTerrainShaftCutoutAtRuntime()
    {
        var terrainRoot = GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName);
        if (terrainRoot == null) return;

        float worldX = transform.position.x;
        float worldZ = transform.position.z;
        float chunkSpan = Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize * 2f / Eldara.SmoothMinecraftWorldGenerator.ChunksPerAxis;
        int baseCx = Mathf.Clamp(Mathf.FloorToInt((worldX + Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize) / chunkSpan), 0, Eldara.SmoothMinecraftWorldGenerator.ChunksPerAxis - 1);
        int baseCz = Mathf.Clamp(Mathf.FloorToInt((worldZ + Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize) / chunkSpan), 0, Eldara.SmoothMinecraftWorldGenerator.ChunksPerAxis - 1);

        const float cutRadius = 7.4f;
        const float cutRadiusSqr = cutRadius * cutRadius;

        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = baseCx + dx;
                int cz = baseCz + dz;
                if (cx < 0 || cx >= Eldara.SmoothMinecraftWorldGenerator.ChunksPerAxis ||
                    cz < 0 || cz >= Eldara.SmoothMinecraftWorldGenerator.ChunksPerAxis)
                    continue;

                Transform chunk = terrainRoot.transform.Find($"TerrainChunk_{cx}_{cz}");
                if (chunk == null) continue;

                var filter = chunk.GetComponent<MeshFilter>();
                var mr = chunk.GetComponent<MeshRenderer>();
                var col = chunk.GetComponent<MeshCollider>();

                // Prioritaskan col.sharedMesh karena MeshCollider TIDAK pernah diganti oleh Static Batching Unity
                // (sedangkan filter.sharedMesh pada objek Static Batching menjadi Combined Mesh non-readable).
                Mesh srcMesh = null;
                if (col != null && col.sharedMesh != null && col.sharedMesh.isReadable)
                    srcMesh = col.sharedMesh;
                else if (filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                    srcMesh = filter.sharedMesh;

                if (srcMesh == null) continue;

                Vector3[] vertices = srcMesh.vertices;
                Vector3 localOpening = chunk.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
                Vector2 openXZ = new Vector2(localOpening.x, localOpening.z);

                bool needsCut = false;
                for (int sub = 0; sub < srcMesh.subMeshCount && !needsCut; sub++)
                {
                    int[] tris = srcMesh.GetTriangles(sub);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = vertices[tris[i]];
                        Vector3 b = vertices[tris[i + 1]];
                        Vector3 c = vertices[tris[i + 2]];
                        Vector2 va = new Vector2(a.x, a.z);
                        Vector2 vb = new Vector2(b.x, b.z);
                        Vector2 vc = new Vector2(c.x, c.z);
                        Vector2 centroid = (va + vb + vc) / 3f;
                        if ((centroid - openXZ).sqrMagnitude < cutRadiusSqr ||
                            (va - openXZ).sqrMagnitude < cutRadiusSqr ||
                            (vb - openXZ).sqrMagnitude < cutRadiusSqr ||
                            (vc - openXZ).sqrMagnitude < cutRadiusSqr)
                        {
                            needsCut = true;
                            break;
                        }
                    }
                }

                if (!needsCut) continue;

                Mesh runtimeCut = Instantiate(srcMesh);
                runtimeCut.name = srcMesh.name + "_RuntimeShaftCut";
                var kept = new System.Collections.Generic.List<int>();
                for (int sub = 0; sub < runtimeCut.subMeshCount; sub++)
                {
                    int[] tris = runtimeCut.GetTriangles(sub);
                    kept.Clear();
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = vertices[tris[i]];
                        Vector3 b = vertices[tris[i + 1]];
                        Vector3 c = vertices[tris[i + 2]];
                        Vector2 va = new Vector2(a.x, a.z);
                        Vector2 vb = new Vector2(b.x, b.z);
                        Vector2 vc = new Vector2(c.x, c.z);
                        Vector2 centroid = (va + vb + vc) / 3f;
                        if ((centroid - openXZ).sqrMagnitude < cutRadiusSqr ||
                            (va - openXZ).sqrMagnitude < cutRadiusSqr ||
                            (vb - openXZ).sqrMagnitude < cutRadiusSqr ||
                            (vc - openXZ).sqrMagnitude < cutRadiusSqr)
                        {
                            continue;
                        }
                        kept.Add(tris[i]);
                        kept.Add(tris[i + 1]);
                        kept.Add(tris[i + 2]);
                    }
                    runtimeCut.SetTriangles(kept, sub, false);
                }
                runtimeCut.RecalculateBounds();

                // 1. Perbarui collider agar pemain bisa berjalan mulus melewati lubang poros tangga
                if (col != null)
                {
                    col.sharedMesh = null;
                    col.sharedMesh = runtimeCut;
                }

                // 2. Perbarui visual: bila chunk terkena Static Batching, matikan MeshRenderer lama &
                // tampilkan visual potongan pada child non-static agar lapisan pasir benar-benar hilang!
                if (mr != null && mr.isPartOfStaticBatch)
                {
                    mr.enabled = false;
                    Transform visChild = chunk.Find("RuntimeShaftCutVisual");
                    GameObject visGo = visChild != null ? visChild.gameObject : new GameObject("RuntimeShaftCutVisual");
                    visGo.transform.SetParent(chunk, false);
                    visGo.transform.localPosition = Vector3.zero;
                    visGo.transform.localRotation = Quaternion.identity;
                    visGo.transform.localScale = Vector3.one;

                    var vMf = visGo.GetComponent<MeshFilter>();
                    if (vMf == null) vMf = visGo.AddComponent<MeshFilter>();
                    vMf.sharedMesh = runtimeCut;

                    var vMr = visGo.GetComponent<MeshRenderer>();
                    if (vMr == null) vMr = visGo.AddComponent<MeshRenderer>();
                    vMr.sharedMaterials = mr.sharedMaterials;
                    vMr.shadowCastingMode = mr.shadowCastingMode;
                    vMr.receiveShadows = mr.receiveShadows;
                }
                else if (filter != null)
                {
                    filter.sharedMesh = runtimeCut;
                }
            }
        }
    }

    public override void Interact(PlayerController player)
    {
        if (isOpened) return;

        int found = DesertTempleRelicShrine.CountTrueRelicsCollected();
        if (found >= RequiredTrueRelics)
        {
            UnlockAndOpenSeal();
            return;
        }

        InventoryUI.ShowToast(
            $"<color=#FFD166>Segel Kuil Gurun Terkunci ({found}/{RequiredTrueRelics} Relik Asli).</color> " +
            "Petunjuk: Ambil hanya 3 Relik bercahaya <color=#FFE066>Emas Murni</color> di sekeliling kuil! Relik yang salah akan memanggil musuh!");
    }

    public void OnTrueRelicProgressChanged()
    {
        int found = DesertTempleRelicShrine.CountTrueRelicsCollected();
        RefreshVisualAndPrompt();

        if (!isOpened && !isAnimatingOpen && found >= RequiredTrueRelics)
        {
            UnlockAndOpenSeal();
        }
    }

    public void UnlockAndOpenSeal()
    {
        if (isOpened || isAnimatingOpen) return;
        isOpened = true;
        isAnimatingOpen = true;
        SetSealOpened(true);
        StartCoroutine(OpenSealRoutine());
    }

    private IEnumerator OpenSealRoutine()
    {
        Vector3 fxOrigin = transform.position + Vector3.up * 0.4f;
        EldaraGameplayFx.SpawnBurst(fxOrigin,
            new Color(1.00f, 0.84f, 0.24f), new Color(0.35f, 0.96f, 0.72f), 36, 5.2f, 0.14f, 1.0f);
        AudioSource.PlayClipAtPoint(GetOrCreateSealOpenClip(), fxOrigin, 0.88f);

        InventoryUI.ShowToast(
            "<color=#68FF8A>★ SEGEL KUIL GURUN TERBUKA (3/3 Relik Asli)!</color> Lubang tangga menuju Ruang Bawah Tanah kini terbuka!");

        if (sealCollider != null) sealCollider.enabled = false;
        var rootBox = GetComponent<Collider>();
        if (rootBox != null) rootBox.enabled = false;

        Vector3 startPos = sealDiscRoot != null ? sealDiscRoot.localPosition : Vector3.zero;
        Vector3 startScale = sealDiscRoot != null ? sealDiscRoot.localScale : Vector3.one;
        float elapsed = 0f;
        const float dur = 1.65f;

        while (elapsed < dur)
        {
            float t = elapsed / dur;
            float smooth = t * t * (3f - 2f * t);
            if (sealDiscRoot != null)
            {
                sealDiscRoot.localPosition = startPos + Vector3.down * (smooth * 2.2f);
                sealDiscRoot.Rotate(0f, 110f * Time.deltaTime, 0f, Space.Self);
                sealDiscRoot.localScale = Vector3.Lerp(startScale, new Vector3(0.15f, startScale.y, 0.15f), smooth);
            }
            if (sealLight != null)
                sealLight.intensity = Mathf.Lerp(4.2f, 0f, smooth);
            elapsed += Time.deltaTime;
            yield return null;
        }

        ApplyOpenedImmediate();
        isAnimatingOpen = false;
    }

    private void ApplyOpenedImmediate()
    {
        if (sealCollider != null) sealCollider.enabled = false;
        var rootBox = GetComponent<Collider>();
        if (rootBox != null) rootBox.enabled = false;
        if (sealDiscRoot != null) sealDiscRoot.gameObject.SetActive(false);
        if (sealLight != null) sealLight.enabled = false;
        prompt = "";
    }

    public void RefreshVisualAndPrompt()
    {
        int found = DesertTempleRelicShrine.CountTrueRelicsCollected();
        prompt = $"[E] Periksa Segel Ruang Bawah Tanah ({found}/{RequiredTrueRelics} Relik Asli)";

        if (gemRenderers != null)
        {
            for (int i = 0; i < gemRenderers.Length; i++)
            {
                if (gemRenderers[i] == null) continue;
                bool lit = i < found;
                var m = gemRenderers[i].material;
                Color c = lit ? new Color(0.28f, 1.00f, 0.65f) : new Color(0.32f, 0.22f, 0.14f);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (lit)
                {
                    m.EnableKeyword("_EMISSION");
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 2.4f);
                }
            }
        }
    }

    public void BuildSealVisuals(Material sandstoneDark, Material sandstoneLight, Material goldMat, Material runeMat)
    {
        prompt = $"[E] Periksa Segel Ruang Bawah Tanah (0/{RequiredTrueRelics} Relik Asli)";

        var discRoot = new GameObject("Seal_Disc_Root");
        discRoot.transform.SetParent(transform, false);
        sealDiscRoot = discRoot.transform;

        // Penutup batu bundar solid di mulut lubang shaft (radius 5.45m -> scale 10.9m)
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Seal_Stone_Disc";
        disc.transform.SetParent(sealDiscRoot, false);
        disc.transform.localPosition = new Vector3(0f, -0.18f, 0f);
        disc.transform.localScale = new Vector3(10.85f, 0.26f, 10.85f);
        disc.GetComponent<Renderer>().sharedMaterial = sandstoneDark;
        var capCol = disc.GetComponent<Collider>();
        if (capCol != null)
        {
            if (Application.isPlaying) Destroy(capCol);
            else DestroyImmediate(capCol);
        }
        var mc = disc.AddComponent<MeshCollider>();
        mc.convex = false;
        sealCollider = mc;

        // Cincin ukiran emas di atas segel
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * Mathf.PI * 2f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = "Seal_Rune_Ring_" + i;
            seg.transform.SetParent(sealDiscRoot, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * 3.6f, 0.10f, Mathf.Sin(a) * 3.6f);
            seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = new Vector3(0.45f, 0.08f, 1.85f);
            seg.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? goldMat : sandstoneLight;
            var c = seg.GetComponent<Collider>();
            if (c != null) { if (Application.isPlaying) Destroy(c); else DestroyImmediate(c); }
        }

        // 3 Permata Indikator Progres Relik Asli (0/3 .. 3/3)
        gemRenderers = new Renderer[RequiredTrueRelics];
        for (int g = 0; g < RequiredTrueRelics; g++)
        {
            float a = g / (float)RequiredTrueRelics * Mathf.PI * 2f - Mathf.PI * 0.5f;
            var gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            gem.name = "Seal_Gem_" + g;
            gem.transform.SetParent(sealDiscRoot, false);
            gem.transform.localPosition = new Vector3(Mathf.Cos(a) * 1.9f, 0.24f, Mathf.Sin(a) * 1.9f);
            gem.transform.localScale = new Vector3(0.68f, 0.42f, 0.68f);
            var r = gem.GetComponent<Renderer>();
            r.sharedMaterial = runeMat;
            gemRenderers[g] = r;
            var c = gem.GetComponent<Collider>();
            if (c != null) { if (Application.isPlaying) Destroy(c); else DestroyImmediate(c); }
        }

        // Collider interaksi [E] pada segel
        var box = gameObject.GetComponent<BoxCollider>();
        if (box == null) box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.35f, 0f);
        box.size = new Vector3(7.5f, 1.0f, 7.5f);
        box.isTrigger = true;

        var lg = new GameObject("Seal_Glow_Light");
        lg.transform.SetParent(sealDiscRoot, false);
        lg.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        sealLight = lg.AddComponent<Light>();
        sealLight.type = LightType.Point;
        sealLight.range = 12f;
        sealLight.intensity = 2.8f;
        sealLight.color = new Color(1.0f, 0.68f, 0.22f);
        sealLight.shadows = LightShadows.None;
    }

    private static string GetSealKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id
            : "default";
        return $"Eldara_DesertShaftSealOpened_{wid}";
    }

    public static bool IsSealOpened() => PlayerPrefs.GetInt(GetSealKey(), 0) == 1;

    private static void SetSealOpened(bool opened)
    {
        PlayerPrefs.SetInt(GetSealKey(), opened ? 1 : 0);
        PlayerPrefs.Save();
    }

    private static AudioClip GetOrCreateSealOpenClip()
    {
        if (sealOpenClip != null) return sealOpenClip;
        const int sr = 22050;
        float dur = 1.65f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        var rng = new System.Random(7701);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.92f + white * 0.08f;
            float rumble = (lp * 0.9f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(78f, 42f, u) * t) * 0.45f) * Mathf.Sin(Mathf.Min(1f, u / 0.12f) * Mathf.PI * 0.5f) * (1f - u * 0.7f);
            float chime = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * Mathf.Exp(-u * 2.5f) * 0.28f;
            buf[i] = Mathf.Clamp((rumble + chime) * 0.78f, -0.95f, 0.95f);
        }
        sealOpenClip = AudioClip.Create("Eldara_DesertSealOpen", n, 1, sr, false);
        sealOpenClip.SetData(buf, 0);
        return sealOpenClip;
    }
}

/// <summary>
/// Monumen & Altar Misi Relik Kuno di dalam Desert Temple (8 altar mengelilingi ruang dalam kuil).
/// - 3 Altar adalah Relik Asli (Cahaya Emas Murni): mengambil ketiganya membuka segel ruang bawah tanah di tengah kuil!
/// - 5 Altar adalah Relik Palsu / Terkutuk: jika salah mengambil, kutukan bangkit dan memunculkan hostile mob penyerang!
/// </summary>
public class DesertTempleRelicShrine : Interactable
{
    public const int TotalTempleRelics = 8;

    public int shrineIndex = 0;
    public string relicName = "Relik Kuno Gurun";
    public bool isTrueRelic = false;
    public Color crystalColor = new Color(1.00f, 0.72f, 0.22f);

    [SerializeField] private Transform crystalPivot;
    [SerializeField] private Transform outerRingPivot;
    [SerializeField] private Transform innerRingPivot;
    [SerializeField] private Light shrineLight;
    [SerializeField] private Renderer[] crystalRenderers;

    private bool collected;
    private float trapCooldown;
    private float animPhase;
    private Vector3 crystalBaseLocalPos;
    private static AudioClip chimeClip;
    private static AudioClip trapClip;
    private static AudioClip completeClip;
    private static int sessionTrueMask = -1;
    private static string sessionMaskWorldKey;

    private static readonly Color PureGoldColor = new Color(1.00f, 0.78f, 0.16f);
    private static readonly Color[] DecoyColors =
    {
        new Color(0.24f, 0.88f, 0.96f), // Cyan
        new Color(0.84f, 0.36f, 1.00f), // Ungu
        new Color(0.28f, 0.92f, 0.68f), // Zamrud
        new Color(0.32f, 0.76f, 1.00f), // Biru
        new Color(0.94f, 0.36f, 0.82f)  // Magenta
    };

    private void Start()
    {
        animPhase = shrineIndex * 0.85f;
        if (crystalPivot != null)
            crystalBaseLocalPos = crystalPivot.localPosition;

        int mask = GetOrGenerateTrueRelicMask();
        isTrueRelic = (mask & (1 << Mathf.Clamp(shrineIndex, 0, TotalTempleRelics - 1))) != 0;
        crystalColor = isTrueRelic ? PureGoldColor : DecoyColors[Mathf.Abs(shrineIndex) % DecoyColors.Length];
        ApplyCrystalColorToRenderers(crystalColor);

        collected = isTrueRelic && IsTrueRelicCollected(shrineIndex);
        ApplyVisualState();
        RefreshPrompt();
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        animPhase += dt;
        if (trapCooldown > 0f) trapCooldown = Mathf.Max(0f, trapCooldown - dt);

        if (!collected)
        {
            if (crystalPivot != null)
            {
                crystalPivot.localPosition = crystalBaseLocalPos + Vector3.up * (Mathf.Sin(animPhase * 2.2f) * 0.14f);
                crystalPivot.Rotate(0f, 52f * dt, 0f, Space.Self);
            }
            if (outerRingPivot != null)
                outerRingPivot.Rotate(24f * dt, 40f * dt, 12f * dt, Space.Self);
            if (innerRingPivot != null)
                innerRingPivot.Rotate(-32f * dt, -55f * dt, 18f * dt, Space.Self);
        }
        else
        {
            if (outerRingPivot != null)
                outerRingPivot.Rotate(0f, 12f * dt, 0f, Space.Self);
        }
    }

    public override void Interact(PlayerController player)
    {
        int trueFound = CountTrueRelicsCollected();

        if (!isTrueRelic)
        {
            TriggerWrongRelicTrap(player);
            return;
        }

        if (collected)
        {
            InventoryUI.ShowToast($"<color=#9AE6FF>{relicName}</color> sudah diaktifkan ({trueFound}/{DesertTempleShaftSeal.RequiredTrueRelics} Relik Asli).");
            return;
        }

        collected = true;
        SetTrueRelicCollected(shrineIndex, true);
        trueFound = CountTrueRelicsCollected();

        ApplyVisualState();
        RefreshAllShrinePrompts();

        Vector3 fxPos = crystalPivot != null ? crystalPivot.position : (transform.position + Vector3.up * 2.1f);
        EldaraGameplayFx.SpawnBurst(fxPos, crystalColor, new Color(0.98f, 0.92f, 0.52f), 22, 3.6f, 0.09f, 0.65f);

        if (Inventory.Instance != null)
            Inventory.Instance.Add("relic_shard", 1, showToast: false);
        HotbarHUD.AddExperience(40f);

        var seal = FindFirstObjectByType<DesertTempleShaftSeal>();
        if (seal != null) seal.OnTrueRelicProgressChanged();

        if (trueFound >= DesertTempleShaftSeal.RequiredTrueRelics)
        {
            PlayClip(GetOrCreateCompleteClip(), 0.78f);
            if (Inventory.Instance != null)
            {
                Inventory.Instance.Add("gold_ingot", 3, showToast: false);
                Inventory.Instance.Add("relic_shard", 2, showToast: false);
            }
            HotbarHUD.AddExperience(150f);
            EldaraGameplayFx.SpawnBurst(fxPos + Vector3.up * 0.4f,
                new Color(1.00f, 0.86f, 0.25f), new Color(0.32f, 0.96f, 0.72f), 32, 4.8f, 0.12f, 0.9f);
        }
        else
        {
            PlayClip(GetOrCreateChimeClip(), 0.70f);
            InventoryUI.ShowToast(
                $"<color=#FFD166>Relik Asli Ditemukan ({trueFound}/{DesertTempleShaftSeal.RequiredTrueRelics}):</color> {relicName}! (+1 Serpihan Relik, +40 XP)");
        }
    }

    private void TriggerWrongRelicTrap(PlayerController player)
    {
        if (trapCooldown > 0f)
        {
            InventoryUI.ShowToast("<color=#FF6B6B>Altar ini terkutuk!</color> Cari Relik Asli bercahaya Emas Murni untuk membuka segel tengah.");
            return;
        }
        trapCooldown = 8.0f;

        Vector3 fxPos = crystalPivot != null ? crystalPivot.position : (transform.position + Vector3.up * 2.2f);
        EldaraGameplayFx.SpawnBurst(fxPos,
            new Color(0.95f, 0.16f, 0.16f), new Color(0.55f, 0.10f, 0.75f), 26, 4.2f, 0.11f, 0.75f);
        PlayClip(GetOrCreateTrapClip(), 0.82f);

        if (EldaraWorldStore.IsPeacefulMode)
        {
            InventoryUI.ShowToast("<color=#FF8866>⚠ Salah Relik!</color> Altar ini palsu (Mode Damai: penjaga terkutuk tidak muncul).");
            return;
        }

        // Munculkan 3 Hostile Mob penjaga terkutuk di sekitar pemain di dalam ruang utama kuil!
        Transform templeRoot = transform.parent;
        Vector3 hallCenter = templeRoot != null
            ? templeRoot.TransformPoint(new Vector3(0f, 6.65f, 0.8f))
            : transform.position;
        Vector3 playerPos = player != null ? player.transform.position : transform.position;

        DesertHuskRole[] roles = { DesertHuskRole.Guardian, DesertHuskRole.Stalker, DesertHuskRole.Guardian };
        string[] names = { "Zombie Gurun Terkutuk", "Pengintai Zombie Gurun", "Algojo Zombie Gurun" };

        for (int i = 0; i < roles.Length; i++)
        {
            float ang = (shrineIndex * 45f + (i - 1) * 32f) * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Sin(ang) * 8.6f, 0f, Mathf.Cos(ang) * 8.6f);
            Vector3 sp = new Vector3(hallCenter.x + offset.x, hallCenter.y + 0.08f, hallCenter.z + offset.z);
            Vector3 toP = playerPos - sp;
            toP.y = 0f;
            float yaw = toP.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toP).eulerAngles.y : 0f;

            var mob = DesertHuskAI.SpawnSingle(roles[i], sp, yaw, null, names[i]);
            if (mob != null)
            {
                mob.detectRadius = 24f;
                mob.maxChaseDistanceFromPlayer = 26f;
                mob.leashRadius = 28f;
                EldaraGameplayFx.SpawnBurst(sp + Vector3.up * 0.9f,
                    new Color(0.95f, 0.72f, 0.20f), new Color(0.45f, 0.30f, 0.12f), 14, 2.8f, 0.09f, 0.5f);
            }
        }

        InventoryUI.ShowToast(
            $"<color=#FF4D4D>⚠ SALAH MENGAMBIL RELIK ({relicName})!</color> Kutukan kuil bangkit — Zombie Gurun menyerang!");
    }

    private void ApplyCrystalColorToRenderers(Color col)
    {
        void TintRenderer(Renderer r)
        {
            if (r == null) return;
            var m = r.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 2.2f);
        }

        if (crystalRenderers != null)
        {
            for (int i = 0; i < crystalRenderers.Length; i++)
                TintRenderer(crystalRenderers[i]);
        }
        if (innerRingPivot != null)
        {
            var innerRends = innerRingPivot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < innerRends.Length; i++)
                TintRenderer(innerRends[i]);
        }
    }

    private static int GetOrGenerateTrueRelicMask()
    {
        string worldPrefix = GetWorldKeyPrefix();
        if (sessionTrueMask > 0 && sessionMaskWorldKey == worldPrefix)
            return sessionTrueMask;

        string maskKey = worldPrefix + "RandomMask";
        bool hasProgress = DesertTempleShaftSeal.IsSealOpened() || CountTrueRelicsCollected() > 0;
        int savedMask = PlayerPrefs.GetInt(maskKey, 0);

        if (hasProgress && CountBits(savedMask) == DesertTempleShaftSeal.RequiredTrueRelics)
        {
            sessionTrueMask = savedMask;
            sessionMaskWorldKey = worldPrefix;
            return sessionTrueMask;
        }

        // Acak 3 posisi altar Relik Asli dari 8 altar yang mengelilingi dalam Kuil Gurun
        int[] pool = { 0, 1, 2, 3, 4, 5, 6, 7 };
        var rng = new System.Random(System.Environment.TickCount ^ System.Guid.NewGuid().GetHashCode());
        for (int i = pool.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            int tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }

        int mask = 0;
        for (int k = 0; k < DesertTempleShaftSeal.RequiredTrueRelics; k++)
            mask |= (1 << pool[k]);

        PlayerPrefs.SetInt(maskKey, mask);
        PlayerPrefs.Save();
        sessionTrueMask = mask;
        sessionMaskWorldKey = worldPrefix;
        return sessionTrueMask;
    }

    private static int CountBits(int mask)
    {
        int c = 0;
        for (int i = 0; i < TotalTempleRelics; i++)
            if ((mask & (1 << i)) != 0) c++;
        return c;
    }

    private void ApplyVisualState()
    {
        if (crystalPivot != null)
            crystalPivot.gameObject.SetActive(!collected);
        if (innerRingPivot != null)
            innerRingPivot.gameObject.SetActive(!collected);
        if (shrineLight != null)
        {
            shrineLight.intensity = collected ? 1.1f : 2.6f;
            shrineLight.color = collected ? new Color(0.35f, 0.95f, 0.68f) : crystalColor;
        }
    }

    private void RefreshPrompt()
    {
        int found = CountTrueRelicsCollected();
        prompt = collected
            ? $"{relicName} (Relik Asli Aktif • {found}/{DesertTempleShaftSeal.RequiredTrueRelics})"
            : $"[E] Ambil {relicName} (Segel {found}/{DesertTempleShaftSeal.RequiredTrueRelics})";
    }

    private static void RefreshAllShrinePrompts()
    {
        var all = FindObjectsByType<DesertTempleRelicShrine>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null) all[i].RefreshPrompt();
        }
    }

    private static string GetWorldKeyPrefix()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id
            : "default";
        return $"Eldara_DesertTrueRelic_{wid}_";
    }

    public static bool IsTrueRelicCollected(int idx)
    {
        return PlayerPrefs.GetInt(GetWorldKeyPrefix() + idx, 0) == 1;
    }

    private static void SetTrueRelicCollected(int idx, bool val)
    {
        PlayerPrefs.SetInt(GetWorldKeyPrefix() + idx, val ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static int CountTrueRelicsCollected()
    {
        int c = 0;
        for (int i = 0; i < TotalTempleRelics; i++)
        {
            if (IsTrueRelicCollected(i)) c++;
        }
        return c;
    }

    /// <summary>Dipanggil dari Editor tool untuk merakit visual lengkap monumen altar relik kuno.</summary>
    public void BuildShrineVisuals(int index, string title, bool trueRelic, Color glowColor,
        Material sandstone, Material sandstoneDark, Material sandstoneLight, Material goldMat, Material crystalMat, bool addPointLight)
    {
        shrineIndex = index;
        relicName = title;
        isTrueRelic = trueRelic;
        crystalColor = glowColor;
        prompt = $"[E] Ambil {relicName} (Segel 0/{DesertTempleShaftSeal.RequiredTrueRelics})";

        GameObject MakePart(string n, PrimitiveType type, Transform parent, Vector3 lp, Vector3 ls, Quaternion lr, Material mat, bool keepCol)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = n;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = lr;
            g.transform.localScale = ls;
            var r = g.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            var c = g.GetComponent<Collider>();
            if (c != null && !keepCol)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            return g;
        }

        // 1. Alas Bertingkat Batu Pasir & Emas
        MakePart("Pedestal_Plinth", PrimitiveType.Cube, transform,
            new Vector3(0f, 0.16f, 0f), new Vector3(2.10f, 0.32f, 2.10f), Quaternion.identity, sandstoneDark, true);
        MakePart("Pedestal_StepMid", PrimitiveType.Cube, transform,
            new Vector3(0f, 0.44f, 0f), new Vector3(1.62f, 0.28f, 1.62f), Quaternion.Euler(0f, 45f, 0f), sandstone, true);
        MakePart("Pedestal_GoldBaseRim", PrimitiveType.Cube, transform,
            new Vector3(0f, 0.60f, 0f), new Vector3(1.52f, 0.08f, 1.52f), Quaternion.identity, goldMat, false);

        // 2. Pilar Pedestal Berukir + 4 Tulang Emas Sudut
        MakePart("Pedestal_Pillar", PrimitiveType.Cube, transform,
            new Vector3(0f, 1.12f, 0f), new Vector3(0.92f, 1.02f, 0.92f), Quaternion.identity, sandstoneLight, true);
        for (int k = 0; k < 4; k++)
        {
            float a = k * 90f + 45f;
            float rad = a * Mathf.Deg2Rad;
            MakePart("Pedestal_Rib_" + k, PrimitiveType.Cube, transform,
                new Vector3(Mathf.Cos(rad) * 0.56f, 1.12f, Mathf.Sin(rad) * 0.56f),
                new Vector3(0.14f, 1.06f, 0.14f), Quaternion.Euler(0f, -a, 0f), goldMat, false);
        }

        // 3. Mangkuk Altar & 4 Cakar Emas Penyangga Relik
        MakePart("Pedestal_Cradle", PrimitiveType.Cube, transform,
            new Vector3(0f, 1.70f, 0f), new Vector3(1.24f, 0.16f, 1.24f), Quaternion.identity, sandstoneDark, true);
        MakePart("Pedestal_GoldCrown", PrimitiveType.Cube, transform,
            new Vector3(0f, 1.80f, 0f), new Vector3(1.10f, 0.08f, 1.10f), Quaternion.Euler(0f, 45f, 0f), goldMat, false);

        for (int k = 0; k < 4; k++)
        {
            float a = k * 90f;
            float rad = a * Mathf.Deg2Rad;
            MakePart("Pedestal_Prong_" + k, PrimitiveType.Cube, transform,
                new Vector3(Mathf.Cos(rad) * 0.56f, 2.02f, Mathf.Sin(rad) * 0.56f),
                new Vector3(0.11f, 0.44f, 0.11f),
                Quaternion.Euler(Mathf.Sin(rad) * -22f, 0f, Mathf.Cos(rad) * 22f), goldMat, false);
        }

        // 4. Kristal Relik Kuno Melayang (bentuk berlian/oktahedron berlapis)
        var cPivot = new GameObject("Relic_Crystal_Pivot");
        cPivot.transform.SetParent(transform, false);
        cPivot.transform.localPosition = new Vector3(0f, 2.48f, 0f);
        crystalPivot = cPivot.transform;

        var c1 = MakePart("Crystal_CoreA", PrimitiveType.Cube, crystalPivot,
            Vector3.zero, new Vector3(0.42f, 0.72f, 0.42f), Quaternion.Euler(35f, 45f, 35f), crystalMat, false);
        var c2 = MakePart("Crystal_CoreB", PrimitiveType.Cube, crystalPivot,
            Vector3.zero, new Vector3(0.38f, 0.78f, 0.38f), Quaternion.Euler(-35f, 0f, -35f), crystalMat, false);
        MakePart("Crystal_SpireTop", PrimitiveType.Cube, crystalPivot,
            new Vector3(0f, 0.40f, 0f), new Vector3(0.18f, 0.34f, 0.18f), Quaternion.Euler(0f, 45f, 0f), goldMat, false);
        MakePart("Crystal_SpireBot", PrimitiveType.Cube, crystalPivot,
            new Vector3(0f, -0.40f, 0f), new Vector3(0.18f, 0.34f, 0.18f), Quaternion.Euler(0f, 45f, 0f), goldMat, false);

        crystalRenderers = new[] { c1.GetComponent<Renderer>(), c2.GetComponent<Renderer>() };

        // 5. Dua Cincin Halo Berputar Mengelilingi Relik
        var oRing = new GameObject("Relic_OuterRing_Pivot");
        oRing.transform.SetParent(transform, false);
        oRing.transform.localPosition = new Vector3(0f, 2.48f, 0f);
        outerRingPivot = oRing.transform;
        for (int s = 0; s < 8; s++)
        {
            float a = s * 45f * Mathf.Deg2Rad;
            MakePart("OuterRing_Seg_" + s, PrimitiveType.Cube, outerRingPivot,
                new Vector3(Mathf.Cos(a) * 0.68f, 0f, Mathf.Sin(a) * 0.68f),
                new Vector3(0.08f, 0.06f, 0.32f), Quaternion.Euler(0f, -s * 45f, 0f), goldMat, false);
        }

        var iRing = new GameObject("Relic_InnerRing_Pivot");
        iRing.transform.SetParent(transform, false);
        iRing.transform.localPosition = new Vector3(0f, 2.48f, 0f);
        innerRingPivot = iRing.transform;
        for (int s = 0; s < 6; s++)
        {
            float a = s * 60f * Mathf.Deg2Rad;
            MakePart("InnerRing_Seg_" + s, PrimitiveType.Cube, innerRingPivot,
                new Vector3(Mathf.Cos(a) * 0.50f, 0f, Mathf.Sin(a) * 0.50f),
                new Vector3(0.06f, 0.05f, 0.28f), Quaternion.Euler(0f, -s * 60f, 0f), crystalMat, false);
        }

        var box = gameObject.GetComponent<BoxCollider>();
        if (box == null) box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1.55f, 0f);
        box.size = new Vector3(1.9f, 3.1f, 1.9f);
        box.isTrigger = false;

        if (addPointLight)
        {
            var lg = new GameObject("Shrine_GlowLight");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            shrineLight = lg.AddComponent<Light>();
            shrineLight.type = LightType.Point;
            shrineLight.range = 8.5f;
            shrineLight.intensity = 2.6f;
            shrineLight.color = glowColor;
            shrineLight.shadows = LightShadows.None;
        }
    }

    private void PlayClip(AudioClip clip, float vol)
    {
        if (clip == null) return;
        AudioSource.PlayClipAtPoint(clip, transform.position + Vector3.up * 2f, vol);
    }

    private static AudioClip GetOrCreateChimeClip()
    {
        if (chimeClip != null) return chimeClip;
        const int sr = 22050;
        float dur = 0.72f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float env = Mathf.Sin(Mathf.Min(1f, u / 0.06f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 4.2f);
            float tone = Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.45f
                       + Mathf.Sin(2f * Mathf.PI * 880.00f * t) * 0.35f
                       + Mathf.Sin(2f * Mathf.PI * 1174.66f * t) * 0.22f;
            buf[i] = Mathf.Clamp(tone * env * 0.75f, -0.95f, 0.95f);
        }
        chimeClip = AudioClip.Create("Eldara_RelicChime", n, 1, sr, false);
        chimeClip.SetData(buf, 0);
        return chimeClip;
    }

    private static AudioClip GetOrCreateTrapClip()
    {
        if (trapClip != null) return trapClip;
        const int sr = 22050;
        float dur = 0.95f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            float env = Mathf.Sin(Mathf.Min(1f, u / 0.05f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 2.8f);
            float freq = Mathf.Lerp(210f, 75f, u);
            float buzz = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f
                       + Mathf.Sin(2f * Mathf.PI * (freq * 1.41f) * t) * 0.35f;
            buf[i] = Mathf.Clamp(buzz * env * 0.85f, -0.95f, 0.95f);
        }
        trapClip = AudioClip.Create("Eldara_RelicTrapAlarm", n, 1, sr, false);
        trapClip.SetData(buf, 0);
        return trapClip;
    }

    private static AudioClip GetOrCreateCompleteClip()
    {
        if (completeClip != null) return completeClip;
        const int sr = 22050;
        float dur = 1.4f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            int idx = Mathf.Clamp(Mathf.FloorToInt(u * 4f), 0, 3);
            float lu = (u * 4f) - idx;
            float env = Mathf.Sin(Mathf.Min(1f, lu / 0.08f) * Mathf.PI * 0.5f) * Mathf.Exp(-lu * 2.1f);
            float freq = notes[idx];
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.3f;
            buf[i] = Mathf.Clamp(tone * env * 0.7f, -0.95f, 0.95f);
        }
        completeClip = AudioClip.Create("Eldara_RelicMissionComplete", n, 1, sr, false);
        completeClip.SetData(buf, 0);
        return completeClip;
    }
}

/// <summary>
/// Relic Desert utama di ruang bawah tanah Desert Temple (menggantikan bola oranye polos):
/// - Tampil sebagai artefak kristal matahari emas berputar dengan cincin giroskop &amp; cakar emas.
/// - Dijaga oleh 5 Hostile Mob penjaga bawah tanah (nonaktif di Mode Damai &amp; tidak menyerang di Mode Kreatif).
/// - Dapat diambil pemain dengan [E] untuk mendapatkan item "Relic Desert" + hadiah emas &amp; XP.
/// </summary>
public class DesertTempleBasementRelic : Interactable
{
    private Transform basementRoot;
    private Transform crystalPivot;
    private Transform outerRingPivot;
    private Transform innerRingPivot;
    private Light relicLight;
    private bool initialized;
    private bool collected;
    private bool guardiansSpawned;
    private float animPhase;
    private Vector3 crystalBaseLocalPos;
    private static AudioClip pickupClip;

    private static string GetCollectedKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id
            : "default";
        return $"Eldara_DesertBasementRelic_{wid}_Collected";
    }

    public static bool IsBasementRelicCollected() => PlayerPrefs.GetInt(GetCollectedKey(), 0) == 1;

    private static void SetBasementRelicCollected(bool value)
    {
        PlayerPrefs.SetInt(GetCollectedKey(), value ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void InitializeFromBasement(Transform basement)
    {
        if (initialized) return;
        initialized = true;
        basementRoot = basement;

        collected = IsBasementRelicCollected();

        // Nonaktifkan bola oranye polos lama & normalisasi skala agar model Relic Desert presisi
        var oldRenderer = GetComponent<MeshRenderer>();
        if (oldRenderer != null) oldRenderer.enabled = false;
        transform.localScale = Vector3.one;

        BuildRelicDesertVisuals();
        ApplyCollectedState();
        RefreshPrompt();

        if (!collected)
            SpawnBasementGuardians();
    }

    private void Update()
    {
        if (!Application.isPlaying || !initialized) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        animPhase += dt;
        if (!collected)
        {
            if (crystalPivot != null)
            {
                crystalPivot.localPosition = crystalBaseLocalPos + Vector3.up * (Mathf.Sin(animPhase * 2.1f) * 0.18f);
                crystalPivot.Rotate(0f, 48f * dt, 0f, Space.Self);
            }
            if (outerRingPivot != null)
                outerRingPivot.Rotate(20f * dt, 38f * dt, 10f * dt, Space.Self);
            if (innerRingPivot != null)
                innerRingPivot.Rotate(-28f * dt, -52f * dt, 16f * dt, Space.Self);
        }
        else if (outerRingPivot != null)
        {
            outerRingPivot.Rotate(0f, 10f * dt, 0f, Space.Self);
        }
    }

    public override void Interact(PlayerController player)
    {
        if (collected)
        {
            InventoryUI.ShowToast("<color=#FFD166>Relic Desert</color> di altar bawah tanah ini sudah kamu ambil.");
            return;
        }

        collected = true;
        SetBasementRelicCollected(true);
        ApplyCollectedState();
        RefreshPrompt();

        Vector3 fxPos = crystalPivot != null ? crystalPivot.position : transform.position;
        EldaraGameplayFx.SpawnBurst(fxPos,
            new Color(1.00f, 0.82f, 0.20f), new Color(1.00f, 0.96f, 0.65f), 40, 5.5f, 0.14f, 1.0f);
        AudioSource.PlayClipAtPoint(GetOrCreatePickupClip(), fxPos, 0.90f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("relic_desert", 1, showToast: false);
            Inventory.Instance.Add("gold_ingot", 5, showToast: false);
        }
        HotbarHUD.AddExperience(250f);

        InventoryUI.ShowToast(
            "<color=#FFD166>★ RELIC DESERT BERHASIL DIAMBIL!</color> (+1 Relic Desert, +5 Batangan Emas, +250 XP)");
    }

    private void BuildRelicDesertVisuals()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        var goldMat = new Material(lit) { name = "M_RelicDesert_Gold" };
        goldMat.SetColor("_BaseColor", new Color(0.95f, 0.74f, 0.20f));
        goldMat.color = new Color(0.95f, 0.74f, 0.20f);
        if (goldMat.HasProperty("_Metallic")) goldMat.SetFloat("_Metallic", 0.88f);
        if (goldMat.HasProperty("_Smoothness")) goldMat.SetFloat("_Smoothness", 0.82f);

        var sunCrystalMat = new Material(lit) { name = "M_RelicDesert_SunCrystal" };
        Color sunCol = new Color(1.00f, 0.76f, 0.14f);
        sunCrystalMat.SetColor("_BaseColor", sunCol);
        sunCrystalMat.color = sunCol;
        if (sunCrystalMat.HasProperty("_Smoothness")) sunCrystalMat.SetFloat("_Smoothness", 0.94f);
        sunCrystalMat.EnableKeyword("_EMISSION");
        if (sunCrystalMat.HasProperty("_EmissionColor")) sunCrystalMat.SetColor("_EmissionColor", sunCol * 2.8f);

        var coreGlowMat = new Material(lit) { name = "M_RelicDesert_CoreGlow" };
        Color coreCol = new Color(1.00f, 0.92f, 0.45f);
        coreGlowMat.SetColor("_BaseColor", coreCol);
        coreGlowMat.color = coreCol;
        coreGlowMat.EnableKeyword("_EMISSION");
        if (coreGlowMat.HasProperty("_EmissionColor")) coreGlowMat.SetColor("_EmissionColor", coreCol * 3.2f);

        // Wadah penyangga emas & 4 cakar penjaga artefak di atas pilar altar
        MakePart(transform, "RelicDesert_Cradle_Ring", PrimitiveType.Cylinder,
            new Vector3(0f, -0.78f, 0f), new Vector3(1.55f, 0.14f, 1.55f), Quaternion.identity, goldMat);

        for (int i = 0; i < 4; i++)
        {
            float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
            MakePart(transform, "RelicDesert_Cradle_Claw_" + i, PrimitiveType.Cube,
                new Vector3(Mathf.Sin(ang) * 0.72f, -0.35f, Mathf.Cos(ang) * 0.72f),
                new Vector3(0.22f, 1.05f, 0.22f),
                Quaternion.Euler(Mathf.Cos(ang) * -22f, ang * Mathf.Rad2Deg, Mathf.Sin(ang) * 22f), goldMat);
        }

        // Inti Kristal Matahari Gurun (Relic Desert) melayang & berputar
        var cPivot = new GameObject("RelicDesert_Crystal_Pivot");
        cPivot.transform.SetParent(transform, false);
        cPivot.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        crystalPivot = cPivot.transform;
        crystalBaseLocalPos = crystalPivot.localPosition;

        MakePart(crystalPivot, "SunCore_Main", PrimitiveType.Cube,
            Vector3.zero, new Vector3(0.95f, 0.95f, 0.95f), Quaternion.Euler(45f, 45f, 0f), sunCrystalMat);
        MakePart(crystalPivot, "SunCore_UpperSpire", PrimitiveType.Cube,
            new Vector3(0f, 0.72f, 0f), new Vector3(0.46f, 0.85f, 0.46f), Quaternion.Euler(0f, 45f, 0f), coreGlowMat);
        MakePart(crystalPivot, "SunCore_LowerSpire", PrimitiveType.Cube,
            new Vector3(0f, -0.72f, 0f), new Vector3(0.46f, 0.85f, 0.46f), Quaternion.Euler(0f, 45f, 0f), coreGlowMat);

        for (int f = 0; f < 4; f++)
        {
            float ang = f * 90f * Mathf.Deg2Rad;
            MakePart(crystalPivot, "SunCore_Ray_" + f, PrimitiveType.Cube,
                new Vector3(Mathf.Sin(ang) * 0.65f, 0f, Mathf.Cos(ang) * 0.65f),
                new Vector3(0.22f, 0.52f, 0.22f),
                Quaternion.Euler(0f, f * 90f, 45f), goldMat);
        }

        // Cincin giroskop luar emas (8 segmen)
        var oRing = new GameObject("RelicDesert_OuterRing");
        oRing.transform.SetParent(transform, false);
        oRing.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        outerRingPivot = oRing.transform;
        for (int i = 0; i < 8; i++)
        {
            float ang = i / 8f * Mathf.PI * 2f;
            MakePart(outerRingPivot, "OuterSeg_" + i, PrimitiveType.Cube,
                new Vector3(Mathf.Sin(ang) * 1.42f, 0f, Mathf.Cos(ang) * 1.42f),
                new Vector3(0.75f, 0.12f, 0.14f),
                Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f), goldMat);
        }

        // Cincin energi matahari dalam (6 segmen)
        var iRing = new GameObject("RelicDesert_InnerRing");
        iRing.transform.SetParent(transform, false);
        iRing.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        innerRingPivot = iRing.transform;
        for (int i = 0; i < 6; i++)
        {
            float ang = i / 6f * Mathf.PI * 2f;
            MakePart(innerRingPivot, "InnerSeg_" + i, PrimitiveType.Cube,
                new Vector3(Mathf.Sin(ang) * 1.05f, 0f, Mathf.Cos(ang) * 1.05f),
                new Vector3(0.55f, 0.09f, 0.10f),
                Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f), coreGlowMat);
        }

        var lGo = new GameObject("RelicDesert_GlowLight");
        lGo.transform.SetParent(transform, false);
        lGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        relicLight = lGo.AddComponent<Light>();
        relicLight.type = LightType.Point;
        relicLight.color = sunCol;
        relicLight.range = 16f;
        relicLight.intensity = 3.8f;
        relicLight.shadows = LightShadows.None;

        var box = GetComponent<BoxCollider>();
        if (box == null) box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.15f, 0f);
        box.size = new Vector3(3.2f, 4.2f, 3.2f);
        box.isTrigger = false;
    }

    private void SpawnBasementGuardians()
    {
        if (guardiansSpawned || basementRoot == null) return;
        if (EldaraWorldStore.IsPeacefulMode) return;
        guardiansSpawned = true;

        // Permukaan lantai aula bawah tanah: floorY = -25, Cylinder scale.y = 0.7 => top = -24.3f
        const float floorTopY = -24.25f;

        // Posisi spawn bersih di ruang terbuka lantai aula (bebas dari pilar r=11.5m & lubang tangga r=5.5m)
        Vector3[] localSpawns =
        {
            new Vector3( 0.0f, floorTopY, 10.2f), // Firaun Zombie Gurun tepat di depan tangga podium Relic Desert
            new Vector3(-5.2f, floorTopY, 11.0f), // Pengawal kiri podium (di antara pilar)
            new Vector3( 5.2f, floorTopY, 11.0f), // Pengawal kanan podium (di antara pilar)
            new Vector3(-8.2f, floorTopY,  2.0f), // Penjaga patroli barat aula
            new Vector3( 8.2f, floorTopY,  2.0f)  // Penjaga patroli timur aula
        };
        DesertHuskRole[] roles =
        {
            DesertHuskRole.Pharaoh,
            DesertHuskRole.Guardian,
            DesertHuskRole.Guardian,
            DesertHuskRole.Stalker,
            DesertHuskRole.Stalker
        };
        string[] names =
        {
            "Firaun Zombie Gurun",
            "Pengawal Zombie Gurun",
            "Pengawal Zombie Gurun",
            "Zombie Gurun",
            "Zombie Gurun"
        };

        for (int i = 0; i < localSpawns.Length; i++)
        {
            Vector3 worldPos = basementRoot.TransformPoint(localSpawns[i]);
            // Menghadap ke arah tengah/tangga spiral (z = 0)
            Vector3 toCenter = basementRoot.TransformPoint(new Vector3(0f, floorTopY, 0f)) - worldPos;
            toCenter.y = 0f;
            float yaw = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter).eulerAngles.y : 180f;

            var mob = DesertHuskAI.SpawnSingle(roles[i], worldPos, yaw, null, names[i]);
            if (mob != null)
            {
                mob.detectRadius = 25f;
                mob.maxChaseDistanceFromPlayer = 34f;
                mob.leashRadius = 24f;
            }
        }
    }

    private void ApplyCollectedState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(!collected);
        if (innerRingPivot != null) innerRingPivot.gameObject.SetActive(!collected);
        if (relicLight != null) relicLight.intensity = collected ? 0.5f : 3.8f;
    }

    private void RefreshPrompt()
    {
        prompt = collected ? "Relic Desert (Sudah Diambil)" : "[E] Ambil Relic Desert";
    }

    private static void MakePart(Transform parent, string name, PrimitiveType type,
        Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        var rend = go.GetComponent<Renderer>();
        if (rend != null) rend.sharedMaterial = mat;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    private static AudioClip GetOrCreatePickupClip()
    {
        if (pickupClip != null) return pickupClip;
        const int sr = 22050;
        float dur = 1.35f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] buf = new float[n];
        float[] notes = { 587.33f, 739.99f, 880.00f, 1174.66f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = i / (float)n;
            int idx = Mathf.Clamp(Mathf.FloorToInt(u * 4f), 0, 3);
            float lu = (u * 4f) - idx;
            float env = Mathf.Sin(Mathf.Min(1f, lu / 0.08f) * Mathf.PI * 0.5f) * Mathf.Exp(-lu * 2.0f);
            float freq = notes[idx];
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.3f;
            buf[i] = Mathf.Clamp(tone * env * 0.72f, -0.95f, 0.95f);
        }
        pickupClip = AudioClip.Create("Eldara_RelicDesertPickup", n, 1, sr, false);
        pickupClip.SetData(buf, 0);
        return pickupClip;
    }
}
