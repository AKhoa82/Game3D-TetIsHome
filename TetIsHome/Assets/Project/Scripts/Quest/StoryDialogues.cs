using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Cot truyen theo tab "Kich ban" (cay trung tam doi thanh CAY DA CO THU o san dinh - map 03 chi co cay da):
///   2. Gap ba: "Ve roi do ha con?" + 3 lua chon.            -> co "ba_gap"
///   2. Ba ke chuyen cay da (du an xay dung / cay da gia).    -> co "ba_cay_da"
///   7. Nguoi ban cu (Tung, san dinh, tu 29 Tet): 3 lua chon, roi bo di.  -> "ban_cu_gap" (+ ban_cu_que / _hieu / _sai)
///  16. Dem giao thua gap lai Tung: "Tao chi... khong biet con ai can noi nay." - "Van con."  -> "ban_cu_giao_thua"
///   8. Ong do hoi "Tai sao con chon chu do?" ngay sau khi xin chu.  -> "ong_do_hoi"
///   9. Tre em: be Bi ke chuyen gia dinh, be Ti "Ba con noi nam nay khong co tien mua Tet".
/// Lua chon tan tam +2 Niem Tin, moi doan 1 lan (trustKey "story:*").
/// Thoai viet trong code, khong sua Scene / prefab. NPCController.PickDialogue hoi Pick(npcId) sau nhiem vu phu can dua / nhan do.
/// </summary>
public static class StoryDialogues
{
    public const string FriendId = "ban_cu";
    public const string FriendName = "Tùng";
    public const string FriendQuestId = "ban_cu";
    public const int StoryTrust = 2;

    private static NPCController pendingChain;
    private static bool pendingOngDo;

    // ------------------------------------------------------------------ chon thoai

    /// <summary>Doan cot truyen NPC nay can noi luc nay (null = khong co, NPC noi thoai thuong).</summary>
    public static NpcDialogue Pick(string npcId)
    {
        switch (npcId)
        {
            case "ba":
                if (!StoryState.Has("ba_gap")) return BaMeeting();
                if (!StoryState.Has("ba_cay_da")) return BaBanyan();
                return null;
            case FriendId:
                if (!StoryState.Has("ban_cu_gap")) return FriendFirst();
                if (IsEve() && !StoryState.Has("ban_cu_giao_thua")) return FriendEve();
                return Say(FriendName, "Mày cứ đi đi, tao đứng đây một lát.");
            case "be_bi":
                return LuckyMoneyPending("be_bi")
                    ? Task("li_xi", Say("Bé Bi",
                        "Bố mẹ em đi làm trên thành phố, chiều ba mươi mới về cơ.",
                        "Em đếm từng ngày đấy! Năm nào bố cũng mua cho em một cái đèn ông sao."))
                    : null;
            case "be_ti":
                return LuckyMoneyPending("be_ti")
                    ? Task("li_xi", Say("Bé Tí",
                        "Anh ơi... ba con nói năm nay không có tiền mua Tết.",
                        "Chắc nhà con không gói bánh chưng đâu anh. Con chỉ ra đây xem các bạn chơi thôi."))
                    : null;
            default:
                return null;
        }
    }

    private static bool LuckyMoneyPending(string kid) =>
        QuestManager.Instance.IsActive(QuestManager.LuckyMoneyQuestId) && !QuestManager.Instance.HasReceivedLuckyMoney(kid);

    private static bool IsEve() => DayNightManager.Instance.IsNewYearsEve;

    // ------------------------------------------------------------------ 2. gap ba

    private static NpcDialogue BaMeeting()
    {
        const string ba = "Bà";
        var d = Say(ba, "{ten} về rồi đó hả con? Mấy hôm nay bà cứ ra ngõ ngóng mãi.", "Đường xa có mệt không?");
        d.choices.Add(Choice("Con nhớ quê quá.", "ba_gap", StoryTrust, "story:ba_gap", "Về với bà",
            Line(ba, "Nhớ thì năm nào cũng về với bà nhé. Bà chỉ mong có thế thôi."),
            Line(ba, "Thôi vào nhà đi con. Sắp Tết rồi mà nhà cửa còn bừa bộn quá, con dọn giúp bà nhé.")));
        d.choices.Add(Choice("Năm nay quê mình có gì vui không bà?", "ba_gap", 0, null, null,
            Line(ba, "Vui chứ! Chợ Tết họp từ hôm qua, ông đồ lại ra chợ viết chữ đấy."),
            Line(ba, "Tối ba mươi cả làng ra sân đình, đón giao thừa dưới gốc cây đa."),
            Line(ba, "Nhưng trước hết con dọn giúp bà cái nhà đã nhé.")));
        d.choices.Add(Choice("Con mệt quá, để con nghỉ.", "ba_gap", 0, null, null,
            Line(ba, "Ừ, đi đường xa thì nghỉ một lát cho lại sức rồi hẵng làm."),
            Line(ba, "Đừng ngủ quên đấy, Tết đến nơi rồi. Nghỉ xong thì dọn giúp bà cái nhà.")));
        return d;
    }

    private static NpcDialogue BaBanyan()
    {
        const string ba = "Bà";
        var d = Say(ba, "Con ra sân đình thấy cây đa chưa? Cây ấy có từ thời ông cố con đấy.",
            "Tết này chắc là Tết cuối cùng của cây đa đó.");
        d.choices.Add(Choice("Tại sao ạ?", "ba_cay_da", 0, null, null,
            Line(ba, "Người ta làm dự án, ra Giêng là san sân đình làm khu nhà hàng. Cây đa vướng nên phải chặt."),
            Line(ba, "Làng mình ai cũng tiếc, mà người trẻ đi hết rồi, còn ai đứng ra nói nữa đâu.")));
        d.choices.Add(Choice("Cây đa có chuyện gì hả bà?", "ba_cay_da", 0, null, null,
            Line(ba, "Cây già rồi con ạ, mấy cành to mục cả. Người ta lấy cớ đó, bảo chặt đi để làm dự án."),
            Line(ba, "Bà chỉ mong năm nay cả làng còn được đón giao thừa dưới gốc cây lần cuối.")));
        return d;
    }

    // ------------------------------------------------------------------ 7 + 16. nguoi ban cu

    private static NpcDialogue FriendFirst()
    {
        var d = Say(FriendName,
            "Ơ, {ten}! Mày về thật à? Mấy năm rồi mới thấy mặt.",
            "Tao giờ làm cho công ty dự án. Ra Giêng là khởi công, cây đa này cũng phải chặt.",
            "Mà ở đây còn gì để ở lại đâu? Bạn bè mình đi hết rồi.");
        d.choices.Add(Choice("Quê vẫn là quê.", "ban_cu_que", 0, null, null,
            Line(FriendName, "Quê gì nữa. Mày ở thành phố quen rồi, về dăm hôm thì nói thế thôi."),
            Line(FriendName, "Thôi, tao đi đây.")));
        d.choices.Add(Choice("Tao hiểu cảm giác của mày.", "ban_cu_hieu", StoryTrust, "story:ban_cu", "Thông cảm với Tùng",
            Line(FriendName, "...Ừ. Ở lại thì chẳng có việc, đi thì lại nhớ. Tao cũng chẳng biết nữa."),
            Line(FriendName, "Thôi, tao đi đây. Giao thừa gặp lại.")));
        d.choices.Add(Choice("Mày đang làm sai.", "ban_cu_sai", 0, null, null,
            Line(FriendName, "Sai à? Mày có ở đây đâu mà biết! Một cái cây thì nuôi được ai?"),
            Line(FriendName, "Thôi, tao đi đây.")));
        foreach (var c in d.choices)
        {
            var inner = c.onSelected;
            c.onSelected = () => { inner?.Invoke(); StoryState.Set("ban_cu_gap"); };
        }
        return d;
    }

    private static NpcDialogue FriendEve()
    {
        string opener = StoryState.Has("ban_cu_hieu") ? "Hôm trước mày nói mày hiểu... tao nghĩ mãi."
            : StoryState.Has("ban_cu_sai") ? "Hôm trước tao nóng quá, mày đừng để bụng."
            : "Mày vẫn nghĩ quê vẫn là quê à?";
        var d = Say(FriendName, "Mày cũng ra sân đình à.", opener);
        d.choices.Add(Choice("Kết thúc chuyện này đi.", null, 0, null, null,
            Line(FriendName, "Kết thúc? Hợp đồng ký rồi, tao làm được gì.")));
        d.choices.Add(Choice("Mày có thể dừng lại.", null, 0, null, null,
            Line(FriendName, "...")));
        d.choices.Add(Choice("Tao không muốn mất quê.", null, 0, null, null,
            Line(FriendName, "...Tao cũng thế.")));
        foreach (var c in d.choices)
            c.onSelected = () => { pendingChain = FindNpc(FriendId); };
        return d;
    }

    /// <summary>Doan noi tiep sau lua chon o dem giao thua (mo ngay khi hop thoai truoc dong).</summary>
    private static void PlayFriendEveEnd()
    {
        var lines = new List<GuideLine> { Line(FriendName, "Tao chỉ... không biết còn ai cần nơi này.") };
        var choices = new List<DialogueChoice>
        {
            Choice("Vẫn còn.", "ban_cu_giao_thua", StoryTrust, "story:van_con", "Giữ Tùng ở lại với làng",
                Line(FriendName, "...Ừ."),
                Line(FriendName, "Ra Giêng tao nói chuyện lại với công ty. Còn cây đa thì... còn người."),
                Line(FriendName, "Năm sau tao cũng về."))
        };
        DialogueUI.Play(lines, choices);
    }

    // ------------------------------------------------------------------ 8. ong do hoi lai

    private static void PlayOngDoQuestion()
    {
        const string ong = "Ông đồ";
        var lines = new List<GuideLine> { Line(ong, "Chữ đẹp đấy. Nhưng tại sao con chọn chữ đó?") };
        var choices = new List<DialogueChoice>
        {
            Choice("Vì gia đình.", "ong_do_hoi", StoryTrust, "story:ong_do", "Lời xin chữ thật lòng",
                Line(ong, "Gia đình là gốc. Có gốc thì cây mới vững, người mới yên.")),
            Choice("Vì tiền bạc.", "ong_do_hoi", 0, null, null,
                Line(ong, "Ừ, ai cũng cần. Nhưng con nhớ: tiền làm ra được, người thân thì không.")),
            Choice("Vì muốn bình yên.", "ong_do_hoi", StoryTrust, "story:ong_do", "Lời xin chữ thật lòng",
                Line(ong, "Bình yên là cái phúc lớn nhất. Người trẻ ít ai hiểu sớm như con.")),
            Choice("Vì quê hương.", "ong_do_hoi", StoryTrust, "story:ong_do", "Lời xin chữ thật lòng",
                Line(ong, "Đi đâu cũng nhớ đường về là được. Cây đa sân đình còn đứng đó đợi con.")),
            Choice("Vì cha mẹ.", "ong_do_hoi", StoryTrust, "story:ong_do", "Lời xin chữ thật lòng",
                Line(ong, "Hiếu với cha mẹ thì chữ nào treo trong nhà cũng đẹp.")),
        };
        DialogueUI.Play(lines, choices);
    }

    // ------------------------------------------------------------------ noi tiep hoi thoai

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pendingChain = null;
        pendingOngDo = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        NPCController.AnyTalkFinished -= HandleTalkFinished;
        NPCController.AnyTalkFinished += HandleTalkFinished;
        QuestManager.Instance.OnQuestCompleted -= HandleQuestCompleted;
        QuestManager.Instance.OnQuestCompleted += HandleQuestCompleted;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void HandleQuestCompleted(QuestProgress p)
    {
        if (p?.Quest != null && p.Quest.id == "net_chu" && !StoryState.Has("ong_do_hoi"))
            pendingOngDo = true;
    }

    private static void HandleTalkFinished(NPCController npc, int choice)
    {
        if (npc == null) return;
        if (npc.NpcId == "ong_do" && pendingOngDo)
        {
            pendingOngDo = false;
            PlayOngDoQuestion();
        }
        else if (npc.NpcId == FriendId && pendingChain == npc)
        {
            pendingChain = null;
            PlayFriendEveEnd();
        }
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !Application.isPlaying) return;
        // Tung chi dung o san dinh theo cot truyen (OldFriendPresence nam tren object rieng cua scene)
        if (UnityEngine.Object.FindFirstObjectByType<OldFriendPresence>() == null)
            OldFriendPresence.Attach(FindNpc(FriendId));
    }

    // ------------------------------------------------------------------ tien ich

    private static NPCController FindNpc(string id)
    {
        foreach (var npc in UnityEngine.Object.FindObjectsByType<NPCController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (npc.NpcId == id) return npc;
        return null;
    }

    private static GuideLine Line(string speaker, string text) => new GuideLine(speaker, text, 4f);

    private static NpcDialogue Say(string speaker, params string[] lines)
    {
        var d = new NpcDialogue();
        foreach (var text in lines)
            d.lines.Add(Line(speaker, text));
        // Doan cot truyen: khong chen lua chon "giup NPC" (NpcHelpOffers chi moi khi noi chuyen phiem)
        d.questId = "story";
        d.condition = NpcQuestCondition.Active;
        return d;
    }

    private static NpcDialogue Task(string questId, NpcDialogue d)
    {
        d.questId = questId;
        return d;
    }

    private static DialogueChoice Choice(string text, string flag, int trust, string trustKey, string reason, params GuideLine[] reply)
    {
        var c = new DialogueChoice(text, trust, "", reply) { trustKey = trustKey, trustReason = reason };
        if (!string.IsNullOrEmpty(flag))
            c.onSelected = () => StoryState.Set(flag);
        return c;
    }
}
