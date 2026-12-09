using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tim vat trong MapCho chua co collider (Player di xuyen qua) va gan MeshCollider bam dung hinh mesh.
/// - "Vat": goc prefab ngoai cung (hoac chinh object neu khong phai prefab). Da co collider dac (khong phai trigger) thi bo qua.
/// - Chi lay vat cao >= 0.4 m va co phan nam o tam nguoi di (day vat thap hon mat dat + 2 m):
///   bo qua do treo tren dau (den long, co, mai) va do trang tri sat dat (da vun, canh hoa).
/// - Bo qua NPC, Player, Terrain. MeshCollider khong convex = dung hinh, van di qua duoc cho trong (vd loi cong).
/// Chay lai an toan: vat da co collider thi khong dung toi.
/// </summary>
public static class MarketColliderFixer
{
    private const string ScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    private const float MinHeight = 0.4f;    // thap hon: do trang tri sat dat, buoc qua duoc
    private const float WalkBand = 2.0f;     // day vat cao hon mat dat + 2 m: treo tren dau, khong chan nguoi
    private const float MinPartHeight = 0.15f;

    // Co, hoa dai, day co: nguoi di xuyen qua duoc (lan truoc lo gan collider -> chay menu se go ra)
    private static readonly string[] WalkThroughKeywords =
        { "Grass", "Random Ground Nature", "Flower Accent", "Bunting", "Tet Flag" };

    private static bool IsWalkThrough(string path) =>
        WalkThroughKeywords.Any(k => path.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0);

    [MenuItem("Tools/TetIsHome/Market/Add Colliders To Props Without Colliders (MapCho)")]
    public static void AddMissingColliders()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Market] Thoat Play mode truoc khi them collider.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // Go MeshCollider da lo gan vao co / hoa dai / day co (MeshCollider dung chinh mesh cua no = do tool nay gan)
        int removed = 0;
        foreach (var mc in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshCollider>(true)).ToList())
        {
            var mf = mc.GetComponent<MeshFilter>();
            if (mf != null && mc.sharedMesh == mf.sharedMesh && IsWalkThrough(PathOf(mc.transform)))
            {
                Undo.DestroyObjectImmediate(mc);
                removed++;
            }
        }
        if (removed > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Market] Da go " + removed + " MeshCollider khoi co / hoa dai / day co (di xuyen qua duoc).");
        }

        var terrain = Object.FindFirstObjectByType<Terrain>();
        var units = FindUnitsWithoutCollider(scene, terrain);

        string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "MarketGroundDebug"));
        Directory.CreateDirectory(logDir);
        string listPath = Path.Combine(logDir, "NoCollider.txt");
        File.WriteAllLines(listPath, units.Select(u => u.path + "  (cao " + u.height.ToString("F1") + " m, " + u.parts.Count + " mesh)"));

        if (units.Count == 0)
        {
            string none = "Moi vat o tam nguoi di deu da co collider." +
                          (removed > 0 ? " Da go " + removed + " collider khoi co / hoa dai / day co." : "");
            Debug.Log("[Market] " + none);
            EditorUtility.DisplayDialog("Collider", none, "OK");
            return;
        }

        string preview = string.Join("\n", units.Take(25).Select(u => "- " + u.name + " (" + u.height.ToString("F1") + " m)")) +
                         (units.Count > 25 ? "\n... va " + (units.Count - 25) + " vat nua" : "");
        Debug.Log("[Market] " + units.Count + " vat chua co collider (danh sach day du: " + listPath + "):\n" + preview);
        if (!EditorUtility.DisplayDialog("Collider",
                units.Count + " vat chua co collider:\n" + preview + "\n\nDanh sach day du: " + listPath +
                "\n\nThem MeshCollider (bam dung hinh) cho tat ca?", "Them", "Huy"))
            return;

        int added = 0;
        foreach (var unit in units)
        {
            foreach (var mf in unit.parts)
            {
                var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                added++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = "Da them " + added + " MeshCollider cho " + units.Count + " vat. Danh sach: " + listPath +
                      "\nCo the Ctrl+Z de bo. Neu NPC ket o cho nao, chay lai menu NPC 17 (nuong lai ban do duong).";
        Debug.Log("[Market] " + text);
        EditorUtility.DisplayDialog("Collider", text, "OK");
    }

    private const string EastZoneName = "Food And Traditional Goods - East Zone";
    private const string CalligrapherId = "ong_do";

    /// <summary>
    /// BoxCollider cua cac gian East Zone va 2 ong do bi lech khoi hinh (model ben trong da bi doi vi tri / thay hinh
    /// sau khi tao prefab). Gian: bo hop, gan MeshCollider dung hinh tung mesh. Ong do (model co xuong, dang ngoi):
    /// do lai hop theo hinh dang hien. In do lech cu ra Console.
    /// </summary>
    [MenuItem("Tools/TetIsHome/Market/Fix Stall + Calligrapher Colliders (MapCho)")]
    public static void FixStallColliders()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Market] Thoat Play mode truoc khi sua collider.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        var lines = new List<string>();

        // Gian hang East Zone: moi goc prefab ngoai cung ben trong zone
        var zone = all.FirstOrDefault(t => t.name == EastZoneName);
        if (zone == null)
            lines.Add("KHONG thay '" + EastZoneName + "'");
        else
        {
            var stalls = zone.GetComponentsInChildren<MeshRenderer>(false)
                .Where(r => r.GetComponentInParent<NPCController>() == null)
                .Select(r => PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject)
                .Distinct().ToList();
            foreach (var stall in stalls)
                lines.Add(ReplaceBoxWithMesh(stall));
        }

        // 2 ong do
        foreach (var npc in all.Select(t => t.GetComponent<NPCController>()).Where(n => n != null && n.NpcId == CalligrapherId))
            lines.Add(RefitBox(npc.gameObject));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = string.Join("\n", lines);
        Debug.Log("[Market] Sua collider gian hang + ong do:\n" + text);
        EditorUtility.DisplayDialog("Collider", text + "\n\nCo the Ctrl+Z de bo.", "OK");
    }

    /// <summary>Do lech giua hop cu va hinh that (m, theo tam).</summary>
    private static string BoxOffset(GameObject go, Bounds visual)
    {
        var boxes = go.GetComponentsInChildren<BoxCollider>(true).Where(b => !b.isTrigger).ToList();
        if (boxes.Count == 0)
            return "khong co hop";
        var old = boxes.Select(b => b.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        return "hop cu lech " + Vector3.Distance(old.center, visual.center).ToString("F1") + " m, co " +
               Format(old.size) + " vs hinh " + Format(visual.size);
    }

    private static string ReplaceBoxWithMesh(GameObject stall)
    {
        var parts = stall.GetComponentsInChildren<MeshRenderer>(false)
            .Where(r => r.enabled && r.GetComponentInParent<NPCController>() == null)
            .Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null).ToList();
        if (parts.Count == 0)
            return stall.name + ": khong co mesh -> bo qua";

        var visual = parts.Select(f => f.GetComponent<MeshRenderer>().bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        string offset = BoxOffset(stall, visual);

        foreach (var box in stall.GetComponentsInChildren<BoxCollider>(true).Where(b => !b.isTrigger).ToList())
            Undo.DestroyObjectImmediate(box);
        int added = 0;
        foreach (var f in parts)
        {
            var mc = f.GetComponent<MeshCollider>();
            if (mc == null)
            {
                mc = Undo.AddComponent<MeshCollider>(f.gameObject);
                added++;
            }
            mc.sharedMesh = f.sharedMesh;
            mc.convex = false;
            mc.enabled = true;
        }
        return stall.name + ": " + offset + " -> " + added + " MeshCollider dung hinh";
    }

    private static string RefitBox(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(false)
            .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToList();
        if (renderers.Count == 0)
            return go.name + ": khong co hinh -> bo qua";

        // Khung bao theo truc cua object goc (goc co the xoay): dua 8 goc cua tung khung the gioi ve toa do goc
        var t = go.transform;
        var pts = new List<Vector3>();
        foreach (var r in renderers)
        {
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
                pts.Add(t.InverseTransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x,
                    (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z)));
        }
        var min = new Vector3(pts.Min(p => p.x), pts.Min(p => p.y), pts.Min(p => p.z));
        var max = new Vector3(pts.Max(p => p.x), pts.Max(p => p.y), pts.Max(p => p.z));

        var visual = renderers.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        string offset = BoxOffset(go, visual);

        foreach (var extra in go.GetComponentsInChildren<BoxCollider>(true).Where(b => !b.isTrigger && b.gameObject != go).ToList())
            Undo.DestroyObjectImmediate(extra);
        var box = go.GetComponent<BoxCollider>();
        if (box == null)
            box = Undo.AddComponent<BoxCollider>(go);
        Undo.RecordObject(box, "Hop ong do");
        box.center = (min + max) / 2f;
        box.size = max - min; // SkinnedMeshRenderer.bounds hoi rong: hop to hon hinh mot chut, an toan
        box.enabled = true;
        return go.name + " (ong do): " + offset + " -> do lai hop theo hinh dang hien";
    }

    private static string Format(Vector3 v) => v.x.ToString("F1") + "x" + v.y.ToString("F1") + "x" + v.z.ToString("F1");

    private sealed class Unit
    {
        public GameObject root;
        public string name, path;
        public float height;
        public List<MeshFilter> parts = new List<MeshFilter>();
    }

    private static List<Unit> FindUnitsWithoutCollider(Scene scene, Terrain terrain)
    {
        var byRoot = new Dictionary<GameObject, Unit>();
        foreach (var top in scene.GetRootGameObjects())
        {
            foreach (var mr in top.GetComponentsInChildren<MeshRenderer>(false))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mr.enabled)
                    continue;
                if (mr.GetComponentInParent<NPCController>() != null || mr.GetComponentInParent<CharacterController>() != null ||
                    mr.transform.root.CompareTag("Player"))
                    continue;

                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(mr.gameObject) ?? mr.gameObject;
                if (!byRoot.TryGetValue(root, out var unit))
                {
                    unit = new Unit { root = root, name = root.name, path = PathOf(root.transform) };
                    byRoot[root] = unit;
                }

                // Chi phan mesh co mat o tam nguoi di moi can collider
                var b = mr.bounds;
                float ground = GroundAt(terrain, b.center);
                if (b.min.y < ground + WalkBand && b.size.y >= MinPartHeight)
                    unit.parts.Add(mf);
            }
        }

        var result = new List<Unit>();
        foreach (var unit in byRoot.Values)
        {
            if (unit.parts.Count == 0 || IsWalkThrough(unit.path))
                continue;
            if (unit.root.GetComponentsInChildren<Collider>(false).Any(c => c.enabled && !c.isTrigger && !(c is TerrainCollider)))
                continue;

            var bounds = unit.root.GetComponentsInChildren<MeshRenderer>(false).Select(r => r.bounds)
                .Aggregate((a, b) => { a.Encapsulate(b); return a; });
            float ground = GroundAt(terrain, bounds.center);
            unit.height = bounds.max.y - Mathf.Max(bounds.min.y, ground);
            if (unit.height < MinHeight || bounds.min.y > ground + WalkBand)
                continue;
            result.Add(unit);
        }

        return result.OrderBy(u => u.path).ToList();
    }

    private static float GroundAt(Terrain terrain, Vector3 p)
    {
        return terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : 0f;
    }

    private static string PathOf(Transform t)
    {
        var names = new List<string>();
        for (; t != null; t = t.parent)
            names.Add(t.name);
        names.Reverse();
        return string.Join("/", names);
    }
}
