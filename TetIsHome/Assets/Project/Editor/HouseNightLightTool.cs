using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Den trong nha ba hat ra khi troi toi (02_House).
/// - Moi cua ra vao / cua so mat truoc (Main_/Wing_ Entry_N, Window_N): 1 den spot dat ben trong nha,
///   chieu ra ngoai va hoi chuc xuong -> vet sang vang am tren hien + san, song cua in bong.
/// - Moi gian nha (Main_/Wing_Interior_Floor): 1 den diem am ben trong -> nhin vao cua thay trong nha sang.
/// Tat ca nam duoi object "House Night Lights" co NightLight: ban ngay tat, chang vang sang dan.
/// Chay lai an toan: xoa nhom cu roi dat lai (chinh tay vi tri den se mat - chinh thong so o day).
/// </summary>
public static class HouseNightLightTool
{
    private const string Menu = "Tools/TetIsHome/Day Night/Den trong nha ba hat ra (02_House)";
    private const string GroupName = "House Night Lights";
    private const string SceneName = "02_House";

    private static readonly Color LampColor = new Color(1f, 0.7f, 0.4f);
    private static readonly Regex OpeningPart = new Regex(@"^(Main|Wing)_(Rear_)?(Window|Entry)_(\d+)_");

    // Thong so (chinh o day roi chay lai menu)
    private const bool IncludeRearWindows = false;
    private const float DoorIntensity = 14f;
    private const float WindowIntensity = 8f;
    private const float SpotRange = 14f;
    private const float SpotAngle = 120f;
    private const float SpotTiltDown = 28f;
    private const float SpotInset = 1.2f;       // lui vao trong nha bao nhieu met
    private const float InteriorIntensity = 5f;
    // Quang sang vang ngoai san truoc moi cua ra vao (khong bong, phu rong)
    private const float YardIntensity = 4f;
    private const float YardRange = 12f;
    private const float YardDistance = 2.5f;
    // Rieng 02_House: anh trang + ambient ban dem sang hon mac dinh (0.18 / 0.28)
    private const float HouseMoonIntensity = 0.38f;
    private const float HouseNightAmbient = 0.55f;
    private const float MaxOpeningSize = 6f;    // lon hon = nham object, bo qua
    // Den ngoai san (Courtyard_Brick_Pavers): luoi den diem treo cao, cach nhau ~SanSpacing met
    private const float SanSpacing = 8f;
    private const float SanHeight = 3.2f;
    private const float SanIntensity = 3f;
    private const float SanRange = 10f;
    private const int SanMaxPerAxis = 3;
    private const float GateIntensity = 3f;

    [MenuItem(Menu, priority = 60)]
    public static void Place()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Stop("Dang Play - thoat Play mode roi chay lai menu.");
            return;
        }

        if (!FindOrOpenHouseScene(out Scene scene))
            return;
        Debug.Log("[DayNight] Den nha ba: dang dat den trong scene " + scene.path);

        // Gom cac phan cua tung o cua (Jamb / Lintel / Sill / Bar...) theo ten + cha
        var openings = new Dictionary<string, List<Transform>>();
        var floors = new Dictionary<string, Transform>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == GroupName)
                continue;

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Main_Interior_Floor" || t.name == "Wing_Interior_Floor")
                {
                    string prefix = t.name.Substring(0, 4);
                    if (!floors.ContainsKey(prefix))
                        floors[prefix] = t;
                    continue;
                }

                Match m = OpeningPart.Match(t.name);
                if (!m.Success || (m.Groups[2].Success && !IncludeRearWindows))
                    continue;

                string key = m.Value.TrimEnd('_') + "|" + (t.parent != null ? t.parent.GetInstanceID() : 0);
                if (!openings.TryGetValue(key, out var parts))
                    openings[key] = parts = new List<Transform>();
                parts.Add(t);
            }
        }

        if (openings.Count == 0)
        {
            Stop("Khong tim thay cua (Main_/Wing_ Entry_/Window_) trong " + scene.name + ".");
            return;
        }

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == GroupName)
                Undo.DestroyObjectImmediate(root);
        }

        var group = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group, "Den nha ba");
        SceneManager.MoveGameObjectToScene(group, scene);

        var report = new StringBuilder();
        int spots = 0;

        foreach (var pair in openings)
        {
            if (!TryBounds(pair.Value, out Bounds b) || b.size.magnitude > MaxOpeningSize * 1.5f)
            {
                report.Append("\n  bo qua ").Append(pair.Key.Split('|')[0]);
                continue;
            }

            string label = pair.Key.Split('|')[0];
            string prefix = label.Substring(0, 4);
            Vector3 interior = floors.TryGetValue(prefix, out Transform floor) && TryBounds(new List<Transform> { floor }, out Bounds fb)
                ? fb.center
                : b.center - Vector3.forward; // khong co san nha: doan cua nhin ra +Z
            Vector3 outward = Outward(b, interior);

            bool door = label.Contains("_Entry_");
            // Cua ra vao: den cao gan mi cua. Cua so: ngang giua cua so
            float y = door ? b.max.y - 0.35f : b.center.y + 0.2f;
            Vector3 pos = new Vector3(b.center.x, y, b.center.z) - outward * SpotInset;

            var go = new GameObject("Light_" + label);
            go.transform.SetParent(group.transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(outward) * Quaternion.Euler(SpotTiltDown, 0f, 0f);

            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = LampColor;
            l.intensity = door ? DoorIntensity : WindowIntensity;
            l.range = SpotRange;
            l.spotAngle = SpotAngle;
            l.innerSpotAngle = SpotAngle * 0.45f;
            l.shadows = LightShadows.Soft;   // khung + song cua in bong ra san
            l.shadowBias = 0.05f;
            l.shadowNormalBias = 0.4f;
            spots++;

            if (door)
            {
                var yard = new GameObject("Light_" + label + "_Yard");
                yard.transform.SetParent(group.transform, false);
                yard.transform.position = new Vector3(b.center.x, b.min.y + 2.5f, b.center.z) + outward * YardDistance;
                var yl = yard.AddComponent<Light>();
                yl.type = LightType.Point;
                yl.color = LampColor;
                yl.intensity = YardIntensity;
                yl.range = YardRange;
                yl.shadows = LightShadows.None;
            }

            report.Append("\n  ").Append(label).Append(door ? " (cua ra vao)" : " (cua so)")
                .Append(" huong ra ").Append(outward.ToString("0.0"));
        }

        foreach (var pair in floors)
        {
            if (!TryBounds(new List<Transform> { pair.Value }, out Bounds fb))
                continue;

            var go = new GameObject("Light_" + pair.Key + "_Interior");
            go.transform.SetParent(group.transform, false);
            go.transform.position = fb.center + Vector3.up * 2.2f;

            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = LampColor;
            l.intensity = InteriorIntensity;
            // Vua kin gian nha, lo ra ngoai tuong mot chut thanh quang sang
            l.range = Mathf.Clamp(Mathf.Max(fb.extents.x, fb.extents.z) + 1f, 4f, 10f);
            l.shadows = LightShadows.None;
            report.Append("\n  ").Append(pair.Key).Append(" trong nha (den diem, tam ").Append(l.range.ToString("0.0")).Append(" m)");
        }

        report.Append(PlaceCourtyardLights(scene, group.transform));

        var night = group.AddComponent<NightLight>();
        night.threshold = 0.2f; // bat som hon den long mot chut (luc chang vang)

        report.Append("\n  ").Append(BrightenNight(scene));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string text = "Da dat " + spots + " den cua + " + floors.Count + " den trong nha duoi '" + GroupName + "'." + report +
                      "\n\nThu: Play, Tools > TetIsHome > Day Night > Gio: 21:00 Dem.";
        Debug.Log("[DayNight] " + text);
        EditorUtility.DisplayDialog("Den nha ba", text, "OK");
    }

    private static Transform FindInScene(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == GroupName)
                continue;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }
        }

        return null;
    }

    private static void AddPoint(Transform parent, string name, Vector3 pos, float intensity, float range)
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
    }

    /// <summary>Den ngoai san gach + den o cong.</summary>
    private static string PlaceCourtyardLights(Scene scene, Transform parent)
    {
        var text = new StringBuilder();
        Transform pavers = FindInScene(scene, "Courtyard_Brick_Pavers");
        if (pavers != null && TryBounds(new List<Transform> { pavers }, out Bounds sb))
        {
            int nx = Mathf.Clamp(Mathf.CeilToInt(sb.size.x / SanSpacing), 1, SanMaxPerAxis);
            int nz = Mathf.Clamp(Mathf.CeilToInt(sb.size.z / SanSpacing), 1, SanMaxPerAxis);
            for (int ix = 0; ix < nx; ix++)
            {
                for (int iz = 0; iz < nz; iz++)
                {
                    var pos = new Vector3(
                        sb.min.x + sb.size.x * (ix + 0.5f) / nx,
                        sb.max.y + SanHeight,
                        sb.min.z + sb.size.z * (iz + 0.5f) / nz);
                    AddPoint(parent, "Light_San_" + ix + "_" + iz, pos, SanIntensity, SanRange);
                }
            }

            text.Append("\n  San gach ").Append(sb.size.x.ToString("0")).Append("x").Append(sb.size.z.ToString("0"))
                .Append(" m: ").Append(nx * nz).Append(" den");
        }
        else
        {
            text.Append("\n  Khong thay Courtyard_Brick_Pavers - khong dat den san");
        }

        Transform gl = FindInScene(scene, "Gate_Left_Cap"), gr = FindInScene(scene, "Gate_Right_Cap");
        if (gl != null && gr != null &&
            TryBounds(new List<Transform> { gl }, out Bounds lb) && TryBounds(new List<Transform> { gr }, out Bounds rb))
        {
            Vector3 pos = (lb.center + rb.center) * 0.5f;
            AddPoint(parent, "Light_Gate", pos, GateIntensity, 8f);
            text.Append("\n  Cong: 1 den");
        }

        return text.ToString();
    }

    /// <summary>Gan / cap nhat DayNightSceneSettings cua 02_House: chi doi anh trang + ambient dem, cac gia tri khac giu.</summary>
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
            Undo.RegisterCreatedObjectUndo(go, "Den nha ba");
            SceneManager.MoveGameObjectToScene(go, scene);
            settings = Undo.AddComponent<DayNightSceneSettings>(go);
        }
        else
        {
            Undo.RecordObject(settings, "Den nha ba");
        }

        settings.moonIntensity = HouseMoonIntensity;
        settings.nightAmbient = HouseNightAmbient;
        EditorUtility.SetDirty(settings);
        return "Dem o map nay: anh trang " + HouseMoonIntensity + ", ambient " + HouseNightAmbient + " (map khac giu 0.18 / 0.28)";
    }

    private static void Stop(string message)
    {
        Debug.LogWarning("[DayNight] Den nha ba: " + message);
        EditorUtility.DisplayDialog("Den nha ba", message, "OK");
    }

    /// <summary>Dung 02_House neu da mo (ke ca mo cung scene khac), chua mo thi hoi luu roi mo.</summary>
    private static bool FindOrOpenHouseScene(out Scene scene)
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

    private static bool TryBounds(List<Transform> parts, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var p in parts)
        {
            foreach (var r in p.GetComponentsInChildren<Renderer>(true))
            {
                if (!any)
                    bounds = r.bounds;
                else
                    bounds.Encapsulate(r.bounds);
                any = true;
            }
        }

        return any;
    }

    /// <summary>Huong tu trong nha ra ngoai qua o cua: truc mong nhat cua khung cua, dau theo phia ngoai san nha.</summary>
    private static Vector3 Outward(Bounds opening, Vector3 interior)
    {
        Vector3 d = opening.center - interior;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f)
            d = Vector3.forward;

        float sx = opening.size.x, sz = opening.size.z;
        // Khung cua mong theo truc phap tuyen cua tuong (nha khong xoay xien)
        if (sx < sz * 0.5f)
            return new Vector3(Mathf.Sign(d.x), 0f, 0f);
        if (sz < sx * 0.5f)
            return new Vector3(0f, 0f, Mathf.Sign(d.z));
        return d.normalized;
    }
}
