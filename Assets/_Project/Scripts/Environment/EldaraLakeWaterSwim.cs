using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Eldara.OceanWorld;

namespace Eldara
{
    /// <summary>
    /// Sistem berenang & selam ala Minecraft khusus untuk Danau Desa Eldara (-5.6m) & 4 Danau Alami di SampleScene:
    /// - Otomatis aktif hanya saat pemain benar-benar masuk ke dalam cekungan air danau (tidak mengganggu jalan di jembatan/dermaga)
    /// - Space untuk naik ke permukaan, LeftCtrl untuk menyelam, Shift+W / 2x W berenang mengikuti arah kamera
    /// - Memberikan efek kejernihan bawah air biru-toska halus saat kamera menyelam di bawah permukaan danau
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class EldaraLakeWaterSwim : MonoBehaviour
    {
        public float swimUpSpeed = 5.0f;
        public float diveSpeed = 4.4f;
        public float sprintSwimVerticalSpeed = 5.8f;
        public float idleSinkSpeed = 0.65f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureAttachedToPlayer()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            AttachIfNeeded(SceneManager.GetActiveScene());
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AttachIfNeeded(scene);
        }

        private static void AttachIfNeeded(Scene scene)
        {
            if (!Application.isPlaying || !scene.IsValid() || scene.name == "MainMenu") return;
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc == null) return;
            if (pc.GetComponent<OceanWorldWaterSwim>() != null) return;
            if (pc.GetComponent<EldaraLakeWaterSwim>() == null)
                pc.gameObject.AddComponent<EldaraLakeWaterSwim>();
        }

        private CharacterController cc;
        private PlayerController playerCtrl;
        private bool hasEldaraLakes;
        private bool isUnderwaterFogActive;

        private bool savedFogEnabled;
        private FogMode savedFogMode;
        private Color savedFogColor;
        private float savedFogDensity;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            playerCtrl = GetComponent<PlayerController>();
        }

        void Start()
        {
            // Nonaktifkan otomatis jika sedang berada di OceanWorld (yang punya OceanWorldWaterSwim sendiri)
            if (GetComponent<OceanWorldWaterSwim>() != null)
            {
                hasEldaraLakes = false;
                return;
            }
            hasEldaraLakes = GameObject.Find("Eldara_Grand_Lake") != null
                          || GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) != null;
        }

        void OnDisable()
        {
            RestoreAboveWaterFog();
            if (playerCtrl != null) playerCtrl.isSwimming = false;
        }

        void Update()
        {
            if (!hasEldaraLakes || cc == null || !cc.enabled) return;

            if (playerCtrl != null && playerCtrl.IsFlying)
            {
                playerCtrl.isSwimming = false;
                UpdateUnderwaterCameraFog();
                return;
            }

            Vector3 pos = transform.position;
            float waterY;
            bool insideLakeXZ = TryGetLakeWaterLevel(pos.x, pos.z, out waterY);

            // Berenang aktif ketika pemain masuk setidaknya setinggi pinggang di bawah permukaan air
            // (jembatan Y=+0.42, dermaga Y=+0.26, & pulau pasir samudra tetap aman berjalan normal!)
            bool inWater = insideLakeXZ && pos.y < waterY - 0.50f;
            if (playerCtrl != null) playerCtrl.isSwimming = inWater;

            UpdateUnderwaterCameraFog();

            if (!inWater) return;

            // Daya apung alami ala berenang: mengapung lembut di dekat permukaan (dada terendam) kecuali pemain menyelam!
            float targetSurfaceY = waterY - 0.88f + Mathf.Sin(Time.time * 2.1f) * 0.08f;
            float vy = Mathf.Clamp((targetSurfaceY - pos.y) * 2.2f, -idleSinkSpeed, 2.4f);

            bool sprintSwim = playerCtrl != null && playerCtrl.IsSprinting;
            if (sprintSwim && Camera.main != null)
            {
                float pitchY = Camera.main.transform.forward.y;
                vy = pitchY * sprintSwimVerticalSpeed;
                if (pos.y >= waterY - 0.60f && vy > 0f)
                    vy = 0f;
            }

            if (EldaraInputBindings.IsPressed(ControlAction.Jump))
            {
                // Izinkan naik keluar jika sudah di tepi pantai dangkal; di tengah laut tahan mulus di permukaan
                vy = (pos.y < waterY - 0.56f) ? swimUpSpeed : 1.6f;
            }
            else if (EldaraInputBindings.IsPressed(ControlAction.Sneak))
            {
                vy = -diveSpeed;
            }

            cc.Move(Vector3.up * (vy * Time.deltaTime));
        }

        private void UpdateUnderwaterCameraFog()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 cp = cam.transform.position;
            float camWaterY;
            bool camUnderwater = TryGetLakeWaterLevel(cp.x, cp.z, out camWaterY) && cp.y < camWaterY - 0.06f;

            if (camUnderwater && !isUnderwaterFogActive)
            {
                savedFogEnabled = RenderSettings.fog;
                savedFogMode    = RenderSettings.fogMode;
                savedFogColor   = RenderSettings.fogColor;
                savedFogDensity = RenderSettings.fogDensity;

                RenderSettings.fog        = true;
                RenderSettings.fogMode    = FogMode.Exponential;
                RenderSettings.fogColor   = new Color(0.08f, 0.36f, 0.44f, 1f);
                RenderSettings.fogDensity = 0.036f;
                isUnderwaterFogActive     = true;
            }
            else if (!camUnderwater && isUnderwaterFogActive)
            {
                RestoreAboveWaterFog();
            }
        }

        private void RestoreAboveWaterFog()
        {
            if (!isUnderwaterFogActive) return;
            RenderSettings.fog        = savedFogEnabled;
            RenderSettings.fogMode    = savedFogMode;
            RenderSettings.fogColor   = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            isUnderwaterFogActive     = false;
        }

        private static bool TryGetLakeWaterLevel(float x, float z, out float waterY)
        {
            // 1. Danau Desa Eldara (-62, 0), permukaan air Y = 0.025m
            if (SmoothMinecraftWorldGenerator.SampleVillageLakeNormDist(x, z) <= 1.03f)
            {
                waterY = 0.025f;
                return true;
            }

            // 2. Lima Danau & Oasis Alami di sekitar dunia luar desa
            Vector2 p = new Vector2(x, z);
            var lakes = SmoothMinecraftWorldGenerator.NaturalLakes;
            for (int i = 0; i < lakes.Length; i++)
            {
                float r = lakes[i].radius * 1.02f;
                if ((p - lakes[i].centerXZ).sqrMagnitude <= r * r)
                {
                    waterY = lakes[i].waterY;
                    return true;
                }
            }

            // 3. Samudra Barat Terbuka Luas (Ocean_OpenSea_Main, muka air Y = OceanSeaLevel = -0.55m)
            if (x < -190f && SmoothMinecraftWorldGenerator.GetOceanZWindow(z) > 0.12f)
            {
                float coastX = SmoothMinecraftWorldGenerator.GetOceanCoastlineX(z);
                if (x <= coastX + 14f)
                {
                    waterY = SmoothMinecraftWorldGenerator.OceanSeaLevel;
                    return true;
                }
            }

            waterY = 0f;
            return false;
        }
    }
}
