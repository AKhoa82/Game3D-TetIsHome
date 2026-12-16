using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Buoi toi o 03_ResidentialArea sang hon, giong nha ba (02_House):
/// - Moi VillageHouse: 1 den vang am gan vao mat tien, tren cua va duoi mai.
/// - Doc duong lang + san gach (MainDirtLane, ...Lane, ...Link, CourtyardBrick, MarketBrick...):
///   den diem treo cao, cach nhau it nhat LaneSpacing met (rai deu, khong chong len nhau).
/// - DayNight Settings cua map: anh trang + ambient dem bang 02_House.
/// Tat ca nam duoi "Residential Night Lights" co NightLight: ban ngay tat, chang vang sang dan.
/// Chay lai an toan: xoa nhom cu roi dat lai.
/// </summary>
public static class ResidentialNightLightTool
{
    private const string Menu = "Tools/TetIsHome/Day Night/Den buoi toi khu dan cu (03_ResidentialArea)";
    private const string GroupName = "Residential Night Lights";
    private const string SceneName = "03_ResidentialArea";
    private const string BulbMaterialPath = "Assets/Project/Resources/DayNight/LanternGlowLit.mat";

    private static readonly Color LampColor = new Color(1f, 0.7f, 0.4f);

    // Mat duong / san di lai duoc (ten object bat dau bang)
    private static readonly string[] WalkPrefixes =
    {
        "MainDirtLane", "WestVillageLane", "RearVillageLane", "VillageCrossLane", "InnerBrickLane",
        "FrontYardWestLink", "FrontHomesteadLink", "MarketRearLink", "TeaCornerLink", "TeaCornerBay",
        "PlazaApproach", "CourtyardBrick", "MarketBrick", "CourtyardTea",
    };
    // Thong so (chinh o day roi chay lai menu)
    private const float DoorIntensity = 10f;
    private const float DoorRange = 14f;
    // Toa do theo model VillageHouse: mat tuong o Z=0.395, tren cua duoi mai o Y=-0.067.
    private const float HouseFacadeOffset = 0.395f;
    private const float HouseLampHeight = -0.067f;
    private const float BulbOutsideWall = 0.03f;
    private const float LaneSpacing = 11f;      // khoang cach toi thieu giua 2 den duong
    private const float LaneHeight = 3.4f;
    private const float LaneIntensity = 5f;
    private const float LaneRange = 14f;
    private const int MaxLaneLights = 70;       // vuot thi tu gian khoang cach
    private const float MoonIntensity = 0.45f;  // sang hon 02_House (0.38)
    private const float NightAmbient = 0.65f;   // 02_House 0.55
    private const float MaxSurfaceSize = 60f;   // mieng dat qua lon = khong phai mat duong, bo qua

    [MenuItem(Menu, priority = 61)]
    public static void Place()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Stop("Dang Play - thoat Play mode roi chay lai menu.");
            return;
        }

        if (!FindOrOpenScene(out Scene scene))
            return;

        var walk = new List<Bounds>();
        var houses = new List<Transform>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == GroupName)
                continue;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("VillageHouse_"))
                {
                    houses.Add(t);
                    continue;
                }
                if (!t.gameObject.activeInHierarchy)
                    continue;
                if (!StartsWithAny(t.name, WalkPrefixes))
                    continue;
                if (!TryBounds(t, out Bounds b) || Mathf.Max(b.size.x, b.size.z) > MaxSurfaceSize)
                    continue;
                walk.Add(b);
            }
        }

        if (houses.Count == 0)
        {
            Stop("Khong tim thay VillageHouse trong " + scene.name + ".");
            return;
        }

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == GroupName)
                Undo.DestroyObjectImmediate(root);
        }

        var group = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group, "Den khu dan cu");
        SceneManager.MoveGameObjectToScene(group, scene);

        var placed = new List<Vector3>();
        var bulbMaterial = AssetDatabase.LoadAssetAtPath<Material>(BulbMaterialPath);
        int i = 0;
        foreach (var house in houses)
        {
            Vector3 p = DoorLampPosition(house);
            var doorLight = AddPoint(group.transform, "Light_Door_" + (i++), p, DoorIntensity, DoorRange);
            AddBulb(doorLight.transform, bulbMaterial);
            placed.Add(p);
        }

        // Rai den duong: lay tam tung mieng duong, bo nhung cho da co den gan (ca den cua)
        float spacing = LaneSpacing;
        List<Vector3> lane;
        do
        {
            lane = Spread(walk, placed, spacing);
            spacing += 1f;
        } while (lane.Count > MaxLaneLights);

        i = 0;
        foreach (var p in lane)
            AddPoint(group.transform, "Light_Lane_" + (i++), p, LaneIntensity, LaneRange);

        var night = group.AddComponent<NightLight>();
        night.threshold = 0.2f;

        string settings = BrightenNight(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        var text = new StringBuilder()
            .Append("Da dat ").Append(houses.Count).Append(" den truoc cua nha + ").Append(lane.Count)
            .Append(" den duong (cach nhau >= ").Append((spacing - 1f).ToString("0")).Append(" m, tu ")
            .Append(walk.Count).Append(" mieng duong/san) duoi '").Append(GroupName).Append("'.\n")
            .Append(settings)
            .Append("\n\nThu: Play, Tools > TetIsHome > Day Night > Gio: 21:00 Dem.");
        Debug.Log("[DayNight] " + text);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Den khu dan cu", text.ToString(), "OK");
    }

    private static List<Vector3> Spread(List<Bounds> surfaces, List<Vector3> existing, float spacing)
    {
        var result = new List<Vector3>();
        float min2 = spacing * spacing;
        foreach (var b in surfaces)
        {
            // Mieng duong dai: chia thanh nhieu diem doc theo chieu dai
            int nx = Mathf.Max(1, Mathf.CeilToInt(b.size.x / spacing));
            int nz = Mathf.Max(1, Mathf.CeilToInt(b.size.z / spacing));
            for (int ix = 0; ix < nx; ix++)
            {
                for (int iz = 0; iz < nz; iz++)
                {
                    var p = new Vector3(
                        b.min.x + b.size.x * (ix + 0.5f) / nx,
                        b.max.y + LaneHeight,
                        b.min.z + b.size.z * (iz + 0.5f) / nz);
                    if (Near(p, existing, min2) || Near(p, result, min2))
                        continue;
                    result.Add(p);
                }
            }
        }

        return result;
    }

    private static bool Near(Vector3 p, List<Vector3> list, float min2)
    {
        foreach (var q in list)
        {
            float dx = p.x - q.x, dz = p.z - q.z;
            if (dx * dx + dz * dz < min2)
                return true;
        }

        return false;
    }

    private static bool StartsWithAny(string name, string[] prefixes)
    {
        foreach (var p in prefixes)
        {
            if (name.StartsWith(p))
                return true;
        }

        return false;
    }

    private static Vector3 DoorLampPosition(Transform house)
    {
        return house.TransformPoint(new Vector3(0f, HouseLampHeight, HouseFacadeOffset))
            + house.forward * BulbOutsideWall;
    }

    private static GameObject AddPoint(Transform parent, string name, Vector3 pos, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = LampColor;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return go;
    }

    private static void AddBulb(Transform parent, Material material)
    {
        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = "Bulb";
        bulb.transform.SetParent(parent, false);
        bulb.transform.localScale = Vector3.one * 0.18f;
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        var renderer = bulb.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Gan / cap nhat DayNightSceneSettings: chi doi anh trang + ambient dem, cac gia tri khac giu.</summary>
    private static string BrightenNight(Scene scene)
    {
        DayNightSceneSettings settings = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            settings = root.GetComponentInChildren<DayNightSceneSettings>(true);
            if (settings != null)
                break;
        }

        if (settings == null)
        {
            var go = new GameObject("DayNight Settings");
            Undo.RegisterCreatedObjectUndo(go, "Den khu dan cu");
            SceneManager.MoveGameObjectToScene(go, scene);
            settings = Undo.AddComponent<DayNightSceneSettings>(go);
        }
        else
        {
            Undo.RecordObject(settings, "Den khu dan cu");
        }

        settings.moonIntensity = MoonIntensity;
        settings.nightAmbient = NightAmbient;
        EditorUtility.SetDirty(settings);
        return "Dem o map nay: anh trang " + MoonIntensity + ", ambient " + NightAmbient + "";
    }

    private static void Stop(string message)
    {
        Debug.LogWarning("[DayNight] Den khu dan cu: " + message);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Den khu dan cu", message, "OK");
    }

    private static bool FindOrOpenScene(out Scene scene)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded && scene.name == SceneName)
                return true;
        }

        scene = default;
        string path = null;
        foreach (var guid in AssetDatabase.FindAssets(SceneName + " t:Scene"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == SceneName)
                path = p;
        }

        if (path == null)
        {
            Stop("Khong tim thay file scene " + SceneName + ".unity.");
            return false;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Stop("Da huy - chua mo " + SceneName + ".");
            return false;
        }

        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        return scene.IsValid();
    }

    private static bool TryBounds(Transform t, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer)
                continue;
            if (!any)
                bounds = r.bounds;
            else
                bounds.Encapsulate(r.bounds);
            any = true;
        }

        return any;
    }
}
