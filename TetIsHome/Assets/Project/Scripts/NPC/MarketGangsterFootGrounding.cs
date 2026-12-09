using UnityEngine;

/// <summary>Keeps the gangster's shoes on the market floor after Humanoid retargeting.</summary>
public sealed class MarketGangsterFootGrounding : MonoBehaviour
{
    [SerializeField, Min(0f)] private float soleClearance = 0.015f;

    private readonly RaycastHit[] groundHits = new RaycastHit[24];
    private Animator animator;
    private Transform leftFoot;
    private Transform rightFoot;
    private Transform visualRoot;
    private Terrain terrain;
    private float footBoneToSole;

    private void Awake()
    {
        InitializeFromRestPose();
    }

    public void InitializeFromRestPose()
    {
        animator = GetComponentInChildren<Animator>();
        SkinnedMeshRenderer renderer = GetComponentInChildren<SkinnedMeshRenderer>();
        if (animator == null || !animator.isHuman || renderer == null)
        {
            enabled = false;
            return;
        }
        visualRoot = animator.transform;
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (leftFoot == null || rightFoot == null)
        {
            enabled = false;
            return;
        }
        // SkinnedMeshRenderer.bounds includes an oversized import bound on this FBX.
        // Measure the actual skinned vertices once, before the walk animation starts.
        Mesh bakedMesh = new Mesh();
        renderer.BakeMesh(bakedMesh, true);
        float soleY = float.PositiveInfinity;
        foreach (Vector3 vertex in bakedMesh.vertices)
            soleY = Mathf.Min(soleY, renderer.transform.TransformPoint(vertex).y);
        if (Application.isPlaying)
            Destroy(bakedMesh);
        else
            DestroyImmediate(bakedMesh);
        footBoneToSole = Mathf.Max(0f,
            Mathf.Min(leftFoot.position.y, rightFoot.position.y) - soleY);
        terrain = Terrain.activeTerrain;
    }

    private void LateUpdate()
    {
        GroundNow();
    }

    public void GroundNow()
    {
        if (leftFoot == null || rightFoot == null || visualRoot == null)
            return;
        float groundY = FindGroundHeight();
        float lowestFootY = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
        float correction = groundY + footBoneToSole + soleClearance - lowestFootY;
        if (!float.IsNaN(correction) && !float.IsInfinity(correction))
            visualRoot.position += Vector3.up * Mathf.Clamp(correction, -2f, 2f);
    }

    private float FindGroundHeight()
    {
        Vector3 origin = transform.position + Vector3.up * 0.8f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 3.5f,
            ~0, QueryTriggerInteraction.Ignore);
        float highest = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.collider.transform.IsChildOf(transform) ||
                hit.point.y > transform.position.y + 0.25f)
                continue;
            highest = Mathf.Max(highest, hit.point.y);
        }
        if (!float.IsNegativeInfinity(highest))
            return highest;
        return terrain != null
            ? terrain.SampleHeight(transform.position) + terrain.transform.position.y
            : transform.position.y;
    }
}
