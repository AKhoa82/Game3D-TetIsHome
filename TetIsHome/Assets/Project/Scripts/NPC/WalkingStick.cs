using UnityEngine;

/// <summary>
/// Gay chong cho NPC gia (vd ba cu di cho): cay gay dai tay nam, dau duoi luon cham dat ngay duoi / truoc tay,
/// than gay di qua nam tay. Tu tao hinh (than tru + num tren dau) luc chay, khong co collider.
/// Dat tren object goc cua NPC (co Animator Humanoid o object con). Chay sau animation + IK (LateUpdate).
/// </summary>
[DisallowMultipleComponent]
public class WalkingStick : MonoBehaviour
{
    [SerializeField] private bool rightHand = true;
    [Tooltip("Chieu dai gay (m, kich thuoc that ngoai the gioi)")]
    [SerializeField, Min(0.3f)] private float length = 1.1f;
    [SerializeField, Min(0.005f)] private float radius = 0.016f;
    [Tooltip("Dau duoi gay chong truoc nam tay bao nhieu (m)")]
    [SerializeField] private float forwardOffset = 0.06f;
    [SerializeField] private Material material;

    private Animator animator;
    private Transform hand, middle;
    private Transform shaft, knob, tip;

    public void Configure(bool useRightHand, float stickLength, Material stickMaterial)
    {
        rightHand = useRightHand;
        length = Mathf.Max(0.3f, stickLength);
        material = stickMaterial;
    }

    private void Start()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
        {
            Debug.LogWarning("[NPC] " + name + ": gay chong can Animator Humanoid", this);
            enabled = false;
            return;
        }

        hand = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        middle = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);

        var root = new GameObject("Walking Stick").transform;
        root.SetParent(transform, false);
        shaft = MakePart(PrimitiveType.Cylinder, root, "Shaft");
        knob = MakePart(PrimitiveType.Sphere, root, "Knob");
        tip = MakePart(PrimitiveType.Sphere, root, "Tip");
    }

    private Transform MakePart(PrimitiveType type, Transform parent, string partName)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = partName;
        Destroy(go.GetComponent<Collider>()); // khong chan duong / khong lam IK chan tuong la mat dat
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<MeshRenderer>();
        if (material != null)
            r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go.transform;
    }

    private void LateUpdate()
    {
        if (hand == null || shaft == null)
            return;

        // Diem nam: giua co tay va goc ngon giua (long ban tay); rig khong co ngon thi lui theo truc ngon tay
        Vector3 grip = middle != null
            ? Vector3.Lerp(hand.position, middle.position, 0.75f)
            : hand.position + hand.up * 0.06f * transform.lossyScale.y;

        Vector3 forward = transform.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 groundXZ = grip + forward * forwardOffset;
        float groundY = GroundY(groundXZ, transform.position.y);
        Vector3 bottom = new Vector3(groundXZ.x, groundY, groundXZ.z);

        Vector3 dir = grip - bottom;
        float reach = dir.magnitude;
        dir = reach > 0.001f ? dir / reach : Vector3.up;
        if (reach > length * 0.92f)
            bottom = grip - dir * (length * 0.92f); // tay nhac cao qua: gay nhac khoi dat theo tay

        Vector3 top = bottom + dir * length;
        float scale = Mathf.Max(0.001f, transform.lossyScale.y);

        // Cylinder mac dinh cao 2, ban kinh 0.5 -> doi ve kich thuoc that (bu scale cua NPC)
        shaft.SetPositionAndRotation((bottom + top) * 0.5f, Quaternion.FromToRotation(Vector3.up, dir));
        shaft.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f) / scale;
        knob.position = top;
        knob.localScale = Vector3.one * (radius * 3.2f) / scale;
        tip.position = bottom + dir * radius;
        tip.localScale = Vector3.one * (radius * 2.2f) / scale;
    }

    private float GroundY(Vector3 p, float fallback)
    {
        // Ban tu tam tay xuong (khong trung mai che / den long phia tren)
        var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 0.05f, p.z), Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float y = fallback;
        foreach (var h in hits)
        {
            if (h.distance >= best || h.collider.transform.IsChildOf(transform) ||
                h.collider.GetComponentInParent<NPCController>() != null ||
                h.collider.GetComponentInParent<CharacterController>() != null)
                continue;
            best = h.distance;
            y = h.point.y;
        }
        return y;
    }
}
