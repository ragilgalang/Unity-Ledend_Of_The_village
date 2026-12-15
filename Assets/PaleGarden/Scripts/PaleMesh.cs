using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Pembangun mesh. Alpha warna vertex = bobot tiupan angin.
public class PaleMesh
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

    public void Card(Vector3 center, Vector3 right, Vector3 up, Vector3 normal, Color color, float windBottom, float windTop)
    {
        int i = v.Count;
        Color low = color; low.a = windBottom;
        Color high = color; high.a = windTop;
        Vertex(center - right - up, normal, new Vector2(0, 0), low);
        Vertex(center + right - up, normal, new Vector2(1, 0), low);
        Vertex(center + right + up, normal, new Vector2(1, 1), high);
        Vertex(center - right + up, normal, new Vector2(0, 1), high);
        Triangle(i, i + 2, i + 1);
        Triangle(i, i + 3, i + 2);
    }

    public void Tube(Vector3 a, Vector3 b, float ra, float rb, Color color, int sides = 10)
    {
        Vector3 dir = (b - a).normalized;
        Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
        Vector3 other = Vector3.Cross(dir, side);
        int start = v.Count;
        float length = Vector3.Distance(a, b);
        color.a = 0f;
        for (int i = 0; i <= sides; i++)
        {
            float ang = i * Mathf.PI * 2f / sides;
            Vector3 nor = side * Mathf.Cos(ang) + other * Mathf.Sin(ang);
            Vertex(a + nor * ra, nor, new Vector2((float)i / sides, 0), color);
            Vertex(b + nor * rb, nor, new Vector2((float)i / sides, length / 3f), color);
        }
        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            Triangle(k, k + 2, k + 1);
            Triangle(k + 1, k + 2, k + 3);
        }
    }

    public void Blob(Vector3 center, Vector3 radius, float bump, Color color, int lat = 10, int lon = 14)
    {
        int start = v.Count;
        color.a = 0f;
        for (int y = 0; y <= lat; y++)
            for (int x = 0; x <= lon; x++)
            {
                float theta = Mathf.PI * y / lat, phi = Mathf.PI * 2f * x / lon;
                var d = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                float r = 1f + (Mathf.PerlinNoise(d.x * 2.3f + center.x, d.z * 2.3f + d.y * 1.7f + center.z) - 0.5f) * bump;
                Vertex(center + Vector3.Scale(d * r, radius), d, new Vector2((float)x / lon, (float)y / lat), color);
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
