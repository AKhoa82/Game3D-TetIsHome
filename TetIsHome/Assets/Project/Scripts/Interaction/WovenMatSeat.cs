using UnityEngine;

/// <summary>One cross-legged seat on the open woven mat.</summary>
public class WovenMatSeat : Interactable
{
    [SerializeField] private Transform seatAnchor;
    private PlayerSeating occupant;

    public float SurfaceY => GetComponent<Collider>().bounds.max.y;

    public override KeyCode InteractionKey => KeyCode.G;

    public override string GetPrompt()
    {
        return occupant != null ? "Đứng dậy" : "Ngồi khoanh chân";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null)
            return;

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
