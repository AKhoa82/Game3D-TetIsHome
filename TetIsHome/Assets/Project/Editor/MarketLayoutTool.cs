using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Xep lai MapCho thanh quang truong cho Tet quanh cay anh dao (menu Tools > TetIsHome > Market):
/// - 6 gian hang xep vong cung quanh cay dao, quay mat vao giua, sat nhau theo kich thuoc that.
/// - Vong trong: chau dao, bonsai, quat, cuc quanh goc dao. Dong hang lap khoang trong giua cac gian.
/// - Pho den long tu cong vao quang truong (dung lai cot den o ria cho), cot du cam sau cac gian.
/// - Nguoi di cho (NPC tam): di vong quang truong, di tu cong vao, dung xem hang, tre em quanh goc dao.
/// - Don co / hoa dai / da de len gian hang va loi di. Cuoi cung dat lai nguoi ban + ong do.
/// Chay lai bao nhieu lan cung duoc; Ctrl+Z hoan tac ca lan xep.
/// Gian hang gia dinh mat truoc model huong +Z; gian nao quay lung thi them vao FrontYawOffset (do).
/// </summary>
public static class MarketLayoutTool
{
    private const string MarketScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    private const string CrowdRootName = "Market Crowd";
    private const string GateName = "Tet Market Festival Gate - South Entrance";

    /// <summary>Gian hang -> goc tren vong cung (do, tinh tu huong Bac, chieu kim dong ho). Phia Nam de trong lam loi vao.</summary>
    private static readonly (string name, float angle)[] StallSlots =
    {
        ("Vietnamese Fruit Stand - South East", -125f),
        ("Flower Market Stall - West Zone", -80f),
        ("Fruit Stall - Fresh Tet Produce", -35f),
        ("Worship Goods Stall - Tet Offerings", 35f),
        ("Tet Ingredients Stall - Banh Chung", 80f),
        ("Rainy Day Calligraphy Stall - South East", 125f),
    };

    /// <summary>Gian nao quay lung ra quang truong thi dat 180 o day (model co mat truoc khac +Z).</summary>
    private static readonly Dictionary<string, float> FrontYawOffset = new Dictionary<string, float>();

    private const float StallGap = 1.6f;      // khoang ho giua hai gian canh nhau
    private const float AisleWidth = 5f;      // loi di giua vong trong va mat gian
    private const float StreetHalfWidth = 3.8f;
    private const float StreetPostSpacing = 6f;

    private static readonly string[] DecorPrefixes =
    {
        "Potted Cherry Blossom", "Golden Blossom Bonsai", "Phuc Loc Tho Kumquat", "Golden Chrysanthemum Display"
    };

    private static readonly string[] NaturePrefixes = { "Flowers ", "Grass ", "Painted Grass", "Rocks " };

    private static readonly Color[] CrowdTints =
    {
        new Color(1f, 0.72f, 0.72f), new Color(0.75f, 0.85f, 1f), new Color(1f, 0.92f, 0.65f),
        new Color(0.78f, 1f, 0.8f), new Color(0.92f, 0.78f, 1f), new Color(1f, 0.82f, 0.62f),
        new Color(0.85f, 0.85f, 0.85f), new Color(0.7f, 0.95f, 0.95f)
    };

    private static readonly string[] ShopperLines =
    {
        "Năm nay đào đẹp quá, cánh hồng thắm luôn!",
        "Chúc mừng năm mới! An khang thịnh vượng nhé!",
        "Chợ Tết đông vui ghê, đi một vòng là hết cả buổi.",
        "Mua thêm ít mứt gừng về cho mẹ mới được.",
        "Cháu về quê ăn Tết đấy à? Lớn quá rồi!",
        "Đi chợ Tết phải ngắm ông đồ viết chữ mới đủ vị.",
    };

    private static readonly string[] KidLines =
    {
        "Tết này em được lì xì nhiều lắm!",
        "Anh chị ơi, cây đào to chưa kìa!",
    };

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/TetIsHome/Market/Arrange Busy Market", priority = 1)]
    public static void ArrangeBusyMarket()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MarketScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(MarketScenePath, OpenSceneMode.Single);
        }

        if (!EditorUtility.DisplayDialog("Xep lai cho Tet",
                "Xep 6 gian hang quanh cay dao, dua chau canh / dong hang / cot den lai gan,\n" +
                "them nguoi di cho va don co dai tren loi di.\n\nCo the Ctrl+Z de hoan tac.", "Xep lai", "Huy"))
            return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Xep lai cho Tet");

        var report = new StringBuilder();
        Vector3 center = PlazaCenter(scene);
        float treeRadius = TreeRadius(scene, center);

        // 1. Gian hang
        var stalls = StallSlots
            .Select(slot => (slot, t: NpcSetupTools.FindInScene(scene, slot.name)))
            .Where(x => x.t != null)
            .ToList();
        float maxHalf = stalls.Count > 0 ? stalls.Max(x => HalfWidth(x.t.gameObject)) : 2.5f;
        float ringRadius = RingRadius(stalls.Select(x => (x.slot.angle, HalfWidth(x.t.gameObject))).ToList(),
            treeRadius + 3f + AisleWidth + maxHalf);
        foreach (var (slot, t) in stalls)
        {
            Vector3 dir = Dir(slot.angle);
            Vector3 position = NpcSetupTools.GroundAt(center + dir * ringRadius);
            float yawOffset = FrontYawOffset.TryGetValue(slot.name, out float o) ? o : 0f;
            Move(t, position, Quaternion.LookRotation(-dir) * Quaternion.Euler(0f, yawOffset, 0f));
        }
        report.AppendLine($"- {stalls.Count} gian hang quanh cay dao, ban kinh {ringRadius:F1} m");

        // 2. Vong trong: chau dao, bonsai, quat, cuc
        float decorRadius = Mathf.Min(treeRadius + 2.5f, ringRadius - maxHalf - AisleWidth + 1f);
        var decor = PrefabRoots(scene)
            .Where(g => DecorPrefixes.Any(p => g.name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(g => g.name)
            .ToList();
        for (int i = 0; i < decor.Count; i++)
        {
            float angle = decor.Count == 1 ? 0f : Mathf.Lerp(-140f, 140f, i / (float)(decor.Count - 1));
            var t = decor[i].transform;
            Move(t, NpcSetupTools.GroundAt(center + Dir(angle) * decorRadius), t.rotation);
        }
        report.AppendLine($"- {decor.Count} chau canh quanh goc dao, ban kinh {decorRadius:F1} m");

        // 3. Dong hang: khoang trong giua cac gian + hai ben loi vao
        var goods = PrefabRootsOrObjects(scene, "Goods Cluster").OrderBy(g => g.name).ToList();
        var goodsAngles = GapAngles(stalls.Select(x => x.slot.angle).OrderBy(a => a).ToList())
            .Concat(new[] { -152f, 152f }).ToList();
        for (int i = 0; i < goods.Count && i < goodsAngles.Count; i++)
        {
            var t = goods[i].transform;
            Vector3 dir = Dir(goodsAngles[i]);
            Move(t, NpcSetupTools.GroundAt(center + dir * (ringRadius - 0.5f)), Quaternion.LookRotation(-dir));
        }
        report.AppendLine($"- {Mathf.Min(goods.Count, goodsAngles.Count)} dong hang vao khoang trong giua cac gian");

        // 4. Pho den long tu cong vao quang truong, cot du cam sau cac gian
        var gate = NpcSetupTools.FindInScene(scene, GateName);
        float streetStart = (gate != null ? gate.position.z : center.z - ringRadius - 20f) + 4f;
        float streetEnd = center.z - ringRadius + 1f;
        var posts = PrefabRootsOrObjects(scene, "Tet Lantern Post").OrderBy(g => g.name).ToList();
        int used = 0;
        for (float z = streetStart; z <= streetEnd && used + 1 < posts.Count; z += StreetPostSpacing)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Move(posts[used].transform, NpcSetupTools.GroundAt(new Vector3(center.x + side * StreetHalfWidth, 0f, z)),
                    Quaternion.identity);
                used++;
            }
        }
        int streetPosts = used;
        var ringAngles = GapAngles(stalls.Select(x => x.slot.angle).OrderBy(a => a).ToList());
        for (int i = 0; i < ringAngles.Count && used < posts.Count; i++, used++)
        {
            Move(posts[used].transform,
                NpcSetupTools.GroundAt(center + Dir(ringAngles[i]) * (ringRadius + maxHalf + 1.5f)), Quaternion.identity);
        }
        report.AppendLine($"- {streetPosts} cot den lam pho tu cong vao, {used - streetPosts} cot sau cac gian");

        // 5. Don co / hoa dai / da tren cho dat gian va loi di
        int hidden = ClearNature(scene, stalls.Select(x => x.t).ToList(), center, ringRadius, maxHalf,
            streetStart, streetEnd);
        report.AppendLine($"- An {hidden} bui co / hoa dai / da de len gian hang va loi di");

        // 6. Nguoi di cho
        int crowd = SpawnCrowd(scene, center, decorRadius, ringRadius, maxHalf, streetStart, streetEnd, stalls);
        report.AppendLine($"- {crowd} nguoi di cho (NPC tam)");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        // 7. Dat lai nguoi ban + ong do cho khop gian moi
        NpcSetupTools.PlaceMarketNpcs();

        string text = "Da xep lai cho Tet:\n" + report;
        Debug.Log("[MarketLayout] " + text);
        EditorUtility.DisplayDialog("Xep lai cho Tet", text +
            "\nGian nao quay lung ra quang truong: xoay 180 do trong Inspector,\nhoac bao them vao FrontYawOffset.", "OK");
    }

    // ------------------------------------------------------------------ nguoi di cho

    private static int SpawnCrowd(Scene scene, Vector3 center, float decorRadius, float ringRadius, float maxHalf,
        float streetStart, float streetEnd, List<((string name, float angle) slot, Transform t)> stalls)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcSetupTools.PlaceholderPrefabPath);
        if (prefab == null)
            prefab = NpcSetupTools.CreatePlaceholderPrefab();
        if (prefab == null)
            return 0;

        // Chay lai: xoa dam dong cu
        var oldRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == CrowdRootName);
        if (oldRoot != null)
            Undo.DestroyObjectImmediate(oldRoot);

        var root = new GameObject(CrowdRootName);
        Undo.RegisterCreatedObjectUndo(root, "Nguoi di cho");
        SceneManager.MoveGameObjectToScene(root, scene);
        var points = new GameObject("Patrol Points").transform;
        points.SetParent(root.transform, false);

        float walkRadius = (decorRadius + (ringRadius - maxHalf)) * 0.5f;
        var random = new System.Random(2027);
        int count = 0;

        // Vong quanh quang truong (8 diem), 3 nguoi di cung / nguoc chieu
        var ring = new List<Transform>();
        for (int i = 0; i < 8; i++)
            ring.Add(Point(points, "Ring " + i, center + Dir(i * 45f + 22.5f) * walkRadius));
        for (int i = 0; i < 3; i++)
        {
            var route = ring.Skip(i * 3).Concat(ring.Take(i * 3)).ToList();
            if (i == 1)
                route.Reverse();
            var npc = Shopper(prefab, root.transform, "Nguoi di cho " + (++count), route[0].position, random, false);
            npc.SetPatrol(route, 1.1f + 0.1f * i, 2f + i);
        }

        // Pho tu cong vao quang truong: 2 nguoi di di ve ve
        var streetA = Point(points, "Street Gate", new Vector3(center.x - 1.2f, 0f, streetStart + 2f));
        var streetB = Point(points, "Street Plaza", new Vector3(center.x + 1.2f, 0f, streetEnd + 2f));
        for (int i = 0; i < 2; i++)
        {
            var route = i == 0 ? new List<Transform> { streetA, streetB } : new List<Transform> { streetB, streetA };
            var npc = Shopper(prefab, root.transform, "Nguoi di cho " + (++count), route[0].position, random, false);
            npc.SetPatrol(route, 1.2f, 3f);
        }

        // Dung xem hang truoc 3 gian
        foreach (var (slot, t) in stalls.Take(5).Where((_, i) => i % 2 == 0))
        {
            Vector3 dir = Dir(slot.angle);
            Vector3 front = center + dir * (ringRadius - HalfWidth(t.gameObject) - 1.6f) + Perp(dir) * 0.8f;
            var npc = Shopper(prefab, root.transform, "Nguoi xem hang " + (++count), front, random, false);
            npc.transform.rotation = Quaternion.LookRotation(dir);
        }

        // Tre em chay quanh goc dao
        var kidPoints = new List<Transform>();
        for (int i = 0; i < 4; i++)
            kidPoints.Add(Point(points, "Kid " + i, center + Dir(i * 90f + 45f) * (decorRadius - 1.5f)));
        for (int i = 0; i < 2; i++)
        {
            var route = i == 0 ? kidPoints : Enumerable.Reverse(kidPoints).ToList();
            var npc = Shopper(prefab, root.transform, "Em be " + (++count), route[0].position, random, true);
            npc.SetPatrol(route, 1.6f, 1f);
        }

        return count;
    }

    private static NPCController Shopper(GameObject prefab, Transform parent, string objectName, Vector3 position,
        System.Random random, bool kid)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = objectName;
        go.transform.position = NpcSetupTools.GroundAt(position);
        go.transform.rotation = Quaternion.Euler(0f, random.Next(0, 360), 0f);
        go.transform.localScale = Vector3.one * (kid ? 0.62f : 0.94f + 0.12f * (float)random.NextDouble());

        var npc = go.GetComponent<NPCController>();
        string speaker = kid ? "Em bé" : "Người đi chợ";
        npc.Configure("nguoi_di_cho", speaker, NpcState.Patrol, CrowdTints[random.Next(CrowdTints.Length)]);
        npc.SetInteraction(kid ? 1.8f : 2.2f);
        var lines = kid ? KidLines : ShopperLines;
        npc.SetDefaultLines(new GuideLine(speaker, lines[random.Next(lines.Length)]));
        if (!kid && random.NextDouble() < 0.5)
            NpcSetupTools.AddConicalHat(go);

        EditorUtility.SetDirty(npc);
        PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        return npc;
    }

    private static Transform Point(Transform parent, string name, Vector3 position)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = NpcSetupTools.GroundAt(position);
        return t;
    }

    // ------------------------------------------------------------------ hinh hoc

    /// <summary>Tam quang truong = goc cay anh dao trung tam (diem tuong tac cua cay hoac tam cac cay).</summary>
    internal static Vector3 PlazaCenter(Scene scene)
    {
        var interaction = NpcSetupTools.FindInScene(scene, "Interaction - Cherry Blossom Tree");
        if (interaction != null)
            return interaction.position;

        var trees = PrefabRootsOrObjects(scene, "Central Cherry Blossom Tree").ToList();
        if (trees.Count > 0)
        {
            var sum = trees.Aggregate(Vector3.zero, (acc, g) => acc + g.transform.position);
            return sum / trees.Count;
        }

        return Vector3.zero;
    }

    private static float TreeRadius(Scene scene, Vector3 center)
    {
        float radius = 4f;
        foreach (var tree in PrefabRootsOrObjects(scene, "Central Cherry Blossom Tree"))
        {
            var b = MarketScaleFixer.VisualBounds(tree);
            Vector3 offset = b.center - center;
            offset.y = 0f;
            radius = Mathf.Max(radius, offset.magnitude + Mathf.Max(b.extents.x, b.extents.z) * 0.8f);
        }

        return radius;
    }

    /// <summary>Ban kinh nho nhat de cac gian canh nhau khong de len nhau (cach nhau StallGap).</summary>
    private static float RingRadius(List<(float angle, float half)> slots, float minimum)
    {
        float radius = minimum;
        var sorted = slots.OrderBy(s => s.angle).ToList();
        for (int i = 0; i + 1 < sorted.Count; i++)
        {
            float delta = Mathf.Deg2Rad * Mathf.Abs(sorted[i + 1].angle - sorted[i].angle);
            float needed = (sorted[i].half + sorted[i + 1].half + StallGap) / (2f * Mathf.Sin(delta * 0.5f));
            radius = Mathf.Max(radius, needed);
        }

        return radius;
    }

    private static List<float> GapAngles(List<float> sortedAngles)
    {
        var gaps = new List<float>();
        for (int i = 0; i + 1 < sortedAngles.Count; i++)
        {
            float a = sortedAngles[i], b = sortedAngles[i + 1];
            if (b - a > 60f)
            {
                gaps.Add(a + (b - a) / 3f);
                gaps.Add(a + (b - a) * 2f / 3f);
            }
            else
            {
                gaps.Add((a + b) * 0.5f);
            }
        }

        return gaps;
    }

    private static float HalfWidth(GameObject go)
    {
        var b = MarketScaleFixer.VisualBounds(go);
        return Mathf.Max(1.5f, Mathf.Max(b.extents.x, b.extents.z));
    }

    private static Vector3 Dir(float angle)
    {
        float rad = angle * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
    }

    private static Vector3 Perp(Vector3 dir) => new Vector3(dir.z, 0f, -dir.x);

    private static void Move(Transform t, Vector3 position, Quaternion rotation)
    {
        Undo.RecordObject(t, "Xep lai cho");
        t.SetPositionAndRotation(position, rotation);
        if (PrefabUtility.IsPartOfPrefabInstance(t))
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    }

    // ------------------------------------------------------------------ don dep

    private static int ClearNature(Scene scene, List<Transform> stalls, Vector3 center, float ringRadius,
        float maxHalf, float streetStart, float streetEnd)
    {
        int hidden = 0;
        float aisleInner = ringRadius - maxHalf - AisleWidth;
        foreach (var go in PrefabRoots(scene)
                     .Where(g => g.activeSelf && NaturePrefixes.Any(p => g.name.StartsWith(p, StringComparison.Ordinal))))
        {
            Vector3 p = go.transform.position;
            Vector3 flat = p - center;
            flat.y = 0f;

            bool onStall = stalls.Any(s => FlatDistance(s.position, p) < HalfWidth(s.gameObject) + 0.5f);
            bool onAisle = flat.magnitude > aisleInner && flat.magnitude < ringRadius - maxHalf + 0.5f;
            bool onStreet = Mathf.Abs(p.x - center.x) < StreetHalfWidth + 0.8f && p.z > streetStart - 3f &&
                            p.z < streetEnd + 2f;
            if (!onStall && !onAisle && !onStreet)
                continue;

            Undo.RecordObject(go, "An co dai");
            go.SetActive(false);
            hidden++;
        }

        return hidden;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // ------------------------------------------------------------------ tim vat

    private static IEnumerable<GameObject> PrefabRoots(Scene scene)
    {
        var seen = new HashSet<GameObject>();
        foreach (var top in scene.GetRootGameObjects())
        foreach (var t in top.GetComponentsInChildren<Transform>(true))
        {
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
            if (root != null && seen.Add(root))
                yield return root;
        }
    }

    /// <summary>Vat theo ten (prefab instance hoac object thuong), lay goc cao nhat cung ten.</summary>
    private static IEnumerable<GameObject> PrefabRootsOrObjects(Scene scene, string prefix)
    {
        var seen = new HashSet<GameObject>();
        foreach (var top in scene.GetRootGameObjects())
        foreach (var t in top.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            // Bo qua con cua mot vat cung ten da lay (vd Lantern trong Tet Lantern Post)
            if (t.parent != null && t.parent.name.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            if (seen.Add(t.gameObject))
                yield return t.gameObject;
        }
    }
}
