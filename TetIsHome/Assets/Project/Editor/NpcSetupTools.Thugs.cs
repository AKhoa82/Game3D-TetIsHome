using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 23. Su kien "Dep loan cho Tet": 3 thanh niên pha phach (model ThanhNien, 3 mau ao) vao cho pha sap hoa,
/// sap trai cay, sap dua hau. Tao Animator rieng (Idle/Walk/Run/Punch/Throw/Hit/Death[/GetUp]), dat object
/// "Market Thug Event" (MarketThugEvent) + diem chay ra ngoai cong. Thanh nien de tat, su kien tu bat khi quest
/// dep_loan_cho dang lam. Chay lai bao nhieu lan cung duoc (xoa nhom cu, dat lai; Animator giu GUID).
/// </summary>
public static partial class NpcSetupTools
{
    private const string ThugEventName = "Market Thug Event";
    private const string ThugExitName = "Thug Exit (ngoai cong)";
    private const string MarketGateName = "Tet Market Festival Gate - South Entrance";
    private const string ThugControllerPath = NpcModelFolder + "/ThanhNien/ThanhNien_Enemy.controller";
    private const int ThugHealth = 40;

    private static readonly NpcCharacter ThanhNien = new NpcCharacter
    {
        Prefix = "ThanhNien", Height = 1.68f /* x NpcSizeScale = ~1.81 m */, ControllerName = "ThanhNien_Enemy",
        DefaultId = "thanh_nien", DisplayName = "Thanh niên",
    };

    private sealed class ThugSpec
    {
        public string Name;
        public string Variant;      // null = ao do goc
        public string StallName;
        public string VendorId;
    }

    private static readonly ThugSpec[] ThugSpecs =
    {
        new ThugSpec { Name = "Thanh niên áo đỏ", Variant = null, StallName = FlowerStallName, VendorId = "nguoi_ban_hoa" },
        new ThugSpec { Name = "Thanh niên áo đen", Variant = "Den", StallName = "Fruit Stall - Fresh Tet Produce", VendorId = "nguoi_ban_trai_cay" },
        new ThugSpec { Name = "Thanh niên áo xanh", Variant = "XanhDuong", StallName = "Vietnamese Fruit Stand - South East", VendorId = "nguoi_ban_dua_hau" },
    };

    [MenuItem(MenuRoot + "23. Place Market Thugs - Thanh nien pha phach (MapCho)", priority = 22)]
    public static void PlaceMarketThugsMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        if (!ThanhNien.Exists)
        {
            ShopperFail("Chua co model " + ThanhNien.ModelPath);
            return;
        }

        var npcRoot = FindOrCreate(scene, "NPCs").transform;
        var walkMap = npcRoot.Find(WalkMapName)?.GetComponent<MarketWalkMap>();
        if (walkMap == null)
        {
            ShopperFail("Chua co ban do duong (object 'NPCs/" + WalkMapName + "') -> chay menu 17 truoc.");
            return;
        }

        var report = new List<string>();
        var controller = BuildThugController(report);
        if (controller == null)
        {
            ShopperFail("Thieu " + ThanhNien.AnimFolder + "/ThanhNien@Idle.fbx");
            return;
        }
        EnsureHumanoidImport(ThanhNien.ModelPath);

        // Xoa nhom cu, giu vi tri diem chay ra neu da keo tay
        var old = npcRoot.Find(ThugEventName);
        Vector3? keptExit = null;
        if (old != null)
        {
            var oldExit = old.Find(ThugExitName);
            if (oldExit != null)
                keptExit = oldExit.position;
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        var root = new GameObject(ThugEventName);
        Undo.RegisterCreatedObjectUndo(root, "Thanh nien pha phach");
        root.transform.SetParent(npcRoot, false);
        var thugEvent = root.AddComponent<MarketThugEvent>();

        // Diem vao / chay ra: ngoai cong cho, huong tu giua cho ra cong
        var stops = walkMap.StallStops.Where(s => s != null).ToList();
        Vector3 center = stops.Count > 0
            ? stops.Aggregate(Vector3.zero, (a, s) => a + s.position) / stops.Count
            : walkMap.transform.position;
        var gate = FindInScene(scene, MarketGateName);
        Vector3 exitPos;
        if (keptExit.HasValue)
            exitPos = keptExit.Value;
        else if (gate != null)
        {
            Vector3 outward = gate.position - center;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : -gate.forward;
            exitPos = GroundAt(gate.position + outward * 6f);
        }
        else
        {
            exitPos = center;
            report.Add("KHONG thay cong '" + MarketGateName + "' -> diem chay ra dat giua cho, hay keo tay.");
        }

        var exit = new GameObject(ThugExitName).transform;
        exit.SetParent(root.transform, false);
        exit.position = exitPos;
        Vector3 inward = center - exitPos;
        inward.y = 0f;
        if (inward.sqrMagnitude < 0.01f)
            inward = Vector3.forward;
        inward.Normalize();
        exit.rotation = Quaternion.LookRotation(inward);
        Vector3 side = Vector3.Cross(Vector3.up, inward);

        var vendors = AllTransforms(scene).Select(t => t.GetComponent<NPCController>()).Where(n => n != null).ToList();
        var thugs = new List<ThanhNienAI>();
        for (int i = 0; i < ThugSpecs.Length; i++)
        {
            var spec = ThugSpecs[i];
            Vector3 pos = GroundAt(exitPos + side * ((i - 1) * 1.2f) - inward * (i == 1 ? 0.8f : 0f));
            var thug = CreateThug(spec, controller, root.transform, pos, inward, report);
            if (thug == null)
                continue;

            var stall = FindInScene(scene, spec.StallName);
            var stop = stops.FirstOrDefault(s => s.name == "Stop - " + spec.StallName);
            var vendor = vendors.FirstOrDefault(v => v.NpcId == spec.VendorId);
            if (stop == null)
                report.Add(spec.Name + ": KHONG thay 'Stop - " + spec.StallName + "' (menu 17) -> se dung yen pha o cho dung");
            if (vendor == null)
                report.Add(spec.Name + ": khong thay nguoi ban '" + spec.VendorId + "' (chi thieu loi keu)");
            thug.Setup(walkMap, stop, stall, vendor, exit);
            EditorUtility.SetDirty(thug);
            thugs.Add(thug);
            report.Add(spec.Name + " -> " + spec.StallName + (stall != null && stall.gameObject.isStatic ? " (sap Static: khong rung, chi rot do)" : ""));
        }

        var so = new SerializedObject(thugEvent);
        var list = so.FindProperty("thugs");
        list.arraySize = thugs.Count;
        for (int i = 0; i < thugs.Count; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = thugs[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        // Thanh nien de tat: su kien bat khi quest dep_loan_cho dang lam
        foreach (var thug in thugs)
            thug.gameObject.SetActive(false);

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        string msg = "Da dat " + thugs.Count + " thanh nien (tat san, bat khi quest 'dep_loan_cho' dang lam).\n" +
                     "Diem vao / chay ra: " + Format(exitPos) + " (keo '" + ThugExitName + "' neu can, chay lai menu giu vi tri).\n\n" +
                     string.Join("\n", report) + "\n\nNho Save scene (Ctrl+S).";
        Debug.Log("[NPC] " + msg.Replace("\n", " | "));
        EditorUtility.DisplayDialog("Thanh niên phá phách", msg, "OK");
    }

    [MenuItem(MenuRoot + "23. Place Market Thugs - Thanh nien pha phach (MapCho)", true)]
    private static bool CanPlaceMarketThugs() => CanEditScene();

    private static ThanhNienAI CreateThug(ThugSpec spec, AnimatorController controller, Transform parent,
        Vector3 position, Vector3 facing, List<string> report)
    {
        Material material;
        if (string.IsNullOrEmpty(spec.Variant))
            material = TexturedMaterial(ThanhNien.MaterialPath, ThanhNien.TexturePath);
        else
        {
            string texture = ThanhNien.VariantTexturePath(spec.Variant);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texture) == null)
            {
                report.Add(spec.Name + ": thieu " + texture + " -> dung ao goc (chay recolor_tex.py)");
                material = TexturedMaterial(ThanhNien.MaterialPath, ThanhNien.TexturePath);
            }
            else
                material = TexturedMaterial(ThanhNien.VariantMaterialPath(spec.Variant), texture);
        }

        var go = new GameObject(spec.Name);
        Undo.RegisterCreatedObjectUndo(go, "Thanh nien");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
        go.transform.localScale = Vector3.one * NpcSizeScale;
        float height = ThanhNien.Height * NpcSizeScale;

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ThanhNien.ModelPath);
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, go.scene);
        visual.name = "Model";
        visual.transform.SetParent(go.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
        FitVisual(visual.transform, go.transform, height);

        var animator = visual.GetComponent<Animator>();
        if (animator == null)
            animator = visual.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ThanhNien.ModelPath).OfType<Avatar>().FirstOrDefault();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // Va cham + trung don (PlayerCombat tim EnemyHealth qua collider). Kich thuoc theo don vi local (root scale 1.08)
        var capsule = go.AddComponent<CapsuleCollider>();
        float localHeight = height / NpcSizeScale;
        capsule.height = localHeight;
        capsule.radius = 0.3f;
        capsule.center = new Vector3(0f, localHeight * 0.5f, 0f);

        var health = go.AddComponent<EnemyHealth>();
        var hso = new SerializedObject(health);
        hso.FindProperty("maxHealth").intValue = ThugHealth;
        hso.ApplyModifiedPropertiesWithoutUndo();

        var target = go.AddComponent<QuestTarget>();
        var tso = new SerializedObject(target);
        tso.FindProperty("targetId").stringValue = MarketThugEvent.TargetId;
        tso.FindProperty("interactType").enumValueIndex = (int)ObjectiveType.Defeat;
        tso.ApplyModifiedPropertiesWithoutUndo();

        var ai = go.AddComponent<ThanhNienAI>();
        var aso = new SerializedObject(ai);
        aso.FindProperty("displayName").stringValue = spec.Name;
        aso.FindProperty("animator").objectReferenceValue = animator;
        aso.ApplyModifiedPropertiesWithoutUndo();

        // Toc do di / chay khop buoc chan: averageSpeed cua clip Humanoid tinh theo chieu cao hong
        float hip = HipHeight(visual.transform, go.transform);
        float walk = ClipSpeed(controller, "Walk") * hip;
        float run = ClipSpeed(controller, "Run") * hip;
        if (walk < 0.6f || walk > 2.2f) walk = 1.3f;
        if (run < 2f || run > 6.5f) run = 3.6f;
        ai.SetSpeeds(walk, run);
        report.Add(spec.Name + ": hong " + hip.ToString("F2") + " m, di " + walk.ToString("F2") + " m/s, chay " + run.ToString("F2") + " m/s");
        return ai;
    }

    private static float HipHeight(Transform visual, Transform root)
    {
        var hips = visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("Hips"));
        return hips != null ? Mathf.Max(0.3f, hips.position.y - root.position.y) : 1f;
    }

    private static float ClipSpeed(AnimatorController controller, string name)
    {
        var clip = controller.animationClips.FirstOrDefault(c => c.name == name);
        return clip != null ? new Vector3(clip.averageSpeed.x, 0f, clip.averageSpeed.z).magnitude : 0f;
    }

    /// <summary>
    /// Animator rieng cho thanh nien: chi co state, ThanhNienAI tu CrossFade theo ten (khong can tham so).
    /// Giu file cu (cung GUID) va chi lam lai ben trong.
    /// </summary>
    private static AnimatorController BuildThugController(List<string> report)
    {
        string folder = ThanhNien.AnimFolder;
        var idle = ImportThugClip(folder, "Idle", true);
        if (idle == null)
            return null;

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ThugControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ThugControllerPath);
        ClearController(controller);
        var sm = controller.layers[0].stateMachine;

        var idleState = sm.AddState("Idle", new Vector3(300f, 0f, 0f));
        idleState.motion = idle;
        sm.defaultState = idleState;

        var states = new (string name, bool loop, float speed)[]
        {
            ("Walk", true, 1f), ("Run", true, 1f), ("Punch", false, 1f),
            ("Throw", false, ThanhNienAI.ThrowAnimSpeed), ("Hit", false, 1f), ("Death", false, 1f), ("GetUp", false, 1f),
        };
        int row = 0;
        var names = new List<string> { "Idle" };
        foreach (var (name, loop, speed) in states)
        {
            var clip = ImportThugClip(folder, name, loop);
            if (clip == null)
            {
                if (name != "GetUp")
                    report.Add("Thieu clip ThanhNien@" + name + ".fbx");
                continue;
            }
            var state = sm.AddState(name, new Vector3(600f, 70f * row++, 0f));
            state.motion = clip;
            state.speed = speed;
            names.Add(name);
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        report.Add("Animator " + ThugControllerPath + ": " + string.Join(", ", names));
        return controller;
    }

    /// <summary>Nhu ImportClip, nhung Walk va Run deu khong bake XZ (clip Mixamo khong In Place).</summary>
    private static AnimationClip ImportThugClip(string folder, string name, bool loop)
    {
        string path = folder + "/ThanhNien@" + name + ".fbx";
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
            return null;

        var clip = clips[0];
        clip.name = name;
        clip.loopTime = loop;
        clip.loopPose = loop;
        clip.lockRootRotation = true;
        // Bake Y vao dang: nga xuong / dung day thi hong ha thap that (applyRootMotion = false bo qua root motion)
        clip.lockRootHeightY = true;
        clip.lockRootPositionXZ = name != "Walk" && name != "Run";
        clip.keepOriginalOrientation = true;
        clip.keepOriginalPositionY = true;
        clip.keepOriginalPositionXZ = true;
        importer.clipAnimations = new[] { clip };
        importer.SaveAndReimport();

        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
    }
}
