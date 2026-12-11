using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pho den long o loi vao MapCho: 8 "Tet Lantern Post" xep 2 hang hai ben loi tu cong vao cay dao,
/// moi cot la mot day den long lay tu model co san cua du an (cung bo voi den ven duong khu 10),
/// xoay vong 3 kieu: Crimson Lantern Glow, Lanterns in the Night, Lantern Festival Garland.
/// - Cac cot con lai: bo hinh khoi (Pole / Lantern / Warm Glow cua MarketMapBuilder), chi giu den chieu sang.
/// - Cho nao vuong gian hang / chau canh thi dich ra ngoai toi 2 m, van vuong thi bo qua.
/// - "Lantern Light" co san doi vao giua day den; LanternNightGlow lo bat / tat theo dem.
/// - Chay lai bao nhieu lan cung duoc (thay day den cu); Ctrl+Z hoan tac.
/// Menu: Tools/TetIsHome/Market/Replace Lantern Posts With Lantern Strings
/// </summary>
public static class MarketLanternStringTool
{
    private const string MarketScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    private const string PostName = "Tet Lantern Post";
    private const string StringName = "Lantern String";
    private const string LightName = "Lantern Light";
    private const string ColliderName = "Pole Collider";
    private static readonly string[] OldParts = { "Pole", "Lantern", "Warm Glow" };

    private const string ModelDir = "Assets/Project/Art/Environment/ResidentialArea/Models/ResidentialExpansion/";
    private static readonly string[] Models =
    {
        ModelDir + "Meshy_AI_Crimson_Lantern_Glow_20261030_texture_fbx/Meshy_AI_Crimson_Lantern_Glow_20261030_texture.fbx",
        ModelDir + "Meshy_AI_Lanterns_in_the_Night_20261030_texture_fbx/Meshy_AI_Lanterns_in_the_Night_20261030_texture.fbx",
        ModelDir + "Meshy_AI_Lantern_Festival_Garland_20261030_texture_fbx/Meshy_AI_Lantern_Festival_Garland_20261030_texture.fbx",
    };

    private const string GateName = "Tet Market Festival Gate - South Entrance";
    private const int StreetPostCount = 8;      // 4 hang x 2 ben loi vao
    private const float StreetStart = 5f;       // cach cong (m)
    private const float StreetSpacing = 7f;     // giua hai hang (day den dai toi 6.6 m)
    private const float StreetHalfWidth = 3.8f; // be rong mac dinh khi khong doc duoc duong son
    private const float RoadMargin = 1.0f;      // day den cach mep duong son (m)

    private const float TargetHeight = 3.6f;  // cao cot go (m)
    private const float MaxWidth = 6.6f;      // dai toi da cua day den (hang cach nhau 7 m)
    private const float MaxStretch = 1.25f;   // model qua det thi keo cao them toi da 25%
    private const float PoleRadius = 0.16f;

    [MenuItem("Tools/TetIsHome/Market/Replace Lantern Posts With Lantern Strings", priority = 20)]
    public static void Replace()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MarketScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(MarketScenePath, OpenSceneMode.Single);
        }

        var models = Models.Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToArray();
        for (int i = 0; i < models.Length; i++)
        {
            if (models[i] == null)
            {
                Debug.LogError("[Market] Khong tim thay model den long: " + Models[i]);
                return;
            }
        }

        var posts = AllTransforms(scene)
            .Where(t => t.name == PostName && (t.parent == null || t.parent.name != PostName))
            .OrderBy(t => t.GetSiblingIndex()).ThenBy(t => t.position.z).ThenBy(t => t.position.x)
            .ToList();
        if (posts.Count == 0)
        {
            EditorUtility.DisplayDialog("Day den long", "Khong co object \"" + PostName + "\" nao trong MapCho.", "OK");
            return;
        }

        var gate = AllTransforms(scene).FirstOrDefault(t => t.name == GateName);
        if (gate == null)
        {
            EditorUtility.DisplayDialog("Day den long", "Khong tim thay cong cho \"" + GateName + "\".", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Day den long",
                "Dat " + StreetPostCount + " cot thanh pho den long hai ben loi tu cong vao cay dao " +
                "(day den lay tu model co san, 3 kieu xoay vong).\n" +
                "Cac cot con lai: bo model, chi giu den chieu sang ban dem.\nCtrl+Z de hoan tac.", "Lam", "Huy"))
            return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Pho den long cho Tet");

        // Bo het model cu truoc de kiem tra cho trong khong vuong chinh cot den
        foreach (var post in posts)
            Strip(post);
        Physics.SyncTransforms();

        Vector3 center = MarketLayoutTool.PlazaCenter(scene);
        Vector3 dir = center - gate.position;
        dir.y = 0f;
        dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir);

        // Duong dat son tren Terrain (lop road) - day den phai nam NGOAI duong
        var road = MarketSoilPath.Build(scene, 0.25f, out string roadError);
        if (road == null || road.RoadCount == 0)
            Debug.LogWarning("[Market] Khong doc duoc duong son (" + roadError + ") - dat theo be rong mac dinh " +
                             StreetHalfWidth + " m");

        var report = new StringBuilder();
        var free = new List<Transform>(posts);
        int placed = 0;
        for (int row = 0; row < StreetPostCount / 2; row++)
        {
            foreach (int s in new[] { -1, 1 })
            {
                if (free.Count == 0)
                    break;

                Vector3 axisPoint = gate.position + dir * (StreetStart + row * StreetSpacing);
                float edge = RoadEdge(road, axisPoint, side * s);
                Vector3 target = axisPoint + side * s * (edge + RoadMargin);
                if (!FindClearSpot(road, target, side * s, dir, out Vector3 spot))
                {
                    report.Append("\n  BO QUA o hang ").Append(row + 1).Append(s < 0 ? " trai" : " phai")
                        .Append(" @ ").Append(Round(target)).Append(": vuong vat");
                    continue;
                }

                // Lay cot gan nhat de it xao tron nhat
                var post = free.OrderBy(p => (p.position - spot).sqrMagnitude).First();
                free.Remove(post);
                Undo.RecordObject(post, "Pho den long");
                post.SetPositionAndRotation(spot, Quaternion.identity);

                var model = models[placed % models.Length];
                float width = Build(post, model, dir);
                placed++;
                report.Append("\n  Pho den: ").Append(Round(spot)).Append(" ")
                    .Append(model.name.Replace("Meshy_AI_", "").Replace("_texture", ""))
                    .Append(", dai ").Append(width.ToString("0.0")).Append(" m");
            }
        }

        foreach (var post in free)
        {
            KeepLightOnly(post);
            report.Append("\n  Chi giu den chieu sang: ").Append(Round(post.position));
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Market] Pho den long: " + placed + " day den, " + free.Count + " cot chi giu den chieu sang:" + report);
        EditorUtility.DisplayDialog("Day den long",
            "Dat " + placed + " day den o loi vao, " + free.Count + " cot chi giu den chieu sang.\n" +
            "Nho Ctrl+S de luu MapCho. Chi tiet trong Console.", "OK");
    }

    /// <summary>Bo hinh khoi cu, day den va va cham lan chay truoc (giu Lantern Light).</summary>
    private static void Strip(Transform post)
    {
        for (int c = post.childCount - 1; c >= 0; c--)
        {
            var child = post.GetChild(c);
            if (OldParts.Contains(child.name) || child.name == StringName || child.name.StartsWith(ColliderName))
                Undo.DestroyObjectImmediate(child.gameObject);
        }
    }

    /// <summary>Cot khong dung: khong con model, den chieu sang treo cao ~3.5 m (LanternNightGlow bat ban dem).</summary>
    private static void KeepLightOnly(Transform post)
    {
        var lamp = post.Find(LightName);
        if (lamp == null)
            return;

        Undo.RecordObject(lamp, "Pho den long");
        lamp.position = NpcSetupTools.GroundAt(post.position) + Vector3.up * 3.5f;
    }

    /// <summary>
    /// Khoang cach tu diem tren truc loi vao toi mep duong son ve phia outward.
    /// Di ra ngoai toi khi het duong it nhat 1 m lien tuc; khong thay duong thi dung be rong mac dinh.
    /// </summary>
    private static float RoadEdge(MarketSoilPath road, Vector3 axisPoint, Vector3 outward)
    {
        if (road == null || road.RoadCount == 0)
            return StreetHalfWidth;

        const float step = 0.25f;
        float lastRoad = -1f;
        float offRun = 0f;
        for (float t = 0f; t <= 25f; t += step)
        {
            if (road.IsRoad(axisPoint + outward * t))
            {
                lastRoad = t;
                offRun = 0f;
            }
            else if (lastRoad >= 0f && (offRun += step) >= 1f)
            {
                break;
            }
        }

        return lastRoad >= 0f ? lastRoad : StreetHalfWidth;
    }

    /// <summary>Ca day den (hai cot + doan day giua) khong cham o duong nao.</summary>
    private static bool TouchesRoad(MarketSoilPath road, Vector3 spot, Vector3 outward, Vector3 along)
    {
        if (road == null || road.RoadCount == 0)
            return false;

        for (int i = 0; i <= 10; i++)
        {
            Vector3 p = spot + along * Mathf.Lerp(-MaxWidth * 0.5f, MaxWidth * 0.5f, i / 10f);
            // Mep trong cua day den (phia duong), chua them nua be day ~0.3 m
            if (road.IsRoad(p - outward * 0.3f))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Tim cho dat day den (dai MaxWidth doc theo loi di): khong nam tren duong son,
    /// khong vuong gian hang / chau canh / NPC. Dich dan ra ngoai toi 4 m.
    /// </summary>
    private static bool FindClearSpot(MarketSoilPath road, Vector3 target, Vector3 outward, Vector3 along, out Vector3 spot)
    {
        for (float shift = 0f; shift <= 4.01f; shift += 0.5f)
        {
            spot = NpcSetupTools.GroundAt(target + outward * shift);
            if (!TouchesRoad(road, spot, outward, along) && !Blocked(spot, along))
                return true;
        }

        spot = default;
        return false;
    }

    private static bool Blocked(Vector3 ground, Vector3 along)
    {
        var half = new Vector3(MaxWidth * 0.5f, 1.3f, 0.35f);
        var rotation = Quaternion.FromToRotation(Vector3.right, along);
        var center = ground + Vector3.up * (0.35f + half.y);
        foreach (var c in Physics.OverlapBox(center, half, rotation, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c is TerrainCollider)
                continue;
            // Cot den (se duoc doi cho) va mat dat / be mat thap khong tinh
            if (c.transform.name == PostName || HasParentNamed(c.transform, PostName))
                continue;
            if (c.bounds.max.y < ground.y + 0.35f)
                continue;
            return true;
        }

        return false;
    }

    private static bool HasParentNamed(Transform t, string name)
    {
        for (var p = t.parent; p != null; p = p.parent)
        {
            if (p.name == name)
                return true;
        }

        return false;
    }

    private static float Build(Transform post, GameObject model, Vector3 along)
    {
        Strip(post);

        // Dat model o goc toa do de do kich thuoc that.
        // GIU goc xoay goc cua model: FBX Meshy co xoay -90 do X o object goc de dung thang
        // (bakeAxisConversion tat) - dat ve 0 la model nam bep xuong dat.
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, post.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(instance, "Day den long");
        instance.name = StringName;
        Quaternion baseRotation = model.transform.rotation;
        Vector3 baseScale = model.transform.localScale;
        instance.transform.SetPositionAndRotation(Vector3.zero, baseRotation);
        instance.transform.localScale = baseScale;

        Bounds b = WorldBounds(instance);
        bool longIsX = b.size.x >= b.size.z;
        float length = longIsX ? b.size.x : b.size.z;
        float scale = Mathf.Min(TargetHeight / Mathf.Max(0.01f, b.size.y), MaxWidth / Mathf.Max(0.01f, length));

        // Bi gioi han boi chieu dai (model det) -> keo rieng chieu cao them chut cho cot du cao
        float stretch = Mathf.Clamp(TargetHeight / Mathf.Max(0.01f, b.size.y * scale), 1f, MaxStretch);
        Vector3 newScale = baseScale * scale;
        // Truc local nao dang huong len tren (FBX Meshy: thuong la Z vi goc xoay -90 do X)
        Vector3 localUp = Quaternion.Inverse(baseRotation) * Vector3.up;
        int upAxis = Mathf.Abs(localUp.x) > Mathf.Abs(localUp.y)
            ? (Mathf.Abs(localUp.x) > Mathf.Abs(localUp.z) ? 0 : 2)
            : (Mathf.Abs(localUp.y) > Mathf.Abs(localUp.z) ? 1 : 2);
        newScale[upAxis] *= stretch;
        instance.transform.localScale = newScale;

        // Chi xoay quanh truc dung: truc dai cua model theo huong day den
        Vector3 modelAxis = longIsX ? Vector3.right : Vector3.forward;
        float yaw = Vector3.SignedAngle(modelAxis, along, Vector3.up);
        instance.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * baseRotation;

        // Tam day den dung vi tri cot, chan cot cham dat
        Vector3 ground = NpcSetupTools.GroundAt(post.position);
        b = WorldBounds(instance);
        Vector3 offset = new Vector3(ground.x - b.center.x, ground.y - b.min.y, ground.z - b.center.z);
        instance.transform.position += offset;
        // Khong danh dau Static: LanternNightGlow doi material ban dem, va model Meshy khong co UV lightmap
        instance.transform.SetParent(post, true);

        b = WorldBounds(instance);
        float width = length * scale;
        float height = b.size.y;

        // Va cham cho 2 cot go o hai dau (day den o giua de nguoi choi di qua duoc)
        for (int side = -1; side <= 1; side += 2)
        {
            var col = new GameObject(ColliderName + (side < 0 ? " L" : " R"));
            Undo.RegisterCreatedObjectUndo(col, "Day den long");
            col.transform.SetParent(post, false);
            col.transform.position = new Vector3(b.center.x, b.min.y + height * 0.5f, b.center.z) +
                                     along * side * (width * 0.5f - PoleRadius * 1.5f);
            var capsule = col.AddComponent<CapsuleCollider>();
            capsule.radius = PoleRadius;
            capsule.height = height;
            capsule.direction = 1;
            col.isStatic = true;
        }

        // Den chieu sang co san: giua day den, ngang tam cac qua den
        var lamp = post.Find(LightName);
        if (lamp != null)
        {
            Undo.RecordObject(lamp, "Day den long");
            lamp.position = new Vector3(b.center.x, b.min.y + height * 0.6f, b.center.z);
            var light = lamp.GetComponent<Light>();
            if (light != null)
            {
                Undo.RecordObject(light, "Day den long");
                light.range = Mathf.Max(light.range, width * 1.4f);
            }
        }

        return width;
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

    private static string Round(Vector3 v) => "(" + v.x.ToString("0") + ", " + v.z.ToString("0") + ")";
}
