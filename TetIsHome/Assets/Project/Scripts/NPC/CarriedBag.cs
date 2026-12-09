using UnityEngine;

/// <summary>
/// Tui xach tay cho NPC (vd anh di cho: clip "Walking With Shopping Bag" nam mot tui vo hinh o tay phai).
/// Tu tao hinh luc chay, khong collider: than tui (hop det), hai quai tu nam tay xuong mieng tui,
/// do mua thoi ra mieng tui (bo la xanh, cuon giay do). Tui treo thang xuong theo trong luc va hoi dua
/// theo chuyen dong cua tay. Dat tren object goc cua NPC (Animator Humanoid o object con).
/// </summary>
[DisallowMultipleComponent]
public class CarriedBag : MonoBehaviour
{
    [SerializeField] private bool rightHand = true;
    [Tooltip("Kich thuoc than tui (m, rong x cao x day)")]
    [SerializeField] private Vector3 size = new Vector3(0.30f, 0.34f, 0.13f);
    [Tooltip("Do dai quai tu nam tay xuong mieng tui (m)")]
    [SerializeField, Min(0.02f)] private float handleLength = 0.11f;
    [SerializeField] private Material bagMaterial;
    [SerializeField] private Material leafMaterial;
    [SerializeField] private Material paperMaterial;
    [Tooltip("Do dua theo tay: cang lon cang dua nhieu")]
    [SerializeField, Range(0f, 0.2f)] private float swing = 0.06f;

    private Animator animator;
    private Transform hand, middle, bagRoot;
    private Vector3 lastGrip;
    private Vector3 hangDir = Vector3.down;
    private bool hasLast;

    public void Configure(bool useRightHand, Material bag, Material leaf, Material paper)
    {
        rightHand = useRightHand;
        bagMaterial = bag;
        leafMaterial = leaf;
        paperMaterial = paper;
    }

    private void Start()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
        {
            Debug.LogWarning("[NPC] " + name + ": tui xach can Animator Humanoid", this);
            enabled = false;
            return;
        }

        hand = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        middle = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        BuildVisual();
    }

    /// <summary>Hinh tui trong khung toa do cua bagRoot: goc = nam tay, truc -Y = huong treo, truc Z = huong NPC nhin.</summary>
    private void BuildVisual()
    {
        bagRoot = new GameObject("Carried Bag").transform;
        bagRoot.SetParent(transform, false);

        float top = -handleLength;
        // Than tui: xach ben hong nen mat rong doc theo huong di (truc Z), be day theo truc X
        Part(PrimitiveType.Cube, "Body", bagMaterial,
            new Vector3(0f, top - size.y * 0.5f, 0f), Quaternion.identity, new Vector3(size.z, size.y, size.x));
        // Hai quai: tu nam tay xoe xuong hai mep mieng tui (truoc / sau)
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 from = Vector3.zero;
            Vector3 to = new Vector3(0f, top + 0.01f, side * size.x * 0.28f);
            Vector3 mid = (from + to) * 0.5f;
            float len = (to - from).magnitude;
            Part(PrimitiveType.Cylinder, "Handle", bagMaterial, mid,
                Quaternion.FromToRotation(Vector3.up, (to - from).normalized), new Vector3(0.012f, len * 0.5f, 0.012f));
        }
        // Do mua thoi ra mieng tui: bo la (xanh) nghieng, cuon giay do
        Part(PrimitiveType.Cylinder, "Leaves", leafMaterial,
            new Vector3(0f, top + 0.02f, -size.x * 0.18f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.05f, 0.09f, 0.07f));
        Part(PrimitiveType.Cylinder, "Paper Roll", paperMaterial,
            new Vector3(0.01f, top + 0.03f, size.x * 0.2f), Quaternion.Euler(18f, 0f, 0f), new Vector3(0.045f, 0.1f, 0.045f));
    }

    private void Part(PrimitiveType type, string partName, Material material, Vector3 localPos, Quaternion localRot, Vector3 worldSize)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = partName;
        Destroy(go.GetComponent<Collider>()); // khong chan duong, khong lam IK / di dao tuong la vat can
        go.transform.SetParent(bagRoot, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = worldSize;
        if (material != null)
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private void LateUpdate()
    {
        if (hand == null || bagRoot == null)
            return;

        Vector3 grip = middle != null
            ? Vector3.Lerp(hand.position, middle.position, 0.7f)
            : hand.position + hand.up * 0.06f * transform.lossyScale.y;

        // Treo theo trong luc, dua nguoc chieu chuyen dong cua tay (quan tinh) roi tu tu ve thang dung
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 velocity = hasLast ? (grip - lastGrip) / dt : Vector3.zero;
        lastGrip = grip;
        hasLast = true;
        Vector3 target = (Vector3.down - velocity * swing).normalized;
        hangDir = Vector3.Slerp(hangDir, target, 1f - Mathf.Exp(-8f * dt)).normalized;

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, hangDir);
        if (forward.sqrMagnitude < 0.0001f)
            forward = transform.forward;
        bagRoot.SetPositionAndRotation(grip, Quaternion.LookRotation(forward, -hangDir));
        // Kich thuoc tui la kich thuoc that: bu lai scale cua NPC (object goc co the phong to)
        bagRoot.localScale = Vector3.one / Mathf.Max(0.001f, transform.lossyScale.y);
    }
}
