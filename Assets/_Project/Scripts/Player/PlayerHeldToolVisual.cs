using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem Visual Tangan & Alat 3D Realistis untuk Pemain (Ki Wira):
/// - Orang Pertama (1st-Person): Menampilkan lengan kanan realistis berseragam Ki Wira
///   (lengan tunik biru tua berlis emas, gelang kulit, telapak tangan, ibu jari, dan 4 jari artikulasi)
///   yang SELALU aktif termasuk saat tangan kosong! Lengkap dengan ayunan jalan figure-8,
///   inersia gerak mouse, animasi ganti slot, dan 7 kurva animasi aksi 3-fase
///   (Tebang Kayu, Tambang Batu, Mencangkul, Menanam Benih, Tebasan Pedang Bergantian, Tinju, Makan)
///   plus tangan kiri khusus saat menarik Busur Pemburu!
/// - Orang Ketiga (3rd-Person): Memasang model alat/item 3D langsung ke telapak tangan kanan Ki Wira.
/// </summary>
public class PlayerHeldToolVisual : MonoBehaviour
{
    private Transform thirdPersonHand;
    private Transform thirdPersonRoot;

    // Rig 1st-Person (menempel pada Camera.main)
    private Transform fpPivot;         // root inersia + walk bob + equip dip
    private Transform fpRightArmRoot;  // lengan kanan (beranimasi 7 gaya aksi)
    private Transform fpRightGrip;     // soket alat di dalam genggaman telapak kanan
    private Transform fpLeftArmRoot;   // lengan kiri (tampil saat menarik busur)
    private Transform fpLeftBowSocket; // soket busur di tangan kiri (1st-person)
    private readonly Transform[] fpFingers = new Transform[4];
    private Transform fpThumb;

    private GameObject active3pModel;
    private GameObject active1pModel;
    private GameObject nockedArrow3p;
    private GameObject nockedArrow1p;

    private string currentShownItemId = "__UNINIT__";

    // State Animasi Aksi 3-Fase
    private PlayerActionStyle activeStyle = PlayerActionStyle.Punch;
    private float swingTimer = 0f;
    private float swingDuration = 0.34f;
    private bool slashFlip = false;

    // Smooth Equip Swap, Walk Bob & Mouse Look Inertia
    private float equipTimer = 0f;
    private const float EquipDuration = 0.22f;
    private float walkPhase = 0f;
    private Vector2 mouseSwaySmoothed;

    // Shared Materials (selaras dengan palet KiWiraBuilder!)
    private static Material skinMat;
    private static Material sleeveMat;
    private static Material goldTrimMat;
    private static Material bracerCreamMat;
    private static Material leatherMat;
    private static Material woodMat;
    private static Material ironMat;
    private static Material crystalMat;
    private static Material goldMat;
    private static Material stringMat;
    private static Material flameMat;
    private static Material breadMat;
    private static Material appleMat;
    private static Material leafMat;
    private static Material stoneMat;
    private static Material waterMat;
    private static Material potionMat;
    private static Material seedMat;
    private static Material saplingOakMat;
    private static Material saplingPineMat;
    private static Material saplingBirchBarkMat;
    private static Material saplingAutumnMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoAttach()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (SceneManager.GetActiveScene().name != "MainMenu") EnsureOnPlayer();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu") return;
        EnsureOnPlayer();
    }

    public static PlayerHeldToolVisual EnsureOnPlayer()
    {
        if (!Application.isPlaying) return null;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc == null) return null;
        var comp = pc.GetComponent<PlayerHeldToolVisual>();
        if (comp == null) comp = pc.gameObject.AddComponent<PlayerHeldToolVisual>();
        return comp;
    }

    public void TriggerSwing(PlayerActionStyle style = PlayerActionStyle.Punch)
    {
        activeStyle = style;
        swingDuration = KiWiraIdle.GetDurationForStyle(style);
        swingTimer = swingDuration;
        if (style == PlayerActionStyle.SwordSlash) slashFlip = !slashFlip;
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return;

        EnsureSockets();

        string heldId = HotbarHUD.Instance != null ? (HotbarHUD.Instance.SelectedItemId ?? "") : "";
        if (heldId != currentShownItemId)
        {
            currentShownItemId = heldId;
            equipTimer = EquipDuration;
            RebuildModels(currentShownItemId);
        }

        bool isFirstPerson = CameraRig.Instance != null && CameraRig.Instance.IsFirstPerson;
        bool hideAll =
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen);

        if (thirdPersonRoot != null)
            thirdPersonRoot.gameObject.SetActive(!hideAll && !isFirstPerson && !string.IsNullOrEmpty(currentShownItemId));

        if (fpPivot != null)
            fpPivot.gameObject.SetActive(!hideAll && isFirstPerson && !EldaraVideoSettings.HideHand);

        float dt = Time.deltaTime;
        if (swingTimer > 0f) swingTimer = Mathf.Max(0f, swingTimer - dt);
        if (equipTimer > 0f) equipTimer = Mathf.Max(0f, equipTimer - dt);

        bool holdingBow = EldaraMinecraftCatalog.IsRangedBow(currentShownItemId);
        bool drawingBow = PlayerCombat.Instance != null && PlayerCombat.Instance.IsDrawingBow;
        float bowCharge = drawingBow ? PlayerCombat.Instance.BowCharge01 : 0f;

        if (nockedArrow3p != null) nockedArrow3p.SetActive(drawingBow);
        if (nockedArrow1p != null)
        {
            nockedArrow1p.SetActive(drawingBow);
            if (drawingBow)
                nockedArrow1p.transform.localPosition = new Vector3(0f, 0.02f, Mathf.Lerp(0.10f, -0.22f, bowCharge));
        }

        if (fpPivot != null && fpPivot.gameObject.activeSelf)
        {
            AnimateFirstPersonArms(dt, holdingBow, drawingBow, bowCharge);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ANIMASI 1ST-PERSON REALISTIS (BREATH, FIGURE-8 BOB, SWAY, 7 GAYA AKSI)
    // ─────────────────────────────────────────────────────────────────────────
    private void AnimateFirstPersonArms(float dt, bool holdingBow, bool drawingBow, float bowCharge)
    {
        // 1. Napas halus & ayunan jalan figure-8 alami
        var cc = GetComponent<CharacterController>();
        float horizSpd = 0f;
        if (cc != null)
        {
            Vector3 v = cc.velocity; v.y = 0f;
            horizSpd = v.magnitude;
        }
        bool walking = horizSpd > 0.25f && (cc == null || cc.isGrounded);
        bool sprinting = walking && horizSpd > 5.2f;

        if (walking)
            walkPhase += dt * (sprinting ? 11.5f : 8.2f);

        float bobScale = walking ? (sprinting ? 1.35f : 0.85f) * (drawingBow ? 0.25f : 1f) : 0f;
        float bobX = Mathf.Cos(walkPhase) * 0.014f * bobScale;
        float bobY = Mathf.Abs(Mathf.Sin(walkPhase)) * -0.018f * bobScale;
        float breathY = Mathf.Sin(Time.time * 1.75f) * 0.0055f;

        // 2. Inersia halus mengikuti putaran mouse (FPS weapon lag)
        Vector2 targetSway = Vector2.zero;
        if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null && Time.timeScale > 0.001f)
        {
            Vector2 md = Mouse.current.delta.ReadValue();
            targetSway = new Vector2(
                Mathf.Clamp(-md.x * 0.0016f, -0.032f, 0.032f),
                Mathf.Clamp(-md.y * 0.0014f, -0.026f, 0.026f));
        }
        mouseSwaySmoothed = Vector2.Lerp(mouseSwaySmoothed, targetSway, 1f - Mathf.Exp(-10f * dt));

        // 3. Animasi turun-naik saat mengganti slot Hotbar
        float equipDip = equipTimer > 0f ? Mathf.Sin((equipTimer / EquipDuration) * Mathf.PI) * -0.14f : 0f;

        fpPivot.localPosition = new Vector3(bobX + mouseSwaySmoothed.x, bobY + breathY + mouseSwaySmoothed.y + equipDip, 0f);
        fpPivot.localRotation = Quaternion.Euler(-mouseSwaySmoothed.y * 120f, mouseSwaySmoothed.x * 160f, mouseSwaySmoothed.x * 95f);

        // 4. Tangan Kiri (hanya naik saat memegang Busur Pemburu!)
        if (fpLeftArmRoot != null)
        {
            fpLeftArmRoot.gameObject.SetActive(holdingBow);
            if (holdingBow)
            {
                Vector3 bowBasePos = new Vector3(-0.24f + bowCharge * 0.10f, -0.19f + bowCharge * 0.05f, 0.50f - bowCharge * 0.04f);
                Quaternion bowBaseRot = Quaternion.Euler(4f - bowCharge * 3f, 12f - bowCharge * 8f, -10f + bowCharge * 10f);
                fpLeftArmRoot.localPosition = Vector3.Lerp(fpLeftArmRoot.localPosition, bowBasePos, 1f - Mathf.Exp(-16f * dt));
                fpLeftArmRoot.localRotation = Quaternion.Slerp(fpLeftArmRoot.localRotation, bowBaseRot, 1f - Mathf.Exp(-16f * dt));
            }
        }

        // 5. Tangan Kanan (Pose Memanah / 7 Gaya Aksi / Pose Siaga)
        if (fpRightArmRoot == null) return;

        bool hasItem = !string.IsNullOrEmpty(currentShownItemId);

        if (holdingBow)
        {
            // Saat memegang busur: tangan kanan berada di samping tali busur lalu menarik ke pipi saat charge
            Vector3 restBowR = new Vector3(0.24f - bowCharge * 0.14f, -0.24f + bowCharge * 0.08f, 0.42f - bowCharge * 0.22f);
            Quaternion restBowRot = Quaternion.Euler(8f + bowCharge * 10f, -24f - bowCharge * 18f, 16f + bowCharge * 18f);
            fpRightArmRoot.localPosition = Vector3.Lerp(fpRightArmRoot.localPosition, restBowR, 1f - Mathf.Exp(-18f * dt));
            fpRightArmRoot.localRotation = Quaternion.Slerp(fpRightArmRoot.localRotation, restBowRot, 1f - Mathf.Exp(-18f * dt));
            ApplyFingerCurl(drawingBow ? 0.92f : 0.45f, dt);
            return;
        }

        // Pose dasar tangan kanan (sedikit lebih rendah & alami saat tangan kosong vs memegang alat)
        Vector3 basePos = hasItem ? new Vector3(0.32f, -0.27f, 0.50f) : new Vector3(0.30f, -0.30f, 0.46f);
        Vector3 baseRot = hasItem ? new Vector3(10f, -14f, 6f) : new Vector3(16f, -22f, 10f);

        Vector3 actPos = Vector3.zero;
        Vector3 actRot = Vector3.zero;
        float fingerCurl = hasItem ? 0.92f : 0.28f;

        if (swingTimer > 0f)
        {
            float u = 1f - (swingTimer / Mathf.Max(0.05f, swingDuration));
            EvaluateFirstPersonAction(activeStyle, u, slashFlip, out actPos, out actRot, out float actionCurl);
            if (!hasItem || activeStyle == PlayerActionStyle.PlantSeed)
                fingerCurl = actionCurl;
        }

        fpRightArmRoot.localPosition = basePos + actPos;
        fpRightArmRoot.localRotation = Quaternion.Euler(baseRot + actRot);
        ApplyFingerCurl(fingerCurl, dt);
    }

    private void ApplyFingerCurl(float targetCurl01, float dt)
    {
        float k = 1f - Mathf.Exp(-18f * dt);
        float targetAngle = Mathf.Lerp(16f, 76f, Mathf.Clamp01(targetCurl01));
        for (int i = 0; i < fpFingers.Length; i++)
        {
            if (fpFingers[i] == null) continue;
            Quaternion goal = Quaternion.Euler(targetAngle + i * 3f, 0f, 0f);
            fpFingers[i].localRotation = Quaternion.Slerp(fpFingers[i].localRotation, goal, k);
        }
        if (fpThumb != null)
        {
            Quaternion thumbGoal = Quaternion.Euler(Mathf.Lerp(10f, 44f, targetCurl01), Mathf.Lerp(-24f, -48f, targetCurl01), -18f);
            fpThumb.localRotation = Quaternion.Slerp(fpThumb.localRotation, thumbGoal, k);
        }
    }

    private static void EvaluateFirstPersonAction(
        PlayerActionStyle style, float u, bool flip,
        out Vector3 posOff, out Vector3 rotOff, out float fingerCurl)
    {
        posOff = Vector3.zero;
        rotOff = Vector3.zero;
        fingerCurl = 0.90f;

        switch (style)
        {
            case PlayerActionStyle.ChopWood:
            {
                // Tarik kanan-atas -> tebas diagonal menyamping kuat ke kiri-depan -> pantul kayu -> pulih
                if (u < 0.28f)
                {
                    float t = SmoothOut(u / 0.28f);
                    posOff = Vector3.Lerp(Vector3.zero, new Vector3(0.11f, 0.12f, -0.06f), t);
                    rotOff = Vector3.Lerp(Vector3.zero, new Vector3(-28f, 26f, -34f), t);
                }
                else if (u < 0.52f)
                {
                    float t = EaseInOutFast((u - 0.28f) / 0.24f);
                    posOff = Vector3.Lerp(new Vector3(0.11f, 0.12f, -0.06f), new Vector3(-0.22f, -0.08f, 0.14f), t);
                    rotOff = Vector3.Lerp(new Vector3(-28f, 26f, -34f), new Vector3(36f, -54f, 46f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.52f) / 0.48f);
                    float recoil = Mathf.Sin(Mathf.Clamp01((u - 0.52f) / 0.16f) * Mathf.PI);
                    posOff = Vector3.Lerp(new Vector3(-0.22f + recoil * 0.04f, -0.08f + recoil * 0.03f, 0.14f - recoil * 0.05f), Vector3.zero, t);
                    rotOff = Vector3.Lerp(new Vector3(36f - recoil * 12f, -54f + recoil * 10f, 46f), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.MineRock:
            {
                // Angkat beliung tinggi di atas -> ayun vertikal tajam menghantam batu -> hentakan balik batu -> pulih
                if (u < 0.32f)
                {
                    float t = SmoothOut(u / 0.32f);
                    posOff = Vector3.Lerp(Vector3.zero, new Vector3(0.03f, 0.19f, -0.08f), t);
                    rotOff = Vector3.Lerp(Vector3.zero, new Vector3(-54f, 8f, -10f), t);
                }
                else if (u < 0.54f)
                {
                    float t = EaseInOutFast((u - 0.32f) / 0.22f);
                    posOff = Vector3.Lerp(new Vector3(0.03f, 0.19f, -0.08f), new Vector3(-0.08f, -0.14f, 0.16f), t);
                    rotOff = Vector3.Lerp(new Vector3(-54f, 8f, -10f), new Vector3(64f, -14f, 12f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.54f) / 0.46f);
                    float kick = Mathf.Sin(Mathf.Clamp01((u - 0.54f) / 0.16f) * Mathf.PI);
                    posOff = Vector3.Lerp(new Vector3(-0.08f, -0.14f + kick * 0.06f, 0.16f - kick * 0.06f), Vector3.zero, t);
                    rotOff = Vector3.Lerp(new Vector3(64f - kick * 22f, -14f, 12f), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.TillFarm:
            {
                // Angkat cangkul -> tancapkan turun ke tanah -> tarik mundur menggali galur -> pulih
                if (u < 0.26f)
                {
                    float t = SmoothOut(u / 0.26f);
                    posOff = Vector3.Lerp(Vector3.zero, new Vector3(0.02f, 0.14f, 0.02f), t);
                    rotOff = Vector3.Lerp(Vector3.zero, new Vector3(-36f, 6f, -6f), t);
                }
                else if (u < 0.54f)
                {
                    float t = EaseInOutFast((u - 0.26f) / 0.28f);
                    posOff = Vector3.Lerp(new Vector3(0.02f, 0.14f, 0.02f), new Vector3(-0.06f, -0.16f, 0.16f), t);
                    rotOff = Vector3.Lerp(new Vector3(-36f, 6f, -6f), new Vector3(58f, -12f, 8f), t);
                }
                else if (u < 0.76f)
                {
                    float t = SmoothInOut((u - 0.54f) / 0.22f);
                    posOff = Vector3.Lerp(new Vector3(-0.06f, -0.16f, 0.16f), new Vector3(-0.04f, -0.12f, -0.05f), t);
                    rotOff = Vector3.Lerp(new Vector3(58f, -12f, 8f), new Vector3(40f, -16f, 10f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.76f) / 0.24f);
                    posOff = Vector3.Lerp(new Vector3(-0.04f, -0.12f, -0.05f), Vector3.zero, t);
                    rotOff = Vector3.Lerp(new Vector3(40f, -16f, 10f), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.PlantSeed:
            {
                // Jari terbuka lembut menabur benih ke depan bawah
                float arc = Mathf.Sin(u * Mathf.PI);
                posOff = new Vector3(-0.10f * arc, -0.08f * arc, 0.15f * arc);
                rotOff = new Vector3(32f * arc, -18f * arc, -20f * arc);
                fingerCurl = Mathf.Lerp(0.40f, 0.05f, arc);
                break;
            }

            case PlayerActionStyle.SwordSlash:
            {
                // Tebasan silang bergantian (kanan->kiri & kiri->kanan)
                float dir = flip ? -1f : 1f;
                if (u < 0.22f)
                {
                    float t = SmoothOut(u / 0.22f);
                    posOff = Vector3.Lerp(Vector3.zero, new Vector3(0.14f * dir, 0.09f, -0.05f), t);
                    rotOff = Vector3.Lerp(Vector3.zero, new Vector3(-18f, 34f * dir, -40f * dir), t);
                }
                else if (u < 0.54f)
                {
                    float t = EaseInOutFast((u - 0.22f) / 0.32f);
                    posOff = Vector3.Lerp(new Vector3(0.14f * dir, 0.09f, -0.05f), new Vector3(-0.28f * dir, -0.10f, 0.14f), t);
                    rotOff = Vector3.Lerp(new Vector3(-18f, 34f * dir, -40f * dir), new Vector3(28f, -64f * dir, 56f * dir), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.54f) / 0.46f);
                    posOff = Vector3.Lerp(new Vector3(-0.28f * dir, -0.10f, 0.14f), Vector3.zero, t);
                    rotOff = Vector3.Lerp(new Vector3(28f, -64f * dir, 56f * dir), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.EatFood:
            {
                // Angkat makanan ke tengah bawah dekat mulut + 2 gerakan gigit lembut
                float raise = Mathf.Sin(u * Mathf.PI);
                float chew = Mathf.Sin(u * Mathf.PI * 4f) * 0.022f * raise;
                posOff = new Vector3(-0.22f * raise, 0.09f * raise + chew, -0.08f * raise);
                rotOff = new Vector3(-24f * raise, -32f * raise, 24f * raise);
                fingerCurl = 0.78f;
                break;
            }

            default: // Punch (tangan kosong mengepal tajam ke depan!)
            {
                fingerCurl = 0.96f;
                if (u < 0.22f)
                {
                    float t = SmoothOut(u / 0.22f);
                    posOff = Vector3.Lerp(Vector3.zero, new Vector3(0.05f, -0.03f, -0.07f), t);
                    rotOff = Vector3.Lerp(Vector3.zero, new Vector3(8f, 14f, -12f), t);
                }
                else if (u < 0.50f)
                {
                    float t = EaseInOutFast((u - 0.22f) / 0.28f);
                    posOff = Vector3.Lerp(new Vector3(0.05f, -0.03f, -0.07f), new Vector3(-0.14f, 0.05f, 0.22f), t);
                    rotOff = Vector3.Lerp(new Vector3(8f, 14f, -12f), new Vector3(28f, -30f, 38f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.50f) / 0.50f);
                    posOff = Vector3.Lerp(new Vector3(-0.14f, 0.05f, 0.22f), Vector3.zero, t);
                    rotOff = Vector3.Lerp(new Vector3(28f, -30f, 38f), Vector3.zero, t);
                }
                break;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PEMBANGUNAN LENGAN 1ST-PERSON REALISTIS (SESUAI SERAGAM KI WIRA)
    // ─────────────────────────────────────────────────────────────────────────
    private void EnsureSockets()
    {
        EnsureMaterials();

        if (thirdPersonHand == null)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Lengan_Kanan") { thirdPersonHand = t; break; }
            }
        }

        if (thirdPersonHand != null && thirdPersonRoot == null)
        {
            var go = new GameObject("HeldToolSocket_3P");
            go.transform.SetParent(thirdPersonHand, false);
            go.transform.localPosition = new Vector3(0.12f, -0.55f, 0.10f);
            go.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
            thirdPersonRoot = go.transform;
        }

        Camera cam = Camera.main;
        if (cam != null && fpPivot == null)
        {
            // Bersihkan socket lama jika ada
            var oldSocket = cam.transform.Find("HeldToolSocket_1P");
            if (oldSocket != null) Destroy(oldSocket.gameObject);

            var pivotGo = new GameObject("FirstPersonArmPivot");
            pivotGo.transform.SetParent(cam.transform, false);
            pivotGo.transform.localPosition = Vector3.zero;
            pivotGo.transform.localRotation = Quaternion.identity;
            fpPivot = pivotGo.transform;

            BuildFirstPersonRightArm(fpPivot);
            BuildFirstPersonLeftArm(fpPivot);
        }
    }

    private void BuildFirstPersonRightArm(Transform parent)
    {
        var armGo = new GameObject("FP_RightArm");
        armGo.transform.SetParent(parent, false);
        armGo.transform.localPosition = new Vector3(0.30f, -0.30f, 0.46f);
        fpRightArmRoot = armGo.transform;

        // 1. Lengan baju tunik biru tua di belakang (-Z)
        Part(PrimitiveType.Capsule, fpRightArmRoot, new Vector3(0.05f, -0.10f, -0.30f), new Vector3(76f, -12f, 0f), new Vector3(0.108f, 0.18f, 0.102f), sleeveMat);
        // Lis emas batik di tepi lengan baju
        Part(PrimitiveType.Cylinder, fpRightArmRoot, new Vector3(0.025f, -0.06f, -0.16f), new Vector3(76f, -12f, 0f), new Vector3(0.105f, 0.020f, 0.100f), goldTrimMat);
        // 2. Pelindung lengan bawah (bracer krem + tali kulit khas Ki Wira)
        Part(PrimitiveType.Cylinder, fpRightArmRoot, new Vector3(0.012f, -0.032f, -0.08f), new Vector3(76f, -10f, 0f), new Vector3(0.084f, 0.080f, 0.078f), bracerCreamMat);
        Part(PrimitiveType.Cylinder, fpRightArmRoot, new Vector3(0.016f, -0.042f, -0.115f), new Vector3(76f, -10f, 0f), new Vector3(0.089f, 0.014f, 0.083f), leatherMat);
        Part(PrimitiveType.Cylinder, fpRightArmRoot, new Vector3(0.008f, -0.022f, -0.045f), new Vector3(76f, -10f, 0f), new Vector3(0.084f, 0.014f, 0.078f), leatherMat);
        // 3. Pergelangan & telapak tangan mulus realistis
        Part(PrimitiveType.Capsule, fpRightArmRoot, new Vector3(0.004f, -0.012f, -0.015f), new Vector3(76f, -8f, 0f), new Vector3(0.066f, 0.046f, 0.056f), skinMat);
        Part(PrimitiveType.Sphere,  fpRightArmRoot, new Vector3(0.00f, 0.002f, 0.036f), new Vector3(0f, 0f, 0f), new Vector3(0.082f, 0.052f, 0.096f), skinMat);
        // Punggung buku jari halus
        Part(PrimitiveType.Capsule, fpRightArmRoot, new Vector3(0.00f, 0.014f, 0.074f), new Vector3(0f, 0f, 90f), new Vector3(0.036f, 0.038f, 0.036f), skinMat);

        // 4. Ibu jari (opposable thumb) di sisi dalam kiri telapak
        var thumbPivot = new GameObject("FP_ThumbPivot");
        thumbPivot.transform.SetParent(fpRightArmRoot, false);
        thumbPivot.transform.localPosition = new Vector3(-0.040f, 0.004f, 0.036f);
        fpThumb = thumbPivot.transform;
        Part(PrimitiveType.Capsule, fpThumb, new Vector3(-0.014f, 0.002f, 0.026f), new Vector3(84f, -26f, 0f), new Vector3(0.025f, 0.030f, 0.024f), skinMat);

        // 5. 4 Jari artikulasi (telunjuk -> kelingking) yang menekuk menggenggam alat/tinju!
        float[] fingerX = { -0.027f, -0.009f, 0.009f, 0.026f };
        float[] fingerLen = { 0.034f, 0.038f, 0.035f, 0.028f };
        for (int i = 0; i < 4; i++)
        {
            var fPivot = new GameObject("FP_Finger_" + i);
            fPivot.transform.SetParent(fpRightArmRoot, false);
            fPivot.transform.localPosition = new Vector3(fingerX[i], 0.010f, 0.078f);
            fpFingers[i] = fPivot.transform;

            Part(PrimitiveType.Capsule, fPivot.transform, new Vector3(0f, 0f, fingerLen[i] * 0.72f),
                new Vector3(90f, 0f, 0f), new Vector3(0.020f, fingerLen[i], 0.019f), skinMat);
        }

        // 6. Soket pegangan alat tepat di tengah telapak tangan!
        var gripGo = new GameObject("FP_HandGripSocket");
        gripGo.transform.SetParent(fpRightArmRoot, false);
        gripGo.transform.localPosition = new Vector3(-0.006f, 0.014f, 0.062f);
        gripGo.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
        fpRightGrip = gripGo.transform;
    }

    private void BuildFirstPersonLeftArm(Transform parent)
    {
        var armGo = new GameObject("FP_LeftArm");
        armGo.transform.SetParent(parent, false);
        armGo.transform.localPosition = new Vector3(-0.24f, -0.19f, 0.50f);
        fpLeftArmRoot = armGo.transform;

        Part(PrimitiveType.Capsule, fpLeftArmRoot, new Vector3(-0.05f, -0.10f, -0.30f), new Vector3(76f, 12f, 0f), new Vector3(0.106f, 0.18f, 0.100f), sleeveMat);
        Part(PrimitiveType.Cylinder, fpLeftArmRoot, new Vector3(-0.025f, -0.06f, -0.16f), new Vector3(76f, 12f, 0f), new Vector3(0.102f, 0.020f, 0.098f), goldTrimMat);
        Part(PrimitiveType.Cylinder, fpLeftArmRoot, new Vector3(-0.012f, -0.032f, -0.08f), new Vector3(76f, 10f, 0f), new Vector3(0.082f, 0.080f, 0.076f), bracerCreamMat);
        Part(PrimitiveType.Sphere, fpLeftArmRoot, new Vector3(0.00f, 0.002f, 0.034f), Vector3.zero, new Vector3(0.078f, 0.052f, 0.090f), skinMat);

        var bowSock = new GameObject("FP_LeftBowSocket");
        bowSock.transform.SetParent(fpLeftArmRoot, false);
        bowSock.transform.localPosition = new Vector3(0.02f, 0.02f, 0.06f);
        fpLeftBowSocket = bowSock.transform;
        fpLeftArmRoot.gameObject.SetActive(false);
    }

    private void RebuildModels(string itemId)
    {
        if (active3pModel != null) Destroy(active3pModel);
        if (active1pModel != null) Destroy(active1pModel);
        active3pModel = null;
        active1pModel = null;
        nockedArrow3p = null;
        nockedArrow1p = null;

        if (string.IsNullOrEmpty(itemId)) return;

        EnsureMaterials();

        if (thirdPersonRoot != null)
        {
            active3pModel = BuildHeldItemMesh(itemId, thirdPersonRoot, out nockedArrow3p);
            if (active3pModel != null) active3pModel.transform.localScale = Vector3.one * 0.92f;
        }

        Transform target1pSocket = (EldaraMinecraftCatalog.IsRangedBow(itemId) && fpLeftBowSocket != null) ? fpLeftBowSocket : fpRightGrip;
        if (target1pSocket != null)
        {
            active1pModel = BuildHeldItemMesh(itemId, target1pSocket, out nockedArrow1p);
            if (active1pModel != null) active1pModel.transform.localScale = Vector3.one * 0.76f;
        }
    }

    private static GameObject BuildHeldItemMesh(string itemId, Transform parent, out GameObject nockedArrow)
    {
        nockedArrow = null;
        var root = new GameObject("Held_" + itemId);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;

        switch (itemId)
        {
            case "axe_iron":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.042f, 0.34f, 0.042f), woodMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.50f, 0.09f), Vector3.zero, new Vector3(0.034f, 0.19f, 0.22f), ironMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.50f, -0.04f), Vector3.zero, new Vector3(0.06f, 0.11f, 0.09f), ironMat);
                break;

            case "pickaxe_iron":
            case "pickaxe_crystal":
                Material headMat = itemId == "pickaxe_crystal" ? crystalMat : ironMat;
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.040f, 0.34f, 0.040f), woodMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.53f, 0.13f), new Vector3(22f, 0f, 0f), new Vector3(0.045f, 0.055f, 0.28f), headMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.53f, -0.13f), new Vector3(-22f, 0f, 0f), new Vector3(0.045f, 0.055f, 0.26f), headMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.07f, 0.09f, 0.09f), headMat);
                break;

            case "hoe_iron":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.038f, 0.36f, 0.038f), woodMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.56f, 0.10f), new Vector3(14f, 0f, 0f), new Vector3(0.045f, 0.055f, 0.22f), ironMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.48f, 0.19f), new Vector3(76f, 0f, 0f), new Vector3(0.085f, 0.035f, 0.16f), ironMat);
                break;

            case "sword_iron":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.042f, 0.11f, 0.042f), leatherMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.24f, 0.042f, 0.055f), goldMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.48f, 0f), Vector3.zero, new Vector3(0.068f, 0.64f, 0.022f), ironMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, -0.07f, 0f), Vector3.zero, new Vector3(0.065f, 0.065f, 0.065f), goldMat);
                break;

            case "bow_hunter":
            case "crossbow":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.22f, 0.07f), new Vector3(-24f, 0f, 0f), new Vector3(0.038f, 0.24f, 0.038f), woodMat);
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, -0.22f, 0.07f), new Vector3(24f, 0f, 0f), new Vector3(0.038f, 0.24f, 0.038f), woodMat);
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.0f, 0.15f), Vector3.zero, new Vector3(0.048f, 0.08f, 0.048f), itemId == "crossbow" ? ironMat : goldMat);
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.0f, -0.03f), Vector3.zero, new Vector3(0.008f, 0.42f, 0.008f), stringMat);
                var arrow = new GameObject("NockedArrow");
                arrow.transform.SetParent(root.transform, false);
                arrow.transform.localPosition = new Vector3(0f, 0.02f, 0.10f);
                Part(PrimitiveType.Cylinder, arrow.transform, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.018f, 0.30f, 0.018f), woodMat);
                Part(PrimitiveType.Cube, arrow.transform, new Vector3(0f, 0f, 0.31f), new Vector3(0f, 0f, 45f), new Vector3(0.045f, 0.045f, 0.09f), ironMat);
                arrow.SetActive(false);
                nockedArrow = arrow;
                break;

            case "mace":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.044f, 0.32f, 0.044f), EldaraGameplayFx.CreateLitMaterial(new Color(0.56f, 0.78f, 0.98f), 0.55f));
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.54f, 0f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), ironMat);
                break;

            case "shield":
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.14f, 0.06f), Vector3.zero, new Vector3(0.26f, 0.44f, 0.045f), woodMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.14f, 0.08f), Vector3.zero, new Vector3(0.11f, 0.16f, 0.05f), ironMat);
                break;

            case "torch":
            case "soul_torch":
            case "copper_torch":
            case "redstone_torch":
            {
                Color fCol = itemId == "soul_torch" ? new Color(0.28f, 0.88f, 1.0f)
                           : itemId == "copper_torch" ? new Color(0.28f, 0.94f, 0.55f)
                           : itemId == "redstone_torch" ? new Color(1.0f, 0.22f, 0.18f)
                           : new Color(1.0f, 0.68f, 0.18f);
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.05f, 0.24f, 0.05f), woodMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.11f, 0.16f, 0.11f),
                    itemId == "torch" ? flameMat : EldaraGameplayFx.CreateLitMaterial(fCol, 0.85f));
                break;
            }

            case "lantern":
            case "copper_lantern":
            {
                Material bodyM = itemId == "copper_lantern"
                    ? EldaraGameplayFx.CreateLitMaterial(new Color(0.86f, 0.48f, 0.24f), 0.55f)
                    : ironMat;
                Material glowM = EldaraGameplayFx.CreateLitMaterial(
                    itemId == "copper_lantern" ? new Color(0.32f, 0.94f, 0.58f) : new Color(1.0f, 0.78f, 0.26f), 0.85f);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.12f, 0.05f), Vector3.zero, new Vector3(0.13f, 0.18f, 0.13f), bodyM);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.12f, 0.05f), Vector3.zero, new Vector3(0.10f, 0.12f, 0.14f), glowM);
                break;
            }

            case "bread":
                Part(PrimitiveType.Capsule, root.transform, new Vector3(0f, 0.06f, 0.04f), new Vector3(0f, 20f, 75f), new Vector3(0.11f, 0.14f, 0.10f), breadMat);
                break;

            case "apple":
                Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.06f, 0.03f), Vector3.zero, new Vector3(0.13f, 0.12f, 0.13f), appleMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0.02f, 0.13f, 0.03f), new Vector3(0f, 0f, -24f), new Vector3(0.05f, 0.02f, 0.03f), leafMat);
                break;

            case "wheat_seeds":
                Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.02f, 0.04f, 0.03f), Vector3.zero, new Vector3(0.06f, 0.04f, 0.08f), seedMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3(0.03f, 0.05f, 0.05f), new Vector3(0f, 30f, 0f), new Vector3(0.055f, 0.04f, 0.075f), seedMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3(0.00f, 0.06f, 0.01f), new Vector3(0f, -20f, 0f), new Vector3(0.055f, 0.04f, 0.075f), leafMat);
                break;

            case "sapling":
            case "sapling_oak":
            case "sapling_pine":
            case "sapling_birch":
            case "sapling_autumn":
            case "sapling_jungle":
            case "sapling_date_palm":
            {
                Material stemM = itemId == "sapling_birch" ? saplingBirchBarkMat : woodMat;
                Material crownM = itemId switch
                {
                    "sapling_pine"      => saplingPineMat,
                    "sapling_autumn"    => saplingAutumnMat,
                    "sapling_jungle"    => leafMat,
                    "sapling_date_palm" => saplingOakMat,
                    _                   => saplingOakMat
                };
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.14f, 0.03f), Vector3.zero, new Vector3(0.036f, 0.15f, 0.036f), stemM);
                if (itemId == "sapling_pine")
                {
                    Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.25f, 0.03f), Vector3.zero, new Vector3(0.18f, 0.11f, 0.18f), crownM);
                    Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.34f, 0.03f), Vector3.zero, new Vector3(0.13f, 0.11f, 0.13f), crownM);
                    Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.42f, 0.03f), Vector3.zero, new Vector3(0.08f, 0.10f, 0.08f), crownM);
                }
                else
                {
                    Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.04f, 0.28f, 0.02f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.14f), crownM);
                    Part(PrimitiveType.Sphere, root.transform, new Vector3( 0.05f, 0.27f, 0.05f), Vector3.zero, new Vector3(0.13f, 0.11f, 0.13f), crownM);
                    Part(PrimitiveType.Sphere, root.transform, new Vector3( 0.00f, 0.34f, 0.03f), Vector3.zero, new Vector3(0.15f, 0.13f, 0.15f), crownM);
                }
                break;
            }

            case "cocoa_beans":
                Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.02f, 0.05f, 0.03f), new Vector3(0f, 15f, 12f), new Vector3(0.075f, 0.055f, 0.095f), leatherMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3( 0.03f, 0.06f, 0.05f), new Vector3(0f, -25f, -10f), new Vector3(0.070f, 0.050f, 0.090f), leatherMat);
                break;

            case "date_fruit":
                Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.025f, 0.05f, 0.03f), new Vector3(0f, 10f, 16f), new Vector3(0.068f, 0.092f, 0.068f), goldMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3( 0.030f, 0.055f, 0.045f), new Vector3(0f, -15f, -14f), new Vector3(0.065f, 0.088f, 0.065f), leatherMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3( 0.002f, 0.030f, 0.055f), new Vector3(12f, 0f, 0f), new Vector3(0.066f, 0.090f, 0.066f), leatherMat);
                break;

            case "melon_slice":
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.03f, 0.04f), new Vector3(10f, 15f, -8f), new Vector3(0.16f, 0.04f, 0.05f), leafMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.07f, 0.04f), new Vector3(10f, 15f, -8f), new Vector3(0.13f, 0.06f, 0.04f), appleMat);
                break;

            case "melon_seeds":
                Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.02f, 0.05f, 0.04f), new Vector3(0f, 12f, 20f), new Vector3(0.045f, 0.072f, 0.028f), seedMat);
                Part(PrimitiveType.Sphere, root.transform, new Vector3( 0.02f, 0.055f, 0.045f), new Vector3(0f, -15f, -16f), new Vector3(0.045f, 0.072f, 0.028f), leatherMat);
                break;

            case "bamboo":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.22f, 0.04f), new Vector3(8f, 0f, -6f), new Vector3(0.048f, 0.24f, 0.048f), saplingOakMat);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0.05f, 0.36f, 0.05f), new Vector3(0f, 10f, -32f), new Vector3(0.11f, 0.015f, 0.04f), leafMat);
                break;

            case "water_bucket":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.02f, 0.05f), Vector3.zero, new Vector3(0.17f, 0.11f, 0.17f), ironMat);
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.10f, 0.05f), Vector3.zero, new Vector3(0.15f, 0.02f, 0.15f), waterMat);
                break;

            case "health_potion":
                Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.05f, 0.03f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.13f), potionMat);
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.14f, 0.03f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.05f), woodMat);
                break;

            case "wood":
                Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.06f, 0.04f), new Vector3(0f, 0f, 90f), new Vector3(0.09f, 0.13f, 0.09f), woodMat);
                break;

            case "stone":
            case "iron_ore":
                Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.06f, 0.04f), new Vector3(12f, 25f, 0f), new Vector3(0.14f, 0.11f, 0.13f), stoneMat);
                break;

            case "gold_ingot":
            case "copper_ingot":
            case "iron_ingot":
            case "netherite_ingot":
                Color ingCol = itemId == "copper_ingot" ? new Color(0.86f, 0.46f, 0.24f)
                             : itemId == "iron_ingot" ? new Color(0.82f, 0.86f, 0.92f)
                             : itemId == "netherite_ingot" ? new Color(0.32f, 0.29f, 0.34f)
                             : new Color(0.98f, 0.82f, 0.20f);
                Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.05f, 0.04f), new Vector3(0f, 20f, 0f), new Vector3(0.16f, 0.06f, 0.09f),
                    itemId == "gold_ingot" ? goldMat : EldaraGameplayFx.CreateLitMaterial(ingCol, 0.55f));
                break;

            default:
                if (EldaraMinecraftCatalog.IsAxe(itemId))
                {
                    Material m = EldaraGameplayFx.CreateLitMaterial(EldaraMinecraftCatalog.GetTierMetalColor(itemId), 0.55f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.042f, 0.34f, 0.042f), woodMat);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.50f, 0.09f), Vector3.zero, new Vector3(0.034f, 0.19f, 0.22f), m);
                }
                else if (EldaraMinecraftCatalog.IsPickaxe(itemId))
                {
                    Material m = EldaraGameplayFx.CreateLitMaterial(EldaraMinecraftCatalog.GetTierMetalColor(itemId), 0.55f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.040f, 0.34f, 0.040f), woodMat);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.53f, 0.13f), new Vector3(22f, 0f, 0f), new Vector3(0.045f, 0.055f, 0.28f), m);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.53f, -0.13f), new Vector3(-22f, 0f, 0f), new Vector3(0.045f, 0.055f, 0.26f), m);
                }
                else if (EldaraMinecraftCatalog.IsShovel(itemId))
                {
                    Material m = EldaraGameplayFx.CreateLitMaterial(EldaraMinecraftCatalog.GetTierMetalColor(itemId), 0.55f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.038f, 0.34f, 0.038f), woodMat);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.11f, 0.16f, 0.032f), m);
                }
                else if (EldaraMinecraftCatalog.IsHoe(itemId))
                {
                    Material m = EldaraGameplayFx.CreateLitMaterial(EldaraMinecraftCatalog.GetTierMetalColor(itemId), 0.55f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.038f, 0.36f, 0.038f), woodMat);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.56f, 0.10f), new Vector3(14f, 0f, 0f), new Vector3(0.045f, 0.055f, 0.22f), m);
                }
                else if (EldaraMinecraftCatalog.IsSword(itemId))
                {
                    Material m = EldaraGameplayFx.CreateLitMaterial(EldaraMinecraftCatalog.GetTierMetalColor(itemId), 0.65f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.042f, 0.11f, 0.042f), leatherMat);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.24f, 0.042f, 0.055f), goldMat);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.48f, 0f), Vector3.zero, new Vector3(0.068f, 0.64f, 0.022f), m);
                }
                else if (EldaraMinecraftCatalog.IsSpear(itemId))
                {
                    Material m = EldaraGameplayFx.CreateLitMaterial(EldaraMinecraftCatalog.GetTierMetalColor(itemId), 0.65f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(0.036f, 0.52f, 0.036f), woodMat);
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.88f, 0f), new Vector3(0f, 45f, 0f), new Vector3(0.065f, 0.20f, 0.04f), m);
                }
                else
                {
                    var def = ItemDatabase.Get(itemId);
                    Color col = def != null ? def.iconColor : Color.gray;
                    Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.05f, 0.04f), Vector3.zero, new Vector3(0.11f, 0.08f, 0.12f), EldaraGameplayFx.CreateLitMaterial(col, 0.35f));
                }
                break;
        }

        return root;
    }

    private static void Part(PrimitiveType prim, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(prim);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        Destroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void EnsureMaterials()
    {
        if (skinMat == null)        skinMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.66f, 0.46f, 0.30f), 0.32f);
        if (sleeveMat == null)      sleeveMat      = EldaraGameplayFx.CreateLitMaterial(new Color(0.20f, 0.28f, 0.43f), 0.14f);
        if (goldTrimMat == null)    goldTrimMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.84f, 0.65f, 0.23f), 0.55f, 0.45f);
        if (bracerCreamMat == null) bracerCreamMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.80f, 0.75f, 0.61f), 0.18f);
        if (leatherMat == null)     leatherMat     = EldaraGameplayFx.CreateLitMaterial(new Color(0.35f, 0.23f, 0.13f), 0.36f);
        if (woodMat == null)        woodMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.56f, 0.35f, 0.17f), 0.22f);
        if (ironMat == null)        ironMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.80f, 0.85f, 0.92f), 0.65f, 0.78f);
        if (crystalMat == null)     crystalMat     = EldaraGameplayFx.CreateLitMaterial(new Color(0.28f, 0.92f, 0.92f), 0.85f, 0.35f);
        if (goldMat == null)        goldMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.94f, 0.76f, 0.26f), 0.72f, 0.82f);
        if (stringMat == null)      stringMat      = EldaraGameplayFx.CreateLitMaterial(new Color(0.94f, 0.90f, 0.82f), 0.10f);
        if (breadMat == null)       breadMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.82f, 0.56f, 0.24f), 0.18f);
        if (appleMat == null)       appleMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.88f, 0.16f, 0.18f), 0.60f);
        if (leafMat == null)        leafMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.28f, 0.72f, 0.24f), 0.22f);
        if (stoneMat == null)       stoneMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.54f, 0.56f, 0.60f), 0.15f);
        if (waterMat == null)       waterMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.68f, 0.96f), 0.85f);
        if (potionMat == null)          potionMat          = EldaraGameplayFx.CreateLitMaterial(new Color(0.94f, 0.18f, 0.28f), 0.82f);
        if (seedMat == null)            seedMat            = EldaraGameplayFx.CreateLitMaterial(new Color(0.82f, 0.86f, 0.34f), 0.22f);
        if (saplingOakMat == null)      saplingOakMat      = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.68f, 0.22f), 0.20f);
        if (saplingPineMat == null)     saplingPineMat     = EldaraGameplayFx.CreateLitMaterial(new Color(0.14f, 0.48f, 0.24f), 0.18f);
        if (saplingBirchBarkMat == null) saplingBirchBarkMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.86f, 0.84f, 0.78f), 0.18f);
        if (saplingAutumnMat == null)   saplingAutumnMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.92f, 0.48f, 0.12f), 0.22f);
        if (flameMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            flameMat = new Material(sh);
            Color fc = new Color(1.00f, 0.68f, 0.16f, 1f);
            if (flameMat.HasProperty("_BaseColor")) flameMat.SetColor("_BaseColor", fc);
            if (flameMat.HasProperty("_Color")) flameMat.SetColor("_Color", fc);
        }
    }

    private static float SmoothOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    private static float SmoothInOut(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float EaseInOutFast(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
}
