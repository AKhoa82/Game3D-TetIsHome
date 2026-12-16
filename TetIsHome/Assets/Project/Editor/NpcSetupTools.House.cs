using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 24. NPC o nha ba - map 02_House (scene cua Trang): Ba ngoai san, bac hang xom trong san cach cong 4.5-9 m.
/// (Map chi co san + nha, ra khoi cong la tuong vo hinh: hai be trong xom o map 03, menu 25.)
/// De it dung scene cua ban khac: moi NPC cua map nam trong MOT prefab nhom
/// (Prefabs/NPC/Maps/NPCs_02_House.prefab); scene chi them dung mot object la ban sao prefab do.
/// Chinh vi tri / thoai thi mo prefab (Prefab Mode), khong keo trong scene.
/// Chay lai menu: cap nhat thoai + model, GIU vi tri NPC va diem chay cua be da chinh trong prefab.
/// </summary>
public static partial class NpcSetupTools
{
    private const string HouseScenePath = "Assets/Project/Scenes/02_House/02_House.unity";
    private const string MapPrefabFolder = PrefabFolder + "/Maps";
    private const string HouseGroupName = "NPCs_02_House";
    private const string HouseGroupPrefabPath = MapPrefabFolder + "/" + HouseGroupName + ".prefab";
    private const string HouseGrandmaObject = "NPC - Ba";
    private const string HouseNeighborObject = "NPC - Bac Sau hang xom";
    private const string KidAObject = "NPC - Be Na";
    private const string KidBObject = "NPC - Be Bi";
    private const string KidRouteObject = "KidRoute";

    // Ba dung canh chieu ngoai san (noi goi banh), lui ve phia Player vua vao nha
    private const string HouseGrandmaAnchor = "MatPlacementSpot_Courtyard";
    private const float HouseGrandmaOffset = 1.8f;
    private static readonly Vector3 KidFollowBehind = new Vector3(0.8f, 0f, -0.9f);
    // Bac hang xom dung trong san, cach cong NeighborMinFromGate..NeighborMaxFromGate m (khong chan cho chuyen map /
    // cho Player xuat hien). Vi tri da chinh tay trong khoang nay thi giu, ngoai khoang thi dat lai.
    private const float NeighborMinFromGate = 4.5f;
    private const float NeighborMaxFromGate = 9f;

    [MenuItem(MenuRoot + "24. Place House NPCs (02_House)", priority = 23)]
    public static void PlaceHouseNpcsMenu()
    {
        if (BlockedByPlayMode())
            return;

        var missing = new[] { BaNha, BacBanNguyenLieu }.Where(c => !c.Exists).Select(c => c.ModelPath).ToList();
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("NPC", "Chua co model:\n" + string.Join("\n", missing), "OK");
            return;
        }

        if (!OpenSceneAt(HouseScenePath, out Scene scene))
            return;

        // Moi vi tri tinh trong scene that (can va cham cua map); NPC da co trong prefab thi giu cho cu
        var plan = PlanHouseNpcs(scene);
        string text = BuildHouseGroupPrefab(plan);
        if (text == null)
            return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HouseGroupPrefabPath);
        var instance = scene.GetRootGameObjects()
            .FirstOrDefault(go => PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab);
        if (instance == null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Dat NPC nha ba");
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            text += "\n- Them " + HouseGroupName + " vao scene (object duy nhat cua NPC trong 02_House)";
        }
        else
        {
            text += "\n- Scene da co " + HouseGroupName + ": chi cap nhat prefab";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "24. Place House NPCs (02_House)", true)]
    private static bool CanPlaceHouseNpcs() => CanEditScene();

    private static bool OpenSceneAt(string path, out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        if (scene.path == path)
            return true;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return false;

        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        return scene.IsValid();
    }

    // ------------------------------------------------------------------ vi tri

    private sealed class HousePlan
    {
        public Vector3 Grandma;
        public Quaternion GrandmaFacing;
        public Vector3 Neighbor;
        public Quaternion NeighborFacing;
        public Vector3 Gate;
        public List<string> Notes = new List<string>();
    }

    /// <summary>
    /// Ba: canh chieu ngoai san, lui HouseGrandmaOffset m ve phia Player xuat hien, quay mat ve Player.
    /// Bac hang xom: vua sang choi, dung ngay trong cong canh tru cong (khong chan loi Player vao), nhin vao san.
    /// </summary>
    private static HousePlan PlanHouseNpcs(Scene scene)
    {
        var plan = new HousePlan();
        var anchor = FindInScene(scene, HouseGrandmaAnchor);
        var player = FindInScene(scene, "PlayerRoot");
        Vector3 playerPos = player != null ? player.position : Vector3.zero;
        Vector3 center = anchor != null ? anchor.position : playerPos;

        Vector3 dir = playerPos - center;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;

        plan.Grandma = GroundAt(center + dir * HouseGrandmaOffset);
        plan.GrandmaFacing = Quaternion.LookRotation(dir);

        // Cong: giua hai tru gach; huong vao san = tu cong ve phia Player xuat hien (Player dung ngay trong cong)
        var pierL = FindInScene(scene, "Gate_Left_Brick_Pier");
        var pierR = FindInScene(scene, "Gate_Right_Brick_Pier");
        if (pierL == null || pierR == null)
        {
            plan.Gate = playerPos;
            plan.Neighbor = GroundAt(playerPos + Vector3.Cross(Vector3.up, -dir) * 2f);
            plan.NeighborFacing = Quaternion.LookRotation(-dir);
            plan.Notes.Add("Khong thay tru cong (Gate_Left/Right_Brick_Pier) -> dat bac canh cho Player xuat hien");
            return plan;
        }

        Vector3 gate = (pierL.position + pierR.position) * 0.5f;
        gate.y = playerPos.y;
        plan.Gate = gate;
        Vector3 across = pierL.position - pierR.position;
        across.y = 0f;
        float halfWidth = across.magnitude * 0.5f;
        across = across.sqrMagnitude > 0.01f ? across.normalized : Vector3.right;
        Vector3 inward = Vector3.ProjectOnPlane(-dir, across);   // -dir: tu Player ve phia san/nha
        inward.y = 0f;
        inward = inward.sqrMagnitude > 0.01f ? inward.normalized : -dir;

        bool found = false;
        foreach (float depth in new[] { 5.5f, 6.5f, 4.5f, 7.5f })
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 p = GroundAt(gate + inward * depth + across * (sign * (halfWidth + 1.5f)));
                if (!HouseSpotClear(p))
                    continue;
                plan.Neighbor = p;
                found = true;
                break;
            }
            if (found)
                break;
        }
        if (!found)
        {
            plan.Neighbor = GroundAt(gate + inward * 5.5f + across * (halfWidth + 1.5f));
            plan.Notes.Add("Bac hang xom: trong san bi vuong -> dat tam, nho chinh trong prefab");
        }

        // Nhin ve phia loi vao (chao Player vua vao cong)
        Vector3 look = gate + inward * 2f - plan.Neighbor;
        look.y = 0f;
        plan.NeighborFacing = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look.normalized : inward);
        return plan;
    }

    private static bool IsHouseObstacle(Collider c) =>
        c.GetComponentInParent<NPCController>() == null &&
        c.GetComponentInParent<CharacterController>() == null &&
        !c.transform.root.name.StartsWith("PlayerRoot");

    /// <summary>Cho dung trong: khong cham vat nao (bo qua mat dat ben duoi, NPC, Player).</summary>
    private static bool HouseSpotClear(Vector3 ground, float radius = 0.35f)
    {
        Vector3 bottom = ground + Vector3.up * (radius + 0.2f);
        Vector3 top = ground + Vector3.up * 1.6f;
        return !Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore).Any(IsHouseObstacle);
    }

    /// <summary>Duong thang tu a toi b khong vuong vat can o tam goi va ngang nguc be.</summary>
    private static bool HousePathClear(Vector3 a, Vector3 b)
    {
        Vector3 delta = b - a;
        float length = delta.magnitude;
        if (length < 0.01f)
            return true;
        foreach (float h in new[] { 0.5f, 1.0f })
        {
            var hits = Physics.RaycastAll(a + Vector3.up * h, delta / length, length, ~0, QueryTriggerInteraction.Ignore);
            if (hits.Any(hit => IsHouseObstacle(hit.collider)))
                return false;
        }
        return true;
    }

    private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        Vector3 d = p - (a + ab * t);
        d.y = 0f;
        return d.magnitude;
    }

    // ------------------------------------------------------------------ prefab nhom

    /// <summary>Tao / cap nhat prefab nhom. Tra ve null neu loi.</summary>
    private static string BuildHouseGroupPrefab(HousePlan plan)
    {
        Directory.CreateDirectory(MapPrefabFolder);
        var report = new List<string>();

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(HouseGroupPrefabPath) != null;
        var root = exists ? PrefabUtility.LoadPrefabContents(HouseGroupPrefabPath) : new GameObject(HouseGroupName);
        try
        {
            // Nhom dat o goc toa do scene nen vi tri trong prefab = vi tri that trong map
            var grandma = MapNpc(root.transform, HouseGrandmaObject, plan.Grandma, plan.GrandmaFacing, 0.3f, out bool newGrandma);
            ConfigureStoryGrandma(grandma);
            if (!ApplyCharacter(grandma, BaNha, NpcState.Idle))
                return HouseFail("Ba");
            report.Add("Ba (ba): " + (newGrandma ? "dat moi " + Format(plan.Grandma) : "giu vi tri cu"));

            var neighbor = MapNpc(root.transform, HouseNeighborObject, plan.Neighbor, plan.NeighborFacing, 0.3f, out bool newNeighbor);
            bool movedNeighbor = false;
            float fromGate = FlatDistance(neighbor.transform.position, plan.Gate);
            if (!newNeighbor && (fromGate < NeighborMinFromGate || fromGate > NeighborMaxFromGate))
            {
                neighbor.transform.SetPositionAndRotation(plan.Neighbor, plan.NeighborFacing);
                movedNeighbor = true;
            }
            ConfigureNeighbor(neighbor);
            if (!ApplyCharacter(neighbor, BacBanNguyenLieu, NpcState.Idle, out _, "XanhCham"))
                return HouseFail("Bac hang xom");
            report.Add("Bac Sau hang xom (bac_hang_xom), ao xanh cham: " +
                       (newNeighbor ? "dat moi trong san " + Format(plan.Neighbor)
                        : movedNeighbor ? "dua ra xa cong (khoi vuong cho chuyen map) " + Format(plan.Neighbor)
                        : "giu vi tri cu (trong san, cach cong " + fromGate.ToString("0.0") + " m)"));

            // Hai be da chuyen sang map 03 (menu 25): xoa ban cu trong san nha ba neu con
            var removed = new[] { KidAObject, KidBObject, KidRouteObject }
                .Select(n => root.transform.Find(n)).Where(x => x != null).ToList();
            foreach (var old in removed)
                Object.DestroyImmediate(old.gameObject);
            if (removed.Count > 0)
                report.Add("Xoa hai be khoi san nha ba (da chuyen sang 03_ResidentialArea, menu 25)");

            PrefabUtility.SaveAsPrefabAsset(root, HouseGroupPrefabPath);
            report.AddRange(plan.Notes);
            return "Prefab " + HouseGroupPrefabPath + ":\n- " + string.Join("\n- ", report);
        }
        finally
        {
            if (exists)
                PrefabUtility.UnloadPrefabContents(root);
            else
                Object.DestroyImmediate(root);
        }
    }

    private static string HouseFail(string who)
    {
        EditorUtility.DisplayDialog("NPC", "KHONG gan duoc model " + who + " (xem Console)", "OK");
        return null;
    }

    /// <summary>Lay NPC con theo ten; chua co thi tao o vi tri cho truoc. Co roi thi giu nguyen vi tri.</summary>
    private static NPCController MapNpc(Transform root, string objectName, Vector3 position, Quaternion facing,
        float radius, out bool created)
    {
        var t = root.Find(objectName);
        created = t == null;
        if (created)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(root, false);
            go.AddComponent<CapsuleCollider>().radius = radius;
            go.AddComponent<NPCController>();
            go.transform.SetPositionAndRotation(position, facing);
            t = go.transform;
        }
        return t.GetComponent<NPCController>();
    }

    private static Transform MapPoint(Transform route, string pointName, Vector3 position)
    {
        var t = route.Find(pointName);
        if (t == null)
        {
            t = new GameObject(pointName).transform;
            t.SetParent(route, false);
            t.position = position;
        }
        return t;
    }

    // ------------------------------------------------------------------ thoai

    /// <summary>
    /// Thoai cua Ba: NPC chon bo dau tien khop, nen viec gap (duoi chuot) dung truoc,
    /// roi viec dang lam theo thu tu cot truyen (don nha -> goi banh), cuoi cung la loi khen khi xong.
    /// Khong dung lua chon cong Niem Tin o day: noi lai nhieu lan se cong mai.
    /// </summary>
    private static void ConfigureStoryGrandma(NPCController npc)
    {
        const string name = "Bà";
        npc.Configure("ba", name, NpcState.Idle, Color.white);
        npc.SetInteraction(3f);
        npc.SetTalkable(true);
        npc.StayAtNight = true; // Ba o ngay nha minh: toi van o lai, khong "ve nha"
        npc.ClearDialogues();

        npc.AddDialogue(new NpcDialogue
        {
            questId = "duoi_chuot",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Ối giời, lũ chuột lại mò vào bếp rồi {ten} ơi!"),
                (name, "Con đuổi chúng đi giúp bà, kẻo chúng gặm hết đồ ăn ngày Tết.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "don_mai_nha",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "{ten} về rồi đấy à! Đường xa có mệt không con?"),
                (name, "Sắp Tết rồi mà nhà cửa còn bừa bộn quá."),
                (name, "Con tìm giúp bà cái chổi với cái khăn lau, rồi mang thùng đồ cũ ra ngoài nhé.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "noi_banh",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Năm nào bà cũng gói bánh chưng, năm nay có con phụ thì vui rồi."),
                (name, "Con ra bếp lấy chiếu cuộn, đem trải ngoài sân này cho bà."),
                (name, "Tìm thêm lạt tre với lá dong nữa. Đủ đồ rồi thì gói năm cái bánh nhé.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "noi_banh",
            condition = NpcQuestCondition.Completed,
            lines = Lines(
                (name, "Bánh con gói vuông vức quá, giống hệt mẹ con ngày xưa."),
                (name, "Tối nay bà cháu mình ngồi canh nồi bánh nhé.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "don_mai_nha",
            condition = NpcQuestCondition.Completed,
            lines = Lines((name, "Nhà cửa sạch sẽ thế này, ông bà tổ tiên về ăn Tết cũng vui lòng.")),
        });

        npc.SetDefaultLines(
            new GuideLine(name, "Có con về, Tết năm nay nhà mình vui hẳn."),
            new GuideLine(name, "Ra chợ thì nhớ mua cành đào về chưng nhà nhé con."));
        MarkDirty(npc);
    }

    /// <summary>Bac hang xom: hoi tham, mach meo theo viec Player dang lam o nha ba.</summary>
    private static void ConfigureNeighbor(NPCController npc)
    {
        const string name = "Bác Sáu hàng xóm";
        npc.Configure("bac_hang_xom", name, NpcState.Idle, Color.white);
        npc.SetInteraction(3f);
        npc.SetTalkable(true);
        npc.ClearDialogues();

        npc.AddDialogue(new NpcDialogue
        {
            questId = "duoi_chuot",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Chuột năm nay nhiều lắm, nhà bác cũng bị mấy hôm rồi."),
                (name, "Cứ cầm chổi mà đuổi, chúng sợ lắm, chạy biến ngay.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "don_mai_nha",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Ơ, cháu nhà bà về rồi đấy à! Mấy hôm nay bà cứ ra ngõ ngóng mãi."),
                (name, "Phụ bà dọn nhà đi cháu, bà già rồi, leo trèo không nổi đâu.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "noi_banh",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Gói bánh với bà đấy à? Bác mách cho một mẹo:"),
                (name, "Xếp lá dong mặt xanh ra ngoài, buộc lạt cho chặt tay thì bánh mới vuông.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "noi_banh",
            condition = NpcQuestCondition.Completed,
            lines = Lines(
                (name, "Tối nay nhà bác cũng nấu bánh chưng."),
                (name, "Lúc canh nồi bánh thì sang bên này ngồi uống chén trà cho vui nhé.")),
        });

        npc.SetDefaultLines(
            new GuideLine(name, "Năm nay cháu về ăn Tết, bà vui lắm đấy."),
            new GuideLine(name, "Tết nhất đến nơi rồi, ngõ mình nhà nào cũng tất bật."));
        MarkDirty(npc);
    }

    /// <summary>Be trong xom (map 03): chay choi, noi vai cau ngan. Khong phu thuoc quest.</summary>
    private static void ConfigureKid(NPCController npc, string id, string name, params (string speaker, string text)[] lines)
    {
        npc.Configure(id, name, NpcState.Patrol, Color.white);
        npc.SetInteraction(2f);
        npc.SetTalkable(true);
        npc.ClearDialogues();
        npc.SetDefaultLines(lines.Select(l => new GuideLine(l.speaker, l.text)).ToArray());
        MarkDirty(npc);
    }
}
