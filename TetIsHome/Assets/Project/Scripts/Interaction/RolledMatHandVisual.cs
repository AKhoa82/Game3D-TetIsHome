using UnityEngine;

/// <summary>Displays the rolled mat on the player's hand while it is being carried.</summary>
public class RolledMatHandVisual : MonoBehaviour
{
    private Transform hand;
    private GameObject heldRoot;

    public static void ShowOnPlayer(GameObject rolledModel)
    {
        var player = FindFirstObjectByType<PlayerSeating>();
        if (player == null)
            return;
        var visual = player.GetComponent<RolledMatHandVisual>();
        if (visual == null)
            visual = player.gameObject.AddComponent<RolledMatHandVisual>();
        visual.Show(rolledModel);
    }

    public static void ClearOnPlayer()
    {
        var player = FindFirstObjectByType<PlayerSeating>();
        if (player != null && player.TryGetComponent(out RolledMatHandVisual visual))
            visual.Clear();
    }

    private void Awake()
    {
        var animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    private void Show(GameObject rolledModel)
    {
        Clear();
        if (hand == null || rolledModel == null)
            return;

        heldRoot = new GameObject("ChieuCuonTrenTay");
        var model = Instantiate(rolledModel, heldRoot.transform);
        model.SetActive(true);
        model.name = "ChieuCuonDangCam";
        model.transform.localPosition = Vector3.zero;

        foreach (var collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var interaction in model.GetComponentsInChildren<Interactable>(true))
            interaction.enabled = false;

        var renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (largest > 0.001f)
                model.transform.localScale *= 0.65f / largest;

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            model.transform.localPosition -= heldRoot.transform.InverseTransformPoint(bounds.center);
        }
        FollowHand();
    }

    private void LateUpdate() => FollowHand();

    private void FollowHand()
    {
        if (hand == null || heldRoot == null)
            return;
        heldRoot.transform.SetPositionAndRotation(
            hand.position + hand.rotation * new Vector3(0.04f, 0.01f, 0.1f),
            hand.rotation * Quaternion.Euler(0f, 0f, 90f));
    }

    private void Clear()
    {
        if (heldRoot != null)
            Destroy(heldRoot);
        heldRoot = null;
    }

    private void OnDestroy() => Clear();
}
