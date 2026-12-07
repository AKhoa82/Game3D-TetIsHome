using UnityEngine;

/// <summary>Shows the portion picked from a source on the character's right hand.</summary>
[DefaultExecutionOrder(200)]
public class BanhIngredientHandVisual : MonoBehaviour
{
    private Transform hand;
    private Transform middleKnuckle;
    private Transform indexKnuckle;
    private Transform littleKnuckle;
    private SeatedFootIK bodyIK;
    private PlayerCameraController playerCamera;
    private GameObject heldRoot;
    private GameObject heldModel;
    private string heldItemId;

    public static void ShowOnPlayer(string itemId)
    {
        var player = FindFirstObjectByType<PlayerSeating>();
        if (player == null)
            return;
        var visual = player.GetComponent<BanhIngredientHandVisual>();
        if (visual == null)
            visual = player.gameObject.AddComponent<BanhIngredientHandVisual>();
        visual.Show(itemId);
    }

    private void Awake()
    {
        playerCamera = FindFirstObjectByType<PlayerCameraController>();
        var animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
        {
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            middleKnuckle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            indexKnuckle = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            littleKnuckle = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            bodyIK = animator.GetComponent<SeatedFootIK>();
            bodyIK?.SetHeldIngredientVisual(this);
        }
    }

    public void Show(string itemId)
    {
        if (heldItemId == itemId && heldModel != null)
            return;
        Clear();
        if (itemId == null)
            return;
        var prefab = BanhIngredientVisualLibrary.Get(itemId);
        if (prefab == null)
            return;

        heldItemId = itemId;
        heldRoot = new GameObject("NguyenLieuTrenTay");
        heldModel = Instantiate(prefab, heldRoot.transform);
        heldModel.name = "DangCam_" + itemId;
        heldModel.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        heldModel.transform.localScale = Vector3.one;

        // Imported FBX meshes and avatar bones can have very different scales.
        // Keep the model in world space and normalize its rendered size.
        var renderers = heldModel.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            float targetSize = itemId == "dong_leaf" ? 0.42f :
                itemId == "thit_ba_chi" ? 0.12f : 0.15f;
            if (largest > 0.001f)
                heldModel.transform.localScale = Vector3.one * (targetSize / largest);

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            heldModel.transform.localPosition -= heldRoot.transform.InverseTransformPoint(bounds.center);
        }

        foreach (var collider in heldModel.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var interactable in heldModel.GetComponentsInChildren<Interactable>(true))
            interactable.enabled = false;
        FollowHand();
    }

    private void LateUpdate() => FollowHand();

    private void FollowHand()
    {
        if (heldRoot == null)
            return;
        if (hand == null)
            return;
        Quaternion rotation = hand.rotation;
        Vector3 position = hand.position;
        if (middleKnuckle != null)
        {
            // RightHand is the wrist. The carried portion belongs over the
            // palm, between that wrist and the finger roots.
            position = Vector3.Lerp(hand.position, middleKnuckle.position, 0.65f);
            if (indexKnuckle != null && littleKnuckle != null)
            {
                Vector3 alongFingers = middleKnuckle.position - hand.position;
                Vector3 acrossPalm = indexKnuckle.position - littleKnuckle.position;
                Vector3 normal = Vector3.Cross(acrossPalm, alongFingers).normalized;
                if (normal.sqrMagnitude > 0.01f)
                {
                    if (playerCamera == null)
                        playerCamera = FindFirstObjectByType<PlayerCameraController>();
                    if (playerCamera != null &&
                        Vector3.Dot(normal, playerCamera.transform.position - position) < 0f)
                        normal = -normal;
                    // The camera-facing side of this avatar's hand is its back.
                    // Move the portion through the palm plane and slightly down
                    // so it sits in the cupped hand instead of on the knuckles.
                    position -= normal * (heldItemId == "dong_leaf" ? 0.014f : 0.022f);
                    position += Vector3.down * (heldItemId == "dong_leaf" ? 0.025f : 0.03f);
                    rotation = Quaternion.LookRotation(alongFingers, normal);
                }
            }
        }
        else
            position += hand.rotation * new Vector3(0f, 0.015f, 0.045f);
        heldRoot.transform.SetPositionAndRotation(position, rotation);
    }

    public void ApplyHandIK(Animator animator)
    {
        if (playerCamera == null)
            playerCamera = FindFirstObjectByType<PlayerCameraController>();
        bool useIK = heldModel != null && playerCamera != null && playerCamera.IsFirstPerson;
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, useIK ? 1f : 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, useIK ? 0.8f : 0f);
        if (!useIK) return;

        var camera = playerCamera.GetComponent<Camera>();
        if (camera == null) return;
        // Move the avatar's real right hand into view. The held model always
        // follows its hand bone; it never floats independently of the player.
        animator.SetIKPosition(AvatarIKGoal.RightHand,
            camera.ViewportToWorldPoint(new Vector3(0.69f, 0.26f, 0.30f)));
        animator.SetIKRotation(AvatarIKGoal.RightHand,
            camera.transform.rotation * Quaternion.Euler(-15f, 10f, -18f));
    }

    public void Clear()
    {
        heldItemId = null;
        if (heldRoot != null)
            Destroy(heldRoot);
        heldRoot = null;
        heldModel = null;
    }

    private void OnDestroy()
    {
        if (bodyIK != null)
            bodyIK.SetHeldIngredientVisual(null);
        Clear();
    }
}
