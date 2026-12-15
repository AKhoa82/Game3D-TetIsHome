using UnityEngine;

// Executes after SeatedFootIK. Only the right arm is overridden; no controller/layer edits.
[DefaultExecutionOrder(200), RequireComponent(typeof(Animator))]
public sealed class BucketArmIK : MonoBehaviour
{
    [SerializeField] PlayerWaterBucket owner;
    [SerializeField] Quaternion[] gripFingers;
    Animator animator;
    public const int FingerCount = 15;
    public static HumanBodyBones GripBone(int index) => (HumanBodyBones)((int)HumanBodyBones.RightThumbProximal + index);
    public bool HasGripPose => gripFingers != null && gripFingers.Length == FingerCount;
    public void Initialize(PlayerWaterBucket player) { owner = player; animator = GetComponent<Animator>(); }
    void OnAnimatorIK(int layerIndex)
    {
        if (owner == null || !owner.IsHolding) return;
        if (animator == null) animator = GetComponent<Animator>();
        if (!animator.isHuman) return;
        var upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (upper == null || lower == null || hand == null) return;
        float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
        float weight = owner.PoseWeight;
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, weight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, owner.HandTarget(upper, length));
        animator.SetIKRotation(AvatarIKGoal.RightHand, owner.WristRotation);
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, weight * .65f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, upper.position + owner.transform.right * .25f - owner.transform.up * .2f);
        ApplyGrip(animator, weight, true);
    }

    public void ApplyGripForPreview(Animator a) => ApplyGrip(a, 1, false);
    void ApplyGrip(Animator a, float weight, bool animatorIK)
    {
        if (!HasGripPose) { CurlFingers(a, weight, animatorIK); return; }
        for (int i=0;i<FingerCount;i++)
        {
            var id=GripBone(i);var bone=a.GetBoneTransform(id);if(bone==null)continue;
            var rotation=Quaternion.Slerp(bone.localRotation,gripFingers[i],weight);
            if(animatorIK)a.SetBoneLocalRotation(id,rotation);else bone.localRotation=rotation;
        }
    }

    // Derive flexion axes from this rig's palm/finger directions, not Euler assumptions.
    public static void CurlFingers(Animator a, float weight, bool animatorIK)
    {
        var hand=a.GetBoneTransform(HumanBodyBones.RightHand);
        var index=a.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        var little=a.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        if(hand==null||index==null||little==null)return;
        Vector3 normal=Vector3.Cross(index.position-hand.position,little.position-hand.position).normalized;
        var thumb=a.GetBoneTransform(HumanBodyBones.RightThumbDistal);
        if(thumb!=null&&Vector3.Dot(normal,thumb.position-hand.position)<0)normal=-normal;
        var fingers=new[]{HumanBodyBones.RightIndexProximal,HumanBodyBones.RightMiddleProximal,HumanBodyBones.RightRingProximal,HumanBodyBones.RightLittleProximal};
        foreach(var first in fingers)
            for(int part=0;part<3;part++)
            {
                var id=(HumanBodyBones)((int)first+part);var bone=a.GetBoneTransform(id);
                if(bone==null||bone.childCount==0)continue;
                Vector3 direction=(bone.GetChild(0).position-bone.position).normalized;
                Vector3 axis=bone.InverseTransformDirection(Vector3.Cross(direction,normal).normalized);
                float angle=(part==0?35:part==1?45:22)*weight;
                Quaternion rotation=bone.localRotation*Quaternion.AngleAxis(angle,axis);
                if(animatorIK)a.SetBoneLocalRotation(id,rotation);else bone.localRotation=rotation;
            }
    }
}
