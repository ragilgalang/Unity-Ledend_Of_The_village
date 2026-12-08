using UnityEngine;

namespace Eldara
{
    /// <summary>
    /// Sumber tunggal geometri tata letak Danau Desa Eldara (-62, 0): garis pantai, titik dermaga,
    /// dan titik berdiri para nelayan. Dipakai bersama oleh pembangun danau (dermaga, batu tepi),
    /// dekorasi bunga &amp; rumput tepi danau, serta penempatan NPC Nelayan agar semuanya selalu
    /// menapak di DARAT / papan dermaga dan tidak pernah tercebur ke lereng cekungan danau.
    /// Semua koordinat memakai skala "ld" (jarak ternormalisasi danau): ld = 1.0 tepat garis pantai ideal,
    /// ld &lt;= 1.08 adalah cekungan berair, ld &gt;= 1.16 sudah tanah datar aman.
    /// </summary>
    public static class EldaraLakeLayout
    {
        public const float CenterX = SmoothMinecraftWorldGenerator.VillageLakeCenterX;
        public const float CenterZ = SmoothMinecraftWorldGenerator.VillageLakeCenterZ;
        public const float RadiusX = SmoothMinecraftWorldGenerator.VillageLakeRadiusX;
        public const float RadiusZ = SmoothMinecraftWorldGenerator.VillageLakeRadiusZ;

        /// <summary>Batas tepi cekungan air (tinggi terrain mulai turun di bawah ld ini).</summary>
        public const float WaterRimLd = 1.08f;
        /// <summary>Ld minimal agar objek (bunga, nelayan) berdiri di tanah datar kering.</summary>
        public const float SafeLandLd = 1.16f;

        public const float EastDockWorldZ = -12f;

        public static float RadiusMul(float angleRad)
        {
            return 1f
                 + 0.08f * Mathf.Sin(angleRad * 2f + 0.4f)
                 + 0.05f * Mathf.Cos(angleRad * 3f - 0.7f);
        }

        /// <summary>Titik dunia (x, z) pada sudut parametrik <paramref name="angleRad"/> dan jarak ternormalisasi <paramref name="ld"/>.</summary>
        public static Vector2 PointAtAngle(float angleRad, float ld)
        {
            float m = RadiusMul(angleRad);
            return new Vector2(
                CenterX + Mathf.Cos(angleRad) * RadiusX * m * ld,
                CenterZ + Mathf.Sin(angleRad) * RadiusZ * m * ld);
        }

        public static float NormDist(float x, float z)
        {
            return SmoothMinecraftWorldGenerator.SampleVillageLakeNormDist(x, z);
        }

        /// <summary>
        /// Titik di sisi timur (east = true) atau barat danau pada <paramref name="worldZ"/> tertentu
        /// yang tepat berjarak ternormalisasi <paramref name="ld"/> dari pusat danau.
        /// </summary>
        public static Vector2 ShorePointAtZ(float worldZ, bool east, float ld)
        {
            float sign = east ? 1f : -1f;
            float lo = 0f;
            float hi = RadiusX * 3f;

            if (NormDist(CenterX, worldZ) >= ld)
                return new Vector2(CenterX, worldZ);

            for (int i = 0; i < 32; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (NormDist(CenterX + sign * mid, worldZ) < ld) lo = mid;
                else hi = mid;
            }
            return new Vector2(CenterX + sign * (lo + hi) * 0.5f, worldZ);
        }

        /// <summary>Yaw (derajat) agar objek di <paramref name="from"/> menghadap pusat danau di sepanjang Z-nya sendiri.</summary>
        public static float YawFacingLake(Vector2 from)
        {
            Vector2 d = new Vector2(CenterX - from.x, 0f);
            if (Mathf.Abs(d.x) < 0.001f) return 270f;
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Posisi X lokal (relatif pusat danau) titik pangkal Dermaga Nelayan timur (Z = -12).
        /// Dermaga dibangun tepat di bibir cekungan (ld ≈ 1.07) sehingga ujung daratnya menyentuh tanah.
        /// </summary>
        public static float EastDockLocalX()
        {
            return ShorePointAtZ(EastDockWorldZ, true, 1.07f).x - CenterX;
        }

        /// <summary>Titik berdiri nelayan di ujung dermaga timur (lantai papan setinggi 0.34m).</summary>
        public static Vector3 EastDockFishermanPos()
        {
            // Dek dermaga membentang dari local x -4.3 s/d +0.3 dari pangkal; berdiri 2.6m ke arah air, sejajar bakul ikan
            return new Vector3(CenterX + EastDockLocalX() - 2.6f, 0.34f, EastDockWorldZ - 0.15f);
        }

        public const float NorthFisherZ = 10.0f;
        public const float SouthFisherZ = -20.5f;
        public const float FisherLd = 1.24f;

        /// <summary>Titik berdiri Nelayan Utara (Bu Sari) di tanah datar kering tepi timur danau.</summary>
        public static Vector2 NorthFisherSpot() { return ShorePointAtZ(NorthFisherZ, true, FisherLd); }

        /// <summary>Titik berdiri Nelayan Selatan (Bang Jaka) di tanah datar kering tepi timur danau.</summary>
        public static Vector2 SouthFisherSpot() { return ShorePointAtZ(SouthFisherZ, true, FisherLd); }

        /// <summary>
        /// Apakah titik (x, z) berada di zona yang HARUS dikosongkan dari tanaman:
        /// air &amp; bibir pantai, koridor jembatan, area dermaga timur &amp; barat, serta lingkaran spot nelayan.
        /// </summary>
        public static bool IsShoreKeepoutZone(float x, float z)
        {
            float ld = NormDist(x, z);
            if (ld < SafeLandLd) return true;

            // Koridor jalan raya barat + pangkal jembatan lengkung
            if (Mathf.Abs(z) < 5.4f && Mathf.Abs(x - CenterX) < RadiusX * 1.9f) return true;

            // Dermaga Nelayan timur (Z = -12)
            if (x > CenterX && Mathf.Abs(z - EastDockWorldZ) < 4.2f && ld < 1.7f) return true;

            // Dermaga Pondok Danau barat
            if (x < CenterX && z > -23.8f && z < -11.0f && ld < 1.7f) return true;

            Vector2 p = new Vector2(x, z);
            if ((p - NorthFisherSpot()).sqrMagnitude < 2.6f * 2.6f) return true;
            if ((p - SouthFisherSpot()).sqrMagnitude < 2.6f * 2.6f) return true;

            return false;
        }
    }
}
