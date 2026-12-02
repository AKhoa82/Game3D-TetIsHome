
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

        Debug.Log(
            "Đã nhặt: " + itemName +
            " | ID: " + itemID +
            " | Số lượng: " + quantity
        );

        gameObject.SetActive(false);
    }
}
