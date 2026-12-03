using System.Collections.Generic;
using UnityEngine;

/// <summary>Tra cuu QuestData theo id. Tu nap moi QuestData trong Resources/Quests.</summary>
public static class QuestDatabase
{
    public const string ResourcesFolder = "Quests";

    private static Dictionary<string, QuestData> quests;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        quests = null;
    }

    public static IEnumerable<QuestData> All
    {
        get
        {
            EnsureLoaded();
            return quests.Values;
        }
    }

    public static QuestData Get(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;

        EnsureLoaded();

        if (quests.TryGetValue(id, out var quest) && quest != null)
            return quest;

        Debug.LogWarning("Khong tim thay QuestData id '" + id + "' trong Resources/" + ResourcesFolder + ".");
        return null;
    }

    /// <summary>Dang ky quest tao bang code (dung cho test).</summary>
    public static void Register(QuestData quest)
    {
        if (quest == null || string.IsNullOrEmpty(quest.id))
            return;

        EnsureLoaded();
        quests[quest.id] = quest;
    }

    private static void EnsureLoaded()
    {
        if (quests != null)
            return;

        quests = new Dictionary<string, QuestData>();

        foreach (var quest in Resources.LoadAll<QuestData>(ResourcesFolder))
        {
            if (quest == null || string.IsNullOrEmpty(quest.id))
                continue;

            if (quests.ContainsKey(quest.id))
            {
                Debug.LogWarning("Trung id nhiem vu '" + quest.id + "': " + quest.name);
                continue;
            }

            quests.Add(quest.id, quest);
        }
    }
}
