using UnityEditor;
using UnityEngine;

/// <summary>
/// Lenh test nhiem vu trong Play mode (khong dung trong ban build).
/// </summary>
public static class QuestDebugMenu
{
    private const string FirstQuestId = "ve_nha_ba";
    private const string FirstQuestMap = "03_ResidentialArea";

    /// <summary>
    /// Mo thang MapCho bam Play thi chua xong "Ve nha ba" nen quest cho (cho_hoa, net_chu) chua nhan.
    /// Lenh nay danh dau xong "Ve nha ba" roi nhan moi quest tu nhan da du dieu kien.
    /// </summary>
    [MenuItem("Tools/TetIsHome/Quest/Test: Skip 've_nha_ba' + Start Available Quests (Play)")]
    public static void SkipFirstQuest()
    {
        var quests = QuestManager.Instance;
        if (!quests.IsCompleted(FirstQuestId))
        {
            if (!quests.IsActive(FirstQuestId))
                quests.StartQuest(FirstQuestId);
            quests.Report(ObjectiveType.Reach, FirstQuestMap); // muc tieu duy nhat: vao khu dan cu
        }
        quests.StartAvailableQuests();

        Debug.Log("[Quest] Test: " + FirstQuestId + " = " + quests.GetState(FirstQuestId) +
                  ", cho_hoa = " + quests.GetState("cho_hoa") + ", net_chu = " + quests.GetState("net_chu"));
    }

    [MenuItem("Tools/TetIsHome/Quest/Test: Skip 've_nha_ba' + Start Available Quests (Play)", true)]
    private static bool CanSkipFirstQuest() => EditorApplication.isPlaying;

    /// <summary>
    /// Nhan ngay quest "Dep loan cho Tet" (bo qua dieu kien xong cho_hoa) de test nhom thanh nien pha phach
    /// trong MapCho: MarketThugEvent thay quest dang lam -> vai giay sau thanh nien vao cho.
    /// </summary>
    [MenuItem("Tools/TetIsHome/Quest/Test: Start 'dep_loan_cho' - Thanh nien pha cho (Play)")]
    public static void StartThugQuest()
    {
        var quests = QuestManager.Instance;
        bool started = quests.StartQuest(MarketThugEvent.QuestId);
        Debug.Log("[Quest] Test: " + MarketThugEvent.QuestId + " = " + quests.GetState(MarketThugEvent.QuestId) +
                  (started ? " (vua nhan)" : " (da nhan / da xong tu truoc)"));
    }

    [MenuItem("Tools/TetIsHome/Quest/Test: Start 'dep_loan_cho' - Thanh nien pha cho (Play)", true)]
    private static bool CanStartThugQuest() => EditorApplication.isPlaying;
}
