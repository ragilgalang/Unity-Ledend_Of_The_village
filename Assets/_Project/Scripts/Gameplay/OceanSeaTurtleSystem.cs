using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem Kura-kura Laut (Sea Turtle) HD Organik di Bioma Ocean &amp; Pantai Barat (konsep Minecraft):
/// - Memunculkan kawanan kura-kura laut dewasa di sepanjang pantai &amp; perairan dangkal Ocean (dekat /tp ocean).
/// - Setiap kura-kura mengingat Pantai Asal (Home Beach) tempat ia lahir/berada.
/// - Beri makan 2 kura-kura dewasa dengan [E] (Herbal / Gandum / Semangka / Ikan) -> salah satu membawa telur,
///   merangkak pulang ke pasir Pantai Asal, menggali pasir, dan bertelur (1–4 butir Telur Kura-kura).
/// - Telur mengalami 3 tahap retak (lebih cepat menetas di malam hari!) lalu menetas menjadi Tukik (bayi kura-kura).
/// - Saat Tukik tumbuh menjadi dewasa, ia menjatuhkan Sisik Kura-kura Laut (turtle_scute)!
/// </summary>
public class OceanSeaTurtleSpawner : MonoBehaviour
{
    public const string RootName = "--- OCEAN SEA TURTLES ---";
    private static OceanSeaTurtleSpawner instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureTurtlesInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureTurtlesInActiveScene();
    }

    private static void EnsureTurtlesInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var rootGo = new GameObject(RootName);
        instance = rootGo.AddComponent<OceanSeaTurtleSpawner>();
        instance.SpawnOceanTurtles();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void SpawnOceanTurtles()
    {
        var rng = new System.Random(260519);
        var beachSpots = new List<Vector3>();

        // Pindai garis pantai barat bioma Ocean di sekitar /tp ocean (-214, 18) memanjang Utara-Selatan
        for (int attempt = 0; attempt < 260 && beachSpots.Count < 14; attempt++)
        {
            float wx = Mathf.Lerp(-360f, -165f, (float)rng.NextDouble());
            float wz = Mathf.Lerp(-160f,  210f, (float)rng.NextDouble());

            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
                continue;

            Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(wx, wz, out float wy, out Vector3 normal);
            // Garis pantai berpasir di atas permukaan air laut (-0.55f)
            if (wy < Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.25f || wy > 4.2f) continue;
            if (normal.y < 0.70f) continue;

            bool tooClose = false;
            for (int i = 0; i < beachSpots.Count; i++)
            {
                if ((beachSpots[i] - new Vector3(wx, wy, wz)).sqrMagnitude < 10f * 10f)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            beachSpots.Add(new Vector3(wx, wy + 0.06f, wz));
        }

        // Pastikan minimal ada kura-kura tepat di dekat titik /tp ocean (-214, 18)
        if (beachSpots.Count < 4)
        {
            Vector2[] fallback = { new Vector2(-212f, 22f), new Vector2(-218f, 12f), new Vector2(-206f, 28f), new Vector2(-224f, 6f) };
            for (int i = 0; i < fallback.Length; i++)
            {
                float fy = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(fallback[i].x, fallback[i].y);
                beachSpots.Add(new Vector3(fallback[i].x, Mathf.Max(fy, Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.3f) + 0.06f, fallback[i].y));
            }
        }

        int turtleCount = Mathf.Min(12, beachSpots.Count);
        for (int i = 0; i < turtleCount; i++)
        {
            Vector3 homeBeach = beachSpots[i];
            SeaTurtleActor.Spawn(homeBeach, homeBeach, isBaby: false, transform, $"Ocean_SeaTurtle_{i + 1:D2}");
        }

        // Pasang 2 sarang telur kura-kura alami di pantai agar pemain bisa langsung melihat mekanisme menetasnya
        for (int e = 0; e < Mathf.Min(2, beachSpots.Count); e++)
        {
            Vector3 nestPos = beachSpots[e] + new Vector3(2.2f, 0f, -1.8f);
            nestPos.y = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(nestPos.x, nestPos.z) + 0.02f;
            if (nestPos.y > Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.2f)
                SeaTurtleEggCluster.Spawn(nestPos, Random.Range(2, 5), transform);
        }

        Debug.Log($"<color=#58F2B8>[OceanSeaTurtles] {turtleCount} Kura-kura Laut HD & sarang telur terpasang di pantai Ocean (/tp ocean).</color>");
    }
}

/// <summary>
/// Kura-kura Laut HD Organik (non-kotak) dengan perilaku lengkap gaya Minecraft:
/// - Berenang di laut &amp; berjemur/merangkak di pantai berpasir.
/// - Bisa diberi makan dengan [E] (Herbal / Gandum / Semangka / Ikan) untuk berkembang biak.
/// - Induk yang membawa telur merangkak kembali ke Home Beach, menggali pasir, lalu meletakkan 1–4 Telur Kura-kura.
/// - Tukik (bayi kura-kura) tumbuh menjadi dewasa dan menjatuhkan Sisik Kura-kura Laut (turtle_scute).
/// </summary>
public class SeaTurtleActor : Interactable, IDamageable
{
    public static readonly List<SeaTurtleActor> AllTurtles = new List<SeaTurtleActor>();

    private bool isBaby;
    private float growTimer;
    private const float GrowDuration = 120f;

    private bool inLove;
    private float loveTimer;
    private float breedCooldown;
    private bool hasEgg;
    private bool isDigging;
    private float digTimer;
    private float digFxTimer;
    private float health = 35f;

    private Vector3 homeBeachPos;
    private Vector3 moveTarget;
    private float waitTimer;
    private float swimPhase;
    private float currentSpeed;
    private bool inWater;

    private Transform playerTr;
    private Transform modelRoot;
    private Transform headPivot;
    private Transform frontFlipperL;
    private Transform frontFlipperR;
    private Transform backFlipperL;
    private Transform backFlipperR;

    private static Material matShellTop;
    private static Material matShellScute;
    private static Material matBelly;
    private static Material matSkin;
    private static Material matEye;

    private void OnEnable()
    {
        if (!AllTurtles.Contains(this)) AllTurtles.Add(this);
    }

    private void OnDisable()
    {
        AllTurtles.Remove(this);
    }

    public static SeaTurtleActor Spawn(Vector3 spawnPos, Vector3 homeBeach, bool isBaby, Transform parent, string name = "SeaTurtle")
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = spawnPos;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        var actor = go.AddComponent<SeaTurtleActor>();
        actor.isBaby = isBaby;
        actor.homeBeachPos = homeBeach;
        actor.moveTarget = spawnPos;
        actor.health = isBaby ? 14f : 35f;
        actor.waitTimer = Random.Range(0.8f, 3.0f);
        actor.BuildOrganicTurtleModel();
        actor.ApplyAgeScale();
        actor.RefreshPrompt();
        return actor;
    }

    public override void Interact(PlayerController player)
    {
        string held = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        bool validFood = held == "rare_herb" || held == "wheat" || held == "melon_slice" || held == "fish";

        if (!validFood)
        {
            if (isBaby)
                InventoryUI.ShowToast("<color=#7CFFAA>Tukik (Bayi Kura-kura):</color> Pegang Herbal/Gandum/Semangka lalu tekan [E] agar cepat tumbuh dewasa & menjatuhkan Sisik Kura-kura!");
            else if (hasEgg)
                InventoryUI.ShowToast("<color=#7CFFAA>Kura-kura Laut sedang membawa telur!</color> Ia sedang merangkak ke pantai pasir untuk bertelur.");
            else
                InventoryUI.ShowToast("<color=#7CFFAA>Kura-kura Laut:</color> Pegang <color=#FFD166>Herbal / Gandum / Semangka / Ikan</color> lalu tekan [E] pada 2 kura-kura agar bertelur!");
            return;
        }

        if (Inventory.Instance == null || !Inventory.Instance.Remove(held, 1))
            return;

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.65f);

        if (isBaby)
        {
            growTimer += 35f;
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.4f,
                new Color(0.45f, 1.00f, 0.55f), new Color(0.95f, 0.98f, 0.65f), 12, 2.2f, 0.08f, 0.5f);
            InventoryUI.ShowToast("<color=#7CFFAA>Tukik makan dengan lahap!</color> Pertumbuhannya semakin cepat.");
            return;
        }

        if (hasEgg)
        {
            InventoryUI.ShowToast("<color=#FFD166>Kura-kura ini sudah membawa telur</color> dan sedang menuju pantai pasir.");
            return;
        }

        if (breedCooldown > 0f)
        {
            InventoryUI.ShowToast("Kura-kura ini baru saja bertelur — tunggu sebentar sebelum memberi makan lagi.");
            return;
        }

        inLove = true;
        loveTimer = 35f;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.7f,
            new Color(1.00f, 0.36f, 0.56f), new Color(1.00f, 0.74f, 0.84f), 16, 2.6f, 0.09f, 0.65f);

        // Cari pasangan kura-kura dewasa terdekat yang juga inLove (radius 18m)
        SeaTurtleActor partner = FindLovePartner();
        if (partner != null)
        {
            inLove = false;
            partner.inLove = false;
            hasEgg = true;
            breedCooldown = 55f;
            partner.breedCooldown = 55f;
            moveTarget = homeBeachPos;
            RefreshPrompt();
            partner.RefreshPrompt();

            InventoryUI.ShowToast(
                "<color=#7CFFAA>♥ Kura-kura Laut berpasangan!</color> Induk kini merangkak ke pantai pasir untuk menggali dan bertelur!");
        }
        else
        {
            RefreshPrompt();
            InventoryUI.ShowToast(
                "<color=#FF88AA>♥ Kura-kura menyukai makananmu!</color> Beri makan 1 kura-kura lain di dekat sini agar mereka bertelur.");
        }
    }

    private SeaTurtleActor FindLovePartner()
    {
        SeaTurtleActor best = null;
        float bestSqr = 18f * 18f;
        for (int i = 0; i < AllTurtles.Count; i++)
        {
            var other = AllTurtles[i];
            if (other == null || other == this || other.isBaby || other.hasEgg || !other.inLove) continue;
            float sq = (other.transform.position - transform.position).sqrMagnitude;
            if (sq < bestSqr)
            {
                bestSqr = sq;
                best = other;
            }
        }
        return best;
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f) return;
        health -= amount;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.4f,
            new Color(0.32f, 0.74f, 0.42f), new Color(0.85f, 0.24f, 0.24f), 10, 2.4f, 0.08f, 0.45f);
        if (health <= 0f)
        {
            if (!isBaby)
                EldaraWorldDrop.Spawn("rare_herb", Random.Range(1, 3), transform.position + Vector3.up * 0.4f, Random.insideUnitSphere);
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }

        if (breedCooldown > 0f) breedCooldown = Mathf.Max(0f, breedCooldown - dt);
        if (inLove)
        {
            loveTimer -= dt;
            if (loveTimer <= 0f) { inLove = false; RefreshPrompt(); }
        }

        // Pertumbuhan Tukik -> Kura-kura Dewasa (+ drop Sisik Kura-kura Laut seperti Minecraft!)
        if (isBaby)
        {
            growTimer += dt;
            if (growTimer >= GrowDuration)
            {
                isBaby = false;
                health = 35f;
                ApplyAgeScale();
                RefreshPrompt();
                EldaraWorldDrop.Spawn("turtle_scute", 1, transform.position + Vector3.up * 0.5f, Random.insideUnitSphere);
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.5f,
                    new Color(0.32f, 0.92f, 0.52f), new Color(1.00f, 0.92f, 0.45f), 20, 3.0f, 0.10f, 0.7f);
                if (playerTr != null && (playerTr.position - transform.position).sqrMagnitude < 45f * 45f)
                    InventoryUI.ShowToast("<color=#7CFFAA>🐢 Tukik tumbuh dewasa!</color> Ia menjatuhkan <color=#FFD166>Sisik Kura-kura Laut</color>!");
            }
        }

        // Tidur jarak jauh agar 60+ FPS
        if (playerTr != null && !hasEgg && (playerTr.position - transform.position).sqrMagnitude > 110f * 110f)
            return;

        // Proses menggali pasir & bertelur di Home Beach
        if (isDigging)
        {
            currentSpeed = 0f;
            digTimer -= dt;
            digFxTimer -= dt;
            if (digFxTimer <= 0f)
            {
                digFxTimer = 0.35f;
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.15f,
                    new Color(0.95f, 0.84f, 0.54f), new Color(0.76f, 0.64f, 0.36f), 8, 2.0f, 0.07f, 0.7f);
                EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.SoilTill, 0.48f);
            }
            AnimateTurtle(dt, digging: true);

            if (digTimer <= 0f)
            {
                isDigging = false;
                hasEgg = false;
                int eggCount = Random.Range(1, 5);
                Vector3 nestPos = transform.position;
                nestPos.y = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(nestPos.x, nestPos.z) + 0.02f;
                SeaTurtleEggCluster.Spawn(nestPos, eggCount, transform.parent);
                RefreshPrompt();

                if (playerTr != null && (playerTr.position - transform.position).sqrMagnitude < 50f * 50f)
                    InventoryUI.ShowToast($"<color=#7CFFAA>🥚 Kura-kura Laut bertelur ({eggCount} butir)!</color> Tunggu telur retak dan menetas menjadi Tukik!");
            }
            return;
        }

        // Jika membawa telur -> merangkak pulang ke Home Beach untuk bertelur
        if (hasEgg)
        {
            Vector3 toHome = homeBeachPos - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= 1.6f)
            {
                isDigging = true;
                digTimer = 3.2f;
                digFxTimer = 0f;
                return;
            }
            MoveAlongOceanOrBeach(toHome.normalized, inWater ? 2.4f : 1.15f, dt);
            AnimateTurtle(dt, digging: false);
            return;
        }

        // Gerak santai: merangkak di pantai pasir & berenang di laut dangkal
        if (waitTimer > 0f)
        {
            waitTimer -= dt;
            currentSpeed = Mathf.Lerp(currentSpeed, 0f, dt * 5f);
        }
        else
        {
            Vector3 toTarget = moveTarget - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude < 1.0f)
            {
                PickWanderTarget();
                waitTimer = Random.Range(1.8f, 4.8f);
                currentSpeed = 0f;
            }
            else
            {
                float spd = inWater ? (isBaby ? 1.85f : 2.35f) : (isBaby ? 0.85f : 0.95f);
                MoveAlongOceanOrBeach(toTarget.normalized, spd, dt);
            }
        }

        AnimateTurtle(dt, digging: false);
    }

    private void MoveAlongOceanOrBeach(Vector3 dir, float speed, float dt)
    {
        currentSpeed = Mathf.Lerp(currentSpeed, speed, dt * 6f);
        Vector3 next = transform.position + dir * (currentSpeed * dt);

        float groundY = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(next.x, next.z);
        float seaY = Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel;

        if (groundY < seaY - 0.12f)
        {
            inWater = true;
            next.y = Mathf.Lerp(transform.position.y, seaY - 0.18f, dt * 6f);
        }
        else
        {
            inWater = false;
            next.y = Mathf.Lerp(transform.position.y, groundY + 0.05f, dt * 10f);
        }

        transform.position = next;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 4.5f);
    }

    private void PickWanderTarget()
    {
        for (int i = 0; i < 8; i++)
        {
            // Tukik cenderung berenang menuju laut barat (-X), dewasa bolak-balik pantai & laut
            float ang = isBaby ? Random.Range(Mathf.PI * 0.65f, Mathf.PI * 1.35f) : Random.Range(0f, Mathf.PI * 2f);
            float rad = Random.Range(4.5f, 16f);
            float wx = homeBeachPos.x + Mathf.Cos(ang) * rad;
            float wz = homeBeachPos.z + Mathf.Sin(ang) * rad;

            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
                continue;
            float wy = Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(wx, wz);
            if (wy > 4.5f) continue;

            moveTarget = new Vector3(wx, wy, wz);
            return;
        }
        moveTarget = homeBeachPos;
    }

    private void AnimateTurtle(float dt, bool digging)
    {
        float rate = digging ? 14f : (inWater ? 5.2f : 3.2f);
        swimPhase += dt * rate;
        float moveAmt = digging ? 1f : Mathf.Clamp01(currentSpeed / 1.2f);

        float frontSwing = Mathf.Sin(swimPhase) * (inWater ? 36f : 22f) * moveAmt;
        float frontFlap  = Mathf.Cos(swimPhase) * (inWater ? 18f : 6f) * moveAmt;
        float backSwing  = Mathf.Sin(swimPhase + 1.2f) * (inWater ? 24f : 16f) * moveAmt;

        if (frontFlipperL != null) frontFlipperL.localRotation = Quaternion.Euler(frontFlap,  22f + frontSwing, 0f);
        if (frontFlipperR != null) frontFlipperR.localRotation = Quaternion.Euler(frontFlap, -22f - frontSwing, 0f);
        if (backFlipperL  != null) backFlipperL.localRotation  = Quaternion.Euler(0f, -18f + backSwing, 0f);
        if (backFlipperR  != null) backFlipperR.localRotation  = Quaternion.Euler(0f,  18f - backSwing, 0f);
        if (headPivot != null)
            headPivot.localRotation = Quaternion.Euler(Mathf.Sin(swimPhase * 0.45f) * 4f, Mathf.Sin(swimPhase * 0.3f) * 7f, 0f);
        if (modelRoot != null && digging)
            modelRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(swimPhase * 1.4f) * 14f, 0f);
        else if (modelRoot != null)
            modelRoot.localRotation = Quaternion.identity;
    }

    private void ApplyAgeScale()
    {
        transform.localScale = isBaby ? Vector3.one * 0.42f : Vector3.one * 1.05f;
    }

    private void RefreshPrompt()
    {
        if (isBaby) prompt = "[E] Beri Makan Tukik (Kura-kura Laut)";
        else if (hasEgg) prompt = "Kura-kura Laut (Sedang Menuju Pantai untuk Bertelur)";
        else if (inLove) prompt = "Kura-kura Laut ♥ (Beri makan kura-kura lain di dekat sini)";
        else prompt = "[E] Beri Makan Kura-kura Laut (Herbal / Gandum / Semangka)";
    }

    private void BuildOrganicTurtleModel()
    {
        EnsureMaterials();

        var rootGo = new GameObject("SeaTurtle_HD_Model");
        rootGo.transform.SetParent(transform, false);
        modelRoot = rootGo.transform;

        // Cangkang kubah organik (Karapas + Plastron kuning gading + pola sisik heksagonal)
        Part(modelRoot, "Shell_Dome", PrimitiveType.Sphere, new Vector3(0f, 0.28f, 0f), new Vector3(0.95f, 0.44f, 1.18f), Quaternion.identity, matShellTop);
        Part(modelRoot, "Shell_Rim", PrimitiveType.Cylinder, new Vector3(0f, 0.20f, 0f), new Vector3(1.02f, 0.06f, 1.24f), Quaternion.identity, matBelly);
        Part(modelRoot, "Shell_Belly", PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0f), new Vector3(0.86f, 0.22f, 1.06f), Quaternion.identity, matBelly);

        // Sisik punggung (scutes) timbul halus di atas cangkang
        Vector3[] scutePos =
        {
            new Vector3( 0.00f, 0.45f,  0.22f),
            new Vector3( 0.00f, 0.46f, -0.14f),
            new Vector3(-0.26f, 0.39f,  0.10f),
            new Vector3( 0.26f, 0.39f,  0.10f),
            new Vector3(-0.24f, 0.38f, -0.24f),
            new Vector3( 0.24f, 0.38f, -0.24f)
        };
        for (int s = 0; s < scutePos.Length; s++)
            Part(modelRoot, "Shell_Scute_" + s, PrimitiveType.Sphere, scutePos[s], new Vector3(0.28f, 0.12f, 0.30f), Quaternion.identity, matShellScute);

        // Kepala & leher organik + mata hitam mengkilap
        var headGo = new GameObject("Head_Pivot");
        headGo.transform.SetParent(modelRoot, false);
        headGo.transform.localPosition = new Vector3(0f, 0.24f, 0.56f);
        headPivot = headGo.transform;

        Part(headPivot, "Neck", PrimitiveType.Capsule, new Vector3(0f, 0f, 0.08f), new Vector3(0.18f, 0.14f, 0.18f), Quaternion.Euler(90f, 0f, 0f), matSkin);
        Part(headPivot, "Head", PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0.24f), new Vector3(0.26f, 0.21f, 0.30f), Quaternion.identity, matSkin);
        Part(headPivot, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.10f, 0.07f, 0.32f), new Vector3(0.055f, 0.055f, 0.055f), Quaternion.identity, matEye);
        Part(headPivot, "Eye_R", PrimitiveType.Sphere, new Vector3( 0.10f, 0.07f, 0.32f), new Vector3(0.055f, 0.055f, 0.055f), Quaternion.identity, matEye);

        // Ekor mungil
        Part(modelRoot, "Tail", PrimitiveType.Capsule, new Vector3(0f, 0.18f, -0.62f), new Vector3(0.10f, 0.14f, 0.10f), Quaternion.Euler(82f, 0f, 0f), matSkin);

        // 4 Sirip dayung (2 sirip depan panjang, 2 sirip belakang kemudi)
        frontFlipperL = MakeFlipper(modelRoot, "FrontFlipper_L", new Vector3(-0.44f, 0.18f, 0.34f), new Vector3(-0.28f, 0f, 0.06f), new Vector3(0.58f, 0.08f, 0.24f));
        frontFlipperR = MakeFlipper(modelRoot, "FrontFlipper_R", new Vector3( 0.44f, 0.18f, 0.34f), new Vector3( 0.28f, 0f, 0.06f), new Vector3(0.58f, 0.08f, 0.24f));
        backFlipperL  = MakeFlipper(modelRoot, "BackFlipper_L",  new Vector3(-0.34f, 0.16f, -0.44f), new Vector3(-0.16f, 0f, -0.10f), new Vector3(0.32f, 0.07f, 0.22f));
        backFlipperR  = MakeFlipper(modelRoot, "BackFlipper_R",  new Vector3( 0.34f, 0.16f, -0.44f), new Vector3( 0.16f, 0f, -0.10f), new Vector3(0.32f, 0.07f, 0.22f));

        var col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.28f, 0f);
        col.size = new Vector3(1.25f, 0.58f, 1.45f);
    }

    private static Transform MakeFlipper(Transform parent, string name, Vector3 pivotPos, Vector3 bladeOffset, Vector3 bladeScale)
    {
        var piv = new GameObject(name);
        piv.transform.SetParent(parent, false);
        piv.transform.localPosition = pivotPos;
        Part(piv.transform, name + "_Blade", PrimitiveType.Sphere, bladeOffset, bladeScale, Quaternion.identity, matSkin);
        return piv.transform;
    }

    private static void Part(Transform parent, string name, PrimitiveType type,
        Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localRotation = lr;
        go.transform.localScale = ls;
        var mr = go.GetComponent<Renderer>();
        if (mr != null) mr.sharedMaterial = mat;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    private static void EnsureMaterials()
    {
        if (matShellTop != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        matShellTop   = MakeMat(lit, "M_Turtle_Shell",  new Color(0.24f, 0.54f, 0.30f), 0.32f);
        matShellScute = MakeMat(lit, "M_Turtle_Scute",  new Color(0.16f, 0.38f, 0.22f), 0.28f);
        matBelly      = MakeMat(lit, "M_Turtle_Belly",  new Color(0.88f, 0.82f, 0.56f), 0.22f);
        matSkin       = MakeMat(lit, "M_Turtle_Skin",   new Color(0.30f, 0.62f, 0.36f), 0.26f);
        matEye        = MakeMat(lit, "M_Turtle_Eye",    new Color(0.05f, 0.06f, 0.08f), 0.85f);
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        return m;
    }
}

/// <summary>
/// Sarang Telur Kura-kura Laut (1–4 butir) di atas pasir pantai Ocean:
/// - Mengalami 3 tahap retak (menetas 2x lebih cepat saat malam hari seperti Minecraft!).
/// - Menetas menjadi 1–4 Tukik (bayi kura-kura laut) yang langsung menuju air laut.
/// </summary>
public class SeaTurtleEggCluster : Interactable
{
    private int eggCount = 2;
    private float hatchTimer;
    private const float TotalHatchSeconds = 75f;
    private int crackStage;
    private readonly List<Renderer> eggRenderers = new List<Renderer>();
    private static Material matEggWhole;
    private static Material matEggCrack1;
    private static Material matEggCrack2;
    private static Material matNestSand;

    public static SeaTurtleEggCluster Spawn(Vector3 beachPos, int count, Transform parent)
    {
        var go = new GameObject($"SeaTurtle_EggNest_{count}");
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = beachPos;

        var cluster = go.AddComponent<SeaTurtleEggCluster>();
        cluster.eggCount = Mathf.Clamp(count, 1, 4);
        cluster.BuildNestVisuals();
        cluster.RefreshPrompt();
        return cluster;
    }

    private void BuildNestVisuals()
    {
        EnsureEggMaterials();

        // Cekungan pasir sarang telur
        var hollow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hollow.name = "EggNest_SandRim";
        hollow.transform.SetParent(transform, false);
        hollow.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        hollow.transform.localScale = new Vector3(0.95f, 0.04f, 0.95f);
        hollow.GetComponent<Renderer>().sharedMaterial = matNestSand;
        Destroy(hollow.GetComponent<Collider>());

        Vector3[] eggOffsets =
        {
            new Vector3(-0.16f, 0.14f,  0.12f),
            new Vector3( 0.16f, 0.13f,  0.08f),
            new Vector3(-0.04f, 0.14f, -0.15f),
            new Vector3( 0.18f, 0.12f, -0.14f)
        };
        for (int i = 0; i < eggCount; i++)
        {
            var egg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            egg.name = "TurtleEgg_" + i;
            egg.transform.SetParent(transform, false);
            egg.transform.localPosition = eggOffsets[i];
            egg.transform.localRotation = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f));
            egg.transform.localScale = new Vector3(0.20f, 0.28f, 0.20f);
            var r = egg.GetComponent<Renderer>();
            r.sharedMaterial = matEggWhole;
            eggRenderers.Add(r);
            Destroy(egg.GetComponent<Collider>());
        }

        var box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.18f, 0f);
        box.size = new Vector3(1.0f, 0.42f, 1.0f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Seperti Minecraft: telur kura-kura menetas jauh lebih cepat saat malam hari!
        bool isNight = DayNightCycle.Instance != null &&
                       (DayNightCycle.Instance.Phase == TimePhase.Night || DayNightCycle.Instance.Phase == TimePhase.Dusk);
        hatchTimer += dt * (isNight ? 2.2f : 1.0f);

        float p = Mathf.Clamp01(hatchTimer / TotalHatchSeconds);
        int newStage = p >= 0.72f ? 2 : (p >= 0.36f ? 1 : 0);
        if (newStage != crackStage)
        {
            crackStage = newStage;
            Material m = crackStage == 2 ? matEggCrack2 : matEggCrack1;
            for (int i = 0; i < eggRenderers.Count; i++)
                if (eggRenderers[i] != null) eggRenderers[i].sharedMaterial = m;
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.2f,
                new Color(0.92f, 0.96f, 0.88f), new Color(0.42f, 0.84f, 0.68f), 8, 1.8f, 0.06f, 0.4f);
            RefreshPrompt();
        }

        if (hatchTimer >= TotalHatchSeconds)
        {
            HatchAllEggs();
        }
    }

    private void HatchAllEggs()
    {
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.25f,
            new Color(0.95f, 0.98f, 0.88f), new Color(0.32f, 0.88f, 0.56f), 22, 3.0f, 0.08f, 0.6f);
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.65f);

        for (int i = 0; i < eggCount; i++)
        {
            Vector3 offset = new Vector3(Random.Range(-0.55f, 0.55f), 0.04f, Random.Range(-0.55f, 0.55f));
            SeaTurtleActor.Spawn(transform.position + offset, transform.position, isBaby: true, transform.parent, $"Ocean_BabyTurtle_{i + 1}");
        }

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null && (pc.transform.position - transform.position).sqrMagnitude < 45f * 45f)
            InventoryUI.ShowToast($"<color=#7CFFAA>🐢 {eggCount} Telur Kura-kura menetas menjadi Tukik!</color>");

        Destroy(gameObject);
    }

    public override void Interact(PlayerController player)
    {
        int pct = Mathf.RoundToInt(Mathf.Clamp01(hatchTimer / TotalHatchSeconds) * 100f);
        string stageTxt = crackStage == 0 ? "Utuh" : (crackStage == 1 ? "Mulai Retak" : "Hampir Menetas!");
        InventoryUI.ShowToast($"<color=#7CFFAA>Sarang Telur Kura-kura ({eggCount} butir):</color> {stageTxt} ({pct}% • lebih cepat menetas di malam hari).");
    }

    private void RefreshPrompt()
    {
        string stageTxt = crackStage == 0 ? "Utuh" : (crackStage == 1 ? "Retak" : "Hampir Menetas!");
        prompt = $"[E] Periksa Telur Kura-kura ({eggCount} butir • {stageTxt})";
    }

    private static void EnsureEggMaterials()
    {
        if (matEggWhole != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        matEggWhole  = MakeEggMat(lit, "M_TurtleEgg_Whole",  new Color(0.92f, 0.94f, 0.84f));
        matEggCrack1 = MakeEggMat(lit, "M_TurtleEgg_Crack1", new Color(0.80f, 0.90f, 0.78f));
        matEggCrack2 = MakeEggMat(lit, "M_TurtleEgg_Crack2", new Color(0.62f, 0.86f, 0.68f));
        matNestSand  = MakeEggMat(lit, "M_TurtleEgg_Nest",   new Color(0.84f, 0.72f, 0.44f));
    }

    private static Material MakeEggMat(Shader sh, string name, Color col)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
        return m;
    }
}
