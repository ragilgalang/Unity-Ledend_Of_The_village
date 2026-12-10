using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem Kelaparan (Hunger) Pemain Legenda Desa Eldara.
/// - Terpasang otomatis pada objek Player di seluruh scene gameplay (tidak perlu setup manual di Scene).
/// - Nilai 0..100 (10 ikon paha panggang; setiap 10 poin = 1 ikon penuh, 5 poin = setengah ikon).
/// - Berkurang realistis sesuai aktivitas (diam lambat, berjalan, berlari/sprint, memanjat tangga, berenang, bertarung).
/// - Jika kenyang (>= 80%), memulihkan HP secara perlahan seperti Minecraft.
/// - Jika sangat lapar (0%), mengurangi HP secara perlahan hingga batas 10 HP disertai peringatan.
/// </summary>
public class PlayerHunger : MonoBehaviour
{
    public static PlayerHunger Instance { get; private set; }

    private const string ResetPendingKey = "eldara_hunger_reset_pending";

    [Header("Pengaturan Kelaparan")]
    public float max = 100f;
    public float Current { get; private set; } = 100f;

    public float Normalized => max > 0f ? Mathf.Clamp01(Current / max) : 0f;
    public bool IsFull => Current >= max - 0.01f;
    public bool IsLow => Current <= max * 0.25f;
    public bool IsStarving => Current <= 0.01f;

    public event Action<float, float> OnChanged;

    private PlayerController playerController;
    private CharacterController characterController;
    private Health playerHealth;
    private Vector3 lastWorldPos;
    private bool hasLastPos;

    private float regenTimer = 0f;
    private float starveTimer = 0f;
    private float lastLowWarningTime = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoAttachOnSceneLoad()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        if (SceneManager.GetActiveScene().name != "MainMenu")
            EnsureOnPlayer();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu") return;
        EnsureOnPlayer();
    }

    /// <summary>Dipanggil saat memulai permainan baru dari Main Menu agar bar kelaparan kembali penuh.</summary>
    public static void RequestResetOnNewGame()
    {
        PlayerPrefs.SetInt(ResetPendingKey, 1);
        PlayerPrefs.Save();
        if (Instance != null) Instance.ResetToFull();
    }

    public static PlayerHunger EnsureOnPlayer()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<PlayerHunger>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        GameObject playerObj = null;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) playerObj = pc.gameObject;
        if (playerObj == null) playerObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (playerObj == null) return null;

        Instance = playerObj.GetComponent<PlayerHunger>();
        if (Instance == null) Instance = playerObj.AddComponent<PlayerHunger>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        playerController = GetComponent<PlayerController>();
        characterController = GetComponent<CharacterController>();
        playerHealth = GetComponent<Health>();

        Current = max;
        if (PlayerPrefs.GetInt(ResetPendingKey, 0) == 1)
        {
            PlayerPrefs.SetInt(ResetPendingKey, 0);
            PlayerPrefs.Save();
            Current = max;
        }
    }

    private void Start()
    {
        if (playerHealth == null) playerHealth = GetComponent<Health>();
        if (playerController == null) playerController = GetComponent<PlayerController>();
        if (characterController == null) characterController = GetComponent<CharacterController>();

        lastWorldPos = transform.position;
        hasLastPos = true;
        OnChanged?.Invoke(Current, max);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        if (Time.timeScale <= 0.001f) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Mode Kreatif / Damai: bar lapar selalu penuh dan HP pulih otomatis tanpa mengurangi lapar
        if (EldaraWorldStore.IsCreativeMode || EldaraWorldStore.IsPeacefulMode)
        {
            if (Current < max)
            {
                Current = max;
                OnChanged?.Invoke(Current, max);
            }
            if (playerHealth != null && !playerHealth.IsDead && playerHealth.Current < playerHealth.max)
            {
                regenTimer += dt;
                if (regenTimer >= 1.5f)
                {
                    regenTimer = 0f;
                    playerHealth.Heal(5f);
                }
            }
            return;
        }

        int diff = EldaraWorldStore.ActiveWorld != null ? EldaraWorldStore.ActiveWorld.difficulty : 2;
        float diffMult = diff switch
        {
            1 => 0.72f, // Mudah: berkurang perlahan
            3 => 1.35f, // Sulit: lebih cepat lapar
            _ => 1.00f  // Normal
        };

        // Hitung laju pengurangan lapar berdasarkan tingkat aktivitas nyata pemain:
        // Diam = 0, Berjalan santai = sangat lambat, Lari Cepat (Sprint) = cepat habis (ala Minecraft)
        float horizontalSpeed = 0f;
        if (hasLastPos)
        {
            Vector3 delta = transform.position - lastWorldPos;
            delta.y = 0f;
            horizontalSpeed = delta.magnitude / Mathf.Max(0.0001f, dt);
        }
        lastWorldPos = transform.position;
        hasLastPos = true;

        bool isSprinting = playerController != null && playerController.IsSprinting;
        float drainPerSec = 0f;
        if (playerController != null && playerController.IsClimbingLadder)
        {
            drainPerSec = isSprinting ? 0.26f : 0.09f;
        }
        else if (playerController != null && playerController.isSwimming)
        {
            drainPerSec = isSprinting ? 0.28f : 0.09f;
        }
        else if (isSprinting && horizontalSpeed > 1.2f)
        {
            drainPerSec = 0.36f; // Berlari cepat menguras stamina/lapar jauh lebih cepat
        }
        else if (horizontalSpeed > 0.45f)
        {
            drainPerSec = 0.025f; // Berjalan santai di mode Normal sangat hemat lapar
        }
        drainPerSec *= diffMult;

        if (Current > 0f)
        {
            float prev = Current;
            Current = Mathf.Max(0f, Current - drainPerSec * dt);
            if (!Mathf.Approximately(prev, Current))
                OnChanged?.Invoke(Current, max);

            // Peringatan lembut saat kelaparan menembus <= 20%
            if (prev > max * 0.20f && Current <= max * 0.20f && Time.time - lastLowWarningTime > 45f)
            {
                lastLowWarningTime = Time.time;
                InventoryUI.ShowToast("<color=#FFAE52>Perutmu mulai lapar!</color> Makan roti, ikan, atau ramuan.");
            }
        }

        // 1. Regenerasi HP alami saat kenyang (>= 80%) jika aturan Regenerasi Alami aktif
        if (playerHealth != null && !playerHealth.IsDead)
        {
            if (EldaraWorldStore.AllowNaturalRegen && Current >= max * 0.80f && playerHealth.Current < playerHealth.max)
            {
                regenTimer += dt;
                if (regenTimer >= 2.6f)
                {
                    regenTimer = 0f;
                    playerHealth.Heal(3f);
                    Consume(1.2f);
                }
            }
            else
            {
                regenTimer = 0f;
            }

            // 2. Kelaparan ekstrem (0%): kurangi HP perlahan sesuai tingkat kesulitan
            float starveFloor = diff == 1 ? 50f : (diff >= 3 ? 2f : 5f);
            if (IsStarving && playerHealth.Current > starveFloor)
            {
                starveTimer += dt;
                if (starveTimer >= 4.5f)
                {
                    starveTimer = 0f;
                    float dmg = Mathf.Min(3f, playerHealth.Current - starveFloor);
                    if (dmg > 0f) playerHealth.Damage(dmg);
                    if (Time.time - lastLowWarningTime > 30f)
                    {
                        lastLowWarningTime = Time.time;
                        InventoryUI.ShowToast("<color=#FF6060>Kamu kelaparan!</color> Segera makan untuk mengisi tenaga.");
                    }
                }
            }
            else
            {
                starveTimer = 0f;
            }
        }
    }

    public void Restore(float amount)
    {
        if (amount <= 0f) return;
        float prev = Current;
        Current = Mathf.Min(max, Current + amount);
        if (!Mathf.Approximately(prev, Current))
            OnChanged?.Invoke(Current, max);
    }

    public void Consume(float amount)
    {
        if (amount <= 0f || EldaraWorldStore.IsCreativeMode || EldaraWorldStore.IsPeacefulMode) return;
        int diff = EldaraWorldStore.ActiveWorld != null ? EldaraWorldStore.ActiveWorld.difficulty : 2;
        float mult = diff == 1 ? 0.65f : (diff >= 3 ? 1.15f : 0.80f);
        float prev = Current;
        Current = Mathf.Max(0f, Current - amount * mult);
        if (!Mathf.Approximately(prev, Current))
            OnChanged?.Invoke(Current, max);
    }

    public void SetHunger(float value)
    {
        Current = Mathf.Clamp(value, 0f, max);
        OnChanged?.Invoke(Current, max);
    }

    public void ResetToFull()
    {
        Current = max;
        regenTimer = 0f;
        starveTimer = 0f;
        OnChanged?.Invoke(Current, max);
    }
}
