using UnityEngine;

/// <summary>Keeps the scanned shoulder seam intact while the gangster walks.</summary>
[DefaultExecutionOrder(200)]
public sealed class MarketGangsterArmPose : MonoBehaviour
{
    [SerializeField, Range(0f, 12f)] private float swingDegrees = 6f;

    private Animator animator;
    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private BonePose[] restPose;
    private float attackUntil;
    private float threatenUntil;

    public void PlayAttack(float seconds)
    {
        attackUntil = Time.time + seconds;
    }

    public void Threaten(float seconds)
    {
        threatenUntil = Time.time + seconds;
    }

    private struct BonePose
    {
        public Transform Bone;
        public Quaternion LocalRotation;

        public BonePose(Transform bone)
        {
            Bone = bone;
            LocalRotation = bone.localRotation;
        }
    }

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
        {
            enabled = false;
            return;
        }

        HumanBodyBones[] armBones =
        {
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand
        };
        restPose = new BonePose[armBones.Length];
        for (int i = 0; i < armBones.Length; i++)
        {
            Transform bone = animator.GetBoneTransform(armBones[i]);
            if (bone == null)
            {
                enabled = false;
                return;
            }
            restPose[i] = new BonePose(bone);
        }
        leftUpperArm = restPose[1].Bone;
        rightUpperArm = restPose[5].Bone;
    }

    private void LateUpdate()
    {
        // Let the shared Humanoid attack clip animate the whole body and both arms.
        if (Time.time < attackUntil || animator.GetCurrentAnimatorStateInfo(0).IsName("LightAttack"))
            return;

        foreach (BonePose pose in restPose)
            pose.Bone.localRotation = pose.LocalRotation;

        if (Time.time < threatenUntil)
        {
            Swing(rightUpperArm, 48f);
            return;
        }

        if (!animator.GetBool("Moving"))
            return;

        float cycle = animator.GetCurrentAnimatorStateInfo(0).normalizedTime * Mathf.PI * 2f;
        float swing = Mathf.Sin(cycle) * swingDegrees;
        Swing(leftUpperArm, swing);
        Swing(rightUpperArm, -swing);
    }

    private void Swing(Transform upperArm, float degrees)
    {
        Vector3 localAxis = upperArm.parent.InverseTransformDirection(animator.transform.right);
        upperArm.localRotation = Quaternion.AngleAxis(degrees, localAxis) * upperArm.localRotation;
    }
}
