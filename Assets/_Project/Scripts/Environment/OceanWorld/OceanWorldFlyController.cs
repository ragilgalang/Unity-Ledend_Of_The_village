using UnityEngine;
using UnityEngine.InputSystem;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Pengendali kamera penjelajah untuk scene OceanWorld (memakai Input System baru).
    /// Tahan klik kanan untuk menoleh, WASD untuk bergerak, E/Q naik/turun, Shift untuk cepat.
    /// </summary>
    public class OceanWorldFlyController : MonoBehaviour
    {
        public float speed = 14f;
        public float fastMultiplier = 3f;
        public float lookSensitivity = 0.22f;

        float yaw, pitch;

        void Start()
        {
            Vector3 e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * lookSensitivity;
                pitch -= delta.y * lookSensitivity;
                pitch = Mathf.Clamp(pitch, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            if (kb == null) return;

            float moveX = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float moveZ = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            float moveY = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);

            Vector3 dir = new Vector3(moveX, 0f, moveZ);
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            float s = speed * (kb.leftShiftKey.isPressed ? fastMultiplier : 1f);
            transform.position += (transform.TransformDirection(dir) + Vector3.up * moveY) * (s * Time.deltaTime);
        }
    }
}
