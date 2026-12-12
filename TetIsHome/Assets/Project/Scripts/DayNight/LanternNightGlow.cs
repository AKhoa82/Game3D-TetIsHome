using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tu thap MOI den long trong map khi troi toi, khong can sua file scene (dung duoc o map cua nguoi khac).
/// DayNightManager tu gan cung DayNightLighting o moi map co Player.
///
/// Tim den long:
/// - Object co ten chua "lantern" / "den long" (lay cap sau nhat, vd LanternStreet > TetLanternArch_01).
/// - Renderer co ten mesh / material / texture chua "lantern" (den long nam trong model khac).
///
/// Phat sang:
/// - Chi vung mau do / cam / vang tuoi tren texture moi sang (mat na tao tu texture luc vao map),
///   nen than tre, mai nha, quay hang... khong bi sang theo.
/// - Ban dem doi sang ban sao material URP Lit co Emission (Resources/DayNight/LanternGlowLit),
///   ban ngay tra lai material goc -> nhin ban ngay khong doi.
/// - Light san co trong cum den long: sang theo dem, ban ngay tat.
/// - Cum den long nho chua co Light gan do: them den diem mau cam am.
///
/// Tat cho rieng mot map: DayNightSceneSettings.autoLanternGlow = false.
/// Object da co NightLight thi bo qua (tu chinh tay).
/// </summary>
[DefaultExecutionOrder(110)]
public class LanternNightGlow : MonoBehaviour
{
    private static readonly string[] Keywords = { "lantern", "denlong", "den_long", "den long", "đèn lồng" };

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
    // Material cua glTFast (file .glb)
    private static readonly int GltfBaseTextureId = Shader.PropertyToID("baseColorTexture");
    private static readonly int GltfBaseTextureStId = Shader.PropertyToID("baseColorTexture_ST");
    private static readonly int GltfBaseFactorId = Shader.PropertyToID("baseColorFactor");

    private static readonly Color LightColor = new Color(1f, 0.55f, 0.28f);
    private static readonly Color GlowTint = new Color(1f, 0.8f, 0.62f);

    private const string TemplatePath = "DayNight/LanternGlowLit";
    private const float MaxUnitSize = 25f;     // lon hon = khong phai den long (vd ca khu)
    private const float MaxLitUnitSize = 8f;   // lon hon (vd ca ngoi nha co den long) -> chi phat sang, khong them den
    private const float MergeDistance = 3f;    // den moi cach den co san it hon -> khong them
    private const float SplitLength = 5f;      // cum dai hon (cong den long) -> 2 den
    private const int MaxAutoLights = 40;
    private const int MaskSize = 512;
    private const float MinMaskCoverage = 0.002f;

    private class GlowRenderer
    {
        public Renderer renderer;
        public Material[] original;
        public Material[] glow;
        public bool showingGlow;
    }

    private class GlowMaterial
    {
        public Material material;
        public Color emission; // mau phat sang luc toi han (chua nhan muc toi)
    }

    private class ManagedLight
    {
        public Light light;
        public float baseIntensity;
    }

    private readonly List<GlowRenderer> glowRenderers = new List<GlowRenderer>();
    private readonly List<GlowMaterial> glowMaterials = new List<GlowMaterial>();
    private readonly List<ManagedLight> lights = new List<ManagedLight>();
    private readonly List<Object> created = new List<Object>();
    private readonly Dictionary<Texture, Texture2D> maskCache = new Dictionary<Texture, Texture2D>();
    private readonly Dictionary<Material, Material> glowCache = new Dictionary<Material, Material>();

    private Material template;
    private DayNightSceneSettings settings;
    private float shown = -1f;
    private float threshold = 0.25f;
    private float emissionStrength = 1.6f;

    public int UnitCount { get; private set; }
    public int AutoLightCount { get; private set; }

    private void Start()
    {
        settings = FindFirstObjectByType<DayNightSceneSettings>();
        if (settings != null && !settings.autoLanternGlow)
        {
            enabled = false;
            return;
        }

        if (settings != null)
        {
            threshold = settings.lanternThreshold;
            emissionStrength = settings.lanternEmission;
        }

        template = Resources.Load<Material>(TemplatePath);
        if (template == null)
            Debug.LogWarning("[DayNight] Thieu Resources/" + TemplatePath + ".mat - den long chi co den diem, vo den khong phat sang");

        Collect(gameObject.scene);
    }

    private void OnDestroy()
    {
        // Tra material goc truoc khi huy ban sao
        foreach (var g in glowRenderers)
        {
            if (g.renderer != null && g.showingGlow)
                g.renderer.sharedMaterials = g.original;
        }

        foreach (var o in created)
        {
            if (o != null)
                Destroy(o);
        }
    }

    private void Update()
    {
        float night = DayNightManager.NightFactorAt(DayNightSceneSettings.MinutesFor(settings));
        float target = Mathf.InverseLerp(threshold, Mathf.Min(1f, threshold + 0.25f), night);
        if (Mathf.Abs(target - shown) < 0.002f)
            return;

        shown = target;
        Apply(shown);
    }

    // ------------------------------------------------------------------ tim den long

    public static bool IsLanternName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        string lower = name.ToLowerInvariant();
        foreach (var k in Keywords)
        {
            if (lower.Contains(k))
                return true;
        }

        return false;
    }

    private void Collect(Scene scene)
    {
        var units = new List<Transform>();
        var lightSources = new List<Light>();

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == gameObject)
                continue;
            Visit(root.transform, units, lightSources, false);
        }

        // Den long nam trong model khac: ten mesh / material / texture co chu "lantern"
        var unitSet = new HashSet<Transform>(units);
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == gameObject)
                continue;

            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!IsMeshRenderer(r) || IsInside(r.transform, unitSet) || IsExcluded(r.transform) ||
                    !RendererLooksLikeLantern(r))
                    continue;

                units.Add(r.transform);
                unitSet.Add(r.transform);
            }
        }

        foreach (var l in lightSources)
            lights.Add(new ManagedLight { light = l, baseIntensity = l.intensity });

        var lightPositions = new List<Vector3>();
        foreach (var l in lightSources)
            lightPositions.Add(l.transform.position);

        var report = new StringBuilder();
        foreach (var unit in units)
        {
            if (!TryGetBounds(unit, out Bounds bounds))
                continue;

            UnitCount++;
            int glowing = AddGlow(unit);

            int added = 0;
            float maxSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (maxSize <= MaxLitUnitSize)
            {
                foreach (var point in LightPoints(bounds))
                {
                    if (AutoLightCount >= MaxAutoLights || NearAny(point, lightPositions))
                        continue;

                    lightPositions.Add(point);
                    lights.Add(CreateLight(point, Mathf.Clamp(bounds.size.magnitude * 1.6f, 5f, 9f)));
                    AutoLightCount++;
                    added++;
                }
            }

            report.Append("\n  ").Append(unit.name).Append(" (").Append(maxSize.ToString("0.0")).Append(" m): ")
                .Append(glowing).Append(" material sang, +").Append(added).Append(" den");
        }

        Debug.Log("[DayNight] Den long: " + UnitCount + " cum, " + lights.Count + " den (" + AutoLightCount +
                  " den tu them) trong " + gameObject.scene.name + report);
    }

    private static bool IsMeshRenderer(Renderer r) => r is MeshRenderer || r is SkinnedMeshRenderer;

    private static bool IsInside(Transform t, HashSet<Transform> set)
    {
        for (var p = t; p != null; p = p.parent)
        {
            if (set.Contains(p))
                return true;
        }

        return false;
    }

    private static bool IsExcluded(Transform t)
    {
        // Do vat nhiem vu (den long nhat duoc), object da chinh tay bang NightLight
        return t.GetComponentInParent<NightLight>() != null || t.GetComponentInParent<QuestTarget>() != null ||
               t.GetComponentInParent<SimpleInteractable>() != null;
    }

    private static bool RendererLooksLikeLantern(Renderer r)
    {
        Mesh mesh = null;
        if (r is SkinnedMeshRenderer smr)
            mesh = smr.sharedMesh;
        else if (r.TryGetComponent(out MeshFilter filter))
            mesh = filter.sharedMesh;
        if (mesh != null && IsLanternName(mesh.name))
            return true;

        foreach (var m in r.sharedMaterials)
        {
            if (m == null)
                continue;
            if (IsLanternName(m.name))
                return true;
            Texture tex = BaseTexture(m);
            if (tex != null && IsLanternName(tex.name))
                return true;
        }

        return false;
    }

    /// <summary>Tra ve true neu trong cay nay co ten den long.</summary>
    private static bool Visit(Transform t, List<Transform> units, List<Light> lightSources, bool insideLantern)
    {
        if (t.GetComponent<NightLight>() != null || t.GetComponent<QuestTarget>() != null ||
            t.GetComponent<SimpleInteractable>() != null)
            return false;

        bool matches = IsLanternName(t.name);
        bool inside = insideLantern || matches;

        var light = t.GetComponent<Light>();
        if (inside && light != null && light.type != LightType.Directional)
            lightSources.Add(light);

        int unitsBefore = units.Count;
        bool childMatches = false;
        for (int i = 0; i < t.childCount; i++)
            childMatches |= Visit(t.GetChild(i), units, lightSources, inside);

        // Cum den long = ten khop va ben trong khong con cum nho hon (LanternStreet -> tung cong)
        if (matches && !childMatches)
        {
            units.RemoveRange(unitsBefore, units.Count - unitsBefore);
            units.Add(t);
        }

        return matches || childMatches;
    }

    private static bool TryGetBounds(Transform unit, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var r in unit.GetComponentsInChildren<Renderer>())
        {
            if (!IsMeshRenderer(r))
                continue;

            if (!any)
                bounds = r.bounds;
            else
                bounds.Encapsulate(r.bounds);
            any = true;
        }

        return any && bounds.size.x < MaxUnitSize && bounds.size.y < MaxUnitSize && bounds.size.z < MaxUnitSize;
    }

    private static IEnumerable<Vector3> LightPoints(Bounds b)
    {
        // Hoi thap hon tam mot chut de chieu xuong duong
        Vector3 center = b.center - new Vector3(0f, b.extents.y * 0.15f, 0f);
        float lenX = b.size.x, lenZ = b.size.z;
        float length = Mathf.Max(lenX, lenZ);

        if (length < SplitLength)
        {
            yield return center;
            yield break;
        }

        Vector3 axis = lenX >= lenZ ? Vector3.right : Vector3.forward;
        yield return center - axis * length * 0.25f;
        yield return center + axis * length * 0.25f;
    }

    private static bool NearAny(Vector3 p, List<Vector3> points)
    {
        foreach (var q in points)
        {
            if ((p - q).sqrMagnitude < MergeDistance * MergeDistance)
                return true;
        }

        return false;
    }

    private ManagedLight CreateLight(Vector3 position, float range)
    {
        var go = new GameObject("LanternNightLight");
        go.transform.SetParent(transform, false);
        go.transform.position = position;

        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = LightColor;
        l.range = range;
        l.intensity = settings != null ? settings.lanternLightIntensity : 2.2f;
        l.shadows = LightShadows.None;
        l.enabled = false;
        return new ManagedLight { light = l, baseIntensity = l.intensity };
    }

    // ------------------------------------------------------------------ phat sang

    /// <summary>Tao ban sao phat sang cho cac renderer trong cum. Tra ve so material se sang.</summary>
    private int AddGlow(Transform unit)
    {
        if (template == null)
            return 0;

        int count = 0;
        foreach (var r in unit.GetComponentsInChildren<Renderer>())
        {
            if (!IsMeshRenderer(r))
                continue;

            var original = r.sharedMaterials;
            var glow = new Material[original.Length];
            bool any = false;

            for (int i = 0; i < original.Length; i++)
            {
                glow[i] = original[i];
                var copy = GlowCopy(original[i]);
                if (copy == null)
                    continue;

                glow[i] = copy;
                any = true;
                count++;
            }

            if (any)
                glowRenderers.Add(new GlowRenderer { renderer = r, original = original, glow = glow });
        }

        return count;
    }

    private Material GlowCopy(Material m)
    {
        if (m == null)
            return null;
        if (glowCache.TryGetValue(m, out Material cached))
            return cached;

        Material result = null;
        // Material von da phat sang thi giu nguyen
        if (!m.IsKeywordEnabled("_EMISSION") && !m.IsKeywordEnabled("_EMISSIVE"))
        {
            Texture tex = BaseTexture(m);
            Color baseColor = BaseColor(m);
            Texture2D mask = tex != null ? GetMask(tex) : null;

            // Co texture nhung khong co mau den long (vd vat lieu than tre) -> khong sang
            // Khong texture (khoi mau tron) -> chi sang neu chinh mau do la do / cam / vang
            bool glows = tex != null ? mask != null : IsLanternColor(baseColor);
            if (glows)
            {
                result = new Material(template) { name = m.name + " (Den long)" };
                created.Add(result);
                result.SetTexture(BaseMapId, tex);
                result.SetColor(BaseColorId, baseColor);
                Vector4 st = BaseTextureSt(m);
                result.SetVector(BaseMapStId, st);
                result.SetTexture(EmissionMapId, mask != null ? mask : Texture2D.whiteTexture);
                result.EnableKeyword("_EMISSION");
                result.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

                // Co mat na: mau lay tu mat na. Khoi mau tron: lay mau cua khoi
                Color emission = (mask != null ? Color.white : baseColor) * GlowTint;
                emission.a = 1f;
                glowMaterials.Add(new GlowMaterial { material = result, emission = emission });
            }
        }

        glowCache[m] = result;
        return result;
    }

    private static Texture BaseTexture(Material m)
    {
        if (m.HasProperty(BaseMapId) && m.GetTexture(BaseMapId) != null)
            return m.GetTexture(BaseMapId);
        if (m.HasProperty(GltfBaseTextureId) && m.GetTexture(GltfBaseTextureId) != null)
            return m.GetTexture(GltfBaseTextureId);
        return m.HasProperty(MainTexId) ? m.GetTexture(MainTexId) : null;
    }

    private static Vector4 BaseTextureSt(Material m)
    {
        if (m.HasProperty(BaseMapStId))
            return m.GetVector(BaseMapStId);
        if (m.HasProperty(GltfBaseTextureStId))
            return m.GetVector(GltfBaseTextureStId);
        return new Vector4(1f, 1f, 0f, 0f);
    }

    private static Color BaseColor(Material m)
    {
        if (m.HasProperty(BaseColorId))
            return m.GetColor(BaseColorId);
        if (m.HasProperty(GltfBaseFactorId))
            return m.GetColor(GltfBaseFactorId);
        return m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
    }

    /// <summary>Do tuoi (giay do, vai do) hoac cam / vang dam (tua, vien vang). Nau go / tre khong tinh.</summary>
    public static bool IsLanternColor(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        if (h < 0.05f || h > 0.93f)
            return s > 0.5f && v > 0.3f;
        if (h < 0.16f)
            return s > 0.65f && v > 0.6f;
        return false;
    }

    /// <summary>
    /// Mat na phat sang: giu pixel mau den long, con lai den. Doc texture qua GPU (khong can bat Read/Write).
    /// Tra ve null neu texture gan nhu khong co mau den long.
    /// </summary>
    private Texture2D GetMask(Texture source)
    {
        if (maskCache.TryGetValue(source, out Texture2D cached))
            return cached;

        int w = Mathf.Min(MaskSize, Mathf.Max(1, source.width));
        int h = Mathf.Min(MaskSize, Mathf.Max(1, source.height));
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;

        var mask = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { name = source.name + " (mat na den long)" };
        mask.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        var pixels = mask.GetPixels32();
        int lit = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            if (IsLanternColor(p))
            {
                lit++;
                p.a = 255;
            }
            else
            {
                p = new Color32(0, 0, 0, 255);
            }

            pixels[i] = p;
        }

        if (lit < pixels.Length * MinMaskCoverage)
        {
            Destroy(mask);
            maskCache[source] = null;
            return null;
        }

        mask.SetPixels32(pixels);
        mask.wrapMode = source.wrapMode;
        mask.Apply(false, true);
        created.Add(mask);
        maskCache[source] = mask;
        return mask;
    }

    // ------------------------------------------------------------------ cap nhat

    private void Apply(float level)
    {
        bool night = level > 0.01f;

        foreach (var ml in lights)
        {
            if (ml.light == null)
                continue;
            ml.light.intensity = ml.baseIntensity * level;
            ml.light.enabled = night;
        }

        foreach (var g in glowMaterials)
        {
            if (g.material != null)
                g.material.SetColor(EmissionColorId, g.emission * (emissionStrength * level));
        }

        // Ban ngay dung material goc (nhin y nhu thiet ke), toi moi doi sang ban phat sang
        foreach (var g in glowRenderers)
        {
            if (g.renderer == null || g.showingGlow == night)
                continue;
            g.renderer.sharedMaterials = night ? g.glow : g.original;
            g.showingGlow = night;
        }
    }
}
