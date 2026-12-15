using UnityEngine;

[DisallowMultipleComponent]
public sealed class FirePointInteraction : Interactable
{
    [SerializeField] FireIncidentController incident;
    public FireIncidentController Incident => incident;
    public Vector3 ImpactPosition
    {
        get
        {
            var box = GetComponent<Collider>();
            return box != null ? box.bounds.center : transform.position + Vector3.up * .35f;
        }
    }
    public override string GetPrompt() => incident != null && incident.HasWater ? "Tạt nước" : "Cần lấy nước tại giếng";
    public override void Interact(GameObject player)
    {
        if (player == null || incident == null || !incident.IsBurning(gameObject)) return;
        if (!incident.HasWater)
        {
            GuideHUD.Instance.ShowSubtitle(new GuideLine("", "Cần lấy nước tại giếng trước khi dập lửa."));
            return;
        }
        player.GetComponent<PlayerWaterBucket>()?.TrySplash(this);
    }
}
