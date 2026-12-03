
using UnityEngine;
public class PickupItem : Interactable
{
    [Header("Item Settings")]
    [SerializeField] private string itemName = "Chổi";
    [SerializeField] private string itemID = "broom";
    [SerializeField, Min(1)] private int quantity = 1;

    public override string GetPrompt()
    {
        return "Nhặt " + itemName;
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null)
            return;

        int added = InventoryManager.Instance.Add(itemID, quantity, itemName);

        // Tui day: giu vat pham lai trong the gioi (InventoryUI se bao "Tui do da day")
        if (added <= 0)
            return;

        Debug.Log(
            "Đã nhặt: " + itemName +
            " | ID: " + itemID +
            " | Số lượng: " + added
        );

        quantity -= added;
        if (quantity > 0)
            return;

        gameObject.SetActive(false);
    }
}
