using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Animasi Tumbang Pohon Realistis 3D:
/// - Memotong mesh batang tepat di ketinggian tebasan kapak di atas permukaan tanah:
///   bagian tunggul + akar banir tetap tertanam di tanah beserta cincin kayu dalam (cut cap),
///   sedangkan bagian batang atas + ranting + dedaunan tumbang dari titik tebasan (hinge)!
/// - Fisika gravitasi realistis: retak miring lambat (0° -> 8°) -> percepatan pendulum gravitasi ->
///   menyesuaikan kemiringan lereng tanah tujuan -> benturan elastis memantul + gelombang daun/debu ->
///   menjatuhkan item 3D fisik lalu meredup masuk ke tanah dengan rapi.
/// </summary>
public class FallingTreeAnimator : MonoBehaviour
{
    public static FallingTreeAnimator SpawnAndPlay(
        Transform sourceTree,
        Vector3 chopHitPt,
        Vector3 fallDirHoriz,
        int woodQty,
        string saplingId,
        int saplingQty,
        bool gotApple,
        string primaryItemId = "wood",
        int extraCocoaQty = 0,
        int extraDateQty = 0)
    {
        if (sourceTree == null) return null;

        var host = new GameObject("Eldara_FallingTreeEffect");
        var anim = host.AddComponent<FallingTreeAnimator>();
        anim.StartCoroutine(anim.RunSequence(sourceTree, chopHitPt, fallDirHoriz, woodQty, saplingId, saplingQty, gotApple, primaryItemId, extraCocoaQty, extraDateQty));
        return anim;
    }

    private static Material heartwoodCapMat;
    private readonly List<Mesh> runtimeOwnedMeshes = new List<Mesh>();

    private void OnDestroy()
    {
        for (int i = 0; i < runtimeOwnedMeshes.Count; i++)
        {
            if (runtimeOwnedMeshes[i] != null) Destroy(runtimeOwnedMeshes[i]);
        }
        runtimeOwnedMeshes.Clear();
    }

    private IEnumerator RunSequence(
        Transform sourceTree,
        Vector3 chopHitPt,
        Vector3 awayDir,
        int woodQty,
        string saplingId,
        int saplingQty,
        bool gotApple,
        string primaryItemId,
        int extraCocoaQty,
        int extraDateQty)
    {
        if (sourceTree == null) { Destroy(gameObject); yield break; }

        EnsureHeartwoodMaterial();

        // Nonaktifkan collider & komponen sway angin pada pohon asli (baik TreeWindSway maupun JungleTreeSway)
        foreach (var col in sourceTree.GetComponentsInChildren<Collider>(true))
            col.enabled = false;
        var origSway = sourceTree.GetComponent<TreeWindSway>();
        if (origSway != null) origSway.enabled = false;
        var origJungleSway = sourceTree.GetComponent<JungleTreeSway>();
        if (origJungleSway != null) origJungleSway.enabled = false;

        Vector3 fallDir = awayDir;
        fallDir.y = 0f;
        if (fallDir.sqrMagnitude < 0.001f) fallDir = Vector3.forward;
        fallDir.Normalize();
        Vector3 fallAxis = Vector3.Cross(Vector3.up, fallDir).normalized;

        // 1. Tentukan ketinggian tanah asli di pangkal pohon agar tebasan & engsel berada rapi ~0.48m di atas tanah
        float stumpGroundY = SampleTerrainY(sourceTree.position.x, sourceTree.position.z, chopHitPt.y);
        float cutWorldY = Mathf.Max(sourceTree.position.y + 0.18f, stumpGroundY + 0.48f);

        Transform trunkTr = sourceTree.Find("Trunk") ?? sourceTree.Find("BambooCulms");
        Transform canopyTr = sourceTree.Find("Canopy_Foliage") ?? sourceTree.Find("Canopy") ?? sourceTree.Find("BambooLeaves") ?? sourceTree.Find("Canopy_Fronds");
        MeshFilter trunkMf = trunkTr != null ? trunkTr.GetComponent<MeshFilter>() : null;
        MeshRenderer trunkMr = trunkTr != null ? trunkTr.GetComponent<MeshRenderer>() : null;
        MeshFilter canopyMf = canopyTr != null ? canopyTr.GetComponent<MeshFilter>() : null;
        MeshRenderer canopyMr = canopyTr != null ? canopyTr.GetComponent<MeshRenderer>() : null;

        bool canSplitMesh = trunkTr != null && canopyTr != null
            && trunkMf != null && trunkMf.sharedMesh != null && trunkMf.sharedMesh.isReadable
            && trunkMf.sharedMesh.subMeshCount == 1;

        Vector3 hingePos = new Vector3(sourceTree.position.x, cutWorldY, sourceTree.position.z);

        GameObject stumpGo = null;
        Transform fallingPivot;

        if (canSplitMesh)
        {
            // Konversi titik potong dunia ke lokal mesh batang
            Vector3 localCutPt = trunkTr.InverseTransformPoint(hingePos);
            float localCutY = Mathf.Clamp(localCutPt.y, 0.08f, Mathf.Max(0.25f, trunkMf.sharedMesh.bounds.max.y * 0.45f));
            hingePos = trunkTr.TransformPoint(new Vector3(0f, localCutY, 0f));

            SplitTrunkMesh(trunkMf.sharedMesh, localCutY, out Mesh stumpMesh, out Mesh upperMesh, out float cutRadius, out Vector2 cutCenterXZ);
            runtimeOwnedMeshes.Add(stumpMesh);
            runtimeOwnedMeshes.Add(upperMesh);

            hingePos = trunkTr.TransformPoint(new Vector3(cutCenterXZ.x, localCutY, cutCenterXZ.y));

            // Bangun tunggul tetap di tanah beserta cakram kayu dalam di puncak potongannya
            stumpGo = new GameObject("FallingTreeStump");
            stumpGo.transform.position = sourceTree.position;
            stumpGo.transform.rotation = sourceTree.rotation;
            stumpGo.transform.localScale = sourceTree.localScale;

            var sMeshGo = new GameObject("StumpTrunk");
            sMeshGo.transform.SetParent(stumpGo.transform, false);
            sMeshGo.transform.localPosition = trunkTr.localPosition;
            sMeshGo.transform.localRotation = trunkTr.localRotation;
            sMeshGo.transform.localScale = trunkTr.localScale;
            sMeshGo.AddComponent<MeshFilter>().sharedMesh = stumpMesh;
            var sMr = sMeshGo.AddComponent<MeshRenderer>();
            if (trunkMr != null)
            {
                sMr.sharedMaterial = trunkMr.sharedMaterial;
                sMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                sMr.receiveShadows = true;
            }
            AddCutCapDisc(sMeshGo.transform, new Vector3(cutCenterXZ.x, localCutY, cutCenterXZ.y), cutRadius, faceUp: true);

            // Bangun engsel batang atas + dedaunan berporos tepat di titik potong
            var pivotGo = new GameObject("FallingTreeUpperPivot");
            pivotGo.transform.position = hingePos;
            pivotGo.transform.rotation = Quaternion.identity;
            fallingPivot = pivotGo.transform;

            var upperHolder = new GameObject("UpperBody");
            upperHolder.transform.SetParent(fallingPivot, false);
            upperHolder.transform.position = sourceTree.position;
            upperHolder.transform.rotation = sourceTree.rotation;
            upperHolder.transform.localScale = sourceTree.localScale;

            var uTrunkGo = new GameObject("UpperTrunk");
            uTrunkGo.transform.SetParent(upperHolder.transform, false);
            uTrunkGo.transform.localPosition = trunkTr.localPosition;
            uTrunkGo.transform.localRotation = trunkTr.localRotation;
            uTrunkGo.transform.localScale = trunkTr.localScale;
            uTrunkGo.AddComponent<MeshFilter>().sharedMesh = upperMesh;
            var uMr = uTrunkGo.AddComponent<MeshRenderer>();
            if (trunkMr != null)
            {
                uMr.sharedMaterial = trunkMr.sharedMaterial;
                uMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                uMr.receiveShadows = true;
            }
            AddCutCapDisc(uTrunkGo.transform, new Vector3(cutCenterXZ.x, localCutY, cutCenterXZ.y), cutRadius, faceUp: false);

            var uCanopyGo = new GameObject("UpperCanopy");
            uCanopyGo.transform.SetParent(upperHolder.transform, false);
            uCanopyGo.transform.localPosition = canopyTr.localPosition;
            uCanopyGo.transform.localRotation = canopyTr.localRotation;
            uCanopyGo.transform.localScale = canopyTr.localScale;
            if (canopyMf != null) uCanopyGo.AddComponent<MeshFilter>().sharedMesh = canopyMf.sharedMesh;
            if (canopyMr != null)
            {
                var ucMr = uCanopyGo.AddComponent<MeshRenderer>();
                ucMr.sharedMaterial = canopyMr.sharedMaterial;
                ucMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                ucMr.receiveShadows = true;
            }

            // Sembunyikan pohon asli dari scene segera setelah klon terpasang sempurna (0 kedipan)
            sourceTree.gameObject.SetActive(false);
        }
        else
        {
            // Fallback aman jika mesh bukan mesh batang prosedural standar
            var pivotGo = new GameObject("FallingTreePivotFallback");
            pivotGo.transform.position = hingePos;
            fallingPivot = pivotGo.transform;
            sourceTree.SetParent(fallingPivot, true);
        }

        // 2. Hitung tinggi aktual pohon (mendukung pohon 8m maupun Pohon Rimba 48m!) & sudut mendarat mengikuti kontur lereng
        float meshHeight = (trunkMf != null && trunkMf.sharedMesh != null)
            ? trunkMf.sharedMesh.bounds.size.y * Mathf.Max(0.4f, sourceTree.lossyScale.y)
            : sourceTree.localScale.y * 6.5f;
        float approxTreeHeight = Mathf.Clamp(meshHeight, 5f, 44f);
        float midDist = Mathf.Min(11f, approxTreeHeight * 0.48f);
        float landY = SampleTerrainY(hingePos.x + fallDir.x * midDist, hingePos.z + fallDir.z * midDist, stumpGroundY);
        float slopeDeg = Mathf.Atan2(landY - hingePos.y, midDist) * Mathf.Rad2Deg;
        float impactAngle = Mathf.Clamp(88f - slopeDeg, 68f, 108f);

        // 3. Simulasi Fisika Pendulum Terbalik (Creak 0°..7° -> Percepatan Gravitasi Murni -> Hentaman & Pantulan!)
        float angle = 0f;

        // Fase A: Retak & miring lambat penuh ketegangan (0.28 detik: 0° -> 7.5°)
        float creakElapsed = 0f;
        const float creakDuration = 0.28f;
        while (creakElapsed < creakDuration && fallingPivot != null)
        {
            creakElapsed += Time.deltaTime;
            float u = Mathf.Clamp01(creakElapsed / creakDuration);
            float creakAngle = (u * u) * 7.5f + Mathf.Sin(u * 26f) * (1f - u) * 0.6f;
            angle = creakAngle;
            fallingPivot.rotation = Quaternion.AngleAxis(angle, fallAxis);
            yield return null;
        }

        // Fase B: Akselerasi gravitasi realistis (semakin cepat semakin curam sudut jatuhnya!)
        float angularVel = 24f; // deg/sec awal saat lepas
        float safetyTimer = 0f;
        while (angle < impactAngle && fallingPivot != null && safetyTimer < 1.8f)
        {
            float dt = Time.deltaTime;
            safetyTimer += dt;
            float sinTerm = Mathf.Sin(Mathf.Clamp(angle, 6f, 115f) * Mathf.Deg2Rad);
            float gravAccel = 360f * Mathf.Max(0.22f, sinTerm);
            angularVel += gravAccel * dt;
            angle = Mathf.Min(impactAngle, angle + angularVel * dt);

            fallingPivot.rotation = Quaternion.AngleAxis(angle, fallAxis);
            yield return null;
        }

        // 4. Hentaman ke tanah: jaga lokasi drop tetap dalam jangkauan magnet pemain (<= 9m dari titik tebang!)
        float dropMidOffset = Mathf.Min(5.2f, approxTreeHeight * 0.42f);
        float dropTipOffset = Mathf.Min(8.5f, approxTreeHeight * 0.72f);
        Vector3 midImpactPos = hingePos + fallDir * dropMidOffset;
        midImpactPos.y = SampleTerrainY(midImpactPos.x, midImpactPos.z, landY) + 0.35f;
        Vector3 tipImpactPos = hingePos + fallDir * dropTipOffset;
        tipImpactPos.y = SampleTerrainY(tipImpactPos.x, tipImpactPos.z, landY) + 0.45f;

        EldaraGameplayFx.SpawnBurst(midImpactPos,
            new Color(0.54f, 0.40f, 0.22f), new Color(0.72f, 0.68f, 0.56f), 16, 3.2f, 0.14f, 0.9f);
        EldaraGameplayFx.SpawnBurst(tipImpactPos,
            new Color(0.24f, 0.62f, 0.20f), new Color(0.46f, 0.72f, 0.24f), 26, 4.0f, 0.16f, 0.7f);

        // Spawn drop fisik 3D dari titik benturan pohon dengan tanah (kayu/bambu dari batang, sapling/apel/kakao dari tajuk!)
        SpawnTreeDrops(midImpactPos, tipImpactPos, fallDir, woodQty, saplingId, saplingQty, gotApple, primaryItemId, extraCocoaQty, extraDateQty);

        // Pantulan kayu berat saat membentur tanah (~0.36 detik)
        float bounceElapsed = 0f;
        const float bounceDuration = 0.36f;
        while (bounceElapsed < bounceDuration && fallingPivot != null)
        {
            bounceElapsed += Time.deltaTime;
            float u = Mathf.Clamp01(bounceElapsed / bounceDuration);
            // Terpantul membalik ke atas -6.5° lalu diredam berhenti di tanah
            float rebound = Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Exp(-u * 3.8f) * -6.5f;
            fallingPivot.rotation = Quaternion.AngleAxis(impactAngle + rebound, fallAxis);
            yield return null;
        }
        if (fallingPivot != null)
            fallingPivot.rotation = Quaternion.AngleAxis(impactAngle, fallAxis);

        // 5. Biarkan batang tumbang & tunggul beristirahat sebentar agar terasa nyata (~0.85s), lalu tenggelam rapi
        yield return new WaitForSeconds(0.85f);

        float sinkElapsed = 0f;
        const float sinkDuration = 0.65f;
        Vector3 startPivotPos = fallingPivot != null ? fallingPivot.position : hingePos;
        Vector3 startStumpPos = stumpGo != null ? stumpGo.transform.position : sourceTree.position;
        Vector3 startStumpScale = stumpGo != null ? stumpGo.transform.localScale : Vector3.one;

        while (sinkElapsed < sinkDuration)
        {
            sinkElapsed += Time.deltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sinkElapsed / sinkDuration));
            if (fallingPivot != null)
            {
                fallingPivot.position = startPivotPos + Vector3.down * (u * 0.95f);
                fallingPivot.localScale = Vector3.one * Mathf.Lerp(1f, 0.78f, u);
            }
            if (stumpGo != null)
            {
                stumpGo.transform.position = startStumpPos + Vector3.down * (u * 0.65f);
                stumpGo.transform.localScale = startStumpScale * Mathf.Lerp(1f, 0.80f, u);
            }
            yield return null;
        }

        if (!canSplitMesh && sourceTree != null)
        {
            sourceTree.SetParent(null, false);
            sourceTree.gameObject.SetActive(false);
        }
        if (fallingPivot != null) Destroy(fallingPivot.gameObject);
        if (stumpGo != null) Destroy(stumpGo);
        Destroy(gameObject);
    }

    private static void SpawnTreeDrops(
        Vector3 logPos, Vector3 canopyPos, Vector3 fallDir,
        int woodQty, string saplingId, int saplingQty, bool gotApple,
        string primaryItemId, int extraCocoaQty, int extraDateQty)
    {
        Vector3 sideRight = Vector3.Cross(Vector3.up, fallDir).normalized;

        if (primaryItemId == "bamboo")
        {
            EldaraWorldDrop.Spawn("bamboo", woodQty, logPos + Vector3.up * 0.45f, sideRight - fallDir * 0.3f, 0.42f);
            InventoryUI.ShowToast($"<color=#7CEB54>+{woodQty} Bambu Rimba!</color>");
            return;
        }

        EldaraWorldDrop.Spawn(primaryItemId, woodQty, logPos + Vector3.up * 0.45f, sideRight - fallDir * 0.3f, 0.45f);
        EldaraWorldDrop.Spawn(saplingId, saplingQty, canopyPos + Vector3.up * 0.35f, -sideRight - fallDir * 0.25f, 0.58f);

        var sapDef = ItemDatabase.Get(saplingId);
        string sapName = sapDef != null ? sapDef.name : "Bibit Pohon";
        string summary = $"<color=#FFD76A>+{woodQty} Balok Kayu</color>  •  <color=#7CFF88>+{saplingQty} {sapName}</color>";

        if (extraCocoaQty > 0)
        {
            EldaraWorldDrop.Spawn("cocoa_beans", extraCocoaQty, logPos + Vector3.up * 0.65f, -sideRight * 0.5f, 0.52f);
            summary += $"  •  <color=#D98B4C>+{extraCocoaQty} Biji Coklat</color>";
        }

        if (extraDateQty > 0)
        {
            EldaraWorldDrop.Spawn("date_fruit", extraDateQty, canopyPos + Vector3.up * 0.50f, sideRight * 0.45f, 0.54f);
            summary += $"  •  <color=#F5B042>+{extraDateQty} Buah Kurma</color>";
        }

        if (gotApple)
        {
            EldaraWorldDrop.Spawn("apple", 1, canopyPos + Vector3.up * 0.5f, sideRight * 0.5f, 0.72f);
            summary += "  •  <color=#FF6E6E>+1 Apel Segar!</color>";
        }

        InventoryUI.ShowToast(summary);
    }

    private static float SampleTerrainY(float x, float z, float fallbackY)
    {
        Vector3 probe = new Vector3(x, fallbackY + 8f, z);
        var hits = Physics.RaycastAll(probe, Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<TreeWindSway>() != null) continue;
            string n = c.name.ToLowerInvariant();
            if (n.Contains("ground") || n.Contains("terrain") || n.Contains("yard") || n.Contains("chunk") || n.Contains("dirt"))
            {
                if (hits[i].point.y > bestY) bestY = hits[i].point.y;
            }
        }
        return bestY > float.MinValue + 1f ? bestY : fallbackY;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PEMOTONG MESH BATANG POHON (STUMP + UPPER FALLING TRUNK + CUT RING)
    // ─────────────────────────────────────────────────────────────────────────
    private static void SplitTrunkMesh(
        Mesh src, float cutY,
        out Mesh stumpMesh, out Mesh upperMesh,
        out float avgRadius, out Vector2 centerXZ)
    {
        Vector3[] sVerts = src.vertices;
        Vector3[] sNorms = src.normals;
        Vector2[] sUvs = src.uv;
        int[] sTris = src.GetTriangles(0);

        bool hasNorms = sNorms != null && sNorms.Length == sVerts.Length;
        bool hasUvs = sUvs != null && sUvs.Length == sVerts.Length;

        var loV = new List<Vector3>();
        var loN = new List<Vector3>();
        var loU = new List<Vector2>();
        var loT = new List<int>();

        var hiV = new List<Vector3>();
        var hiN = new List<Vector3>();
        var hiU = new List<Vector2>();
        var hiT = new List<int>();

        Vector3 cutSum = Vector3.zero;
        int cutSamples = 0;
        var cutPoints = new List<Vector3>();

        for (int i = 0; i + 2 < sTris.Length; i += 3)
        {
            int i0 = sTris[i], i1 = sTris[i + 1], i2 = sTris[i + 2];
            Vector3 v0 = sVerts[i0], v1 = sVerts[i1], v2 = sVerts[i2];
            Vector3 n0 = hasNorms ? sNorms[i0] : Vector3.up;
            Vector3 n1 = hasNorms ? sNorms[i1] : Vector3.up;
            Vector3 n2 = hasNorms ? sNorms[i2] : Vector3.up;
            Vector2 u0 = hasUvs ? sUvs[i0] : Vector2.zero;
            Vector2 u1 = hasUvs ? sUvs[i1] : Vector2.zero;
            Vector2 u2 = hasUvs ? sUvs[i2] : Vector2.zero;

            bool a0 = v0.y >= cutY;
            bool a1 = v1.y >= cutY;
            bool a2 = v2.y >= cutY;

            if (!a0 && !a1 && !a2)
            {
                PushTri(loV, loN, loU, loT, v0, n0, u0, v1, n1, u1, v2, n2, u2);
                continue;
            }
            if (a0 && a1 && a2)
            {
                PushTri(hiV, hiN, hiU, hiT, v0, n0, u0, v1, n1, u1, v2, n2, u2);
                continue;
            }

            // Rotasi siklik sehingga simpul A adalah simpul tunggal di sisinya (urutan winding tetap terjaga 100%)
            bool aIsAbove;
            Vector3 va, vb, vc, na, nb, nc;
            Vector2 ua, ub, uc;

            if (a0 != a1 && a0 != a2)
            {
                aIsAbove = a0;
                va = v0; vb = v1; vc = v2;
                na = n0; nb = n1; nc = n2;
                ua = u0; ub = u1; uc = u2;
            }
            else if (a1 != a0 && a1 != a2)
            {
                aIsAbove = a1;
                va = v1; vb = v2; vc = v0;
                na = n1; nb = n2; nc = n0;
                ua = u1; ub = u2; uc = u0;
            }
            else
            {
                aIsAbove = a2;
                va = v2; vb = v0; vc = v1;
                na = n2; nb = n0; nc = n1;
                ua = u2; ub = u0; uc = u1;
            }

            float tAB = Mathf.Clamp01((cutY - va.y) / (Mathf.Abs(vb.y - va.y) > 1e-5f ? (vb.y - va.y) : 1e-5f));
            float tAC = Mathf.Clamp01((cutY - va.y) / (Mathf.Abs(vc.y - va.y) > 1e-5f ? (vc.y - va.y) : 1e-5f));

            Vector3 vAB = Vector3.Lerp(va, vb, tAB); vAB.y = cutY;
            Vector3 vAC = Vector3.Lerp(va, vc, tAC); vAC.y = cutY;
            Vector3 nAB = Vector3.Lerp(na, nb, tAB).normalized;
            Vector3 nAC = Vector3.Lerp(na, nc, tAC).normalized;
            Vector2 uAB = Vector2.Lerp(ua, ub, tAB);
            Vector2 uAC = Vector2.Lerp(ua, uc, tAC);

            cutPoints.Add(vAB);
            cutPoints.Add(vAC);
            cutSum += vAB + vAC;
            cutSamples += 2;

            if (aIsAbove)
            {
                PushTri(hiV, hiN, hiU, hiT, va, na, ua, vAB, nAB, uAB, vAC, nAC, uAC);
                PushTri(loV, loN, loU, loT, vAB, nAB, uAB, vb, nb, ub, vc, nc, uc);
                PushTri(loV, loN, loU, loT, vAB, nAB, uAB, vc, nc, uc, vAC, nAC, uAC);
            }
            else
            {
                PushTri(loV, loN, loU, loT, va, na, ua, vAB, nAB, uAB, vAC, nAC, uAC);
                PushTri(hiV, hiN, hiU, hiT, vAB, nAB, uAB, vb, nb, ub, vc, nc, uc);
                PushTri(hiV, hiN, hiU, hiT, vAB, nAB, uAB, vc, nc, uc, vAC, nAC, uAC);
            }
        }

        Vector3 avgPt = cutSamples > 0 ? (cutSum / cutSamples) : new Vector3(0f, cutY, 0f);
        centerXZ = new Vector2(avgPt.x, avgPt.z);

        float radSum = 0f;
        for (int i = 0; i < cutPoints.Count; i++)
            radSum += Vector2.Distance(new Vector2(cutPoints[i].x, cutPoints[i].z), centerXZ);
        avgRadius = cutPoints.Count > 0 ? Mathf.Clamp(radSum / cutPoints.Count, 0.14f, 0.55f) : 0.24f;

        stumpMesh = BuildMesh("StumpSplitMesh", loV, loN, loU, loT, hasNorms);
        upperMesh = BuildMesh("UpperSplitMesh", hiV, hiN, hiU, hiT, hasNorms);
    }

    private static void PushTri(
        List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
        Vector3 v0, Vector3 n0, Vector2 u0,
        Vector3 v1, Vector3 n1, Vector2 u1,
        Vector3 v2, Vector3 n2, Vector2 u2)
    {
        int baseIdx = verts.Count;
        verts.Add(v0); verts.Add(v1); verts.Add(v2);
        norms.Add(n0); norms.Add(n1); norms.Add(n2);
        uvs.Add(u0); uvs.Add(u1); uvs.Add(u2);
        tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
    }

    private static Mesh BuildMesh(string name, List<Vector3> v, List<Vector3> n, List<Vector2> u, List<int> t, bool hasNormals)
    {
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetUVs(0, u);
        m.SetTriangles(t, 0);
        if (hasNormals && n.Count == v.Count) m.SetNormals(n);
        else m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static void AddCutCapDisc(Transform parent, Vector3 localCenter, float radius, bool faceUp)
    {
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = faceUp ? "CutRingTop" : "CutRingBottom";
        cap.transform.SetParent(parent, false);
        cap.transform.localPosition = localCenter + new Vector3(0f, faceUp ? -0.008f : 0.008f, 0f);
        cap.transform.localScale = new Vector3(radius * 1.94f, 0.012f, radius * 1.94f);
        Destroy(cap.GetComponent<Collider>());
        var mr = cap.GetComponent<MeshRenderer>();
        mr.sharedMaterial = heartwoodCapMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void EnsureHeartwoodMaterial()
    {
        if (heartwoodCapMat == null)
            heartwoodCapMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.84f, 0.68f, 0.42f), 0.16f);
    }
}
