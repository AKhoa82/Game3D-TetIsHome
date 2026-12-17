using System;
using System.Collections.Generic;

/// <summary>
/// Nhiem vu phu (QuestData.optional): thoai cua NPC viet trong code, khong sua Scene / prefab NPC.
///
/// - Qua dua cho bac Sau (28 Tet): anh ban dua hau dua qua dua bac dat -> mang ve cong nha ba cho bac Sau.
/// - Nen nhang cuoi nam (29 Tet): co ban nhang dua bo nhang ba dat -> mang ve cho ba.
/// - Gio quyt bi do (29 Tet): nhat 5 qua quyt roi quanh sap trai cay (FallenFruitSpawner) -> tra cho chi ban trai cay.
///
/// NPCController.PickDialogue hoi bang nay:
///   Pick(npcId, true)  = thoai can noi ngay (dua do / nhan do), dung truoc thoai rieng cua NPC.
///   Pick(npcId, false) = loi nhac, chi dung khi NPC khong co thoai nhiem vu chinh nao dang lam.
/// </summary>
public static class SideQuests
{
    public const string DuaHauQuest = "dua_hau_bac_sau";
    public const string DuaHauItem = "dua_hau";
    public const string NhangQuest = "nhang_cho_ba";
    public const string NhangItem = "bo_nhang";
    public const string TraiCayQuest = "nhat_trai_cay";
    public const string TraiCayItem = "qua_quyt";
    public const int TraiCayCount = 5;
    public const string TraiCayReward = "mam_ngu_qua";

    private class Entry
    {
        public string npcId;
        public bool urgent;
        public Func<bool> when;
        public NpcDialogue dialogue;
    }

    private static List<Entry> table;

    private static bool Active(string questId) => QuestManager.Instance.IsActive(questId);
    private static int Owned(string itemId) => InventoryManager.Instance.Count(itemId);

    private static NpcDialogue Say(string speaker, params string[] lines)
    {
        var dialogue = new NpcDialogue();
        foreach (var text in lines)
            dialogue.lines.Add(new GuideLine(speaker, text, 4f));
        return dialogue;
    }

    private static NpcDialogue Give(NpcDialogue dialogue, string itemId, int amount = 1)
    {
        dialogue.giveItems.Add(new ItemReward { itemId = itemId, amount = amount });
        return dialogue;
    }

    /// <summary>Hau to cua viec luc dua / nhan do (NpcHelpOffers chon cau giup theo "npcId|viec").</summary>
    public const string Tra = ":tra";

    private static void Add(string npcId, bool urgent, string task, Func<bool> when, NpcDialogue dialogue)
    {
        // Danh dau dang noi ve viec nao: NpcHelpOffers dung de chon cau giup hop hoan canh
        dialogue.questId = task;
        dialogue.condition = NpcQuestCondition.Active;
        table.Add(new Entry { npcId = npcId, urgent = urgent, when = when, dialogue = dialogue });
    }

    private static void Build()
    {
        table = new List<Entry>();

        // ---- Qua dua cho bac Sau (28 Tet)
        const string anh = "Anh bán dưa hấu";
        const string bac = "Bác Sáu hàng xóm";
        Add("nguoi_ban_dua_hau", true, DuaHauQuest + Tra, () => Active(DuaHauQuest) && Owned(DuaHauItem) == 0,
            Give(Say(anh,
                "À, quả dưa bác Sáu đặt từ hôm qua đây rồi. Bác trả tiền rồi, em cứ cầm về.",
                "Quả này ruột đỏ au, bổ ra đúng ý bác luôn. Cầm hai tay kẻo rơi nhé!"), DuaHauItem));
        Add("bac_hang_xom", true, DuaHauQuest + Tra, () => Active(DuaHauQuest) && Owned(DuaHauItem) > 0,
            Say(bac,
                "Ôi, quả dưa to thế! Cảm ơn cháu nhé, bác đi chợ không nổi nữa rồi.",
                "Tết mà thiếu quả dưa đỏ trên bàn thờ thì cứ thấy vắng vắng.",
                "Bác gửi cháu ít tiền tiêu Tết, cầm lấy, đừng ngại!"));
        Add("bac_hang_xom", false, DuaHauQuest, () => Active(DuaHauQuest),
            Say(bac,
                "Cháu ra chợ thì ghé sạp anh bán dưa hấu giúp bác nhé.",
                "Bác đặt sẵn một quả rồi, cháu chỉ việc mang về thôi."));

        // ---- Nen nhang cuoi nam (29 Tet)
        const string coNhang = "Cô bán nhang";
        const string ba = "Bà";
        Add("nguoi_ban_nhang", true, NhangQuest + Tra, () => Active(NhangQuest) && Owned(NhangItem) == 0,
            Give(Say(coNhang,
                "Cháu nhà bà phải không? Bà dặn cô gói sẵn bó nhang trầm này rồi.",
                "Nhang thơm lắm, thắp lên là ông bà tổ tiên biết đường về ăn Tết."), NhangItem));
        Add("ba", true, NhangQuest + Tra, () => Active(NhangQuest) && Owned(NhangItem) > 0,
            Say(ba,
                "Nhang trầm thơm quá. Con ngoan lắm.",
                "Chiều ba mươi bà cháu mình thắp nén nhang, mời ông với bố mẹ con về ăn Tết.",
                "Bà cho con ít tiền, ra chợ thích gì thì mua nhé."));
        Add("ba", false, NhangQuest, () => Active(NhangQuest),
            Say(ba,
                "Con ra chợ, ghé sạp cô bán nhang lấy giúp bà bó nhang nhé.",
                "Bà dặn cô ấy gói sẵn rồi, con chỉ việc mang về thôi."));

        // ---- Gio quyt bi do (29 Tet)
        const string chi = "Chị bán trái cây";
        Add("nguoi_ban_trai_cay", true, TraiCayQuest, () => Active(TraiCayQuest) && Owned(TraiCayItem) < TraiCayCount,
            Say(chi,
                "Ối chết, chị lỡ tay làm đổ cả giỏ quýt, lăn khắp quanh sạp rồi!",
                "Em nhặt giúp chị " + TraiCayCount + " quả với, chị còn đang bận bán hàng."));
        Add("nguoi_ban_trai_cay", true, TraiCayQuest + Tra, () => Active(TraiCayQuest) && Owned(TraiCayItem) >= TraiCayCount,
            Say(chi,
                "Đủ cả rồi! Quả nào cũng còn nguyên, may quá.",
                "Chị tặng em mâm ngũ quả này, mang về bày bàn thờ cho đẹp nhé. Thêm ít tiền nữa, cảm ơn em!"));
    }

    private static NpcDialogue banhBuyHint;
    private static NpcDialogue banhPrepHint;
    private static NpcDialogue banhCookHint;

    /// <summary>
    /// Thay bo thoai viec chinh cua NPC bang loi dan dung buoc dang lam (null = giu nguyen).
    /// Hien co: ba noi ve noi banh -> dan ra cho mua nguyen lieu, roi dan so che o bon rua;
    /// mua + so che xong thi ba noi cau cu trong prefab (trai chiếu, goi banh).
    /// </summary>
    public static NpcDialogue Override(string npcId, NpcDialogue match)
    {
        if (npcId != "ba" || match == null || match.questId != BanhChungPrepTracker.QuestId ||
            match.condition != NpcQuestCondition.Active)
            return null;

        const string ba = "Bà";
        switch (BanhChungPrepTracker.Stage())
        {
            case 0:
                return banhBuyHint ??= Tag(Say(ba,
                    "Năm nay bà cháu mình gói năm cái bánh. Con ra chợ Tết mua giúp bà mười phần gạo nếp, mười phần đậu xanh với mười miếng thịt ba chỉ nhé.",
                    "Lá dong chỉ hái được ở rừng ngoài ngoại ô, chợ không bán. Nhớ tìm thêm lạt tre để buộc bánh.",
                    "Mua về thì vào bếp, ra bồn rửa ngâm gạo, ngâm đậu, rửa lá với thịt cho sạch đã."));
            case 1:
                return banhPrepHint ??= Tag(Say(ba,
                    "Đồ mua về rồi thì vào bếp, ra bồn rửa mà sơ chế con ạ.",
                    "Gạo với đậu phải ngâm cho mềm rồi mới vớt ra. Lá dong rửa xong thì lau khô, thịt rửa sạch rồi ướp.",
                    "Sơ chế đủ cả rồi thì trải chiếu ngoài sân, mang nguyên liệu ra đấy bà cháu mình gói."));
            default:
                return banhCookHint ??= Tag(Say(ba,
                    "Con gói đủ năm cái bánh rồi cầm từng cái đặt vào nồi ngoài sân nhé.",
                    "Đủ bánh thì nhóm lửa, luộc mười hai giờ. Bánh chín con nhớ quay lại vớt đủ cả năm cái."));
        }
    }

    private static NpcDialogue Tag(NpcDialogue dialogue)
    {
        // Van la luc ba noi ve noi banh: cau giup theo viec "ba|noi_banh" (NpcHelpOffers)
        dialogue.questId = BanhChungPrepTracker.QuestId;
        dialogue.condition = NpcQuestCondition.Active;
        return dialogue;
    }

    /// <summary>Thoai nhiem vu phu cua NPC luc nay (null = khong co).</summary>
    public static NpcDialogue Pick(string npcId, bool urgent)
    {
        if (string.IsNullOrEmpty(npcId))
            return null;
        if (table == null)
            Build();

        foreach (var entry in table)
        {
            if (entry.urgent == urgent && entry.npcId == npcId && entry.when())
                return entry.dialogue;
        }

        return null;
    }
}
