using UnityEngine;

/// Penjaga Akar: hanya melangkah saat tidak terlihat kamera, lalu membeku saat dipandang.
public class PaleSentinel : MonoBehaviour
{
    public PaleGardenGenerator garden;
    public float speed = 2.2f;
    public float wakeDistance = 35f;
    public float stopDistance = 4f;

    void Update()
    {
        var cam = Camera.main;
        if (cam == null || garden == null) return;
        Vector3 toCamera = cam.transform.position - transform.position;
        toCamera.y = 0f;
        float distance = toCamera.magnitude;
        if (distance > wakeDistance || distance < stopDistance || IsSeen(cam)) return;

        Vector3 p = transform.position + toCamera.normalized * speed * Time.deltaTime;
        p.y = garden.transform.position.y + garden.Height(p.x - garden.transform.position.x, p.z - garden.transform.position.z);
        transform.position = p;
        transform.rotation = Quaternion.LookRotation(toCamera.normalized);
    }

    bool IsSeen(Camera cam)
    {
        for (int i = 0; i < 3; i++)
        {
            Vector3 v = cam.WorldToViewportPoint(transform.position + Vector3.up * (0.5f + i * 1.4f));
            if (v.z > 0f && v.x > -0.08f && v.x < 1.08f && v.y > -0.08f && v.y < 1.08f) return true;
        }
        return false;
    }
}
