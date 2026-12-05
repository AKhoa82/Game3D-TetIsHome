using UnityEngine;

/// <summary>Shows the portion picked from a source on the character's right hand.</summary>
public class BanhIngredientHandVisual : MonoBehaviour
{
    private Transform hand;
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
        var animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    public void Show(string itemId)
    {
        if (heldItemId == itemId && heldModel != null)
            return;
        Clear();
        if (itemId == null || hand == null)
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
        if (hand == null || heldRoot == null)
            return;
        Quaternion rotation = hand.rotation * (heldItemId == "dong_leaf"
            ? Quaternion.Euler(-75f, 0f, 15f) : Quaternion.identity);
        Vector3 position = hand.position + hand.rotation * new Vector3(0.025f, 0.015f, 0.055f);
        heldRoot.transform.SetPositionAndRotation(position, rotation);
    }

    public void Clear()
    {
        heldItemId = null;
        if (heldRoot != null)
            Destroy(heldRoot);
        heldRoot = null;
        heldModel = null;
    }

    private void OnDestroy() => Clear();
}
