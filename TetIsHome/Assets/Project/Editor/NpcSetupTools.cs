using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dung NPC tam cho cho Tet (menu Tools > TetIsHome > NPC):
/// 1. Tao prefab NPC tam tu model nhan vat chinh (rig Humanoid) + PlayerAnimator (dung / di / ngoi).
/// 2. Dat NPC vao MapCho theo vi tri gian hang that: co ban hoa (gian hoa), bac ban nguyen lieu
///    (gian nguyen lieu banh chung), dua model ong do gan gian thu phap nhat toi ngoi truoc gian, doi non la cho NPC tam,
///    an vien nhong danh dau cu va them vung Reach "cho_tet" o cong cho.
///    Chay lai bao nhieu lan cung duoc (xoa NPC tam cu, dat lai theo vi tri gian hang hien tai).
/// Sau nay co model that: thay model trong prefab Prefabs/NPC/NPC_Placeholder, code / hoi thoai giu nguyen.
/// </summary>
public static partial class NpcSetupTools
{
    private const string MenuRoot = "Tools/TetIsHome/NPC/";
    private const string PlayerModelPath =
        "Assets/Project/Art/Characters/Player/Meshy_AI_Brown_Linen_Boy_biped_Animation_Running_withSkin.fbx";
    private const string AnimatorPath = "Assets/Project/Animations/Player/PlayerAnimator.controller";
    private const string PrefabFolder = "Assets/Project/Prefabs/NPC";
    internal const string PlaceholderPrefabPath = PrefabFolder + "/NPC_Placeholder.prefab";
    private const string MarketScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    private const float AdultHeight = 1.72f;

    // Ten gian hang trong MapCho (MarketTetAssetIntegrator). NPC dat theo vi tri gian that.
    private const string FlowerStallName = "Flower Market Stall - West Zone";
    // Ten 2 gian nay bi dat NGUOC so voi hang bay (MarketTetAssetIntegrator): gian "Worship Goods" (TetStall)
    // bay la dong, banh chung, dau; gian "Tet Ingredients" (UmbrellaStall) bay nhang, vang ma. NPC theo hang bay.
    private const string IngredientStallName = "Worship Goods Stall - Tet Offerings";
    private const string IncenseStallName = "Tet Ingredients Stall - Banh Chung";
    private const string CalligraphyStallName = "Rainy Day Calligraphy Stall - South East";
    // Khoang cach truoc mep gian hang (tinh tu mep that cua gian, khong tu tam)
    private const float VendorGap = 1.1f;
    private const float CalligrapherGap = 0.9f;
    private const string HatMeshPath = PrefabFolder + "/NonLa_Mesh.asset";
    private const string HatMaterialPath = PrefabFolder + "/NonLa_Mat.mat";

    // ------------------------------------------------------------------ 1. prefab NPC tam

    [MenuItem(MenuRoot + "1. Create Placeholder NPC Prefab", priority = 0)]
    public static void CreatePlaceholderPrefabMenu()
    {
        var prefab = CreatePlaceholderPrefab();
        if (prefab != null)
        {
            Selection.activeObject = prefab;
            EditorUtility.DisplayDialog("NPC", "Da tao prefab NPC tam:\n" + PlaceholderPrefabPath, "OK");
        }
    }

    internal static GameObject CreatePlaceholderPrefab()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorPath);
        if (model == null || controller == null)
        {
            EditorUtility.DisplayDialog("NPC", "Khong tim thay model hoac Animator cua nhan vat chinh:\n" +
                PlayerModelPath + "\n" + AnimatorPath, "OK");
            return null;
        }

        var root = new GameObject("NPC_Placeholder");
        try
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "Model";
            visual.transform.SetParent(root.transform, false);

            // Dua chieu cao ve khoang nguoi lon, chan cham dat
            var bounds = RendererBounds(visual);
            if (bounds.size.y > 0.01f)
            {
                float scale = AdultHeight / bounds.size.y;
                visual.transform.localScale *= scale;
                bounds = RendererBounds(visual);
                visual.transform.localPosition += Vector3.up * (root.transform.position.y - bounds.min.y);
            }

            var animator = visual.GetComponent<Animator>();
            if (animator == null)
                animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            if (animator.avatar == null)
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(PlayerModelPath).OfType<Avatar>().FirstOrDefault();
            animator.applyRootMotion = false;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, AdultHeight * 0.5f, 0f);
            capsule.height = AdultHeight;
            capsule.radius = 0.3f;

            root.AddComponent<NPCController>();

            Directory.CreateDirectory(PrefabFolder);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PlaceholderPrefabPath);
            Debug.Log("[NPC] Da tao prefab " + PlaceholderPrefabPath);
            return prefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // ------------------------------------------------------------------ 2. dat NPC vao cho

    [MenuItem(MenuRoot + "2. Place Market NPCs (MapCho)", priority = 1)]
    public static void PlaceMarketNpcs()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlaceholderPrefabPath);
        if (prefab == null)
            prefab = CreatePlaceholderPrefab();
        if (prefab == null)
            return;

        var report = new List<string>();
        var npcRoot = FindOrCreate(scene, "NPCs").transform;
        Vector3 entrance = FindInScene(scene, "Player Spawn - Main Entrance")?.position ?? new Vector3(0f, 0f, -56f);

        Vector3 plaza = MarketLayoutTool.PlazaCenter(scene); // giua cho (cay dao): NPC dung truoc gian, quay mat vao trong

        // Chay lai: an vien nhong danh dau cu, xoa NPC tam da dat lan truoc
        foreach (var markerName in new[] { "Quest NPC - Flower Vendor", "Quest NPC - Traditional Goods" })
        {
            var marker = FindInScene(scene, markerName);
            if (marker != null && marker.gameObject.activeSelf)
            {
                Undo.RecordObject(marker.gameObject, "An vien nhong danh dau");
                marker.gameObject.SetActive(false);
            }
        }

        foreach (var old in npcRoot.GetComponentsInChildren<NPCController>(true).Where(n => n.NpcId != ShopperId && n.NpcId != FruitVendorId && n.NpcId != IncenseSellerId && n.NpcId != WatermelonSellerId && n.NpcId != GrandmaShopperId && n.NpcId != WomanShopperId && n.NpcId != ManShopperId && n.NpcId != KidShopperId).ToList())
            Undo.DestroyObjectImmediate(old.gameObject); // giu nguoi di cho (muc 4), chi ban trai cay, co ban nhang (muc 3)

        // Co ban hoa: truoc gian hang hoa
        var flowerStall = FindInScene(scene, FlowerStallName);
        if (flowerStall != null)
        {
            var npc = SpawnInFrontOf(prefab, npcRoot, flowerStall, plaza, "NPC - Co ban hoa");
            ConfigureFlowerVendor(npc);
            if (!ApplyCoBanHoaModel(npc))
                AddConicalHat(npc.gameObject); // chua co model that: dung NPC tam + non la
            report.Add("Co ban hoa (nguoi_ban_hoa) truoc '" + FlowerStallName + "' tai " + Format(npc.transform.position));
        }
        else
        {
            report.Add("KHONG thay gian '" + FlowerStallName + "' -> bo qua co ban hoa");
        }

        // Bac ban nguyen lieu: truoc gian nguyen lieu banh chung (sau nay noi Shop)
        var ingredientStall = FindInScene(scene, IngredientStallName);
        if (ingredientStall != null)
        {
            var npc = SpawnInFrontOf(prefab, npcRoot, ingredientStall, plaza, "NPC - Bac ban nguyen lieu");
            ConfigureIngredientSeller(npc);
            if (!ApplyCharacter(npc, BacBanNguyenLieu, NpcState.Idle))
                AddConicalHat(npc.gameObject); // chua co model that: dung NPC tam + non la
            report.Add("Bac ban nguyen lieu (nguoi_ban_hang) truoc '" + IngredientStallName + "' tai " + Format(npc.transform.position));
        }
        else
        {
            report.Add("KHONG thay gian '" + IngredientStallName + "' -> bo qua bac ban nguyen lieu");
        }

        // Ong do: model ong do co san gan gian thu phap nhat (ngoi tinh), chi gan NPCController
        var calligraphyStall = FindInScene(scene, CalligraphyStallName);
        var calligraphers = FindCalligraphers(scene);
        var calligrapher = calligraphers
            .OrderBy(c => calligraphyStall != null ? FlatDistance(c.transform.position, calligraphyStall.position) : 0f)
            .FirstOrDefault();

        // Ong do khac (khong duoc dua toi gian) cung xin chu duoc, cung id ong_do de tinh nhiem vu
        foreach (var other in calligraphers.Where(c => c != calligrapher))
        {
            var otherNpc = other.GetComponent<NPCController>();
            if (otherNpc == null)
                otherNpc = Undo.AddComponent<NPCController>(other);
            ConfigureCalligrapher(otherNpc);
            otherNpc.SetIdleStartTime(OngDoSecondStart);
            report.Add("Ong do (ong_do) them = " + other.name + " tai " + Format(other.transform.position));
        }

        if (calligrapher != null && calligraphyStall != null)
            MoveCalligrapherToStall(calligrapher, calligraphyStall, plaza);

        if (calligrapher != null)
        {
            var npc = calligrapher.GetComponent<NPCController>();
            if (npc == null)
                npc = Undo.AddComponent<NPCController>(calligrapher);
            ConfigureCalligrapher(npc);
            npc.SetIdleStartTime(0f);
            report.Add("Ong do (ong_do) = " + calligrapher.name + " tai " + Format(calligrapher.transform.position) +
                       (calligraphyStall != null
                           ? ", da dua toi truoc gian thu phap (cach " + FlatDistance(calligrapher.transform.position, calligraphyStall.position).ToString("F1") + " m)"
                           : ""));
        }
        else
        {
            report.Add("KHONG thay model ong do (OldQuarterCalligrapher) -> bo qua");
        }

        // Vung Reach "cho_tet" ngay sau cong vao
        var zoneGO = FindInScene(scene, "QuestZone - Cho Tet")?.gameObject;
        if (zoneGO == null)
        {
            zoneGO = new GameObject("QuestZone - Cho Tet");
            Undo.RegisterCreatedObjectUndo(zoneGO, "Tao vung cho Tet");
            SceneManager.MoveGameObjectToScene(zoneGO, scene);
            zoneGO.transform.SetParent(npcRoot.parent, true);
        }

        zoneGO.transform.position = entrance + new Vector3(0f, 1f, 14f);
        var zone = zoneGO.GetComponent<QuestZone>();
        if (zone == null)
            zone = Undo.AddComponent<QuestZone>(zoneGO);
        zone.Size = new Vector3(40f, 8f, 16f);
        var zoneSerialized = new SerializedObject(zone);
        zoneSerialized.FindProperty("zoneId").stringValue = "cho_tet";
        zoneSerialized.ApplyModifiedProperties();
        report.Add("Vung Reach cho_tet tai " + Format(zoneGO.transform.position) + " (40 x 8 x 16)");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string text = "Da dat NPC vao MapCho va luu scene:\n- " + string.Join("\n- ", report);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    // ------------------------------------------------------------------ noi dung NPC

    private static void ConfigureFlowerVendor(NPCController npc)
    {
        const string name = "Cô bán hoa";
        npc.Configure("nguoi_ban_hoa", name, NpcState.Idle, new Color(1f, 0.78f, 0.84f));
        npc.SetInteraction(3f);
        npc.ClearDialogues();
        npc.AddDialogue(new NpcDialogue
        {
            questId = "cho_hoa",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Đào Nhật Tân mới về đây cháu ơi! Cành nào cũng nụ căng, nở đúng mùng Một."),
                (name, "Bà {ten} dặn cô để dành cành đẹp nhất rồi. Cầm về chưng cho đẹp nhà nhé!")),
            giveItems = new List<ItemReward> { new ItemReward { itemId = "canh_dao", amount = 1 } }
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "cho_hoa",
            condition = NpcQuestCondition.Completed,
            lines = Lines((name, "Cành đào nhà {ten} nở chưa? Năm mới nhiều may mắn nhé!"))
        });
        npc.SetDefaultLines(new GuideLine(name, "Hoa đào, hoa mai, cúc vạn thọ đủ cả. Cháu cứ xem thoải mái nhé!"));
        MarkDirty(npc);
    }

    private const string IncenseSellerId = "nguoi_ban_nhang";
    private const string WatermelonSellerId = "nguoi_ban_dua_hau";
    private const string WatermelonStallName = "Vietnamese Fruit Stand - South East";

    private static void ConfigureWatermelonSeller(NPCController npc)
    {
        const string name = "Anh bán dưa hấu";
        npc.Configure(WatermelonSellerId, name, NpcState.Idle, Color.white);
        npc.SetInteraction(3f);
        npc.ClearDialogues();
        npc.SetDefaultLines(
            new GuideLine(name, "Dưa hấu Long An ruột đỏ, ngọt lịm đây em ơi! Tết mà thiếu dưa hấu là thiếu đỏ may mắn đó nghen."),
            new GuideLine(name, "Bưởi, xoài, thanh long cũng có luôn. Mua về chưng cho bà {ten}, anh lựa trái đẹp nhất cho!"));
        MarkDirty(npc);
    }

    private static void ConfigureIncenseSeller(NPCController npc)
    {
        const string name = "Cô bán nhang";
        npc.Configure(IncenseSellerId, name, NpcState.Idle, Color.white);
        npc.SetInteraction(3f);
        npc.ClearDialogues();
        npc.SetDefaultLines(
            new GuideLine(name, "Nhang trầm, vàng hương, nến đỏ đủ cả cháu ơi. Tết nhất phải thắp nén nhang cho ông bà."),
            new GuideLine(name, "Mua về cho bà {ten} thắp hương đêm Giao thừa nhé. Nhang cô tự se, thơm lắm!"));
        MarkDirty(npc);
    }

    private static void ConfigureIngredientSeller(NPCController npc)
    {
        const string name = "Bác bán nguyên liệu";
        npc.Configure("nguoi_ban_hang", name, NpcState.Idle, new Color(0.78f, 0.88f, 1f));
        npc.SetInteraction(3f);
        npc.ClearDialogues();
        npc.SetDefaultLines(
            new GuideLine(name, "Gạo nếp cái hoa vàng, đậu xanh, lá dong, lạt giang đây cháu ơi!"),
            new GuideLine(name, "Gói bánh chưng thì cứ ghé bác, đủ cả. Hàng đang về thêm, mai bác bán cho nhé."));
        MarkDirty(npc);
    }

    private static void ConfigureCalligrapher(NPCController npc)
    {
        const string name = "Ông đồ";
        npc.Configure("ong_do", name, NpcState.Sitting, Color.white);
        npc.SetInteraction(3.5f, "Xin chữ");
        npc.ClearDialogues();
        npc.AddDialogue(new NpcDialogue
        {
            questId = "net_chu",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Cháu đến xin chữ đầu năm đấy à? Hay lắm."),
                (name, "Mỗi chữ là một lời chúc. Cháu muốn ông viết chữ gì?")),
            choices = new List<DialogueChoice>
            {
                new DialogueChoice("Chữ Phúc", 0, "xin_chu",
                    new GuideLine(name, "Chữ Phúc – mong cả nhà một năm an vui, đủ đầy.")) { itemId = "chu_phuc" },
                new DialogueChoice("Chữ Lộc", 0, "xin_chu",
                    new GuideLine(name, "Chữ Lộc – làm ăn thuận lợi, lộc đến đầy nhà.")) { itemId = "chu_loc" },
                new DialogueChoice("Chữ An", 0, "xin_chu",
                    new GuideLine(name, "Chữ An – bình an, khỏe mạnh suốt năm.")) { itemId = "chu_an" },
                new DialogueChoice("Chữ Bình", 0, "xin_chu",
                    new GuideLine(name, "Chữ Bình – trong ấm ngoài êm, nhà cửa yên ổn, thuận hòa.")) { itemId = "chu_binh" },
                new DialogueChoice("Chữ Hiếu", 0, "xin_chu",
                    new GuideLine(name, "Chữ Hiếu – nhớ ơn ông bà cha mẹ. Bà {ten} vui lắm đấy!")) { itemId = "chu_hieu" }
            }
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "net_chu",
            condition = NpcQuestCondition.Completed,
            lines = Lines((name, "Treo chữ lên cho trang trọng nhé cháu. Chúc cháu năm mới vạn sự như ý!"))
        });
        npc.SetDefaultLines(new GuideLine(name, "Nét chữ nết người, cháu ạ. Bao giờ cần chữ thì ghé ông."));
        MarkDirty(npc);
    }

    private static List<GuideLine> Lines(params (string speaker, string text)[] lines)
    {
        return lines.Select(l => new GuideLine(l.speaker, l.text, 4f)).ToList();
    }

    // ------------------------------------------------------------------ helper

    private static bool OpenMarketScene(out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        if (scene.path == MarketScenePath)
            return true;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return false;

        scene = EditorSceneManager.OpenScene(MarketScenePath, OpenSceneMode.Single);
        return scene.IsValid();
    }

    /// <summary>
    /// Dat NPC truoc gian hang, ve phia giua cho (khong phu thuoc huong prefab gian hang),
    /// dung tren mat dat va quay mat ra loi di de nguoi choi di toi la thay.
    /// </summary>
    private static NPCController SpawnInFrontOf(GameObject prefab, Transform parent, Transform stall,
        Vector3 plaza, string objectName)
    {
        Vector3 toPlaza = plaza - stall.position;
        toPlaza.y = 0f;
        Vector3 dir = toPlaza.sqrMagnitude > 0.01f ? toPlaza.normalized : stall.forward;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Dat NPC");
        go.name = objectName;
        float distance = ExtentToward(stall.gameObject, dir) + VendorGap;
        go.transform.SetPositionAndRotation(GroundAt(stall.position + dir * distance),
            Quaternion.LookRotation(dir));
        return go.GetComponent<NPCController>();
    }

    internal static Vector3 GroundAt(Vector3 position)
    {
        // Uu tien Terrain; khong co thi lay diem cham thap nhat (mat dat, khong phai mai che / quay hang)
        var terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            var local = position - terrain.transform.position;
            var size = terrain.terrainData.size;
            if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z)
                return new Vector3(position.x, terrain.SampleHeight(position) + terrain.transform.position.y, position.z);
        }

        var origin = position + Vector3.up * 15f;
        var hits = Physics.RaycastAll(origin, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => h.collider.GetComponentInParent<NPCController>() == null &&
                        !h.collider.name.StartsWith("Quest NPC"))
            .ToArray();
        return hits.Length > 0 ? hits.OrderByDescending(h => h.distance).First().point : position;
    }

    /// <summary>
    /// Dua ong do toi ngoi ngay truoc gian thu phap, quay mat ra giua cho.
    /// Giu nguyen do cao so voi mat dat nhu nhom da dat (diem goc model co the khong o duoi chan).
    /// </summary>
    private static void MoveCalligrapherToStall(GameObject calligrapher, Transform stall, Vector3 plaza)
    {
        var t = calligrapher.transform;
        float heightAboveGround = t.position.y - GroundAt(t.position).y;

        Vector3 toPlaza = plaza - stall.position;
        toPlaza.y = 0f;
        Vector3 dir = toPlaza.sqrMagnitude > 0.01f ? toPlaza.normalized : stall.forward;

        float distance = ExtentToward(stall.gameObject, dir) + CalligrapherGap +
                         ExtentToward(calligrapher, -dir);
        Vector3 target = GroundAt(stall.position + dir * distance);
        target.y += heightAboveGround;

        Undo.RecordObject(t, "Dua ong do toi gian thu phap");
        t.SetPositionAndRotation(target, Quaternion.LookRotation(dir));
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    }

    private static List<GameObject> FindCalligraphers(Scene scene)
    {
        var roots = new HashSet<GameObject>();
        foreach (var t in AllTransforms(scene))
        {
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
            if (root == null)
                continue;

            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) ?? "";
            if (path.IndexOf("calligrapher", StringComparison.OrdinalIgnoreCase) >= 0 ||
                root.name.IndexOf("calligrapher", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                roots.Add(root);
            }
        }

        return roots.ToList();
    }

    /// <summary>Khoang tu goc vat toi mep bounds cua no theo huong dir (mat phang ngang).</summary>
    private static float ExtentToward(GameObject go, Vector3 dir)
    {
        var bounds = MarketScaleFixer.VisualBounds(go);
        if (bounds.size == Vector3.zero)
            return 0f;

        Vector3 offset = bounds.center - go.transform.position;
        offset.y = 0f;
        float alongCenter = Vector3.Dot(offset, dir);
        float extent = Mathf.Abs(dir.x) * bounds.extents.x + Mathf.Abs(dir.z) * bounds.extents.z;
        return Mathf.Max(0f, alongCenter + extent);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // ------------------------------------------------------------------ 3. model that cho NPC

    private const string NpcModelFolder = "Assets/Project/Art/Characters/NPC";

    /// <summary>
    /// Mot nhan vat NPC that (model Mixamo) dat trong thu muc NpcModelFolder/{Prefix}:
    /// {Prefix}.fbx (model co xuong), {Prefix}_color.png, Animations/{Prefix}@{Ten}.fbx.
    /// </summary>
    private sealed class NpcCharacter
    {
        public string Prefix;
        public float Height;
        public string ControllerName;
        public string DefaultId;
        public string DisplayName;
        public NpcState DefaultState = NpcState.Idle;

        public string Folder => NpcModelFolder + "/" + Prefix;
        public string ModelPath => Folder + "/" + Prefix + ".fbx";
        public string TexturePath => Folder + "/" + Prefix + "_color.png";
        public string MaterialPath => Folder + "/" + Prefix + "_Mat.mat";
        public string AnimFolder => Folder + "/Animations";
        public string ControllerPath => Folder + "/" + ControllerName + ".controller";
        public string VariantTexturePath(string variant) => Folder + "/" + Prefix + "_color_" + variant + ".png";
        public string VariantMaterialPath(string variant) => Folder + "/" + Prefix + "_" + variant + "_Mat.mat";
        public bool Exists => AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) != null;
    }

    private static readonly NpcCharacter CoBanHoa = new NpcCharacter
    {
        Prefix = "CoBanHoa", Height = 1.62f /* ca non la; non thap, sat dau (1.85 cu lam co to hon ~15%) */, ControllerName = "CoBanHoa_Vendor",
        DefaultId = "nguoi_ban_hang_nu", DisplayName = "Cô bán hàng"
    };

    private static readonly NpcCharacter DanOngTrungNien = new NpcCharacter
    {
        Prefix = "DanOngTrungNien", Height = 1.72f, ControllerName = "DanOngTrungNien_NPC",
        DefaultId = "nguoi_dan_nam", DisplayName = "Chú"
    };

    private static readonly NpcCharacter CoGai = new NpcCharacter
    {
        Prefix = "CoGai", Height = 1.6f, ControllerName = "CoGai_Vendor",
        DefaultId = "nguoi_ban_trai_cay", DisplayName = "Chị bán trái cây"
    };

    private static readonly NpcCharacter BacBanNguyenLieu = new NpcCharacter
    {
        Prefix = "BacBanNguyenLieu", Height = 1.68f, ControllerName = "BacBanNguyenLieu_Vendor",
        DefaultId = "nguoi_ban_hang", DisplayName = "Bác bán nguyên liệu"
    };

    private static readonly NpcCharacter CoBanNhang = new NpcCharacter
    {
        Prefix = "CoBanNhang", Height = 1.56f, ControllerName = "CoBanNhang_Vendor",
        DefaultId = "nguoi_ban_nhang", DisplayName = "Cô bán nhang"
    };

    private static readonly NpcCharacter AnhBanDuaHau = new NpcCharacter
    {
        Prefix = "AnhBanDuaHau", Height = 1.70f, ControllerName = "AnhBanDuaHau_Vendor",
        DefaultId = "nguoi_ban_dua_hau", DisplayName = "Anh bán dưa hấu"
    };

    // Ba (nhan vat chinh cua cot truyen): chua dat vao map nao, menu 5 tao prefab NPC_Ba de keo vao
    private static readonly NpcCharacter ChiDiCho = new NpcCharacter
    {
        Prefix = "ChiDiCho", Height = 1.58f /* x NpcSizeScale = ~1.71 m */, ControllerName = "ChiDiCho_NPC",
        DefaultId = "chi_di_cho", DisplayName = "Chị đi chợ", DefaultState = NpcState.Patrol
    };

    private static readonly NpcCharacter AnhDiCho = new NpcCharacter
    {
        Prefix = "AnhDiCho", Height = 1.66f /* x NpcSizeScale = ~1.79 m */, ControllerName = "AnhDiCho_NPC",
        DefaultId = "anh_di_cho", DisplayName = "Anh đi chợ", DefaultState = NpcState.Patrol
    };

    // Be gai di theo chi di cho (khong tu di dao)
    private static readonly NpcCharacter BeDiCho = new NpcCharacter
    {
        Prefix = "BeDiCho", Height = 1.22f /* x NpcSizeScale = ~1.32 m, be ~8 tuoi */, ControllerName = "BeDiCho_NPC",
        DefaultId = "be_di_cho", DisplayName = "Bé đi chợ", DefaultState = NpcState.Patrol
    };

    private static readonly NpcCharacter Ba = new NpcCharacter
    {
        Prefix = "Ba", Height = 1.50f, ControllerName = "Ba_NPC",
        DefaultId = "ba", DisplayName = "Bà"
    };

    // Ba o nha (cot truyen, map 02_House): model rieng ao ba ba nau, mat ro net (NguonModel/_scripts/face_detail.py).
    // Tach khoi Ba cu di cho o MapCho de hai ba khong giong het nhau.
    private static readonly NpcCharacter BaNha = new NpcCharacter
    {
        Prefix = "BaNha", Height = 1.52f /* ca bui toc; x NpcSizeScale = ~1.64 m */, ControllerName = "BaNha_NPC",
        DefaultId = "ba", DisplayName = "Bà"
    };

    internal static string CoBanHoaModelPath => CoBanHoa.ModelPath;

    // Them nhan vat moi: khai bao o tren roi them vao day
    private static readonly NpcCharacter[] AllCharacters = { CoBanHoa, DanOngTrungNien, CoGai, BacBanNguyenLieu, CoBanNhang, AnhBanDuaHau, Ba, ChiDiCho, AnhDiCho, BeDiCho, BaNha };

    private const string CharacterPrefabFolder = PrefabFolder + "/Characters";

    // ------------------------------------------------------------------ 5. prefab nhan vat dung lai

    /// <summary>
    /// Tao prefab NPC cho tung nhan vat that (model + Animator rieng + NPCController + collider)
    /// de keo vao map nao cung duoc. Keo vao roi chi can doi Npc Id, ten, cau thoai, trang thai.
    /// </summary>
    [MenuItem(MenuRoot + "5. Create NPC Character Prefabs", priority = 4)]
    public static void CreateCharacterPrefabsMenu()
    {
        if (BlockedByPlayMode())
            return;

        Directory.CreateDirectory(CharacterPrefabFolder);
        var report = new List<string>();
        foreach (var character in AllCharacters)
        {
            if (!character.Exists)
            {
                report.Add(character.Prefix + ": chua co model " + character.ModelPath);
                continue;
            }

            string path = CharacterPrefabFolder + "/NPC_" + character.Prefix + ".prefab";
            var root = new GameObject("NPC_" + character.Prefix);
            try
            {
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.radius = 0.3f;
                var npc = root.AddComponent<NPCController>();
                npc.Configure(character.DefaultId, character.DisplayName, character.DefaultState, Color.white);
                npc.SetInteraction(2.5f);
                npc.SetDefaultLines(new GuideLine(character.DisplayName, "Chúc cháu năm mới an khang!"));

                if (!ApplyCharacter(npc, character, character.DefaultState))
                {
                    report.Add(character.Prefix + ": KHONG gan duoc model (xem Console)");
                    continue;
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                report.Add(character.Prefix + " -> " + path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        AssetDatabase.SaveAssets();
        string text = "Prefab nhan vat (" + CharacterPrefabFolder + "):\n- " + string.Join("\n- ", report);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    // Cac muc sua scene: tat khi dang Play (Unity khong cho luu scene, thay doi se mat khi thoat Play)
    [MenuItem(MenuRoot + "2. Place Market NPCs (MapCho)", true)]
    [MenuItem(MenuRoot + "3. Apply Real NPC Models (MapCho)", true)]
    [MenuItem(MenuRoot + "4. Place Market Shopper (MapCho)", true)]
    [MenuItem(MenuRoot + "6. Animate Calligrapher (MapCho)", true)]
    [MenuItem(MenuRoot + "7. Place Watermelon Seller (MapCho)", true)]
    [MenuItem(MenuRoot + "8. Fix NPC Model Offsets (MapCho)", true)]
    [MenuItem(MenuRoot + "9. Place Grandma Shopper (MapCho)", true)]
    private static bool CanEditScene() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static bool BlockedByPlayMode()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            return false;
        EditorUtility.DisplayDialog("NPC", "Hay thoat che do Play (bam nut ▶ lan nua) roi chay lai.", "OK");
        return true;
    }

    [MenuItem(MenuRoot + "3. Apply Real NPC Models (MapCho)", priority = 2)]
    public static void ApplyMarketNpcModelsMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var report = new List<string>();
        var flower = AllTransforms(scene)
            .Select(t => t.GetComponent<NPCController>())
            .FirstOrDefault(n => n != null && n.NpcId == "nguoi_ban_hoa");

        if (flower == null)
            report.Add("KHONG thay NPC nguoi_ban_hoa -> chay muc 2 (Place Market NPCs) truoc");
        else if (ApplyCoBanHoaModel(flower))
            report.Add("Co ban hoa: da thay model " + CoBanHoaModelPath);
        else
            report.Add("Co ban hoa: KHONG thay duoc model (xem Console)");

        report.Add(PlaceFruitVendor(scene));
        report.Add(ApplyIngredientSellerModel(scene));
        report.Add(ApplyIncenseSellerModel(scene));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string text = string.Join("\n- ", report);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", "- " + text, "OK");
    }

    /// <summary>Bac ban nguyen lieu: truoc gian la dong, banh chung (ban cu dat nham o gian nhang -> dua ve).</summary>
    private static string ApplyIngredientSellerModel(Scene scene) =>
        PlaceStallVendor(scene, BacBanNguyenLieu, IngredientStallName, IncenseStallName,
            "NPC - Bac ban nguyen lieu", ConfigureIngredientSeller);

    /// <summary>Co ban nhang: truoc gian nhang, vang ma.</summary>
    private static string ApplyIncenseSellerModel(Scene scene) =>
        PlaceStallVendor(scene, CoBanNhang, IncenseStallName, null,
            "NPC - Co ban nhang", ConfigureIncenseSeller);

    /// <summary>
    /// Nguoi ban dung truoc gian, quay mat ra giua cho, mang model that.
    /// Chua co thi tao moi; da co thi chi gan lai model + thoai (giu vi tri da chinh tay),
    /// tru khi dang dung gan gian wrongStallName hon (dat nham) thi dua ve dung gian.
    /// </summary>
    private static string PlaceStallVendor(Scene scene, NpcCharacter character, string stallName,
        string wrongStallName, string objectName, Action<NPCController> configure)
    {
        if (!character.Exists)
            return character.DisplayName + ": chua co model " + character.ModelPath + " -> bo qua";

        var stall = FindInScene(scene, stallName);
        if (stall == null)
            return "KHONG thay gian '" + stallName + "' -> bo qua " + character.DisplayName;

        var npc = AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
            .FirstOrDefault(n => n != null && n.NpcId == character.DefaultId);
        var wrongStall = wrongStallName != null ? FindInScene(scene, wrongStallName) : null;
        bool atWrongStall = npc != null && wrongStall != null &&
                            FlatDistance(npc.transform.position, wrongStall.position) <
                            FlatDistance(npc.transform.position, stall.position);

        bool created = npc == null;
        if (created)
        {
            var go = new GameObject(objectName);
            Undo.RegisterCreatedObjectUndo(go, objectName);
            go.transform.SetParent(FindOrCreate(scene, "NPCs").transform, false);
            go.AddComponent<CapsuleCollider>().radius = 0.3f;
            npc = go.AddComponent<NPCController>();
        }

        if (created || atWrongStall)
        {
            Vector3 plaza = MarketLayoutTool.PlazaCenter(scene);
            Vector3 dir = plaza - stall.position;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : stall.forward;

            Undo.RecordObject(npc.transform, objectName);
            float distance = ExtentToward(stall.gameObject, dir) + VendorGap;
            npc.transform.SetPositionAndRotation(GroundAt(stall.position + dir * distance), Quaternion.LookRotation(dir));
        }

        configure(npc);
        return ApplyCharacter(npc, character, NpcState.Idle)
            ? character.DisplayName + ": dat truoc '" + stallName + "' tai " + Format(npc.transform.position)
            : character.DisplayName + ": KHONG gan duoc model (xem Console)";
    }

    // ------------------------------------------------------------------ 8. sua NPC bi keo nham phan hinh

    /// <summary>
    /// Khi chinh tay ma keo nham object con (hinh) thay vi object goc NPC, hinh lech khoi tam xoay:
    /// luc noi chuyen goc xoay nhin Player, hinh van theo vong tron. Muc nay doi goc toi dung cho hinh
    /// dang dung (giu nguyen vi tri / huong nhin thay tren man hinh) va dua hinh ve tam goc.
    /// Bo qua NPC ngoi (ong do): hinh lien ban ghe, khong xoay khi noi chuyen.
    /// </summary>
    [MenuItem(MenuRoot + "8. Fix NPC Model Offsets (MapCho)", priority = 7)]
    public static void FixNpcModelOffsetsMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var report = new List<string>();
        foreach (var npc in AllTransforms(scene).Select(t => t.GetComponent<NPCController>()).Where(n => n != null).ToList())
        {
            if (npc.DefaultState == NpcState.Sitting)
                continue;
            var animator = npc.GetComponentInChildren<Animator>();
            if (animator == null || animator.transform == npc.transform)
                continue;

            // Object con truc tiep chua hinh (thuong ten "Model")
            Transform visual = animator.transform;
            while (visual.parent != null && visual.parent != npc.transform)
                visual = visual.parent;

            var root = npc.transform;
            Vector3 local = visual.localPosition;
            float yaw = visual.localEulerAngles.y;
            bool offset = new Vector2(local.x, local.z).magnitude > 0.05f;
            bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, 0f)) > 1f;
            if (!offset && !turned)
                continue;

            Vector3 worldPos = visual.position;
            Quaternion worldRot = visual.rotation;
            Undo.RecordObject(root, "Sua lech hinh NPC");
            Undo.RecordObject(visual, "Sua lech hinh NPC");

            // Goc toi duoi hinh, quay theo huong hinh; hinh ve tam (giu do cao rieng cua hinh)
            Quaternion newRootRot = root.rotation * Quaternion.Euler(0f, yaw, 0f);
            Quaternion visualLocalRot = Quaternion.Inverse(newRootRot) * worldRot;
            Vector3 newRootPos = worldPos - newRootRot * Vector3.Scale(root.lossyScale, new Vector3(0f, local.y, 0f));
            root.SetPositionAndRotation(newRootPos, newRootRot);
            visual.localRotation = visualLocalRot;
            visual.localPosition = new Vector3(0f, local.y, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
            MarkDirty(npc);

            report.Add(npc.name + ": hinh lech " + new Vector2(local.x, local.z).magnitude.ToString("F2") +
                       " m, xoay lech " + Mathf.DeltaAngle(0f, yaw).ToString("F0") + " do -> da dua goc ve " + Format(newRootPos));
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = report.Count == 0 ? "Khong NPC nao bi lech hinh" : "Da sua:\n- " + string.Join("\n- ", report);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    // ------------------------------------------------------------------ 7. anh ban dua hau

    /// <summary>Chi dat / gan model anh ban dua hau truoc sap trai cay lon (dong nam): khong dung NPC khac.</summary>
    [MenuItem(MenuRoot + "7. Place Watermelon Seller (MapCho)", priority = 6)]
    public static void PlaceWatermelonSellerMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        string text = PlaceStallVendor(scene, AnhBanDuaHau, WatermelonStallName, null,
            "NPC - Anh ban dua hau", ConfigureWatermelonSeller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    // ------------------------------------------------------------------ 6. ong do cu dong (rig tu lam trong Blender)

    /// <summary>Chi xu ly ong do: khong dung toi vi tri / model cua NPC khac.</summary>
    [MenuItem(MenuRoot + "6. Animate Calligrapher (MapCho)", priority = 5)]
    public static void AnimateCalligrapherMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        string text = ApplyCalligrapherAnimation(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }


    private const string OngDoFolder = NpcModelFolder + "/OngDo";
    private const string OngDoModelPath = OngDoFolder + "/OngDo.fbx";
    private const string OngDoControllerPath = OngDoFolder + "/OngDo_NPC.controller";
    private const string OngDoMaterialPath =
        "Assets/Project/Prefabs/Market/Landmarks/OldQuarterCalligrapher/OldQuarterCalligrapher_URP.mat";
    private const string OngDoStaticChild = "Calligrapher Model";
    private const string OngDoAnimatedChild = "OngDo Animated";

    /// <summary>
    /// Moi ong do trong cho (model lien ban ghe, rig Generic tu lam): an model tinh "Calligrapher Model",
    /// dat model co xuong vao dung cho, chinh cung chieu cao va cham dat. Ngoi yen = Writing;
    /// ong la NPC (ong_do) thi noi chuyen = Talking, ong trang tri thi chi ngoi viet.
    /// </summary>
    private static string ApplyCalligrapherAnimation(Scene scene)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(OngDoModelPath) == null)
            return "Ong do: chua co " + OngDoModelPath + " -> giu model tinh";

        var roots = FindCalligraphers(scene);
        if (roots.Count == 0)
            return "KHONG thay ong do nao trong MapCho";

        var controller = BuildOngDoController();
        if (controller == null)
            return "Ong do: KHONG tao duoc Animator (xem Console)";

        var report = new List<string>();
        int index = 0;
        foreach (var go in roots.OrderBy(r => r.name))
            report.Add(AnimateCalligrapher(go.transform, controller, index++));
        return string.Join("\n- ", report);
    }

    private static string AnimateCalligrapher(Transform root, AnimatorController controller, int index)
    {
        var npc = root.GetComponent<NPCController>();
        if (npc == null)
        {
            npc = Undo.AddComponent<NPCController>(root.gameObject);
            ConfigureCalligrapher(npc);
        }
        string label = "Ong do '" + root.name + "'";

        var staticVisual = root.Cast<Transform>().FirstOrDefault(c => c.name == OngDoStaticChild);
        if (staticVisual == null)
            return label + ": KHONG thay '" + OngDoStaticChild + "' de lay vi tri -> bo qua";

        var old = root.Find(OngDoAnimatedChild);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        // Do model tinh (bat tam neu dang an)
        bool wasActive = staticVisual.gameObject.activeSelf;
        staticVisual.gameObject.SetActive(true);
        var target = WorldPoints(staticVisual.gameObject);
        if (target.Count < 8)
        {
            // Khong doc duoc dinh: dung khung bounds cua renderer
            Debug.LogWarning("[NPC] Ong do: khong doc duoc dinh model tinh, can theo khung bounds");
            foreach (var r in staticVisual.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                    target.Add(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
            }
        }
        staticVisual.gameObject.SetActive(wasActive);
        if (target.Count == 0)
            return label + ": model tinh khong co mesh -> bo qua";

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(OngDoModelPath);
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(visual, "Ong do cu dong");
        visual.name = OngDoAnimatedChild;
        visual.transform.SetParent(root, false);
        visual.transform.localPosition = Vector3.zero;
        Quaternion baseRot = visual.transform.localRotation;

        // Chon goc xoay quanh truc dung khop nhat (kich thuoc khoi + vi tri cai dau)
        Bounds tb = BoundsOf(target);
        Vector3 tHead = HeadOffset(target, tb);
        float bestYaw = 0f, bestErr = float.MaxValue;
        foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
        {
            visual.transform.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * baseRot;
            visual.transform.localScale = Vector3.one;
            var pts = WorldPoints(visual);
            Bounds b = BoundsOf(pts);
            float s = tb.size.y / Mathf.Max(0.0001f, b.size.y);
            float err = (b.size * s - tb.size).magnitude / tb.size.magnitude +
                        (HeadOffset(pts, b) * s - tHead).magnitude / tb.size.magnitude;
            if (err < bestErr) { bestErr = err; bestYaw = yaw; }
        }

        visual.transform.localRotation = Quaternion.AngleAxis(bestYaw, Vector3.up) * baseRot;
        visual.transform.localScale = Vector3.one;
        var cur = WorldPoints(visual);
        float scale = tb.size.y / Mathf.Max(0.0001f, BoundsOf(cur).size.y);
        visual.transform.localScale = Vector3.one * scale;
        visual.transform.position += tb.center - BoundsOf(WorldPoints(visual)).center;

        var material = AssetDatabase.LoadAssetAtPath<Material>(OngDoMaterialPath);
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (material != null)
                r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
            if (r is SkinnedMeshRenderer smr)
                smr.updateWhenOffscreen = true; // tay cu dong ra ngoai khung bounds goc
        }

        var animator = visual.GetComponent<Animator>();
        if (animator == null)
            animator = visual.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        npc.SetAnimationSpeed(index % 2 == 0 ? 1f : OngDoSecondSpeed); // Animator.speed khong luu vao scene

        Undo.RecordObject(staticVisual.gameObject, "An ong do tinh");
        staticVisual.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(staticVisual.gameObject);

        npc.SetAnimations(Enumerable.Empty<string>(), "Talking", 6f, 12f);
        // Ong thu hai bat dau tre 1.5 vong + chay cham hon => khi ong nay nghi tay thi ong kia dang viet
        npc.SetIdleStartTime(index % 2 == 0 ? 0f : OngDoSecondStart);
        MarkDirty(npc);

        string fit = "xoay " + bestYaw + " do, sai lech " + bestErr.ToString("F3");
        Debug.Log("[NPC] " + label + " cu dong: " + fit + ", ti le " + scale.ToString("F3"));
        return label + ": " + fit + ", " + FitCalligrapherSizeAndGround(root, visual);
    }

    // Ca khoi (dinh mu -> day van san) khi ong ngoi tren ghe dau: nguoi cao ~1.68 m thi khoi cao ~1.16 m
    private const float OngDoSeatedHeight = 1.16f;

    /// <summary>
    /// Doi kich thuoc ca ong do (goc + collider) cho can voi NPC dung, giu nguyen cho dung tren mat phang,
    /// roi ha xuong de van san cham dat tai diem dat thap nhat duoi khoi (khong lo lung goc nao).
    /// </summary>
    private static string FitCalligrapherSizeAndGround(Transform root, GameObject visual)
    {
        Bounds b = BoundsOf(WorldPoints(visual));
        float before = b.size.y;
        float factor = OngDoSeatedHeight / Mathf.Max(0.0001f, before);

        Undo.RecordObject(root, "Chinh kich thuoc ong do");
        var pivot = new Vector3(b.center.x, b.min.y, b.center.z);
        root.localScale *= factor;
        root.position = pivot + (root.position - pivot) * factor;

        b = BoundsOf(WorldPoints(visual));
        float ground = float.MaxValue, groundMax = float.MinValue;
        foreach (var dx in new[] { -1f, 0f, 1f })
        foreach (var dz in new[] { -1f, 0f, 1f })
        {
            var p = b.center + new Vector3(dx * b.extents.x * 0.9f, 0f, dz * b.extents.z * 0.9f);
            float g = GroundAt(p).y;
            ground = Mathf.Min(ground, g);
            groundMax = Mathf.Max(groundMax, g);
        }
        Debug.Log("[NPC] Ong do: mat dat duoi khoi tu " + ground.ToString("F2") + " den " + groundMax.ToString("F2") +
                  " (chenh " + (groundMax - ground).ToString("F2") + " m)");

        float lift = ground - b.min.y;
        root.position += Vector3.up * lift;
        PrefabUtility.RecordPrefabInstancePropertyModifications(root);

        string text = "cao " + before.ToString("F2") + " m -> " + OngDoSeatedHeight.ToString("F2") +
                      " m, " + (lift < 0f ? "ha xuong " : "nang len ") + Mathf.Abs(lift).ToString("F2") + " m cho cham dat";
        Debug.Log("[NPC] Ong do: " + text);
        return text;
    }

    // Ong do thu hai: bat dau tre (so vong Writing) va chay cham hon de lech nhip ro voi ong thu nhat
    private const float OngDoSecondStart = 1.5f;
    private const float OngDoSecondSpeed = 0.8f;

    // So vong "Writing" (moi vong 4 giay) truoc moi lan nghi tay
    private const float OngDoWritesBeforeRest = 3f;

    /// <summary>Import OngDo.fbx dang Generic (Writing, Talking lap) va dung Animator: Idle = Writing.</summary>
    private static AnimatorController BuildOngDoController()
    {
        var importer = AssetImporter.GetAtPath(OngDoModelPath) as ModelImporter;
        if (importer == null)
            return null;

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.isReadable = true;
        importer.importAnimation = true;

        var clips = importer.defaultClipAnimations;
        foreach (var c in clips)
        {
            if (c.name.Contains("Writing")) c.name = "Writing";
            else if (c.name.Contains("Talking")) c.name = "Talking";
            else if (c.name.Contains("Resting")) c.name = "Rest";
            c.loopTime = c.name != "Rest"; // nghi tay: chay 1 lan roi viet tiep
            c.loopPose = c.loopTime;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        var all = AssetDatabase.LoadAllAssetsAtPath(OngDoModelPath).OfType<AnimationClip>().ToList();
        var writing = all.FirstOrDefault(c => c.name == "Writing");
        var talking = all.FirstOrDefault(c => c.name == "Talking");
        var rest = all.FirstOrDefault(c => c.name == "Rest");
        if (writing == null)
        {
            Debug.LogWarning("[NPC] " + OngDoModelPath + " thieu clip Writing (co: " +
                             string.Join(", ", all.Select(c => c.name)) + ")");
            return null;
        }

        // Giu file cu (cung GUID), chi lam lai ben trong
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(OngDoControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(OngDoControllerPath);
        ClearController(controller);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        var sm = controller.layers[0].stateMachine;
        var idle = sm.AddState("Idle", new Vector3(300f, 0f, 0f));
        idle.motion = writing;
        sm.defaultState = idle;
        if (talking != null)
            sm.AddState("Talking", new Vector3(300f, 120f, 0f)).motion = talking;

        // Nghi tay: tu chen vao sau moi OngDoWritesBeforeRest vong viet, xong thi viet tiep (khong can script)
        if (rest != null)
        {
            var restState = sm.AddState("Rest", new Vector3(600f, 0f, 0f));
            restState.motion = rest;

            var toRest = idle.AddTransition(restState);
            toRest.hasExitTime = true;
            toRest.exitTime = OngDoWritesBeforeRest;
            toRest.duration = 0.5f;
            toRest.hasFixedDuration = true;

            var back = restState.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.5f;
            back.hasFixedDuration = true;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[NPC] Da tao Animator " + OngDoControllerPath + " (" +
                  string.Join(", ", controller.animationClips.Select(c => c.name)) + ")");
        return controller;
    }

    /// <summary>Toa do the gioi cua moi dinh (mesh tinh va mesh co xuong o tu the goc).</summary>
    private static List<Vector3> WorldPoints(GameObject go)
    {
        var pts = new List<Vector3>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            var m = mf.transform.localToWorldMatrix;
            try
            {
                pts.AddRange(mf.sharedMesh.vertices.Select(v => m.MultiplyPoint3x4(v)));
            }
            catch (Exception e)
            {
                // Mesh khong cho doc: dung 8 goc khung bounds (mat thong tin cai dau)
                Debug.LogWarning("[NPC] Khong doc duoc dinh cua " + mf.sharedMesh.name + ": " + e.Message);
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                    pts.Add(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            }
        }
        // Mesh co xuong: o Edit mode xuong dang o tu the goc (bind pose) nen dinh goc * ma tran renderer
        // = vi tri that. Khong dung BakeMesh: sai ti le khi object cha da bi doi scale.
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            var m = smr.transform.localToWorldMatrix;
            pts.AddRange(smr.sharedMesh.vertices.Select(v => m.MultiplyPoint3x4(v)));
        }
        return pts;
    }

    private static Bounds BoundsOf(List<Vector3> pts)
    {
        var b = new Bounds(pts[0], Vector3.zero);
        foreach (var p in pts) b.Encapsulate(p);
        return b;
    }

    /// <summary>Tam cac dinh o 15% tren cung (cai dau) so voi tam khoi, chi tinh mat phang ngang.</summary>
    private static Vector3 HeadOffset(List<Vector3> pts, Bounds b)
    {
        float cut = b.max.y - b.size.y * 0.15f;
        var top = pts.Where(p => p.y >= cut).ToList();
        if (top.Count == 0) return Vector3.zero;
        Vector3 c = top.Aggregate(Vector3.zero, (s, p) => s + p) / top.Count - b.center;
        c.y = 0f;
        return c;
    }

    private const string FruitStallName = "Fruit Stall - Fresh Tet Produce";
    private const string FruitVendorId = "nguoi_ban_trai_cay";

    /// <summary>
    /// Chi ban trai cay (model CoGai) dung truoc gian trai cay, quay mat ra giua cho.
    /// Chua co thi tao moi; da co thi chi gan lai model + thoai.
    /// </summary>
    private static string PlaceFruitVendor(Scene scene)
    {
        if (!CoGai.Exists)
            return "Chi ban trai cay: chua co model " + CoGai.ModelPath + " -> bo qua";

        var npc = AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
            .FirstOrDefault(n => n != null && n.NpcId == FruitVendorId);
        if (npc == null)
        {
            var stall = FindInScene(scene, FruitStallName);
            if (stall == null)
                return "KHONG thay gian '" + FruitStallName + "' -> bo qua chi ban trai cay";

            Vector3 plaza = MarketLayoutTool.PlazaCenter(scene);
            Vector3 dir = plaza - stall.position;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : stall.forward;

            var go = new GameObject("NPC - Chi ban trai cay");
            Undo.RegisterCreatedObjectUndo(go, "Chi ban trai cay");
            go.transform.SetParent(FindOrCreate(scene, "NPCs").transform, false);
            float distance = ExtentToward(stall.gameObject, dir) + VendorGap;
            go.transform.SetPositionAndRotation(GroundAt(stall.position + dir * distance), Quaternion.LookRotation(dir));
            go.AddComponent<CapsuleCollider>().radius = 0.3f;
            npc = go.AddComponent<NPCController>();
        }

        const string name = "Chị bán trái cây";
        npc.Configure(FruitVendorId, name, NpcState.Idle, Color.white);
        npc.SetInteraction(3f);
        npc.ClearDialogues();
        npc.SetDefaultLines(
            new GuideLine(name, "Bưởi Năm Roi, quýt hồng, thanh long đây em ơi! Toàn hàng tươi mới hái."),
            new GuideLine(name, "Mua về bày mâm ngũ quả cho bà {ten} đi em, cầu sung vừa đủ xài nè!"));

        return ApplyCharacter(npc, CoGai, NpcState.Idle)
            ? "Chi ban trai cay: dat truoc '" + FruitStallName + "' tai " + Format(npc.transform.position)
            : "Chi ban trai cay: KHONG gan duoc model (xem Console)";
    }

    // ------------------------------------------------------------------ 20. tui xach cho anh di cho

    /// <summary>Vat lieu mot mau (URP Lit, khong texture); co roi thi chi cap nhat mau.</summary>
    private static Material ColorMaterial(string path, Color color, float smoothness)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// Gan tui xach tay phai cho anh di cho (clip Walk "Walking With Shopping Bag" nam tui vo hinh o tay phai):
    /// tui nilon do, bo la xanh + cuon giay vang thoi ra mieng tui. Hinh tu tao luc chay (CarriedBag).
    /// </summary>
    [MenuItem(MenuRoot + "20. Add Shopping Bag To Man Shopper (MapCho)", priority = 19)]
    public static void AddShoppingBagMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var npc = AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
            .FirstOrDefault(n => n != null && n.NpcId == ManShopperId);
        if (npc == null)
        {
            const string missing = "KHONG thay anh di cho (" + ManShopperId + ") -> chay menu 16 truoc";
            Debug.LogWarning("[NPC] " + missing);
            EditorUtility.DisplayDialog("NPC", missing, "OK");
            return;
        }

        string folder = AnhDiCho.Folder;
        var bag = ColorMaterial(folder + "/Bag_Red_Mat.mat", new Color(0.78f, 0.08f, 0.07f), 0.55f); // nilon do hoi bong
        var leaf = ColorMaterial(folder + "/Bag_Leaf_Mat.mat", new Color(0.18f, 0.45f, 0.15f), 0.2f);
        var paper = ColorMaterial(folder + "/Bag_Paper_Mat.mat", new Color(0.93f, 0.72f, 0.18f), 0.3f);
        AssetDatabase.SaveAssets();

        var carried = npc.GetComponent<CarriedBag>();
        if (carried == null)
            carried = Undo.AddComponent<CarriedBag>(npc.gameObject);
        Undo.RecordObject(carried, "Tui xach");
        carried.Configure(true, bag, leaf, paper);
        EditorUtility.SetDirty(carried);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        const string text = "Anh di cho: da gan tui nilon do o tay phai (co bo la + cuon giay thoi ra). Tui hien khi bam Play.";
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "20. Add Shopping Bag To Man Shopper (MapCho)", true)]
    private static bool CanAddShoppingBag() => CanEditScene();

    // ------------------------------------------------------------------ 19. sua chieu cao + chan cham dat

    /// <summary>
    /// Do lai moi NPC bang mesh that (khong phai khung bao luu san) roi phong / thu hinh "Model" cho dung
    /// chieu cao (Height x NpcSizeScale) va dat chan cham mat dat cua object goc. Khong tao lai model,
    /// khong doi vi tri / huong / thoai / Animator. Ong do (rig rieng) bo qua.
    /// </summary>
    [MenuItem(MenuRoot + "19. Fix NPC Heights + Grounding (MapCho)", priority = 18)]
    public static void FixNpcHeightsMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var lines = new List<string>();

        // Nhan vat chinh (chi do, khong sua): chi tinh mesh nguoi co xuong, bo qua Icosphere / vat khac
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            try
            {
                var body = temp.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault();
                if (body != null)
                    lines.Add("Nhan vat chinh (chi do): " + ExactBounds(body.gameObject).size.y.ToString("F2") + " m");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        foreach (var npc in AllTransforms(scene).Select(t => t.GetComponent<NPCController>()).Where(n => n != null))
        {
            var visual = npc.transform.Cast<Transform>().FirstOrDefault(c => c.name == "Model");
            if (visual == null)
                continue; // ong do: hinh rieng, khong co "Model"
            string asset = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(visual.gameObject);
            var character = AllCharacters.FirstOrDefault(c => c.ModelPath == asset);
            if (character == null)
            {
                lines.Add(npc.DisplayName + ": khong biet model '" + asset + "' -> bo qua");
                continue;
            }

            var before = ExactBounds(visual.gameObject);
            float rootY = npc.transform.position.y;
            Undo.RecordObject(visual, "Sua chieu cao NPC");
            FitVisual(visual, npc.transform, character.Height * NpcSizeScale);
            if (PrefabUtility.IsPartOfPrefabInstance(visual))
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
            var after = ExactBounds(visual.gameObject);
            lines.Add(npc.DisplayName + ": " + before.size.y.ToString("F2") + " -> " + after.size.y.ToString("F2") +
                      " m, chan " + (before.min.y - rootY).ToString("+0.00;-0.00") + " -> " + (after.min.y - rootY).ToString("+0.00;-0.00") + " m");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = string.Join("\n", lines);
        Debug.Log("[NPC] Sua chieu cao (mesh that):\n" + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "19. Fix NPC Heights + Grounding (MapCho)", true)]
    private static bool CanFixNpcHeights() => CanEditScene();

    // ------------------------------------------------------------------ 18. gay chong cho ba cu di cho

    private const string StickMaterialPath = NpcModelFolder + "/Ba/Ba_Stick_Mat.mat";

    /// <summary>
    /// Gan gay chong vao tay phai ba cu di cho (clip Walk "IV Pole Walking" nam mot cay cot vo hinh).
    /// Gay tu tao hinh luc chay (WalkingStick), mau go nau; chi tao file vat lieu, khong doi model / tuyen di.
    /// </summary>
    [MenuItem(MenuRoot + "18. Add Walking Stick To Grandma (MapCho)", priority = 17)]
    public static void AddWalkingStickMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var npc = AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
            .FirstOrDefault(n => n != null && n.NpcId == GrandmaShopperId);
        if (npc == null)
        {
            const string missing = "KHONG thay ba cu di cho (" + GrandmaShopperId + ") -> chay menu 9 truoc";
            Debug.LogWarning("[NPC] " + missing);
            EditorUtility.DisplayDialog("NPC", missing, "OK");
            return;
        }

        // Vat lieu go: cung shader voi vat lieu model cua ba (URP Lit), mau nau, khong texture
        var material = AssetDatabase.LoadAssetAtPath<Material>(StickMaterialPath);
        if (material == null)
        {
            var baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(Ba.MaterialPath);
            material = baseMaterial != null ? new Material(baseMaterial.shader) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, StickMaterialPath);
        }
        var wood = new Color(0.36f, 0.23f, 0.12f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", wood);
        if (material.HasProperty("_Color")) material.SetColor("_Color", wood);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();

        var stick = npc.GetComponent<WalkingStick>();
        if (stick == null)
            stick = Undo.AddComponent<WalkingStick>(npc.gameObject);
        Undo.RecordObject(stick, "Gay chong");
        stick.Configure(true, 1.1f, material);
        EditorUtility.SetDirty(stick);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        const string text = "Ba cu di cho: da gan gay chong tay phai (dai 1.1 m, go nau). Gay hien khi bam Play.";
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "18. Add Walking Stick To Grandma (MapCho)", true)]
    private static bool CanAddWalkingStick() => CanEditScene();

    // ------------------------------------------------------------------ 17. nguoi di cho di ngau nhien

    private const string WalkMapName = "Market Walk Map";
    private static readonly string[] ShopperIds = { ShopperId, GrandmaShopperId, WomanShopperId, ManShopperId };

    /// <summary>
    /// Nuong ban do loi di vang (luoi 0.5 m) + diem dung truoc moi gian vao object "Market Walk Map",
    /// roi cho moi nguoi di cho di ngau nhien theo ban do (khong theo tuyen co dinh nua).
    /// Tuyen cu (PatrolRoute) giu nguyen: bo ban do o NPC la quay lai tuyen cu.
    /// Chay lai sau khi son lai duong / dat lai quay hang.
    /// </summary>
    [MenuItem(MenuRoot + "17. Bake Walk Map + Random Shoppers (MapCho)", priority = 16)]
    public static void BakeWalkMapMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var soil = MarketSoilPath.Build(scene, 0.5f, out string soilError);
        if (soil == null || soil.RoadCount == 0)
        {
            Debug.LogWarning("[NPC] Khong nuong duoc ban do duong: " + soilError);
            EditorUtility.DisplayDialog("NPC", "Khong nuong duoc ban do duong: " + soilError, "OK");
            return;
        }

        var npcRoot = FindOrCreate(scene, "NPCs").transform;
        var mapTransform = npcRoot.Find(WalkMapName);
        if (mapTransform == null)
        {
            var go = new GameObject(WalkMapName);
            Undo.RegisterCreatedObjectUndo(go, "Ban do duong");
            go.transform.SetParent(npcRoot, false);
            mapTransform = go.transform;
        }
        var map = mapTransform.GetComponent<MarketWalkMap>();
        if (map == null)
            map = Undo.AddComponent<MarketWalkMap>(mapTransform.gameObject);
        Undo.RecordObject(map, "Ban do duong");

        var cells = soil.ExportCells(out Vector3 gridOrigin, out float cellSize, out int w, out int h);
        map.SetGrid(gridOrigin, cellSize, w, h, cells);

        // Diem dung truoc moi gian: o duong trong gan gian, lui vao ~1 m, mat nhin vao gian
        foreach (Transform old in mapTransform.Cast<Transform>().ToList())
            Undo.DestroyObjectImmediate(old.gameObject);
        var report = new List<string>();
        var stops = new List<Transform>();
        foreach (var stallName in ShopperStalls.Concat(new[] { WatermelonStallName }).Distinct())
        {
            var stall = FindInScene(scene, stallName);
            if (stall == null)
            {
                report.Add("Khong thay gian '" + stallName + "'");
                continue;
            }
            Vector3 center = MarketScaleFixer.VisualBounds(stall.gameObject).center;
            if (!soil.NearestWalkableInside(center, 15f, 1f, out Vector3 pos))
            {
                report.Add("'" + stallName + "': khong co duong trong pham vi 15 m");
                continue;
            }
            Vector3 look = center - pos;
            look.y = 0f;
            var stop = new GameObject("Stop - " + stallName).transform;
            Undo.RegisterCreatedObjectUndo(stop.gameObject, "Diem dung");
            stop.SetParent(mapTransform, false);
            stop.SetPositionAndRotation(pos, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : stall.rotation);
            stops.Add(stop);
        }
        map.SetStallStops(stops);
        EditorUtility.SetDirty(map);

        var shoppers = new List<string>();
        foreach (var npc in AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
                     .Where(n => n != null && (ShopperIds.Contains(n.NpcId) || IsCrowdShopper(n))))
        {
            Undo.RecordObject(npc, "Di ngau nhien");
            npc.SetWander(map);
            npc.Configure(npc.NpcId, npc.DisplayName, NpcState.Patrol, Color.white);
            MarkDirty(npc);
            shoppers.Add(npc.DisplayName);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = "Ban do duong: " + soil.WalkableCount + "/" + soil.RoadCount + " o trong (o 0.5 m), " + stops.Count + " diem dung truoc gian\n" +
                      "Di ngau nhien: " + (shoppers.Count > 0 ? string.Join(", ", shoppers) : "KHONG co nguoi di cho nao") +
                      (report.Count > 0 ? "\n\nLuu y:\n- " + string.Join("\n- ", report) : "");
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "17. Bake Walk Map + Random Shoppers (MapCho)", true)]
    private static bool CanBakeWalkMap() => CanEditScene();

    // ------------------------------------------------------------------ 15. tat hoi thoai nguoi di cho

    /// <summary>Tat [E] / hoi thoai cua 3 nguoi di cho trong MapCho (khong dat lai lo trinh, khong doi model).</summary>
    [MenuItem(MenuRoot + "15. Disable Shopper Dialogue (MapCho)", priority = 14)]
    public static void DisableShopperDialogueMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var ids = new[] { ShopperId, GrandmaShopperId, WomanShopperId, ManShopperId };
        var lines = new List<string>();
        foreach (var npc in AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
                     .Where(n => n != null && ids.Contains(n.NpcId)))
        {
            Undo.RecordObject(npc, "Tat hoi thoai nguoi di cho");
            npc.SetTalkable(false);
            MarkDirty(npc);
            lines.Add(npc.DisplayName + " (" + npc.NpcId + "): da tat hoi thoai");
        }
        if (lines.Count == 0)
            lines.Add("KHONG thay nguoi di cho nao trong MapCho");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = string.Join("\n", lines);
        Debug.Log("[NPC] Hoi thoai nguoi di cho:\n" + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "15. Disable Shopper Dialogue (MapCho)", true)]
    private static bool CanDisableShopperDialogue() => CanEditScene();

    // ------------------------------------------------------------------ 14. chan bam dat (IK)

    /// <summary>Bat IK Pass cho layer dau (GroundFootIK can no moi dat duoc chan). Tra ve true neu vua doi.</summary>
    private static bool EnableIkPass(AnimatorController controller)
    {
        var layers = controller.layers;
        if (layers.Length == 0 || layers[0].iKPass)
            return false;
        layers[0].iKPass = true;
        controller.layers = layers; // layers la ban sao: phai gan lai
        EditorUtility.SetDirty(controller);
        return true;
    }

    /// <summary>
    /// Chi bat IK Pass tren Animator cua moi NPC Humanoid (khong tao lai Animator / model, khong sua scene).
    /// NPCController tu gan GroundFootIK luc chay de chan bam dat doc.
    /// </summary>
    [MenuItem(MenuRoot + "14. Enable Foot IK On NPC Animators", priority = 13)]
    public static void EnableFootIkMenu()
    {
        var lines = new List<string>();
        foreach (var character in AllCharacters)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(character.ControllerPath);
            if (controller == null)
            {
                lines.Add(character.Prefix + ": chua co " + character.ControllerPath);
                continue;
            }
            lines.Add(character.Prefix + ": " + (EnableIkPass(controller) ? "da bat IK Pass" : "IK Pass da bat san"));
        }
        AssetDatabase.SaveAssets();

        string text = string.Join("\n", lines);
        Debug.Log("[NPC] Foot IK:\n" + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    // ------------------------------------------------------------------ 12. phong to NPC cho can nhan vat chinh

    /// <summary>
    /// He so phong to moi NPC (dat tren object goc). Chieu cao trong NpcCharacter la chieu cao "goc";
    /// hinh that = Height x NpcSizeScale. Nhan vat chinh cao 1.83 m.
    /// </summary>
    internal const float NpcSizeScale = 1.08f;

    // Scale goc cua 2 ong do trong MapCho (MarketScaleFixer dua ca cum ong do + ban ghe ve 1.45 m)
    private const float OngDoBaseScale = 0.5272727f;

    /// <summary>
    /// Dat scale object goc cua moi NPC trong MapCho = NpcSizeScale (gia tri tuyet doi: chay lai khong to them).
    /// Giu chan cham dung cho cu, khong tao lai model, khong doi vi tri / huong / thoai.
    /// </summary>
    [MenuItem(MenuRoot + "12. Scale NPCs To Player (MapCho)", priority = 11)]
    public static void ScaleNpcsMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var lines = new List<string>();
        foreach (var npc in AllTransforms(scene).Select(t => t.GetComponent<NPCController>()).Where(n => n != null))
        {
            var t = npc.transform;
            float before = ExactBounds(npc.gameObject).size.y;
            float oldMin = ExactBounds(npc.gameObject).min.y;
            if (Mathf.Abs(npc.SizeScale - NpcSizeScale) < 0.001f)
            {
                lines.Add(npc.DisplayName + ": da dung co (" + before.ToString("F2") + " m) -> bo qua");
                continue;
            }

            // Scale goc truoc khi phong to. Ban dau menu nay dat thang 1.08 (chua ghi SizeScale):
            // - NPC goc 1 -> da dung 1.08, chi ghi lai
            // - ong do goc 0.527 (MarketScaleFixer) bi thanh 1.08 (to gap doi) -> tra ve 0.527 roi moi nhan
            float old = t.localScale.y;
            float baseScale = old;
            if (Mathf.Abs(old - NpcSizeScale) < 0.001f)
                baseScale = npc.NpcId == "ong_do" ? OngDoBaseScale : 1f;
            else if (npc.SizeScale > 0.001f)
                baseScale = old / npc.SizeScale;

            Undo.RecordObject(t, "Phong to NPC");
            Undo.RecordObject(npc, "Phong to NPC");
            t.localScale = Vector3.one * (baseScale * NpcSizeScale);
            npc.SizeScale = NpcSizeScale;
            EditorUtility.SetDirty(npc);
            // Hinh ngoi lien ban ghe (ong do) co the khong co tam o chan: dua day hinh ve dung mat dat cu
            float newMin = ExactBounds(npc.gameObject).min.y;
            t.position += Vector3.up * (oldMin - newMin);
            if (PrefabUtility.IsPartOfPrefabInstance(t))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
            }
            lines.Add(npc.DisplayName + ": " + before.ToString("F2") + " -> " +
                      ExactBounds(npc.gameObject).size.y.ToString("F2") + " m (scale " + old.ToString("F3") + " -> " + t.localScale.y.ToString("F3") + ")");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = string.Join("\n", lines);
        Debug.Log("[NPC] Phong to NPC:\n" + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "12. Scale NPCs To Player (MapCho)", true)]
    private static bool CanScaleNpcs() => CanEditScene();

    // ------------------------------------------------------------------ 11. do chieu cao (chi doc, khong sua gi)

    private const string PlayerPrefabPath = "Assets/Project/Prefabs/Player/PlayerCharacter.prefab";

    /// <summary>Ghi ra Console chieu cao hinh that (Renderer bounds) cua Player va moi NPC trong MapCho. Khong luu scene.</summary>
    [MenuItem(MenuRoot + "11. Measure Heights (MapCho)", priority = 10)]
    public static void MeasureHeightsMenu()
    {
        if (EditorApplication.isPlaying)
        {
            MeasureLiveHeights();
            return;
        }
        if (!OpenMarketScene(out Scene scene))
            return;

        var lines = new List<string>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefab != null)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            try
            {
                var cc = temp.GetComponent<CharacterController>();
                var b = ExactBounds(temp);
                lines.Add("Player: hinh cao " + b.size.y.ToString("F2") + " m" +
                          (cc != null ? ", CharacterController " + (cc.height * temp.transform.lossyScale.y).ToString("F2") + " m" : ""));
                foreach (var r in temp.GetComponentsInChildren<Renderer>(true))
                    lines.Add("   " + r.name + " (" + r.GetType().Name + "): " + r.bounds.size.y.ToString("F2") + " m, scale " + r.transform.lossyScale.y.ToString("F3"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }
        else
        {
            lines.Add("KHONG thay " + PlayerPrefabPath);
        }

        foreach (var npc in AllTransforms(scene).Select(t => t.GetComponent<NPCController>()).Where(n => n != null))
            lines.Add(npc.DisplayName + " (" + npc.NpcId + "): hinh cao " + ExactBounds(npc.gameObject).size.y.ToString("F2") + " m");

        string text = string.Join("\n", lines);
        Debug.Log("[NPC] Chieu cao:\n" + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "11. Measure Heights (MapCho)", true)]
    private static bool CanMeasureHeights() => true;

    /// <summary>
    /// Dang Play: do tu the that (sau animation + IK) = do cao dinh dau so voi mat dat duoi chan,
    /// va do ha hong (hong luc nay so voi hong cua tu the dung thang trong avatar).
    /// </summary>
    private static void MeasureLiveHeights()
    {
        string Measure(Animator a, Transform root)
        {
            if (a == null || !a.isHuman)
                return "khong phai Humanoid";
            var head = a.GetBoneTransform(HumanBodyBones.Head);
            var hips = a.GetBoneTransform(HumanBodyBones.Hips);
            var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
            float ground = root.position.y;
            float headH = head.position.y - ground;
            float hipH = hips.position.y - ground;
            float feet = Mathf.Min(lf.position.y, rf.position.y) - ground;
            return "dau " + headH.ToString("F2") + " m, hong " + hipH.ToString("F2") + " m, chan thap nhat " + feet.ToString("+0.00;-0.00") + " m, scale " + root.lossyScale.y.ToString("F2");
        }

        var lines = new List<string>();
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
        if (player != null)
            lines.Add("Player: " + Measure(player.GetComponentInChildren<Animator>(), player.transform));
        foreach (var npc in UnityEngine.Object.FindObjectsByType<NPCController>(FindObjectsSortMode.None).OrderBy(n => n.name))
        {
            var a = npc.GetComponentInChildren<Animator>();
            var ik = a != null ? a.GetComponent<GroundFootIK>() : null;
            lines.Add(npc.DisplayName + " (" + npc.State + (ik != null ? ", IK" : "") + "): " + Measure(a, npc.transform));
        }

        string text = string.Join("\n", lines);
        Debug.Log("[NPC] Chieu cao luc choi:\n" + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    // ------------------------------------------------------------------ 10. chi ban trai cay sap trai cay

    private const string FruitWorkSpotName = "WorkSpot - Chi ban trai cay";
    private const float WorkGapToStall = 0.45f; // khoang cach tu nguoi toi mep ban khi sap trai cay

    /// <summary>
    /// Chi xu ly chi ban trai cay: thinh thoang quay vao gian, buoc toi ban, sap trai cay (PickUp) roi ve cho cu.
    /// Tao diem "WorkSpot - Chi ban trai cay" (keo duoc trong Scene neu dung chua dep), lam lai Animator
    /// (de co Walk neu da them CoGai@Walk.fbx). Khong doi vi tri / model cua chi.
    /// </summary>
    [MenuItem(MenuRoot + "10. Fruit Seller Arranges Fruit (MapCho)", priority = 9)]
    public static void FruitSellerWorkMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        string text = SetupFruitSellerWork(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "10. Fruit Seller Arranges Fruit (MapCho)", true)]
    private static bool CanEditSceneFruitWork() => CanEditScene();

    private static string SetupFruitSellerWork(Scene scene)
    {
        var npc = AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
            .FirstOrDefault(n => n != null && n.NpcId == FruitVendorId);
        if (npc == null)
            return "KHONG thay chi ban trai cay (" + FruitVendorId + ") -> chay menu 3 truoc";
        var stall = FindInScene(scene, FruitStallName);
        if (stall == null)
            return "KHONG thay gian '" + FruitStallName + "'";

        // Animator lam lai tai cho (giu GUID) de an Walk moi them; khong dung toi model
        var controller = BuildNpcController(CoGai.AnimFolder, CoGai.Prefix, CoGai.ControllerPath);
        var walk = controller != null ? controller.animationClips.FirstOrDefault(c => c.name == "Walk") : null;
        float walkSpeed = walk != null ? new Vector3(walk.averageSpeed.x, 0f, walk.averageSpeed.z).magnitude : 0f;
        if (walkSpeed < 0.3f || walkSpeed > 1.6f)
            walkSpeed = 0.9f; // Walk In Place / chua co Walk
        var gestures = controller != null
            ? IdleGestures.Where(g => controller.animationClips.Any(c => c.name == g)).ToList()
            : new List<string>();
        if (!gestures.Contains("PickUp"))
            return "Chi ban trai cay chua co dong tac PickUp (" + CoGai.AnimFolder + "/CoGai@PickUp.fbx)";

        // Mep ban gan chi nhat: ban tia ngang ve tam gian, khong trung collider thi lay khung hinh cua gian
        Vector3 home = npc.transform.position;
        Vector3 toStall = stall.position - home;
        toStall.y = 0f;
        if (toStall.sqrMagnitude < 0.01f)
            toStall = -npc.transform.forward;
        toStall.Normalize();

        Vector3 eye = home + Vector3.up * 0.9f;
        Vector3 edge;
        string how;
        var hit = Physics.RaycastAll(eye, toStall, 8f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => h.collider.transform.IsChildOf(stall))
            .OrderBy(h => h.distance)
            .FirstOrDefault();
        if (TableEdgeFromMesh(stall, home, toStall, out Vector3 meshEdge))
        {
            // Dinh luoi o tam cao mat ban (0.5-1.3 m) gan chi nhat, phia sau lung (khung bao ca gian rong qua, chi dung trong do)
            edge = meshEdge;
            how = "mat ban (luoi)";
        }
        else if (hit.collider != null)
        {
            edge = hit.point;
            how = "collider " + hit.collider.name;
        }
        else
        {
            edge = RendererBounds(stall.gameObject).ClosestPoint(eye);
            how = "khung hinh gian";
        }

        Vector3 flat = edge - home;
        flat.y = 0f;
        float edgeDistance = flat.magnitude;
        Vector3 face = edgeDistance > 0.05f ? flat / edgeDistance : toStall;
        float walkDistance = Mathf.Max(0f, edgeDistance - WorkGapToStall);
        // Da dung sat ban thi chi quay mat vao, khong buoc
        Vector3 spotPos = walkDistance < 0.25f ? home : GroundAt(home + face * walkDistance);

        var spot = FindInScene(scene, FruitWorkSpotName);
        if (spot == null)
        {
            var go = new GameObject(FruitWorkSpotName);
            Undo.RegisterCreatedObjectUndo(go, "WorkSpot chi ban trai cay");
            go.transform.SetParent(npc.transform.parent, false);
            spot = go.transform;
        }
        Undo.RecordObject(spot, "WorkSpot chi ban trai cay");
        spot.SetPositionAndRotation(spotPos, Quaternion.LookRotation(face));

        Undo.RecordObject(npc, "Chi ban trai cay lam viec");
        npc.SetAnimations(gestures, "Talking", 7f, 14f);
        npc.SetWork(spot, new[] { "PickUp" }, walkSpeed, 1, 2);
        MarkDirty(npc);

        return "Chi ban trai cay: sap trai cay tai " + Format(spotPos) +
               " (mep ban cach " + edgeDistance.ToString("F2") + " m theo " + how + ", buoc " +
               (spotPos == home ? "0" : walkDistance.ToString("F2")) + " m, toc do " + walkSpeed.ToString("F2") + " m/s, " +
               (walk != null ? "co Walk" : "CHUA co Walk -> xoay tai cho se bi truot, nen them CoGai@Walk.fbx") + ")";
    }

    /// <summary>
    /// Diem luoi cua gian o tam cao mat ban (0.5-1.3 m tren chan NPC), trong goc 70 do quanh huong ve gian,
    /// gan NPC nhat theo mat phang ngang. Bo qua dinh qua sat (&lt; 0.1 m, vd cot / mai ngay tren dau).
    /// </summary>
    private static bool TableEdgeFromMesh(Transform stall, Vector3 home, Vector3 toStall, out Vector3 edge)
    {
        edge = Vector3.zero;
        float best = float.MaxValue;
        foreach (var filter in stall.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = filter.sharedMesh;
            if (mesh == null) // trong Editor doc duoc dinh ca khi tat Read/Write
                continue;
            var m = filter.transform.localToWorldMatrix;
            foreach (var v in mesh.vertices)
            {
                Vector3 w = m.MultiplyPoint3x4(v);
                float h = w.y - home.y;
                if (h < 0.5f || h > 1.3f)
                    continue;
                Vector3 flat = w - home;
                flat.y = 0f;
                float d = flat.magnitude;
                if (d < 0.1f || d > 4f || Vector3.Angle(flat, toStall) > 70f)
                    continue;
                if (d < best)
                {
                    best = d;
                    edge = w;
                }
            }
        }
        return best < float.MaxValue;
    }

    // ------------------------------------------------------------------ 4. nguoi di cho

    private const string ShopperId = "nguoi_di_cho";
    private const string ShopperObjectName = "NPC - Chu di cho";
    private const string ShopperRouteName = "PatrolRoute - Chu di cho";

    // Cac gian chu di cho ghe qua (thieu gian nao thi bo qua)
    private static readonly string[] ShopperStalls =
    {
        FlowerStallName,
        FruitStallName,
        IncenseStallName,
        IngredientStallName,
        CalligraphyStallName,
    };

    private static string ShopperDebugImage =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/MarketGroundDebug/Route.png"));

    /// <summary>Bao loi ca ra Console (de con dau vet) lan hop thoai.</summary>
    private static void ShopperFail(string message)
    {
        Debug.LogWarning("[NPC] Dat nguoi di cho THAT BAI: " + message);
        EditorUtility.DisplayDialog("NPC", message, "OK");
    }

    [MenuItem(MenuRoot + "4. Place Market Shopper (MapCho)", priority = 3)]
    public static void PlaceMarketShopperMenu() => PlaceShopper(ChuTuShopper);

    /// <summary>Dat mot nguoi di cho di tuan giua cac gian tren lop duong dat (dung chung cho Chu Tu, Ba...).</summary>
    private static void PlaceShopper(ShopperSpec spec)
    {
        if (BlockedByPlayMode())
            return;
        string debugImage = Path.Combine(Path.GetDirectoryName(ShopperDebugImage), spec.DebugImageName);
        if (!spec.Character.Exists)
        {
            EditorUtility.DisplayDialog("NPC", "Chua co model nguoi di cho:\n" + spec.Character.ModelPath, "OK");
            return;
        }
        if (!OpenMarketScene(out Scene scene))
            return;

        var npcRoot = FindOrCreate(scene, "NPCs").transform;
        Vector3 plaza = MarketLayoutTool.PlazaCenter(scene);

        // Chi di tren duong dat vang da son len Terrain
        var soil = MarketSoilPath.Build(scene, 0.5f, out string soilError);
        if (soil == null || soil.RoadCount == 0)
        {
            ShopperFail("Khong dung duoc duong: " + soilError);
            return;
        }

        var report = new List<string>();
        Directory.CreateDirectory(Path.GetDirectoryName(debugImage));
        File.WriteAllLines(Path.Combine(Path.GetDirectoryName(debugImage), "Obstacles.txt"),
            new[] { "Vat the chan duong '" + soil.SoilLayerName + "' (" + soil.WalkableCount + "/" + soil.RoadCount + " o trong):" }
                .Concat(soil.BlockedBy));

        // Diem dung: o dat trong gan gian nhat, quay mat vao gian; xep theo vong quanh giua cho
        var candidates = new List<(float angle, Vector3 pos, Quaternion rot, string stall)>();
        foreach (var stallName in spec.Stalls)
        {
            var stall = FindInScene(scene, stallName);
            if (stall == null)
            {
                report.Add("Khong thay gian '" + stallName + "'");
                continue;
            }

            Vector3 center = MarketScaleFixer.VisualBounds(stall.gameObject).center;
            if (!soil.NearestWalkableInside(center, 15f, 1f, out Vector3 pos)) // lui vao ~1 m, khong dung sat mep co
            {
                report.Add("'" + stallName + "': khong co duong trong pham vi 15 m");
                continue;
            }

            Vector3 look = center - pos;
            look.y = 0f;
            var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : stall.rotation;
            Vector3 fromCenter = pos - plaza;
            candidates.Add((Mathf.Atan2(fromCenter.z, fromCenter.x), pos, rot, stallName));
        }

        // Noi cac gian bang duong tren dat; gian nao khong noi duoc (dat bi dut) thi bo qua
        var ordered = candidates.OrderBy(c => c.angle).ToList();
        if (spec.Reverse)
            ordered.Reverse();
        if (spec.StartHalfway && ordered.Count > 2)
            ordered = ordered.Skip(ordered.Count / 2).Concat(ordered.Take(ordered.Count / 2)).ToList();
        var kept = new List<(Vector3 pos, Quaternion rot, string stall)>();
        var legs = new List<List<Vector3>>(); // legs[i]: duong tu kept[i-1] toi kept[i]
        foreach (var c in ordered)
        {
            if (kept.Count == 0)
            {
                kept.Add((c.pos, c.rot, c.stall));
                legs.Add(new List<Vector3>());
                continue;
            }

            var leg = soil.FindPath(kept[kept.Count - 1].pos, c.pos);
            if (leg == null)
            {
                report.Add("'" + c.stall + "': duong dat khong noi toi -> bo qua");
                continue;
            }
            kept.Add((c.pos, c.rot, c.stall));
            legs.Add(leg);
        }

        // Khep vong: tu gian cuoi quay ve gian dau
        List<Vector3> closing = null;
        while (kept.Count >= 2 && (closing = soil.FindPath(kept[kept.Count - 1].pos, kept[0].pos)) == null)
        {
            report.Add("'" + kept[kept.Count - 1].stall + "': khong quay ve duoc gian dau -> bo qua");
            kept.RemoveAt(kept.Count - 1);
            legs.RemoveAt(legs.Count - 1);
        }

        if (kept.Count < 2 || closing == null)
        {
            soil.SaveRouteImage(debugImage, null, candidates.Select(c => c.pos).ToList());
            ShopperFail("Duong chi noi duoc " + kept.Count + " gian (can it nhat 2).\n- " + string.Join("\n- ", report) +
                        "\nXem anh: " + debugImage);
            return;
        }

        // Da co tuyen moi: xoa nguoi di cho + tuyen cu (that bai o tren thi giu nguyen cai cu)
        foreach (var old in npcRoot.GetComponentsInChildren<NPCController>(true).Where(n => n.NpcId == spec.Id).ToList())
            Undo.DestroyObjectImmediate(old.gameObject);
        var oldRoute = npcRoot.Find(spec.RouteName);
        if (oldRoute != null)
            Undo.DestroyObjectImmediate(oldRoute.gameObject);

        var route = new GameObject(spec.RouteName).transform;
        Undo.RegisterCreatedObjectUndo(route.gameObject, "Tuyen di cho");
        route.SetParent(npcRoot, false);
        var points = new List<Transform>();
        var stopPoints = new List<Transform>();
        int via = 0;

        void AddLeg(List<Vector3> leg, (Vector3 pos, Quaternion rot, string stall) stop)
        {
            // Cac diem re tren duong (bo diem cuoi = chinh gian hang)
            for (int i = 0; i < leg.Count - 1; i++)
            {
                var v = new GameObject("Via " + (++via)).transform;
                v.SetParent(route, false);
                v.position = leg[i];
                points.Add(v);
            }

            var p = new GameObject("Stop - " + stop.stall).transform;
            p.SetParent(route, false);
            p.SetPositionAndRotation(stop.pos, stop.rot);
            points.Add(p);
            stopPoints.Add(p);
        }

        // Bat dau o gian dau, roi lan luot cac gian, cuoi cung la duong ve gian dau (diem dau = diem cuoi vong)
        var first = new GameObject("Stop - " + kept[0].stall).transform;
        first.SetParent(route, false);
        first.SetPositionAndRotation(kept[0].pos, kept[0].rot);
        points.Add(first);
        stopPoints.Add(first);
        for (int i = 1; i < kept.Count; i++)
            AddLeg(legs[i], kept[i]);
        for (int i = 0; i < closing.Count - 1; i++)
        {
            var v = new GameObject("Via " + (++via)).transform;
            v.SetParent(route, false);
            v.position = closing[i];
            points.Add(v);
        }

        var stops = kept.Select(k => (angle: 0f, k.pos, k.rot, k.stall)).ToList();

        var go = new GameObject(spec.ObjectName);
        Undo.RegisterCreatedObjectUndo(go, "Nguoi di cho");
        go.transform.SetParent(npcRoot, false);
        go.transform.SetPositionAndRotation(points[0].position, points[0].rotation);
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.radius = 0.3f;
        var npc = go.AddComponent<NPCController>();

        npc.Configure(spec.Id, spec.DisplayName, NpcState.Patrol, Color.white);
        npc.SetInteraction(2.5f);
        npc.SetTalkable(false); // nguoi di cho chi di dao cho dong vui, chi nguoi ban hang moi noi chuyen
        npc.ClearDialogues();
        npc.SetDefaultLines(spec.Lines.Select(l => new GuideLine(spec.DisplayName, l)).ToArray());

        if (!ApplyCharacter(npc, spec.Character, NpcState.Patrol, out float walkSpeed))
        {
            Undo.DestroyObjectImmediate(go);
            Undo.DestroyObjectImmediate(route.gameObject);
            ShopperFail("Khong gan duoc model nguoi di cho (xem Console).");
            return;
        }

        // Walk In Place thi animation khong co toc do -> dung toc do di bo binh thuong
        float speed = spec.Speed > 0f ? spec.Speed : walkSpeed >= 0.4f && walkSpeed <= 2.5f ? walkSpeed : 1.2f;
        npc.SetPatrol(points, speed, spec.Wait, stopPoints);
        npc.SetAnimationSpeed(spec.AnimationSpeed);
        // Da nuong ban do duong (menu 17) thi di ngau nhien luon
        var walkMap = npcRoot.Find(WalkMapName)?.GetComponent<MarketWalkMap>();
        if (walkMap != null)
            npc.SetWander(walkMap);
        soil.SaveRouteImage(debugImage, points.Select(t => t.position).ToList(),
            stopPoints.Select(t => t.position).ToList());
        MarkDirty(npc);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string text = "Da dat " + spec.DisplayName + " (" + spec.Id + ") di tren lop duong '" + soil.SoilLayerName + "' (" + soil.WalkableCount + "/" + soil.RoadCount + " o trong), ghe " +
                      stops.Count + " gian:\n- " + string.Join("\n- ", stops.Select(s => s.stall)) +
                      "\n" + via + " diem re tren duong. Toc do di: " + speed.ToString("F2") + " m/s, dung moi gian ~" + spec.Wait.ToString("F0") + " giay" +
                      (report.Count > 0 ? "\n\nLuu y:\n- " + string.Join("\n- ", report) : "") +
                      "\nAnh tuyen: " + debugImage;
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    private sealed class ShopperSpec
    {
        public NpcCharacter Character;
        public string Id, DisplayName, ObjectName, RouteName, DebugImageName;
        public string[] Lines;
        public string[] Stalls;
        public bool Reverse, StartHalfway;
        public float Speed = -1f;          // < 0: theo animation Walk (hoac 1.2 m/s neu Walk In Place)
        public float Wait = 4f;            // giay dung moi gian
        public float AnimationSpeed = 1f;  // toc do phat animation
    }

    private static ShopperSpec ChuTuShopper => new ShopperSpec
    {
        Character = DanOngTrungNien, Id = ShopperId, DisplayName = "Chú Tư",
        ObjectName = ShopperObjectName, RouteName = ShopperRouteName, DebugImageName = "Route.png",
        Stalls = ShopperStalls,
        Lines = new[]
        {
            "Chợ Tết năm nay đông vui quá cháu ha!",
            "Chú đi mua ít mứt với cành đào về chưng. Cháu cũng đi chợ cho bà {ten} hả? Ngoan quá!"
        }
    };

    // Ba cu di cho: nguoc chieu Chu Tu, bat dau tu phia ben kia, di cham, dung lau
    private const string GrandmaShopperId = "ba_cu_di_cho";
    private static ShopperSpec GrandmaShopper => new ShopperSpec
    {
        Character = Ba, Id = GrandmaShopperId, DisplayName = "Bà cụ",
        ObjectName = "NPC - Ba cu di cho", RouteName = "PatrolRoute - Ba cu di cho", DebugImageName = "Route_BaCu.png",
        Stalls = ShopperStalls.Concat(new[] { WatermelonStallName }).ToArray(),
        Reverse = true, StartHalfway = true, Speed = 0.7f, Wait = 6f, AnimationSpeed = 0.85f,
        Lines = new[]
        {
            "Bà đi sắm ít mứt gừng với trà về cúng ông bà đây cháu.",
            "Chân bà chậm rồi, đi chợ Tết cũng phải nghỉ mấy bận. Cháu về nhà bà {ten} đó hả? Ngoan quá!"
        }
    };

    [MenuItem(MenuRoot + "9. Place Grandma Shopper (MapCho)", priority = 8)]
    public static void PlaceGrandmaShopperMenu() => PlaceShopper(GrandmaShopper);

    // Chi di cho: cung chieu Chu Tu nhung bat dau o nua ben kia vong (khong di sat nhau), ghe gian hoa + trai cay + dua hau + nhang
    private const string WomanShopperId = "chi_di_cho";
    private static ShopperSpec WomanShopper => new ShopperSpec
    {
        Character = ChiDiCho, Id = WomanShopperId, DisplayName = "Chị đi chợ",
        ObjectName = "NPC - Chi di cho", RouteName = "PatrolRoute - Chi di cho", DebugImageName = "Route_ChiDiCho.png",
        Stalls = new[] { FlowerStallName, FruitStallName, WatermelonStallName, IncenseStallName },
        // Walk goc 1.53 m/s (vo vang qua): di 1.2 m/s, animation phat 0.78x cho buoc chan khop (1.53 x 0.78 = 1.2)
        StartHalfway = true, Wait = 5f, Speed = 1.2f, AnimationSpeed = 0.78f,
        Lines = new[]
        {
            "Chị đi sắm ít hoa với trái cây về chưng Tết nè em.",
            "Chợ Tết đông vui ghê! Em cũng đi chợ giúp bà {ten} hả? Giỏi quá ha!"
        }
    };

    [MenuItem(MenuRoot + "13. Place Woman Shopper (MapCho)", priority = 12)]
    public static void PlaceWomanShopperMenu() => PlaceShopper(WomanShopper);

    [MenuItem(MenuRoot + "13. Place Woman Shopper (MapCho)", true)]
    private static bool CanPlaceWomanShopper() => CanEditScene();

    // Anh di cho: nguoc chieu Chu Tu tu dau vong (Ba cu nguoc chieu nhung bat dau nua vong), ghe nguyen lieu + ong do + trai cay + nhang
    private const string ManShopperId = "anh_di_cho";
    private static ShopperSpec ManShopper => new ShopperSpec
    {
        Character = AnhDiCho, Id = ManShopperId, DisplayName = "Anh đi chợ",
        ObjectName = "NPC - Anh di cho", RouteName = "PatrolRoute - Anh di cho", DebugImageName = "Route_AnhDiCho.png",
        Stalls = new[] { IngredientStallName, CalligraphyStallName, FruitStallName, IncenseStallName },
        Reverse = true, Wait = 4f,
        Lines = new[] { "Đi sắm Tết thôi em ơi!" } // nguoi di cho khong noi chuyen (talkable = false)
    };

    [MenuItem(MenuRoot + "16. Place Man Shopper (MapCho)", priority = 15)]
    public static void PlaceManShopperMenu() => PlaceShopper(ManShopper);

    [MenuItem(MenuRoot + "16. Place Man Shopper (MapCho)", true)]
    private static bool CanPlaceManShopper() => CanEditScene();

    // ------------------------------------------------------------------ 21. be di theo chi di cho

    private const string KidShopperId = "be_di_cho";
    private const string KidObjectName = "NPC - Be di cho";
    // Cho dung cua be theo huong chi: ben trai 0.7 m, lui sau 0.35 m (nhu dang nam tay me)
    private static readonly Vector3 KidFollowOffset = new Vector3(-0.7f, 0f, -0.35f);

    /// <summary>
    /// Dat be gai canh chi di cho va cho be di theo chi (NPCController.Follow). Chay lai thi xoa be cu, dat lai.
    /// Can chi di cho (menu 13) truoc; co ban do duong (menu 17) thi be khong buoc ra co / vao quay.
    /// </summary>
    [MenuItem(MenuRoot + "21. Place Kid Following Woman Shopper (MapCho)", priority = 20)]
    public static void PlaceKidShopperMenu()
    {
        if (BlockedByPlayMode())
            return;
        if (!BeDiCho.Exists)
        {
            string noModel = "Chua co model be: " + BeDiCho.ModelPath;
            Debug.LogWarning("[NPC] " + noModel);
            EditorUtility.DisplayDialog("NPC", noModel, "OK");
            return;
        }
        if (!OpenMarketScene(out Scene scene))
            return;

        var leader = AllTransforms(scene).Select(t => t.GetComponent<NPCController>())
            .FirstOrDefault(n => n != null && n.NpcId == WomanShopperId);
        if (leader == null)
        {
            const string missing = "KHONG thay chi di cho (" + WomanShopperId + ") -> chay menu 13 truoc";
            Debug.LogWarning("[NPC] " + missing);
            EditorUtility.DisplayDialog("NPC", missing, "OK");
            return;
        }

        var npcRoot = FindOrCreate(scene, "NPCs").transform;
        foreach (var old in npcRoot.GetComponentsInChildren<NPCController>(true).Where(n => n.NpcId == KidShopperId).ToList())
            Undo.DestroyObjectImmediate(old.gameObject);

        var walkMap = npcRoot.Find(WalkMapName)?.GetComponent<MarketWalkMap>();
        Vector3 forward = leader.transform.forward;
        forward.y = 0f;
        var facing = Quaternion.LookRotation(forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward);
        Vector3 pos = leader.transform.position + facing * KidFollowOffset;
        if (walkMap != null && !walkMap.IsWalkable(pos))
            pos = leader.transform.position + facing * new Vector3(-KidFollowOffset.x, 0f, KidFollowOffset.z);

        var go = new GameObject(KidObjectName);
        Undo.RegisterCreatedObjectUndo(go, "Be di cho");
        go.transform.SetParent(npcRoot, false);
        go.transform.SetPositionAndRotation(pos, facing);
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.radius = 0.22f;
        var npc = go.AddComponent<NPCController>();
        npc.Configure(KidShopperId, BeDiCho.DisplayName, NpcState.Patrol, Color.white);
        npc.SetInteraction(2f);
        npc.SetTalkable(false); // nguoi di cho khong noi chuyen
        npc.ClearDialogues();

        if (!ApplyCharacter(npc, BeDiCho, NpcState.Patrol, out float clipSpeed))
        {
            Undo.DestroyObjectImmediate(go);
            ShopperFail("Khong gan duoc model be (xem Console).");
            return;
        }

        // Toc do di binh thuong cua be (de chinh toc do animation khi duoi theo): theo clip Walk, In Place thi 1.0 m/s
        float speed = clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.0f;
        npc.SetPatrol(new List<Transform>(), speed, 0f);
        npc.SetFollow(leader, KidFollowOffset, walkMap);
        MarkDirty(npc);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = "Da dat " + BeDiCho.DisplayName + " (" + KidShopperId + ") di theo " + leader.DisplayName +
                      " (ben trai, lui sau chut). Clip Walk: " + clipSpeed.ToString("F2") + " m/s -> toc do goc " + speed.ToString("F2") + " m/s." +
                      (walkMap == null ? "\nLuu y: chua co ban do duong (menu 17) -> be di thang theo chi, co the cat qua co." : "");
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "21. Place Kid Following Woman Shopper (MapCho)", true)]
    private static bool CanPlaceKidShopper() => CanEditScene();

    /// <summary>Thay hinh NPC bang model co ban hoa (Mixamo, Humanoid). Tra ve false neu chua co model.</summary>
    internal static bool ApplyCoBanHoaModel(NPCController npc) => ApplyCharacter(npc, CoBanHoa, NpcState.Idle);

    private static bool ApplyCharacter(NPCController npc, NpcCharacter character, NpcState state)
    {
        return ApplyCharacter(npc, character, state, out _);
    }

    /// <summary>
    /// Thay hinh NPC bang model that + Animator rieng (Idle, dong tac, Talking, Walk neu co).
    /// walkSpeed = toc do buoc chan trong animation Walk (0 neu In Place / khong co). False neu chua co model.
    /// </summary>
    /// variant: bien the mau ao ({Prefix}_color_{variant}.png, tao bang NguonModel/_scripts/recolor_tex.py); null = ao goc.
    private static bool ApplyCharacter(NPCController npc, NpcCharacter character, NpcState state, out float walkSpeed, string variant = null)
    {
        walkSpeed = 0f;
        if (!character.Exists)
            return false;

        EnsureHumanoidImport(character.ModelPath);
        Material material;
        if (string.IsNullOrEmpty(variant))
        {
            material = TexturedMaterial(character.MaterialPath, character.TexturePath);
        }
        else
        {
            string texture = character.VariantTexturePath(variant);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texture) == null)
            {
                Debug.LogWarning("[NPC] Thieu texture bien the " + texture + " -> chay recolor_tex.py");
                return false;
            }
            material = TexturedMaterial(character.VariantMaterialPath(variant), texture);
        }
        if (!ReplaceNpcVisual(npc, character.ModelPath, material, character.Height))
            return false;

        var controller = BuildNpcController(character.AnimFolder, character.Prefix, character.ControllerPath);
        var animator = npc.GetComponentInChildren<Animator>();
        if (controller != null && animator != null)
        {
            animator.runtimeAnimatorController = controller;
            npc.SetAnimations(IdleGestures.Where(g => controller.animationClips.Any(c => c.name == g)),
                "Talking", 6f, 12f);

            var walk = controller.animationClips.FirstOrDefault(c => c.name == "Walk");
            if (walk != null)
                walkSpeed = new Vector3(walk.averageSpeed.x, 0f, walk.averageSpeed.z).magnitude;
        }

        // Model that da co mau rieng: bo nhuom mau
        npc.Configure(npc.NpcId, npc.DisplayName, state, Color.white);
        MarkDirty(npc);
        return true;
    }

    // Dong tac luc dung yen; thieu file nao thi bo qua dong tac do
    private static readonly string[] IdleGestures = { "Waving", "LookAround", "PickUp" };

    /// <summary>
    /// Tao Animator tu cac file "{prefix}@{Ten}.fbx" trong thu muc animation:
    /// Idle (lap, mac dinh), cac dong tac (chay 1 lan roi ve Idle), Talking (lap),
    /// Walk (lap, chuyen qua lai voi Idle theo tham so Speed ma NPCController gui khi di tuan).
    /// </summary>
    private static AnimatorController BuildNpcController(string animFolder, string prefix, string controllerPath)
    {
        var idle = ImportClip(animFolder, prefix, "Idle", true);
        if (idle == null)
        {
            Debug.LogWarning("[NPC] Thieu " + animFolder + "/" + prefix + "@Idle.fbx -> giu Animator cua Player");
            return null;
        }

        // GIU file cu (cung GUID) va chi lam lai ben trong: NPC trong scene / prefab dang tro toi file nay.
        // Xoa roi tao moi se doi GUID -> moi NPC dang dung mat Animator ("not playing an AnimatorController").
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        ClearController(controller);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float); // NPCController van gui Speed
        var sm = controller.layers[0].stateMachine;

        var idleState = sm.AddState("Idle", new Vector3(300f, 0f, 0f));
        idleState.motion = idle;
        sm.defaultState = idleState;

        int row = 0;
        foreach (var gesture in IdleGestures)
        {
            var clip = ImportClip(animFolder, prefix, gesture, false);
            if (clip == null)
                continue;

            var state = sm.AddState(gesture, new Vector3(600f, 80f * row++, 0f));
            state.motion = clip;
            var back = state.AddTransition(idleState);
            back.hasExitTime = true;
            back.exitTime = 0.92f;
            back.duration = 0.25f;
            back.hasFixedDuration = true;
        }

        var talk = ImportClip(animFolder, prefix, "Talking", true);
        if (talk != null)
            sm.AddState("Talking", new Vector3(300f, 160f, 0f)).motion = talk;

        var walk = ImportClip(animFolder, prefix, "Walk", true);
        if (walk != null)
        {
            var walkState = sm.AddState("Walk", new Vector3(0f, 0f, 0f));
            walkState.motion = walk;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.2f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.25f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        }

        EnableIkPass(controller);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[NPC] Da tao Animator " + controllerPath + " (" +
                  string.Join(", ", controller.animationClips.Select(c => c.name)) + ")");
        return controller;
    }

    /// <summary>Xoa het state, chuyen canh, tham so cua lop dau (giu nguyen file Animator).</summary>
    private static void ClearController(AnimatorController controller)
    {
        foreach (var p in controller.parameters.ToList())
            controller.RemoveParameter(p);

        var sm = controller.layers[0].stateMachine;
        foreach (var t in sm.anyStateTransitions.ToList())
            sm.RemoveAnyStateTransition(t);
        foreach (var t in sm.entryTransitions.ToList())
            sm.RemoveEntryTransition(t);
        foreach (var child in sm.stateMachines.ToList())
            sm.RemoveStateMachine(child.stateMachine);
        foreach (var child in sm.states.ToList())
            sm.RemoveState(child.state);
    }

    /// <summary>Import file Mixamo: Humanoid, giu nguyen vi tri (khong troi), dat ten clip = ten dong tac.</summary>
    private static AnimationClip ImportClip(string folder, string prefix, string name, bool loop)
    {
        string path = folder + "/" + prefix + "@" + name + ".fbx";
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
            return null;

        importer.globalScale = 100f;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importAnimation = true;

        var clips = importer.defaultClipAnimations;
        if (clips.Length == 0)
        {
            Debug.LogWarning("[NPC] " + path + " khong co animation");
            return null;
        }

        var clip = clips[0];
        clip.name = name;
        clip.loopTime = loop;
        clip.loopPose = loop;
        clip.lockRootRotation = true;
        clip.lockRootHeightY = true;
        // Walk co the khong phai In Place: khong bake XZ, Unity tach phan tien len ra goc
        // (applyRootMotion = false nen nhan vat dung tai cho, NPCController tu di chuyen)
        clip.lockRootPositionXZ = name != "Walk";
        clip.keepOriginalOrientation = true;
        clip.keepOriginalPositionY = true;
        clip.keepOriginalPositionXZ = true;
        importer.clipAnimations = new[] { clip };
        importer.SaveAndReimport();

        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == name);
    }

    /// <summary>
    /// Model tu Mixamo (tai len dang OBJ) bi hieu la don vi cm nen chi cao ~2 cm:
    /// phong to 100 lan, dat Rig = Humanoid, tao Avatar tu chinh model.
    /// </summary>
    private static void EnsureHumanoidImport(string modelPath)
    {
        var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null)
            return;

        bool changed = false;
        if (!Mathf.Approximately(importer.globalScale, 100f)) { importer.globalScale = 100f; changed = true; }
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }
        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.None; // dung material rieng ben duoi
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
            Debug.Log("[NPC] Da dat Scale 100 + Humanoid cho " + modelPath);
        }

        var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
            Debug.LogWarning("[NPC] Avatar cua " + modelPath + " chua hop le (Humanoid). Kiem tra Rig > Configure.");
    }

    private static Material TexturedMaterial(string materialPath, string texturePath)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            material = new Material(shader) { name = Path.GetFileNameWithoutExtension(materialPath) };
            AssetDatabase.CreateAsset(material, materialPath);
        }

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture != null)
        {
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        ApplyNormalMap(material, texturePath);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    /// <summary>
    /// Co {Ten}_normal.png canh {Ten}_color.png (bake cung UV, vd BaNha) thi gan lam normal map:
    /// da va nep ao co chieu sau. Khong co file thi bo qua (cac NPC cu giu nguyen).
    /// </summary>
    private static void ApplyNormalMap(Material material, string texturePath)
    {
        if (!texturePath.EndsWith("_color.png") || !material.HasProperty("_BumpMap"))
            return;

        string normalPath = texturePath.Substring(0, texturePath.Length - "_color.png".Length) + "_normal.png";
        if (AssetImporter.GetAtPath(normalPath) is not TextureImporter importer)
            return;

        if (importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }

        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");
    }

    /// <summary>Bo hinh cu (con "Model" va non la tam), gan model moi + Animator dung chung cua Player.</summary>
    private static bool ReplaceNpcVisual(NPCController npc, string modelPath, Material material, float height)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorPath);
        if (model == null || controller == null)
        {
            Debug.LogWarning("[NPC] Thieu model hoac Animator: " + modelPath + " / " + AnimatorPath);
            return false;
        }

        var root = npc.gameObject;
        if (PrefabUtility.IsPartOfPrefabInstance(root))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(root),
                PrefabUnpackMode.Completely, InteractionMode.UserAction);

        foreach (Transform child in root.transform.Cast<Transform>().ToList())
        {
            if (child.GetComponentInChildren<Renderer>(true) != null || child.GetComponentInChildren<Animator>(true) != null)
                Undo.DestroyObjectImmediate(child.gameObject);
        }

        // Moi NPC phong to deu NpcSizeScale (tren object goc) de dung canh nhan vat chinh cao 1.83 m khong bi nho
        Undo.RecordObject(root.transform, "Co NPC");
        root.transform.localScale = Vector3.one * NpcSizeScale;
        npc.SizeScale = NpcSizeScale;
        height *= NpcSizeScale;

        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.scene);
        Undo.RegisterCreatedObjectUndo(visual, "Model NPC");
        visual.name = "Model";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;

        if (material != null)
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();

        // Dua ve dung chieu cao, chan cham dat (ke ca khi import chua phong to).
        // Do bang mesh that (ExactBounds), khong dung Renderer.bounds: khung bao cua model co xuong to hon nguoi
        // ~10-15% -> NPC bi thu nho va bi nhac khoi dat (IK chan lai keo hong xuong -> khuyu goi).
        FitVisual(visual.transform, root.transform, height);

        var animator = visual.GetComponent<Animator>();
        if (animator == null)
            animator = Undo.AddComponent<Animator>(visual);
        animator.runtimeAnimatorController = controller;
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
        animator.applyRootMotion = false;
        // Luon chay animation: tranh Unity tuong NPC o ngoai man hinh (khung bao sai) roi dung hinh
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var capsule = root.GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            Undo.RecordObject(capsule, "Capsule NPC");
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
        }
        return true;
    }

    // ------------------------------------------------------------------ non la

    /// <summary>Doi non la cho NPC tam: gan vao xuong dau (Humanoid) de di theo animation.</summary>
    internal static void AddConicalHat(GameObject npc)
    {
        var animator = npc.GetComponentInChildren<Animator>();
        var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (head == null)
            return;

        var bounds = RendererBounds(npc);
        var hat = new GameObject("NonLa", typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(hat, "Non la");
        hat.GetComponent<MeshFilter>().sharedMesh = HatMesh();
        hat.GetComponent<MeshRenderer>().sharedMaterial = HatMaterial();

        // Dat theo the gioi: tam tren dinh dau, vanh ngang, roi gan vao xuong dau
        hat.transform.SetPositionAndRotation(
            new Vector3(head.position.x, bounds.max.y - 0.07f, head.position.z), Quaternion.identity);
        hat.transform.SetParent(head, true);
    }

    /// <summary>Luoi non hinh non (vanh rong ~0.68 m, cao 0.2 m), luu thanh asset de dung chung.</summary>
    private static Mesh HatMesh()
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(HatMeshPath);
        if (mesh != null)
            return mesh;

        const int segments = 32;
        const float radius = 0.34f;
        const float height = 0.2f;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        // Mat ngoai: moi phan mot tam giac rieng (dinh rieng) cho bong do canh net
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments;
            float a1 = (i + 1) * Mathf.PI * 2f / segments;
            int start = vertices.Count;
            vertices.Add(new Vector3(0f, height, 0f));
            vertices.Add(new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius));
            vertices.Add(new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius));
            triangles.AddRange(new[] { start, start + 1, start + 2 });
            // Mat trong (nhin tu duoi len)
            triangles.AddRange(new[] { start, start + 2, start + 1 });
        }

        mesh = new Mesh { name = "NonLa" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        System.IO.Directory.CreateDirectory(PrefabFolder);
        AssetDatabase.CreateAsset(mesh, HatMeshPath);
        return mesh;
    }

    private static Material HatMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(HatMaterialPath);
        if (material != null)
            return material;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        material = new Material(shader) { name = "NonLa" };
        var straw = new Color(0.88f, 0.80f, 0.58f);
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", straw);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", straw);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", 0.15f);
        if (material.HasProperty("_Cull"))
            material.SetFloat("_Cull", 0f); // hai mat

        AssetDatabase.CreateAsset(material, HatMaterialPath);
        return material;
    }

    internal static Transform FindInScene(Scene scene, string objectName)
    {
        return AllTransforms(scene).FirstOrDefault(t => t.name == objectName);
    }

    private static IEnumerable<Transform> AllTransforms(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            yield return t;
    }

    private static GameObject FindOrCreate(Scene scene, string objectName)
    {
        var existing = scene.GetRootGameObjects().FirstOrDefault(g => g.name == objectName);
        if (existing != null)
            return existing;

        var go = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(go, "Tao " + objectName);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);

        var bounds = renderers[0].bounds;
        foreach (var r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    /// <summary>
    /// Khung bao theo dinh mesh that (toa do the gioi). Mesh co xuong: tu tinh skinning
    /// (dinh = tong trong so * xuong.localToWorld * bindpose * dinh) theo tu the hien tai cua xuong,
    /// nen tinh ca scale cua moi object cha. Khong dung BakeMesh (bo qua scale cua cha -> do sai)
    /// hay Renderer.bounds (khung bao luu san, rong hon nguoi that ~10-15%).
    /// </summary>
    internal static Bounds ExactBounds(GameObject go)
    {
        bool any = false;
        var b = new Bounds();
        void Add(Vector3 p)
        {
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
            else b.Encapsulate(p);
        }

        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled)
                continue;
            if (r is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                var mesh = skinned.sharedMesh;
                var bones = skinned.bones;
                var bindposes = mesh.bindposes;
                var weights = mesh.boneWeights;
                var verts = mesh.vertices;
                if (bones == null || bones.Length == 0 || weights.Length != verts.Length)
                {
                    var m0 = skinned.transform.localToWorldMatrix;
                    foreach (var v in verts)
                        Add(m0.MultiplyPoint3x4(v));
                    continue;
                }

                var skin = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                    skin[i] = bones[i] != null && i < bindposes.Length
                        ? bones[i].localToWorldMatrix * bindposes[i]
                        : skinned.transform.localToWorldMatrix;

                for (int i = 0; i < verts.Length; i++)
                {
                    var w = weights[i];
                    Vector3 v = verts[i];
                    Vector3 p = skin[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 +
                                skin[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1 +
                                skin[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 +
                                skin[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                    float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                    Add(total > 0.0001f ? p / total : skinned.transform.localToWorldMatrix.MultiplyPoint3x4(v));
                }
            }
            else if (r is MeshRenderer)
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;
                var m = r.transform.localToWorldMatrix;
                foreach (var v in filter.sharedMesh.vertices)
                    Add(m.MultiplyPoint3x4(v));
            }
        }
        return any ? b : RendererBounds(go);
    }

    /// <summary>Phong / thu hinh cho cao dung height (m, the gioi) va dat day hinh cham mat dat cua root.</summary>
    private static void FitVisual(Transform visual, Transform root, float height)
    {
        var bounds = ExactBounds(visual.gameObject);
        if (bounds.size.y <= 0.0001f)
            return;
        visual.localScale *= height / bounds.size.y;
        bounds = ExactBounds(visual.gameObject);
        visual.position += Vector3.up * (root.position.y - bounds.min.y);
    }

    private static void MarkDirty(NPCController npc)
    {
        EditorUtility.SetDirty(npc);
        if (PrefabUtility.IsPartOfPrefabInstance(npc))
            PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
    }

    private static string Format(Vector3 v) => $"({v.x:F1}, {v.y:F1}, {v.z:F1})";
}
