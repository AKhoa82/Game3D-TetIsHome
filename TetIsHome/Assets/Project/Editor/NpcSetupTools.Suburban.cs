using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 26. Nguoi o canh dong tren duong ve que - map 05_Suburban (scene cua Trang).
/// Giong menu 24/25: moi NPC cua map nam trong prefab nhom Prefabs/NPC/Maps/NPCs_05_Suburban.prefab,
/// scene chi them dung mot object.
///   - Bac Ba lam ruong (noi chuyen duoc) dung o bo ruong giua thua lua va duong dat, nhin ra duong
///   - Co Ba cay lua (vo bac, non la, noi chuyen duoc) dung canh bac
///   - Chu Nam lam ruong (lam canh) dung trong mot thua lua xa hon tren duong di
///   - Chu di cho ve (lam canh, xach tui) di qua lai tren duong dat
///   - Hai be (noi chuyen duoc) chay duoi nhau tren bo ruong
/// Chay lai menu: cap nhat thoai + model, GIU vi tri NPC va diem di da chinh trong prefab.
/// </summary>
public static partial class NpcSetupTools
{
    private const string SuburbanScenePath = "Assets/Project/Scenes/05_Suburban/05_Suburban.unity";
    private const string SuburbanGroupName = "NPCs_05_Suburban";
    private const string SuburbanGroupPrefabPath = MapPrefabFolder + "/" + SuburbanGroupName + ".prefab";
    private const string FarmerObject = "NPC - Bac lam ruong";
    private const string FarmerWifeObject = "NPC - Co cay lua";
    private const string FarmerTwoObject = "NPC - Chu Nam lam ruong";
    private const string RoadWalkerObject = "NPC - Chu di cho ve";
    private const string RoadRouteObject = "RoadRoute";
    private const string FieldKidAObject = "NPC - Be Tun";
    private const string FieldKidBObject = "NPC - Be Mit";
    private const string FieldKidRouteObject = "FieldKidRoute";
    private const string RicePatchComponent = "SuburbanRicePatchRenderer";
    private const string SuburbanSuggestedSpawn = "PLAYER_SPAWN_Suggested";
    private const string SuburbanExitScene = "03_ResidentialArea";
    private const string RoadLayerName = "layer_ground_road";

    // Thua ruong khong qua sat cho Player xuat hien (de thay bac tu xa khi di toi)
    private const float FarmerMinFromStart = 10f;
    // Nguoi lam ruong dung TRONG thua lua, cach mep phia duong chung nay (am = vao trong ruong); cach bo >= PaddyInset
    private static readonly float[] FieldWorkOffsets = { -3f, -2.5f, -3.5f, -2f, -4f };
    private const float PaddyInset = 0.8f;
    // Dung trong ruong nen tam bam E xa hon NPC thuong: dung o mep ruong van noi chuyen duoc
    private const float FieldTalkDistance = 4.5f;
    // Chu Nam: thua xa hon bac it nhat chung nay (theo huong di ve xom), dung trong ruong cach mep chung nay
    private const float FarmerTwoAhead = 22f;
    // Duong di cua chu di cho ve: cac moc doc duong (tinh tu ngang bac, theo huong di ve xom)
    private static readonly float[] RoadRouteMarks = { -12f, 0f, 12f, 24f, 36f };
    private const float FieldKidRunHalf = 3f;
    // Cac thua cung hang co tam lech Z it hon muc nay (hang rong ~27 m, thua lech nhau toi vai met)
    private const float RowTolerance = 8f;
    // Diem da luu ma xa bac hon muc nay / hai moc lien tiep xa hon muc nay = dat sai (ban dau) -> tinh lai
    private const float FieldKidMaxFromFarmer = 30f;
    private const float RoadMarkMaxGap = 20f;

    // Bac Ba / co Ba dung lai model cho nhung Animator RIENG: Idle = clip lam ruong ({Prefix}@Work.fbx, Mixamo
    // "Plant Tree"). Bac o cho / bac Sau / co ban hoa van dung Animator cu, khong cui cay giua cho.
    private static readonly NpcCharacter FieldFarmer = new NpcCharacter
    {
        Prefix = "BacBanNguyenLieu", Height = 1.68f, ControllerName = "BacBanNguyenLieu_Farmer",
        DefaultId = "bac_lam_ruong", DisplayName = "Bác Ba làm ruộng"
    };
    private static readonly NpcCharacter FieldFarmerWife = new NpcCharacter
    {
        Prefix = "CoBanHoa", Height = 1.62f, ControllerName = "CoBanHoa_Farmer",
        DefaultId = "co_cay_lua", DisplayName = "Cô Ba cấy lúa"
    };
    // Co Ba cay o thua sat duong ben canh (khong dung sat chong)
    private const float WifeMinApart = 8f;

    // Nong dan trang tri: moi nguoi mot thua (ke ca thua giua dong), cach nhau / cach NPC chinh >= FieldDecorSpacing.
    // Chi dung 2 model co clip cay lua; doi mau ao cho khac nhau. Seed co dinh: chay lai van ra cung cho.
    private const string FieldDecorPrefix = "NPC - Nong dan ";
    private const float FieldDecorSpacing = 12f;
    private const int FieldDecorSeed = 2026;
    private static readonly (NpcCharacter character, string variant)[] FieldDecor =
    {
        (FieldFarmerWife, "XanhCham"),
        (FieldFarmer, null),
        (FieldFarmerWife, "Den"),
        (FieldFarmerWife, null),
        (FieldFarmer, "XanhCham"),
        (FieldFarmerWife, "Nau"),
    };

    // Lam 2 vong clip (~19 s) roi dung thang nghi ~6 s, lap lai
    private const float FieldWorkLoops = 2f;
    private const float FieldRestSeconds = 6f;

    private sealed class SuburbanPlan
    {
        public Vector3 Start;
        public float Ahead = 1f; // +1: di ve xom la tang Z, -1: giam Z
        public List<(string name, Vector3 edge)> Edges = new List<(string name, Vector3 edge)>();
        // Da giac (X, Z the gioi) cua MOI thua lua, ke ca thua ben trong: de biet mot diem co nam trong ruong khong
        public Dictionary<string, Vector2[]> Paddies = new Dictionary<string, Vector2[]>();

        public bool InPaddy(Vector3 p, string only = null, float inset = 0f) =>
            Paddies.Where(kv => only == null || kv.Key == only).Any(kv => InsidePolygon(kv.Value, new Vector2(p.x, p.z), inset));
        public Terrain Terrain;
        public int RoadLayer = -1;
        public List<string> Notes = new List<string>();
    }

    [MenuItem(MenuRoot + "26. Place Field NPCs (05_Suburban)", priority = 25)]
    public static void PlaceFieldNpcsMenu()
    {
        if (BlockedByPlayMode())
            return;
        var missing = new[] { BacBanNguyenLieu, CoBanHoa, DanOngTrungNien, AnhDiCho, BeDiCho }
            .Where(c => !c.Exists).Select(c => c.ModelPath).ToList();
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("NPC", "Chua co model:\n" + string.Join("\n", missing), "OK");
            return;
        }
        if (!OpenSceneAt(SuburbanScenePath, out Scene scene))
            return;

        var plan = PlanSuburban(scene);
        string text = BuildSuburbanGroupPrefab(plan);
        if (text == null)
            return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SuburbanGroupPrefabPath);
        var instance = scene.GetRootGameObjects()
            .FirstOrDefault(go => PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab);
        if (instance == null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Dat NPC ngoai o");
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            text += "\n- Them " + SuburbanGroupName + " vao scene (object duy nhat cua NPC trong 05_Suburban)";
        }
        else
        {
            text += "\n- Scene da co " + SuburbanGroupName + ": chi cap nhat prefab";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        // Khong goi SceneView.FrameSelected: TerrainInspector cua Unity nem NullReferenceException o map nay
        Selection.activeGameObject = instance;
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "26. Place Field NPCs (05_Suburban)", true)]
    private static bool CanPlaceFieldNpcs() => CanEditScene();

    // ------------------------------------------------------------------ doc map

    private static SuburbanPlan PlanSuburban(Scene scene)
    {
        var plan = new SuburbanPlan();
        var start = FindInScene(scene, "PlayerRoot") ?? FindInScene(scene, SuburbanSuggestedSpawn);
        plan.Start = start != null ? start.position : Vector3.zero;
        if (start == null)
            plan.Notes.Add("Khong thay PlayerRoot -> tinh tu goc toa do");

        // Huong di ve xom = tu cho xuat phat toi cong sang 03_ResidentialArea
        var exit = AllTransforms(scene)
            .Select(t => t.GetComponent<ScenePortal>())
            .FirstOrDefault(p => p != null && new SerializedObject(p).FindProperty("targetSceneName")?.stringValue == SuburbanExitScene);
        if (exit != null && Mathf.Abs(exit.transform.position.z - plan.Start.z) > 1f)
            plan.Ahead = Mathf.Sign(exit.transform.position.z - plan.Start.z);
        else
            plan.Notes.Add("Khong thay cong sang " + SuburbanExitScene + " -> coi huong di ve xom la +Z");

        // Mep phia duong cua moi thua (duong dat chay ben phai, +X) = trung diem hai dinh co X lon nhat
        foreach (var t in AllTransforms(scene))
        {
            var patch = t.GetComponents<MonoBehaviour>().FirstOrDefault(m => m != null && m.GetType().Name == RicePatchComponent);
            if (patch == null)
                continue;
            var polygon = new SerializedObject(patch).FindProperty("polygon");
            if (polygon == null || polygon.arraySize < 3)
                continue;
            var world = Enumerable.Range(0, polygon.arraySize)
                .Select(i => polygon.GetArrayElementAtIndex(i).vector2Value)
                .Select(p => t.TransformPoint(new Vector3(p.x, 0f, p.y)))
                .ToList();
            plan.Paddies[t.name] = world.Select(p => new Vector2(p.x, p.z)).ToArray();
            var points = world.OrderByDescending(p => p.x).ToList();
            plan.Edges.Add((t.name, (points[0] + points[1]) * 0.5f));
        }
        // Moi hang co 3-4 thua: chi giu thua sat duong (X lon nhat trong hang), cac thua ben trong cach duong hang chuc met
        plan.Edges = plan.Edges
            .Where(e => !plan.Edges.Any(o => Mathf.Abs(o.edge.z - e.edge.z) < RowTolerance && o.edge.x > e.edge.x + 1f))
            .ToList();
        if (plan.Edges.Count == 0)
            plan.Notes.Add("Khong thay thua lua (" + RicePatchComponent + ") -> dat tam quanh cho xuat phat, nho chinh trong prefab");

        // Lop son "duong dat" tren Terrain de tim tim duong cho chu di cho ve
        foreach (var terrain in Terrain.activeTerrains)
        {
            var layers = terrain.terrainData.terrainLayers;
            int index = layers == null ? -1 : System.Array.FindIndex(layers, l => l != null && l.name == RoadLayerName);
            if (index < 0)
                continue;
            plan.Terrain = terrain;
            plan.RoadLayer = index;
            break;
        }
        return plan;
    }

    /// <summary>
    /// Bac Ba: trong thua lua sat duong gan cho xuat phat nhat (>= FarmerMinFromStart), cach mep phia duong
    /// vai met (dung giua dong, nguoi choi dung o mep ruong van noi chuyen duoc), nhin ra duong.
    /// </summary>
    private static void PlanFarmer(SuburbanPlan plan, out Vector3 spot, out Quaternion facing)
    {
        var ordered = plan.Edges
            .OrderBy(e => FlatDistance(e.edge, plan.Start) < FarmerMinFromStart ? 1 : 0)
            .ThenBy(e => FlatDistance(e.edge, plan.Start))
            .ToList();
        foreach (var (name, edge) in ordered)
        {
            if (TryEdgeSpot(plan, name, edge, FieldWorkOffsets, out spot))
            {
                facing = RoadFacing(spot, plan.Start);
                plan.Notes.Add("Bac Ba: trong thua " + name);
                return;
            }
        }
        spot = SuburbanGround(ordered.Count > 0 ? ordered[0].edge + Vector3.left * 2.5f : plan.Start + new Vector3(-4f, 0f, 8f));
        facing = RoadFacing(spot, plan.Start);
        plan.Notes.Add("Bac Ba: khong tim duoc cho trong ruong -> dat tam, nho chinh trong prefab");
    }

    /// <summary>
    /// Thu doc mep thua (giua, lech hai ben) voi tung khoang cach ra/vao mep (am = vao trong ruong);
    /// paddy != null thi diem phai nam trong thua do, cach bo it nhat PaddyInset. Lay cho trong dau tien.
    /// </summary>
    private static bool TryEdgeSpot(SuburbanPlan plan, string paddy, Vector3 edge, float[] offsets, out Vector3 spot)
    {
        foreach (float along in new[] { 0f, -3f, 3f, -6f, 6f })
        {
            foreach (float offset in offsets)
            {
                Vector3 ground = SuburbanGround(edge + new Vector3(offset, 0f, along));
                if (paddy != null && plan.Paddies.Count > 0 && !plan.InPaddy(ground, paddy, PaddyInset))
                    continue;
                if (!SuburbanSpotClear(ground, 0.4f))
                    continue;
                spot = ground;
                return true;
            }
        }
        spot = default;
        return false;
    }

    /// <summary>Nhin ra duong (+X), hoi xoay ve phia Player di toi de thay mat.</summary>
    private static Quaternion RoadFacing(Vector3 spot, Vector3 from)
    {
        Vector3 toStart = from - spot;
        toStart.y = 0f;
        Vector3 look = Vector3.right + (toStart.sqrMagnitude > 0.01f ? toStart.normalized * 0.6f : Vector3.zero);
        look.y = 0f;
        return Quaternion.LookRotation(look.normalized);
    }

    /// <summary>
    /// Co Ba cay o thua sat duong ke ben thua cua bac (gan bac nhat theo Z), cach bac >= WifeMinApart:
    /// van gan duong de noi chuyen, nhung khong dung sat chong.
    /// </summary>
    private static Vector3 PlanWife(SuburbanPlan plan, Vector3 farmer, List<Vector3> others)
    {
        // Khong vao thua cua bac hay cua nguoi khac (chu Nam...), cach moi nguoi >= WifeMinApart
        var avoid = new HashSet<string>(others.Append(farmer).Select(p => PaddyOf(plan, p)).Where(n => n != null));
        var next = plan.Edges
            .Where(e => !avoid.Contains(e.name))
            .OrderBy(e => Mathf.Abs(e.edge.z - farmer.z))
            .ToList();
        foreach (var (name, edge) in next)
        {
            if (TryEdgeSpot(plan, name, edge, FieldWorkOffsets, out Vector3 spot) &&
                others.Append(farmer).All(o => FlatDistance(spot, o) >= WifeMinApart))
            {
                plan.Notes.Add("Co Ba: trong thua " + name + " (canh thua cua bac)");
                return spot;
            }
        }
        plan.Notes.Add("Co Ba: khong con thua sat duong nao trong -> dat tam, nho chinh trong prefab");
        return SuburbanGround(farmer + new Vector3(0f, 0f, -WifeMinApart * plan.Ahead));
    }

    /// <summary>Ten thua lua chua diem nay (null neu khong nam trong thua nao).</summary>
    private static string PaddyOf(SuburbanPlan plan, Vector3 p) =>
        plan.Paddies.FirstOrDefault(kv => InsidePolygon(kv.Value, new Vector2(p.x, p.z), 0f)).Key;

    /// <summary>
    /// Nong dan trang tri: moi nguoi mot thua chua ai dung, rai ngau nhien (seed co dinh) khap canh dong,
    /// cach nhau va cach NPC chinh >= FieldDecorSpacing. Nguoi da co trong prefab va con trong ruong thi giu cho.
    /// </summary>
    private static void BuildFieldDecor(Transform root, SuburbanPlan plan, List<Vector3> taken, List<string> report)
    {
        var rng = new System.Random(FieldDecorSeed);
        var usedPaddies = new HashSet<string>(taken.Select(p => PaddyOf(plan, p)).Where(n => n != null));
        var placed = new List<string>();
        int kept = 0;

        for (int i = 0; i < FieldDecor.Length; i++)
        {
            var (character, variant) = FieldDecor[i];
            string objectName = FieldDecorPrefix + (i + 1);
            var old = root.Find(objectName);
            bool keep = old != null && !OutOfField(plan, old.position);

            Vector3 spot = Vector3.zero;
            Quaternion facing = Quaternion.identity;
            if (!keep && !TryRandomFieldSpot(plan, rng, usedPaddies, taken, out spot, out facing))
            {
                report.Add("Nong dan " + (i + 1) + ": het thua trong -> bo qua");
                continue;
            }

            var npc = MapNpc(root, objectName, spot, facing, 0.3f, out _);
            if (!keep)
                npc.transform.SetPositionAndRotation(spot, facing);
            else
                kept++;
            Vector3 pos = npc.transform.position;
            taken.Add(pos);
            string paddy = PaddyOf(plan, pos);
            if (paddy != null)
                usedPaddies.Add(paddy);

            ConfigureExtra(npc, "nong_dan_" + (i + 1), "Nông dân", NpcState.Idle);
            if (!ApplyCharacter(npc, character, NpcState.Idle, out _, variant))
            {
                report.Add("Nong dan " + (i + 1) + ": KHONG gan duoc model (xem Console)");
                continue;
            }
            MakeFieldWork(npc, character);
            // Lech nhip: moi nguoi bat dau o mot doan khac cua clip, lam nhanh / cham khac nhau mot chut
            npc.SetIdleStartTime((float)rng.NextDouble() * 2.5f);
            npc.SetAnimationSpeed(0.9f + (float)rng.NextDouble() * 0.2f);
            MarkDirty(npc);
            placed.Add((paddy ?? "?") + " " + Format(pos));
        }

        report.Add(placed.Count + " nong dan trang tri dang cay lua (lam canh" + (kept > 0 ? ", giu cho cu " + kept + " nguoi" : "") +
                   "): " + string.Join("; ", placed));
    }

    /// <summary>Chon ngau nhien mot thua chua ai dung, roi mot diem ngau nhien trong thua (cach bo, khong vuong, du xa nguoi khac).</summary>
    private static bool TryRandomFieldSpot(SuburbanPlan plan, System.Random rng, HashSet<string> usedPaddies,
        List<Vector3> taken, out Vector3 spot, out Quaternion facing)
    {
        var free = plan.Paddies.Keys.Where(n => !usedPaddies.Contains(n)).OrderBy(n => n).ToList();
        // Tron thu tu thua (Fisher-Yates) de rai khap dong
        for (int i = free.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (free[i], free[j]) = (free[j], free[i]);
        }

        foreach (var name in free)
        {
            var poly = plan.Paddies[name];
            float minX = poly.Min(p => p.x), maxX = poly.Max(p => p.x);
            float minZ = poly.Min(p => p.y), maxZ = poly.Max(p => p.y);
            for (int attempt = 0; attempt < 30; attempt++)
            {
                var flat = new Vector2(Mathf.Lerp(minX, maxX, (float)rng.NextDouble()), Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble()));
                if (!InsidePolygon(poly, flat, PaddyInset + 0.4f))
                    continue;
                Vector3 ground = SuburbanGround(new Vector3(flat.x, 0f, flat.y));
                if (taken.Any(t => FlatDistance(t, ground) < FieldDecorSpacing) || !SuburbanSpotClear(ground, 0.4f))
                    continue;
                spot = ground;
                facing = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                usedPaddies.Add(name);
                return true;
            }
        }
        spot = default;
        facing = Quaternion.identity;
        return false;
    }

    /// <summary>Chu Nam: dung trong mot thua phia truoc (theo huong di ve xom), cach bac it nhat FarmerTwoAhead.</summary>
    private static Vector3 PlanFarmerTwo(SuburbanPlan plan, Vector3 farmer, Vector3 wife)
    {
        string wifePaddy = PaddyOf(plan, wife);
        var ahead = plan.Edges
            .Where(e => (e.edge.z - farmer.z) * plan.Ahead >= FarmerTwoAhead && e.name != wifePaddy)
            .OrderBy(e => (e.edge.z - farmer.z) * plan.Ahead)
            .ToList();
        foreach (var (name, edge) in ahead)
        {
            if (TryEdgeSpot(plan, name, edge, FieldWorkOffsets, out Vector3 spot) && FlatDistance(spot, wife) >= WifeMinApart)
            {
                plan.Notes.Add("Chu Nam: trong thua " + name);
                return spot;
            }
        }
        plan.Notes.Add("Chu Nam: khong co thua phia truoc con trong -> dat tam, nho chinh trong prefab");
        return SuburbanGround(farmer + new Vector3(-6f, 0f, FarmerTwoAhead * plan.Ahead));
    }

    /// <summary>Diem nam trong da giac (X, Z) va cach moi canh it nhat inset met.</summary>
    private static bool InsidePolygon(Vector2[] poly, Vector2 p, float inset)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        if (!inside || inset <= 0f)
            return inside;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 ab = poly[i] - poly[j];
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - poly[j], ab) / ab.sqrMagnitude) : 0f;
            if ((p - (poly[j] + ab * t)).magnitude < inset)
                return false;
        }
        return true;
    }

    /// <summary>Tim duong dat theo lop son Terrain; khong co thi lay mep thua + 10 m (duong cach mep lua ~10 m).</summary>
    private static Vector3 RoadPoint(SuburbanPlan plan, float z, float nearX)
    {
        if (plan.Terrain != null && plan.RoadLayer >= 0)
        {
            var data = plan.Terrain.terrainData;
            Vector3 origin = plan.Terrain.transform.position;
            float bestX = float.NaN, bestWeight = 0.35f;
            for (float x = nearX - 2f; x <= nearX + 22f; x += 0.5f)
            {
                float u = (x - origin.x) / data.size.x, v = (z - origin.z) / data.size.z;
                if (u < 0f || u > 1f || v < 0f || v > 1f)
                    continue;
                int ax = Mathf.Clamp(Mathf.RoundToInt(u * (data.alphamapWidth - 1)), 0, data.alphamapWidth - 1);
                int az = Mathf.Clamp(Mathf.RoundToInt(v * (data.alphamapHeight - 1)), 0, data.alphamapHeight - 1);
                float weight = data.GetAlphamaps(ax, az, 1, 1)[0, 0, plan.RoadLayer];
                if (weight > bestWeight)
                {
                    bestWeight = weight;
                    bestX = x;
                }
            }
            if (!float.IsNaN(bestX))
                return SuburbanGround(new Vector3(bestX, 0f, z));
        }
        return SuburbanGround(new Vector3(nearX + 10f, 0f, z));
    }

    /// <summary>Mep phia duong cua thua lua gan Z nhat (de do duong tu do).</summary>
    private static float EdgeXNear(SuburbanPlan plan, float z, float fallback)
    {
        if (plan.Edges.Count == 0)
            return fallback;
        return plan.Edges.OrderBy(e => Mathf.Abs(e.edge.z - z)).First().edge.x;
    }

    /// <summary>Hai be chay doc bo ruong (song song duong), phia truoc bac ~10 m, ngoai mep lua 2-3 m.</summary>
    private static void PlanFieldKids(SuburbanPlan plan, Vector3 farmer, out Vector3 a, out Vector3 b)
    {
        foreach (float ahead in new[] { 10f, 14f, 7f, 18f })
        {
            float z = farmer.z + ahead * plan.Ahead;
            float edgeX = EdgeXNear(plan, z, farmer.x - 2f);
            foreach (float offset in new[] { 2.5f, 3.5f, 1.6f })
            {
                Vector3 mid = new Vector3(edgeX + offset, 0f, z);
                Vector3 pa = SuburbanGround(mid - Vector3.forward * FieldKidRunHalf);
                Vector3 pb = SuburbanGround(mid + Vector3.forward * FieldKidRunHalf);
                if (SuburbanSpotClear(pa, 0.3f) && SuburbanSpotClear(pb, 0.3f) && SuburbanLineClear(pa, pb))
                {
                    a = pa;
                    b = pb;
                    return;
                }
            }
        }
        a = SuburbanGround(farmer + new Vector3(0f, 0f, 9f * plan.Ahead));
        b = SuburbanGround(farmer + new Vector3(0f, 0f, 15f * plan.Ahead));
        plan.Notes.Add("Hai be: bo ruong phia truoc bi vuong -> dat tam, nho chinh FieldKidRoute trong prefab");
    }

    /// <summary>Cho dung trong: khong cham vat nao ngoai mat dat (Terrain dua doc), NPC, Player.</summary>
    private static bool SuburbanSpotClear(Vector3 ground, float radius)
    {
        Vector3 bottom = ground + Vector3.up * (radius + 0.3f);
        Vector3 top = ground + Vector3.up * 1.7f;
        return !Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore)
            .Any(c => !(c is TerrainCollider) && IsHouseObstacle(c));
    }

    /// <summary>Doan thang a-b trong (kiem tra tung diem cach 1 m, bam theo mat dat).</summary>
    private static bool SuburbanLineClear(Vector3 a, Vector3 b)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(FlatDistance(a, b)));
        for (int i = 1; i < steps; i++)
        {
            if (!SuburbanSpotClear(SuburbanGround(Vector3.Lerp(a, b, i / (float)steps)), 0.3f))
                return false;
        }
        return true;
    }

    /// <summary>Map 05 co hai Terrain (chinh + vien ngoai): lay terrain chua diem do, khong thi raycast.</summary>
    private static Vector3 SuburbanGround(Vector3 position)
    {
        foreach (var terrain in Terrain.activeTerrains)
        {
            var local = position - terrain.transform.position;
            var size = terrain.terrainData.size;
            if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z)
                return new Vector3(position.x, terrain.SampleHeight(position) + terrain.transform.position.y, position.z);
        }
        return GroundAt(position);
    }

    // ------------------------------------------------------------------ prefab nhom

    private static string BuildSuburbanGroupPrefab(SuburbanPlan plan)
    {
        Directory.CreateDirectory(MapPrefabFolder);
        var report = new List<string>();

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(SuburbanGroupPrefabPath) != null;
        var root = exists ? PrefabUtility.LoadPrefabContents(SuburbanGroupPrefabPath) : new GameObject(SuburbanGroupName);
        try
        {
            // Nhom dat o goc toa do scene nen vi tri trong prefab = vi tri that trong map.
            // NPC / diem da co trong prefab thi giu cho cu; chi tinh vi tri cho cai moi.
            // Nguoi lam ruong dang dung NGOAI thua lua (ban dau dat tren bo) thi dua vao giua ruong.
            var oldFarmer = root.transform.Find(FarmerObject);
            bool moveFarmer = oldFarmer != null && OutOfField(plan, oldFarmer.position);
            Vector3 farmerSpot = Vector3.zero;
            Quaternion farmerFacing = Quaternion.identity;
            if (oldFarmer == null || moveFarmer)
                PlanFarmer(plan, out farmerSpot, out farmerFacing);
            var farmer = MapNpc(root.transform, FarmerObject, farmerSpot, farmerFacing, 0.3f, out bool newFarmer);
            if (moveFarmer)
                farmer.transform.SetPositionAndRotation(farmerSpot, farmerFacing);
            ConfigureFarmer(farmer);
            if (!ApplyCharacter(farmer, FieldFarmer, NpcState.Idle, out _, "Den"))
                return SuburbanFail("bac Ba");
            bool farmerWorks = MakeFieldWork(farmer, FieldFarmer);
            farmer.SetIdleStartTime(1.1f);
            MarkDirty(farmer);
            Vector3 farmerPos = farmer.transform.position;
            report.Add("Bac Ba lam ruong (bac_lam_ruong, ao den, noi chuyen duoc" + WorkNote(farmerWorks, FieldFarmer) + "): " +
                       Placed(newFarmer, farmerPos, moveFarmer));

            // Nguoi khac dang dung trong ruong (chu Nam neu da co) de co Ba khong dung sat
            var placedTwo = root.transform.Find(FarmerTwoObject);
            var others = root.transform.Cast<Transform>()
                .Where(t => t == placedTwo || t.name.StartsWith(FieldDecorPrefix))
                .Where(t => !OutOfField(plan, t.position))
                .Select(t => t.position)
                .ToList();
            var oldWife = root.transform.Find(FarmerWifeObject);
            bool moveWife = oldWife != null && (moveFarmer || OutOfField(plan, oldWife.position) ||
                                                others.Append(farmerPos).Any(o => FlatDistance(oldWife.position, o) < WifeMinApart));
            Vector3 wifeSpot = oldWife == null || moveWife ? PlanWife(plan, farmerPos, others) : Vector3.zero;
            var wife = MapNpc(root.transform, FarmerWifeObject, wifeSpot, RoadFacing(wifeSpot, plan.Start), 0.3f, out bool newWife);
            if (moveWife)
                wife.transform.SetPositionAndRotation(wifeSpot, RoadFacing(wifeSpot, plan.Start));
            ConfigureFarmerWife(wife);
            if (!ApplyCharacter(wife, FieldFarmerWife, NpcState.Idle, out _, "Nau"))
                return SuburbanFail("co Ba");
            bool wifeWorks = MakeFieldWork(wife, FieldFarmerWife);
            wife.SetIdleStartTime(0.4f);
            MarkDirty(wife);
            report.Add("Co Ba cay lua (co_cay_lua, non la, ao nau, noi chuyen duoc" + WorkNote(wifeWorks, FieldFarmerWife) + "): " +
                       Placed(newWife, wife.transform.position, moveWife));

            var oldTwo = root.transform.Find(FarmerTwoObject);
            bool moveTwo = oldTwo != null && OutOfField(plan, oldTwo.position);
            Vector3 twoSpot = oldTwo == null || moveTwo ? PlanFarmerTwo(plan, farmerPos, wife.transform.position) : Vector3.zero;
            var two = MapNpc(root.transform, FarmerTwoObject, twoSpot, RoadFacing(twoSpot, plan.Start), 0.3f, out bool newTwo);
            if (moveTwo)
                two.transform.SetPositionAndRotation(twoSpot, RoadFacing(twoSpot, plan.Start));
            ConfigureExtra(two, "chu_nam_lam_ruong", "Chú Năm làm ruộng", NpcState.Idle);
            if (!ApplyCharacter(two, DanOngTrungNien, NpcState.Idle, out _, "NauDo"))
                return SuburbanFail("chu Nam");
            two.SetIdleStartTime(1.3f);
            MarkDirty(two);
            report.Add("Chu Nam lam ruong (lam canh, ao nau do) trong ruong: " + Placed(newTwo, two.transform.position, moveTwo));

            BuildFieldDecor(root.transform, plan,
                new List<Vector3> { farmerPos, wife.transform.position, two.transform.position }, report);

            BuildRoadWalker(root.transform, plan, farmerPos, report);
            if (!BuildFieldKids(root.transform, plan, farmerPos, report))
                return null;

            PrefabUtility.SaveAsPrefabAsset(root, SuburbanGroupPrefabPath);
            report.AddRange(plan.Notes);
            return "Prefab " + SuburbanGroupPrefabPath + ":\n- " + string.Join("\n- ", report);
        }
        finally
        {
            if (exists)
                PrefabUtility.UnloadPrefabContents(root);
            else
                Object.DestroyImmediate(root);
        }
    }

    /// <summary>Chu di cho ve: di qua lai tren duong dat (cac moc doc duong, di roi quay lai), xach tui nilon.</summary>
    private static void BuildRoadWalker(Transform root, SuburbanPlan plan, Vector3 farmerPos, List<string> report)
    {
        var route = root.Find(RoadRouteObject);
        bool replanned = route != null && RoadRouteBroken(route);
        if (replanned)
        {
            // Ban dau do duong tu thua ben trong canh dong -> moc nhay lung tung: bo di, do lai
            Object.DestroyImmediate(route.gameObject);
            route = null;
        }
        bool newRoute = route == null;
        if (newRoute)
        {
            route = new GameObject(RoadRouteObject).transform;
            route.SetParent(root, false);
        }

        var marks = new List<Transform>();
        for (int i = 0; i < RoadRouteMarks.Length; i++)
        {
            float z = farmerPos.z + RoadRouteMarks[i] * plan.Ahead;
            Vector3 p = newRoute || route.Find("Point " + (i + 1)) == null
                ? RoadPoint(plan, z, EdgeXNear(plan, z, farmerPos.x))
                : Vector3.zero;
            marks.Add(MapPoint(route, "Point " + (i + 1), p));
        }
        // Di het duong roi quay ve: 1 2 3 4 5 4 3 2 (patrol lap vong theo danh sach)
        var loop = new List<Transform>(marks);
        for (int i = marks.Count - 2; i >= 1; i--)
            loop.Add(marks[i]);

        Vector3 dir = marks[1].position - marks[0].position;
        dir.y = 0f;
        var walker = MapNpc(root, RoadWalkerObject, marks[0].position,
            Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward), 0.3f, out bool created);
        if (replanned)
            walker.transform.SetPositionAndRotation(marks[0].position,
                Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward));
        ConfigureExtra(walker, "chu_di_cho_ve", "Chú đi chợ về", NpcState.Patrol);
        if (!ApplyCharacter(walker, AnhDiCho, NpcState.Patrol, out float clipSpeed, "XanhLa"))
        {
            report.Add("Chu di cho ve: KHONG gan duoc model (xem Console)");
            return;
        }
        float speed = clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.2f;
        // Chi dung nghi o hai dau duong; cac moc giua chi la cho re theo duong cong
        walker.SetPatrol(loop, speed, 2.5f, new[] { marks[0], marks[marks.Count - 1] });
        MarkDirty(walker);

        var bag = walker.GetComponent<CarriedBag>();
        if (bag == null)
            bag = walker.gameObject.AddComponent<CarriedBag>();
        string folder = AnhDiCho.Folder;
        bag.Configure(true,
            ColorMaterial(folder + "/Bag_Red_Mat.mat", new Color(0.78f, 0.08f, 0.07f), 0.55f),
            ColorMaterial(folder + "/Bag_Leaf_Mat.mat", new Color(0.18f, 0.45f, 0.15f), 0.2f),
            ColorMaterial(folder + "/Bag_Paper_Mat.mat", new Color(0.93f, 0.72f, 0.18f), 0.3f));
        EditorUtility.SetDirty(bag);

        report.Add("Chu di cho ve (lam canh, ao caro xanh, tui do) di qua lai " + marks.Count + " moc tren duong dat " +
                   Format(marks[0].position) + " -> " + Format(marks[marks.Count - 1].position) +
                   (newRoute ? (plan.RoadLayer >= 0 ? " (do theo lop son duong)" : " (KHONG thay lop son duong -> uoc luong, nho kiem tra)") : " (giu diem cu)") +
                   (replanned ? " - da do lai duong cu bi sai" : ""));
    }

    private static bool RoadRouteBroken(Transform route)
    {
        var points = Enumerable.Range(1, RoadRouteMarks.Length)
            .Select(i => route.Find("Point " + i)).ToList();
        if (points.Any(p => p == null))
            return false; // thieu diem: MapPoint tu bo sung, khong can lam lai ca duong
        for (int i = 1; i < points.Count; i++)
        {
            if (FlatDistance(points[i - 1].position, points[i].position) > RoadMarkMaxGap)
                return true;
        }
        return false;
    }

    /// <summary>Hai be chay duoi nhau tren bo ruong: Be Tun chay qua lai, Be Mit duoi theo.</summary>
    private static bool BuildFieldKids(Transform root, SuburbanPlan plan, Vector3 farmerPos, List<string> report)
    {
        var route = root.Find(FieldKidRouteObject);
        var oldA = route != null ? route.Find("Point A") : null;
        bool replanned = oldA != null && FlatDistance(oldA.position, farmerPos) > FieldKidMaxFromFarmer;
        if (replanned)
        {
            // Ban dau tinh tu thua ben trong canh dong -> be o xa tit: bo di, tinh lai
            Object.DestroyImmediate(route.gameObject);
            route = null;
        }
        bool newRoute = route == null;
        if (newRoute)
        {
            route = new GameObject(FieldKidRouteObject).transform;
            route.SetParent(root, false);
        }
        Vector3 runA = Vector3.zero, runB = Vector3.zero;
        if (newRoute)
            PlanFieldKids(plan, farmerPos, out runA, out runB);
        var pointA = MapPoint(route, "Point A", runA);
        var pointB = MapPoint(route, "Point B", runB);

        Vector3 run = pointB.position - pointA.position;
        run.y = 0f;
        var runFacing = Quaternion.LookRotation(run.sqrMagnitude > 0.01f ? run.normalized : Vector3.forward);

        var kidA = MapNpc(root, FieldKidAObject, pointA.position, runFacing, 0.22f, out _);
        if (replanned)
            kidA.transform.SetPositionAndRotation(pointA.position, runFacing);
        ConfigureKid(kidA, "be_tun", "Bé Tũn",
            ("Bé Tũn", "{ten} ơi, bọn em đang thi chạy trên bờ ruộng đấy!"),
            ("Bé Tũn", "Mẹ dặn không được nhảy xuống ruộng, lúa mới cấy còn non lắm."));
        if (!ApplyCharacter(kidA, BeDiCho, NpcState.Patrol, out float clipSpeed))
            return SuburbanFail("be Tun") != null;
        float speed = (clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.0f) * 1.25f;
        kidA.SetPatrol(new List<Transform> { pointA, pointB }, speed, 1.2f);
        kidA.SetAnimationSpeed(1.2f);
        MarkDirty(kidA);

        var kidB = MapNpc(root, FieldKidBObject, pointA.position + runFacing * KidFollowBehind, runFacing, 0.22f, out _);
        if (replanned)
            kidB.transform.SetPositionAndRotation(pointA.position + runFacing * KidFollowBehind, runFacing);
        ConfigureKid(kidB, "be_mit", "Bé Mít",
            ("Bé Mít", "Anh Tũn ơi, chờ em với!"),
            ("Bé Mít", "Tết này mẹ hứa mua cho em đôi dép mới đấy."));
        if (!ApplyCharacter(kidB, BeDiCho, NpcState.Patrol, out _, "Do"))
            return SuburbanFail("be Mit") != null;
        kidB.SetPatrol(new List<Transform>(), speed, 0f);
        kidB.SetFollow(kidA, KidFollowBehind, null);
        MarkDirty(kidB);

        report.Add("Be Tun (be_tun, ao vang) chay qua lai tren bo ruong " + Format(pointA.position) + " <-> " +
                   Format(pointB.position) + (replanned ? " (da tinh lai cho cu bi sai)" : newRoute ? "" : " (giu diem cu)") +
                   "; Be Mit (be_mit, ao do) duoi theo");
        return true;
    }

    /// <summary>
    /// Doi Animator rieng cua nguoi lam ruong: state "Idle" (NPCController quay ve sau khi noi chuyen)
    /// phat clip Work lap FieldWorkLoops vong, roi sang "Rest" (clip dung yen goc) ~FieldRestSeconds, roi lam tiep.
    /// Bo cac dong tac ngau nhien (vay tay...) de khong dang cui cay lai dung dau vay.
    /// </summary>
    private static bool MakeFieldWork(NPCController npc, NpcCharacter character)
    {
        npc.SetAnimations(new string[0], "Talking", 6f, 12f);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(character.ControllerPath);
        var work = ImportClip(character.AnimFolder, character.Prefix, "Work", true);
        if (controller == null || work == null)
        {
            Debug.LogWarning("[NPC] Thieu " + character.AnimFolder + "/" + character.Prefix + "@Work.fbx -> " +
                             npc.DisplayName + " chi dung yen");
            return false;
        }

        var sm = controller.layers[0].stateMachine;
        var idle = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle");
        if (idle == null)
            return false;
        foreach (var gesture in sm.states.Select(s => s.state).Where(s => IdleGestures.Contains(s.name)).ToList())
            sm.RemoveState(gesture);

        var stand = idle.motion as AnimationClip;
        idle.motion = work;
        if (stand != null)
        {
            var rest = sm.AddState("Rest", new Vector3(600f, 0f, 0f));
            rest.motion = stand;

            var toRest = idle.AddTransition(rest);
            toRest.hasExitTime = true;
            toRest.exitTime = FieldWorkLoops;
            toRest.duration = 0.5f;
            toRest.hasFixedDuration = true;

            var toWork = rest.AddTransition(idle);
            toWork.hasExitTime = true;
            toWork.exitTime = Mathf.Max(1f, FieldRestSeconds / Mathf.Max(0.5f, stand.length));
            toWork.duration = 0.5f;
            toWork.hasFixedDuration = true;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[NPC] Animator lam ruong " + character.ControllerPath + ": Idle = Work x" + FieldWorkLoops +
                  (stand != null ? ", nghi " + FieldRestSeconds + " s" : ""));
        return true;
    }

    private static string WorkNote(bool works, NpcCharacter character) =>
        works ? ", dang cay lua" : ", CHUA co " + character.Prefix + "@Work.fbx nen dung yen";

    private static string Placed(bool created, Vector3 position, bool moved = false) =>
        (created ? "dat moi " : moved ? "dua vao giua ruong " : "giu vi tri cu ") + Format(position);

    /// <summary>Dung ngoai moi thua lua (vd tren bo / duong). Khong doc duoc thua nao thi coi nhu trong ruong.</summary>
    private static bool OutOfField(SuburbanPlan plan, Vector3 position) =>
        plan.Paddies.Count > 0 && !plan.InPaddy(position);

    private static string SuburbanFail(string who)
    {
        EditorUtility.DisplayDialog("NPC", "KHONG gan duoc model " + who + " (xem Console)", "OK");
        return null;
    }

    // ------------------------------------------------------------------ thoai

    /// <summary>
    /// Bac lam ruong: chao nguoi chau ve que, chi duong ve xom, dan de chung cho hoang o bia rung.
    /// Khong co lua chon cong Niem Tin (Linh chon chi noi chuyen).
    /// </summary>
    private static void ConfigureFarmer(NPCController npc)
    {
        const string name = "Bác Ba làm ruộng";
        npc.Configure("bac_lam_ruong", name, NpcState.Idle, Color.white);
        npc.SetInteraction(FieldTalkDistance);
        npc.SetTalkable(true);
        npc.ClearDialogues();

        npc.AddDialogue(new NpcDialogue
        {
            questId = "ve_nha_ba",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Ơ, có phải cháu nhà bà không? Lâu lắm mới thấy cháu về quê!"),
                (name, "Cứ theo đường đất này đi thẳng là tới xóm. Bà ngóng cháu mấy hôm nay rồi đấy."),
                (name, "Ngoài bìa rừng có con chó hoang hay sủa, cháu đi đường cái cho an toàn nhé.")),
        });
        npc.AddDialogue(new NpcDialogue
        {
            questId = "hai_loc",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Đi hái lộc đấy à? Ngày xưa bác cũng hay đi hái lộc với bọn trẻ trong xóm."),
                (name, "Hái lấy một cành non thôi cháu, để cây còn đâm chồi cho năm sau.")),
        });

        npc.SetDefaultLines(
            new GuideLine(name, "Lúa xuân năm nay lên đều lắm, ra Giêng là xanh cả cánh đồng."),
            new GuideLine(name, "Làm nốt mấy bờ ruộng này rồi bác cũng về gói bánh chưng đây."));
        MarkDirty(npc);
    }

    /// <summary>Co Ba (vo bac Ba): cay not may hang lua, nhan nguoi chau mang loi hoi tham ve cho ba.</summary>
    private static void ConfigureFarmerWife(NPCController npc)
    {
        const string name = "Cô Ba cấy lúa";
        npc.Configure("co_cay_lua", name, NpcState.Idle, Color.white);
        npc.SetInteraction(FieldTalkDistance);
        npc.SetTalkable(true);
        npc.ClearDialogues();

        npc.AddDialogue(new NpcDialogue
        {
            questId = "ve_nha_ba",
            condition = NpcQuestCondition.Active,
            lines = Lines(
                (name, "Cháu về ăn Tết đấy à? Lớn quá, cô suýt không nhận ra."),
                (name, "Về cho cô gửi lời hỏi thăm bà nhé. Cấy xong mấy hàng này cô cũng sang chơi.")),
        });

        npc.SetDefaultLines(
            new GuideLine(name, "Cấy cho kịp trước Tết, ra Giêng là lúa bén rễ, xanh đều cả ruộng."),
            new GuideLine(name, "Ông nhà cô cứ đứng nói chuyện mãi, chẳng chịu làm gì cả!"));
        MarkDirty(npc);
    }

    /// <summary>NPC lam canh: co ten (de nhin trong Hierarchy) nhung khong noi chuyen.</summary>
    private static void ConfigureExtra(NPCController npc, string id, string name, NpcState state)
    {
        npc.Configure(id, name, state, Color.white);
        npc.SetTalkable(false);
        npc.ClearDialogues();
        MarkDirty(npc);
    }
}
