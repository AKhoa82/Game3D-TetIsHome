using UnityEngine;

public class RolledMatPickup : Interactable
{
    private void Start()
    {
        if (WovenMatQuestState.Current != WovenMatQuestState.Stage.InKitchen)
            gameObject.SetActive(false);
    }

    public override string GetPrompt()
    {
        return QuestManager.Instance.IsActive(WovenMatQuestState.QuestId)
            ? "Nhặt chiếu cuộn" : "Chưa mở nhiệm vụ Nồi bánh của bà";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || WovenMatQuestState.Current != WovenMatQuestState.Stage.InKitchen)
            return;

        if (!QuestManager.Instance.IsActive(WovenMatQuestState.QuestId))
        {
            if (InventoryUI.Instance != null)
                InventoryUI.Instance.ShowToast(null,
                    "Hoàn thành nhiệm vụ <color=#FFD86B>Đường về nhà</color> trước khi lấy chiếu");
            return;
        }

        if (InventoryManager.Instance.Add(WovenMatQuestState.ItemId, 1, "Chiếu cuộn") != 1)
            return;

        WovenMatQuestState.Set(WovenMatQuestState.Stage.InInventory);
        QuestManager.Instance.Report(ObjectiveType.Custom, WovenMatQuestState.PickedEvent);
        gameObject.SetActive(false);
    }
}
