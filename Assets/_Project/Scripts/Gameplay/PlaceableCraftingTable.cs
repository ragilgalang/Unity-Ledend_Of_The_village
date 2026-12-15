using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem Penempatan Meja Kerajinan (Crafting Table) 3D dengan Klik Kanan (UsePlaceItem):
/// - Saat pemain memegang "crafting_table" di Hotbar, tampilkan pratinjau penempatan di tanah/lantai.
/// - Klik Kanan untuk meletakkan Meja Kerajinan HD 3D di dunia.
/// - Tekan [E] atau Klik Kanan pada meja yang sudah diletakkan untuk membuka Menu Crafting 3x3!
/// - Pukul / tebang meja (Klik Kiri) untuk membongkar &amp; mengambilnya kembali ke Tas.
/// </summary>
public class EldaraCraftingTablePlacer : MonoBehaviour
{
    public static EldaraCraftingTablePlacer Instance { get; private set; }

    private const float PlaceReach = 5.6f;

    private PlayerController player;
    private GameObject previewGo;
    private Renderer previewRend;
    private Material previewOkMat;
    private Material previewBadMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => EnsureInstance();

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && scene.name != "MainMenu")
            EnsureInstance();
    }

    private static void EnsureInstance()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        if (Instance != null) return;
        var go = new GameObject("[EldaraCraftingTablePlacer]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraCraftingTablePlacer>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildPreviewCube();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (previewGo != null) Destroy(previewGo);
    }

    private void BuildPreviewCube()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        previewOkMat  = MakePreviewMat(sh, new Color(0.24f, 0.92f, 0.42f, 0.42f));
        previewBadMat = MakePreviewMat(sh, new Color(0.96f, 0.24f, 0.24f, 0.45f));

        previewGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        previewGo.name = "CraftingTable_Preview";
        DontDestroyOnLoad(previewGo);
        Destroy(previewGo.GetComponent<Collider>());
        previewGo.transform.localScale = new Vector3(0.98f, 0.98f, 0.98f);
        previewRend = previewGo.GetComponent<Renderer>();
        previewRend.shadowCastingMode = ShadowCastingMode.Off;
        previewRend.receiveShadows = false;
        previewGo.SetActive(false);
    }

    private static Material MakePreviewMat(Shader sh, Color col)
    {
        var m = new Material(sh);
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.renderQueue = 3000;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        return m;
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") { HidePreview(); return; }

        bool uiBlocking =
            BuildMode.Active ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (uiBlocking || Cursor.lockState != CursorLockMode.Locked)
        {
            HidePreview();
            return;
        }

        if (player == null) player = FindFirstObjectByType<PlayerController>();
        Camera cam = Camera.main;
        if (player == null || cam == null) { HidePreview(); return; }

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        // 1. Jika membidik Meja Kerajinan yang sudah diletakkan & Klik Kanan -> langsung buka Crafting 3x3!
        if (Physics.Raycast(ray, out RaycastHit directHit, PlaceReach, ~0, QueryTriggerInteraction.Ignore))
        {
            var existingTable = directHit.collider.GetComponentInParent<PlacedCraftingTable>();
            if (existingTable != null && EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
            {
                HidePreview();
                existingTable.Interact(player);
                return;
            }
        }

        // 2. Cek apakah sedang memegang "crafting_table" di Hotbar
        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (heldId != "crafting_table")
        {
            HidePreview();
            return;
        }

        var hits = Physics.RaycastAll(ray, PlaceReach + 2f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        bool foundSurface = false;
        RaycastHit surfaceHit = default;
        Vector3 chest = player.transform.position + Vector3.up * 1.1f;

        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (Vector3.Distance(chest, hits[i].point) > PlaceReach) continue;
            if (hits[i].normal.y < 0.55f) continue;
            foundSurface = true;
            surfaceHit = hits[i];
            break;
        }

        if (!foundSurface)
        {
            HidePreview();
            return;
        }

        Vector3 placePos = surfaceHit.point;
        float distToPlayer = Vector3.Distance(
            new Vector3(placePos.x, player.transform.position.y, placePos.z),
            player.transform.position);
        bool canPlace = distToPlayer >= 1.15f;

        if (previewGo != null)
        {
            previewGo.SetActive(true);
            previewGo.transform.position = placePos + Vector3.up * 0.49f;
            float snapYaw = Mathf.Round(player.transform.eulerAngles.y / 90f) * 90f;
            previewGo.transform.rotation = Quaternion.Euler(0f, snapYaw, 0f);
            if (previewRend != null)
                previewRend.sharedMaterial = canPlace ? previewOkMat : previewBadMat;
        }

        if (canPlace && EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
        {
            if (!EldaraWorldStore.IsCreativeMode && (Inventory.Instance == null || !Inventory.Instance.Remove("crafting_table", 1)))
                return;

            float snapYaw = Mathf.Round(player.transform.eulerAngles.y / 90f) * 90f;
            PlacedCraftingTable.SpawnAt(placePos, snapYaw);

            var ki = player.GetComponent<KiWiraIdle>();
            if (ki != null) ki.TriggerActionSwing(PlayerActionStyle.PlantSeed);
            var vis = player.GetComponent<PlayerHeldToolVisual>();
            if (vis != null) vis.TriggerSwing(PlayerActionStyle.PlantSeed);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.WoodChop, 0.72f);
            EldaraGameplayFx.SpawnBurst(placePos + Vector3.up * 0.55f,
                new Color(0.76f, 0.52f, 0.28f), new Color(0.48f, 0.30f, 0.14f), 14, 2.6f, 0.08f, 0.5f);
            InventoryUI.ShowToast("<color=#7CFF88>Meja Kerajinan diletakkan!</color> Tekan [E] atau [Klik Kanan] pada meja untuk merakit.");
            HidePreview();
        }
    }

    private void HidePreview()
    {
        if (previewGo != null && previewGo.activeSelf)
            previewGo.SetActive(false);
    }
}

/// <summary>
/// Objek Meja Kerajinan 3D HD yang sudah diletakkan di dunia:
/// - Tekan [E] atau [Klik Kanan] untuk membuka Menu Crafting 3x3.
/// - Pukul (Klik Kiri / IDamageable) untuk mengambilnya kembali ke Tas.
/// </summary>
public class PlacedCraftingTable : Interactable, IDamageable
{
    public static readonly List<PlacedCraftingTable> AllPlaced = new List<PlacedCraftingTable>();

    private float durability = 32f;
    private static Material matTopGrid, matSideTools, matOakFrame, matIronTool;

    public static bool IsPlayerNearAny(Vector3 playerPos, float maxDist)
    {
        float sq = maxDist * maxDist;
        for (int i = AllPlaced.Count - 1; i >= 0; i--)
        {
            var t = AllPlaced[i];
            if (t == null) { AllPlaced.RemoveAt(i); continue; }
            if ((t.transform.position - playerPos).sqrMagnitude <= sq) return true;
        }
        return false;
    }

    public static PlacedCraftingTable SpawnAt(Vector3 groundPos, float yawDeg)
    {
        EnsureMaterials();

        var root = new GameObject("Placed_CraftingTable_HD");
        root.transform.position = groundPos;
        root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.48f, 0f);
        col.size   = new Vector3(0.96f, 0.96f, 0.96f);

        // Badan utama kayu meja
        MakePart(root.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 0.46f, 0f), new Vector3(0.94f, 0.92f, 0.94f), matSideTools);
        // Permukaan atas bermotif grid 3x3 Crafting Table HD
        MakePart(root.transform, "TopGrid", PrimitiveType.Cube, new Vector3(0f, 0.935f, 0f), new Vector3(0.96f, 0.05f, 0.96f), matTopGrid);
        // 4 tiang sudut kayu jati solid
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sz = -1; sz <= 1; sz += 2)
            MakePart(root.transform, $"Corner_{sx}_{sz}", PrimitiveType.Cube,
                new Vector3(sx * 0.45f, 0.47f, sz * 0.45f), new Vector3(0.10f, 0.95f, 0.10f), matOakFrame);

        // Detail alat gergaji & palu kecil menempel di sisi depan/kanan meja
        MakePart(root.transform, "ToolSaw",    PrimitiveType.Cube, new Vector3(-0.18f, 0.56f, 0.485f), new Vector3(0.10f, 0.34f, 0.03f), matIronTool);
        MakePart(root.transform, "ToolHammer", PrimitiveType.Cube, new Vector3( 0.18f, 0.54f, 0.485f), new Vector3(0.08f, 0.30f, 0.03f), matOakFrame);
        MakePart(root.transform, "ToolHead",   PrimitiveType.Cube, new Vector3( 0.18f, 0.70f, 0.485f), new Vector3(0.22f, 0.09f, 0.04f), matIronTool);

        var comp = root.AddComponent<PlacedCraftingTable>();
        comp.prompt = "Tekan E / Klik Kanan — Buka Meja Kerajinan (3x3)";
        return comp;
    }

    private void OnEnable()
    {
        if (!AllPlaced.Contains(this)) AllPlaced.Add(this);
    }

    private void OnDisable()
    {
        AllPlaced.Remove(this);
    }

    public override void Interact(PlayerController player)
    {
        if (EldaraCraftingUI.Instance != null)
            EldaraCraftingUI.Instance.SetOpen(true);
        else
            InventoryUI.ShowToast("Membuka Meja Kerajinan (Tekan C)...");
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f) return;
        durability -= amount;
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.WoodChop, 0.65f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.55f,
            new Color(0.76f, 0.52f, 0.28f), new Color(0.45f, 0.28f, 0.14f), 8, 2.2f, 0.06f, 0.35f);

        if (durability <= 0f)
        {
            EldaraWorldDrop.Spawn("crafting_table", 1, transform.position + Vector3.up * 0.45f, Vector3.up * 0.4f, 0.2f);
            InventoryUI.ShowToast("<color=#FFD166>Meja Kerajinan dibongkar</color> dan dikembalikan ke Tas.");
            Destroy(gameObject);
        }
    }

    private static void MakePart(Transform p, string n, PrimitiveType pt, Vector3 pos, Vector3 sc, Material m)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.name = n;
        g.transform.SetParent(p, false);
        g.transform.localPosition = pos;
        g.transform.localScale = sc;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static void EnsureMaterials()
    {
        if (matTopGrid != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        matTopGrid   = MakeMat(sh, "M_CraftTable_Top",   Color.white, 0.28f, 0f, MakeGridTopTex(128));
        matSideTools = MakeMat(sh, "M_CraftTable_Side",  Color.white, 0.22f, 0f, MakeSideWoodTex(128));
        matOakFrame  = MakeMat(sh, "M_CraftTable_Frame", new Color(0.36f, 0.22f, 0.11f), 0.24f, 0f);
        matIronTool  = MakeMat(sh, "M_CraftTable_Iron",  new Color(0.68f, 0.72f, 0.78f), 0.68f, 0.80f);
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Texture2D tex = null)
    {
        var m = new Material(sh) { name = name, enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        return m;
    }

    private static Texture2D MakeGridTopTex(int s)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            bool border = u < 0.09f || u > 0.91f || v < 0.09f || v > 0.91f;
            float gu = ((u - 0.09f) / 0.82f) * 3f;
            float gv = ((v - 0.09f) / 0.82f) * 3f;
            bool gridLine = !border && (Mathf.Abs(gu - Mathf.Round(gu)) < 0.07f || Mathf.Abs(gv - Mathf.Round(gv)) < 0.07f);
            float n = Mathf.PerlinNoise(u * 18f, v * 18f);
            Color c = border
                ? new Color(0.38f, 0.23f, 0.11f)
                : (gridLine ? new Color(0.24f, 0.14f, 0.07f) : Color.Lerp(new Color(0.68f, 0.47f, 0.25f), new Color(0.78f, 0.56f, 0.32f), n));
            px[y * s + x] = c;
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }

    private static Texture2D MakeSideWoodTex(int s)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            bool plankSeam = (v * 4f) % 1f < 0.06f;
            float grain = Mathf.PerlinNoise(u * 6f, v * 28f);
            px[y * s + x] = plankSeam
                ? new Color(0.26f, 0.15f, 0.07f)
                : Color.Lerp(new Color(0.52f, 0.34f, 0.17f), new Color(0.66f, 0.45f, 0.24f), grain);
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }
}
