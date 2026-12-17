using System;
using UnityEngine;

/// <summary>
/// Hai muc tieu chi duong cua quest "Noi banh cua ba" (noi_banh):
///   mua_nguyen_lieu (x/30):    gao nep, dau xanh, thit ba chi - moi loai 10 phan (mua o cho Tet).
///   so_che_nguyen_lieu (x/40): 4 loai (them la dong) da so che xong o bon rua trong bep.
///
/// Dem moi phan du dang o dau: trong tui, dang ngam, da so che, dang cam tren tay, da dat len chiếu cho cai banh
/// dang goi, hay da goi thanh banh (2 phan moi loai / banh). Tien do chi tang, khong tut
/// (chuot pha banh thi muc tieu "Goi 5 banh" tu giam, nguoi choi biet phai mua them).
///
/// Chi DOC trang thai cua he thong goi banh (IngredientPreparationState, BanhIngredientCarry,
/// file luu "banh_chung_workstation"), khong sua code / file luu cua no.
/// </summary>
public static class BanhChungPrepTracker
{
    public const string QuestId = "noi_banh";
    public const string BuyTarget = "mua_nguyen_lieu";
    public const string PrepTarget = "so_che_nguyen_lieu";
    private const string WorkstationSaveKey = "banh_chung_workstation";

    /// <summary>Phai mua o cho (la dong hai / nhat duoc mien phi).</summary>
    public static readonly string[] BoughtIds = { "gao_nep", "dau_xanh", "thit_ba_chi" };
    /// <summary>Phai so che o bon rua.</summary>
    public static readonly string[] PreparedIds = { "dong_leaf", "gao_nep", "dau_xanh", "thit_ba_chi" };

    [Serializable]
    private class WorkstationStep { public int step; }

    private static bool syncing;
    private static QuestManager hookedQuests;
    private static InventoryManager hookedInventory;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        syncing = false;
        hookedQuests = null;
        hookedInventory = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        IngredientPreparationState.OnChanged -= Sync;
        IngredientPreparationState.OnChanged += Sync;
        Hook();
        Sync();
    }

    private static void Hook()
    {
        var quests = QuestManager.Instance;
        if (hookedQuests != quests)
        {
            if (hookedQuests != null) hookedQuests.OnChanged -= Sync;
            hookedQuests = quests;
            hookedQuests.OnChanged += Sync;
        }

        var inventory = InventoryManager.Instance;
        if (hookedInventory != inventory)
        {
            if (hookedInventory != null) hookedInventory.OnChanged -= Sync;
            hookedInventory = inventory;
            hookedInventory.OnChanged += Sync;
        }
    }

    /// <summary>So phan moi cai banh can cua mot loai.</summary>
    public static int PerCake(string itemId)
    {
        switch (itemId)
        {
            case "dong_leaf": return BanhChungRecipe.LeavesPerCake;
            case "gao_nep": return BanhChungRecipe.RicePerCake;
            case "dau_xanh": return BanhChungRecipe.BeansPerCake;
            case "thit_ba_chi": return BanhChungRecipe.PorkPerCake;
            default: return 0;
        }
    }

    public static int Needed(string itemId) => PerCake(itemId) * BanhChungRecipe.CakesForQuest;

    /// <summary>Only raw leaves beyond those still needed for five cakes can be sold.</summary>
    public static int SellableDongLeaves()
    {
        var inventory = InventoryManager.Instance;
        if (inventory == null) return 0;

        int raw = inventory.Count("dong_leaf");
        var quest = QuestManager.Instance.Get(QuestId);
        if (quest != null && (quest.State == QuestState.Completed || quest.State == QuestState.Failed))
            return raw;

        int wrapped = 0;
        if (quest != null)
            for (int i = 0; i < quest.ObjectiveCount; i++)
                if (quest.Quest.objectives[i].targetId == BanhChungRecipe.WrappedEvent)
                    wrapped = quest.GetProgress(i);

        int alreadyAvailable = IngredientPreparationState.Pending("dong_leaf") +
            IngredientPreparationState.Prepared("dong_leaf") +
            (BanhIngredientCarry.ItemId == "dong_leaf" ? 1 : 0) +
            Used("dong_leaf", wrapped, CurrentStep());
        int reserve = Mathf.Max(0, Needed("dong_leaf") - alreadyAvailable);
        return Mathf.Max(0, raw - reserve);
    }

    /// <summary>So phan da dung: banh da goi + lop da dat len chiếu cho cai banh dang goi.</summary>
    private static int Used(string itemId, int wrappedCakes, int currentStep)
    {
        int used = wrappedCakes * PerCake(itemId);
        for (int i = 0; i < currentStep && i < BanhChungRecipe.StepItems.Length; i++)
            if (BanhChungRecipe.StepItems[i] == itemId)
                used++;
        return used;
    }

    /// <summary>Chi cho EditMode test: thay buoc goi dang lam, khong doc file luu that cua nguoi choi.</summary>
    public static Func<int> StepOverrideForTests;

    private static int CurrentStep()
    {
        if (StepOverrideForTests != null)
            return StepOverrideForTests();
        return SaveSystem.TryLoad(WorkstationSaveKey, out WorkstationStep saved) && saved != null
            ? Mathf.Clamp(saved.step, 0, BanhChungRecipe.StepItems.Length)
            : 0;
    }

    /// <summary>Tien do tinh tu trang thai hien tai (chua tinh "chi tang").</summary>
    public static void Measure(QuestProgress quest, out int bought, out int prepared)
    {
        int wrapped = 0;
        for (int i = 0; i < quest.ObjectiveCount; i++)
            if (quest.Quest.objectives[i].targetId == BanhChungRecipe.WrappedEvent)
                wrapped = quest.GetProgress(i);

        int step = CurrentStep();
        string carried = BanhIngredientCarry.ItemId;
        var inventory = InventoryManager.Instance;

        prepared = 0;
        foreach (var id in PreparedIds)
        {
            int ready = IngredientPreparationState.Prepared(id) + (carried == id ? 1 : 0) + Used(id, wrapped, step);
            prepared += Mathf.Min(Needed(id), ready);
        }

        bought = 0;
        foreach (var id in BoughtIds)
        {
            int owned = inventory.Count(id) + IngredientPreparationState.Pending(id) +
                        IngredientPreparationState.Prepared(id) + (carried == id ? 1 : 0) + Used(id, wrapped, step);
            bought += Mathf.Min(Needed(id), owned);
        }
    }

    /// <summary>Cap nhat hai muc tieu (goi khi tui do / bon rua / quest thay doi; public cho test).</summary>
    public static void Sync()
    {
        if (syncing)
            return;

        var quests = QuestManager.Instance;
        var quest = quests.Get(QuestId);
        if (quest == null || quest.State != QuestState.Active)
            return;

        syncing = true;
        try
        {
            Measure(quest, out int bought, out int prepared);
            Raise(quests, quest, BuyTarget, bought);
            if (quest.State == QuestState.Active)
                Raise(quests, quest, PrepTarget, prepared);
        }
        finally
        {
            syncing = false;
        }
    }

    private static void Raise(QuestManager quests, QuestProgress quest, string target, int value)
    {
        for (int i = 0; i < quest.ObjectiveCount; i++)
        {
            if (quest.Quest.objectives[i].targetId != target)
                continue;
            if (value > quest.GetProgress(i))
                quests.SetCustomObjectiveProgress(QuestId, target, value);
            return;
        }
    }

    /// <summary>Buoc ba dang cho: 0 = can mua, 1 = can so che, 2 = trai chiếu va goi.</summary>
    public static int Stage()
    {
        var quest = QuestManager.Instance.Get(QuestId);
        if (quest == null)
            return 2;
        for (int i = 0; i < quest.ObjectiveCount; i++)
        {
            string target = quest.Quest.objectives[i].targetId;
            if (target == BuyTarget && !quest.IsObjectiveDone(i)) return 0;
        }
        for (int i = 0; i < quest.ObjectiveCount; i++)
        {
            string target = quest.Quest.objectives[i].targetId;
            if (target == PrepTarget && !quest.IsObjectiveDone(i)) return 1;
        }
        return 2;
    }
}
