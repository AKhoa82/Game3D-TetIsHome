using System.Collections.Generic;

public enum QuestState
{
    NotStarted,
    Active,
    Completed,
    Failed
}

/// <summary>Tien do cua mot nhiem vu dang lam / da lam.</summary>
public class QuestProgress
{
    public QuestData Quest { get; }
    public QuestState State { get; internal set; }

    /// <summary>Muc tieu dang lam (chi co y nghia khi quest.sequential).</summary>
    public int CurrentIndex { get; internal set; }

    internal readonly int[] progress;
    internal readonly HashSet<string> completedTargets = new HashSet<string>();
    // The turn-in transaction already includes Village Trust; its event must not award it again.
    internal bool RewardsCommitted { get; set; }

    public QuestProgress(QuestData quest)
    {
        Quest = quest;
        State = QuestState.Active;
        progress = new int[quest.objectives.Count];
    }

    public int ObjectiveCount => progress.Length;

    public int GetProgress(int index) => progress[index];

    public bool IsObjectiveDone(int index) => progress[index] >= Quest.objectives[index].amount;

    /// <summary>Quest lan luot: chi hien muc tieu da xong va muc tieu dang lam.</summary>
    public bool IsObjectiveVisible(int index) => PrerequisitesDone(index) && (!Quest.sequential || index <= CurrentIndex);

    /// <summary>Muc tieu dang nhan tien do (quest lan luot: chi muc tieu hien tai).</summary>
    public bool IsObjectiveOpen(int index) => PrerequisitesDone(index) &&
        (Quest.sequential ? index == CurrentIndex : !IsObjectiveDone(index));

    private bool PrerequisitesDone(int index)
    {
        if (!Quest.requiresTurnIn || index != ObjectiveCount - 1)
            return true;
        for (int i = 0; i < index; i++)
            if (!IsObjectiveDone(i)) return false;
        return true;
    }

    public bool AllObjectivesDone
    {
        get
        {
            for (int i = 0; i < progress.Length; i++)
            {
                if (!IsObjectiveDone(i))
                    return false;
            }

            return true;
        }
    }
}
