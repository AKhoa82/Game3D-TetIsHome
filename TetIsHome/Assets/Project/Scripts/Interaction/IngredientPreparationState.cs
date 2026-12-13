using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Raw items live in inventory; prepared portions live in the four kitchen sources.</summary>
public static class IngredientPreparationState
{
    private const string SaveKey = "banh_ingredient_preparation";
    private const int SoakSeconds = 10;

    [Serializable]
    private class Data
    {
        public int version = 1;
        public int[] prepared = new int[4];
        public int[] pending = new int[4];
        public int[] stage = new int[4];
        public long[] readyTicks = new long[4];
    }

    private static readonly string[] Ids = { "dong_leaf", "gao_nep", "dau_xanh", "thit_ba_chi" };
    private static Data data;
    public static event Action OnChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntime() => data = null;

    public static void ResetForNewGame()
    {
        data = new Data();
        OnChanged?.Invoke();
    }

    private static Data Current
    {
        get
        {
            if (data != null) return data;
            if (!SaveSystem.TryLoad(SaveKey, out Data saved) || saved.version != 1 ||
                saved.prepared == null || saved.pending == null || saved.stage == null ||
                saved.readyTicks == null || saved.prepared.Length != 4 ||
                saved.pending.Length != 4 || saved.stage.Length != 4 || saved.readyTicks.Length != 4)
                saved = new Data();
            data = saved;
            return data;
        }
    }

    private static int Index(string id) => Array.IndexOf(Ids, id);
    private static Data Copy()
    {
        var current = Current;
        return new Data
        {
            prepared = (int[])current.prepared.Clone(),
            pending = (int[])current.pending.Clone(),
            stage = (int[])current.stage.Clone(),
            readyTicks = (long[])current.readyTicks.Clone()
        };
    }

    public static int Prepared(string id)
    {
        int index = Index(id);
        return index < 0 ? 0 : Mathf.Max(0, Current.prepared[index]);
    }

    public static int Pending(string id)
    {
        int index = Index(id);
        return index < 0 ? 0 : Mathf.Max(0, Current.pending[index]);
    }

    public static int Stage(string id)
    {
        int index = Index(id);
        return index < 0 ? 0 : Current.stage[index];
    }

    public static int SecondsUntilReady(string id)
    {
        int index = Index(id);
        if (index < 0 || Current.stage[index] == 0) return 0;
        long ticks = Current.readyTicks[index] - DateTime.UtcNow.Ticks;
        return ticks <= 0 ? 0 : Mathf.CeilToInt((float)(ticks / (double)TimeSpan.TicksPerSecond));
    }

    public static bool Begin(string id, int amount)
    {
        int index = Index(id);
        if (index < 0 || amount < 1 || Current.stage[index] != 0 ||
            !InventoryManager.Instance.Has(id, amount)) return false;

        var next = Copy();
        next.pending[index] = amount;
        next.stage[index] = 1;
        next.readyTicks[index] = id == "gao_nep" || id == "dau_xanh"
            ? DateTime.UtcNow.AddSeconds(SoakSeconds).Ticks : 0;
        bool success = InventoryManager.Instance.ExchangeAndPersist(
            new List<ItemReward> { new ItemReward { itemId = id, amount = amount } },
            new List<ItemReward>(),
            inventory => SaveSystem.SaveBatch(
                SaveFileWrite.Create(InventoryManager.SaveKey, inventory),
                SaveFileWrite.Create(SaveKey, next)),
            () => data = next);
        if (success) OnChanged?.Invoke();
        return success;
    }

    public static bool Advance(string id)
    {
        int index = Index(id);
        if (index < 0 || Current.stage[index] == 0 ||
            Current.pending[index] <= 0 || SecondsUntilReady(id) > 0) return false;
        var next = Copy();
        if (next.prepared[index] > int.MaxValue - next.pending[index]) return false;
        next.prepared[index] += next.pending[index];
        next.pending[index] = 0;
        next.stage[index] = 0;
        next.readyTicks[index] = 0;
        if (!SaveSystem.Save(SaveKey, next)) return false;
        data = next;
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Taking a portion is provisional until the workstation saves it.</summary>
    public static bool TryTake(string id)
    {
        int index = Index(id);
        if (index < 0 || Current.prepared[index] <= 0) return false;
        Current.prepared[index]--;
        OnChanged?.Invoke();
        return true;
    }

    public static void ReturnUnplaced(string id)
    {
        int index = Index(id);
        if (index < 0) return;
        Current.prepared[index]++;
        OnChanged?.Invoke();
    }

    public static SaveFileWrite CreateStockWrite() => SaveFileWrite.Create(SaveKey, Current);

    public static int PreparedTotal()
    {
        int total = 0;
        foreach (int count in Current.prepared) total += Mathf.Max(0, count);
        return total;
    }

    // Prepared portions travel with the ingredient set. Pending sink work and raw inventory stay.
    public static bool SaveRolledMatBatch(bool discardPrepared, params SaveFileWrite[] related)
    {
        if (!discardPrepared) return SaveSystem.SaveBatch(related);
        var next = Copy();
        Array.Clear(next.prepared, 0, next.prepared.Length);
        var writes = new SaveFileWrite[related.Length + 1];
        Array.Copy(related, writes, related.Length);
        writes[related.Length] = SaveFileWrite.Create(SaveKey, next);
        if (!SaveSystem.SaveBatch(writes)) return false;
        data = next;
        OnChanged?.Invoke();
        return true;
    }
}
