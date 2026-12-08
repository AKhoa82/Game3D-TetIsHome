using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 22. Khach di cho cho dong vui ngay giap Tet: dung lai model nguoi di cho da co, doi mau ao
/// (texture {Prefix}_color_{BienThe}.png tao bang NguonModel/_scripts/recolor_tex.py).
/// Moi khach di dao ngau nhien tren ban do duong (menu 17), khong noi chuyen.
/// </summary>
public static partial class NpcSetupTools
{
    private const string CrowdIdPrefix = "khach_cho_";
    private const string CrowdObjectPrefix = "NPC - Khach cho - ";

    private static bool IsCrowdShopper(NPCController npc) => npc.NpcId != null && npc.NpcId.StartsWith(CrowdIdPrefix);

    private enum CrowdProp { None, Stick, Bag }

    private sealed class CrowdShopper
    {
        public string Key;              // duoi id + ten object
        public string Name;             // ten hien thi
        public NpcCharacter Character;
        public string Variant;          // bien the mau ao
        public float Speed = -1f;       // < 0: theo clip Walk
        public float AnimationSpeed = 1f;
        public float StallChance = 0.35f;
        public CrowdProp Prop;
        public Color BagColor = new Color(0.78f, 0.08f, 0.07f);
        public string BagName = "Red";
        public string FollowKey;        // be: di theo khach co Key nay
    }

    // Toc do lay theo nguoi goc (Chi: 1.2 m/s, clip 0.78x; Ba: 0.7 m/s, 0.85x), lech nhe cho khong deu nhau
    private static CrowdShopper[] CrowdShoppers => new[]
    {
        new CrowdShopper { Key = "chi_ao_do", Name = "Chị áo đỏ", Character = ChiDiCho, Variant = "Do", Speed = 1.2f, AnimationSpeed = 0.78f, StallChance = 0.45f },
        new CrowdShopper { Key = "chi_ao_xanh", Name = "Chị áo xanh", Character = ChiDiCho, Variant = "XanhNgoc", Speed = 1.1f, AnimationSpeed = 0.72f, StallChance = 0.4f },
        new CrowdShopper { Key = "chi_ao_vang", Name = "Chị áo vàng", Character = ChiDiCho, Variant = "Vang", Speed = 1.25f, AnimationSpeed = 0.82f, StallChance = 0.35f },
        new CrowdShopper { Key = "be_ao_do", Name = "Bé áo đỏ", Character = BeDiCho, Variant = "Do", FollowKey = "chi_ao_xanh" },
        new CrowdShopper { Key = "anh_caro_do", Name = "Anh áo caro đỏ", Character = AnhDiCho, Variant = "Do", Prop = CrowdProp.Bag,
                           BagColor = new Color(0.9f, 0.45f, 0.6f), BagName = "Pink", StallChance = 0.3f },
        new CrowdShopper { Key = "anh_caro_xanh", Name = "Anh áo caro xanh", Character = AnhDiCho, Variant = "XanhLa", Prop = CrowdProp.Bag,
                           BagColor = new Color(0.15f, 0.35f, 0.75f), BagName = "Blue", AnimationSpeed = 0.95f },
        new CrowdShopper { Key = "chu_ao_trang", Name = "Chú áo trắng", Character = DanOngTrungNien, Variant = "Trang", AnimationSpeed = 0.95f, StallChance = 0.4f },
        new CrowdShopper { Key = "chu_ao_nau", Name = "Chú áo nâu", Character = DanOngTrungNien, Variant = "NauDo", AnimationSpeed = 1.05f },
        new CrowdShopper { Key = "ba_ao_tim", Name = "Bà áo tím", Character = Ba, Variant = "TimThan", Speed = 0.7f, AnimationSpeed = 0.85f,
                           Prop = CrowdProp.Stick, StallChance = 0.5f },
        new CrowdShopper { Key = "ba_ao_xanh", Name = "Bà áo xanh", Character = Ba, Variant = "XanhDen", Speed = 0.65f, AnimationSpeed = 0.8f,
                           Prop = CrowdProp.Stick, StallChance = 0.5f },
    };

    /// <summary>
    /// Xoa khach cu (id khach_cho_*) roi dat lai ca nhom o cho ngau nhien tren duong (cach nhau >= 2.5 m).
    /// Can ban do duong (menu 17). Vi tri co dinh theo seed: chay lai ra cung cho.
    /// </summary>
    [MenuItem(MenuRoot + "22. Place Tet Crowd Shoppers (MapCho)", priority = 21)]
    public static void PlaceCrowdShoppersMenu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        var npcRoot = FindOrCreate(scene, "NPCs").transform;
        var walkMap = npcRoot.Find(WalkMapName)?.GetComponent<MarketWalkMap>();
        if (walkMap == null)
        {
            ShopperFail("Chua co ban do duong (object 'NPCs/" + WalkMapName + "') -> chay menu 17 truoc.");
            return;
        }

        foreach (var old in npcRoot.GetComponentsInChildren<NPCController>(true).Where(IsCrowdShopper).ToList())
            Undo.DestroyObjectImmediate(old.gameObject);

        Vector3 plaza = MarketLayoutTool.PlazaCenter(scene);
        var taken = AllTransforms(scene).Select(t => t.GetComponent<NPCController>()).Where(n => n != null)
            .Select(n => n.transform.position).ToList();

        var randomState = Random.state;
        Random.InitState(20261208);
        var placed = new Dictionary<string, NPCController>();
        var report = new List<string>();
        try
        {
            foreach (var spec in CrowdShoppers)
            {
                NPCController npc = spec.FollowKey != null
                    ? PlaceCrowdFollower(spec, placed, npcRoot, walkMap, report)
                    : PlaceCrowdWanderer(spec, plaza, taken, npcRoot, walkMap, report);
                if (npc == null)
                    continue;
                placed[spec.Key] = npc;
                taken.Add(npc.transform.position);
                AddCrowdProp(npc, spec);
                MarkDirty(npc);
            }
        }
        finally
        {
            Random.state = randomState;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = "Da dat " + placed.Count + "/" + CrowdShoppers.Length + " khach di cho (di ngau nhien, khong noi chuyen):\n- " +
                      string.Join("\n- ", placed.Values.Select(n => n.DisplayName)) +
                      (report.Count > 0 ? "\n\nLuu y:\n- " + string.Join("\n- ", report) : "");
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "22. Place Tet Crowd Shoppers (MapCho)", true)]
    private static bool CanPlaceCrowdShoppers() => CanEditScene();

    private static NPCController PlaceCrowdWanderer(CrowdShopper spec, Vector3 plaza, List<Vector3> taken,
        Transform npcRoot, MarketWalkMap walkMap, List<string> report)
    {
        Vector3 pos = Vector3.zero;
        bool found = false;
        for (int i = 0; i < 40 && !found; i++)
        {
            if (!walkMap.RandomPoint(plaza, 3f, 28f, 0.8f, out pos))
                continue;
            found = taken.All(t => (new Vector3(t.x - pos.x, 0f, t.z - pos.z)).sqrMagnitude > 2.5f * 2.5f);
        }
        if (!found)
        {
            report.Add(spec.Name + ": khong tim duoc cho trong tren duong -> bo qua");
            return null;
        }
        pos.y = CrowdGroundY(pos);
        var facing = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        var npc = CreateCrowdNpc(spec, pos, facing, npcRoot, 0.3f, report, out float clipSpeed);
        if (npc == null)
            return null;

        float speed = spec.Speed > 0f ? spec.Speed : clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.2f;
        npc.SetPatrol(new List<Transform>(), speed, 4f);
        npc.SetAnimationSpeed(spec.AnimationSpeed);
        npc.SetWander(walkMap, spec.StallChance);
        return npc;
    }

    private static NPCController PlaceCrowdFollower(CrowdShopper spec, Dictionary<string, NPCController> placed,
        Transform npcRoot, MarketWalkMap walkMap, List<string> report)
    {
        if (!placed.TryGetValue(spec.FollowKey, out var leader))
        {
            report.Add(spec.Name + ": khong co nguoi lon de di theo (" + spec.FollowKey + ") -> bo qua");
            return null;
        }

        var facing = leader.transform.rotation;
        Vector3 pos = leader.transform.position + facing * KidFollowOffset;
        if (!walkMap.IsWalkable(pos))
            pos = leader.transform.position + facing * new Vector3(-KidFollowOffset.x, 0f, KidFollowOffset.z);
        pos.y = CrowdGroundY(pos);

        var npc = CreateCrowdNpc(spec, pos, facing, npcRoot, 0.22f, report, out float clipSpeed);
        if (npc == null)
            return null;
        float speed = clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.0f;
        npc.SetPatrol(new List<Transform>(), speed, 0f);
        npc.SetFollow(leader, KidFollowOffset, walkMap);
        return npc;
    }

    private static NPCController CreateCrowdNpc(CrowdShopper spec, Vector3 pos, Quaternion rot, Transform npcRoot,
        float radius, List<string> report, out float clipSpeed)
    {
        clipSpeed = 0f;
        var go = new GameObject(CrowdObjectPrefix + spec.Name);
        Undo.RegisterCreatedObjectUndo(go, "Khach di cho");
        go.transform.SetParent(npcRoot, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.AddComponent<CapsuleCollider>().radius = radius;
        var npc = go.AddComponent<NPCController>();
        npc.Configure(CrowdIdPrefix + spec.Key, spec.Name, NpcState.Patrol, Color.white);
        npc.SetInteraction(2.5f);
        npc.SetTalkable(false); // nguoi di cho khong noi chuyen
        npc.ClearDialogues();

        if (!ApplyCharacter(npc, spec.Character, NpcState.Patrol, out clipSpeed, spec.Variant))
        {
            Undo.DestroyObjectImmediate(go);
            report.Add(spec.Name + ": khong gan duoc model " + spec.Character.Prefix + "/" + spec.Variant + " (xem Console)");
            return null;
        }

        if (npc.GetComponentInChildren<Animator>()?.runtimeAnimatorController is AnimatorController controller)
            EnableIkPass(controller); // chan bam dat (GroundFootIK)
        return npc;
    }

    private static void AddCrowdProp(NPCController npc, CrowdShopper spec)
    {
        switch (spec.Prop)
        {
            case CrowdProp.Stick:
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(StickMaterialPath);
                if (material == null)
                {
                    Debug.LogWarning("[NPC] Chua co " + StickMaterialPath + " -> chay menu 18 mot lan de tao vat lieu gay");
                    break;
                }
                Undo.AddComponent<WalkingStick>(npc.gameObject).Configure(true, 1.1f, material);
                break;
            }
            case CrowdProp.Bag:
            {
                string folder = AnhDiCho.Folder;
                var bag = ColorMaterial(folder + "/Bag_" + spec.BagName + "_Mat.mat", spec.BagColor, 0.55f);
                var leaf = ColorMaterial(folder + "/Bag_Leaf_Mat.mat", new Color(0.18f, 0.45f, 0.15f), 0.2f);
                var paper = ColorMaterial(folder + "/Bag_Paper_Mat.mat", new Color(0.93f, 0.72f, 0.18f), 0.3f);
                AssetDatabase.SaveAssets();
                Undo.AddComponent<CarriedBag>(npc.gameObject).Configure(true, bag, leaf, paper);
                break;
            }
        }
    }

    /// <summary>Do cao mat dat tai p (bo qua collider cua NPC); khong trung gi thi giu nguyen.</summary>
    private static float CrowdGroundY(Vector3 p)
    {
        var hits = Physics.RaycastAll(p + Vector3.up * 10f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => h.collider.GetComponentInParent<NPCController>() == null)
            .OrderBy(h => Mathf.Abs(h.point.y - p.y)); // gan do cao ban do duong nhat (bo mai che / canh cay phia tren)
        foreach (var h in hits)
            return h.point.y;
        return p.y;
    }
}
