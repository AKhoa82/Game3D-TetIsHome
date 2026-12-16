using UnityEngine;

/// <summary>Keeps both feet on the mat while the seated body is lowered.</summary>
[RequireComponent(typeof(Animator))]
public class SeatedFootIK : MonoBehaviour
{
    private Animator animator;
    private PlayerSeating seating;
    private BanhIngredientHandVisual heldIngredientVisual;
    private PlayerCleaningTools cleaningTools;
    public void SetCleaningTools(PlayerCleaningTools tools) => cleaningTools = tools;

    public void Initialize(PlayerSeating owner)
    {
        seating = owner;
        animator = GetComponent<Animator>();
    }

    public void SetHeldIngredientVisual(BanhIngredientHandVisual visual) =>
        heldIngredientVisual = visual;

    private void OnAnimatorIK(int layerIndex)
    {
        if (animator == null)
            return;

        float weight = seating != null ? seating.FootIKWeight : 0f;
        ApplyFoot(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftFoot, weight);
        ApplyFoot(AvatarIKGoal.RightFoot, HumanBodyBones.RightFoot, weight);
        if (cleaningTools != null && cleaningTools.IsHolding)
            cleaningTools.ApplyHandIK(animator);
        else if (heldIngredientVisual != null)
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            heldIngredientVisual.ApplyHandIK(animator);
        }
        else
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
        }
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
