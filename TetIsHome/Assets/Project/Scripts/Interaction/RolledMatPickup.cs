using UnityEngine;

public class RolledMatPickup : Interactable
{
    private void Start()
    {
        WovenMatQuestState.ReturnLegacyInventoryMat();
        if (WovenMatQuestState.Current != WovenMatQuestState.Stage.InKitchen ||
            WovenMatQuestState.IsCarried)
            gameObject.SetActive(false);
    }

    public override string GetPrompt()
    {
        return QuestManager.Instance.IsActive(WovenMatQuestState.QuestId)
            ? "Nhặt chiếu cuộn" : "Chưa mở nhiệm vụ Nồi bánh của bà";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || WovenMatQuestState.Current != WovenMatQuestState.Stage.InKitchen ||
            WovenMatQuestState.IsCarried)
            return;

        if (!QuestManager.Instance.IsActive(WovenMatQuestState.QuestId))
        {
            if (InventoryUI.Instance != null)
                InventoryUI.Instance.ShowToast(null,
                    "Hoàn thành nhiệm vụ <color=#FFD86B>Đường về nhà</color> trước khi lấy chiếu");
            return;
        }

        if (transform.childCount == 0 ||
            !WovenMatQuestState.TryTake(transform.GetChild(0).gameObject))
            return;

        QuestManager.Instance.Report(ObjectiveType.Custom, WovenMatQuestState.PickedEvent);
        gameObject.SetActive(false);
    }

    private void OnDestroy() => WovenMatQuestState.CancelCarry();
}
