using UnityEngine;

/// <summary>
/// Jenis gaya animasi tangan & tubuh pemain agar tiap aktivitas (menebang, menambang,
/// membajak, menanam, menebas pedang, memukul, makan) punya gerakan realistis yang berbeda.
/// </summary>
public enum PlayerActionStyle
{
    Punch,
    ChopWood,
    MineRock,
    TillFarm,
    PlantSeed,
    SwordSlash,
    EatFood
}

/// <summary>
/// Animasi prosedural realistis untuk Ki Wira (3rd-Person):
/// - Napas halus, langkah jalan/lari dinamis, panjat tangga bergantian.
/// - Animasi aksi 3-fase (Antisipasi -> Hentakan Bertenaga -> Pantulan & Pemulihan) yang
///   menggerakkan lengan kanan, lengan kiri penyeimbang, putaran/bungkuk torso, dan kepala
///   secara berbeda untuk menebang kayu, menambang batu, membajak sawah, menanam benih,
///   tebasan pedang bergantian, memanah, dan makan.
/// </summary>
public class KiWiraIdle : MonoBehaviour
{
    [Header("Napas")]
    public bool napas = true;

    [Header("Putar otomatis")]
    public bool putarOtomatis = false;
    public float kecepatanPutar = 25f;

    [Header("Jalan")]
    public bool jalanDiTempat = false;
    public float kecepatanJalan = 7f;
    public float sudutAyun = 26f;

    [Header("Lainnya")]
    public float waktuAwal = 0f;

    Transform modelRoot, torso, kepala, kakiKiri, kakiKanan, lenganKiri, lenganKanan;
    Vector3 pModelRoot;
    Quaternion rModelRoot, rTorso, rKakiKiri, rKakiKanan, rLenganKiri, rLenganKanan, rKepala;
    float waktu;
    float climbAnimPhase;
    float swimAnimPhase;

    // Status animasi aksi realistis (3-fase)
    PlayerActionStyle activeStyle = PlayerActionStyle.Punch;
    float actionTimer;
    float actionDuration = 0.36f;
    bool slashFlip;
    float bowDrawCharge;

    CharacterController cc;
    PlayerController playerCtrl;

    public void TriggerActionSwing(PlayerActionStyle style = PlayerActionStyle.Punch)
    {
        activeStyle = style;
        actionDuration = GetDurationForStyle(style);
        actionTimer = actionDuration;
        if (style == PlayerActionStyle.SwordSlash) slashFlip = !slashFlip;
    }

    public void SetBowDraw(float charge01) => bowDrawCharge = Mathf.Clamp01(charge01);

    public static float GetDurationForStyle(PlayerActionStyle style) => style switch
    {
        PlayerActionStyle.ChopWood   => 0.38f,
        PlayerActionStyle.MineRock   => 0.40f,
        PlayerActionStyle.TillFarm   => 0.42f,
        PlayerActionStyle.PlantSeed  => 0.34f,
        PlayerActionStyle.SwordSlash => 0.32f,
        PlayerActionStyle.EatFood    => 0.48f,
        _                            => 0.28f
    };

    void Start()
    {
        waktu = waktuAwal;
        Cari();
        cc = GetComponent<CharacterController>();
        playerCtrl = GetComponent<PlayerController>();
    }

    public void Cari()
    {
        modelRoot = transform.Find(KiWiraBuilder.NamaModel);
        torso = Temukan("Torso");
        kepala = Temukan("Kepala");
        kakiKiri = Temukan("Kaki_Kiri");
        kakiKanan = Temukan("Kaki_Kanan");
        lenganKiri = Temukan("Lengan_Kiri");
        lenganKanan = Temukan("Lengan_Kanan");

        if (modelRoot)
        {
            pModelRoot = modelRoot.localPosition;
            rModelRoot = modelRoot.localRotation;
        }
        if (torso) rTorso = torso.localRotation;
        if (kakiKiri) rKakiKiri = kakiKiri.localRotation;
        if (kakiKanan) rKakiKanan = kakiKanan.localRotation;
        if (lenganKiri) rLenganKiri = lenganKiri.localRotation;
        if (lenganKanan) rLenganKanan = lenganKanan.localRotation;
        if (kepala) rKepala = kepala.localRotation;
    }

    Transform Temukan(string nama)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == nama) return t;
        return null;
    }

    void Update()
    {
        if (!torso || !kakiKiri) Cari();

        if (putarOtomatis)
            transform.Rotate(0f, kecepatanPutar * Time.deltaTime, 0f, Space.World);

        // 1. Animasi khusus memanjat tangga
        if (playerCtrl != null && playerCtrl.IsClimbingLadder)
        {
            float cInput = playerCtrl.LadderClimbInput;
            if (Mathf.Abs(cInput) > 0.05f)
                climbAnimPhase += Time.deltaTime * cInput * 9.0f;

            float wave = Mathf.Sin(climbAnimPhase);
            float armL = -92f + wave * 28f;
            float armR = -92f - wave * 28f;
            float legL = -24f - wave * 24f;
            float legR = -24f + wave * 24f;

            float lerpT = Time.deltaTime * 12f;
            if (torso)       torso.localRotation       = Quaternion.Slerp(torso.localRotation,       rTorso, lerpT);
            if (lenganKiri)  lenganKiri.localRotation  = Quaternion.Slerp(lenganKiri.localRotation,  rLenganKiri  * Quaternion.Euler(armL, 0f, 0f), lerpT);
            if (lenganKanan) lenganKanan.localRotation = Quaternion.Slerp(lenganKanan.localRotation, rLenganKanan * Quaternion.Euler(armR, 0f, 0f), lerpT);
            if (kakiKiri)    kakiKiri.localRotation    = Quaternion.Slerp(kakiKiri.localRotation,    rKakiKiri    * Quaternion.Euler(legL, 0f, 0f), lerpT);
            if (kakiKanan)   kakiKanan.localRotation   = Quaternion.Slerp(kakiKanan.localRotation,   rKakiKanan   * Quaternion.Euler(legR, 0f, 0f), lerpT);
            if (kepala)      kepala.localRotation      = Quaternion.Slerp(kepala.localRotation,      rKepala      * Quaternion.Euler(cInput >= 0f ? -14f : 14f, 0f, 0f), lerpT);
            return;
        }

        // 1b. Animasi khusus berenang realistis (Gaya Bebas / Gaya Dada saat bergerak & mengapung treading water saat diam)
        if (playerCtrl != null && playerCtrl.isSwimming)
        {
            float horizSpd = cc != null ? new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude : 0f;
            bool movingInWater = horizSpd > 0.25f;
            bool sprintSwim = playerCtrl.IsSprinting && movingInWater;

            float phaseSpeed = sprintSwim ? 7.8f : (movingInWater ? 5.2f : 2.8f);
            swimAnimPhase += Time.deltaTime * phaseSpeed;

            float lerpT = Time.deltaTime * 9.5f;
            float stroke = Mathf.Sin(swimAnimPhase);
            float strokeCos = Mathf.Cos(swimAnimPhase);
            float kick = Mathf.Sin(swimAnimPhase * 2.0f);

            if (movingInWater)
            {
                // Tubuh condong horizontal membelah air + sedikit oleng alami saat kayuhan gaya bebas
                float bodyPitch = sprintSwim ? 72f : 56f;
                float bodyRoll  = sprintSwim ? stroke * 12f : stroke * 4f;
                float headLift  = sprintSwim ? -48f : -36f;

                if (modelRoot)
                {
                    modelRoot.localRotation = Quaternion.Slerp(modelRoot.localRotation, rModelRoot * Quaternion.Euler(bodyPitch, 0f, bodyRoll), lerpT);
                    modelRoot.localPosition = Vector3.Lerp(modelRoot.localPosition, pModelRoot + new Vector3(0f, sprintSwim ? 0.62f : 0.46f, 0f), lerpT);
                }

                // Kayuhan lengan: gaya bebas bergantian saat sprint, gaya dada simetris saat berenang santai
                Quaternion targetArmL, targetArmR;
                if (sprintSwim)
                {
                    targetArmL = rLenganKiri  * Quaternion.Euler(-115f + stroke * 72f,     0f,  18f + strokeCos * 22f);
                    targetArmR = rLenganKanan * Quaternion.Euler(-115f - stroke * 72f,     0f, -18f + strokeCos * 22f);
                }
                else
                {
                    float sweep = stroke * 0.5f + 0.5f; // 0..1
                    targetArmL = rLenganKiri  * Quaternion.Euler(Mathf.Lerp(-148f, -32f, sweep),  Mathf.Sin(sweep * Mathf.PI) * 32f,  20f + Mathf.Sin(sweep * Mathf.PI) * 52f);
                    targetArmR = rLenganKanan * Quaternion.Euler(Mathf.Lerp(-148f, -32f, sweep), -Mathf.Sin(sweep * Mathf.PI) * 32f, -20f - Mathf.Sin(sweep * Mathf.PI) * 52f);
                }

                // Tendangan kaki bergantian (flutter kick) di belakang tubuh
                Quaternion targetLegL = rKakiKiri  * Quaternion.Euler(14f + kick * 28f, 0f, 0f);
                Quaternion targetLegR = rKakiKanan * Quaternion.Euler(14f - kick * 28f, 0f, 0f);

                if (torso)       torso.localRotation       = Quaternion.Slerp(torso.localRotation,       rTorso, lerpT);
                if (kepala)      kepala.localRotation      = Quaternion.Slerp(kepala.localRotation,      rKepala * Quaternion.Euler(headLift, 0f, 0f), lerpT);
                if (lenganKiri)  lenganKiri.localRotation  = Quaternion.Slerp(lenganKiri.localRotation,  targetArmL, lerpT);
                if (lenganKanan) lenganKanan.localRotation = Quaternion.Slerp(lenganKanan.localRotation, targetArmR, lerpT);
                if (kakiKiri)    kakiKiri.localRotation    = Quaternion.Slerp(kakiKiri.localRotation,    targetLegL, lerpT);
                if (kakiKanan)   kakiKanan.localRotation   = Quaternion.Slerp(kakiKanan.localRotation,   targetLegR, lerpT);
            }
            else
            {
                // Mengapung di tempat (treading water): tangan mengayuh lembut di samping & kaki mengayuh perlahan
                if (modelRoot)
                {
                    modelRoot.localRotation = Quaternion.Slerp(modelRoot.localRotation, rModelRoot * Quaternion.Euler(10f, 0f, stroke * 3f), lerpT);
                    modelRoot.localPosition = Vector3.Lerp(modelRoot.localPosition, pModelRoot + new Vector3(0f, Mathf.Sin(swimAnimPhase) * 0.06f, 0f), lerpT);
                }

                Quaternion treadArmL = rLenganKiri  * Quaternion.Euler(-28f + stroke * 18f,  16f,  42f + strokeCos * 18f);
                Quaternion treadArmR = rLenganKanan * Quaternion.Euler(-28f - stroke * 18f, -16f, -42f - strokeCos * 18f);
                Quaternion treadLegL = rKakiKiri    * Quaternion.Euler(-12f + stroke * 22f, 0f, 0f);
                Quaternion treadLegR = rKakiKanan   * Quaternion.Euler(-12f - stroke * 22f, 0f, 0f);

                if (torso)       torso.localRotation       = Quaternion.Slerp(torso.localRotation,       rTorso, lerpT);
                if (kepala)      kepala.localRotation      = Quaternion.Slerp(kepala.localRotation,      rKepala * Quaternion.Euler(-6f, 0f, 0f), lerpT);
                if (lenganKiri)  lenganKiri.localRotation  = Quaternion.Slerp(lenganKiri.localRotation,  treadArmL, lerpT);
                if (lenganKanan) lenganKanan.localRotation = Quaternion.Slerp(lenganKanan.localRotation, treadArmR, lerpT);
                if (kakiKiri)    kakiKiri.localRotation    = Quaternion.Slerp(kakiKiri.localRotation,    treadLegL, lerpT);
                if (kakiKanan)   kakiKanan.localRotation   = Quaternion.Slerp(kakiKanan.localRotation,   treadLegR, lerpT);
            }
            return;
        }

        // Kembalikan orientasi tubuh tegak mulus setelah keluar dari air
        if (modelRoot)
        {
            float restoreT = Time.deltaTime * 11f;
            float flyLean = 0f;
            float flyHoverY = 0f;
            if (playerCtrl != null && playerCtrl.IsFlying)
            {
                float hSpd = cc != null ? new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude : 0f;
                flyLean = Mathf.Clamp(hSpd * 1.15f, 0f, 18f);
                flyHoverY = Mathf.Sin(Time.time * 3.2f) * 0.045f;
            }
            modelRoot.localRotation = Quaternion.Slerp(modelRoot.localRotation, rModelRoot * Quaternion.Euler(flyLean, 0f, 0f), restoreT);
            modelRoot.localPosition = Vector3.Lerp(modelRoot.localPosition, pModelRoot + new Vector3(0f, flyHoverY, 0f), restoreT);
        }

        // 2. Deteksi jalan / lari (saat terbang di udara, kaki tetap tenang tertekuk ringan tanpa berlari di udara)
        bool bergerak = jalanDiTempat;
        float speedMultiplier = 1f;

        if (playerCtrl != null && playerCtrl.IsFlying)
        {
            bergerak = false;
        }
        else if (cc != null)
        {
            Vector3 horizVel = new Vector3(cc.velocity.x, 0f, cc.velocity.z);
            float spd = horizVel.magnitude;
            if (spd > 0.15f)
            {
                bergerak = true;
                speedMultiplier = Mathf.Clamp(spd / 3.8f, 0.7f, 1.8f);
            }
        }

        waktu += Time.deltaTime * speedMultiplier;

        // Napas halus di torso
        if (napas && torso)
        {
            float napasScale = 1f + Mathf.Sin(Time.time * 1.8f) * 0.005f;
            torso.localScale = new Vector3(1f, napasScale, 1f);
        }

        // Pose dasar kaki, tangan, torso, kepala
        Quaternion baseArmL = rLenganKiri;
        Quaternion baseArmR = rLenganKanan;
        Quaternion baseTorso = rTorso;
        Quaternion baseHead = rKepala;

        if (bergerak)
        {
            float s = Mathf.Sin(waktu * kecepatanJalan) * sudutAyun;
            if (kakiKiri)  kakiKiri.localRotation  = rKakiKiri  * Quaternion.Euler( s, 0f, 0f);
            if (kakiKanan) kakiKanan.localRotation = rKakiKanan * Quaternion.Euler(-s, 0f, 0f);
            baseArmL = rLenganKiri  * Quaternion.Euler(-s * 0.75f, 0f, 0f);
            baseArmR = rLenganKanan * Quaternion.Euler( s * 0.75f, 0f, 0f);
            baseHead = rKepala      * Quaternion.Euler(0f, s * 0.10f, 0f);
        }
        else
        {
            float t = Time.deltaTime * 10f;
            if (kakiKiri)  kakiKiri.localRotation  = Quaternion.Slerp(kakiKiri.localRotation,  rKakiKiri,  t);
            if (kakiKanan) kakiKanan.localRotation = Quaternion.Slerp(kakiKanan.localRotation, rKakiKanan, t);
        }

        // 3. Overlay Animasi Memanah (Stance Pemburu Klasik)
        if (bowDrawCharge > 0.01f)
        {
            float dt = Time.deltaTime * 16f;
            float c = bowDrawCharge;
            if (torso)       torso.localRotation       = Quaternion.Slerp(torso.localRotation,       rTorso       * Quaternion.Euler(3f, -24f * c, 0f), dt);
            if (kepala)      kepala.localRotation      = Quaternion.Slerp(kepala.localRotation,      rKepala      * Quaternion.Euler(-2f, 20f * c, 0f), dt);
            if (lenganKiri)  lenganKiri.localRotation  = Quaternion.Slerp(lenganKiri.localRotation,  rLenganKiri  * Quaternion.Euler(-86f, 22f * c, 0f), dt);
            if (lenganKanan) lenganKanan.localRotation = Quaternion.Slerp(lenganKanan.localRotation, rLenganKanan * Quaternion.Euler(-84f + c * 14f, -20f - c * 28f, -12f * c), dt);
            return;
        }

        // 4. Overlay Animasi Aksi 3-Fase (Antisipasi -> Hentakan -> Pemulihan Halus)
        if (actionTimer > 0f)
        {
            actionTimer = Mathf.Max(0f, actionTimer - Time.deltaTime);
            float u = 1f - (actionTimer / Mathf.Max(0.05f, actionDuration));
            EvaluateBodyActionOffsets(activeStyle, u, slashFlip,
                out Vector3 armROff, out Vector3 armLOff, out Vector3 torsoOff, out Vector3 headOff);

            if (torso)       torso.localRotation       = baseTorso * Quaternion.Euler(torsoOff);
            if (kepala)      kepala.localRotation      = baseHead  * Quaternion.Euler(headOff);
            if (lenganKanan) lenganKanan.localRotation = rLenganKanan * Quaternion.Euler(armROff);
            if (lenganKiri)  lenganKiri.localRotation  = baseArmL  * Quaternion.Euler(armLOff);
            return;
        }

        // 5. Kembali lembut ke pose jalan / istirahat
        float recover = Time.deltaTime * 12f;
        if (torso)       torso.localRotation       = Quaternion.Slerp(torso.localRotation,       baseTorso, recover);
        if (kepala)      kepala.localRotation      = Quaternion.Slerp(kepala.localRotation,      baseHead,  recover);
        if (lenganKiri)  lenganKiri.localRotation  = Quaternion.Slerp(lenganKiri.localRotation,  baseArmL,  recover);
        if (lenganKanan) lenganKanan.localRotation = Quaternion.Slerp(lenganKanan.localRotation, baseArmR,  recover);
    }

    private static void EvaluateBodyActionOffsets(
        PlayerActionStyle style, float u, bool flip,
        out Vector3 armR, out Vector3 armL, out Vector3 torso, out Vector3 head)
    {
        armR = Vector3.zero;
        armL = Vector3.zero;
        torso = Vector3.zero;
        head = Vector3.zero;

        // Fase standar: 0..0.28 antisipasi (wind-up), 0.28..0.54 hentakan cepat, 0.54..1.0 pantulan & pulih
        switch (style)
        {
            case PlayerActionStyle.ChopWood:
            {
                // Ayunan kapak menyamping bertenaga dengan putaran bahu & pinggang
                if (u < 0.28f)
                {
                    float t = SmoothOut(u / 0.28f);
                    armR  = Vector3.Lerp(Vector3.zero, new Vector3(-116f, 40f, -26f), t);
                    armL  = Vector3.Lerp(Vector3.zero, new Vector3(-22f, 18f, 10f), t);
                    torso = Vector3.Lerp(Vector3.zero, new Vector3(-6f, 22f, -4f), t);
                    head  = Vector3.Lerp(Vector3.zero, new Vector3(0f, -14f, 0f), t);
                }
                else if (u < 0.54f)
                {
                    float t = EaseInOutFast((u - 0.28f) / 0.26f);
                    armR  = Vector3.Lerp(new Vector3(-116f, 40f, -26f), new Vector3(-48f, -48f, 18f), t);
                    armL  = Vector3.Lerp(new Vector3(-22f, 18f, 10f), new Vector3(24f, -14f, 0f), t);
                    torso = Vector3.Lerp(new Vector3(-6f, 22f, -4f), new Vector3(10f, -22f, 5f), t);
                    head  = Vector3.Lerp(new Vector3(0f, -14f, 0f), new Vector3(4f, 14f, 0f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.54f) / 0.46f);
                    float bounce = Mathf.Sin(Mathf.Clamp01((u - 0.54f) / 0.16f) * Mathf.PI) * 8f;
                    armR  = Vector3.Lerp(new Vector3(-48f - bounce, -48f + bounce, 18f), Vector3.zero, t);
                    armL  = Vector3.Lerp(new Vector3(24f, -14f, 0f), Vector3.zero, t);
                    torso = Vector3.Lerp(new Vector3(10f, -22f, 5f), Vector3.zero, t);
                    head  = Vector3.Lerp(new Vector3(4f, 14f, 0f), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.MineRock:
            {
                // Ayunan beliung tinggi dari atas kepala menukik tajam menghantam batu + pantulan balik
                if (u < 0.32f)
                {
                    float t = SmoothOut(u / 0.32f);
                    armR  = Vector3.Lerp(Vector3.zero, new Vector3(-152f, 14f, -12f), t);
                    armL  = Vector3.Lerp(Vector3.zero, new Vector3(-42f, 16f, 12f), t);
                    torso = Vector3.Lerp(Vector3.zero, new Vector3(-12f, 12f, 0f), t);
                    head  = Vector3.Lerp(Vector3.zero, new Vector3(-8f, 0f, 0f), t);
                }
                else if (u < 0.54f)
                {
                    float t = EaseInOutFast((u - 0.32f) / 0.22f);
                    armR  = Vector3.Lerp(new Vector3(-152f, 14f, -12f), new Vector3(-26f, -14f, 8f), t);
                    armL  = Vector3.Lerp(new Vector3(-42f, 16f, 12f), new Vector3(22f, -10f, 0f), t);
                    torso = Vector3.Lerp(new Vector3(-12f, 12f, 0f), new Vector3(17f, -10f, 0f), t);
                    head  = Vector3.Lerp(new Vector3(-8f, 0f, 0f), new Vector3(8f, 0f, 0f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.54f) / 0.46f);
                    float recoil = Mathf.Sin(Mathf.Clamp01((u - 0.54f) / 0.16f) * Mathf.PI) * -14f;
                    armR  = Vector3.Lerp(new Vector3(-26f + recoil, -14f, 8f), Vector3.zero, t);
                    armL  = Vector3.Lerp(new Vector3(22f, -10f, 0f), Vector3.zero, t);
                    torso = Vector3.Lerp(new Vector3(17f, -10f, 0f), Vector3.zero, t);
                    head  = Vector3.Lerp(new Vector3(8f, 0f, 0f), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.TillFarm:
            {
                // Mencangkul tanah: angkat -> tancapkan ke bawah -> tarik ke belakang membentuk galur!
                if (u < 0.26f)
                {
                    float t = SmoothOut(u / 0.26f);
                    armR  = Vector3.Lerp(Vector3.zero, new Vector3(-118f, 10f, -8f), t);
                    armL  = Vector3.Lerp(Vector3.zero, new Vector3(-26f, 12f, 8f), t);
                    torso = Vector3.Lerp(Vector3.zero, new Vector3(4f, 8f, 0f), t);
                }
                else if (u < 0.54f)
                {
                    float t = EaseInOutFast((u - 0.26f) / 0.28f);
                    armR  = Vector3.Lerp(new Vector3(-118f, 10f, -8f), new Vector3(-24f, -10f, 4f), t);
                    armL  = Vector3.Lerp(new Vector3(-26f, 12f, 8f), new Vector3(16f, -8f, 0f), t);
                    torso = Vector3.Lerp(new Vector3(4f, 8f, 0f), new Vector3(22f, -8f, 0f), t);
                    head  = Vector3.Lerp(Vector3.zero, new Vector3(14f, 0f, 0f), t);
                }
                else if (u < 0.74f)
                {
                    // Tarikan tanah ke belakang
                    float t = SmoothInOut((u - 0.54f) / 0.20f);
                    armR  = Vector3.Lerp(new Vector3(-24f, -10f, 4f), new Vector3(-48f, -18f, 10f), t);
                    torso = Vector3.Lerp(new Vector3(22f, -8f, 0f), new Vector3(16f, -12f, 0f), t);
                    head  = new Vector3(14f, 0f, 0f);
                }
                else
                {
                    float t = SmoothInOut((u - 0.74f) / 0.26f);
                    armR  = Vector3.Lerp(new Vector3(-48f, -18f, 10f), Vector3.zero, t);
                    armL  = Vector3.Lerp(new Vector3(16f, -8f, 0f), Vector3.zero, t);
                    torso = Vector3.Lerp(new Vector3(16f, -12f, 0f), Vector3.zero, t);
                    head  = Vector3.Lerp(new Vector3(14f, 0f, 0f), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.PlantSeed:
            {
                // Gerakan lembut menabur benih / menyiram ke depan bawah
                float arc = Mathf.Sin(u * Mathf.PI);
                armR  = new Vector3(-68f * arc, -16f * arc, 12f * arc);
                armL  = new Vector3(-14f * arc, 8f * arc, 0f);
                torso = new Vector3(14f * arc, -8f * arc, 0f);
                head  = new Vector3(12f * arc, 0f, 0f);
                break;
            }

            case PlayerActionStyle.SwordSlash:
            {
                // Tebasan pedang bergantian (forehand kanan->kiri & backhand kiri->kanan)
                float dir = flip ? -1f : 1f;
                if (u < 0.24f)
                {
                    float t = SmoothOut(u / 0.24f);
                    armR  = Vector3.Lerp(Vector3.zero, new Vector3(-102f, 44f * dir, -28f * dir), t);
                    torso = Vector3.Lerp(Vector3.zero, new Vector3(2f, 24f * dir, 0f), t);
                }
                else if (u < 0.56f)
                {
                    float t = EaseInOutFast((u - 0.24f) / 0.32f);
                    armR  = Vector3.Lerp(new Vector3(-102f, 44f * dir, -28f * dir), new Vector3(-56f, -54f * dir, 22f * dir), t);
                    armL  = Vector3.Lerp(Vector3.zero, new Vector3(24f, -16f * dir, 0f), t);
                    torso = Vector3.Lerp(new Vector3(2f, 24f * dir, 0f), new Vector3(10f, -26f * dir, 0f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.56f) / 0.44f);
                    armR  = Vector3.Lerp(new Vector3(-56f, -54f * dir, 22f * dir), Vector3.zero, t);
                    armL  = Vector3.Lerp(new Vector3(24f, -16f * dir, 0f), Vector3.zero, t);
                    torso = Vector3.Lerp(new Vector3(10f, -26f * dir, 0f), Vector3.zero, t);
                }
                break;
            }

            case PlayerActionStyle.EatFood:
            {
                // Mengangkat makanan ke dekat mulut dengan 2 gerakan kunyah halus
                float raise = Mathf.Sin(u * Mathf.PI);
                float chew = Mathf.Sin(u * Mathf.PI * 4f) * 7f * raise;
                armR  = new Vector3(-108f * raise + chew, -34f * raise, -18f * raise);
                head  = new Vector3(8f * raise + chew * 0.4f, 0f, 0f);
                break;
            }

            default: // Punch (tangan kosong)
            {
                if (u < 0.22f)
                {
                    float t = SmoothOut(u / 0.22f);
                    armR  = Vector3.Lerp(Vector3.zero, new Vector3(-30f, 22f, -10f), t);
                    torso = Vector3.Lerp(Vector3.zero, new Vector3(0f, 16f, 0f), t);
                }
                else if (u < 0.52f)
                {
                    float t = EaseInOutFast((u - 0.22f) / 0.30f);
                    armR  = Vector3.Lerp(new Vector3(-30f, 22f, -10f), new Vector3(-92f, -20f, 12f), t);
                    armL  = Vector3.Lerp(Vector3.zero, new Vector3(22f, -12f, 0f), t);
                    torso = Vector3.Lerp(new Vector3(0f, 16f, 0f), new Vector3(8f, -18f, 0f), t);
                }
                else
                {
                    float t = SmoothInOut((u - 0.52f) / 0.48f);
                    armR  = Vector3.Lerp(new Vector3(-92f, -20f, 12f), Vector3.zero, t);
                    armL  = Vector3.Lerp(new Vector3(22f, -12f, 0f), Vector3.zero, t);
                    torso = Vector3.Lerp(new Vector3(8f, -18f, 0f), Vector3.zero, t);
                }
                break;
            }
        }
    }

    private static float SmoothOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    private static float SmoothInOut(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float EaseInOutFast(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
}
