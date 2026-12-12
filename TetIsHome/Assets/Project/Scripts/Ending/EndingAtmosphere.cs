using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Khong khi canh 3D cua scene 07_Ending khi chieu ket thuc (khong sua file scene):
/// - Keo camera lai gan diem dang nhin (CameraCloser).
/// - A, B: den vang am quanh san dinh, tang anh trang + anh sang moi truong (C giu toi).
/// - Phao hoa (A): moi lan no, san dinh va bau troi loe sang theo mau phao.
/// </summary>
public class EndingAtmosphere : MonoBehaviour
{
    // Camera con lai bao nhieu phan khoang cach toi diem dang nhin (0.6 = gan hon 40%)
    private const float CameraCloser = 0.6f;
    private const float CameraMinHeight = 1.8f;

    private struct LightPreset
    {
        public int count;
        public float intensity, range, ringRadius, height, nightAmbient, moonIntensity;
    }

    private static readonly Color WarmLight = new Color(1f, 0.64f, 0.32f);
    private static EndingAtmosphere current;

    private Light flashLight;
    private readonly List<(Light light, float baseIntensity, float seed)> flicker = new List<(Light, float, float)>();
    private float flash;
    private Color flashColor = Color.white;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        current = null;
        EndingSequence.OnSequenceStarted -= Begin;
        EndingSequence.OnSequenceStarted += Begin;
    }

    /// <summary>Goi tu phao hoa cua EndingSequence luc qua phao no.</summary>
    public static void FireworkBurst(Color color)
    {
        if (current == null)
            return;
        current.flash = 1f;
        current.flashColor = color;
    }

    private static void Begin(EndingType ending)
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != EndingManager.EndingSceneName)
            return;

        var go = new GameObject("Ending Atmosphere");
        SceneManager.MoveGameObjectToScene(go, scene);
        current = go.AddComponent<EndingAtmosphere>();
        current.Setup(scene, ending);
    }

    private void Setup(Scene scene, EndingType ending)
    {
        var cam = FindCamera(scene);
        Vector3 center = StageCenter(scene, ending, cam);
        if (cam != null)
            MoveCameraCloser(cam);

        var preset = PresetFor(ending);
        if (preset.count > 0)
        {
            var settings = FindFirstObjectByType<DayNightSceneSettings>();
            if (settings != null)
            {
                settings.nightAmbient = Mathf.Max(settings.nightAmbient, preset.nightAmbient);
                settings.moonIntensity = Mathf.Max(settings.moonIntensity, preset.moonIntensity);
            }

            for (int i = 0; i < preset.count; i++)
            {
                float angle = (i + 0.5f) / preset.count * Mathf.PI * 2f;
                var pos = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * preset.ringRadius + Vector3.up * preset.height;
                AddLight("Warm Light " + (i + 1), pos, WarmLight, preset.intensity, preset.range);
            }
            // Mot den chinh giua san, cao hon, soi chung ca canh
            AddLight("Warm Light (giua san)", center + Vector3.up * (preset.height + 3f), WarmLight, preset.intensity * 0.8f, preset.range * 1.5f);
        }

        if (preset.count > 0)
        {
            LightCommunalHouse(scene, center, cam, preset.intensity);
            LightTables(scene, ending, preset.intensity);
        }

        if (ending == EndingType.A)
            flashLight = AddLight("Firework Flash", center + Vector3.up * 18f, Color.white, 0f, 75f);
    }

    // ------------------------------------------------------------------ den o dinh va ban an

    private const string CommunalHouseName = "VillageCommunalHouse";
    // Ban an / mam co do EndingDressingTool dat (ten "[Auto] ..."), chi lay cai dang hien cua ket thuc nay
    private static readonly string[] TableNames = { "Mam com gia dinh", "Mam co", "Noi thit kho", "Ban do" };

    /// <summary>
    /// Dinh: 2 den hai ben cua (truoc mat tien, phia camera) + 1 den duoi mai hien chinh giua + 1 den roi len mai.
    /// </summary>
    private void LightCommunalHouse(Scene scene, Vector3 center, Camera cam, float strength)
    {
        var house = FindActive(scene, t => t.name == CommunalHouseName);
        if (house == null || !TryBounds(house, out var b))
        {
            Debug.Log("[Ending] Khong thay " + CommunalHouseName + " -> bo qua den o dinh");
            return;
        }

        // Mat tien = phia huong ve camera (nguoi xem dang nhin vao)
        Vector3 toViewer = (cam != null ? cam.transform.position : center) - b.center;
        toViewer.y = 0f;
        toViewer = toViewer.sqrMagnitude > 0.01f ? toViewer.normalized : Vector3.back;
        Vector3 side = Vector3.Cross(Vector3.up, toViewer);
        float depth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(toViewer.x), 0f, Mathf.Abs(toViewer.z))));
        float width = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
        float baseY = b.min.y;
        Vector3 front = new Vector3(b.center.x, baseY, b.center.z) + toViewer * (depth + 1.2f);

        AddLight("Den dinh (trai)", front - side * width * 0.45f + Vector3.up * 2.6f, WarmLight, strength * 1.2f, 9f);
        AddLight("Den dinh (phai)", front + side * width * 0.45f + Vector3.up * 2.6f, WarmLight, strength * 1.2f, 9f);
        AddLight("Den dinh (hien)", front - toViewer * 1.5f + Vector3.up * 3.2f, new Color(1f, 0.55f, 0.25f), strength * 1.4f, 8f);
        AddLight("Den dinh (mai)", front + Vector3.up * (b.size.y + 1.5f), WarmLight, strength * 0.9f, b.size.y + 10f);
    }

    /// <summary>Moi ban an / mam co: mot den treo phia tren, chap chon nhe nhu den dau.</summary>
    private void LightTables(Scene scene, EndingType ending, float strength)
    {
        Transform group = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Ending_" + ending)
                group = root.transform;
        }
        if (group == null)
            return;

        int n = 0;
        foreach (var t in group.GetComponentsInChildren<Transform>(false))
        {
            if (!TableNames.Any(name => t.name.Contains(name)) || !TryBounds(t, out var b))
                continue;
            var light = AddLight("Den ban an " + (++n) + " (" + t.name + ")", b.center + Vector3.up * (b.extents.y + 1.4f),
                new Color(1f, 0.7f, 0.38f), strength * 0.9f, 5.5f);
            flicker.Add((light, light.intensity, Random.value * 10f));
        }
    }

    private static Transform FindActive(Scene scene, System.Func<Transform, bool> match)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(false))
            {
                if (match(t))
                    return t;
            }
        }
        return null;
    }

    private static bool TryBounds(Transform t, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>(false))
        {
            if (!any)
            {
                bounds = r.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }
        return any;
    }

    private Light AddLight(string lightName, Vector3 position, Color color, float intensity, float range)
    {
        var go = new GameObject(lightName);
        go.transform.SetParent(transform, false);
        go.transform.position = position;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    private void Update()
    {
        // Den ban an chap chon nhe
        float time = Time.unscaledTime;
        foreach (var (light, baseIntensity, seed) in flicker)
        {
            if (light != null)
                light.intensity = baseIntensity * (0.88f + 0.12f * Mathf.PerlinNoise(seed, time * 3f));
        }

        if (flash <= 0f)
            return;
        // Tat dan trong ~0.8 s
        flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime * 1.25f);
        float k = flash * flash;
        if (flashLight != null)
        {
            flashLight.color = flashColor;
            flashLight.intensity = 14f * k;
        }
        EndingSky.Flash(flashColor, k);
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
    }

    private static LightPreset PresetFor(EndingType ending)
    {
        switch (ending)
        {
            case EndingType.A:
                return new LightPreset { count = 5, intensity = 2.6f, range = 14f, ringRadius = 7f, height = 3.2f, nightAmbient = 0.6f, moonIntensity = 0.45f };
            case EndingType.B:
                return new LightPreset { count = 3, intensity = 1.5f, range = 12f, ringRadius = 7f, height = 3.2f, nightAmbient = 0.45f, moonIntensity = 0.32f };
            default:
                return default;
        }
    }

    private static Camera FindCamera(Scene scene)
    {
        foreach (var c in Camera.allCameras)
        {
            if (c.gameObject.scene == scene)
                return c;
        }
        return Camera.main;
    }

    /// <summary>Giua san: goc nhom canh Ending_A/B/C (EndingStageTool dat vao giua san); khong co thi diem camera nhin.</summary>
    private static Vector3 StageCenter(Scene scene, EndingType ending, Camera cam)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Ending_" + ending)
                return root.transform.position;
        }
        return cam != null ? LookPoint(cam) : Vector3.zero;
    }

    private static Vector3 LookPoint(Camera cam)
    {
        var ray = new Ray(cam.transform.position, cam.transform.forward);
        return Physics.Raycast(ray, out var hit, 300f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.point
            : ray.GetPoint(20f);
    }

    private static void MoveCameraCloser(Camera cam)
    {
        Vector3 target = LookPoint(cam);
        Vector3 from = cam.transform.position;
        Vector3 pos = Vector3.Lerp(target, from, CameraCloser);
        pos.y = Mathf.Max(pos.y, target.y + CameraMinHeight);
        cam.transform.position = pos;
        cam.transform.LookAt(target);
    }
}
