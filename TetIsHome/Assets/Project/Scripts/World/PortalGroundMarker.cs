using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Vong sang vang tren mat dat tai moi cong chuyen map (ScenePortal): dung trong vong la nhan [E] duoc.
/// Tu tao khi nap map, khong can dat vao Scene. Vong nhap nhay nhe, sang ro khi Player dung ben trong.
/// Ban kinh vong tinh dung theo cach ScenePortal do khoang cach (ca chieu cao cua diem cong).
/// </summary>
public class PortalGroundMarker : MonoBehaviour
{
    private static readonly Color Gold = new Color(1f, 0.82f, 0.36f, 1f);
    private const float GroundLift = 0.04f;

    // Fine enough for road bumps; all geometry/materials are runtime objects only.
    private const int RadialSegments = 24;
    private const int AngularSegments = 128;
    private static Texture2D ringTexture;
    private static Material ringMaterial;
    private static int markerCount;

    private ScenePortal portal;
    private MeshRenderer meshRenderer;
    private Mesh mesh;
    private Vector2[] baseUVs;
    private Vector2[] animatedUVs;
    private MaterialPropertyBlock properties;
    private Transform player;
    private float radius;
    private float brightness;
    private Vector3 sampledPortalPosition;
    private float sampledReach;
    private bool ownsResources;

    // ------------------------------------------------------------------ tu tao khi nap map

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        ReleaseSharedResources();
        markerCount = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Physics.SyncTransforms();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var portal in root.GetComponentsInChildren<ScenePortal>(true))
                Create(portal);
        }
    }

    private static void Create(ScenePortal portal)
    {
        // Dat rieng trong map (khong lam con cua cong de khong bi meo theo ti le cua cong)
        var go = new GameObject("PortalGroundMarker_" + portal.name);
        SceneManager.MoveGameObjectToScene(go, portal.gameObject.scene);
        var marker = go.AddComponent<PortalGroundMarker>();
        marker.portal = portal;
        marker.meshRenderer = go.AddComponent<MeshRenderer>();
        marker.meshRenderer.sharedMaterial = RingMaterial;
        marker.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        marker.meshRenderer.receiveShadows = false;
        marker.meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        marker.meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        marker.properties = new MaterialPropertyBlock();
        marker.mesh = new Mesh { name = "PortalGroundRingMesh" };
        marker.mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = marker.mesh;
        marker.ownsResources = true;
        markerCount++;
        marker.BuildGroundMesh();
        marker.SetColor(0f);
    }

    private void BuildGroundMesh()
    {
        sampledPortalPosition = portal.transform.position;
        sampledReach = portal.InteractDistance;
        if (!TryFindGround(sampledPortalPosition, out Vector3 ground))
            ground = sampledPortalPosition;

        // Keep the existing projection of ScenePortal's 3D interaction distance.
        float height = Mathf.Abs(sampledPortalPosition.y - ground.y);
        float groundRadius = height < sampledReach
            ? Mathf.Sqrt(sampledReach * sampledReach - height * height) : 0.5f;
        radius = Mathf.Max(0.5f, groundRadius);
        transform.SetPositionAndRotation(ground, Quaternion.identity);
        transform.localScale = Vector3.one;

        var vertices = new Vector3[1 + RadialSegments * AngularSegments];
        baseUVs = new Vector2[vertices.Length];
        animatedUVs = new Vector2[vertices.Length];
        var triangles = new int[AngularSegments * (3 + (RadialSegments - 1) * 6)];
        vertices[0] = Vector3.up * GroundLift;
        baseUVs[0] = animatedUVs[0] = Vector2.one * 0.5f;
        int triangle = 0;
        for (int ring = 0; ring < RadialSegments; ring++)
        {
            float fraction = (float)(ring + 1) / RadialSegments;
            for (int segment = 0; segment < AngularSegments; segment++)
            {
                int index = 1 + ring * AngularSegments + segment;
                float angle = segment * Mathf.PI * 2f / AngularSegments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * fraction;
                var uv = direction * 0.5f + Vector2.one * 0.5f;
                var offset = new Vector3(direction.x * radius, 0f, direction.y * radius);
                var sample = sampledPortalPosition + offset;
                if (!TryFindSurface(sample, ground.y, out Vector3 point))
                    point = ground + offset;
                vertices[index] = point - ground + Vector3.up * GroundLift;
                baseUVs[index] = animatedUVs[index] = uv;

                int next = 1 + ring * AngularSegments + (segment + 1) % AngularSegments;
                if (ring == 0)
                {
                    triangles[triangle++] = 0;
                    triangles[triangle++] = next;
                    triangles[triangle++] = index;
                }
                else
                {
                    int inner = index - AngularSegments;
                    int innerNext = next - AngularSegments;
                    triangles[triangle++] = inner;
                    triangles[triangle++] = innerNext;
                    triangles[triangle++] = index;
                    triangles[triangle++] = innerNext;
                    triangles[triangle++] = next;
                    triangles[triangle++] = index;
                }
            }
        }
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = animatedUVs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    /// <summary>Do mat dat ngay duoi diem cong, bo qua Player va cac vung trigger.</summary>
    private static bool TryFindGround(Vector3 from, out Vector3 point)
    {
        var hits = Physics.RaycastAll(from + Vector3.up * 2f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        point = from;

        foreach (var hit in hits)
        {
            if (hit.collider.GetComponentInParent<PlayerMovement>() != null)
                continue;

            if (hit.distance < best)
            {
                best = hit.distance;
                point = hit.point;
            }
        }

        return best < float.MaxValue;
    }

    /// <summary>Prefer floor/road surfaces near the center ground level, not a roof or wall top.</summary>
    private static bool TryFindSurface(Vector3 from, float groundHeight, out Vector3 point)
    {
        var hits = Physics.RaycastAll(from + Vector3.up * 2f, Vector3.down, 12f,
            ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        point = from;
        foreach (var hit in hits)
        {
            if (hit.collider.GetComponentInParent<PlayerMovement>() != null || hit.normal.y < 0.5f)
                continue;
            float distanceFromGround = Mathf.Abs(hit.point.y - groundHeight);
            if (distanceFromGround < best)
            {
                best = distanceFromGround;
                point = hit.point;
            }
        }
        return best < float.MaxValue;
    }

    // ------------------------------------------------------------------ hieu ung

    private void Update()
    {
        if (portal == null)
        {
            Destroy(gameObject);
            return;
        }
        meshRenderer.enabled = portal.isActiveAndEnabled;
        if (!meshRenderer.enabled) return;
        if (portal.transform.position != sampledPortalPosition ||
            portal.InteractDistance != sampledReach)
            BuildGroundMesh();

        if (player == null)
        {
            var movement = FindFirstObjectByType<PlayerMovement>();
            if (movement != null)
                player = movement.transform;
        }

        bool inside = false;
        if (player != null && portal != null)
            inside = Vector3.Distance(player.position, portal.transform.position) <= portal.InteractDistance;

        // Ngoai vong: nhap nhay nhe. Trong vong: sang ro
        float pulse = 0.45f + 0.2f * Mathf.Sin(Time.time * 2.6f);
        float target = inside ? 1f : pulse;
        brightness = Mathf.MoveTowards(brightness, target, Time.deltaTime * 3f);

        SetColor(brightness);

        // Rotate the artwork, not the grounded vertices; a rotated mesh would
        // leave the surface on slopes. Preserve the original 12 degrees/second.
        float angle = Time.time * 12f * Mathf.Deg2Rad;
        float sin = Mathf.Sin(angle);
        float cos = Mathf.Cos(angle);
        for (int i = 0; i < baseUVs.Length; i++)
        {
            Vector2 uv = baseUVs[i] - Vector2.one * 0.5f;
            animatedUVs[i] = new Vector2(cos * uv.x - sin * uv.y,
                sin * uv.x + cos * uv.y) + Vector2.one * 0.5f;
        }
        mesh.uv = animatedUVs;
    }

    private void SetColor(float alpha)
    {
        var color = new Color(Gold.r, Gold.g, Gold.b, alpha);
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        meshRenderer.SetPropertyBlock(properties);
    }

    private void OnDestroy()
    {
        ReleaseObject(mesh);
        if (!ownsResources) return;
        markerCount--;
        if (markerCount <= 0) ReleaseSharedResources();
    }

    private static void ReleaseSharedResources()
    {
        ReleaseObject(ringMaterial);
        ReleaseObject(ringTexture);
        ringMaterial = null;
        ringTexture = null;
    }

    private static void ReleaseObject(Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }

    private static Material RingMaterial
    {
        get
        {
            if (ringMaterial != null) return ringMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            ringMaterial = new Material(shader) { name = "PortalGroundRingMaterial" };
            ringMaterial.SetTexture("_BaseMap", RingTexture);
            ringMaterial.SetTexture("_MainTex", RingTexture);
            ringMaterial.SetOverrideTag("RenderType", "Transparent");
            ringMaterial.SetFloat("_Surface", 1f);
            ringMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            ringMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            ringMaterial.SetFloat("_ZWrite", 0f);
            ringMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            ringMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ringMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return ringMaterial;
        }
    }

    // ------------------------------------------------------------------ hinh vong sang

    private static Texture2D RingTexture
    {
        get
        {
            if (ringTexture != null)
                return ringTexture;

            const int size = 256;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    // Vien sang ngoai + vong mo ben trong + nen trong nhat
                    float edge = Mathf.Exp(-Mathf.Pow((r - 0.9f) / 0.035f, 2f));
                    float glow = Mathf.Exp(-Mathf.Pow((r - 0.9f) / 0.11f, 2f)) * 0.45f;
                    float inner = Mathf.Exp(-Mathf.Pow((r - 0.62f) / 0.02f, 2f)) * 0.5f;
                    float fill = r < 0.9f ? 0.12f * (r / 0.9f) : 0f;

                    // Vong trong dut khuc (8 doan) cho co hoa van
                    float angle = Mathf.Atan2(dy, dx);
                    inner *= Mathf.Clamp01(Mathf.Cos(angle * 8f) * 3f + 1.2f);

                    float a = Mathf.Clamp01(Mathf.Max(Mathf.Max(edge, glow), Mathf.Max(inner, fill)));
                    if (r > 1f)
                        a = 0f;

                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "PortalGroundRing";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels(pixels);
            tex.Apply(false, true);

            ringTexture = tex;
            return ringTexture;
        }
    }
}
