using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ghe bang go doc duong di o MapCho (old_wooden_bench_low-poly.glb, cung model voi khu trung tam 03):
/// - Bo 2 ghe dai khoi hop cu ("Rest Bench" do MarketMapBuilder dung, dai 4.2 m).
/// - Do mep duong dat son tren Terrain (MarketSoilPath.IsRoad), dat ghe sat mep, song song voi duong,
///   khong de len duong, khong vuong gian hang / chau canh / day den long. Ghe cach nhau it nhat MinSpacing.
/// - Uu tien cho gan quang truong cay dao (noi dong nguoi), toi da MaxBenches ghe.
/// - Moi ghe dai ~1.6 m, cao ~0.48 m (co ghe that), chan cham dat, co BoxCollider vua khit.
/// - Tat ca nam trong object "Market Benches"; chay lai thi xep lai tu dau; Ctrl+Z hoan tac.
/// Menu: Tools/TetIsHome/Market/Place Wooden Benches Along Paths
/// </summary>
public static class MarketBenchTool
{
    private const string MarketScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    private const string OldBenchName = "Rest Bench";
    private const string GroupName = "Market Benches";
    private const string NewName = "Wooden Bench";
    private const string LanternStringName = "Lantern String";
    private const string GateName = "Tet Market Festival Gate - South Entrance";
    private const string ModelPath =
        "Assets/Project/Art/Environment/ResidentialArea/Models/VillageDetails/old_wooden_bench_low-poly.glb";

    private const float BenchLength = 1.6f;   // m
    private const int MaxBenches = 8;
    private const float MinSpacing = 12f;     // giua hai ghe
    private const float SearchRadius = 60f;   // quanh cay dao
    private const float EdgeReach = 1.1f;     // ghe cach mep duong toi da (m)
    private const float GateClearance = 7f;   // khong dat sat cong
    private const float PlazaClearance = 8f;  // khong dat sat goc cay dao

    [MenuItem("Tools/TetIsHome/Market/Place Wooden Benches Along Paths", priority = 21)]
    public static void Place()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MarketScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(MarketScenePath, OpenSceneMode.Single);
        }

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            Debug.LogError("[Market] Khong tim thay model ghe: " + ModelPath);
            return;
        }

        var road = MarketSoilPath.Build(scene, 0.25f, out string roadError);
        if (road == null || road.RoadCount == 0)
        {
            EditorUtility.DisplayDialog("Ghe dai", "Khong doc duoc duong dat tren Terrain: " + roadError, "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Ghe dai",
                "Bo ghe dai khoi hop cu, dat toi da " + MaxBenches + " ghe bang go sat mep duong di " +
                "(song song voi duong, khong vuong gian hang / den long).\nCtrl+Z de hoan tac.", "Dat", "Huy"))
            return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Ghe dai doc duong di");

        // Bo ghe khoi hop cu va lan xep truoc
        foreach (var t in AllTransforms(scene).Where(t => t.name == OldBenchName || t.name == GroupName).ToList())
        {
            if (t != null)
                Undo.DestroyObjectImmediate(t.gameObject);
        }
        Physics.SyncTransforms();

        Vector3 center = MarketLayoutTool.PlazaCenter(scene);
        var gate = AllTransforms(scene).FirstOrDefault(t => t.name == GateName);
        var lanternAreas = AllTransforms(scene)
            .Where(t => t.name == LanternStringName)
            .Select(t => Expand(WorldBounds(t.gameObject), 1.2f))
            .ToList();

        var candidates = FindEdgeSpots(road, center)
            .Where(c => gate == null || Flat(c.position - gate.position).magnitude > GateClearance)
            .Where(c => Flat(c.position - center).magnitude > PlazaClearance)
            .Where(c => !lanternAreas.Any(b => b.Contains(new Vector3(c.position.x, b.center.y, c.position.z))))
            .OrderBy(c => Flat(c.position - center).magnitude)
            .ToList();

        var group = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group, "Ghe dai");
        SceneManager.MoveGameObjectToScene(group, scene);

        var chosen = new List<Vector3>();
        var report = new StringBuilder();
        foreach (var c in candidates)
        {
            if (chosen.Count >= MaxBenches)
                break;
            if (chosen.Any(p => Flat(p - c.position).magnitude < MinSpacing))
                continue;

            Vector3 ground = NpcSetupTools.GroundAt(c.position);
            if (Blocked(ground, c.along))
                continue;

            chosen.Add(c.position);
            var size = PlaceBench(group.transform, model, ground, c.along, chosen.Count);
            report.Append("\n  ").Append(NewName).Append(" ").Append(chosen.Count)
                .Append(" @ (").Append(ground.x.ToString("0.0")).Append(", ").Append(ground.z.ToString("0.0"))
                .Append("), cach cay dao ").Append(Flat(ground - center).magnitude.ToString("0")).Append(" m, ")
                .Append(size.x.ToString("0.00")).Append(" x ").Append(size.y.ToString("0.00")).Append(" m");
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Market] Dat " + chosen.Count + " ghe bang go doc duong di (" + candidates.Count +
                  " cho sat mep duong de chon):" + report);
        EditorUtility.DisplayDialog("Ghe dai",
            "Da dat " + chosen.Count + " ghe doc duong di. Nho Ctrl+S de luu MapCho.\nChi tiet trong Console.", "OK");
    }

    // ------------------------------------------------------------------ tim cho sat mep duong

    private struct EdgeSpot
    {
        public Vector3 position;
        public Vector3 along; // huong ghe (song song mep duong)
    }

    /// <summary>
    /// Diem khong nam tren duong nhung cach duong &lt;= EdgeReach; ca than ghe (dai BenchLength) khong cham duong.
    /// Huong ghe vuong goc voi huong toi duong (tuc la song song mep duong).
    /// </summary>
    private static IEnumerable<EdgeSpot> FindEdgeSpots(MarketSoilPath road, Vector3 center)
    {
        const int directions = 16;
        for (float x = -SearchRadius; x <= SearchRadius; x += 1f)
        for (float z = -SearchRadius; z <= SearchRadius; z += 1f)
        {
            var p = new Vector3(center.x + x, center.y, center.z + z);
            if (road.IsRoad(p))
                continue;

            Vector3 toRoad = Vector3.zero;
            int hits = 0;
            for (int i = 0; i < directions; i++)
            {
                float a = i * Mathf.PI * 2f / directions;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (road.IsRoad(p + d * EdgeReach))
                {
                    toRoad += d;
                    hits++;
                }
            }

            // Can mot mep ro rang (duong o mot phia), khong phai goc nhon giua hai duong
            if (hits < 2 || hits > directions / 2 || toRoad.sqrMagnitude < 0.01f)
                continue;

            toRoad.Normalize();
            var along = Vector3.Cross(Vector3.up, toRoad).normalized;

            // Than ghe va phan sau ghe khong cham duong
            bool touches = false;
            for (int i = -2; i <= 2 && !touches; i++)
            {
                Vector3 q = p + along * (BenchLength * 0.5f * i / 2f);
                touches = road.IsRoad(q) || road.IsRoad(q + toRoad * 0.3f) || road.IsRoad(q - toRoad * 0.4f);
            }
            if (touches)
                continue;

            yield return new EdgeSpot { position = p, along = along };
        }
    }

    private static bool Blocked(Vector3 ground, Vector3 along)
    {
        var half = new Vector3(BenchLength * 0.5f + 0.3f, 0.6f, 0.6f);
        var rotation = Quaternion.FromToRotation(Vector3.right, along);
        var c = ground + Vector3.up * (0.2f + half.y);
        foreach (var col in Physics.OverlapBox(c, half, rotation, ~0, QueryTriggerInteraction.Ignore))
        {
            if (col is TerrainCollider || col.bounds.max.y < ground.y + 0.2f)
                continue;
            return true;
        }

        return false;
    }

    // ------------------------------------------------------------------ dat ghe

    /// <summary>Dat mot ghe, tra ve (dai, cao).</summary>
    private static Vector2 PlaceBench(Transform parent, GameObject model, Vector3 ground, Vector3 along, int number)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(instance, "Ghe dai");
        instance.name = NewName + " " + number;

        // Giu goc xoay goc cua model (model nhap tu file co the da xoay de dung thang)
        Quaternion baseRotation = model.transform.rotation;
        Vector3 baseScale = model.transform.localScale;
        instance.transform.SetPositionAndRotation(Vector3.zero, baseRotation);
        instance.transform.localScale = baseScale;

        Bounds b = WorldBounds(instance);
        bool longIsX = b.size.x >= b.size.z;
        float length = longIsX ? b.size.x : b.size.z;
        float depth = longIsX ? b.size.z : b.size.x;
        float scale = BenchLength / Mathf.Max(0.01f, length);
        instance.transform.localScale = baseScale * scale;

        Vector3 modelAxis = longIsX ? Vector3.right : Vector3.forward;
        float yaw = Vector3.SignedAngle(modelAxis, along, Vector3.up);
        instance.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * baseRotation;

        b = WorldBounds(instance);
        instance.transform.position += new Vector3(ground.x - b.center.x, ground.y - b.min.y, ground.z - b.center.z);
        instance.transform.SetParent(parent, true);

        // Va cham vua khit than ghe (hop xoay theo ghe), con cua ghe
        float height = b.size.y;
        var col = new GameObject("Collider");
        Undo.RegisterCreatedObjectUndo(col, "Ghe dai");
        col.transform.SetParent(instance.transform, false);
        col.transform.SetPositionAndRotation(new Vector3(ground.x, ground.y + height * 0.5f, ground.z),
            Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up));
        col.transform.localScale = new Vector3(1f / instance.transform.lossyScale.x, 1f / instance.transform.lossyScale.y,
            1f / instance.transform.lossyScale.z);
        var box = col.AddComponent<BoxCollider>();
        box.size = new Vector3(BenchLength, height, depth * scale);
        col.isStatic = true;

        return new Vector2(BenchLength, height);
    }

    // ------------------------------------------------------------------ helper

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    private static Bounds Expand(Bounds b, float amount)
    {
        b.Expand(new Vector3(amount * 2f, 0f, amount * 2f));
        return b;
    }

    private static Bounds WorldBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(root.transform.position, Vector3.one);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    private static IEnumerable<Transform> AllTransforms(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            yield return t;
    }
}
