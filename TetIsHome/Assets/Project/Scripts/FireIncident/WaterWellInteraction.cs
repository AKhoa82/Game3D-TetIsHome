using UnityEngine;

[DisallowMultipleComponent]
public sealed class WaterWellInteraction : Interactable
{
    [SerializeField] FireIncidentController incident;
    public override string GetPrompt() => "Lấy nước";
    void Start()
    {
        if (incident == null) { enabled = false; return; }
        incident.StateChanged += Refresh;
        Refresh();
    }
    void Refresh() => enabled = incident != null && incident.IsIncidentActive && !incident.HasWater && !incident.IsPouring;
    void OnDestroy() { if (incident != null) incident.StateChanged -= Refresh; }
    public override void Interact(GameObject player)
    {
        if (isActiveAndEnabled && player != null)
            player.GetComponent<PlayerWaterBucket>()?.TryCollectWater(incident, this);
    }
}
