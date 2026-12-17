using UnityEngine;

/// <summary>A wrapped cake can be picked up from either an open or a stored mat.</summary>
public class BanhCakePickup : Interactable
{
    private int cakeId;

    public void Initialize(int id) => cakeId = id;

    public override string GetPrompt() => "Cầm bánh chưng sang nồi";

    public override void Interact(GameObject player)
    {
        if (BanhChungWorkstation.TryTakeCake(cakeId, player, gameObject))
            Destroy(gameObject);
        else
            InventoryUI.Instance?.ShowToast(null, "Hãy đặt vật đang cầm xuống trước khi lấy bánh");
    }
}
