using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cong cho Meshy la MOT model lien khoi: mot BoxCollider bao ca cong lam chan luon loi di giua.
/// Tool nay thay bang cac BoxCollider rieng cho tung khoi (cot, chau cay, mai phu) tinh tu dinh mesh
/// o tam cao nguoi di (0.4 - 2.2 m); khoang trong giua cac khoi = loi di.
/// </summary>
public static class GateColliderFixer
{
    private const string GatePrefabPath = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/FestivalGate.prefab";
    private const float RealHeight = 6f;          // cong cao ~6 m ngoai scene (TargetHeight cua tool dung cho)
    private const float BandMin = 0.4f / RealHeight, BandMax = 2.2f / RealHeight; // ti le chieu cao cong (bo da vun sat dat)
    private const int Bins = 100;                 // chia be ngang thanh 100 khe
    private const float MinBlockWidth = 0.05f;    // khoi hep hon 5% be ngang (~0.5 m: da vun, den treo) thi bo qua

    [MenuItem("Tools/TetIsHome/Market/Fix Festival Gate Colliders (walk through gate)")]
    public static void FixGatePrefab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Market] Thoat Play mode truoc khi sua prefab cong.");
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(GatePrefabPath);
        try
        {
            string report = BuildPassableColliders(root);
            PrefabUtility.SaveAsPrefabAsset(root, GatePrefabPath);
            Debug.Log("[Market] Cong cho: " + report);
            EditorUtility.DisplayDialog("Cong cho", report, "OK");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>Xoa BoxCollider tren goc, tao lai theo tung khoi o tam cao nguoi. Tra ve mo ta (don vi m ngoai scene).</summary>
    public static string BuildPassableColliders(GameObject root)
    {
        var points = new List<Vector3>();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            foreach (var v in mf.sharedMesh.vertices)
                points.Add(root.transform.InverseTransformPoint(mf.transform.TransformPoint(v)));
        }
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            foreach (var v in smr.sharedMesh.vertices)
                points.Add(root.transform.InverseTransformPoint(smr.transform.TransformPoint(v)));
        }
        if (points.Count == 0)
            return "KHONG co mesh trong prefab cong -> giu nguyen collider";

        var min = new Vector3(points.Min(p => p.x), points.Min(p => p.y), points.Min(p => p.z));
        var max = new Vector3(points.Max(p => p.x), points.Max(p => p.y), points.Max(p => p.z));
        Vector3 size = max - min;
        float toMeters = RealHeight / Mathf.Max(size.y, 0.001f);

        // Dem dinh o tam cao nguoi theo tung khe ngang
        var band = points.Where(p => (p.y - min.y) / size.y > BandMin && (p.y - min.y) / size.y < BandMax).ToList();
        var counts = new int[Bins];
        foreach (var p in band)
            counts[Mathf.Clamp((int)((p.x - min.x) / size.x * Bins), 0, Bins - 1)]++;
        int threshold = Mathf.Max(5, band.Count / 2000);

        // Gom khe co dinh lien nhau thanh khoi (cho phep ho 1 khe)
        var runs = new List<(int a, int b)>();
        int start = -1, lastFull = -1;
        for (int i = 0; i < Bins; i++)
        {
            if (counts[i] < threshold) continue;
            if (start >= 0 && i - lastFull <= 2) { lastFull = i; continue; }
            if (start >= 0) runs.Add((start, lastFull));
            start = lastFull = i;
        }
        if (start >= 0) runs.Add((start, lastFull));
        runs = runs.Where(r => (r.b - r.a + 1) / (float)Bins >= MinBlockWidth).ToList();
        if (runs.Count < 2)
            return "Chi thay " + runs.Count + " khoi o tam cao nguoi -> khong tach duoc loi di, giu nguyen collider";

        foreach (var old in root.GetComponents<BoxCollider>())
            Object.DestroyImmediate(old, true);

        var lines = new List<string>();
        foreach (var (a, b) in runs)
        {
            float x0 = min.x + size.x * a / Bins, x1 = min.x + size.x * (b + 1) / Bins;
            var inRun = band.Where(p => p.x >= x0 && p.x <= x1).Select(p => p.z).OrderBy(z => z).ToList();
            float z0 = inRun[(int)(inRun.Count * 0.03f)], z1 = inRun[(int)(inRun.Count * 0.97f) - 1];
            float top = points.Where(p => p.x >= x0 && p.x <= x1).Max(p => p.y);

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3((x0 + x1) / 2f, (min.y + top) / 2f, (z0 + z1) / 2f);
            box.size = new Vector3(x1 - x0, top - min.y, Mathf.Max(z1 - z0, size.z * 0.05f));
            lines.Add("khoi rong " + ((x1 - x0) * toMeters).ToString("F1") + " m");
        }

        // Loi di = khoang trong rong nhat giua hai khoi
        float gap = 0f;
        for (int i = 1; i < runs.Count; i++)
            gap = Mathf.Max(gap, (runs[i].a - runs[i - 1].b - 1) / (float)Bins * size.x * toMeters);
        return runs.Count + " collider (" + string.Join(", ", lines) + "); loi di giua rong ~" + gap.ToString("F1") + " m";
    }
}
