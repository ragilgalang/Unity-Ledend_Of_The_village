using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] float walkSpeed = 4f, runSpeed = 7f, turnSpeed = 12f, gravity = -20f;
    [SerializeField] Animator anim;

    public bool inputLocked;
    public bool IsSprinting { get; private set; }
    public bool isSwimming { get; set; }

    CharacterController cc;
    float vy;
    float lastWTapTime = -10f;
    bool doubleTapSprinting;
    const float DoubleTapWindow = 0.28f;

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

    void Update()
    {
        Vector2 move = Vector2.zero;
        bool run = false;
        var kb = Keyboard.current;

        bool jump = false;
        if (!inputLocked && kb != null)
        {
            if (kb.wKey.wasPressedThisFrame)
            {
                if (Time.unscaledTime - lastWTapTime <= DoubleTapWindow)
                    doubleTapSprinting = true;
                lastWTapTime = Time.unscaledTime;
            }
            if (!kb.wKey.isPressed)
                doubleTapSprinting = false;

            if (kb.wKey.isPressed) move.y += 1;
            if (kb.sKey.isPressed) move.y -= 1;
            if (kb.dKey.isPressed) move.x += 1;
            if (kb.aKey.isPressed) move.x -= 1;
            run = kb.leftShiftKey.isPressed || (doubleTapSprinting && kb.wKey.isPressed);
            jump = kb.spaceKey.wasPressedThisFrame;
        }
        else
        {
            doubleTapSprinting = false;
        }
        IsSprinting = run && move.sqrMagnitude > 0.01f;

        // Arah gerak berdasarkan yaw pandangan, bukan transform kamera
        float yaw = (CameraRig.Instance != null) ? CameraRig.Instance.AimYaw : transform.eulerAngles.y;
        Quaternion yawRot = Quaternion.Euler(0, yaw, 0);
        Vector3 f = yawRot * Vector3.forward;
        Vector3 r = yawRot * Vector3.right;
        Vector3 dir = Vector3.ClampMagnitude(f * move.y + r * move.x, 1f);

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
            if (isSwimming)
            {
                // Saat berenang di air, gravitasi darat dimatikan (diatur oleh OceanWorldWaterSwim)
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

        if (anim) anim.SetFloat("Speed", dir.magnitude * (run ? 1f : 0.5f));
    }
}
