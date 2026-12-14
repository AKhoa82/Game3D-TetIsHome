using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 27. Nguoi ban cu (Tung) dung canh cay da co thu o san dinh - map 03_ResidentialArea (scene cua Khoa).
/// Giong menu 25: chi sua prefab nhom NPCs_03_ResidentialArea cua Linh, scene khong doi
/// (scene da co instance cua prefab nhom). Chay lai: giu vi tri da chinh tay trong prefab, cap nhat model + thong so.
/// Thoai + luc xuat hien nam trong StoryDialogues / OldFriendPresence (code), khong luu trong prefab.
/// </summary>
public static partial class NpcSetupTools
{
    private const string FriendObject = "NPC - Tung ban cu";
    private const string BanyanTreeName = "AncientBanyanTree";

    [MenuItem(MenuRoot + "27. Place Old Friend Tung (03_ResidentialArea)", priority = 27)]
    public static void PlaceOldFriendMenu()
    {
        if (BlockedByPlayMode())
            return;
        string text = PlaceOldFriend();
        if (text != null)
            EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "27. Place Old Friend Tung (03_ResidentialArea)", true)]
    private static bool CanPlaceOldFriend() => CanEditScene();

    /// <summary>Goi tu batchmode: -executeMethod NpcSetupTools.PlaceOldFriendBatch</summary>
    public static void PlaceOldFriendBatch()
    {
        string text = PlaceOldFriend();
        Debug.Log(text != null ? "[NPC] " + text : "[NPC] Dat Tung THAT BAI");
        EditorApplication.Exit(text != null ? 0 : 1);
    }

    private static string PlaceOldFriend()
    {
        if (!AnhDiCho.Exists)
        {
            Debug.LogError("[NPC] Chua co model " + AnhDiCho.ModelPath);
            return null;
        }
        if (!OpenSceneAt(VillageScenePath, out Scene scene))
            return null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VillageGroupPrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[NPC] Chua co " + VillageGroupPrefabPath + " - chay menu 25 truoc");
            return null;
        }

        var notes = new List<string>();
        PlanFriendSpot(scene, notes, out Vector3 spot, out Quaternion facing);

        var root = PrefabUtility.LoadPrefabContents(VillageGroupPrefabPath);
        try
        {
            var npc = MapNpc(root.transform, FriendObject, spot, facing, 0.3f, out bool created);
            npc.Configure(StoryDialogues.FriendId, StoryDialogues.FriendName, NpcState.Idle, Color.white);
            npc.SetInteraction(3f);
            npc.SetTalkable(true);
            npc.ClearDialogues();
            npc.SetDefaultLines(new GuideLine(StoryDialogues.FriendName, "Mày cứ đi đi, tao đứng đây một lát."));
            npc.StayAtNight = true; // dem giao thua van dung o san dinh (OldFriendPresence quyet dinh luc nao xuat hien)
            if (!ApplyCharacter(npc, AnhDiCho, NpcState.Idle, out _, "XanhLa"))
            {
                Debug.LogError("[NPC] Khong gan duoc model cho Tung");
                return null;
            }
            MarkDirty(npc);
            PrefabUtility.SaveAsPrefabAsset(root, VillageGroupPrefabPath);
            notes.Insert(0, "Tung (ban_cu, ao caro xanh la) " + (created ? "dat tai " : "giu vi tri cu ") +
                            Format(npc.transform.position) + " canh " + BanyanTreeName);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        bool inScene = scene.GetRootGameObjects().Any(go => PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab);
        notes.Add(inScene ? "Scene 03 da co " + VillageGroupName + ": khong sua scene" : "CANH BAO: scene 03 chua co " + VillageGroupName + " (chay menu 25)");
        return "Prefab " + VillageGroupPrefabPath + ":\n- " + string.Join("\n- ", notes);
    }

    /// <summary>
    /// Diem trong tren vong quanh goc cay da, phia gan loi tu nha ba sang (nguoi choi thay ngay khi vao san dinh),
    /// quay mat ra phia nguoi choi di toi.
    /// </summary>
    private static void PlanFriendSpot(Scene scene, List<string> notes, out Vector3 spot, out Quaternion facing)
    {
        var tree = FindInScene(scene, BanyanTreeName);
        var arrival = FindInScene(scene, VillageArrivalSpawn);
        Vector3 from = arrival != null ? arrival.position : Vector3.zero;
        if (tree == null)
        {
            spot = GroundAt(from + new Vector3(0f, 0f, 6f));
            facing = Quaternion.LookRotation(Flat(from - spot).normalized);
            notes.Add("Khong thay " + BanyanTreeName + " -> dat tam truoc " + VillageArrivalSpawn + ", nho chinh trong prefab");
            return;
        }

        var renderers = tree.GetComponentsInChildren<Renderer>();
        Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(tree.position, Vector3.one * 4f);
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        Vector3 center = new Vector3(tree.position.x, b.min.y, tree.position.z);
        // Than cay: lay khoang 1/4 tan lam ban kinh goc, dung ngoai goc 1.5-4 m
        float trunk = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.25f, 0.8f, 3f);

        var best = Vector3.zero;
        float bestScore = float.MaxValue;
        for (float ring = trunk + 1.5f; ring <= trunk + 4f; ring += 0.5f)
        {
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                Vector3 p = GroundAt(center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring);
                if (!HouseSpotClear(p, 0.35f)) continue;
                float score = FlatDistance(p, from) + ring * 0.5f;
                if (score < bestScore) { bestScore = score; best = p; }
            }
        }

        if (bestScore == float.MaxValue)
        {
            best = GroundAt(center + Flat(from - center).normalized * (trunk + 2f));
            notes.Add("Quanh goc cay da khong co cho trong -> dat tam, nho chinh trong prefab");
        }
        spot = best;
        Vector3 look = Flat(from - best);
        facing = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look.normalized : Vector3.forward);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
