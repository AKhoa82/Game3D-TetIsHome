using System;
using UnityEngine;

public partial class QuestManager
{
    public const string FlowerQuestId = "cho_hoa";
    public const string FlowerPurchaseTarget = "buy_peach_branch";
    public const string StandardPeachItemId = "canh_dao"; // Preserve the old item ID and all existing stacks.
    public const string PremiumPeachItemId = "canh_dao_dep";

    internal static bool IsFlowerProduct(ShopData shop, ItemData item) =>
        shop != null && shop.shopId == "flower_shop" && item != null &&
        (item.id == StandardPeachItemId || item.id == PremiumPeachItemId);

    /// <summary>Prepared inside ShopManager; never completes in response to inventory ownership.</summary>
    internal FlowerPurchaseCompletion PrepareFlowerPurchase(ShopData shop, ItemData item)
    {
        if (!IsFlowerProduct(shop, item)) return null;
        var quest = Get(FlowerQuestId);
        if (quest == null || quest.State != QuestState.Active || quest.ObjectiveCount == 0) return null;
        int index = quest.ObjectiveCount - 1;
        var objective = quest.Quest.objectives[index];
        if (objective.type != ObjectiveType.Custom || objective.targetId != FlowerPurchaseTarget ||
            !quest.IsObjectiveOpen(index)) return null;
        for (int i = 0; i < index; i++)
            if (!quest.IsObjectiveDone(i)) return null;

        int reward = item.id == PremiumPeachItemId ? 10 : 5;
        var snapshot = CreateSaveData();
        var saved = snapshot.quests.Find(q => q.id == FlowerQuestId);
        saved.progress[index] = objective.amount;
        saved.currentIndex = quest.ObjectiveCount;
        saved.state = QuestState.Completed;
        if (snapshot.trackedId == FlowerQuestId)
            snapshot.trackedId = snapshot.quests.Find(q => q.id != FlowerQuestId && q.state == QuestState.Active)?.id;
        var trust = VillageTrustManager.Instance;
        trust.HookQuests();
        var trustSnapshot = trust.CreateQuestRewardSaveData(quest.Quest, reward);
        return new FlowerPurchaseCompletion(this, quest, index, reward, snapshot, trust, trustSnapshot);
    }

    internal sealed class FlowerPurchaseCompletion
    {
        readonly QuestManager owner;
        readonly QuestProgress quest;
        readonly int index;
        readonly VillageTrustManager trust;
        readonly VillageTrustSaveData trustSnapshot;
        bool applied;
        bool published;
        internal int TrustReward { get; }
        internal SaveFileWrite[] Writes { get; }

        internal FlowerPurchaseCompletion(QuestManager owner, QuestProgress quest, int index, int reward,
            QuestSaveData snapshot, VillageTrustManager trust, VillageTrustSaveData trustSnapshot)
        {
            this.owner = owner; this.quest = quest; this.index = index; this.trust = trust;
            this.trustSnapshot = trustSnapshot;
            TrustReward = reward;
            Writes = new[] { SaveFileWrite.Create(SaveKey, snapshot), SaveFileWrite.Create(VillageTrustManager.SaveKey, trustSnapshot) };
        }

        internal void ApplyCommitted()
        {
            if (applied) return;
            applied = true;
            quest.progress[index] = quest.Quest.objectives[index].amount;
            quest.CurrentIndex = quest.ObjectiveCount;
            quest.State = QuestState.Completed;
            quest.RewardsCommitted = true; // Do not also award QuestData.trustReward via OnQuestCompleted.
            trust.ApplyCommittedQuestReward(quest.Quest, trustSnapshot);
        }

        internal void Publish()
        {
            if (!applied || published) return;
            published = true;
            owner.FinishCompletion(quest);
        }
    }
}
