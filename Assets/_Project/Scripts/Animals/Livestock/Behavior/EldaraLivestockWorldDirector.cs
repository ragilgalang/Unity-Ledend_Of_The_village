using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Director pemunculan dinamis ala Minecraft saat pemain menjelajahi luar desa & seluruh bioma darat
/// (Plains, BirchForest, TaigaSnow, DesertSavanna, BadlandsMesa, Jungle, Hutan Peri),
/// sambil memblokir total kemunculan di Rawa dan Lautan.
/// </summary>
public class EldaraLivestockWorldDirector : MonoBehaviour
{
    private const float CheckIntervalSec = 5.0f;
    private const int MaxGlobalLivestock = 175;
    private const int DesiredNearbyLivestock = 6;
    private const float NearbyCheckRadius = 85f;

    private float checkTimer = 4.0f;
    private Transform playerTransform;
    private Transform dynamicGroup;
    private int dynamicCounter;

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (!EldaraLivestockSpawner.IsSceneEligible(SceneManager.GetActiveScene())) return;

        var w = EldaraWorldStore.ActiveWorld;
        if (w != null && w.cheatsEnabled && !w.mobSpawning) return;

        checkTimer -= Time.deltaTime;
        if (checkTimer > 0f) return;
        checkTimer = CheckIntervalSec;

        if (playerTransform == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;
            if (playerTransform == null) return;
        }

        Vector3 pPos = playerTransform.position;
        if (!EldaraLivestockSpawner.IsPositionEligibleForLivestock(pPos.x, pPos.z))
            return;

        var all = FindObjectsByType<EldaraLivestockAI>(FindObjectsSortMode.None);
        if (all.Length >= MaxGlobalLivestock) return;

        int nearby = 0;
        var occupied = new List<Vector3>(all.Length);
        float nearSq = NearbyCheckRadius * NearbyCheckRadius;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            Vector3 ap = all[i].transform.position;
            occupied.Add(ap);
            float dx = ap.x - pPos.x;
            float dz = ap.z - pPos.z;
            if (dx * dx + dz * dz <= nearSq) nearby++;
        }

        if (nearby >= DesiredNearbyLivestock) return;

        var rng = new System.Random(System.Environment.TickCount ^ (dynamicCounter * 7919));
        for (int attempt = 0; attempt < 10; attempt++)
        {
            float dist = 34f + (float)rng.NextDouble() * 42f;
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float cx = pPos.x + Mathf.Cos(ang) * dist;
            float cz = pPos.z + Mathf.Sin(ang) * dist;

            if (!EldaraLivestockSpawner.IsPositionEligibleForLivestock(cx, cz))
                continue;

            LivestockSpecies sp = EldaraLivestockSpawner.PickBiomeWeightedSpecies(cx, cz, rng);
            int herdSize = Mathf.Min(MaxGlobalLivestock - all.Length, rng.Next(2, 4));
            if (herdSize <= 0) return;

            if (dynamicGroup == null)
            {
                var go = new GameObject("DynamicBiome_Herds");
                go.transform.SetParent(transform, false);
                dynamicGroup = go.transform;
            }

            int spawned = 0;
            for (int m = 0; m < herdSize; m++)
            {
                if (!EldaraLivestockSpawner.TryFindClearPastureSpot(new Vector3(cx, 0f, cz), 9f, sp, occupied, rng, out Vector3 spot))
                    continue;
                occupied.Add(spot);
                int variant = rng.Next(0, sp == LivestockSpecies.Sheep ? 4 : 3);
                float yaw = (float)rng.NextDouble() * 360f;
                dynamicCounter++;
                EldaraLivestockSpawner.SpawnSingleLivestock(sp, variant, spot, yaw, dynamicGroup, dynamicCounter);
                spawned++;
            }

            if (spawned > 0) break;
        }
    }
}
