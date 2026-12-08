using UnityEngine;

[RequireComponent(typeof(WildDogAI))]
public class DogFeedingInteraction : Interactable
{
    [Header("Food Settings")]
    [SerializeField]
    private string foodItemId = "dog_food";

    private WildDogAI dog;

    public override KeyCode InteractionKey => KeyCode.F;

    private void Awake()
    {
        dog = GetComponent<WildDogAI>();
    }

    public override string GetPrompt()
    {
        if (dog == null)
            return "";

        if (dog.State == WildDogAI.DogState.Calm)
            return "Chó đã bình tĩnh";

        if (!dog.CanBeFed)
            return "Chưa thể cho chó ăn";

        int quantity =
            InventoryManager.Instance.Count(foodItemId);

        if (quantity <= 0)
            return "Không có thức ăn cho chó";

        return $"Cho chó ăn (Còn {quantity})";
    }

    public override void Interact(GameObject player)
    {
        if (dog == null || !dog.CanBeFed)
            return;

        if (!InventoryManager.Instance.Has(foodItemId))
        {
            InventoryUI.Instance?.ShowToast(
                null,
                "Bạn không có thức ăn cho chó!"
            );

            return;
        }

        if (dog.TryFeed(player, foodItemId))
        {
            InventoryUI.Instance?.ShowToast(
                null,
                "Đã cho chó ăn! Chó sẽ không tấn công bạn."
            );
        }
    }
}
