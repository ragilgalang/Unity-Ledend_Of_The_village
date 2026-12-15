using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Kamera jelajah: WASD gerak, E/Q naik-turun, Shift cepat, klik kanan untuk melihat.
public class PaleFlyCamera : MonoBehaviour
{
    public float speed = 6f;
    public float sensitivity = 0.15f;
    float yaw, pitch;

    void Start()
    {
        yaw = transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
    }

    void Update()
    {
        Vector3 move = Vector3.zero;
        Vector2 look = Vector2.zero;
        bool fast = false;

#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        var m = Mouse.current;
        if (k != null)
        {
            if (k.wKey.isPressed) move.z += 1;
            if (k.sKey.isPressed) move.z -= 1;
            if (k.dKey.isPressed) move.x += 1;
            if (k.aKey.isPressed) move.x -= 1;
            if (k.eKey.isPressed) move.y += 1;
            if (k.qKey.isPressed) move.y -= 1;
            fast = k.leftShiftKey.isPressed;
        }
        if (m != null && m.rightButton.isPressed) look = m.delta.ReadValue();
#else
        if (Input.GetKey(KeyCode.W)) move.z += 1;
        if (Input.GetKey(KeyCode.S)) move.z -= 1;
        if (Input.GetKey(KeyCode.D)) move.x += 1;
        if (Input.GetKey(KeyCode.A)) move.x -= 1;
        if (Input.GetKey(KeyCode.E)) move.y += 1;
        if (Input.GetKey(KeyCode.Q)) move.y -= 1;
        fast = Input.GetKey(KeyCode.LeftShift);
        if (Input.GetMouseButton(1)) look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12f;
#endif

        yaw += look.x * sensitivity;
        pitch = Mathf.Clamp(pitch - look.y * sensitivity, -85f, 85f);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.position += transform.rotation * move.normalized * (speed * (fast ? 3f : 1f) * Time.deltaTime);
    }

    /// Tombol T: ganti siang/malam.
    public static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.T);
#endif
    }
}
