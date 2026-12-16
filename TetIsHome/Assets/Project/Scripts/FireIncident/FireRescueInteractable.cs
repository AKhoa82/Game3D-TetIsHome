
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FireRescueInteractable : Interactable
{
    public override KeyCode InteractionKey => KeyCode.E;
    [SerializeField]
    private FireIncidentController incident;

    public override string GetPrompt()
    {
        return "Cứu người dân";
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
                  incident.CanRescueNPC;
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null)
            return;

        if (incident != null)
        {
            incident.TryBeginRescue();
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
