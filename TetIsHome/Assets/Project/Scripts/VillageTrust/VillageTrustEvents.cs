using System.Collections.Generic;

/// <summary>
/// Cac nguon Niem Tin theo tab "Kich ban" (2. He thong niem tin cua lang). Moi nguon chi tinh 1 lan.
/// He thong khac (su kien chay khu 12, Final Defense khu 13...) chi can goi ham o day, khong tu cong diem.
///
///   QUEST:  xong +5 / +10 (QuestData.trustReward), viec chinh chua xong luc giao thua -10 (QuestData.trustPenalty)
///           (kich ban ghi -5; tang len -10 ngay 14/12 de Ending phan anh dung so viec da lam).
///           Duong ve nha (tu xong) va nhiem vu phu: 0 Niem Tin, nhiem vu phu chi thuong xu.
///   NPC:    giup NPC +2 (NpcHelpOffers, kich ban ghi +5; giam vi co 10 NPC giup duoc), bo mac 0
///   EVENT:  bao ve cho +10, cuu nha dan +10, dap lua +10
///   FINAL:  cay mai bi pha -20, noi banh bi pha -10, nha dan bi pha -10
/// </summary>
public static class VillageTrustEvents
{
    public const int HelpNpcPoints = 2;
    public const int EventPoints = 10;

    public const int MaiDestroyedPenalty = 20;
    public const int PotDestroyedPenalty = 10;
    public const int HouseDestroyedPenalty = 10;

    /// <summary>
    /// Nhiem vu su kien chua dat trustReward trong file quest: cong diem khi hoan thanh.
    /// (Quest_09_BaoKeCho la su kien bao ke cho - kich ban "Bao ve cho +10".)
    /// </summary>
    public static readonly Dictionary<string, (string key, int amount, string reason)> QuestBonus =
        new Dictionary<string, (string, int, string)>
        {
            { "bao_ke_cho", ("event:bao_ve_cho", EventPoints, "Bảo vệ chợ Tết") },
        };

    private static VillageTrustManager Trust => VillageTrustManager.Instance;

    // ------------------------------------------------------------------ NPC

    public static string HelpKey(string npcId) => "help:" + npcId;

    /// <summary>Giup mot NPC (+HelpNpcPoints, moi NPC 1 lan).</summary>
    public static int HelpNpc(string npcId, string npcName)
    {
        return Trust.AddOnce(HelpKey(npcId), HelpNpcPoints, "Giúp " + (string.IsNullOrEmpty(npcName) ? npcId : npcName));
    }

    // ------------------------------------------------------------------ su kien

    public static int ProtectMarket() => Trust.AddOnce("event:bao_ve_cho", EventPoints, "Bảo vệ chợ Tết");

    /// <summary>Cuu mot nha dan (vd su kien chay khu 12). houseId de moi nha chi tinh 1 lan.</summary>
    public static int SaveHouse(string houseId = "") =>
        Trust.AddOnce("event:cuu_nha:" + houseId, EventPoints, "Cứu nhà dân");

    /// <summary>Dap tat dam chay (khu 12).</summary>
    public static int PutOutFire(string fireId = "") =>
        Trust.AddOnce("event:dap_lua:" + fireId, EventPoints, "Dập lửa");

    // ------------------------------------------------------------------ tran cuoi (Final Defense)

    public static int MaiDestroyed() =>
        Trust.AddOnce("final:cay_mai", -MaiDestroyedPenalty, "Cây mai bị phá");

    public static int PotDestroyed() =>
        Trust.AddOnce("final:noi_banh", -PotDestroyedPenalty, "Nồi bánh bị phá");

    public static int HouseDestroyed(string houseId = "") =>
        Trust.AddOnce("final:nha_dan:" + houseId, -HouseDestroyedPenalty, "Nhà dân bị phá");
}
