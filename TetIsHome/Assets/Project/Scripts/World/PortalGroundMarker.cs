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

    private static Sprite ringSprite;

    private ScenePortal portal;
    private SpriteRenderer spriteRenderer;
    private Transform player;
    private float radius;
    private float brightness;

    // ------------------------------------------------------------------ tu tao khi nap map

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        ringSprite = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var portal in root.GetComponentsInChildren<ScenePortal>(true))
                Create(portal);
        }
    }

    private static void Create(ScenePortal portal)
    {
        if (!TryFindGround(portal.transform.position, out Vector3 ground))
            ground = portal.transform.position;

        // ScenePortal do khoang cach 3D toi diem cong: doi ra ban kinh tren mat dat
        float height = Mathf.Abs(portal.transform.position.y - ground.y);
        float reach = portal.InteractDistance;
        float groundRadius = height < reach ? Mathf.Sqrt(reach * reach - height * height) : 0.5f;

        // Dat rieng trong map (khong lam con cua cong de khong bi meo theo ti le cua cong)
        var go = new GameObject("PortalGroundMarker_" + portal.name);
        SceneManager.MoveGameObjectToScene(go, portal.gameObject.scene);
        go.transform.SetPositionAndRotation(ground + Vector3.up * GroundLift, Quaternion.Euler(90f, 0f, 0f));

        var marker = go.AddComponent<PortalGroundMarker>();
        marker.portal = portal;
        marker.radius = Mathf.Max(0.5f, groundRadius);
        marker.spriteRenderer = go.AddComponent<SpriteRenderer>();
        marker.spriteRenderer.sprite = RingSprite;
        marker.spriteRenderer.color = new Color(Gold.r, Gold.g, Gold.b, 0f);

        // Sprite rong 1 met -> phong to theo duong kinh
        float diameter = marker.radius * 2f;
        go.transform.localScale = new Vector3(diameter, diameter, 1f);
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

    // ------------------------------------------------------------------ hieu ung

    private void Update()
    {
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

        spriteRenderer.color = new Color(Gold.r, Gold.g, Gold.b, brightness);
        transform.rotation = Quaternion.Euler(90f, Time.time * 12f, 0f);
    }

    // ------------------------------------------------------------------ hinh vong sang

    private static Sprite RingSprite
    {
        get
        {
            if (ringSprite != null)
                return ringSprite;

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

            // pixelsPerUnit = size: sprite rong dung 1 met
            ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return ringSprite;
        }
    }
}
