using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 24. Ba (nhan vat chinh cua cot truyen) o nha ba - map 02_House (scene cua Trang).
/// De it dung scene cua ban khac: moi NPC cua map nam trong MOT prefab nhom
/// (Prefabs/NPC/Maps/NPCs_02_House.prefab); scene chi them dung mot object la ban sao prefab do.
/// Chinh vi tri / thoai cua Ba thi mo prefab (Prefab Mode), khong keo trong scene.
/// Chay lai menu: cap nhat thoai + model, GIU vi tri Ba da chinh trong prefab.
/// </summary>
public static partial class NpcSetupTools
{
    private const string HouseScenePath = "Assets/Project/Scenes/02_House/02_House.unity";
    private const string MapPrefabFolder = PrefabFolder + "/Maps";
    private const string HouseGroupName = "NPCs_02_House";
    private const string HouseGroupPrefabPath = MapPrefabFolder + "/" + HouseGroupName + ".prefab";
    private const string HouseGrandmaObject = "NPC - Ba";

    // Ba dung canh chieu ngoai san (noi gói banh), lui ve phia Player vua vao nha
    private const string HouseGrandmaAnchor = "MatPlacementSpot_Courtyard";
    private const float HouseGrandmaOffset = 1.8f;

    [MenuItem(MenuRoot + "24. Place Grandma In House (02_House)", priority = 23)]
    public static void PlaceGrandmaInHouseMenu()
    {
        if (BlockedByPlayMode())
            return;

        if (!BaNha.Exists)
        {
            EditorUtility.DisplayDialog("NPC", "Chua co model Ba (ao ba ba): " + BaNha.ModelPath, "OK");
            return;
        }

        if (!OpenSceneAt(HouseScenePath, out Scene scene))
            return;

        // Vi tri mac dinh tinh trong scene that (can va cham mat dat cua map)
        string where = DefaultHouseGrandmaPose(scene, out Vector3 spot, out Quaternion facing);

        string text = BuildHouseGroupPrefab(spot, facing, out bool movedGrandma);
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

        text += movedGrandma ? "\n- Ba dat moi: " + where : "\n- Giu vi tri Ba da chinh trong prefab";
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "24. Place Grandma In House (02_House)", true)]
    private static bool CanPlaceGrandmaInHouse() => CanEditScene();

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

    /// <summary>Canh chieu ngoai san, lui HouseGrandmaOffset m ve phia Player xuat hien, quay mat ve Player.</summary>
    private static string DefaultHouseGrandmaPose(Scene scene, out Vector3 spot, out Quaternion facing)
    {
        var anchor = FindInScene(scene, HouseGrandmaAnchor);
        var player = FindInScene(scene, "PlayerRoot");
        Vector3 center = anchor != null ? anchor.position : (player != null ? player.position : Vector3.zero);

        Vector3 dir = player != null ? player.position - center : Vector3.forward;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;

        spot = GroundAt(center + dir * HouseGrandmaOffset);
        facing = Quaternion.LookRotation(dir);
        return Format(spot) + (anchor != null ? " (canh " + HouseGrandmaAnchor + ")" : " (khong thay " + HouseGrandmaAnchor + ")");
    }

    /// <summary>Tao / cap nhat prefab nhom. Tra ve null neu loi.</summary>
    private static string BuildHouseGroupPrefab(Vector3 spot, Quaternion facing, out bool movedGrandma)
    {
        movedGrandma = false;
        Directory.CreateDirectory(MapPrefabFolder);

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(HouseGroupPrefabPath) != null;
        var root = exists ? PrefabUtility.LoadPrefabContents(HouseGroupPrefabPath) : new GameObject(HouseGroupName);
        try
        {
            var grandma = root.transform.Find(HouseGrandmaObject);
            if (grandma == null)
            {
                var go = new GameObject(HouseGrandmaObject);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<CapsuleCollider>().radius = 0.3f;
                go.AddComponent<NPCController>();
                grandma = go.transform;
                // Nhom dat o goc toa do scene nen vi tri trong prefab = vi tri that trong map
                grandma.SetPositionAndRotation(spot, facing);
                movedGrandma = true;
            }

            var npc = grandma.GetComponent<NPCController>();
            ConfigureStoryGrandma(npc);
            if (!ApplyCharacter(npc, BaNha, NpcState.Idle))
            {
                EditorUtility.DisplayDialog("NPC", "KHONG gan duoc model Ba (xem Console)", "OK");
                return null;
            }

            PrefabUtility.SaveAsPrefabAsset(root, HouseGroupPrefabPath);
            bool talking = AssetDatabase.LoadAssetAtPath<GameObject>(BaNha.AnimFolder + "/BaNha@Talking.fbx") != null;
            return "Prefab " + HouseGroupPrefabPath + ":\n- Ba (id 'ba'): thoai theo quest don_mai_nha / noi_banh / duoi_chuot" +
                   (talking ? "" : "\n- CHUA co Ba@Talking.fbx: Ba dung yen khi noi chuyen");
        }
        finally
        {
            if (exists)
                PrefabUtility.UnloadPrefabContents(root);
            else
                Object.DestroyImmediate(root);
        }
    }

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
}
