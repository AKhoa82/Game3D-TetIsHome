using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Rai san do cho 3 ket thuc trong 07_Ending (duoi Ending_A / Ending_B / Ending_C), theo 3 anh minh hoa:
/// camera cao phia truoc san, dinh ben phai, cay da phia sau, 5 quay hang vien san, cay mai chau to truoc ben trai.
///   A - Tet tron ven: mai no, 5 quay co nguoi ban, 2 mam co dong nguoi, ba li xi cho chau, tre em choi, 3 day den long, phao hoa.
///   B - Tet binh yen: mai no, quay hang it nguoi (quay phai hu), 1 mam com gia dinh 7 nguoi, 1 day den long.
///   C - Tet vang: mai tro canh, canh gay, quay bo hoang nghieng, ghe lat ban do, nhan vat dung mot minh canh cay mai.
/// Do tool tao co ten bat dau "[Auto]"; chay lai menu chi xoa / tao lai cac do do, do Linh tu dat duoc giu.
/// Menu: Tools > TetIsHome > Ending > Rai do san cho 3 ket thuc.
/// </summary>
public static class EndingDressingTool
{
    private const string EndingPath = "Assets/Project/Scenes/07_Ending/07_Ending.unity";
    private const string AutoPrefix = "[Auto] ";
    private const string FireworkMaterialPath = "Assets/Project/Prefabs/Ending/PhaoHoa_Mat.mat";

    private const string MaiPrefab = "Assets/Project/Prefabs/Market/Landmarks/YellowMaiTree/PottedYellowMaiTree.prefab";
    private const string KumquatPrefab = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/Kumquat.prefab";
    private const string ChrysanthemumPrefab = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/Chrysanthemum.prefab";
    private const string CalligraphyPrefab = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/CalligraphyStall.prefab";
    private const string FlowerStallPrefab = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/FlowerMarketStall.prefab";
    private const string DiningSetPrefab = "Assets/Project/Prefabs/Environment/RoundWoodDiningSet.prefab";
    private const string SmallTablePrefab = "Assets/FantasyEnvironments/Environments/Town/Prefabs/Furniture_table_small.prefab";
    private const string ChairPrefab = "Assets/FantasyEnvironments/Environments/Town/Prefabs/Furniture_chair1.prefab";
    private const string BanhChungPrefab = "Assets/Project/Prefabs/Environment/BanhChung_Finished.prefab";
    private const string PorkPotPrefab = "Assets/Project/Prefabs/Environment/Pot_PorkBelly.prefab";
    private const string BranchPrefab = "Assets/Project/Prefabs/QuestItems/Pickup_CanhLoc.prefab";
    private const string PlayerPrefab = "Assets/Project/Prefabs/Player/PlayerCharacter.prefab";
    private const string TetStallPrefab = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/TetStall.prefab";
    private const string FruitStallPrefab = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/FruitMarket.prefab";
    private const string UmbrellaStallPrefab = "Assets/Project/Prefabs/Market/Landmarks/TetMarketAssets/UmbrellaStall.prefab";

    private const string LanternDir = "Assets/Project/Art/Environment/ResidentialArea/Models/ResidentialExpansion/";
    private static readonly string[] LanternStringModels =
    {
        LanternDir + "Meshy_AI_Crimson_Lantern_Glow_20261030_texture_fbx/Meshy_AI_Crimson_Lantern_Glow_20261030_texture.fbx",
        LanternDir + "Meshy_AI_Lanterns_in_the_Night_20261030_texture_fbx/Meshy_AI_Lanterns_in_the_Night_20261030_texture.fbx",
        LanternDir + "Meshy_AI_Lantern_Festival_Garland_20261030_texture_fbx/Meshy_AI_Lantern_Festival_Garland_20261030_texture.fbx",
    };

    private static Scene scene;
    private static StringBuilder log;
    private static List<string> missing;

    [MenuItem("Tools/TetIsHome/Ending/Rai do san cho 3 ket thuc", priority = 42)]
    public static void Dress()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Ending] Thoat Play roi chay lai menu nay.");
            return;
        }

        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        scene = SceneManager.GetSceneByPath(EndingPath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened)
            scene = EditorSceneManager.OpenScene(EndingPath, OpenSceneMode.Additive);

        log = new StringBuilder("[Ending] Rai do cho 3 ket thuc:");
        missing = new List<string>();
        try
        {
            if (!scene.GetRootGameObjects().Any(r => r.name == "SanDinh"))
            {
                Debug.LogError("[Ending] 07_Ending chua co SanDinh. Chay menu 'Tao prefab San dinh tu map 3' truoc.");
                return;
            }

            var front = SetupLayout();
            log.Append("\n  Giua san dinh: ").Append(front.ToString("F1")).Append(", huong ve dinh ")
                .Append((Frame * Vector3.forward).ToString("F2")).Append(", gian x").Append(Spread.ToString("F1"));

            var stageA = Stage(EndingType.A);
            var stageB = Stage(EndingType.B);
            var stageC = Stage(EndingType.C);

            // Do 3 nhom chong len nhau o cung cho: bat tung nhom khi rai de tranh va vao nhom khac
            foreach (var s in new[] { stageA, stageB, stageC })
            {
                ClearAuto(s);
                s.gameObject.SetActive(false);
            }

            Run(stageA, () => DressA(stageA, front));
            Run(stageB, () => DressB(stageB, front));
            Run(stageC, () => DressC(stageC, front));

            // De ca 3 tat trong scene (EndingSequence bat dung nhom khi chieu), A bat de xem trong Editor
            stageA.gameObject.SetActive(true);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (missing.Count > 0)
                log.Append("\n  Thieu (bo qua): ").Append(string.Join(", ", missing.Distinct()));
            log.Append("\n  Da luu ").Append(EndingPath).Append(". Do tu dat (khong co '[Auto]') duoc giu nguyen.");
            Debug.Log(log.ToString());
        }
        finally
        {
            if (opened && scene.IsValid())
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    [MenuItem("Tools/TetIsHome/Ending/Dat lai camera nhin vao cay mai", priority = 43)]
    public static void AimCamera()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Ending] Thoat Play roi chay lai menu nay.");
            return;
        }

        scene = SceneManager.GetSceneByPath(EndingPath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened)
            scene = EditorSceneManager.OpenScene(EndingPath, OpenSceneMode.Additive);
        try
        {
            var front = SetupLayout();
            var camera = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<Camera>(true)).FirstOrDefault(c => c != null);
            if (camera == null)
            {
                Debug.LogError("[Ending] 07_Ending khong co Camera");
                return;
            }

            // Nhu anh minh hoa: nhin tu tren cao phia truoc san, thay ca san + dinh + cay da
            camera.transform.position = At(1f, -28f) + Vector3.up * 13f;
            camera.transform.LookAt(At(1f, 8f));
            camera.fieldOfView = 55f;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Ending] Camera dat tai " + camera.transform.position.ToString("F1") + ", nhin vao cay mai truoc dinh");
        }
        finally
        {
            if (opened && scene.IsValid())
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void Run(Transform stage, System.Action dress)
    {
        stage.gameObject.SetActive(true);
        Physics.SyncTransforms();
        int before = stage.childCount;
        dress();
        log.Append("\n  ").Append(stage.name).Append(": ").Append(stage.childCount - before).Append(" do vat / nhan vat");
        stage.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ 3 ket thuc (theo 3 anh minh hoa)
    // Toa do (x, z) theo khung nhin cua camera: x sang phai, z ra xa camera; goc = giua san dinh.
    // Dinh o ben phai (~x 12), cay da giua phia sau, quay hang vien ben trai va phia sau, cay mai chau to truoc ben trai.

    private static readonly Vector2 MaiSpot = new Vector2(-7f, -7f);
    private static readonly Vector2 StallLeftFront = new Vector2(-16f, -7f);
    private static readonly Vector2 StallLeftBack = new Vector2(-15f, 0f);
    private static readonly Vector2 StallBackLeft = new Vector2(-6f, 2f);
    private static readonly Vector2 StallBackRight = new Vector2(1f, 3f);
    private static readonly Vector2 StallRightFront = new Vector2(13f, -6f);

    private static Quaternion FaceRight() => Frame * Quaternion.LookRotation(Vector3.right);
    private static Quaternion FaceLeftCamera() => Frame * Quaternion.LookRotation(new Vector3(-1f, 0f, -0.6f));
    private static Vector3 At(Vector2 p) => At(p.x, p.y);

    /// <summary>
    /// 5 quay mai la vien san (dung bang EndingStallBuilder, hoac model Meshy neu da co).
    /// states: tinh trang tung quay (hoa, banh chung, dua hau, ong do, do an); vendors: co nguoi ban ben trong.
    /// </summary>
    private static void PlaceStalls(Transform stage, StallState[] states, bool[] vendors, float tilt)
    {
        var defs = new (string label, StallGoods goods, Vector2 spot, Quaternion rot, string vendor)[]
        {
            ("Quay hoa", StallGoods.Flowers, StallLeftFront, FaceRight(), "CoBanHoa"),
            ("Quay banh chung", StallGoods.BanhChung, StallLeftBack, FaceRight(), "BacBanNguyenLieu"),
            ("Quay dua hau", StallGoods.Fruit, StallBackLeft, Facing(), "AnhBanDuaHau"),
            ("Quay ong do", StallGoods.Calligraphy, StallBackRight, Facing(), "DanOngTrungNien"),
            ("Quay do an", StallGoods.Food, StallRightFront, FaceLeftCamera(), "CoBanNhang"),
        };

        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            var state = states[i];
            float lean = state == StallState.Damaged || state == StallState.Closed ? tilt * (i % 2 == 0 ? 1f : -0.7f) : 0f;
            var stall = PlaceStall(stage, d.label, d.goods, state, At(d.spot), d.rot * Quaternion.Euler(0f, 0f, lean), 100 + i);
            if (stall != null && vendors[i])
                PlaceVendor(stage, stall, d.vendor);
        }
    }

    private static GameObject PlaceStall(Transform stage, string label, StallGoods goods, StallState state, Vector3 desired,
        Quaternion rotation, int seed)
    {
        if (!FindSpot(desired, EndingStallBuilder.FootprintRadius, 4f, out var spot, out float groundY))
        {
            missing.Add(label + " (khong con cho trong)");
            return null;
        }

        var stall = EndingStallBuilder.Build(scene, AutoPrefix + label, goods, state, seed);
        stall.transform.SetParent(stage, true);
        stall.transform.SetPositionAndRotation(new Vector3(spot.x, groundY, spot.z), rotation);
        SitOnGround(stall, groundY);
        Physics.SyncTransforms();
        return stall;
    }

    /// <summary>Nguoi ban dung ben trong quay, sau mat quay, nhin ra ngoai.</summary>
    private static void PlaceVendor(Transform stage, GameObject stall, string prefix)
    {
        var person = NpcSetupTools.CreateStillCharacter(prefix, null, scene);
        if (person == null)
        {
            missing.Add(prefix);
            return;
        }

        var pos = stall.transform.TransformPoint(EndingStallBuilder.VendorLocalPosition);
        // Mat dat ben trong quay: bo qua khoi va cham cua chinh quay (khong thi nguoi ban dung tren noc quay)
        pos.y = GroundHit(pos, out var hit, ignore: stall.transform) ? hit.point.y : stall.transform.position.y;
        person.name = AutoPrefix + person.name;
        person.transform.SetParent(stage, true);
        person.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Flat(stall.transform.forward)));
    }

    private static void DressA(Transform stage, Vector3 origin)
    {
        // Cay mai no vang, chau cuc quanh goc
        var mai = PlaceProp(stage, MaiPrefab, "Cay mai", At(MaiSpot), 1.4f, Facing());
        Vector3 maiPos = mai != null ? mai.transform.position : At(MaiSpot);
        PlaceProp(stage, ChrysanthemumPrefab, "Chau cuc", At(MaiSpot.x - 2.4f, MaiSpot.y - 1.2f), 0.45f, Facing());
        PlaceProp(stage, ChrysanthemumPrefab, "Chau cuc", At(MaiSpot.x + 2.4f, MaiSpot.y - 1.4f), 0.45f, Facing());

        var open = StallState.Open;
        PlaceStalls(stage, new[] { open, open, open, open, open }, new[] { true, true, true, true, true }, 0f);

        // Quat / cuc hai ben bac them dinh
        PlaceProp(stage, KumquatPrefab, "Cay quat", At(8.5f, 3.5f), 0.7f, Facing());
        PlaceProp(stage, KumquatPrefab, "Cay quat", At(8.5f, -1.5f), 0.7f, Facing());

        // Hai mam co dong nguoi
        var t1 = PlaceProp(stage, DiningSetPrefab, "Mam co", At(2f, -3f), 1.9f, Facing());
        if (t1 != null)
        {
            PutOnTop(stage, t1, BanhChungPrefab, "Banh chung", new Vector3(-0.25f, 0f, 0.1f));
            PutOnTop(stage, t1, BanhChungPrefab, "Banh chung", new Vector3(0.2f, 0f, 0.2f));
            PutOnTop(stage, t1, PorkPotPrefab, "Noi thit kho", new Vector3(0f, 0f, -0.3f));
            PlaceAround(stage, t1, new (string, string)[]
                { ("DanOngTrungNien", null), ("ChiDiCho", "Vang"), ("CoGai", null), ("BacBanNguyenLieu", null) }, 1.7f);
        }

        // Mam thu hai: giua mam dau va cho tre em choi (sat dinh khong du cho)
        var t2 = PlaceProp(stage, DiningSetPrefab, "Mam co", At(6.5f, -4.5f), 1.7f, Facing());
        if (t2 != null)
        {
            PutOnTop(stage, t2, BanhChungPrefab, "Banh chung", Vector3.zero);
            PlaceAround(stage, t2, new (string, string)[]
                { ("Ba", null), ("AnhDiCho", null), ("ChiDiCho", "Do") }, 1.7f);
        }

        // Ba li xi cho chau ngay truoc mat (giua phia truoc)
        var kid = PlacePerson(stage, "BeDiCho", "XanhLa", At(1.2f, -11f), At(-0.4f, -11f));
        PlacePerson(stage, "AnhDiCho", null, At(-0.2f, -10.8f), kid != null ? kid.transform.position : At(1.2f, -11f));
        PlacePerson(stage, "BaNha", null, At(-1.3f, -11.2f), kid != null ? kid.transform.position : At(1.2f, -11f));
        PlacePerson(stage, "BeDiCho", "Hong", At(3f, -10.5f), At(0f, -11f));

        // Tre em choi o phia truoc ben phai
        PlacePerson(stage, "BeDiCho", "Do", At(8f, -9f), At(10f, -7f));
        PlacePerson(stage, "BeDiCho", null, At(10f, -7f), At(8f, -9f));

        // Day den long ngang phia sau
        PlaceLanternString(stage, At(-9f, 4.5f), 0);
        PlaceLanternString(stage, At(-2f, 5.5f), 1);
        PlaceLanternString(stage, At(5f, 5f), 2);

        AddFireworks(stage, origin);
    }

    private static void DressB(Transform stage, Vector3 origin)
    {
        var mai = PlaceProp(stage, MaiPrefab, "Cay mai", At(MaiSpot), 1.4f, Facing());
        Vector3 maiPos = mai != null ? mai.transform.position : At(MaiSpot);

        // Van mo cho nhung it nguoi; quay ben phai hu mai
        var plain = StallState.Plain;
        PlaceStalls(stage, new[] { plain, plain, plain, StallState.Closed, StallState.Damaged },
            new[] { true, true, false, false, false }, 6f);

        // Mot mam com gia dinh giua san, chi 1 banh chung
        var table = PlaceProp(stage, DiningSetPrefab, "Mam com gia dinh", At(1f, -4f), 1.9f, Facing());
        if (table != null)
        {
            PutOnTop(stage, table, BanhChungPrefab, "Banh chung", Vector3.zero);
            PlaceAround(stage, table, new (string, string)[]
            {
                ("BaNha", null), ("AnhDiCho", null), ("DanOngTrungNien", null), ("ChiDiCho", "XanhNgoc"),
                ("BeDiCho", "XanhLa"), ("BeDiCho", "Do"), ("CoGai", null)
            }, 1.8f);
        }

        PlaceLanternString(stage, At(-2f, 5.5f), 1);
    }

    private static void DressC(Transform stage, Vector3 origin)
    {
        // Cay mai tro canh (an tan la/hoa), hoi nghieng; canh gay roi quanh goc
        var mai = PlaceProp(stage, MaiPrefab, "Cay mai bi hu", At(MaiSpot), 1.4f, Facing() * Quaternion.Euler(6f, 0f, -5f));
        Vector3 maiPos = mai != null ? mai.transform.position : At(MaiSpot);
        if (mai != null)
            HideBlossoms(mai);

        var rng = new System.Random(14);
        for (int i = 0; i < 5; i++)
        {
            float angle = (float)rng.NextDouble() * 360f;
            float dist = 1.2f + (float)rng.NextDouble() * 1.4f;
            var pos = maiPos + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * dist;
            PlaceProp(stage, BranchPrefab, "Canh mai gay", pos, 0.35f,
                Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Quaternion.Euler(0f, 0f, 90f), strictFree: false);
        }

        // Quay hang bo hoang, nghieng; khong ai ban
        PlaceStalls(stage, new[] { StallState.Closed, StallState.Damaged, StallState.Closed, StallState.Damaged, StallState.Damaged },
            new[] { false, false, false, false, false }, 8f);

        // Ghe lat, ban do giua san
        PlaceProp(stage, ChairPrefab, "Ghe lat", At(1.5f, -4f), 0.8f,
            Frame * Quaternion.Euler(0f, 30f, 0f) * Quaternion.Euler(0f, 0f, 90f));
        PlaceProp(stage, SmallTablePrefab, "Ban do", At(4.5f, -1f), 1f,
            Frame * Quaternion.Euler(0f, -20f, 0f) * Quaternion.Euler(85f, 0f, 0f));
        PlaceProp(stage, ChrysanthemumPrefab, "Chau cuc do", At(MaiSpot.x + 2.6f, MaiSpot.y - 1.2f), 0.6f,
            Quaternion.Euler(0f, -40f, 0f) * Quaternion.Euler(85f, 0f, 0f));

        // Nhan vat chinh dung mot minh canh cay mai
        var player = CreatePlayerStandIn();
        if (player != null)
        {
            player.transform.SetParent(stage, true);
            var spot = maiPos + Frame * new Vector3(2.6f, 0f, -0.8f);
            if (FindSpot(spot, 0.35f, 2f, out var p, out _))
                spot = p;
            else
                spot.y = GroundY(spot);
            player.transform.position = spot;
            player.transform.rotation = Quaternion.LookRotation(Flat(maiPos - spot));
        }
    }

    // ------------------------------------------------------------------ nguoi / den long

    private static GameObject PlacePerson(Transform stage, string prefix, string variant, Vector3 desired, Vector3 lookAt)
    {
        if (!FindSpot(desired, 0.35f, 2.5f, out var spot, out float groundY))
        {
            missing.Add(prefix + " (khong con cho trong)");
            return null;
        }

        var person = NpcSetupTools.CreateStillCharacter(prefix, variant, scene);
        if (person == null)
        {
            missing.Add(prefix);
            return null;
        }

        person.name = AutoPrefix + person.name;
        person.transform.SetParent(stage, true);
        person.transform.position = new Vector3(spot.x, groundY, spot.z);
        person.transform.rotation = Quaternion.LookRotation(Flat(lookAt - spot));
        Physics.SyncTransforms();
        return person;
    }

    /// <summary>Nguoi dung quanh ban, mat huong vao ban.</summary>
    private static void PlaceAround(Transform stage, GameObject table, (string prefix, string variant)[] people, float radius)
    {
        Vector3 c = TryBounds(table, out var b) ? b.center : table.transform.position;
        float r = Mathf.Max(radius, Mathf.Max(b.extents.x, b.extents.z) + 0.45f);
        for (int i = 0; i < people.Length; i++)
        {
            float angle = 360f * i / people.Length + 20f;
            var desired = c + Frame * Quaternion.Euler(0f, angle, 0f) * Vector3.forward * r;
            PlacePerson(stage, people[i].prefix, people[i].variant, desired, c);
        }
    }

    /// <summary>Nguoi dung truoc quay hang (phia quay quay mat), nhin vao quay.</summary>
    private static void PlaceInFront(Transform stage, GameObject stall, string prefix, string variant, float distance)
    {
        if (stall == null)
            return;
        Vector3 c = TryBounds(stall, out var b) ? b.center : stall.transform.position;
        float depth = Mathf.Max(b.extents.x, b.extents.z);
        var dir = Flat(stall.transform.forward);
        PlacePerson(stage, prefix, variant, c + dir * (depth * 0.6f + distance), c);
    }

    private static GameObject FindChild(Transform stage, string label)
    {
        var t = stage.Cast<Transform>().FirstOrDefault(c => c.name == AutoPrefix + label);
        return t != null ? t.gameObject : null;
    }

    /// <summary>Day den long (model Meshy cua cho). Giu goc xoay goc cua FBX (-90 do X), cao ~3.6 m, rong toi da 6.6 m.</summary>
    private static void PlaceLanternString(Transform stage, Vector3 desired, int modelIndex)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(LanternStringModels[modelIndex % LanternStringModels.Length]);
        if (model == null)
        {
            missing.Add("day den long");
            return;
        }

        if (!FindSpot(desired, 0.6f, 3f, out var spot, out float groundY))
        {
            missing.Add("day den long (khong con cho trong)");
            return;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        go.name = AutoPrefix + "Day den long";
        go.transform.SetParent(stage, true);
        Quaternion baseRotation = model.transform.rotation;
        go.transform.SetPositionAndRotation(spot, Frame * baseRotation);
        go.transform.localScale = model.transform.localScale;
        if (TryBounds(go, out var b))
        {
            float width = Mathf.Max(b.size.x, b.size.z);
            float scale = Mathf.Min(3.6f / Mathf.Max(0.01f, b.size.y), 6.6f / Mathf.Max(0.01f, width));
            go.transform.localScale = model.transform.localScale * scale;
        }
        SitOnGround(go, groundY);
        Physics.SyncTransforms();
    }

    /// <summary>Ket thuc C: an tan hoa mai, chi con canh tro.</summary>
    private static void HideBlossoms(GameObject mai)
    {
        foreach (var t in mai.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.IndexOf("Canopy", System.StringComparison.OrdinalIgnoreCase) >= 0)
                t.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ dat do

    // Khung bo tri: goc = giua san dinh, truc +Z (Frame) huong ve dinh, -Z huong ve camera; Spread = gian theo co san
    private static Vector3 Origin;
    private static Quaternion Frame = Quaternion.identity;
    private static float Spread = 1f;

    /// <summary>Diem cach goc x m sang phai, z m ve phia dinh (da nhan Spread).</summary>
    private static Vector3 At(float x, float z) => Origin + Frame * new Vector3(x * Spread, 0f, z * Spread);

    /// <summary>Quay mat ve phia camera.</summary>
    private static Quaternion Facing() => Frame * Quaternion.LookRotation(-Vector3.forward);

    private static GameObject PlaceProp(Transform stage, string path, string label, Vector3 desired, float radius,
        Quaternion rotation, bool strictFree = true)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            missing.Add(label + " (" + System.IO.Path.GetFileNameWithoutExtension(path) + ")");
            return null;
        }

        if (!FindSpot(desired, radius, 4f, out var spot, out float groundY))
        {
            if (strictFree)
            {
                missing.Add(label + " (khong con cho trong)");
                return null;
            }
            spot = desired;
            groundY = GroundY(desired);
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.name = AutoPrefix + label;
        go.transform.SetParent(stage, true);
        go.transform.SetPositionAndRotation(new Vector3(spot.x, groundY, spot.z), rotation);
        StripScripts(go);
        SitOnGround(go, groundY);
        Physics.SyncTransforms();
        return go;
    }

    private static void PutOnTop(Transform stage, GameObject table, string path, string label, Vector3 offset)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null || !TryBounds(table, out var tb))
        {
            missing.Add(label);
            return;
        }

        // Mat ban: tia chieu xuong giua ban trung vao ban (neu co collider), khong thi lay dinh khung bao
        float top = tb.max.y;
        var origin = new Vector3(tb.center.x + offset.x, tb.max.y + 2f, tb.center.z + offset.z);
        foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 5f).OrderBy(h => h.distance))
        {
            if (hit.collider.transform.IsChildOf(table.transform))
            {
                top = hit.point.y;
                break;
            }
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.name = AutoPrefix + label;
        go.transform.SetParent(stage, true);
        go.transform.position = new Vector3(origin.x, top, origin.z);
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        StripScripts(go);
        SitOnGround(go, top);
    }

    private static void PlaceCrowd(Transform stage, (string prefix, string variant)[] crowd, Vector3 center, float minR, float maxR)
    {
        // Xep vong cung hai ben va phia sau cay mai, de trong khoang 70 do phia camera (huong -Z)
        int n = crowd.Length;
        for (int i = 0; i < n; i++)
        {
            float t = n == 1 ? 0.5f : i / (float)(n - 1);
            float angle = Mathf.Lerp(-145f, 145f, t);                 // 0 = phia dinh (+Z)
            if (Mathf.Abs(angle) < 25f) angle = 25f * Mathf.Sign(angle == 0f ? 1f : angle); // khong che cua dinh
            float r = Mathf.Lerp(minR, maxR, (i % 2) * 0.6f);
            var desired = center + Frame * Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (r * Spread);

            var person = NpcSetupTools.CreateStillCharacter(crowd[i].prefix, crowd[i].variant, scene);
            if (person == null)
            {
                missing.Add(crowd[i].prefix);
                continue;
            }

            person.name = AutoPrefix + person.name;
            person.transform.SetParent(stage, true);
            if (!FindSpot(desired, 0.4f, 4f, out var spot, out float groundY))
            {
                // Khong con cho trong: bo qua, khong dat len mai nha / ban ghe
                Object.DestroyImmediate(person);
                missing.Add(crowd[i].prefix + " (khong con cho trong)");
                continue;
            }
            person.transform.position = new Vector3(spot.x, groundY, spot.z);
            person.transform.rotation = Quaternion.LookRotation(Flat(center - spot));
        }
    }

    private static GameObject CreatePlayerStandIn()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        var animator = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
        if (animator == null)
        {
            missing.Add("nhan vat chinh (PlayerCharacter)");
            return null;
        }

        // Chi lay phan hinh nhan vat (khong co PlayerMovement -> scene khong bi coi la map choi)
        var model = Object.Instantiate(animator.gameObject);
        SceneManager.MoveGameObjectToScene(model, scene);
        model.name = AutoPrefix + "Nhan vat chinh";
        StripScripts(model);
        foreach (var cc in model.GetComponentsInChildren<CharacterController>(true))
            Object.DestroyImmediate(cc);
        model.transform.localScale = animator.transform.lossyScale;
        var a = model.GetComponent<Animator>();
        a.applyRootMotion = false;
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return model;
    }

    // ------------------------------------------------------------------ phao hoa (ket thuc A)

    private static void AddFireworks(Transform stage, Vector3 front)
    {
        var group = new GameObject(AutoPrefix + "Phao hoa");
        SceneManager.MoveGameObjectToScene(group, scene);
        group.transform.SetParent(stage, false);
        group.transform.position = At(0f, 10f);
        group.transform.rotation = Frame;

        var material = FireworkMaterial();
        var colors = new[]
        {
            (new Color(1f, 0.85f, 0.3f), new Color(1f, 0.4f, 0.1f)),
            (new Color(1f, 0.25f, 0.2f), new Color(1f, 0.7f, 0.3f)),
            (new Color(0.4f, 0.8f, 1f), new Color(0.9f, 0.9f, 1f)),
            (new Color(1f, 0.4f, 0.8f), new Color(1f, 0.85f, 0.4f)),
            (new Color(0.5f, 1f, 0.5f), new Color(1f, 1f, 0.6f)),
            (new Color(1f, 0.9f, 0.6f), new Color(1f, 0.55f, 0.2f)),
        };

        var rng = new System.Random(2027);
        for (int i = 0; i < colors.Length; i++)
        {
            var go = new GameObject("Burst_" + (i + 1));
            go.transform.SetParent(group.transform, false);
            // Thap va xa phia sau cay da de lot vao khung hinh camera cao (nhu anh minh hoa)
            go.transform.localPosition = new Vector3(-18f + 7f * i + (float)rng.NextDouble() * 3f, 13f + (float)rng.NextDouble() * 6f,
                12f + (float)rng.NextDouble() * 10f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.duration = 2.2f + (float)rng.NextDouble() * 1.6f;
            main.startDelay = (float)rng.NextDouble() * 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(colors[i].Item1 * 2.2f, colors[i].Item2 * 2.2f);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 110) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.08f;
            limit.limit = 30f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
        }
    }

    private static Material FireworkMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(FireworkMaterialPath);
        if (existing != null)
            return existing;

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            missing.Add("shader URP Particles/Unlit");
            return null;
        }

        var mat = new Material(shader) { name = "PhaoHoa_Mat" };
        var tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        if (tex != null)
            mat.SetTexture("_BaseMap", tex);
        // Trong suot, cong mau (Additive) de phao hoa sang ruc tren nen dem
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat, FireworkMaterialPath);
        return mat;
    }

    // ------------------------------------------------------------------ tim cho trong

    /// <summary>
    /// Goc bo tri = giua san dinh (CourtyardGround, ~44 x 40 m), truc +Z huong ve dinh.
    /// Spread gian do vat theo co san de khong don vao mot goc. Tra ve goc (tren mat dat).
    /// </summary>
    private static Vector3 SetupLayout()
    {
        var all = scene.GetRootGameObjects().Where(r => !r.name.StartsWith("Ending_"))
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
        var ground = all.FirstOrDefault(t => t.name == "CourtyardGround");
        var house = all.FirstOrDefault(t => t.name == "VillageCommunalHouse");
        var banyan = all.FirstOrDefault(t => t.name == "AncientBanyanTree");

        Vector3 center = ground != null && TryBounds(ground.gameObject, out var gb) ? gb.center : Stage(EndingType.A).position;

        // Giong anh minh hoa: dinh ben PHAI khung hinh, cay da phia sau ben trai/giua.
        // Truc "sang phai" = huong tu cay da toi dinh; truc "ra xa camera" vuong goc voi no.
        Vector3 forward = Vector3.forward;
        if (house != null && banyan != null && TryBounds(house.gameObject, out var hb))
        {
            var right = Flat(hb.center - banyan.position);
            forward = Vector3.Cross(right, Vector3.up).normalized;
        }
        else if (house != null && TryBounds(house.gameObject, out var hb2))
        {
            forward = Flat(hb2.center - center);
        }

        Spread = 1f;
        Frame = Quaternion.LookRotation(forward);
        Origin = center;
        if (GroundHit(center, out var hit, skipStages: true))
            Origin.y = hit.point.y;
        return Origin;
    }

    private static Transform Stage(EndingType type)
    {
        string name = "Ending_" + type;
        var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);
        if (root == null)
        {
            root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
        }
        return root.transform;
    }

    private static void ClearAuto(Transform stage)
    {
        foreach (Transform child in stage.Cast<Transform>().ToList())
        {
            if (child.name.StartsWith(AutoPrefix))
                Object.DestroyImmediate(child.gameObject);
        }
    }

    /// <summary>Tim cho trong gan desired (xoan oc toi maxSearch m): 9 tia chieu xuong deu trung mat dat phang.</summary>
    private static bool FindSpot(Vector3 desired, float radius, float maxSearch, out Vector3 spot, out float groundY)
    {
        for (float r = 0f; r <= maxSearch; r += 0.5f)
        {
            int steps = r == 0f ? 1 : Mathf.Max(8, Mathf.RoundToInt(r * 6f));
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                var p = desired + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (IsFree(p, radius, out groundY))
                {
                    spot = new Vector3(p.x, groundY, p.z);
                    return true;
                }
            }
        }

        spot = desired;
        groundY = desired.y;
        return false;
    }

    private static bool IsFree(Vector3 p, float radius, out float groundY)
    {
        groundY = 0f;
        if (!GroundHit(p, out var center) || !IsGround(center))
            return false;
        groundY = center.point.y;

        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            if (!GroundHit(q, out var hit) || !IsGround(hit) || Mathf.Abs(hit.point.y - groundY) > 0.35f)
                return false;
        }

        return true;
    }

    /// <summary>Do cao mat dat that (bo qua nóc quay, ban ghe...): diem cao nhat ben duoi ma la mat dat phang.</summary>
    private static float GroundY(Vector3 p)
    {
        var origin = new Vector3(p.x, p.y + 40f, p.z);
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.gameObject.scene != scene || !IsGround(hit))
                continue;
            best = Mathf.Max(best, hit.point.y);
        }
        return float.IsNegativeInfinity(best) ? p.y : best;
    }

    /// <summary>Diem cao nhat ben duoi (chi tinh collider cua scene 07_Ending).</summary>
    private static bool GroundHit(Vector3 p, out RaycastHit best, bool skipStages = false, Transform ignore = null)
    {
        best = default;
        bool found = false;
        var origin = new Vector3(p.x, p.y + 40f, p.z);
        foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.gameObject.scene != scene || !hit.collider.gameObject.activeInHierarchy)
                continue;
            if (skipStages && (hit.collider.transform.root.name.StartsWith("Ending_") || !IsGround(hit)))
                continue;
            if (ignore != null && (hit.collider.transform == ignore || hit.collider.transform.IsChildOf(ignore) || !IsGround(hit)))
                continue;
            if (!found || hit.distance < best.distance)
            {
                best = hit;
                found = true;
            }
        }
        return found;
    }

    /// <summary>Mat dat: Terrain hoac vat phang thap (nen san), khong phai ghe / ban / nha.</summary>
    private static bool IsGround(RaycastHit hit)
    {
        if (hit.normal.y < 0.85f)
            return false;
        if (hit.collider is TerrainCollider)
            return true;
        return hit.collider.bounds.size.y < 0.45f;
    }

    // ------------------------------------------------------------------ helper

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
    }

    /// <summary>Day vat cho day cham dung mat dat (pivot prefab co the khong o day).</summary>
    private static void SitOnGround(GameObject go, float groundY)
    {
        if (!TryBounds(go, out var b))
            return;
        go.transform.position += Vector3.up * (groundY - b.min.y);
    }

    private static bool TryBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer)
                continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }

    /// <summary>Bo script cua game (pickup, quest...) khoi do trang tri.</summary>
    private static void StripScripts(GameObject root)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            bool any = false;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Assembly.GetName().Name != "Assembly-CSharp")
                    continue;
                Object.DestroyImmediate(mb);
                any = true;
            }
            if (!any)
                break;
        }

        // Do vat dung yen (khong roi, khong bi day)
        foreach (var body in root.GetComponentsInChildren<Rigidbody>(true))
            body.isKinematic = true;
    }
}
