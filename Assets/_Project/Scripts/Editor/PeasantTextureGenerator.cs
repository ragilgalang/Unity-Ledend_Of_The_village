#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Generator Tekstur Prosedural Otomatis untuk Peasant Nolant.
    /// Memetakan koordinat UV ke bagian tubuh karakter (Topi Jerami, Wajah/Kulit, Baju Hijau, Celana, dan Sepatu Bot)
    /// dan merender tekstur 512x512 berkualitas tinggi yang disimpan sebagai PNG.
    /// </summary>
    public static class PeasantTextureGenerator
    {
        public const string TexturePath = "Assets/_Project/Art/Characters/Peasant_Nolant_Texture.png";
        public const string MaterialPath = "Assets/_Project/Art/Characters/M_Peasant_Nolant.mat";

        [MenuItem("Eldara/NPC/Generate Tekstur & Material Peasant", priority = 31)]
        public static Texture2D GenerateTextureAndMaterial()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/Peasant_Nolant.fbx");
            if (!fbx)
            {
                Debug.LogError("[PeasantTextureGenerator] Peasant_Nolant.fbx tidak ditemukan.");
                return null;
            }

            int texSize = 512;
            var tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false);

            // Default background: warna kain hijau petani
            Color bgGreen = new Color(0.24f, 0.45f, 0.28f, 1f);
            var clearCols = new Color[texSize * texSize];
            for (int i = 0; i < clearCols.Length; i++) clearCols[i] = bgGreen;
            tex.SetPixels(clearCols);

            // Cari semua Renderer (SkinnedMeshRenderer & MeshRenderer) di dalam FBX
            var renderers = fbx.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
                if (!mesh) continue;

                var verts = mesh.vertices;
                var uvs = mesh.uv;
                var tris = mesh.triangles;

                if (verts == null || uvs == null || tris == null) continue;

                bool isHat = r.name.Contains("Hat");

                for (int i = 0; i < tris.Length; i += 3)
                {
                    int i0 = tris[i];
                    int i1 = tris[i + 1];
                    int i2 = tris[i + 2];

                    Vector3 p0 = verts[i0];
                    Vector3 p1 = verts[i1];
                    Vector3 p2 = verts[i2];

                    Vector2 uv0 = uvs[i0];
                    Vector2 uv1 = uvs[i1];
                    Vector2 uv2 = uvs[i2];

                    // Tentukan tinggi rata-rata (koordinat Z atau Y tergantung orientasi Blender)
                    float z = (p0.z + p1.z + p2.z) / 3f;
                    float y = (p0.y + p1.y + p2.y) / 3f;
                    float x = (p0.x + p1.x + p2.x) / 3f;

                    // Mengingat di FBX bounds Z adalah 0 s.d 1.78m:
                    float height = z;
                    if (Mathf.Abs(y) > Mathf.Abs(z) * 1.5f) height = y;

                    Color triCol = GetColorForBodyPart(r.name, height, x, isHat);

                    RasterizeTriangle(tex, uv0, uv1, uv2, triCol, texSize);
                }
            }

            tex.Apply();

            // Simpan ke PNG
            byte[] pngData = tex.EncodeToPNG();
            File.WriteAllBytes(TexturePath, pngData);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);

            // Atur Texture Importer
            var texImporter = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (texImporter != null)
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = true;
                texImporter.filterMode = FilterMode.Bilinear;
                texImporter.SaveAndReimport();
            }

            var savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);

            // Buat / Update Material URP
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!mat)
            {
                var urpShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("URP/Lit") ?? Shader.Find("Standard");
                mat = new Material(urpShader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }

            mat.SetTexture("_BaseMap", savedTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            Debug.Log($"<color=#00FF88>✓ Tekstur & Material Peasant Nolant berhasil dibuat di:</color> {MaterialPath}");
            return savedTex;
        }

        private static Color GetColorForBodyPart(string partName, float z, float x, bool isHat)
        {
            if (isHat || partName.Contains("Hat"))
            {
                // Topi Jerami: Pita kulit di pangkal kerucut (z ~ 1.54 s.d 1.58)
                if (z >= 1.54f && z <= 1.58f)
                {
                    return new Color(0.30f, 0.18f, 0.10f); // Pita Kulit Topi Cokelat
                }
                return new Color(0.88f, 0.72f, 0.42f); // Topi Jerami Emas Alami (Straw Gold)
            }

            // Bagian Kepala, Rambut, Wajah, Leher
            if (z >= 1.34f)
            {
                // Poni rambut di dahi
                if (z >= 1.50f)
                {
                    return new Color(0.85f, 0.70f, 0.38f); // Rambut Pirang Jerami
                }
                // Detail mata / alis jika ada
                if (z >= 1.43f && z <= 1.48f && Mathf.Abs(x) < 0.07f)
                {
                    return new Color(0.18f, 0.12f, 0.08f); // Mata/Alis
                }
                return new Color(0.94f, 0.78f, 0.66f); // Warna Kulit Wajah Alami
            }

            // Badan / Baju Tunic & Lengan
            if (z >= 0.72f)
            {
                // Sabuk Pinggang
                if (z >= 0.70f && z <= 0.76f)
                {
                    return new Color(0.32f, 0.20f, 0.12f); // Sabuk Kulit Cokelat Tua
                }

                // Tangan / Telapak Tangan
                if (Mathf.Abs(x) > 0.40f && z < 1.05f)
                {
                    return new Color(0.94f, 0.78f, 0.66f); // Warna Kulit Tangan
                }

                // Baju Petani Hijau Rimba (Forest Peasant Green)
                return new Color(0.20f, 0.38f, 0.24f);
            }

            // Sabuk bawah
            if (z >= 0.68f)
            {
                return new Color(0.32f, 0.20f, 0.12f);
            }

            // Celana
            if (z >= 0.22f)
            {
                return new Color(0.45f, 0.36f, 0.28f); // Celana Katun Cokelat Bumi
            }

            // Sepatu Bot
            return new Color(0.16f, 0.11f, 0.08f); // Sepatu Bot Kulit Kering
        }

        private static void RasterizeTriangle(Texture2D tex, Vector2 uv0, Vector2 uv1, Vector2 uv2, Color col, int size)
        {
            Vector2 p0 = new Vector2(uv0.x * (size - 1), uv0.y * (size - 1));
            Vector2 p1 = new Vector2(uv1.x * (size - 1), uv1.y * (size - 1));
            Vector2 p2 = new Vector2(uv2.x * (size - 1), uv2.y * (size - 1));

            int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x))) - 1, 0, size - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x))) + 1, 0, size - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))) - 1, 0, size - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y))) + 1, 0, size - 1);

            float denom = (p1.y - p2.y) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.y - p2.y);
            if (Mathf.Abs(denom) < 0.0001f) return;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float w0 = ((p1.y - p2.y) * (x - p2.x) + (p2.x - p1.x) * (y - p2.y)) / denom;
                    float w1 = ((p2.y - p0.y) * (x - p2.x) + (p0.x - p2.x) * (y - p2.y)) / denom;
                    float w2 = 1f - w0 - w1;

                    // Berikan toleransi margin kecil (-0.02f) agar sambungan antar-poligon rapat (tanpa seam putih)
                    if (w0 >= -0.02f && w1 >= -0.02f && w2 >= -0.02f)
                    {
                        tex.SetPixel(x, y, col);
                    }
                }
            }
        }
    }
}
#endif
