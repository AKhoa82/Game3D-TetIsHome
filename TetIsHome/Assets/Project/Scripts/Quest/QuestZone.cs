using UnityEngine;

/// <summary>
/// Vung dich cho muc tieu Reach ("Di den cho Tet"). Bao moi lan Player buoc vao vung.
/// </summary>
public class QuestZone : GuideZone
{
    [Tooltip("Trung voi targetId cua muc tieu Reach, vd: cho_tet, cay_da")]
    [SerializeField] private string zoneId = "cho_tet";

    private bool wasInside;

    public string ZoneId => zoneId;

    private void Update()
    {
        bool inside = PlayerInside();

        if (inside && !wasInside)
            QuestManager.Instance.Report(ObjectiveType.Reach, zoneId);

        wasInside = inside;
    }

    protected override Color GizmoColor => new Color(0.35f, 0.85f, 1f, 0.2f);
}
