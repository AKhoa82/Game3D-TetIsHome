using UnityEngine;

/// <summary>
/// Gan len NPC / vat de giao nhiem vu.
/// - Cung GameObject co SimpleInteractable: nhan nhiem vu khi Player bam [E] noi chuyen.
/// - Hoac bat startOnSceneStart, hoac goi TryGive() tu UnityEvent / Dialogue.
/// </summary>
public class QuestGiver : MonoBehaviour
{
    [SerializeField] private QuestData quest;
    [Tooltip("Chi giao khi quest nay da hoan thanh (de trong = khong can)")]
    [SerializeField] private string requiredQuestId;
    [Tooltip("Giao ngay khi vao Scene, khong can noi chuyen")]
    [SerializeField] private bool startOnSceneStart;

    public QuestData Quest => quest;

    private void OnEnable()
    {
        SimpleInteractable.AnyInteracted += HandleInteracted;
    }

    private void OnDisable()
    {
        SimpleInteractable.AnyInteracted -= HandleInteracted;
    }

    private void Start()
    {
        if (startOnSceneStart)
            TryGive();
    }

    private void HandleInteracted(SimpleInteractable source)
    {
        if (source != null && source.gameObject == gameObject)
            TryGive();
    }

    /// <summary>Co the giao nhiem vu luc nay khong (da du dieu kien va chua nhan).</summary>
    public bool CanGive()
    {
        if (quest == null)
            return false;

        var manager = QuestManager.Instance;
        if (!string.IsNullOrEmpty(requiredQuestId) && !manager.IsCompleted(requiredQuestId))
            return false;

        var state = manager.GetState(quest.id);
        return state == QuestState.NotStarted || state == QuestState.Failed;
    }

    public void TryGive()
    {
        if (CanGive())
            QuestManager.Instance.StartQuest(quest);
    }
}
