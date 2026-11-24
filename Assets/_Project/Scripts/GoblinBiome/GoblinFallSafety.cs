using UnityEngine;

/// <summary>
/// Pengaman jatuh untuk Player di Goblin Biome.
/// - Menyimpan posisi terakhir yang menapak tanah.
/// - Jika Player menembus Terrain / jatuh di bawah batas, Player dikembalikan ke tanah
///   (raycast dari atas) atau ke posisi aman terakhir.
/// </summary>
[DefaultExecutionOrder(500)]
public class GoblinFallSafety : MonoBehaviour
{
    public float fallLimitBelowGround = 3f;   // toleransi di bawah permukaan terrain
    public float absoluteMinY = -10f;
    public Vector3 fallbackSpawn;

    CharacterController _cc;
    Vector3 _lastSafe;
    bool _hasSafe;
    float _nextCheck;

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _lastSafe = fallbackSpawn != Vector3.zero ? fallbackSpawn : transform.position;
    }

    void Update()
    {
        if (_cc != null && _cc.enabled && _cc.isGrounded && transform.position.y > absoluteMinY)
        {
            _lastSafe = transform.position;
            _hasSafe = true;
        }

        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + 0.25f;

        var t = Terrain.activeTerrain;
        float groundY = t != null
            ? t.SampleHeight(transform.position) + t.transform.position.y
            : absoluteMinY;

        bool belowTerrain = t != null && transform.position.y < groundY - fallLimitBelowGround;
        bool belowWorld = transform.position.y < absoluteMinY;
        if (belowTerrain || belowWorld) Rescue(t, groundY);
    }

    void Rescue(Terrain t, float groundY)
    {
        Vector3 target;
        if (t != null && transform.position.y < groundY && InsideTerrainXZ(t, transform.position))
            target = new Vector3(transform.position.x, groundY + 0.4f, transform.position.z);
        else if (_hasSafe)
            target = _lastSafe + Vector3.up * 0.3f;
        else
            target = fallbackSpawn != Vector3.zero ? fallbackSpawn : _lastSafe + Vector3.up * 2f;

        bool was = _cc != null && _cc.enabled;
        if (_cc != null) _cc.enabled = false;
        transform.position = target;
        Physics.SyncTransforms();
        if (_cc != null) _cc.enabled = was;
        Debug.Log($"[GoblinFallSafety] Player diselamatkan ke {target}");
    }

    static bool InsideTerrainXZ(Terrain t, Vector3 p)
    {
        var o = t.transform.position;
        var s = t.terrainData.size;
        return p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z;
    }
}
