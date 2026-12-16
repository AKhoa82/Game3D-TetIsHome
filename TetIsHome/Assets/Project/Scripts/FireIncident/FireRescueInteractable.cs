
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FireRescueInteractable : Interactable
{
    public override KeyCode InteractionKey => KeyCode.E;
    [SerializeField]
    private FireIncidentController incident;
    [SerializeField] private string residentId;

    public override string GetPrompt()
    {
        var resident = incident != null ? incident.FindResident(residentId) : null;
        return resident != null ? "Cứu " + resident.displayName : "Cứu người dân";
    }

    private void Start()
    {
        if (incident == null)
        {
            enabled = false;
            return;
        }

        incident.StateChanged += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        enabled = incident != null &&
                  (incident.HasResidentGroup ? incident.CanRescueResident(residentId) : incident.CanRescueNPC);
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null)
            return;

        if (incident != null)
        {
            if (incident.HasResidentGroup) incident.TryBeginResidentRescue(residentId);
            else incident.TryBeginRescue();
        }
    }

    private void OnDestroy()
    {
        if (incident != null)
        {
            incident.StateChanged -= Refresh;
        }
    }
}
