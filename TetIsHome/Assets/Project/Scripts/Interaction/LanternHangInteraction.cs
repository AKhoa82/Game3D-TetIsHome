
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class LanternHangInteraction : Interactable
{
    [Header("Quest Settings")]
    [SerializeField] private string questId = "den_long";
    [SerializeField] private string itemId = "lantern";
    [SerializeField] private string eventId = "treo_den_long";

    [Header("References")]
    [SerializeField] private GameObject lanternVisual;

    private BoxCollider interactionCollider;

    public override KeyCode InteractionKey => KeyCode.E;

    private void Awake()
    {
        interactionCollider = GetComponent<BoxCollider>();
        interactionCollider.isTrigger = false;
    }

    private void Start()
    {
        RefreshState();
    }

    private void Update()
    {
        RefreshState();
    }

    public override string GetPrompt()
    {
        if (!InventoryManager.Instance.Has(itemId, 1))
            return "Bạn cần có đèn lồng";

        return "Treo đèn lồng";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || lanternVisual == null)
            return;

        if (!QuestManager.Instance.IsActive(questId))
            return;

        if (!InventoryManager.Instance.Has(itemId, 1))
            return;

        QuestManager.Instance.Report(
            ObjectiveType.Custom, eventId);

        RefreshState();
    }

    private void RefreshState()
    {
        bool completed =
            QuestManager.Instance.IsCompleted(questId);

        bool active =
            QuestManager.Instance.IsActive(questId);

        if (lanternVisual != null &&
            lanternVisual.activeSelf != completed)
        {
            lanternVisual.SetActive(completed);
        }

        interactionCollider.enabled =
            active && !completed && lanternVisual != null;
    }
}
