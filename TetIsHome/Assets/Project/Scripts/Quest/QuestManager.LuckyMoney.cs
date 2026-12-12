using System.Collections.Generic;
using UnityEngine;

public enum LuckyMoneyGiftResult
{
    Success, QuestInactive, AlreadyReceived, MissingEnvelope, SaveFailed, InvalidRecipient
}

public partial class QuestManager
{
    public const string LuckyMoneyQuestId = "li_xi";
    public const string LuckyMoneyItemId = "lucky_money";
    private bool givingLuckyMoney;

    public static bool IsLuckyMoneyRecipient(string npcId) =>
        npcId == "be_na" || npcId == "be_bi" || npcId == "be_ti";

    private int LuckyMoneyObjective(QuestProgress quest, string npcId)
    {
        if (quest == null || !IsLuckyMoneyRecipient(npcId)) return -1;
        for (int i = 0; i < quest.ObjectiveCount; i++)
            if (quest.Quest.objectives[i].type == ObjectiveType.Custom &&
                quest.Quest.objectives[i].targetId == "li_xi:" + npcId)
                return i;
        return -1;
    }

    public bool HasReceivedLuckyMoney(string npcId)
    {
        var quest = Get(LuckyMoneyQuestId);
        int index = LuckyMoneyObjective(quest, npcId);
        return index >= 0 && quest.IsObjectiveDone(index);
    }

    /// <summary>Inventory, recipient progress and the final trust reward share one durable journal.</summary>
    public LuckyMoneyGiftResult TryGiveLuckyMoney(string npcId) => TryGiveLuckyMoney(npcId, SaveSystem.SaveBatch);

    // Persistence is injectable for isolated EditMode tests without touching the player's saves.
    internal LuckyMoneyGiftResult TryGiveLuckyMoney(string npcId, System.Func<SaveFileWrite[], bool> persist)
    {
        if (!IsLuckyMoneyRecipient(npcId)) return LuckyMoneyGiftResult.InvalidRecipient;
        var quest = Get(LuckyMoneyQuestId);
        if (quest == null) return LuckyMoneyGiftResult.QuestInactive;
        int index = LuckyMoneyObjective(quest, npcId);
        if (index < 0) return LuckyMoneyGiftResult.InvalidRecipient;
        if (quest.IsObjectiveDone(index)) return LuckyMoneyGiftResult.AlreadyReceived;
        if (quest.State != QuestState.Active) return LuckyMoneyGiftResult.QuestInactive;
        if (givingLuckyMoney) return LuckyMoneyGiftResult.SaveFailed;
        if (!InventoryManager.Instance.Has(LuckyMoneyItemId, 1)) return LuckyMoneyGiftResult.MissingEnvelope;

        var snapshot = CreateSaveData();
        var saved = snapshot.quests.Find(q => q.id == LuckyMoneyQuestId);
        saved.progress[index] = 1;
        bool complete = true;
        for (int i = 0; i < quest.ObjectiveCount; i++)
            complete &= saved.progress[i] >= quest.Quest.objectives[i].amount;
        VillageTrustManager trust = complete ? VillageTrustManager.Instance : null;
        VillageTrustSaveData trustData = null;
        if (complete)
        {
            trust.HookQuests();
            trustData = trust.CreateQuestRewardSaveData(quest.Quest);
            saved.state = QuestState.Completed;
            if (snapshot.trackedId == LuckyMoneyQuestId)
                snapshot.trackedId = snapshot.quests.Find(q => q.id != LuckyMoneyQuestId && q.state == QuestState.Active)?.id;
        }

        givingLuckyMoney = true;
        try
        {
            bool accepted = InventoryManager.Instance.ExchangeAndPersist(
                new List<ItemReward> { new ItemReward { itemId = LuckyMoneyItemId, amount = 1 } },
                new List<ItemReward>(), inventory =>
                {
                    var writes = new List<SaveFileWrite>
                    {
                        SaveFileWrite.Create(InventoryManager.SaveKey, inventory),
                        SaveFileWrite.Create(SaveKey, snapshot)
                    };
                    if (complete) writes.Add(SaveFileWrite.Create(VillageTrustManager.SaveKey, trustData));
                    return persist(writes.ToArray());
                }, () =>
                {
                    quest.progress[index] = 1;
                    if (complete)
                    {
                        quest.State = QuestState.Completed;
                        quest.RewardsCommitted = true;
                        trust.ApplyCommittedQuestReward(quest.Quest, trustData);
                    }
                });
            if (!accepted) return LuckyMoneyGiftResult.SaveFailed;
            if (complete) FinishCompletion(quest);
            else
            {
                OnQuestUpdated?.Invoke(quest);
                OnChanged?.Invoke();
            }
            return LuckyMoneyGiftResult.Success;
        }
        finally { givingLuckyMoney = false; }
    }
}
