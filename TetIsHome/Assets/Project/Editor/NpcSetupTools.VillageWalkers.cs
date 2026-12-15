using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 28. Dan lang di lai trong khu xom - map 03_ResidentialArea (scene cua Khoa).
/// Dung lai model nguoi di cho, doi mau ao (giong menu 22). Moi nguoi di ngau nhien tren duong lang
/// (MarketWalkMap nuong tu cac object duong: MainDirtLane_*, CourtyardBrick_*...), thinh thoang ghe
/// truoc cua nha / goc cay da / dinh / goc tra. Khong noi chuyen, toi thi ve nha (NPCController.Night).
/// Chi sua prefab nhom NPCs_03_ResidentialArea cua Linh, scene 03 khong doi.
/// Chay lai: nuong lai ban do + diem ghe, cap nhat model; giu vi tri xuat phat da chinh tay trong prefab.
/// </summary>
public static partial class NpcSetupTools
{
    private const string VillageWalkMapName = "Village Walk Map";
    private const string VillagerIdPrefix = "dan_lang_";
    private const string VillagerObjectPrefix = "NPC - Dan lang - ";
    private const float VillageCell = 0.5f;

    // Mat duong lang (object co MeshCollider) - nguoi di chi buoc tren cac mat nay
    private static readonly string[] VillageRoadPrefixes =
    {
        "MainDirtLane_", "WestVillageLane_", "RearVillageLane_", "VillageCrossLane_", "InnerBrickLane_",
        "CourtyardBrick_", "MarketBrick_", "FrontYardWestLink_", "FrontHomesteadLink_", "MarketRearLink_",
        "TeaCornerLink_", "TeaCornerBay_", "PlazaApproach_", "RearCourtExit_", "HouseDoorstep_", "RearDoorstep_",
        "CourtyardGround", "MarketCourtyardGround",
    };

    // Noi dan lang ghe lai dung mot lat: (ten / tien to object, khoang cach toi thieu toi tam)
    private static readonly (string Name, bool Prefix, float MinDistance)[] VillageStopTargets =
    {
        ("HouseDoorstep_", true, 1.3f),
        ("RearDoorstep_", true, 1.3f),
        (BanyanTreeName, false, 0f),
        ("VillageCommunalHouse", false, 0f),
        ("VillageTeaCorner", false, 0f),
        ("VillageMarket", false, 0f),
        ("LanternStreet", false, 0f),
    };

    private static CrowdShopper[] VillageWalkers => new[]
    {
        new CrowdShopper { Key = "chi_ao_do", Name = "Chị áo đỏ", Character = ChiDiCho, Variant = "Do", Speed = 1.15f, AnimationSpeed = 0.75f, StallChance = 0.4f },
        new CrowdShopper { Key = "chi_ao_vang", Name = "Chị áo vàng", Character = ChiDiCho, Variant = "Vang", Speed = 1.05f, AnimationSpeed = 0.7f, StallChance = 0.35f },
        new CrowdShopper { Key = "be_ao_do", Name = "Bé áo đỏ", Character = BeDiCho, Variant = "Do", FollowKey = "chi_ao_vang" },
        new CrowdShopper { Key = "chu_ao_trang", Name = "Chú áo trắng", Character = DanOngTrungNien, Variant = "Trang", AnimationSpeed = 0.95f, StallChance = 0.4f },
        new CrowdShopper { Key = "chu_ao_nau", Name = "Chú áo nâu", Character = DanOngTrungNien, Variant = "NauDo", AnimationSpeed = 1.05f, StallChance = 0.3f },
        new CrowdShopper { Key = "bac_ao_den", Name = "Bác áo đen", Character = BacBanNguyenLieu, Variant = "Den", AnimationSpeed = 0.9f, StallChance = 0.5f },
        new CrowdShopper { Key = "anh_caro_do", Name = "Anh áo caro đỏ", Character = AnhDiCho, Variant = "Do", Prop = CrowdProp.Bag, StallChance = 0.3f },
        new CrowdShopper { Key = "ba_ao_tim", Name = "Bà áo tím", Character = Ba, Variant = "TimThan", Speed = 0.65f, AnimationSpeed = 0.8f,
                           Prop = CrowdProp.Stick, StallChance = 0.55f },
    };

    [MenuItem(MenuRoot + "28. Place Village Walkers (03_ResidentialArea)", priority = 28)]
    public static void PlaceVillageWalkersMenu()
    {
        if (BlockedByPlayMode())
            return;
        string text = PlaceVillageWalkers();
        if (text != null)
            EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "28. Place Village Walkers (03_ResidentialArea)", true)]
    private static bool CanPlaceVillageWalkers() => CanEditScene();

    /// <summary>Goi tu batchmode: -executeMethod NpcSetupTools.PlaceVillageWalkersBatch</summary>
    public static void PlaceVillageWalkersBatch()
    {
        string text = PlaceVillageWalkers();
        Debug.Log(text != null ? "[NPC] " + text : "[NPC] Dat dan lang THAT BAI");
        EditorApplication.Exit(text != null ? 0 : 1);
    }

    private static string PlaceVillageWalkers()
    {
        if (!OpenSceneAt(VillageScenePath, out Scene scene))
            return null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VillageGroupPrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[NPC] Chua co " + VillageGroupPrefabPath + " - chay menu 25 truoc");
            return null;
        }

        var notes = new List<string>();
        byte[] cells = BakeVillageGrid(scene, out Vector3 origin, out int w, out int h, out int road, out int free, notes);
        if (cells == null)
        {
            Debug.LogError("[NPC] Khong nuong duoc ban do duong lang: " + string.Join("; ", notes));
            return null;
        }

        var root = PrefabUtility.LoadPrefabContents(VillageGroupPrefabPath);
        try
        {
            // Ban do duong + diem ghe
            var mapTransform = root.transform.Find(VillageWalkMapName);
            if (mapTransform == null)
            {
                mapTransform = new GameObject(VillageWalkMapName).transform;
                mapTransform.SetParent(root.transform, false);
            }
            var map = mapTransform.GetComponent<MarketWalkMap>();
            if (map == null)
                map = mapTransform.gameObject.AddComponent<MarketWalkMap>();
            map.SetGrid(origin, VillageCell, w, h, cells);
            foreach (Transform old in mapTransform.Cast<Transform>().ToList())
                Object.DestroyImmediate(old.gameObject);
            var stops = BuildVillageStops(scene, mapTransform, origin, w, h, cells, notes);
            map.SetStallStops(stops);
            EditorUtility.SetDirty(map);

            // Cho da co nguoi: NPC trong prefab (be, Tung) + NPC trong scene ngoai prefab
            var taken = root.GetComponentsInChildren<NPCController>(true)
                .Where(n => n.NpcId == null || !n.NpcId.StartsWith(VillagerIdPrefix))
                .Select(n => n.transform.position).ToList();
            var anchors = stops.Select(s => s.position).ToList();
            if (anchors.Count == 0)
                anchors.Add(FindInScene(scene, VillageArrivalSpawn)?.position ?? Vector3.zero);

            var keep = new HashSet<string>();
            var placed = new Dictionary<string, NPCController>();
            var randomState = Random.state;
            Random.InitState(20261215);
            try
            {
                foreach (var spec in VillageWalkers)
                {
                    var npc = spec.FollowKey != null
                        ? PlaceVillageFollower(root.transform, spec, placed, map, notes)
                        : PlaceVillageWanderer(root.transform, spec, map, anchors, taken, notes);
                    if (npc == null)
                        continue;
                    placed[spec.Key] = npc;
                    keep.Add(npc.name);
                    taken.Add(npc.transform.position);
                    AddVillageProp(npc, spec);
                    MarkDirty(npc);
                }
            }
            finally
            {
                Random.state = randomState;
            }

            // Nguoi cu khong con trong danh sach thi bo
            foreach (var old in root.GetComponentsInChildren<NPCController>(true)
                         .Where(n => n.name.StartsWith(VillagerObjectPrefix) && !keep.Contains(n.name)).ToList())
                Object.DestroyImmediate(old.gameObject);

            PrefabUtility.SaveAsPrefabAsset(root, VillageGroupPrefabPath);

            bool inScene = scene.GetRootGameObjects().Any(go => PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab);
            notes.Insert(0, "Ban do duong lang: " + free + "/" + road + " o trong (o " + VillageCell + " m), " + stops.Count + " diem ghe");
            notes.Insert(1, "Dan lang (" + placed.Count + "/" + VillageWalkers.Length + ", di ngau nhien, khong noi chuyen): " +
                            string.Join(", ", placed.Values.Select(n => n.DisplayName)));
            notes.Add(inScene ? "Scene 03 da co " + VillageGroupName + ": khong sua scene" : "CANH BAO: scene 03 chua co " + VillageGroupName + " (chay menu 25)");
            return "Prefab " + VillageGroupPrefabPath + ":\n- " + string.Join("\n- ", notes);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ------------------------------------------------------------------ ban do duong lang

    private static bool IsVillageRoadName(Transform t)
    {
        for (; t != null; t = t.parent)
        {
            foreach (var prefix in VillageRoadPrefixes)
                if (t.name.StartsWith(prefix))
                    return true;
        }
        return false;
    }

    private static bool IsVillageRoad(Collider c) => c.enabled && !c.isTrigger && IsVillageRoadName(c.transform);

    /// <summary>
    /// Luoi 0.5 m. O la duong khi: lop duong son tren Terrain (road/path/dirt..., giong cho - MarketSoilPath)
    /// HOAC nam tren mat gach / san dang bat (CourtyardBrick_, MarketBrick_, CourtyardGround...).
    /// Cac object duong cu da tat (MainDirtLane_... inactive) khong tinh.
    /// O co vat chan ngang nguoi (nha, rao, ban ghe, Collision_Blockers...) = 1 (bi chiem), con lai = 2 (trong).
    /// </summary>
    private static byte[] BakeVillageGrid(Scene scene, out Vector3 origin, out int w, out int h,
        out int road, out int free, List<string> notes)
    {
        origin = Vector3.zero;
        w = h = road = free = 0;

        // 1. Mat gach / san dang hien
        var surfaces = AllTransforms(scene)
            .Where(t => t.gameObject.activeInHierarchy && IsVillageRoadName(t))
            .SelectMany(t => t.GetComponents<Renderer>().Where(r => r.enabled).Select(r => r.bounds)
                .Concat(t.GetComponents<Collider>().Where(IsVillageRoad).Select(c => c.bounds)))
            .Select(b => new Rect(b.min.x, b.min.z, b.size.x, b.size.z))
            .ToList();

        // 2. Lop duong son tren Terrain
        var soil = MarketSoilPath.Build(scene, VillageCell, out string soilError);
        if (soil != null && soil.RoadCount == 0)
            soil = null;
        notes.Add(soil != null
            ? "Lop duong Terrain: '" + soil.SoilLayerName + "' (" + soil.RoadCount + " o)"
            : "Terrain khong co lop duong (" + soilError + ") -> chi dung mat gach / san");
        notes.Add("Mat gach / san dang bat: " + surfaces.Count);

        if (soil == null && surfaces.Count == 0)
        {
            notes.Add("Khong co duong nao: khong co lop duong Terrain, khong co mat gach dang bat");
            return null;
        }

        Rect area;
        if (soil != null)
        {
            soil.ExportCells(out Vector3 soilOrigin, out float _, out int sw, out int sh);
            area = new Rect(soilOrigin.x, soilOrigin.z, sw * VillageCell, sh * VillageCell);
            origin.y = soilOrigin.y;
        }
        else
        {
            area = surfaces[0];
        }
        foreach (var r in surfaces)
            area = Rect.MinMaxRect(Mathf.Min(area.xMin, r.xMin), Mathf.Min(area.yMin, r.yMin),
                Mathf.Max(area.xMax, r.xMax), Mathf.Max(area.yMax, r.yMax));
        origin = new Vector3(area.xMin - 1f, origin.y, area.yMin - 1f);
        w = Mathf.CeilToInt((area.width + 2f) / VillageCell);
        h = Mathf.CeilToInt((area.height + 2f) / VillageCell);
        var cells = new byte[w * h];

        for (int z = 0; z < h; z++)
        {
            if (z % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("NPC", "Nuong ban do duong lang...", (float)z / h))
            {
                EditorUtility.ClearProgressBar();
                notes.Add("Da huy");
                return null;
            }
            for (int x = 0; x < w; x++)
            {
                var p = new Vector3(origin.x + (x + 0.5f) * VillageCell, 0f, origin.z + (z + 0.5f) * VillageCell);
                var xz = new Vector2(p.x, p.z);
                bool isRoad = soil != null && soil.IsRoad(p);
                for (int i = 0; i < surfaces.Count && !isRoad; i++)
                    isRoad = surfaces[i].Contains(xz);
                if (!isRoad)
                    continue;

                road++;
                bool blocked = !HouseSpotClear(VillageGroundAt(p), 0.3f);
                cells[z * w + x] = blocked ? (byte)1 : (byte)2;
                if (!blocked) free++;
            }
        }
        cells = CropVillageGrid(cells, ref origin, ref w, ref h);
        SaveVillageMapImage(cells, w, h, notes);
        EditorUtility.ClearProgressBar();
        if (free == 0)
        {
            notes.Add("Co " + road + " o duong nhung o nao cung bi chan");
            return null;
        }
        return cells;
    }

    /// <summary>Diem ghe: o trong gan cac cua nha / cay da / dinh..., mat nhin vao noi do.</summary>
    private static List<Transform> BuildVillageStops(Scene scene, Transform parent, Vector3 origin, int w, int h,
        byte[] cells, List<string> notes)
    {
        var stops = new List<Transform>();
        var targets = new List<Transform>();
        foreach (var (name, prefix, _) in VillageStopTargets)
        {
            var found = prefix
                ? AllTransforms(scene).Where(t => t.name.StartsWith(name)).ToList()
                : AllTransforms(scene).Where(t => t.name == name).Take(1).ToList();
            if (found.Count == 0)
                notes.Add("Khong thay '" + name + "' de lam diem ghe");
            targets.AddRange(found);
        }

        foreach (var target in targets)
        {
            float minDistance = VillageStopTargets.First(s => s.Prefix ? target.name.StartsWith(s.Name) : target.name == s.Name).MinDistance;
            var renderers = target.GetComponentsInChildren<Renderer>();
            Vector3 center = target.position;
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                center = b.center;
            }

            if (!NearestVillageCell(center, minDistance, 12f, origin, w, h, cells, out Vector3 pos))
            {
                notes.Add("'" + target.name + "': khong co duong trong trong 12 m -> bo diem ghe");
                continue;
            }
            pos = VillageGroundAt(pos);
            if (stops.Any(s => FlatDistance(s.position, pos) < 2f))
                continue; // hai noi qua gan nhau: mot diem la du

            Vector3 look = center - pos;
            look.y = 0f;
            var stop = new GameObject("Stop - " + target.name).transform;
            stop.SetParent(parent, false);
            stop.SetPositionAndRotation(pos, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : target.rotation);
            stops.Add(stop);
        }
        return stops;
    }

    /// <summary>O trong gan p nhat, cach p it nhat minDistance, xung quanh (8 o lan can) cung trong.</summary>
    private static bool NearestVillageCell(Vector3 p, float minDistance, float maxDistance, Vector3 origin, int w, int h,
        byte[] cells, out Vector3 best)
    {
        best = p;
        float bestD = float.MaxValue;
        int r = Mathf.CeilToInt(maxDistance / VillageCell);
        int cx = Mathf.FloorToInt((p.x - origin.x) / VillageCell), cz = Mathf.FloorToInt((p.z - origin.z) / VillageCell);
        for (int z = cz - r; z <= cz + r; z++)
        for (int x = cx - r; x <= cx + r; x++)
        {
            if (!VillageCellFree(x, z, w, h, cells))
                continue;
            bool inner = true;
            for (int dz = -1; dz <= 1 && inner; dz++)
                for (int dx = -1; dx <= 1 && inner; dx++)
                    inner = VillageCellFree(x + dx, z + dz, w, h, cells);
            if (!inner)
                continue;
            var c = new Vector3(origin.x + (x + 0.5f) * VillageCell, p.y, origin.z + (z + 0.5f) * VillageCell);
            float d = FlatDistance(c, p);
            if (d < minDistance || d > maxDistance || d >= bestD)
                continue;
            bestD = d;
            best = c;
        }
        return bestD < float.MaxValue;
    }

    /// <summary>Mat duong cao nhat tai p (gach san / dat lang nam tren Terrain); khong co thi lay mat dat thuong.</summary>
    private static Vector3 VillageGroundAt(Vector3 p)
    {
        float best = float.MinValue;
        foreach (var hit in Physics.RaycastAll(new Vector3(p.x, 50f, p.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
            if (IsVillageRoad(hit.collider) && hit.point.y > best)
                best = hit.point.y;
        return best > float.MinValue ? new Vector3(p.x, best, p.z) : GroundAt(p);
    }

    /// <summary>Cat luoi vua khung chua duong (+2 o) cho prefab nhe.</summary>
    private static byte[] CropVillageGrid(byte[] cells, ref Vector3 origin, ref int w, ref int h)
    {
        int x0 = w, z0 = h, x1 = -1, z1 = -1;
        for (int z = 0; z < h; z++)
        for (int x = 0; x < w; x++)
        {
            if (cells[z * w + x] == 0) continue;
            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
            z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z);
        }
        if (x1 < 0)
            return cells;
        x0 = Mathf.Max(0, x0 - 2); z0 = Mathf.Max(0, z0 - 2);
        x1 = Mathf.Min(w - 1, x1 + 2); z1 = Mathf.Min(h - 1, z1 + 2);
        int nw = x1 - x0 + 1, nh = z1 - z0 + 1;
        var result = new byte[nw * nh];
        for (int z = 0; z < nh; z++)
            System.Array.Copy(cells, (z + z0) * w + x0, result, z * nw, nw);
        origin += new Vector3(x0 * VillageCell, 0f, z0 * VillageCell);
        w = nw;
        h = nh;
        return result;
    }

    /// <summary>Anh kiem tra: TetIsHome/Logs/VillageWalkMap.png (xanh = duong trong, do = bi chan).</summary>
    private static void SaveVillageMapImage(byte[] cells, int w, int h, List<string> notes)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++)
            px[i] = cells[i] == 2 ? new Color32(60, 200, 80, 255) : cells[i] == 1 ? new Color32(220, 60, 50, 255) : new Color32(30, 30, 30, 255);
        tex.SetPixels32(px);
        tex.Apply();
        string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Logs"));
        System.IO.Directory.CreateDirectory(dir);
        string file = System.IO.Path.Combine(dir, "VillageWalkMap.png");
        System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        notes.Add("Anh ban do: " + file);
    }

    private static bool VillageCellFree(int x, int z, int w, int h, byte[] cells) =>
        x >= 0 && z >= 0 && x < w && z < h && cells[z * w + x] == 2;

    // ------------------------------------------------------------------ dan lang

    private static NPCController PlaceVillageWanderer(Transform root, CrowdShopper spec, MarketWalkMap map,
        List<Vector3> anchors, List<Vector3> taken, List<string> notes)
    {
        string objectName = VillagerObjectPrefix + spec.Name;
        var existing = root.Find(objectName);
        // Da co va dang dung tren duong trong -> giu cho (co the da chinh tay); khong thi dat lai
        bool keepSpot = existing != null && map.IsWalkable(existing.position);
        Vector3 pos = Vector3.zero;
        bool found = keepSpot;
        for (int i = 0; i < 60 && !found; i++)
        {
            var near = anchors[Random.Range(0, anchors.Count)];
            if (!map.RandomPoint(near, 2f, 15f, 0.8f, out pos))
                continue;
            found = taken.All(t => FlatDistance(t, pos) > 4f);
        }
        if (!found)
        {
            notes.Add(spec.Name + ": khong tim duoc cho trong tren duong -> bo qua");
            return null;
        }

        var spawnRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        var npc = MapNpc(root, objectName, VillageGroundAt(pos), spawnRot, 0.3f, out bool created);
        if (!created && !keepSpot)
            npc.transform.SetPositionAndRotation(VillageGroundAt(pos), spawnRot);
        if (!ConfigureVillager(npc, spec, out float clipSpeed, notes))
            return null;
        float speed = spec.Speed > 0f ? spec.Speed : clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.1f;
        npc.SetPatrol(new List<Transform>(), speed, 4f);
        npc.SetAnimationSpeed(spec.AnimationSpeed);
        npc.SetWander(map, spec.StallChance, 0.45f);
        return npc;
    }

    private static NPCController PlaceVillageFollower(Transform root, CrowdShopper spec, Dictionary<string, NPCController> placed,
        MarketWalkMap map, List<string> notes)
    {
        if (!placed.TryGetValue(spec.FollowKey, out var leader))
        {
            notes.Add(spec.Name + ": khong co nguoi lon de di theo (" + spec.FollowKey + ") -> bo qua");
            return null;
        }

        var facing = leader.transform.rotation;
        Vector3 pos = leader.transform.position + facing * KidFollowOffset;
        if (!map.IsWalkable(pos))
            pos = leader.transform.position + facing * new Vector3(-KidFollowOffset.x, 0f, KidFollowOffset.z);

        pos = VillageGroundAt(pos);
        var npc = MapNpc(root, VillagerObjectPrefix + spec.Name, pos, facing, 0.22f, out bool created);
        if (!created) // be luon dung canh nguoi lon (nguoi lon co the da duoc keo sang cho khac)
            npc.transform.SetPositionAndRotation(pos, facing);
        if (!ConfigureVillager(npc, spec, out float clipSpeed, notes))
            return null;
        npc.SetPatrol(new List<Transform>(), clipSpeed >= 0.4f && clipSpeed <= 2.5f ? clipSpeed : 1.0f, 0f);
        npc.SetFollow(leader, KidFollowOffset, map);
        return npc;
    }

    private static bool ConfigureVillager(NPCController npc, CrowdShopper spec, out float clipSpeed, List<string> notes)
    {
        npc.Configure(VillagerIdPrefix + spec.Key, spec.Name, NpcState.Patrol, Color.white);
        npc.SetInteraction(2.5f);
        npc.SetTalkable(false); // nguoi qua duong khong noi chuyen (giong khach di cho)
        npc.ClearDialogues();
        npc.StayAtNight = false; // toi ve nha
        if (ApplyCharacter(npc, spec.Character, NpcState.Patrol, out clipSpeed, spec.Variant))
            return true;
        notes.Add(spec.Name + ": khong gan duoc model " + spec.Character.Prefix + "/" + spec.Variant + " (xem Console)");
        Object.DestroyImmediate(npc.gameObject);
        return false;
    }

    /// <summary>Nhu AddCrowdProp nhung khong dung Undo (doi tuong nam trong prefab dang mo) va khong gan trung.</summary>
    private static void AddVillageProp(NPCController npc, CrowdShopper spec)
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
                var stick = npc.GetComponent<WalkingStick>();
                if (stick == null)
                    stick = npc.gameObject.AddComponent<WalkingStick>();
                stick.Configure(true, 1.1f, material);
                break;
            }
            case CrowdProp.Bag:
            {
                string folder = AnhDiCho.Folder;
                var bag = ColorMaterial(folder + "/Bag_" + spec.BagName + "_Mat.mat", spec.BagColor, 0.55f);
                var leaf = ColorMaterial(folder + "/Bag_Leaf_Mat.mat", new Color(0.18f, 0.45f, 0.15f), 0.2f);
                var paper = ColorMaterial(folder + "/Bag_Paper_Mat.mat", new Color(0.93f, 0.72f, 0.18f), 0.3f);
                AssetDatabase.SaveAssets();
                var carried = npc.GetComponent<CarriedBag>();
                if (carried == null)
                    carried = npc.gameObject.AddComponent<CarriedBag>();
                carried.Configure(true, bag, leaf, paper);
                break;
            }
        }
    }
}
