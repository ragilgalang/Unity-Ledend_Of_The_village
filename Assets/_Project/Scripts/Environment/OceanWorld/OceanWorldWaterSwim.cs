using UnityEngine;
using UnityEngine.InputSystem;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Memberi daya apung & kemampuan berenang ala Minecraft saat masuk ke air laut di OceanWorld:
    /// - Tekan W dua kali (atau Shift+W) di air untuk berenang cepat mengikuti arah pandangan kamera.
    /// - Space untuk naik ke permukaan, LeftCtrl untuk menyelam ke dasar laut.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class OceanWorldWaterSwim : MonoBehaviour
    {
        public WorldManager worldManager;
        public float swimUpSpeed = 5.5f;
        public float sprintSwimVerticalSpeed = 6.5f;

        CharacterController cc;
        PlayerController playerCtrl;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            playerCtrl = GetComponent<PlayerController>();
        }

        void Update()
        {
            if (worldManager == null) worldManager = FindFirstObjectByType<WorldManager>();
            if (worldManager == null || cc == null || !cc.enabled) return;

            if (playerCtrl != null && playerCtrl.IsFlying)
            {
                playerCtrl.isSwimming = false;
                return;
            }

            float sea = worldManager.settings.seaLevel;
            bool inWater = transform.position.y < sea - 0.50f;
            if (playerCtrl != null) playerCtrl.isSwimming = inWater;

            if (!inWater) return;

            var kb = Keyboard.current;
            float vy = -2.0f; // tenggelam perlahan seperti di Minecraft saat tidak berenang / tidak menahan Space

            bool sprintSwim = playerCtrl != null && playerCtrl.IsSprinting;
            if (sprintSwim && Camera.main != null)
            {
                // Berenang cepat ala Minecraft: arah naik/turun mengikuti arah kamera saat menekan 2x W
                float pitchY = Camera.main.transform.forward.y;
                vy = pitchY * sprintSwimVerticalSpeed;
                if (transform.position.y >= sea - 0.55f && vy > 0f)
                    vy = 0f; // tahan di permukaan air agar tidak melompat tinggi ke udara
            }

            if (kb != null && kb.spaceKey.isPressed)
                vy = swimUpSpeed;
            else if (kb != null && kb.leftCtrlKey.isPressed)
                vy = -swimUpSpeed * 0.85f;

            cc.Move(Vector3.up * (vy * Time.deltaTime));
        }
    }
}
