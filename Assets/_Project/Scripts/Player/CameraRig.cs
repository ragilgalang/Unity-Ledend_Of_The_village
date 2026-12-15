using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public enum CameraMode { FirstPerson, ThirdBack, ThirdFront }

[RequireComponent(typeof(Camera))]
public class CameraRig : MonoBehaviour
{
    public static CameraRig Instance { get; private set; }

    [Header("Target")]
    [SerializeField] Transform target;                 // objek Player
    [SerializeField] Renderer[] playerRenderers;       // semua mesh model pemain

    [Header("Kontrol")]
    [SerializeField] CameraMode startMode = CameraMode.ThirdBack;
    [SerializeField] float sensitivity = 0.12f;
    [SerializeField] float smoothSpeed = 32f;          // smoothing rotasi mouse agar bebas stutter
    [SerializeField] float minPitch = -70f, maxPitch = 70f;
    [SerializeField] float transitionSpeed = 10f;

    [Header("Orang Pertama")]
    [SerializeField] float fpHeight = 1.65f;
    [SerializeField] float fpFov = 75f;

    [Header("Orang Ketiga")]
    [SerializeField] float tpHeight = 1.6f;
    [SerializeField] float backDistance = 4.5f;
    [SerializeField] float frontDistance = 3.5f;
    [SerializeField] float tpFov = 60f;

    [Header("Tabrakan Kamera")]
    [SerializeField] LayerMask collisionMask = ~0;     // di-filter otomatis dari layer pemain & non-solid
    [SerializeField] float collisionRadius = 0.22f;

    public CameraMode Mode { get; private set; }
    public bool IsFirstPerson => Mode == CameraMode.FirstPerson;
    public float AimYaw => yaw;                        // arah hadap/gerak pemain
    public float Sensitivity { get => sensitivity; set => sensitivity = value; }

    Camera cam;
    float yaw, pitch = 12f;
    float targetYaw, targetPitch = 12f;
    float curHeight, curDistance, curFov, yawOffset;
    float aimZoomOffset;
    bool lastHideRenderers = false;
    bool cutsceneOverrideActive = false;
    Vector3 cutsceneCamPos;
    Quaternion cutsceneCamRot;
    float cutsceneFov = 54f;
    Vector2 pendingMouseDelta;
    readonly RaycastHit[] collisionHits = new RaycastHit[16];

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
    }

    void Start()
    {
        if (PlayerPrefs.HasKey("eldara_cam_sensitivity"))
            sensitivity = PlayerPrefs.GetFloat("eldara_cam_sensitivity", sensitivity);
        if (PlayerPrefs.HasKey("eldara_cam_mode"))
            startMode = (CameraMode)PlayerPrefs.GetInt("eldara_cam_mode", (int)startMode);

        if (!target)
        {
            var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p) target = p.transform;
        }
        if (target)
        {
            yaw = target.eulerAngles.y;
            targetYaw = yaw;
        }
        targetPitch = pitch;

        Mode = startMode;
        curHeight = TargetHeight();
        curDistance = TargetDistance();
        curFov = TargetFov();
        yawOffset = TargetYawOffset();
        ApplyRenderers(true);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (!EldaraSettingsPanelUI.IsRebindingKey && !EldaraCommandConsoleUI.IsAnyOpen && !EldaraWorldMapUI.IsFullMapOpen && Time.timeScale > 0.001f &&
            EldaraInputBindings.WasPressedThisFrame(ControlAction.TogglePerspective))
        {
            CycleMode();
        }

        // Kunci kursor saat pemain mengklik layar game jika kursor belum terkunci (hanya jika gameplay aktif, bukan pause/dialog/command/tombol HUD)
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            bool pointerOnUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!pointerOnUi && Time.timeScale > 0.001f &&
                (DialogueManager.Instance == null || !DialogueManager.Instance.IsActive) &&
                (InventoryUI.Instance == null || !InventoryUI.Instance.IsOpen) &&
                (EldaraCraftingUI.Instance == null || !EldaraCraftingUI.Instance.IsOpen) &&
                !EldaraCommandConsoleUI.IsAnyOpen &&
                !EldaraWorldMapUI.IsFullMapOpen &&
                !MissionDirectionGuideHUD.IsJournalOpen &&
                !EldaraWitchHouseAndShop.IsShopOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
        // Akumulasi delta mouse di Update agar sinkron penuh dengan polling Input System
        if (Time.timeScale > 0.001f && Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
        {
            pendingMouseDelta += Mouse.current.delta.ReadValue();
        }
    }

    public void SetYaw(float newYaw, bool snapImmediate = false)
    {
        yaw = newYaw;
        targetYaw = newYaw;
        pendingMouseDelta = Vector2.zero;
        if (snapImmediate && !cutsceneOverrideActive && target != null)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw + yawOffset, 0f);
            Vector3 pivot = target.position + Vector3.up * curHeight;
            transform.position = pivot - rot * Vector3.forward * curDistance;
            transform.rotation = rot;
        }
    }

    void LateUpdate()
    {
        if (Time.timeScale <= 0.001f)
        {
            pendingMouseDelta = Vector2.zero;
            return;
        }

        if (cutsceneOverrideActive)
        {
            pendingMouseDelta = Vector2.zero;
            float dtCut = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float tCut = 1f - Mathf.Exp(-9.5f * dtCut);
            transform.position = Vector3.Lerp(transform.position, cutsceneCamPos, tCut);
            transform.rotation = Quaternion.Slerp(transform.rotation, cutsceneCamRot, tCut);
            curFov = Mathf.Lerp(curFov, cutsceneFov, tCut);
            if (cam != null) cam.fieldOfView = curFov;
            curDistance = target != null ? Vector3.Distance(transform.position, target.position + Vector3.up * curHeight) : 5f;
            UpdateRendererVisibility();
            return;
        }

        if (!target)
        {
            pendingMouseDelta = Vector2.zero;
            return;
        }

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            targetYaw += pendingMouseDelta.x * sensitivity;
            targetPitch = Mathf.Clamp(targetPitch - pendingMouseDelta.y * sensitivity, minPitch, maxPitch);
        }
        pendingMouseDelta = Vector2.zero;

        // Smoothing mouse look responsif tanpa alokasi memori
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float lookDamp = 1f - Mathf.Exp(-Mathf.Max(smoothSpeed, 42f) * dt);
        yaw = Mathf.Lerp(yaw, targetYaw, lookDamp);
        pitch = Mathf.Lerp(pitch, targetPitch, lookDamp);

        // Transisi halus menuju mode aktif
        float k = 1f - Mathf.Exp(-transitionSpeed * dt);
        curHeight = Mathf.Lerp(curHeight, TargetHeight(), k);
        curFov    = Mathf.Lerp(curFov, TargetFov(), k);
        yawOffset = Mathf.LerpAngle(yawOffset, TargetYawOffset(), k);
        cam.fieldOfView = curFov;

        Quaternion rot = Quaternion.Euler(pitch, yaw + yawOffset, 0f);
        Vector3 pivot = target.position + Vector3.up * curHeight;

        // Cegah kamera menembus dinding tanpa GC allocation (SphereCastNonAlloc)
        float desiredDist = TargetDistance();
        float targetDist = desiredDist;

        if (desiredDist > 0.05f)
        {
            Vector3 backDir = -(rot * Vector3.forward);

            LayerMask mask = collisionMask;
            mask &= ~(1 << 1); // TransparentFX
            mask &= ~(1 << 2); // Ignore Raycast
            mask &= ~(1 << 4); // Water
            mask &= ~(1 << 5); // UI

            int hitCount = Physics.SphereCastNonAlloc(pivot, collisionRadius, backDir, collisionHits, desiredDist, mask, QueryTriggerInteraction.Ignore);
            float closestHit = desiredDist;

            for (int i = 0; i < hitCount; i++)
            {
                var h = collisionHits[i];
                if (h.collider == null) continue;
                if (target != null && (h.transform.root == target.root || h.transform == target)) continue;
                if (h.collider.isTrigger) continue;

                if (h.distance < closestHit)
                {
                    closestHit = h.distance;
                    targetDist = Mathf.Max(0.15f, closestHit - 0.08f);
                }
            }
        }

        // Transisi halus jarak tabrakan
        float distSpeed = (targetDist < curDistance) ? 28f : 9f;
        curDistance = Mathf.Lerp(curDistance, targetDist, 1f - Mathf.Exp(-distSpeed * dt));

        transform.position = pivot - rot * Vector3.forward * curDistance;
        transform.rotation = rot;

        // Sembunyikan model saat kamera terlalu dekat ke kepala
        UpdateRendererVisibility();
    }

    public void CycleMode()
    {
        Mode = (CameraMode)(((int)Mode + 1) % 3);
        ApplyRenderers();
    }

    public void SetMode(CameraMode mode)
    {
        Mode = mode;
        ApplyRenderers();
    }

    /// <summary>Zoom halus FOV saat membidik dengan busur panah (negatif = zoom masuk).</summary>
    public void SetAimZoomOffset(float fovDelta)
    {
        aimZoomOffset = Mathf.Clamp(fovDelta, -22f, 15f);
    }

    public void SetCutsceneCamera(Vector3 worldPos, Vector3 lookAtWorldPos, bool snapImmediate = false)
    {
        cutsceneOverrideActive = true;
        Vector3 toTarget = lookAtWorldPos - worldPos;
        if (toTarget.sqrMagnitude < 0.001f) toTarget = Vector3.forward;
        cutsceneCamPos = worldPos;
        cutsceneCamRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
        cutsceneFov = 54f;

        if (snapImmediate)
        {
            transform.position = cutsceneCamPos;
            transform.rotation = cutsceneCamRot;
            curFov = cutsceneFov;
            if (cam != null) cam.fieldOfView = cutsceneFov;
            curDistance = target != null ? Vector3.Distance(transform.position, target.position + Vector3.up * curHeight) : 5f;
            UpdateRendererVisibility(true);
        }
    }

    public void ClearCutsceneCamera()
    {
        cutsceneOverrideActive = false;
    }

    float TargetHeight()    => IsFirstPerson ? fpHeight : tpHeight;
    float TargetFov()
    {
        float baseFov = IsFirstPerson ? fpFov : tpFov;
        if (!EldaraVideoSettings.DynamicFov) return baseFov;
        float sprintBoost = (target != null && target.TryGetComponent(out PlayerController pc) && pc.IsSprinting) ? 7.5f : 0f;
        return baseFov + aimZoomOffset + sprintBoost;
    }
    float TargetDistance()  => Mode switch
    {
        CameraMode.FirstPerson => 0f,
        CameraMode.ThirdFront  => frontDistance,
        _                      => backDistance
    };
    float TargetYawOffset() => Mode == CameraMode.ThirdFront ? 180f : 0f;

    void ApplyRenderers(bool force = false) => UpdateRendererVisibility(force);

    void UpdateRendererVisibility(bool force = false)
    {
        if (playerRenderers == null || playerRenderers.Length == 0) return;
        bool hide = IsFirstPerson || curDistance < 0.35f;
        if (!force && hide == lastHideRenderers) return; // Optimasi: jangan mutasi renderers jika tidak berubah
        lastHideRenderers = hide;

        var sm = hide ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                      : UnityEngine.Rendering.ShadowCastingMode.On;
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            var r = playerRenderers[i];
            if (r) r.shadowCastingMode = sm;
        }
    }
}
