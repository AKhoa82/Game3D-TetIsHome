using UnityEngine;

/// <summary>
/// Qua quyt thanh nien pha phach nem vao Player: cam tren tay luc vung tay (CreateHeld), buong ra bay theo
/// duong cong (Launch). Trung Player -> tru mau qua EnemyDamage (ton trong do / ne cua Player);
/// trung vat khac -> roi xuong dat roi bien mat.
/// </summary>
public class ThugThrownObject : MonoBehaviour
{
    private const float Radius = 0.07f;
    private const float Gravity = 9.81f;

    private static Material sharedMaterial;

    private Vector3 velocity;
    private bool flying;
    private int damage;
    private PlayerMovement target;
    private Vector3 attackerPosition;
    private float dieAt;

    /// <summary>Tao qua quyt nam trong tay (chua bay).</summary>
    public static GameObject CreateHeld(Transform hand)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Qua quyt (nem)";
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = Material();
        go.transform.SetParent(hand, false);
        // Xuong tay Mixamo bi scale theo model: dat kich thuoc theo the gioi
        go.transform.localPosition = Vector3.zero;
        float parentScale = hand.lossyScale.x;
        go.transform.localScale = Vector3.one * (Radius * 2f / Mathf.Max(0.0001f, parentScale));
        go.AddComponent<ThugThrownObject>();
        return go;
    }

    public void Launch(Vector3 aim, float speed, int hitDamage, PlayerMovement player, Vector3 from)
    {
        transform.SetParent(null, true);
        transform.localScale = Vector3.one * Radius * 2f;
        damage = hitDamage;
        target = player;
        attackerPosition = from;

        Vector3 start = transform.position;
        Vector3 delta = aim - start;
        float flat = new Vector3(delta.x, 0f, delta.z).magnitude;
        float t = Mathf.Clamp(flat / speed, 0.25f, 2f);
        // v0 de toi aim sau t giay duoi trong luc
        velocity = delta / t + Vector3.up * (0.5f * Gravity * t);
        flying = true;
        dieAt = Time.time + 4f;
    }

    private static readonly RaycastHit[] Hits = new RaycastHit[8];

    private void Update()
    {
        if (!flying)
            return;
        if (Time.time >= dieAt)
        {
            Destroy(gameObject);
            return;
        }

        velocity += Vector3.down * Gravity * Time.deltaTime;
        Vector3 move = velocity * Time.deltaTime;
        float dist = move.magnitude;
        if (dist < 0.0001f)
            return;

        int n = Physics.SphereCastNonAlloc(transform.position, Radius, move / dist, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? nearest = null;
        for (int i = 0; i < n; i++)
        {
            var c = Hits[i].collider;
            if (c.GetComponentInParent<ThanhNienAI>() != null)
                continue;
            if (nearest == null || Hits[i].distance < nearest.Value.distance)
                nearest = Hits[i];
        }

        if (nearest == null)
        {
            transform.position += move;
            return;
        }

        var hit = nearest.Value;
        var player = hit.collider.GetComponentInParent<PlayerMovement>();
        if (player != null && player == target)
        {
            EnemyDamage.TryApply(player, damage, attackerPosition);
            Destroy(gameObject);
            return;
        }

        // Trung tuong / quay / dat: roi xuong lan di
        flying = false;
        transform.position = hit.point + hit.normal * Radius;
        var col = gameObject.AddComponent<SphereCollider>();
        col.radius = 0.5f;
        var body = gameObject.AddComponent<Rigidbody>();
        body.mass = 0.1f;
        body.linearVelocity = Vector3.Reflect(velocity, hit.normal) * 0.3f;
        Destroy(gameObject, 3f);
    }

    private static Material Material()
    {
        if (sharedMaterial != null)
            return sharedMaterial;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        sharedMaterial = new Material(shader) { name = "Qua quyt" };
        var orange = new Color(1f, 0.52f, 0.08f);
        if (sharedMaterial.HasProperty("_BaseColor")) sharedMaterial.SetColor("_BaseColor", orange);
        if (sharedMaterial.HasProperty("_Color")) sharedMaterial.SetColor("_Color", orange);
        if (sharedMaterial.HasProperty("_Smoothness")) sharedMaterial.SetFloat("_Smoothness", 0.35f);
        return sharedMaterial;
    }
}
