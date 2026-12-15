using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 15:30: bao "Cho sap tan" (cho Tet dong luc 16:00, DayNightManager.MarketCloseMinutes).
/// Chi bao khi con viec phai lam o cho, hoac nguoi choi dang o trong cho. Moi ngay mot lan.
/// </summary>
public partial class DayNightHUD
{
    private const float MarketWarningLead = 30f;
    private const string MarketSceneName = "MapCho";

    // Muc tieu chi lam duoc o cho (theo targetId trong Resources/Quests)
    private static readonly HashSet<string> MarketTargets = new HashSet<string>
    {
        "cho_tet", "nguoi_ban_hoa", "buy_peach_branch",   // Cho hoa
        "ong_do", "xin_chu",                              // Net chu cuoi nam
        "mua_nguyen_lieu",                                // Noi banh: mua gao, dau, thit
        "dua_hau",                                        // Qua dua cho bac Sau
        "bo_nhang",                                       // Nen nhang cuoi nam
        "qua_quyt", "nguoi_ban_trai_cay",                 // Gio quyt bi do
        "giai_cuu_gian_hang",                             // Giup nguoi ban o cho
    };

    private float lastMarketMinutes = -1f;
    private int lastMarketDay = -1;
    private int marketWarnedDay = -1;

    private void UpdateMarketClosing()
    {
        if (!inGameplayScene || clock.CurrentPhase != DayNightManager.Phase.Day)
        {
            lastMarketMinutes = -1f;
            return;
        }

        float now = clock.Minutes;
        int day = clock.Day;
        float warnAt = DayNightManager.MarketCloseMinutes - MarketWarningLead;
        // Chi khi dong ho chay qua 15:30 (khong bao khi nap file / menu debug nhay gio qua moc)
        bool crossed = day == lastMarketDay && lastMarketMinutes >= 0f &&
                       lastMarketMinutes < warnAt && now >= warnAt && now - lastMarketMinutes < 10f;
        lastMarketMinutes = now;
        lastMarketDay = day;

        if (!crossed || marketWarnedDay == day)
            return;
        marketWarnedDay = day;

        var left = MarketQuestsLeft();
        bool inMarket = SceneManager.GetActiveScene().name == MarketSceneName;
        if (left.Count == 0 && !inMarket)
            return;

        string tail = left.Count > 0
            ? "<color=#FFB08A>Còn ở chợ: " + string.Join(", ", left.Take(3)) + (left.Count > 3 ? "…" : "") + "</color>"
            : "<color=#9BE58A>Việc ở chợ đã xong</color>";
        ShowNotice("<b>Chợ sắp tan, 16:00 người bán về nhà</b>\n<size=18>" + tail + "</size>");
        ActionSfx.Play(ActionSound.DuskWarning);
    }

    /// <summary>Ten cac nhiem vu dang lam con muc tieu o cho chua xong.</summary>
    private static List<string> MarketQuestsLeft()
    {
        var result = new List<string>();
        foreach (var q in QuestManager.Instance.GetQuests(QuestState.Active))
        {
            if (q?.Quest?.objectives == null)
                continue;
            for (int i = 0; i < q.Quest.objectives.Count; i++)
            {
                var objective = q.Quest.objectives[i];
                if (objective != null && MarketTargets.Contains(objective.targetId) && !q.IsObjectiveDone(i))
                {
                    result.Add(q.Quest.Title);
                    break;
                }
            }
        }
        return result;
    }
}
