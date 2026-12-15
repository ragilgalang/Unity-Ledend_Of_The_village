using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Pembangun mesh sederhana. Alpha warna = bobot gerak pada shader.
public class OceanMeshBuilder
{
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Vector3> n = new List<Vector3>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Color> c = new List<Color>();
    readonly List<int> t = new List<int>();

    public int Count => v.Count;

    public void Vertex(Vector3 p, Vector3 normal, Vector2 tex, Color color)
    {
        v.Add(p); n.Add(normal); uv.Add(tex); c.Add(color);
    }

    public void Triangle(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }

    public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 normal, Color low, Color high)
    {
        int i = v.Count;
        Vertex(a, normal, new Vector2(0, 0), low);
        Vertex(b, normal, new Vector2(1, 0), low);
        Vertex(d, normal, new Vector2(1, 1), high);
        Vertex(e, normal, new Vector2(0, 1), high);
        Triangle(i, i + 2, i + 1);
        Triangle(i, i + 3, i + 2);
    }

    public void Tube(Vector3 a, Vector3 b, float ra, float rb, Color ca, Color cb, int sides = 8)
    {
        Vector3 dir = (b - a).normalized;
        Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
        Vector3 other = Vector3.Cross(dir, side);
        int start = v.Count;
        for (int i = 0; i <= sides; i++)
        {
            float ang = i * Mathf.PI * 2f / sides;
            Vector3 nor = side * Mathf.Cos(ang) + other * Mathf.Sin(ang);
            Vertex(a + nor * ra, nor, new Vector2((float)i / sides, 0), ca);
            Vertex(b + nor * rb, nor, new Vector2((float)i / sides, 1), cb);
        }
        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            Triangle(k, k + 2, k + 1);
            Triangle(k + 1, k + 2, k + 3);
        }
    }

    public void Box(Vector3 center, Vector3 size, Quaternion rot, Color color)
    {
        Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
        for (int a = 0; a < 3; a++)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 nor = axes[a] * s, u = axes[(a + 1) % 3], w = axes[(a + 2) % 3];
                Vector3 h = size * 0.5f;
                Vector3 P(float x, float y) => center + rot * Vector3.Scale(nor + u * x + w * y, h);
                Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), rot * nor, color, color);
            }
    }

    /// Bola gepeng/bergelombang: batu, karang otak, kubah ubur-ubur.
    public void Blob(Vector3 center, Vector3 radius, float bump, float frequency, Color color, int lat = 14, int lon = 20, float maxTheta = Mathf.PI)
    {
        int start = v.Count;
        for (int y = 0; y <= lat; y++)
            for (int x = 0; x <= lon; x++)
            {
                float theta = maxTheta * y / lat, phi = Mathf.PI * 2f * x / lon;
                var d = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                float r = 1f + (Mathf.PerlinNoise(d.x * frequency + center.x, d.z * frequency + d.y * frequency + center.z) - 0.5f) * bump;
                Vertex(center + Vector3.Scale(d * r, radius), d, new Vector2((float)x / lon * 2f, (float)y / lat), color);
            }
        for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i = start + y * (lon + 1) + x;
                Triangle(i, i + 1, i + lon + 1);
                Triangle(i + 1, i + lon + 2, i + lon + 1);
            }
    }

    public Mesh Build(string name)
    {
        var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }
}
