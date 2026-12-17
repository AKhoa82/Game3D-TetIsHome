using UnityEngine;

/// <summary>One cross-legged seat on the open woven mat.</summary>
public class WovenMatSeat : Interactable
{
    [SerializeField] private Transform seatAnchor;
    private PlayerSeating occupant;

    public float SurfaceY => GetComponent<Collider>().bounds.max.y;
    public bool IsOccupied => occupant != null;
    public bool IsOccupiedBy(PlayerSeating seating) => seating != null && occupant == seating;

    public override KeyCode InteractionKey => IngredientSetPickup.CanPlaceOnMat ||
        BanhChungWorkstation.IsHoldingCake ? KeyCode.F : KeyCode.G;

    public override string GetPrompt()
    {
        if (IngredientSetPickup.CanPlaceOnMat)
            return "Bày nguyên liệu cạnh chiếu";
        if (BanhChungWorkstation.IsHoldingCake)
            return "Đặt bánh lại chiếu";
        return occupant != null ? "Đứng dậy" : "Ngồi khoanh chân";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null)
            return;

        if (BanhChungWorkstation.IsHoldingCake)
        {
            BanhChungWorkstation.TryReturnCake();
            return;
        }
        if (IngredientSetPickup.CanPlaceOnMat)
        {
            IngredientSetPickup.PlaceOnMat(transform);
            return;
        }

        var seating = player.GetComponent<PlayerSeating>();
        if (seating == null)
            return;

        if (occupant == seating)
        {
            seating.Stand();
            return;
        }

        if (occupant == null && seating.TrySit(this, seatAnchor))
            occupant = seating;
    }

    public void NotifyStoodUp(PlayerSeating seating)
    {
        if (occupant == seating)
            occupant = null;
    }

    private void OnDisable()
    {
        if (occupant != null)
            occupant.Stand();
    }
}
