using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float walkSpeed = 4f, runSpeed = 7f;
    [SerializeField] float turnSpeed = 12f, gravity = -20f;
    [SerializeField] float flySpeed = 10.5f, flySprintSpeed = 19.5f, flyVerticalSpeed = 7.5f;
    [SerializeField] Animator anim;

    public bool inputLocked;
    public bool IsSprinting { get; private set; }
    public bool isSwimming { get; set; }
    public bool IsFlying { get; private set; }
    public bool IsClimbingLadder => activeLadder != null;
    public ClimbableLadder ActiveLadder => activeLadder;
    public float LadderClimbInput { get; private set; }

    CharacterController cc;
    float vy;
    Vector3 flyHorizVel;
    float lastWTapTime = -10f;
    float lastJumpTapTime = -10f;
    float flyStartGraceTimer;
    bool doubleTapSprinting;
    bool shownFlightControlHint;
    const float DoubleTapWindow = 0.28f;
    const float DoubleTapFlyWindow = 0.32f;

    // Status memanjat tangga
    ClimbableLadder activeLadder;
    float ladderProgress;
    float ladderCooldownUntil = -10f;
    bool isTransitioningLadder;
    float transitionElapsed;
    float transitionDuration = 0.22f;
    Vector3 transitionStartPos;
    Vector3 transitionMidPos;
    Vector3 transitionEndPos;
    bool finishTransitionByDismount;
    Vector3 lastMoveDirWorld;
    float lastForwardInput;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cc == null)
        {
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.85f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.925f, 0f);
        }
        // Pastikan stepOffset & slopeLimit pas untuk mendaki tangga & ambang pintu
        cc.stepOffset = 0.5f;
        cc.slopeLimit = 60f;
    }

    void Start()
    {
        // Anti-stuck: Jika pemain berada di sekitar pusat (0, y, 0), posisikan di alun-alun luar sumur
        if (Mathf.Abs(transform.position.x) < 1.5f && Mathf.Abs(transform.position.z) < 1.5f)
        {
            if (cc != null) cc.enabled = false;
            transform.position = new Vector3(0f, 0.1f, -6f);
            transform.rotation = Quaternion.identity;
            if (cc != null) cc.enabled = true;
        }
    }

    public void TryAutoMountLadder(ClimbableLadder ladder)
    {
        if (ladder == null || activeLadder != null || inputLocked) return;
        if (Time.time < ladderCooldownUntil) return;
        if (lastForwardInput < 0.35f) return;

        // Jangan menyedot otomatis saat pemain sudah berdiri di atas dek (dari atas gunakan [E] untuk turun)
        if (ladder.IsPlayerAtTop(transform.position)) return;

        // Pastikan pemain benar-benar bergerak ke arah tangga
        Vector3 climbFace = ladder.WorldClimbFacingDir;
        if (Vector3.Dot(lastMoveDirWorld, climbFace) < 0.50f) return;

        MountLadder(ladder);
    }

    public void MountLadder(ClimbableLadder ladder)
    {
        if (ladder == null) return;

        activeLadder = ladder;
        isSwimming = false;
        vy = 0f;
        LadderClimbInput = 0f;

        bool fromTop = ladder.IsPlayerAtTop(transform.position);
        if (fromTop)
        {
            // Masuk mulus dari dek atas ke anak tangga teratas agar siap turun dengan S
            ladderProgress = 0.94f;
            Vector3 targetPos = ladder.GetWorldPosAtProgress(ladderProgress);
            Vector3 midPos = Vector3.Lerp(transform.position, targetPos, 0.5f) + Vector3.up * 0.18f;
            StartLadderTransition(transform.position, midPos, targetPos, 0.24f, dismountAtEnd: false);
        }
        else
        {
            // Masuk mulus dari bawah / samping ke posisi anak tangga terdekat
            ladderProgress = Mathf.Clamp(ladder.GetProgressForWorldY(transform.position.y), 0.04f, 0.92f);
            Vector3 targetPos = ladder.GetWorldPosAtProgress(ladderProgress);
            Vector3 midPos = Vector3.Lerp(transform.position, targetPos, 0.5f) + Vector3.up * 0.06f;
            StartLadderTransition(transform.position, midPos, targetPos, 0.14f, dismountAtEnd: false);
        }
    }

    public void DismountLadder(bool jumpOff)
    {
        if (activeLadder == null) return;
        ClimbableLadder prev = activeLadder;
        activeLadder = null;
        isTransitioningLadder = false;
        LadderClimbInput = 0f;
        ladderCooldownUntil = Time.time + 0.45f;

        if (cc != null && !cc.enabled) cc.enabled = true;

        if (jumpOff)
        {
            Vector3 backDir = -prev.WorldClimbFacingDir;
            vy = 4.2f;
            if (cc != null && cc.enabled)
                cc.Move(backDir * 0.45f);
        }
        else
        {
            vy = -1.5f;
        }
    }

    void StartLadderTransition(Vector3 start, Vector3 mid, Vector3 end, float duration, bool dismountAtEnd)
    {
        isTransitioningLadder = true;
        transitionElapsed = 0f;
        transitionDuration = Mathf.Max(0.08f, duration);
        transitionStartPos = start;
        transitionMidPos = mid;
        transitionEndPos = end;
        finishTransitionByDismount = dismountAtEnd;
        if (cc != null) cc.enabled = false;
    }

    void UpdateLadderClimbing(Keyboard kb)
    {
        if (activeLadder == null) return;

        // 1. Jalankan transisi melangkah mulus naik ke dek atas atau turun dari dek atas
        if (isTransitioningLadder)
        {
            transitionElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(transitionElapsed / transitionDuration);
            float smoothT = t * t * (3f - 2f * t);

            // Kurva Bezier kuadratik lembut melewati tepi dek tanpa tersangkut collider
            Vector3 p0 = Vector3.Lerp(transitionStartPos, transitionMidPos, smoothT);
            Vector3 p1 = Vector3.Lerp(transitionMidPos, transitionEndPos, smoothT);
            transform.position = Vector3.Lerp(p0, p1, smoothT);

            if (CameraRig.Instance == null || !CameraRig.Instance.IsFirstPerson)
            {
                Quaternion faceRot = Quaternion.LookRotation(activeLadder.WorldClimbFacingDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, faceRot, turnSpeed * Time.deltaTime);
            }

            if (t >= 1f)
            {
                transform.position = transitionEndPos;
                isTransitioningLadder = false;
                if (cc != null) cc.enabled = true;

                if (finishTransitionByDismount)
                {
                    activeLadder = null;
                    LadderClimbInput = 0f;
                    vy = -1.5f;
                    ladderCooldownUntil = Time.time + 0.45f;
                }
            }
            return;
        }

        // 2. Baca input naik / turun / lepas sesuai pemetaan Keyboard & Mouse
        float climbAxis = 0f;
        bool sprint = false;
        bool jumpOff = false;
        if (!inputLocked)
        {
            if (EldaraInputBindings.IsPressed(ControlAction.MoveForward)) climbAxis += 1f;
            if (EldaraInputBindings.IsPressed(ControlAction.MoveBack))    climbAxis -= 1f;
            sprint  = EldaraInputBindings.IsPressed(ControlAction.Sprint);
            jumpOff = EldaraInputBindings.WasPressedThisFrame(ControlAction.Jump);
        }

        if (jumpOff)
        {
            DismountLadder(jumpOff: true);
            return;
        }

        LadderClimbInput = climbAxis;
        IsSprinting = sprint && Mathf.Abs(climbAxis) > 0.01f;

        // Hadapkan tubuh ke tangga di orang ketiga, tetap ikuti mouse di orang pertama
        if (CameraRig.Instance != null && CameraRig.Instance.IsFirstPerson)
        {
            transform.rotation = Quaternion.Euler(0f, CameraRig.Instance.AimYaw, 0f);
        }
        else
        {
            Quaternion faceRot = Quaternion.LookRotation(activeLadder.WorldClimbFacingDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, faceRot, turnSpeed * Time.deltaTime);
        }

        float spd = sprint ? activeLadder.sprintClimbSpeed : activeLadder.climbSpeed;
        float deltaProgress = (climbAxis * spd / activeLadder.ClimbLength) * Time.deltaTime;
        ladderProgress += deltaProgress;

        // Sampai puncak tangga -> langsung melangkah naik mulus ke atas dek menara!
        if (ladderProgress >= 1.0f && climbAxis > 0f)
        {
            Vector3 exitPos = activeLadder.WorldTopExitPos;
            Vector3 archMid = Vector3.Lerp(transform.position, exitPos, 0.45f) + Vector3.up * 0.42f;
            StartLadderTransition(transform.position, archMid, exitPos, 0.25f, dismountAtEnd: true);
            return;
        }

        // Sampai dasar tangga -> langsung melangkah turun mulus ke tanah!
        if (ladderProgress <= 0.0f && climbAxis < 0f)
        {
            Vector3 exitPos = activeLadder.WorldBottomExitPos;
            Vector3 midPos  = Vector3.Lerp(transform.position, exitPos, 0.5f) + Vector3.up * 0.06f;
            StartLadderTransition(transform.position, midPos, exitPos, 0.16f, dismountAtEnd: true);
            return;
        }

        ladderProgress = Mathf.Clamp01(ladderProgress);
        Vector3 desiredPos = activeLadder.GetWorldPosAtProgress(ladderProgress);
        if (cc != null && cc.enabled)
        {
            cc.enabled = false;
            transform.position = desiredPos;
            cc.enabled = true;
        }
        else
        {
            transform.position = desiredPos;
        }

        if (anim) anim.SetFloat("Speed", Mathf.Abs(climbAxis) * (sprint ? 1f : 0.6f));
    }

    void Update()
    {
        var kb = Keyboard.current;

        bool canFly = EldaraWorldStore.IsCreativeMode;
        if (!canFly && IsFlying)
        {
            IsFlying = false;
            flyHorizVel = Vector3.zero;
        }

        // Jika sedang memanjat tangga, jalankan mode panjat tangga khusus
        if (activeLadder != null)
        {
            if (IsFlying)
            {
                IsFlying = false;
                flyHorizVel = Vector3.zero;
            }
            UpdateLadderClimbing(kb);
            return;
        }

        LadderClimbInput = 0f;
        Vector2 move = Vector2.zero;
        bool run = false;

        bool jump = false;
        bool jumpHeld = false;
        bool sneakHeld = false;
        if (!inputLocked)
        {
            bool fwdPressed = EldaraInputBindings.IsPressed(ControlAction.MoveForward);
            if (EldaraInputBindings.WasPressedThisFrame(ControlAction.MoveForward))
            {
                if (Time.unscaledTime - lastWTapTime <= DoubleTapWindow)
                    doubleTapSprinting = true;
                lastWTapTime = Time.unscaledTime;
            }
            if (!fwdPressed)
                doubleTapSprinting = false;

            if (fwdPressed) move.y += 1;
            if (EldaraInputBindings.IsPressed(ControlAction.MoveBack))  move.y -= 1;
            if (EldaraInputBindings.IsPressed(ControlAction.MoveRight)) move.x += 1;
            if (EldaraInputBindings.IsPressed(ControlAction.MoveLeft))  move.x -= 1;
            run       = EldaraInputBindings.IsPressed(ControlAction.Sprint) || (doubleTapSprinting && fwdPressed);
            jump      = EldaraInputBindings.WasPressedThisFrame(ControlAction.Jump);
            jumpHeld  = EldaraInputBindings.IsPressed(ControlAction.Jump);
            sneakHeld = EldaraInputBindings.IsPressed(ControlAction.Sneak);

            // Deteksi 2x tekan Spasi (Jump) di Mode Kreatif untuk aktif/nonaktif Terbang seperti Minecraft!
            if (canFly && jump)
            {
                if (Time.unscaledTime - lastJumpTapTime <= DoubleTapFlyWindow)
                {
                    IsFlying = !IsFlying;
                    lastJumpTapTime = -10f;
                    if (IsFlying)
                    {
                        isSwimming = false;
                        vy = Mathf.Max(vy, 3.0f);
                        flyStartGraceTimer = 0.18f;
                        if (!shownFlightControlHint)
                        {
                            shownFlightControlHint = true;
                            InventoryUI.ShowToast("<color=#9AE6FF>Mode Terbang Aktif</color> • Spasi: Naik | LeftCtrl: Turun | 2x Spasi: Mendarat");
                        }
                    }
                    else
                    {
                        flyHorizVel = Vector3.zero;
                        vy = Mathf.Min(vy, 0f);
                    }
                }
                else
                {
                    lastJumpTapTime = Time.unscaledTime;
                }
            }
        }
        else
        {
            doubleTapSprinting = false;
        }
        if (flyStartGraceTimer > 0f) flyStartGraceTimer = Mathf.Max(0f, flyStartGraceTimer - Time.unscaledDeltaTime);
        IsSprinting = run && move.sqrMagnitude > 0.01f;

        // Arah gerak berdasarkan yaw pandangan, bukan transform kamera
        float yaw = (CameraRig.Instance != null) ? CameraRig.Instance.AimYaw : transform.eulerAngles.y;
        Quaternion yawRot = Quaternion.Euler(0, yaw, 0);
        Vector3 f = yawRot * Vector3.forward;
        Vector3 r = yawRot * Vector3.right;
        Vector3 dir = Vector3.ClampMagnitude(f * move.y + r * move.x, 1f);
        lastMoveDirWorld = dir;
        lastForwardInput = move.y;

        if (CameraRig.Instance != null && CameraRig.Instance.IsFirstPerson)
        {
            // Orang pertama: badan selalu searah pandangan mouse
            transform.rotation = yawRot;
        }
        else if (dir.sqrMagnitude > 0.01f)
        {
            // Orang ketiga: badan menghadap arah jalan
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
        }

        if (cc != null && cc.enabled)
        {
            if (IsFlying)
            {
                isSwimming = false;
                float vertInput = (jumpHeld ? 1f : 0f) - (sneakHeld ? 1f : 0f);
                float vertSpeed = flyVerticalSpeed * (run ? 1.35f : 1f);
                float targetVy = vertInput * vertSpeed;
                vy = Mathf.MoveTowards(vy, targetVy, 34f * Time.deltaTime);

                float targetFlySpd = run ? flySprintSpeed : flySpeed;
                Vector3 targetHoriz = dir * targetFlySpd;
                flyHorizVel = Vector3.Lerp(flyHorizVel, targetHoriz, 11f * Time.deltaTime);

                Vector3 vel = flyHorizVel;
                vel.y = vy;
                cc.Move(vel * Time.deltaTime);

                // Jika menyentuh tanah saat tidak sedang menahan naik & lewat masa jeda awal terbang -> otomatis mendarat seperti Minecraft
                if (cc.isGrounded && flyStartGraceTimer <= 0f && !jumpHeld && vertInput <= 0f)
                {
                    IsFlying = false;
                    flyHorizVel = Vector3.zero;
                    vy = -1.5f;
                }
            }
            else
            {
                if (isSwimming)
                {
                    // Saat berenang di air, gravitasi darat dimatikan (diatur oleh OceanWorldWaterSwim / EldaraLakeWaterSwim)
                    vy = 0f;
                }
                else if (cc.isGrounded)
                {
                    if (jump)
                    {
                        vy = 6.2f; // Lompat untuk melompati rintangan kecil / tangga
                    }
                    else
                    {
                        vy = -1.5f; // Rekat lembut ke tanah tanpa menekan berlebihan
                    }
                }
                else
                {
                    vy = Mathf.Max(vy + gravity * Time.deltaTime, -14f); // Cegah gravitasi ekstrem yang mengunci pergerakan
                }

                float moveSpeed = run ? (isSwimming ? runSpeed * 1.18f : runSpeed) : walkSpeed;
                Vector3 vel = dir * moveSpeed;
                vel.y = vy;
                cc.Move(vel * Time.deltaTime);
            }
        }

        if (anim) anim.SetFloat("Speed", IsFlying ? 0f : dir.magnitude * (run ? 1f : 0.5f));
    }
}
