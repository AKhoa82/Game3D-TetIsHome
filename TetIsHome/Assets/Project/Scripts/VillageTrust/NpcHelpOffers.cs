using System.Collections.Generic;

/// <summary>
/// "Giup NPC" (+HelpNpcPoints = 2; kich ban Village Trust ghi +5): lua chon phu giup hien o cuoi cau chuyen voi NPC
/// khi bo thoai hien tai KHONG co lua chon nao khac. Chon -> +2 Niem Tin va NPC cam on.
/// Moi NPC chi 1 lan: giup roi thi lua chon khong hien nua (khong cay diem duoc).
/// Them / sua noi dung: chinh bang Offers (key = npcId cua NPCController).
/// </summary>
public static class NpcHelpOffers
{
    private struct Offer
    {
        public string help;   // cau nguoi choi noi khi giup
        public string thanks; // NPC dap lai
        public string bye;    // lua chon khong giup (0 diem)
    }

    private static readonly Dictionary<string, Offer> Offers = new Dictionary<string, Offer>
    {
        // Nha ba (02_House)
        { "ba", new Offer {
            help = "Để cháu bóp vai cho bà nhé.",
            thanks = "Ừ, cháu ngoan quá. Bà đỡ mỏi hẳn rồi đấy.",
            bye = "Bà nghỉ ngơi đi ạ, cháu đi làm tiếp." } },
        { "bac_hang_xom", new Offer {
            help = "Cháu phụ bác khiêng mấy thứ này vào nhé!",
            thanks = "Ơ, cảm ơn cháu! Thanh niên về quê có khác, khỏe ghê.",
            bye = "Cháu chào bác, chúc bác năm mới mạnh khỏe!" } },

        // San dinh (03_ResidentialArea)
        { "be_na", new Offer {
            help = "Để anh chơi đá cầu với em một lát.",
            thanks = "Hay quá! Anh đá giỏi ghê, mai anh chơi tiếp nha!",
            bye = "Em chơi ngoan nhé, anh đi đây." } },
        { "be_bi", new Offer {
            help = "Lại đây anh buộc lại dây giày cho em.",
            thanks = "Em cảm ơn anh! Giờ em chạy không sợ ngã nữa.",
            bye = "Đi chơi cẩn thận nhé em." } },

        // Cho Tet (04_Market)
        { "nguoi_ban_hoa", new Offer {
            help = "Để cháu xếp lại mấy chậu hoa giúp cô.",
            thanks = "Ôi quý hóa quá! Năm nay có cháu, sạp hoa của cô gọn hẳn.",
            bye = "Chúc cô bán đắt hàng ạ!" } },
        { "nguoi_ban_trai_cay", new Offer {
            help = "Chị để em bê giúp sọt cam nhé.",
            thanks = "Cảm ơn em nhé, chúc em năm mới phát tài!",
            bye = "Chúc chị đông khách ạ!" } },
        { "nguoi_ban_hang", new Offer {
            help = "Cháu phụ bác buộc lạt mấy bó lá dong nhé.",
            thanks = "Được thế thì tốt quá, bác đang bận tối mắt tối mũi.",
            bye = "Chúc bác bán đắt hàng ạ!" } },
        { "nguoi_ban_nhang", new Offer {
            help = "Để cháu che bạt giúp cô, kẻo gió làm tắt nhang.",
            thanks = "Cháu chu đáo quá, cô cảm ơn nhé. Năm mới bình an nha cháu.",
            bye = "Chúc cô năm mới an khang ạ!" } },
        { "nguoi_ban_dua_hau", new Offer {
            help = "Để em xếp dưa lên kệ giúp anh.",
            thanks = "Ơ, cảm ơn em! Bổ trúng quả đỏ là cả năm may mắn đấy.",
            bye = "Chúc anh bán hết dưa sớm!" } },
        { "ong_do", new Offer {
            help = "Cháu mài mực giúp ông nhé.",
            thanks = "Ừ, mực có người mài, nét chữ cũng đẹp hơn. Cảm ơn cháu.",
            bye = "Cháu chúc ông mạnh khỏe, viết chữ thật đẹp ạ!" } },
    };

    /// <summary>
    /// Cau giup theo dung viec NPC dang noi (key = "npcId|questId" cua bo thoai dang noi).
    /// Nhiem vu phu (SideQuests): questId = id quest luc nhac, id quest + ":tra" luc dua / nhan do.
    /// Van la cung mot lan giup cua NPC (HelpKey(npcId)), chi doi loi cho hop hoan canh.
    /// </summary>
    private static readonly Dictionary<string, Offer> TaskOffers = new Dictionary<string, Offer>
    {
        // ---- Ba
        { "ba|duoi_chuot", new Offer {
            help = "Bà cứ ngồi nghỉ, để con cầm chổi đuổi hết lũ chuột cho!",
            thanks = "Ừ, con nhanh nhẹn thế thì bà yên tâm. Nhớ cất kỹ đồ ăn kẻo chúng quay lại nhé.",
            bye = "Con đi xem chúng trốn ở đâu đã ạ." } },
        { "ba|don_mai_nha", new Offer {
            help = "Bà để con lau bàn thờ luôn cho, bà đừng trèo cao nhé.",
            thanks = "Ừ, bà già rồi, có con đỡ đần bà nhẹ cả người.",
            bye = "Con đi tìm chổi với khăn ngay đây ạ." } },
        { "ba|noi_banh", new Offer {
            help = "Bà ngồi chỉ con gói thôi, việc nặng để con làm.",
            thanks = "Ngoan quá. Bà chỉ cho, năm sau con tự gói được rồi.",
            bye = "Con đi chuẩn bị đồ ngay ạ." } },
        { "ba|" + SideQuests.NhangQuest, new Offer {
            help = "Để con lau lư hương sạch sẽ trước, rồi mới ra chợ lấy nhang bà nhé.",
            thanks = "Ừ, ông bà về thấy bàn thờ sạch sẽ cũng vui lòng.",
            bye = "Dạ, con ra chợ ngay ạ." } },
        { "ba|" + SideQuests.NhangQuest + ":tra", new Offer {
            help = "Để con thắp nhang cùng bà.",
            thanks = "Ừ, hai bà cháu mình cùng khấn, mời ông về ăn Tết với nhà mình.",
            bye = "Bà cất nhang đi ạ, con đi làm tiếp." } },

        // ---- Bac Sau hang xom
        { "bac_hang_xom|duoi_chuot", new Offer {
            help = "Xong bên nhà bà, cháu sang đuổi chuột giúp nhà bác luôn!",
            thanks = "Thế thì tốt quá! Bác già rồi, cầm chổi chạy không kịp chúng.",
            bye = "Cháu đi đuổi chuột cho bà đã ạ." } },
        { "bac_hang_xom|don_mai_nha", new Offer {
            help = "Bác ơi, để cháu quét luôn khoảng sân trước cổng cho bác.",
            thanks = "Ơ, chu đáo quá! Ngõ sạch thì khách đến chúc Tết cũng vui.",
            bye = "Cháu vào dọn nhà cho bà đây ạ." } },
        { "bac_hang_xom|noi_banh", new Offer {
            help = "Tối nay cháu sang ngồi canh nồi bánh với bác một lúc nhé.",
            thanks = "Hay quá, có người ngồi cùng thì đêm canh bánh ngắn hẳn.",
            bye = "Cháu cảm ơn mẹo của bác ạ." } },
        { "bac_hang_xom|" + SideQuests.DuaHauQuest, new Offer {
            help = "Bác cần mua gì nữa cứ dặn, cháu ra chợ mua giúp luôn.",
            thanks = "Thôi, quả dưa là đủ rồi. Cháu tốt bụng quá.",
            bye = "Cháu đi lấy dưa cho bác ngay ạ." } },
        { "bac_hang_xom|" + SideQuests.DuaHauQuest + ":tra", new Offer {
            help = "Để cháu bê dưa lên bàn thờ giúp bác luôn nhé.",
            thanks = "Ấy, cảm ơn cháu! Mùng Một bổ ra mà đỏ thì cả năm may mắn.",
            bye = "Cháu chúc bác ăn Tết vui ạ!" } },

        // ---- Cho Tet
        { "nguoi_ban_hoa|cho_hoa", new Offer {
            help = "Cô để cháu tưới mấy cành đào kẻo héo nhé.",
            thanks = "Cháu tinh ý quá! Đào có nước thì nụ nở đúng mùng Một.",
            bye = "Cháu cảm ơn cô, cháu mang đào về cho bà ạ." } },
        { "nguoi_ban_nhang|" + SideQuests.NhangQuest + ":tra", new Offer {
            help = "Để cháu xếp lại mấy hộp nhang bị gió thổi đổ giúp cô.",
            thanks = "Cháu chu đáo quá, cô cảm ơn nhé. Năm mới bình an nha cháu.",
            bye = "Cháu cảm ơn cô, cháu mang nhang về cho bà ạ." } },
        { "nguoi_ban_dua_hau|" + SideQuests.DuaHauQuest + ":tra", new Offer {
            help = "Để em xếp mấy quả dưa lăn xuống lên kệ giúp anh rồi hẵng đi.",
            thanks = "Cảm ơn em! Bổ trúng quả đỏ là cả năm may mắn đấy.",
            bye = "Em cảm ơn anh, em mang về cho bác Sáu đây." } },
        { "nguoi_ban_trai_cay|" + SideQuests.TraiCayQuest, new Offer {
            help = "Chị cứ bán hàng đi, để em nhặt hết cho!",
            thanks = "May quá có em! Nhặt đủ rồi mang lại đây chị gửi quà nhé.",
            bye = "Để em xem quả lăn đi đâu đã." } },
        { "nguoi_ban_trai_cay|" + SideQuests.TraiCayQuest + ":tra", new Offer {
            help = "Chị để em xếp lại giỏ quýt cho gọn nhé.",
            thanks = "Cảm ơn em nhé, chúc em năm mới phát tài!",
            bye = "Em chúc chị đông khách ạ!" } },
    };

    public static bool HasOffer(string npcId) => !string.IsNullOrEmpty(npcId) && Offers.ContainsKey(npcId);

    /// <summary>Bo thoai la luc NPC dang giao / nhac / dua nhan do cho mot viec (khong phai noi chuyen phiem).</summary>
    public static bool IsTaskDialogue(NpcDialogue dialogue) =>
        dialogue != null && !string.IsNullOrEmpty(dialogue.questId) &&
        dialogue.condition == NpcQuestCondition.Active;

    /// <summary>
    /// Lua chon giup hop voi bo thoai dang noi:
    /// - noi chuyen phiem (thoai mac dinh / sau khi xong viec): cau giup chung cua NPC;
    /// - dang noi ve mot viec: cau giup rieng cho viec do (TaskOffers), khong co thi khong hoi
    ///   (tranh "bop vai cho ba" giua luc ba nho duoi chuot).
    /// </summary>
    public static List<DialogueChoice> ChoicesFor(string npcId, string npcName, NpcDialogue dialogue)
    {
        if (!IsTaskDialogue(dialogue))
            return ChoicesFor(npcId, npcName);

        if (!HasOffer(npcId) || !TaskOffers.TryGetValue(npcId + "|" + dialogue.questId, out var offer))
            return null;
        return Build(npcId, npcName, offer);
    }

    /// <summary>Lua chon giup NPC (+HelpNpcPoints) va lua chon chao; null neu NPC khong co hoac da giup roi.</summary>
    public static List<DialogueChoice> ChoicesFor(string npcId, string npcName)
    {
        if (!HasOffer(npcId))
            return null;
        return Build(npcId, npcName, Offers[npcId]);
    }

    private static List<DialogueChoice> Build(string npcId, string npcName, Offer offer)
    {
        if (VillageTrustManager.Instance.HasAwarded(VillageTrustEvents.HelpKey(npcId)))
            return null;

        var help = new DialogueChoice(offer.help, VillageTrustEvents.HelpNpcPoints, "",
            new GuideLine(npcName, offer.thanks))
        {
            trustKey = VillageTrustEvents.HelpKey(npcId),
            trustReason = "Giúp " + npcName
        };
        var bye = new DialogueChoice(offer.bye);
        return new List<DialogueChoice> { help, bye };
    }
}
