using UnityEngine;

/// <summary>
/// Dat ban chan nhan vat Humanoid len mat dat that (dat doc / go ghe) bang IK:
/// - Moi chan ban tia xuong tai vi tri chan trong animation, nang / ha chan theo mat dat
///   (giu nguyen do nhac chan khi buoc), xoay ban chan theo do doc.
/// - Ha hong (body) xuong bang muc chan thap hon de chan vuon toi dat, khong bi duoi thang / lo lung.
/// Can bat "IK Pass" tren layer cua Animator. Dat cung GameObject voi Animator.
/// </summary>
[RequireComponent(typeof(Animator))]
[DisallowMultipleComponent]
public class GroundFootIK : MonoBehaviour
{
    [Tooltip("Ban tia tu cao hon mat chan bao nhieu (m) - chan duoc nang len toi da chung nay")]
    [SerializeField, Min(0.05f)] private float raycastUp = 0.45f;
    [Tooltip("Ban tia xuong duoi mat chan bao nhieu (m)")]
    [SerializeField, Min(0.05f)] private float raycastDown = 0.6f;
    [Tooltip("Ha hong toi da (m) khi mot chan dung cho thap hon")]
    [SerializeField, Min(0f)] private float maxPelvisDrop = 0.35f;
    [SerializeField, Min(1f)] private float smoothing = 12f;
    [SerializeField, Range(0f, 1f)] private float footRotationWeight = 0.7f;

    private static readonly RaycastHit[] Hits = new RaycastHit[12];

    private Animator animator;
    private Transform owner;
    private float pelvisOffset;
    private float leftDelta, rightDelta;

    /// <summary>Bat / tat (vd tat khi ngoi). Tat thi tra hong ve dung cho tu tu.</summary>
    public bool Active { get; set; } = true;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        // Bo qua collider cua chinh nhan vat (capsule tren object goc)
        var npc = GetComponentInParent<NPCController>();
        var controller = GetComponentInParent<CharacterController>();
        owner = npc != null ? npc.transform : controller != null ? controller.transform : transform;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (animator == null || !animator.isHuman || layerIndex != 0)
            return;

        float dt = animator.updateMode == AnimatorUpdateMode.UnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        float blend = 1f - Mathf.Exp(-smoothing * dt);
        float baseY = transform.position.y; // mat chan cua model (model dat chan o goc)

        Vector3 leftPos = Vector3.zero, rightPos = Vector3.zero;
        Quaternion leftRot = Quaternion.identity, rightRot = Quaternion.identity;
        float lDelta = 0f, rDelta = 0f;
        bool left = Active && Solve(AvatarIKGoal.LeftFoot, baseY, out leftPos, out leftRot, out lDelta);
        bool right = Active && Solve(AvatarIKGoal.RightFoot, baseY, out rightPos, out rightRot, out rDelta);
        leftDelta = Mathf.Lerp(leftDelta, left ? lDelta : 0f, blend);
        rightDelta = Mathf.Lerp(rightDelta, right ? rDelta : 0f, blend);

        // Hong ha theo chan thap hon (chi ha, khong nang: chan cao hon thi co goi lai)
        float drop = Mathf.Clamp(Mathf.Min(0f, Mathf.Min(leftDelta, rightDelta)), -maxPelvisDrop, 0f);
        pelvisOffset = Mathf.Lerp(pelvisOffset, drop, blend);
        animator.bodyPosition += Vector3.up * pelvisOffset;

        ApplyFoot(AvatarIKGoal.LeftFoot, left, leftPos, leftDelta, leftRot);
        ApplyFoot(AvatarIKGoal.RightFoot, right, rightPos, rightDelta, rightRot);
    }

    /// <summary>delta = mat dat duoi chan cao hon (+) / thap hon (-) mat chan cua model bao nhieu.</summary>
    private bool Solve(AvatarIKGoal goal, float baseY, out Vector3 position, out Quaternion rotation, out float delta)
    {
        position = animator.GetIKPosition(goal);
        rotation = animator.GetIKRotation(goal);
        delta = 0f;

        Vector3 origin = new Vector3(position.x, baseY + raycastUp, position.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, raycastUp + raycastDown, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 normal = Vector3.up;
        for (int i = 0; i < count; i++)
        {
            var hit = Hits[i];
            if (hit.distance >= best || IsCharacter(hit.collider))
                continue;
            best = hit.distance;
            delta = hit.point.y - baseY;
            normal = hit.normal;
        }

        if (best == float.MaxValue)
            return false;

        // Ban chan nghieng theo doc (gioi han 30 do tranh bi bat ngua o mep bac)
        if (Vector3.Angle(normal, Vector3.up) > 30f)
            normal = Vector3.RotateTowards(Vector3.up, normal, 30f * Mathf.Deg2Rad, 0f);
        rotation = Quaternion.FromToRotation(Vector3.up, normal) * rotation;
        return true;
    }

    private void ApplyFoot(AvatarIKGoal goal, bool grounded, Vector3 animated, float delta, Quaternion rotation)
    {
        if (!grounded)
        {
            animator.SetIKPositionWeight(goal, 0f);
            animator.SetIKRotationWeight(goal, 0f);
            return;
        }

        // Vi tri chan trong animation (da gom do nhac chan) + do lech mat dat
        Vector3 position = animated + Vector3.up * delta;
        animator.SetIKPositionWeight(goal, 1f);
        animator.SetIKPosition(goal, position);
        animator.SetIKRotationWeight(goal, footRotationWeight);
        animator.SetIKRotation(goal, rotation);
    }

    private bool IsCharacter(Collider collider)
    {
        var t = collider.transform;
        if (t.IsChildOf(owner))
            return true;
        return collider.GetComponentInParent<NPCController>() != null ||
               collider.GetComponentInParent<CharacterController>() != null;
    }
}
