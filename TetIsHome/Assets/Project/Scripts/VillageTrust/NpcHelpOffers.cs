using System.Collections.Generic;

/// <summary>
/// "Giup NPC +5" (kich ban Village Trust): lua chon phu giup hien o cuoi cau chuyen voi NPC
/// khi bo thoai hien tai KHONG co lua chon nao khac. Chon -> +5 Niem Tin va NPC cam on.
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

    public static bool HasOffer(string npcId) => !string.IsNullOrEmpty(npcId) && Offers.ContainsKey(npcId);

    /// <summary>Lua chon giup NPC (+5) va lua chon chao; null neu NPC khong co hoac da giup roi.</summary>
    public static List<DialogueChoice> ChoicesFor(string npcId, string npcName)
    {
        if (!HasOffer(npcId) || VillageTrustManager.Instance.HasAwarded(VillageTrustEvents.HelpKey(npcId)))
            return null;

        var offer = Offers[npcId];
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
