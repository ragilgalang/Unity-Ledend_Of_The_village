using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Memuat dan membuang chunk di sekitar pemain, lengkap dengan laut bergelombang,
    /// terumbu karang, hutan kelp, pulau tropis, serta kawanan ikan laut 3D.
    /// </summary>
    public class WorldManager : MonoBehaviour
    {
        public Transform player;
        [Tooltip("Boleh kosong. Kalau diisi, teksturnya akan diganti dengan palet warna biome")]
        public Material material;
        [Tooltip("Boleh kosong. Dibuat otomatis memakai shader air berombak & transparan")]
        public Material waterMaterial;
        public WorldSettings settings = new WorldSettings();

        [Min(8)] public int chunkSize = 16;
        [Tooltip("Jarak muat dalam satuan chunk (horizontal)")]
        public int viewRadius = 8;
        [Tooltip("Tinggi dunia dalam chunk. 6 x 16 = 96 unit")]
        public int heightInChunks = 6;
        [Tooltip("Berapa chunk dibuat per frame (kecil = lebih halus, tanpa lag)")]
        public int chunksPerFrame = 2;

        [Header("Render Chunk & Anti-Lag")]
        [Tooltip("Jarak render mesh terrain & air (meter)")]
        public float renderDistance = 128f;
        [Tooltip("Jarak render dekorasi karang, kelp, & pohon (meter)")]
        public float decorDistance = 76f;
        [Tooltip("Jarak aktif MeshCollider di sekitar pemain (meter)")]
        public float colliderDistance = 42f;

        [Header("Animasi Air Laut")]
        [Range(0f, 2.5f)] public float waveHeight = 0.55f;
        [Range(0f, 3f)]   public float waveSpeed = 1.0f;
        [Range(0f, 1f)]   public float waveChoppiness = 0.60f;

        [Header("Efek bawah air")]
        public Color underwaterColor = new Color(0.06f, 0.36f, 0.54f);
        public float underwaterFogDensity = 0.022f;

        WorldDensity density;
        readonly Dictionary<Vector3Int, WorldChunk> chunks = new Dictionary<Vector3Int, WorldChunk>();
        readonly Queue<Vector3Int> queue = new Queue<Vector3Int>();
        Vector2Int lastCenter = new Vector2Int(int.MinValue, int.MinValue);

        readonly List<FishSchoolGroup> fishGroups = new List<FishSchoolGroup>();
        readonly List<OceanFishAgent> fishSchool = new List<OceanFishAgent>();
        Material fishMaterial;
        float nextLodCheckTime;

        bool wasUnderwater;
        bool origFog;
        Color origFogColor;
        float origFogDensity;
        FogMode origFogMode;

        public WorldDensity Density => density;

        class FishSchoolGroup
        {
            public FishSpecies species;
            public FishSpeciesProfile profile;
            public Vector3 waypoint;
            public float timer;
            public float minWaterDepth;
        }

        class OceanFishAgent
        {
            public FishSchoolGroup group;
            public Transform tr;
            public MeshRenderer mr;
            public MaterialPropertyBlock mpb;
            public Quaternion baseRot;
            public Vector3 personalOffset;
            public float baseSpeed;
            public float curSpeed;
            public float bankAngle;
            public float phase;
            public float dartTimer;
            public bool wasDarting;
        }

        void Start()
        {
            density = new WorldDensity(settings);
            SetupMaterials();

            origFog = RenderSettings.fog;
            origFogColor = RenderSettings.fogColor;
            origFogDensity = RenderSettings.fogDensity;
            origFogMode = RenderSettings.fogMode;

            // Pastikan chunk tepat di bawah posisi awal pemain langsung jadi di frame 0 agar tidak jatuh
            if (player != null)
            {
                var center = new Vector2Int(
                    Mathf.FloorToInt(player.position.x / chunkSize),
                    Mathf.FloorToInt(player.position.z / chunkSize));
                lastCenter = center;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        for (int y = 0; y < heightInChunks; y++)
                        {
                            var c = new Vector3Int(center.x + dx, y, center.y + dz);
                            if (!chunks.ContainsKey(c)) chunks[c] = CreateChunk(c);
                        }
                Enqueue(center);

                // Pastikan pemain tidak di bawah permukaan tanah saat mulai
                float surf = density.SurfaceHeight(player.position.x, player.position.z);
                if (player.position.y < surf + 0.15f)
                {
                    var cc = player.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    player.position = new Vector3(player.position.x, surf + 0.5f, player.position.z);
                    if (cc != null) cc.enabled = true;
                }

                SpawnOceanFishSchool();
            }
        }

        void SetupMaterials()
        {
            if (material == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(sh);
            }
            material.color = Color.white;
            material.mainTexture = MakePalette();
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", material.mainTexture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.08f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.08f);

            if (waterMaterial == null)
            {
                // Shader laut baru: ombak Gerstner bergerak, riak, busa, pantulan langit, & kilau matahari
                Shader ocean = Shader.Find("Eldara/OceanWaveWater");
                if (ocean != null)
                {
                    waterMaterial = new Material(ocean) { name = "M_OceanWorld_WaveWater" };
                    waterMaterial.SetColor("_SkyHorizon", RenderSettings.fogColor);
                    waterMaterial.SetColor("_SkyZenith", new Color(0.25f, 0.50f, 0.86f, 1f));
                    waterMaterial.SetFloat("_WaveHeight", waveHeight);
                    waterMaterial.SetFloat("_WaveSpeed", waveSpeed);
                    waterMaterial.SetFloat("_Choppy", waveChoppiness);
                }
                else
                {
                    Shader ws = Shader.Find("Eldara/RealisticWater");
                    if (ws != null)
                    {
                        waterMaterial = new Material(ws) { name = "M_OceanWorld_Water" };
                        waterMaterial.SetColor("_DeepColor", new Color(0.04f, 0.30f, 0.54f, 0.78f));
                        waterMaterial.SetColor("_ShallowColor", new Color(0.14f, 0.72f, 0.86f, 0.45f));
                        waterMaterial.SetColor("_FresnelColor", new Color(0.85f, 0.96f, 1.0f, 0.88f));
                        waterMaterial.SetFloat("_Smoothness", 0.95f);
                    }
                    else
                    {
                        Shader fallback = Shader.Find("Sprites/Default");
                        waterMaterial = new Material(fallback);
                        waterMaterial.color = new Color(0.10f, 0.52f, 0.80f, 0.52f);
                    }
                }
            }
            else if (waterMaterial.HasProperty("_WaveHeight"))
            {
                waterMaterial.SetFloat("_WaveHeight", waveHeight);
                waterMaterial.SetFloat("_WaveSpeed", waveSpeed);
                waterMaterial.SetFloat("_Choppy", waveChoppiness);
            }
        }

        // Palet 4x2: kolom = dasar laut dalam, pasir karang hangat, pasir pantai, rumput pulau. Baris bawah = permukaan, atas = batu.
        static Texture2D MakePalette()
        {
            var t = new Texture2D(4, 2, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixel(0, 0, new Color(0.28f, 0.36f, 0.34f)); // dasar laut sejuk/dalam
            t.SetPixel(1, 0, new Color(0.84f, 0.80f, 0.56f)); // pasir karang hangat
            t.SetPixel(2, 0, new Color(0.93f, 0.85f, 0.62f)); // pasir pantai
            t.SetPixel(3, 0, new Color(0.30f, 0.58f, 0.22f)); // rumput pulau
            t.SetPixel(0, 1, new Color(0.24f, 0.27f, 0.29f)); // batu laut dalam
            t.SetPixel(1, 1, new Color(0.42f, 0.40f, 0.37f)); // batu karang
            t.SetPixel(2, 1, new Color(0.46f, 0.43f, 0.38f)); // batu pantai
            t.SetPixel(3, 1, new Color(0.40f, 0.39f, 0.37f)); // batu tebing pulau
            t.Apply();
            return t;
        }

        void Update()
        {
            if (player == null || density == null) return;

            var center = new Vector2Int(
                Mathf.FloorToInt(player.position.x / chunkSize),
                Mathf.FloorToInt(player.position.z / chunkSize));

            if (center != lastCenter)
            {
                lastCenter = center;
                Unload(center);
                Enqueue(center);
            }

            int built = 0;
            while (queue.Count > 0 && built < chunksPerFrame)
            {
                var c = queue.Dequeue();
                if (chunks.ContainsKey(c)) continue;
                var ch = CreateChunk(c);
                chunks[c] = ch;
                if (ch != null) built++; // hanya hitung chunk yang benar-benar ada mesh-nya
            }

            if (Time.time >= nextLodCheckTime)
            {
                nextLodCheckTime = Time.time + 0.25f;
                UpdateChunkRenderLOD();
            }

            UpdateUnderwater();
            UpdateFishSchool();
        }

        void UpdateChunkRenderLOD()
        {
            Vector3 pp = player.position;
            float rSq = renderDistance * renderDistance;
            float dSq = decorDistance * decorDistance;
            float cSq = colliderDistance * colliderDistance;
            foreach (var kv in chunks)
            {
                if (kv.Value != null)
                    kv.Value.UpdateRenderLOD(pp, rSq, dSq, cSq);
            }
        }

        void UpdateUnderwater()
        {
            Camera cam = Camera.main;
            Vector3 p = cam != null ? cam.transform.position : player.position + Vector3.up * 1.4f;
            bool under = p.y < settings.seaLevel - 0.05f;
            if (under == wasUnderwater) return;
            wasUnderwater = under;

            if (under)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = underwaterColor;
                RenderSettings.fogDensity = underwaterFogDensity;
            }
            else
            {
                RenderSettings.fog = origFog;
                RenderSettings.fogMode = origFogMode;
                RenderSettings.fogColor = origFogColor;
                RenderSettings.fogDensity = origFogDensity;
            }
        }

        void SpawnOceanFishSchool()
        {
            var root = new GameObject("Ocean_Fish_School");
            root.transform.SetParent(transform, false);

            fishMaterial = OceanFishFactory.CreateSharedFishMaterial();

            // 9 kawanan beragam (8 spesies realistis ala Minecraft, non-kotak) total ~34 ikan
            FishSpecies[] schoolSpecies =
            {
                FishSpecies.Clownfish,
                FishSpecies.BlueTang,
                FishSpecies.Butterflyfish,
                FishSpecies.MoorishIdol,
                FishSpecies.Parrotfish,
                FishSpecies.Pufferfish,
                FishSpecies.Cod,
                FishSpecies.Salmon,
                FishSpecies.BlueTang
            };

            for (int g = 0; g < schoolSpecies.Length; g++)
            {
                FishSpecies sp = schoolSpecies[g];
                FishSpeciesProfile prof = OceanFishFactory.GetProfile(sp);
                float minDepth = prof.prefersDeepWater ? 2.8f : 1.9f;

                Vector3 groupOrigin;
                bool hasOrigin = TryPickWaterSpotNearPlayer(62f, minDepth, out groupOrigin);

                Vector3 groupWp;
                if (!TryPickWaterSpotNearPlayer(62f, minDepth, out groupWp))
                    groupWp = groupOrigin;

                var grp = new FishSchoolGroup
                {
                    species = sp,
                    profile = prof,
                    waypoint = groupWp,
                    timer = Random.Range(4f, 9f),
                    minWaterDepth = minDepth
                };
                fishGroups.Add(grp);

                int count = Random.Range(prof.schoolMin, prof.schoolMax + 1);
                for (int i = 0; i < count; i++)
                {
                    float phase = Random.Range(0f, 60f);
                    float spd = Random.Range(prof.minSpeed, prof.maxSpeed);

                    MeshRenderer mr;
                    MaterialPropertyBlock mpb;
                    GameObject go = OceanFishFactory.CreateFish(
                        sp, root.transform, fishMaterial, phase, prof.swimFreq, out mr, out mpb);
                    go.name = "Fish_" + prof.displayName + "_" + g + "_" + i;

                    Vector3 personalOff = new Vector3(
                        Random.Range(-2.6f, 2.6f),
                        Random.Range(-0.75f, 0.75f),
                        Random.Range(-2.6f, 2.6f));

                    if (hasOrigin)
                    {
                        Vector3 pos = groupOrigin + personalOff;
                        float floor = density.SurfaceHeight(pos.x, pos.z);
                        if (floor < settings.seaLevel - 1.5f)
                        {
                            pos.y = Mathf.Clamp(pos.y, floor + 0.70f, settings.seaLevel - 0.65f);
                            go.transform.position = pos;
                        }
                        else
                        {
                            go.transform.position = groupOrigin;
                        }
                    }
                    else
                    {
                        go.SetActive(false);
                    }

                    Quaternion initRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    go.transform.rotation = initRot;

                    fishSchool.Add(new OceanFishAgent
                    {
                        group = grp,
                        tr = go.transform,
                        mr = mr,
                        mpb = mpb,
                        baseRot = initRot,
                        personalOffset = personalOff,
                        baseSpeed = spd,
                        curSpeed = spd,
                        bankAngle = 0f,
                        phase = phase,
                        dartTimer = 0f,
                        wasDarting = false
                    });
                }
            }
        }

        bool TryPickWaterSpotNearPlayer(float radius, float minWaterDepth, out Vector3 spot)
        {
            Vector3 p = player != null ? player.position : Vector3.zero;
            for (int attempt = 0; attempt < 45; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(6f, radius);
                float x = p.x + Mathf.Cos(ang) * r;
                float z = p.z + Mathf.Sin(ang) * r;
                float floor = density.SurfaceHeight(x, z);
                if (floor < settings.seaLevel - minWaterDepth)
                {
                    float minY = floor + 0.75f;
                    float maxY = Mathf.Max(minY + 0.1f, settings.seaLevel - 0.65f);
                    float y = Random.Range(minY, maxY);
                    spot = new Vector3(x, y, z);
                    return true;
                }
            }
            spot = new Vector3(p.x, settings.seaLevel - 2.0f, p.z);
            return false;
        }

        void UpdateFishSchool()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f || fishSchool.Count == 0) return;

            Vector3 pp = player.position;
            float now = Time.time;

            // Perbarui tujuan (waypoint) tiap kawanan ikan agar berenang berkelompok secara alami
            for (int g = 0; g < fishGroups.Count; g++)
            {
                var grp = fishGroups[g];
                grp.timer -= dt;
                Vector3 toPlayer = grp.waypoint - pp;
                if (grp.timer <= 0f || (toPlayer.x * toPlayer.x + toPlayer.z * toPlayer.z) > 66f * 66f)
                {
                    Vector3 nextWp;
                    if (TryPickWaterSpotNearPlayer(60f, grp.minWaterDepth, out nextWp))
                        grp.waypoint = nextWp;
                    grp.timer = Random.Range(5f, 11f);
                }
            }

            for (int i = 0; i < fishSchool.Count; i++)
            {
                var f = fishSchool[i];
                if (f.tr == null) continue;

                // Jika nonaktif atau terlalu jauh dari pemain, pindahkan dekat kawanan / titik air baru
                Vector3 diffP = f.tr.position - pp;
                if (!f.tr.gameObject.activeSelf || diffP.sqrMagnitude > 76f * 76f)
                {
                    Vector3 newPos;
                    if (TryPickWaterSpotNearPlayer(58f, f.group.minWaterDepth, out newPos))
                    {
                        f.tr.gameObject.SetActive(true);
                        f.tr.position = newPos;
                        f.group.waypoint = newPos + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f));
                    }
                    else
                    {
                        f.tr.gameObject.SetActive(false);
                        continue;
                    }
                }

                // Reaksi alami bila pemain berenang sangat dekat: ikan melesat singkat menjauh sedikit
                if (diffP.sqrMagnitude < 3.6f * 3.6f && f.dartTimer <= 0f)
                {
                    f.dartTimer = Random.Range(0.9f, 1.6f);
                }
                if (f.dartTimer > 0f) f.dartTimer -= dt;
                bool darting = f.dartTimer > 0f;

                if (darting != f.wasDarting)
                {
                    f.wasDarting = darting;
                    float freq = f.group.profile.swimFreq * (darting ? 1.55f : 1.0f);
                    float amp  = f.group.profile.swimAmp  * (darting ? 1.25f : 1.0f);
                    OceanFishFactory.UpdateSwimParams(f.mr, f.mpb, freq, amp);
                }

                // Target personal mengelilingi waypoint kawanan dengan ayunan halus agar tidak menumpuk
                Vector3 drift = new Vector3(
                    Mathf.Sin(now * 0.45f + f.phase) * 1.4f,
                    Mathf.Sin(now * 0.70f + f.phase * 1.3f) * 0.35f,
                    Mathf.Cos(now * 0.42f + f.phase) * 1.4f);
                Vector3 target = f.group.waypoint + f.personalOffset + drift;

                // Jika pemain sangat dekat, arahkan sedikit menjauh dari pemain
                if (darting)
                {
                    Vector3 away = diffP;
                    away.y *= 0.25f;
                    if (away.sqrMagnitude > 0.01f)
                        target = f.tr.position + away.normalized * 8f;
                }

                Vector3 toTarget = target - f.tr.position;
                Vector3 swimDir = new Vector3(toTarget.x, Mathf.Clamp(toTarget.y, -0.26f, 0.26f), toTarget.z);

                float targetBank = 0f;
                if (swimDir.sqrMagnitude > 0.02f)
                {
                    Vector3 desiredFwd = swimDir.normalized;
                    Vector3 curFlat = f.baseRot * Vector3.forward;
                    curFlat.y = 0f;
                    Vector3 desFlat = new Vector3(desiredFwd.x, 0f, desiredFwd.z);
                    if (curFlat.sqrMagnitude > 0.001f && desFlat.sqrMagnitude > 0.001f)
                    {
                        float yawDiff = Vector3.SignedAngle(curFlat.normalized, desFlat.normalized, Vector3.up);
                        targetBank = Mathf.Clamp(-yawDiff * 0.45f, -22f, 22f);
                    }

                    float turnRate = darting ? 4.8f : 2.2f;
                    f.baseRot = Quaternion.Slerp(f.baseRot, Quaternion.LookRotation(desiredFwd), dt * turnRate);
                }

                f.bankAngle = Mathf.Lerp(f.bankAngle, targetBank, dt * 4.0f);
                f.tr.rotation = f.baseRot * Quaternion.Euler(0f, 0f, f.bankAngle);

                // Kecepatan renang dinamis (burst & glide alami)
                float pulse = 0.88f + 0.22f * Mathf.Sin(now * 0.85f + f.phase);
                float desiredSpd = f.baseSpeed * pulse * (darting ? 1.85f : 1.0f);
                f.curSpeed = Mathf.Lerp(f.curSpeed, desiredSpd, dt * 3.5f);

                Vector3 fwd = f.baseRot * Vector3.forward;
                Vector3 nextPos = f.tr.position + fwd * (f.curSpeed * dt);
                Vector3 aheadPos = f.tr.position + fwd * 2.4f;

                float floor = density.SurfaceHeight(nextPos.x, nextPos.z);
                float floorAhead = density.SurfaceHeight(aheadPos.x, aheadPos.z);

                // Jika mendekati pantai/bukit, putar balik halus ke perairan dalam (jangan pernah naik ke daratan!)
                if (floor >= settings.seaLevel - 1.4f || floorAhead >= settings.seaLevel - 1.25f)
                {
                    Vector3 seaTgt;
                    if (TryPickWaterSpotNearPlayer(58f, f.group.minWaterDepth, out seaTgt))
                        f.group.waypoint = seaTgt;
                    f.baseRot = Quaternion.Euler(0f, 145f, 0f) * f.baseRot;
                    f.tr.rotation = f.baseRot;
                }
                else
                {
                    nextPos.y = Mathf.Clamp(nextPos.y, floor + 0.65f, settings.seaLevel - 0.60f);
                    f.tr.position = nextPos;
                }
            }
        }

        void Enqueue(Vector2Int center)
        {
            queue.Clear();
            var list = new List<Vector3Int>();
            int r = viewRadius;
            int minChunkCoord = -Mathf.FloorToInt(settings.worldHalfSize / chunkSize);
            int maxChunkCoord =  Mathf.FloorToInt(settings.worldHalfSize / chunkSize);

            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (dx * dx + dz * dz > r * r) continue;
                    int cx = center.x + dx;
                    int cz = center.y + dz;
                    if (cx < minChunkCoord || cx > maxChunkCoord || cz < minChunkCoord || cz > maxChunkCoord) continue;

                    // Cek estimasi tinggi permukaan di kolom chunk ini agar tidak memproses chunk langit/bawah tanah kosong
                    float midX = (cx + 0.5f) * chunkSize;
                    float midZ = (cz + 0.5f) * chunkSize;
                    float hMid = density.SurfaceHeight(midX, midZ);
                    float minY = Mathf.Min(hMid, settings.seaLevel) - 8f;
                    float maxY = Mathf.Max(hMid, settings.seaLevel) + 8f;
                    int minCY = Mathf.Max(0, Mathf.FloorToInt(minY / chunkSize));
                    int maxCY = Mathf.Min(heightInChunks - 1, Mathf.FloorToInt(maxY / chunkSize));

                    for (int y = minCY; y <= maxCY; y++)
                    {
                        var c = new Vector3Int(cx, y, cz);
                        if (!chunks.ContainsKey(c)) list.Add(c);
                    }
                }

            foreach (var c in list.OrderBy(k => (k.x - center.x) * (k.x - center.x) + (k.z - center.y) * (k.z - center.y)))
                queue.Enqueue(c);
        }

        void Unload(Vector2Int center)
        {
            var remove = new List<Vector3Int>();
            foreach (var kv in chunks)
            {
                var c = kv.Key;
                if (Mathf.Abs(c.x - center.x) > viewRadius + 1 || Mathf.Abs(c.z - center.y) > viewRadius + 1)
                    remove.Add(c);
            }
            foreach (var c in remove)
            {
                if (chunks[c] != null) Destroy(chunks[c].gameObject);
                chunks.Remove(c);
            }
        }

        WorldChunk CreateChunk(Vector3Int c)
        {
            var go = new GameObject("Chunk " + c.x + "," + c.y + "," + c.z);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(c.x * chunkSize, c.y * chunkSize, c.z * chunkSize);

            var chunk = go.AddComponent<WorldChunk>();
            if (!chunk.Build(density, settings, c, chunkSize, material, waterMaterial))
            {
                Destroy(go);
                return null;
            }
            return chunk;
        }

        void OnDisable()
        {
            if (wasUnderwater)
            {
                RenderSettings.fog = origFog;
                RenderSettings.fogMode = origFogMode;
                RenderSettings.fogColor = origFogColor;
                RenderSettings.fogDensity = origFogDensity;
                wasUnderwater = false;
            }
        }

        void OnDestroy()
        {
            if (fishMaterial != null)
            {
                Destroy(fishMaterial);
                fishMaterial = null;
            }
        }
    }
}
