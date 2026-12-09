using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Su kien "Dep loan cho Tet" trong MapCho: khi quest dep_loan_cho dang lam, nhom thanh nien pha phach
/// vao cho pha sap hang. Moi dua bi ha guc tinh 1 muc tieu Defeat "thanh_nien" (QuestTarget tren tung dua);
/// du so thi quest xong va Village Trust tang theo trustReward cua quest.
/// Roi map giua chung: lan sau vao chi con so thanh nien chua bi ha guc. Quest xong thi cho yen binh.
/// </summary>
public class MarketThugEvent : MonoBehaviour
{
    public const string QuestId = "dep_loan_cho";
    public const string TargetId = "thanh_nien";

    [Tooltip("Cac thanh nien trong scene (de tat san, su kien tu bat)")]
    [SerializeField] private List<ThanhNienAI> thugs = new List<ThanhNienAI>();
    [Tooltip("Cho sau khi quest bat dau (hoac vao map) roi moi xong vao")]
    [SerializeField, Min(0f)] private float startDelay = 4f;
    [Tooltip("Cach nhau giua tung dua vao cho")]
    [SerializeField, Min(0f)] private float spawnGap = 1.2f;

    [Header("Loi thoai")]
    [SerializeField] private GuideLine startLine = new GuideLine("Người bán hàng",
        "Ối bà con ơi! Bọn thanh niên phá phách lại vào chợ rồi!", 3.5f);
    [SerializeField] private GuideLine doneLine = new GuideLine("Người bán hàng",
        "Cảm ơn cháu! Không có cháu thì chợ Tết tan hoang mất rồi.", 4f);

    private QuestManager subscribed; // giu tham chieu: luc thoat game khong goi Instance (se tao object moi)

    public IReadOnlyList<ThanhNienAI> Thugs => thugs;

    private void Awake()
    {
        foreach (var thug in thugs)
            if (thug != null)
                thug.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        // Cho QuestManager / Player san sang (QuestWorldEvents nhan quest autoStart luc vao map)
        yield return null;
        var quests = QuestManager.Instance;

        while (!quests.IsActive(QuestId))
        {
            if (quests.IsCompleted(QuestId))
                yield break; // da dep xong: cho yen binh
            yield return new WaitForSeconds(0.5f);
        }

        yield return new WaitForSeconds(startDelay);
        if (!quests.IsActive(QuestId))
            yield break;

        int remaining = Remaining(quests);
        if (remaining <= 0)
            yield break;

        subscribed = quests;
        quests.OnQuestCompleted += OnQuestCompleted;
        if (GuideHUD.Instance != null)
            GuideHUD.Instance.ShowSubtitle(startLine);

        int spawned = 0;
        foreach (var thug in thugs)
        {
            if (thug == null || spawned >= remaining)
                continue;
            thug.gameObject.SetActive(true);
            thug.Begin();
            spawned++;
            yield return new WaitForSeconds(spawnGap);
        }
    }

    /// <summary>So thanh nien chua bi ha guc theo tien do quest.</summary>
    private int Remaining(QuestManager quests)
    {
        var progress = quests.Get(QuestId);
        if (progress == null)
            return thugs.Count;
        for (int i = 0; i < progress.ObjectiveCount; i++)
        {
            var objective = progress.Quest.objectives[i];
            if (objective.type == ObjectiveType.Defeat && objective.targetId == TargetId)
                return Mathf.Min(thugs.Count, objective.amount - progress.GetProgress(i));
        }
        return thugs.Count;
    }

    private void OnQuestCompleted(QuestProgress progress)
    {
        if (progress.Quest.id != QuestId)
            return;
        if (GuideHUD.Instance != null)
            GuideHUD.Instance.ShowSubtitle(doneLine);
    }

    private void OnDisable()
    {
        if (subscribed != null)
            subscribed.OnQuestCompleted -= OnQuestCompleted;
        subscribed = null;
    }
}
