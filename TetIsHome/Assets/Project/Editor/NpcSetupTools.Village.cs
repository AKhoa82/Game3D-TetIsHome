using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 25. NPC trong xom - map 03_ResidentialArea: Be Na va Be Bi choi o san dinh,
/// Bac Sau dung gan san de nhan lai qua dua hau. Moi NPC cua map nam trong prefab nhom
/// Prefabs/NPC/Maps/NPCs_03_ResidentialArea.prefab, scene chi them dung mot object.
/// Chay lai menu: cap nhat thoai + model, GIU diem chay (KidRoute/Point A, B) da chinh trong prefab.
/// </summary>
public static partial class NpcSetupTools
{
    private const string VillageScenePath = "Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity";
    private const string VillageGroupName = "NPCs_03_ResidentialArea";
    private const string VillageGroupPrefabPath = MapPrefabFolder + "/" + VillageGroupName + ".prefab";

    // San dinh lat gach (CourtyardBrick_*): o trong, rong; uu tien goc gan loi tu nha ba sang
    private const string VillageCourtyardPrefix = "CourtyardBrick_";
    private const string VillageArrivalSpawn = "Spawn_From_House";
    private const float KidRunHalf = 3f;
    private static readonly Vector3 VillageNeighborPosition = new Vector3(20f, 0f, 12f);

    [MenuItem(MenuRoot + "25. Place Village Kids (03_ResidentialArea)", priority = 24)]
    public static void PlaceVillageKidsMenu()
    {
        if (BlockedByPlayMode())
            return;
        if (!BeDiCho.Exists)
        {
            EditorUtility.DisplayDialog("NPC", "Chua co model be: " + BeDiCho.ModelPath, "OK");
            return;
        }
        if (!BacBanNguyenLieu.Exists)
        {
            EditorUtility.DisplayDialog("NPC", "Chua co model Bac Sau: " + BacBanNguyenLieu.ModelPath, "OK");
            return;
        }
        if (!OpenSceneAt(VillageScenePath, out Scene scene))
            return;

        var notes = new List<string>();
        PlanKidRun(scene, notes, out Vector3 a, out Vector3 b);
        string text = BuildVillageGroupPrefab(a, b, notes);
        if (text == null)
            return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VillageGroupPrefabPath);
        var instance = scene.GetRootGameObjects()
            .FirstOrDefault(go => PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab);
        if (instance == null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Dat NPC khu xom");
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            text += "\n- Them " + VillageGroupName + " vao scene (object duy nhat cua NPC trong 03_ResidentialArea)";
        }
        else
        {
            text += "\n- Scene da co " + VillageGroupName + ": chi cap nhat prefab";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "25. Place Village Kids (03_ResidentialArea)", true)]
    private static bool CanPlaceVillageKids() => CanEditScene();

    /// <summary>
    /// Duong chay ngang tren san gach: thu cac diem tren luoi san, gan loi tu nha ba sang truoc;
    /// hai dau trong va giua duong khong vuong (ban tra, cot den...).
    /// </summary>
    private static void PlanKidRun(Scene scene, List<string> notes, out Vector3 a, out Vector3 b)
    {
        var bricks = AllTransforms(scene).Where(t => t.name.StartsWith(VillageCourtyardPrefix)).Select(t => t.position).ToList();
        var arrival = FindInScene(scene, VillageArrivalSpawn);
        Vector3 from = arrival != null ? arrival.position : FindInScene(scene, "PlayerRoot")?.position ?? Vector3.zero;

        if (bricks.Count == 0)
        {
            a = GroundAt(from + new Vector3(3f, 0f, 4f));
            b = GroundAt(from + new Vector3(-3f, 0f, 4f));
            notes.Add("Khong thay san gach (" + VillageCourtyardPrefix + "*) -> dat tam truoc " + VillageArrivalSpawn + ", nho chinh trong prefab");
            return;
        }

        float minX = bricks.Min(p => p.x) + KidRunHalf + 1f, maxX = bricks.Max(p => p.x) - KidRunHalf - 1f;
        float minZ = bricks.Min(p => p.z) + 1.5f, maxZ = bricks.Max(p => p.z) - 1.5f;
        var candidates = new List<Vector3>();
        for (float x = minX; x <= maxX; x += 2f)
            for (float z = minZ; z <= maxZ; z += 2f)
                candidates.Add(new Vector3(x, from.y, z));

        foreach (var mid in candidates.OrderBy(c => FlatDistance(c, from)))
        {
            foreach (var axis in new[] { Vector3.right, Vector3.forward })
            {
                Vector3 pa = GroundAt(mid + axis * KidRunHalf);
                Vector3 pb = GroundAt(mid - axis * KidRunHalf);
                if (!HouseSpotClear(pa, 0.3f) || !HouseSpotClear(pb, 0.3f) || !HouseSpotClear(GroundAt(mid), 0.3f) ||
                    !HousePathClear(pa, pb))
                    continue;
                a = pa;
                b = pb;
                return;
            }
        }

        Vector3 c0 = new Vector3((minX + maxX) * 0.5f, from.y, (minZ + maxZ) * 0.5f);
        a = GroundAt(c0 + Vector3.right * KidRunHalf);
        b = GroundAt(c0 - Vector3.right * KidRunHalf);
        notes.Add("San dinh: khong tim duoc duong chay trong -> dat tam giua san, nho chinh KidRoute trong prefab");
    }

    private static string BuildVillageGroupPrefab(Vector3 runA, Vector3 runB, List<string> notes)
    {
        Directory.CreateDirectory(MapPrefabFolder);
        var report = new List<string>();

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(VillageGroupPrefabPath) != null;
        var root = exists ? PrefabUtility.LoadPrefabContents(VillageGroupPrefabPath) : new GameObject(VillageGroupName);
        try
        {
            var route = root.transform.Find(KidRouteObject);
            bool newRoute = route == null;
            if (newRoute)
            {
                route = new GameObject(KidRouteObject).transform;
                route.SetParent(root.transform, false);
            }
            var pointA = MapPoint(route, "Point A", runA);
            var pointB = MapPoint(route, "Point B", runB);

            Vector3 run = pointB.position - pointA.position;
            run.y = 0f;
            var runFacing = Quaternion.LookRotation(run.sqrMagnitude > 0.01f ? run.normalized : Vector3.forward);

            var kidA = MapNpc(root.transform, KidAObject, pointA.position, runFacing, 0.22f, out _);
            ConfigureKid(kidA, "be_na", "Bé Na",
                ("Bé Na", "{ten} ơi, chơi đuổi bắt với bọn em không?"),
                ("Bé Na", "Tết này em được mặc áo mới đó, đẹp không?"));
            if (!ApplyCharacter(kidA, BeDiCho, NpcState.Patrol, out float clipSpeed, "XanhLa"))
                return VillageFail("Be Na");
            // Be chay choi: nhanh hon di bo binh thuong mot chut, dung ngan o moi dau
            float speed = (clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.0f) * 1.25f;
            kidA.SetPatrol(new List<Transform> { pointA, pointB }, speed, 1.2f);
            kidA.SetAnimationSpeed(1.2f);
            MarkDirty(kidA);

            var kidB = MapNpc(root.transform, KidBObject, pointA.position + runFacing * KidFollowBehind, runFacing, 0.22f, out _);
            ConfigureKid(kidB, "be_bi", "Bé Bi",
                ("Bé Bi", "Chị Na ơi chờ em với!"),
                ("Bé Bi", "Tối nay đầu ngõ treo đèn lồng, đẹp lắm đó!"));
            if (!ApplyCharacter(kidB, BeDiCho, NpcState.Patrol, out _, "Hong"))
                return VillageFail("Be Bi");
            kidB.SetPatrol(new List<Transform>(), speed, 0f);
            kidB.SetFollow(kidA, KidFollowBehind, null);
            MarkDirty(kidB);

            report.Add("Be Na (be_na, ao xanh la) chay qua lai " + Format(pointA.position) + " <-> " + Format(pointB.position) +
                       (newRoute ? " tren san dinh" : " (giu diem cu)") + "; Be Bi (be_bi, ao hong) duoi theo");

            var neighbor = MapNpc(root.transform, HouseNeighborObject, GroundAt(VillageNeighborPosition),
                Quaternion.Euler(0f, -90f, 0f), 0.3f, out bool newNeighbor);
            ConfigureNeighbor(neighbor);
            if (!ApplyCharacter(neighbor, BacBanNguyenLieu, NpcState.Idle, out _, "XanhCham"))
                return VillageFail("Bac Sau hang xom");
            report.Add("Bac Sau hang xom (bac_hang_xom): " +
                       (newNeighbor ? "dat moi " + Format(neighbor.transform.position) : "giu vi tri cu"));

            PrefabUtility.SaveAsPrefabAsset(root, VillageGroupPrefabPath);
            report.AddRange(notes);
            return "Prefab " + VillageGroupPrefabPath + ":\n- " + string.Join("\n- ", report);
        }
        finally
        {
            if (exists)
                PrefabUtility.UnloadPrefabContents(root);
            else
                Object.DestroyImmediate(root);
        }
    }

    private static string VillageFail(string who)
    {
        EditorUtility.DisplayDialog("NPC", "KHONG gan duoc model " + who + " (xem Console)", "OK");
        return null;
    }
}
