using System;
using System.Collections.Generic;
using UnityEngine;

public enum HouseCleaningResult { Success, AlreadyCleaned, QuestInactive, MissingTool, SaveFailed, InvalidSpot }

public partial class QuestManager
{
    public const string HouseCleaningQuestId = "don_mai_nha";
    public const string SweepTarget = "house_sweep";
    public const string WipeTarget = "house_wipe";
    static readonly string[] HouseSpots = { "sweep_01", "sweep_02", "sweep_03", "wipe_01", "wipe_02" };
    bool cleaningHouse;

    public static bool IsHouseSpotId(string id) => Array.IndexOf(HouseSpots, id) >= 0;
    public static string HouseSpotTool(string id) => IsHouseSpotId(id) ? (id.StartsWith("sweep_") ? "broom" : "cleaning_cloth") : null;

    public bool IsHouseSpotCleaned(string id)
    {
        if (!IsHouseSpotId(id)) return false;
        var p = Get(HouseCleaningQuestId);
        return p != null && (p.State == QuestState.Completed || p.completedTargets.Contains(id));
    }

    static bool AllHouseSpotsDone(QuestProgress p)
    {
        foreach (string id in HouseSpots) if (!p.completedTargets.Contains(id)) return false;
        return true;
    }

    static int CountHouseSpots(HashSet<string> targets, bool sweep)
    {
        int count = 0;
        foreach (string id in HouseSpots) if (id.StartsWith(sweep ? "sweep_" : "wipe_") && targets.Contains(id)) count++;
        return count;
    }

    static void RestoreHouseCleaningTargets(QuestProgress p, List<string> saved)
    {
        if (saved != null) foreach (string id in saved) if (IsHouseSpotId(id)) p.completedTargets.Add(id);
        // Legacy completed quests remain completed, without charging tools or awarding again.
        if (p.State == QuestState.Completed) p.completedTargets.UnionWith(HouseSpots);
        for (int i = 0; i < p.ObjectiveCount; i++)
        {
            string target = p.Quest.objectives[i].targetId;
            if (target == SweepTarget) p.progress[i] = CountHouseSpots(p.completedTargets, true);
            if (target == WipeTarget) p.progress[i] = CountHouseSpots(p.completedTargets, false);
        }
    }

    public HouseCleaningResult TryCleanHouseSpot(string id) => TryCleanHouseSpot(id, SaveSystem.SaveBatch);

    internal HouseCleaningResult TryCleanHouseSpot(string id, Func<SaveFileWrite[], bool> persist)
    {
        if (!IsHouseSpotId(id)) return HouseCleaningResult.InvalidSpot;
        var p = Get(HouseCleaningQuestId);
        if (IsHouseSpotCleaned(id)) return HouseCleaningResult.AlreadyCleaned;
        if (p == null || p.State != QuestState.Active) return HouseCleaningResult.QuestInactive;
        if (cleaningHouse) return HouseCleaningResult.SaveFailed;
        var inventory = InventoryManager.Instance;
        if (!inventory.Has(HouseSpotTool(id))) return HouseCleaningResult.MissingTool;
        var targets = new HashSet<string>(p.completedTargets) { id };
        var snapshot = CreateSaveData();
        var saved = snapshot.quests.Find(q => q.id == HouseCleaningQuestId);
        saved.completedTargets = new List<string>(targets);
        bool complete = true;
        for (int i = 0; i < p.ObjectiveCount; i++)
        {
            var objective = p.Quest.objectives[i];
            if (objective.type == ObjectiveType.Collect) saved.progress[i] = Mathf.Min(objective.amount, inventory.Count(objective.targetId));
            if (objective.targetId == SweepTarget) saved.progress[i] = CountHouseSpots(targets, true);
            if (objective.targetId == WipeTarget) saved.progress[i] = CountHouseSpots(targets, false);
            complete &= saved.progress[i] >= objective.amount;
        }
        // Refuse an old/misconfigured objective list rather than award after one spot.
        if (p.ObjectiveCount < 5) return HouseCleaningResult.InvalidSpot;
        foreach (string expected in HouseSpots) complete &= targets.Contains(expected);
        VillageTrustManager trust = null;
        VillageTrustSaveData trustData = null;
        GameSession session = null;
        if (complete)
        {
            trust = VillageTrustManager.Instance; trust.HookQuests();
            trustData = trust.CreateQuestRewardSaveData(p.Quest);
            session = GameSession.Instance;
            saved.state = QuestState.Completed;
            if (snapshot.trackedId == HouseCleaningQuestId)
                snapshot.trackedId = snapshot.quests.Find(q => q.id != HouseCleaningQuestId && q.state == QuestState.Active)?.id;
        }
        cleaningHouse = true;
        try
        {
            bool accepted = inventory.ExchangeAndPersist(new List<ItemReward>(),
                complete ? p.Quest.itemRewards : new List<ItemReward>(), bag =>
                {
                    var writes = new List<SaveFileWrite>
                    {
                        SaveFileWrite.Create(InventoryManager.SaveKey, bag), SaveFileWrite.Create(SaveKey, snapshot)
                    };
                    if (complete)
                    {
                        writes.Add(SaveFileWrite.Create(VillageTrustManager.SaveKey, trustData));
                        writes.Add(SaveFileWrite.Create(GameSession.SaveKey, new SessionSaveData
                        {
                            version = 1, health = session.Health <= 0 ? session.MaxHealth : session.Health,
                            stamina = session.Health <= 0 ? session.MaxStamina : session.Stamina,
                            coins = (int)Math.Min(int.MaxValue, (long)session.Coins + p.Quest.coinReward)
                        }));
                    }
                    return persist(writes.ToArray());
                }, () =>
                {
                    p.completedTargets.Add(id);
                    Array.Copy(saved.progress, p.progress, p.ObjectiveCount);
                    if (complete)
                    {
                        p.State = QuestState.Completed; p.RewardsCommitted = true;
                        if (p.Quest.coinReward > 0) session.AddCoins(p.Quest.coinReward);
                        trust.ApplyCommittedQuestReward(p.Quest, trustData);
                    }
                });
            if (!accepted) return HouseCleaningResult.SaveFailed;
            if (complete) FinishCompletion(p);
            else { OnQuestUpdated?.Invoke(p); OnChanged?.Invoke(); }
            return HouseCleaningResult.Success;
        }
        finally { cleaningHouse = false; }
    }
}
