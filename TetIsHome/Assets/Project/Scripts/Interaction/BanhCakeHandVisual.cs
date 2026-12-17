using UnityEngine;

/// <summary>Shows the wrapped cake in the player's hand while carrying it to the pot.</summary>
public class BanhCakeHandVisual : MonoBehaviour
{
    private Transform hand;
    private GameObject holder;
    private GameObject model;

    public static void ShowOnPlayer(GameObject cake)
    {
        var player = FindFirstObjectByType<PlayerSeating>();
        if (player == null || cake == null) return;
        var visual = player.GetComponent<BanhCakeHandVisual>();
        if (visual == null) visual = player.gameObject.AddComponent<BanhCakeHandVisual>();
        visual.Show(cake);
    }

    public static void ClearOnPlayer()
    {
        var player = FindFirstObjectByType<PlayerSeating>();
        if (player != null) player.GetComponent<BanhCakeHandVisual>()?.Clear();
    }

    private void Awake()
    {
        var animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    private void Show(GameObject cake)
    {
        Clear();
        holder = new GameObject("BanhChung_TrenTay");
        model = Instantiate(cake, holder.transform, false);
        model.name = "BanhChung_TrenTay";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        foreach (var collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var interaction in model.GetComponentsInChildren<Interactable>(true))
            interaction.enabled = false;
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (size > 0.001f) model.transform.localScale *= 0.24f / size;
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            model.transform.localPosition -= holder.transform.InverseTransformPoint(bounds.center);
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (holder == null) return;
        Transform anchor = hand != null ? hand : transform;
        holder.transform.SetPositionAndRotation(
            anchor.position + anchor.rotation * new Vector3(0f, 0.025f, 0.12f),
            anchor.rotation * Quaternion.Euler(0f, 40f, 0f));
    }

    public void Clear()
    {
        if (holder != null) Destroy(holder);
        holder = null;
        model = null;
    }

    private void OnDestroy() => Clear();
}
