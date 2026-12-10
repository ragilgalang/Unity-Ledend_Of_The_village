using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Komponen Utama (MonoBehaviour) Hewan Ternak (Sapi, Domba, Babi, Ayam) untuk Desa Eldara.
/// Kode dipisah rapi per tanggung jawab menggunakan partial class agar mudah dicari & dijelaskan:
/// - EldaraLivestockAI.cs          : Identitas, statistik per spesies, lifecycle Awake/Start/Update, & tidur jarak jauh anti-lag.
/// - LivestockMovement.cs          : AI State Machine, pergerakan jalan/lari/merumput, sensor rintangan/bioma, & animasi sendi.
/// - LivestockInteractionCombat.cs : Interaksi [E] (perah susu, cukur wol, beri makan, elus), telur, damage, & drop daging/item.
/// - LivestockBiomeSpawner.cs      : Pemunculan kawanan di desa & seluruh bioma darat (kecuali Rawa & Lautan).
/// - EldaraLivestockWorldDirector.cs : Director spawn dinamis saat pemain menjelajah bioma jauh.
/// </summary>
public partial class EldaraLivestockAI : Interactable, IDamageable
{
    [Header("Identitas Ternak")]
    public LivestockSpecies species = LivestockSpecies.Cow;
    public int variantIndex = 0;
    public string displayName = "Sapi Desa";

    [Header("Statistik")]
    public float maxHealth = 40f;
    public float walkSpeed = 1.25f;
    public float fleeSpeed = 3.15f;
    public float turnSpeedDeg = 165f;
    public float wanderRadius = 11f;

    // Runtime state (dipakai bersama oleh LivestockMovement.cs & LivestockInteractionCombat.cs)
    private enum AIState { Idle, Wandering, Grazing, FollowingFood, Fleeing, Dying }
    private AIState state = AIState.Idle;

    private LivestockRigRefs rig;
    private Transform visualRigTransform;
    private CapsuleCollider bodyCollider;
    private Transform playerTransform;
    private MaterialPropertyBlock flashMpb;

    private float currentHealth;
    private Vector3 homePos;
    private Vector3 targetPos;
    private float currentSpeed;
    private float stateTimer;
    private float fleeTimer;
    private float hitFlashTimer;
    private float milkCooldown;
    private float eggTimer;
    private float eatBounceTimer;
    private float deathTimer;

    // Animasi prosedural
    private float gaitPhase;
    private float breathPhase;
    private float headPitch;
    private float headYaw;
    private float targetHeadYaw;
    private float earFlickTimer;
    private float earFlickPhase;
    private float wingFlapAmount;

    // Khusus Domba (pencukuran & pertumbuhan wol kembali)
    private bool isSheared;
    private float woolRegrowScale = 1f;
    private float shearRegrowCooldown;

    // Optimasi tidur jarak jauh agar ratusan ternak di seluruh bioma tetap 100% bebas lag!
    private bool isDormant;
    private float dormantCheckTimer;

    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

    public void Configure(LivestockSpecies sp, int variant, string customName = null)
    {
        species = sp;
        variantIndex = Mathf.Abs(variant);
        ApplySpeciesDefaults(customName);
        RebuildVisualRig();
    }

    private void ApplySpeciesDefaults(string customName = null)
    {
        switch (species)
        {
            case LivestockSpecies.Cow:
                displayName = string.IsNullOrEmpty(customName) ? "Sapi" : customName;
                maxHealth = 40f; walkSpeed = 1.25f; fleeSpeed = 3.20f; turnSpeedDeg = 145f; wanderRadius = 12f;
                break;
            case LivestockSpecies.Sheep:
                displayName = string.IsNullOrEmpty(customName) ? "Domba" : customName;
                maxHealth = 32f; walkSpeed = 1.15f; fleeSpeed = 3.00f; turnSpeedDeg = 165f; wanderRadius = 11f;
                break;
            case LivestockSpecies.Pig:
                displayName = string.IsNullOrEmpty(customName) ? "Babi" : customName;
                maxHealth = 35f; walkSpeed = 1.30f; fleeSpeed = 3.30f; turnSpeedDeg = 180f; wanderRadius = 10f;
                break;
            case LivestockSpecies.Chicken:
                displayName = string.IsNullOrEmpty(customName) ? "Ayam" : customName;
                maxHealth = 16f; walkSpeed = 1.05f; fleeSpeed = 3.15f; turnSpeedDeg = 230f; wanderRadius = 9f;
                break;
            case LivestockSpecies.Camel:
                displayName = string.IsNullOrEmpty(customName) ? "Unta Gurun" : customName;
                maxHealth = 52f; walkSpeed = 1.48f; fleeSpeed = 3.65f; turnSpeedDeg = 128f; wanderRadius = 16f;
                break;
        }
        currentHealth = maxHealth;
        RefreshPrompt();
    }

    private void Awake()
    {
        if (currentHealth <= 0f) ApplySpeciesDefaults(displayName);
        flashMpb = new MaterialPropertyBlock();
        breathPhase = Random.Range(0f, Mathf.PI * 2f);
        earFlickTimer = Random.Range(1.5f, 5.0f);
        eggTimer = Random.Range(85f, 185f);

        EnsureVisualRig();
    }

    private void Start()
    {
        homePos = transform.position;
        SnapToGround(instant: true);
        homePos.y = transform.position.y;
        state = AIState.Idle;
        stateTimer = Random.Range(1.2f, 4.0f);
        FindPlayer();
        RefreshPrompt();
    }

    public void RebuildVisualRig()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i);
            if (ch.name == "VisualRig")
            {
                if (Application.isPlaying) Destroy(ch.gameObject);
                else DestroyImmediate(ch.gameObject);
            }
        }
        rig = null;
        EnsureVisualRig();
    }

    private void EnsureVisualRig()
    {
        if (rig != null) return;

        Transform existing = transform.Find("VisualRig");
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }

        var rigGo = new GameObject("VisualRig");
        rigGo.transform.SetParent(transform, false);
        visualRigTransform = rigGo.transform;
        rig = EldaraLivestockMeshBuilder.BuildRig(species, variantIndex, rigGo.transform);

        bodyCollider = GetComponent<CapsuleCollider>();
        if (bodyCollider == null) bodyCollider = gameObject.AddComponent<CapsuleCollider>();
        bodyCollider.center = rig.colliderCenter;
        bodyCollider.radius = rig.colliderRadius;
        bodyCollider.height = rig.colliderHeight;
        bodyCollider.direction = 1;
    }

    private void FindPlayer()
    {
        if (playerTransform != null) return;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) playerTransform = pc.transform;
    }

    private void Update()
    {
        if (!EldaraLivestockSpawner.IsSceneEligible(SceneManager.GetActiveScene())) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerTransform == null) FindPlayer();

        // Optimasi performa global: tidurkan visual & AI ternak yang sangat jauh (> 132m) dari pemain
        if (playerTransform != null && state != AIState.Dying)
        {
            dormantCheckTimer -= dt;
            if (isDormant)
            {
                if (dormantCheckTimer > 0f) return;
                dormantCheckTimer = 0.65f;
                float sqrD = (transform.position - playerTransform.position).sqrMagnitude;
                if (sqrD > 118f * 118f) return;

                isDormant = false;
                if (visualRigTransform != null) visualRigTransform.gameObject.SetActive(true);
                SnapToGround(instant: true);
            }
            else if (dormantCheckTimer <= 0f)
            {
                dormantCheckTimer = 0.75f;
                float sqrD = (transform.position - playerTransform.position).sqrMagnitude;
                if (sqrD > 132f * 132f)
                {
                    isDormant = true;
                    currentSpeed = 0f;
                    if (visualRigTransform != null) visualRigTransform.gameObject.SetActive(false);
                    return;
                }
            }
        }

        if (milkCooldown > 0f) milkCooldown = Mathf.Max(0f, milkCooldown - dt);
        if (shearRegrowCooldown > 0f) shearRegrowCooldown = Mathf.Max(0f, shearRegrowCooldown - dt);
        if (eatBounceTimer > 0f) eatBounceTimer = Mathf.Max(0f, eatBounceTimer - dt);

        UpdateHitFlash(dt);

        if (state == AIState.Dying)
        {
            UpdateDying(dt);
            return;
        }

        // Ayam bertelur berkala (hanya saat pemain cukup dekat)
        if (species == LivestockSpecies.Chicken && playerTransform != null)
        {
            eggTimer -= dt;
            if (eggTimer <= 0f)
            {
                eggTimer = Random.Range(110f, 210f);
                if (Vector3.Distance(transform.position, playerTransform.position) <= 34f)
                {
                    LayEgg();
                }
            }
        }

        // Domba: animasi halus saat wol tumbuh kembali
        if (species == LivestockSpecies.Sheep && rig != null && rig.woolRoot != null)
        {
            float targetWool = isSheared ? 0f : 1f;
            if (!Mathf.Approximately(woolRegrowScale, targetWool))
            {
                woolRegrowScale = Mathf.MoveTowards(woolRegrowScale, targetWool, dt * 2.4f);
                rig.woolRoot.gameObject.SetActive(woolRegrowScale > 0.02f);
                rig.woolRoot.localScale = Vector3.one * Mathf.Max(0.01f, woolRegrowScale);
            }
        }

        UpdateAIState(dt);
        UpdateMovement(dt);
        SnapToGround(instant: false);
        UpdateProceduralAnimation(dt);

        // Perbarui teks prompt [E] secara ringan bila pemain berada di dekat ternak
        if (playerTransform != null && (playerTransform.position - transform.position).sqrMagnitude <= 25f)
            RefreshPrompt();
    }
}
