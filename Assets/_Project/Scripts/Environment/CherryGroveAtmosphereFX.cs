using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara
{
    /// <summary>
    /// Efek atmosfer kelopak sakura gugur melayang lembut (Falling Cherry Petals) ala Minecraft Cherry Grove
    /// dalam gaya HD realistis. Aktif otomatis hanya saat pemain berada di Bioma Cherry Grove (0 byte di scene!).
    /// </summary>
    public sealed class CherryGroveAtmosphereFX : MonoBehaviour
    {
        private static CherryGroveAtmosphereFX instance;

        private ParticleSystem petalPs;
        private ParticleSystem.EmissionModule emission;
        private Transform trackedTarget;
        private Texture2D petalTex;
        private Material petalMat;
        private float nextCheckTime;
        private bool inCherryGrove;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInit()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            TrySpawnForScene(SceneManager.GetActiveScene());
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TrySpawnForScene(scene);
        }

        private static void TrySpawnForScene(Scene scene)
        {
            if (!Application.isPlaying || !scene.IsValid() || !scene.name.Contains("SampleScene"))
                return;
            if (instance != null) return;

            var go = new GameObject("[CherryGroveAtmosphereFX]");
            instance = go.AddComponent<CherryGroveAtmosphereFX>();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            BuildPetalParticleSystem();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (petalMat != null) Destroy(petalMat);
            if (petalTex != null) Destroy(petalTex);
        }

        private void Update()
        {
            if (petalPs == null) return;

            if (trackedTarget == null)
            {
                var p = FindFirstObjectByType<PlayerController>();
                if (p != null) trackedTarget = p.transform;
                else if (Camera.main != null) trackedTarget = Camera.main.transform;
                if (trackedTarget == null) return;
            }

            Vector3 tp = trackedTarget.position;
            transform.position = new Vector3(tp.x, tp.y + 11.5f, tp.z);

            if (Time.unscaledTime >= nextCheckTime)
            {
                nextCheckTime = Time.unscaledTime + 0.40f;
                var biome = SmoothMinecraftWorldGenerator.ClassifyBiome(tp.x, tp.z);
                bool nowInCherry = biome == SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove;
                if (nowInCherry != inCherryGrove)
                {
                    inCherryGrove = nowInCherry;
                    emission.rateOverTime = inCherryGrove ? 28f : 0f;
                }
            }
        }

        private void BuildPetalParticleSystem()
        {
            petalPs = gameObject.AddComponent<ParticleSystem>();
            petalPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = petalPs.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 10.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.70f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.085f, 0.165f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.045f;
            main.maxParticles = 240;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.64f, 0.80f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.84f, 0.92f), 0.55f),
                    new GradientColorKey(new Color(0.98f, 0.52f, 0.72f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.14f),
                    new GradientAlphaKey(0.92f, 0.80f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.58f, 0.76f, 1f),
                new Color(1.00f, 0.86f, 0.93f, 1f));

            var colLife = petalPs.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = grad;

            emission = petalPs.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = petalPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 4.5f, 32f);

            var vel = petalPs.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 1.10f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.95f, -0.45f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);

            var noise = petalPs.noise;
            noise.enabled = true;
            noise.strength = 0.85f;
            noise.frequency = 0.42f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;
            noise.octaveCount = 2;

            var rotLife = petalPs.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.separateAxes = true;
            rotLife.x = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
            rotLife.y = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
            rotLife.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

            var psr = petalPs.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;

            petalTex = GenerateSakuraPetalTexture(64);
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Particles/Standard Unlit")
                     ?? Shader.Find("Sprites/Default");
            petalMat = new Material(sh) { name = "M_Runtime_SakuraPetalFX" };
            if (petalMat.HasProperty("_BaseMap")) petalMat.SetTexture("_BaseMap", petalTex);
            if (petalMat.HasProperty("_MainTex")) petalMat.SetTexture("_MainTex", petalTex);
            if (petalMat.HasProperty("_BaseColor")) petalMat.SetColor("_BaseColor", Color.white);
            if (petalMat.HasProperty("_Surface")) petalMat.SetFloat("_Surface", 1f);
            if (petalMat.HasProperty("_Blend")) petalMat.SetFloat("_Blend", 0f);
            if (petalMat.HasProperty("_ZWrite")) petalMat.SetFloat("_ZWrite", 0f);
            petalMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            petalMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            petalMat.renderQueue = 3000;
            psr.sharedMaterial = petalMat;

            petalPs.Play();
        }

        private static Texture2D GenerateSakuraPetalTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size; // 0 = pangkal, 1 = ujung berlekuk sakura
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    // Bentuk kelopak sakura asli: lebar membulat di atas dengan lekuk hati halus di ujung
                    float widthAtV = Mathf.Sin(Mathf.Pow(Mathf.Clamp01(v), 0.72f) * Mathf.PI) * 0.72f;
                    float notch = v > 0.74f ? Mathf.Exp(-Mathf.Abs(u) * 8.5f) * 0.16f : 0f;
                    float distFromEdge = Mathf.Abs(u) - widthAtV;
                    float tipEdge = (v + notch) - 0.94f;
                    float baseEdge = 0.06f - v;
                    float sdf = Mathf.Max(distFromEdge, Mathf.Max(tipEdge, baseEdge));
                    float alpha = 1f - Mathf.SmoothStep(-0.06f, 0.04f, sdf);

                    Color col = Color.Lerp(new Color(0.95f, 0.42f, 0.64f, 1f), new Color(1.00f, 0.88f, 0.94f, 1f), Mathf.Clamp01(v * 0.85f + 0.15f));
                    col.a = alpha;
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
