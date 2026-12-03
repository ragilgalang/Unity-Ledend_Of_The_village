using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Memuat dan membuang chunk di sekitar pemain.
/// Pasang di GameObject kosong, isi Player (mis. Main Camera) dan Material.
/// </summary>
public class CaveWorld : MonoBehaviour
{
    public Transform player;
    public Material material;
    public CaveSettings settings = new CaveSettings();

    [Min(8)] public int chunkSize = 16;
    [Tooltip("Jarak muat dalam satuan chunk (horizontal)")]
    public int viewRadius = 5;
    [Tooltip("Tinggi dunia dalam chunk. 6 x 16 = 96 unit")]
    public int heightInChunks = 6;
    [Tooltip("Berapa chunk dibuat per frame (kecil = lebih halus, tapi muat lebih lambat)")]
    public int chunksPerFrame = 2;

    CaveDensity density;
    readonly Dictionary<Vector3Int, CaveChunk> chunks = new Dictionary<Vector3Int, CaveChunk>();
    readonly Queue<Vector3Int> queue = new Queue<Vector3Int>();
    Vector2Int lastCenter = new Vector2Int(int.MinValue, int.MinValue);

    void Start()
    {
        density = new CaveDensity(settings);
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
            chunks[c] = CreateChunk(c);
            built++;
        }
    }

    void Enqueue(Vector2Int center)
    {
        queue.Clear();
        var list = new List<Vector3Int>();
        int r = viewRadius;
        for (int dx = -r; dx <= r; dx++)
            for (int dz = -r; dz <= r; dz++)
            {
                if (dx * dx + dz * dz > r * r) continue;
                for (int y = 0; y < heightInChunks; y++)
                {
                    var c = new Vector3Int(center.x + dx, y, center.y + dz);
                    if (!chunks.ContainsKey(c)) list.Add(c);
                }
            }

        // chunk terdekat dibuat lebih dulu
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

    CaveChunk CreateChunk(Vector3Int c)
    {
        var go = new GameObject("Chunk " + c.x + "," + c.y + "," + c.z);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(c.x * chunkSize, c.y * chunkSize, c.z * chunkSize);

        var chunk = go.AddComponent<CaveChunk>();
        if (!chunk.Build(density, c, chunkSize, material))
        {
            Destroy(go);
            return null; // chunk kosong, tetap dicatat (null) supaya tidak dihitung ulang
        }
        return chunk;
    }
}
