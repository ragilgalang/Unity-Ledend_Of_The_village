using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara
{
    /// <summary>
    /// Efek atmosfer spora &amp; kunang-kunang rawa berpendar (Bioluminescent Swamp Spores)
    /// khusus Bioma Goblin. Aktif otomatis hanya saat pemain berada di Bioma Goblin (0 byte di scene!).
    /// </summary>
    public sealed class GoblinBiomeAtmosphereFX : MonoBehaviour
    {
        private static GoblinBiomeAtmosphereFX instance;

        private ParticleSystem sporePs;
        private ParticleSystem.EmissionModule emission;
        private Transform trackedTarget;
        private Texture2D glowTex;
        private Material glowMat;
        private float nextCheckTime;
        private bool inGoblinBiome;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInit()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            TrySpawnForScene(SceneManager.GetActiveScene());
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => TrySpawnForScene(scene);

        private static void TrySpawnForScene(Scene scene)
        {
            if (!Application.isPlaying || !scene.IsValid() || !scene.name.Contains("SampleScene")) return;
            if (instance != null) return;
            var go = new GameObject("[GoblinBiomeAtmosphereFX]");
            instance = go.AddComponent<GoblinBiomeAtmosphereFX>();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            BuildSporeParticleSystem();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (glowMat != null) Destroy(glowMat);
            if (glowTex != null) Destroy(glowTex);
        }

        private void Update()
        {
            if (sporePs == null) return;
            if (trackedTarget == null)
            {
                var p = FindFirstObjectByType<PlayerController>();
                if (p != null) trackedTarget = p.transform;
                else if (Camera.main != null) trackedTarget = Camera.main.transform;
                if (trackedTarget == null) return;
            }

            Vector3 tp = trackedTarget.position;
            transform.position = new Vector3(tp.x, tp.y + 3.2f, tp.z);

            if (Time.unscaledTime >= nextCheckTime)
            {
                nextCheckTime = Time.unscaledTime + 0.40f;
                var biome = SmoothMinecraftWorldGenerator.ClassifyBiome(tp.x, tp.z);
                bool nowIn = biome == SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome;
                if (nowIn != inGoblinBiome)
                {
                    inGoblinBiome = nowIn;
                    emission.rateOverTime = inGoblinBiome ? 26f : 0f;
                }
            }
        }

        private void BuildSporeParticleSystem()
        {
            sporePs = gameObject.AddComponent<ParticleSystem>();
            sporePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = sporePs.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = -0.025f; // Spora bercahaya melayang pelan ke atas
            main.maxParticles = 200;

            var colMod = sporePs.colorOverLifetime;
            colMod.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.18f, 0.96f, 0.62f), 0f),
                    new GradientColorKey(new Color(0.45f, 1.00f, 0.42f), 0.55f),
                    new GradientColorKey(new Color(0.58f, 0.34f, 0.98f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.88f, 0.18f),
                    new GradientAlphaKey(0.82f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                });
            colMod.color = grad;

            var shape = sporePs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 8f, 36f);

            var noise = sporePs.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.35f;

            emission = sporePs.emission;
            emission.rateOverTime = 0f;

            glowTex = BuildSoftGlowTex();
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            glowMat = new Material(sh) { mainTexture = glowTex };
            if (glowMat.HasProperty("_BaseMap")) glowMat.SetTexture("_BaseMap", glowTex);
            if (glowMat.HasProperty("_Surface")) glowMat.SetFloat("_Surface", 1f);

            var rend = sporePs.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = glowMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            sporePs.Play();
        }

        private static Texture2D BuildSoftGlowTex()
        {
            const int S = 32;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            float half = S * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float r = new Vector2((x + 0.5f - half) / half, (y + 0.5f - half) / half).magnitude;
                    float a = Mathf.Clamp01(1f - r);
                    px[y * S + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
