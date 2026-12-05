using UnityEngine;

/// <summary>Keeps both feet on the mat while the seated body is lowered.</summary>
[RequireComponent(typeof(Animator))]
public class SeatedFootIK : MonoBehaviour
{
    private Animator animator;
    private PlayerSeating seating;

    public void Initialize(PlayerSeating owner)
    {
        seating = owner;
        animator = GetComponent<Animator>();
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (animator == null)
            return;

        float weight = seating != null ? seating.FootIKWeight : 0f;
        ApplyFoot(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftFoot, weight);
        ApplyFoot(AvatarIKGoal.RightFoot, HumanBodyBones.RightFoot, weight);
    }

    private void ApplyFoot(AvatarIKGoal goal, HumanBodyBones bone, float weight)
    {
        animator.SetIKPositionWeight(goal, weight);
        if (weight <= 0f)
            return;

        Vector3 position = animator.GetBoneTransform(bone).position;
        position.y = seating.SeatSurfaceY + 0.005f;
        animator.SetIKPosition(goal, position);
    }
}
