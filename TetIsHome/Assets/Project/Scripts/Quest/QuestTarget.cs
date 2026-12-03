using UnityEngine;

/// <summary>
/// Danh dau mot NPC / vat / Enemy la muc tieu nhiem vu.
/// - Cung GameObject co SimpleInteractable: tu bao khi Player bam [E].
/// - Cung GameObject co EnemyHealth: tu bao Defeat khi Enemy chet.
/// - Truong hop khac (cua, bep, mini-game...): goi Report() tu UnityEvent hoac code.
/// </summary>
public class QuestTarget : MonoBehaviour
{
    [Tooltip("Trung voi targetId trong QuestObjective, vd: ba, ong_do, tre_em, cay_loc")]
    [SerializeField] private string targetId = "ba";
    [Tooltip("Loai hanh dong bao khi Player tuong tac")]
    [SerializeField] private ObjectiveType interactType = ObjectiveType.Talk;
    [Tooltip("Chi tinh mot lan cho vat nay, vd: 3 em nho cung id tre_em, moi em chi tinh 1 lan")]
    [SerializeField] private bool reportOnce;

    private EnemyHealth enemyHealth;
    private bool reported;

    public string TargetId => targetId;

    private void OnEnable()
    {
        SimpleInteractable.AnyInteracted += HandleInteracted;

        enemyHealth = GetComponent<EnemyHealth>();
        if (enemyHealth != null)
            enemyHealth.Died += HandleDied;
    }

    private void OnDisable()
    {
        SimpleInteractable.AnyInteracted -= HandleInteracted;

        if (enemyHealth != null)
            enemyHealth.Died -= HandleDied;
    }

    private void HandleInteracted(SimpleInteractable source)
    {
        if (source != null && source.gameObject == gameObject)
            Report();
    }

    private void HandleDied()
    {
        QuestManager.Instance.Report(ObjectiveType.Defeat, targetId);
    }

    /// <summary>Bao hanh dong tuong tac (loai interactType) voi muc tieu nay.</summary>
    public void Report()
    {
        if (reportOnce && reported)
            return;

        // reportOnce: chi danh dau da tinh khi thuc su co quest nhan tien do
        bool counted = QuestManager.Instance.Report(interactType, targetId);
        reported = reported || counted;
    }
}
