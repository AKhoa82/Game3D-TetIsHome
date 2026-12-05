using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class InventorySlot
{
    public ItemData item;
    public int count;

    public InventorySlot(ItemData item, int count)
    {
        this.item = item;
        this.count = count;
    }
}

/// <summary>Du lieu tui do ghi ra file (chi luu id + so luong, khong luu ScriptableObject).</summary>
[Serializable]
public class InventorySaveData
{
    public int version = 1;
    public List<SavedItemStack> items = new List<SavedItemStack>();
}

[Serializable]
public class SavedItemStack
{
    public string id;
    public int count;
}

/// <summary>
/// Tui do cua Player, giu xuyen Scene (giong GameSession).
/// Quest, Shop, PickupItem goi qua InventoryManager.Instance.
/// Tu nap tui do da luu khi game chay, tu luu moi khi tui do thay doi va khi thoat game.
/// </summary>
public class InventoryManager : MonoBehaviour
{
    private static InventoryManager instance;

    public static InventoryManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<InventoryManager>();
                if (instance == null)
                {
                    var obj = new GameObject("InventoryManager");
                    if (!Application.isPlaying)
                        obj.hideFlags = HideFlags.HideAndDontSave;
                    instance = obj.AddComponent<InventoryManager>();
                }
            }

            return instance;
        }
    }

    public const string SaveKey = "inventory";

    [SerializeField, Min(1)] private int capacity = 20;
    [Tooltip("Tu luu khi tui do thay doi va khi thoat game")]
    [SerializeField] private bool autoSave = true;

    private bool dirty;
    private float retrySaveAt;

    private readonly List<InventorySlot> slots = new List<InventorySlot>();

    /// <summary>Goi moi khi tui do thay doi.</summary>
    public event Action OnChanged;

    /// <summary>Vat pham vua duoc them (item, so luong thuc te).</summary>
    public event Action<ItemData, int> OnItemAdded;

    /// <summary>Vat pham vua bi bot (item, so luong).</summary>
    public event Action<ItemData, int> OnItemRemoved;

    /// <summary>Khong con cho de them vat pham.</summary>
    public event Action<ItemData> OnInventoryFull;

    public IReadOnlyList<InventorySlot> Slots => slots;
    public int Capacity => capacity;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        if (!Application.isPlaying)
            return;

        DontDestroyOnLoad(gameObject);

        if (autoSave)
        {
            LoadFromDisk();
            OnChanged += MarkDirty;
        }
    }

    private void OnDestroy()
    {
        OnChanged -= MarkDirty;

        if (instance == this)
            instance = null;
    }

    // ------------------------------------------------------------------ luu / nap

    private void MarkDirty()
    {
        dirty = true;
    }

    // Gom moi thay doi trong mot frame thanh mot lan ghi file
    private void LateUpdate()
    {
        if (dirty && Time.unscaledTime >= retrySaveAt)
            SaveToDisk();
    }

    private void OnApplicationQuit()
    {
        if (dirty)
            SaveToDisk();
    }

    public bool SaveToDisk()
    {
        bool saved = SaveSystem.Save(SaveKey, CreateSaveData());
        dirty = !saved;
        if (!saved) retrySaveAt = Time.unscaledTime + 1f;
        return saved;
    }

    /// <summary>Nap tui do tu file. Chua co file thi giu tui trong.</summary>
    public bool LoadFromDisk()
    {
        if (!SaveSystem.TryLoad(SaveKey, out InventorySaveData data))
            return false;

        LoadSaveData(data);
        dirty = false;
        return true;
    }

    /// <summary>Xoa tui do va file luu (dung cho New Game).</summary>
    public void DeleteSave()
    {
        slots.Clear();
        OnChanged?.Invoke();
        SaveSystem.Delete(SaveKey);
        dirty = false; // khong ghi lai file rong vua xoa
    }

    public InventorySaveData CreateSaveData()
    {
        var data = new InventorySaveData();

        foreach (var slot in slots)
            data.items.Add(new SavedItemStack { id = slot.item.id, count = slot.count });

        return data;
    }

    /// <summary>Thay toan bo tui do bang du lieu da luu. Khong bao "Nhan duoc..." cho tung mon.</summary>
    public void LoadSaveData(InventorySaveData data)
    {
        slots.Clear();

        if (data != null && data.items != null)
        {
            foreach (var saved in data.items)
            {
                if (slots.Count >= capacity)
                {
                    Debug.LogWarning("Tui do da luu nhieu hon " + capacity + " o, bo bot phan du.");
                    break;
                }

                if (saved == null || string.IsNullOrEmpty(saved.id) || saved.count <= 0)
                    continue;

                // Id khong con ItemData van giu lai (ten tam = id) de khong mat do cua nguoi choi
                var item = ItemDatabase.Get(saved.id);
                slots.Add(new InventorySlot(item, Mathf.Min(saved.count, Mathf.Max(1, item.maxStack))));
            }
        }

        OnChanged?.Invoke();
    }

    // ------------------------------------------------------------------ them

    public int Add(string id, int amount = 1, string fallbackName = null)
    {
        return Add(ItemDatabase.Get(id, fallbackName), amount);
    }

    /// <summary>Them vat pham, tra ve so luong da them duoc (co the it hon neu tui day).</summary>
    public int Add(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0)
            return 0;

        int added = AddWithoutEvents(item, amount);
        NotifyAdded(item, amount, added);
        return added;
    }

    /// <summary>Publish pickup events only after its inventory/world save is committed.</summary>
    public int AddAndPersist(string id, int amount, string fallbackName,
        Func<InventorySaveData, int, bool> persist)
    {
        var item = ItemDatabase.Get(id, fallbackName);
        if (item == null || amount <= 0 || persist == null) return 0;
        var before = slots.ToArray();
        var counts = Array.ConvertAll(before, slot => slot.count);
        int added;
        bool accepted;
        try
        {
            added = AddWithoutEvents(item, amount);
            accepted = added == 0 || persist(CreateSaveData(), added);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            added = 0;
            accepted = false;
        }
        if (!accepted)
        {
            slots.Clear();
            for (int i = 0; i < before.Length; i++)
            {
                before[i].count = counts[i];
                slots.Add(before[i]);
            }
            return 0;
        }
        // Do not roll back accepted data if a gameplay event handler throws.
        NotifyAdded(item, amount, added);
        return added;
    }

    /// <summary>Exchange all ingredients/rewards, publishing events only after the complete save commits.</summary>
    internal bool ExchangeAndPersist(List<ItemReward> costs, List<ItemReward> rewards,
        Func<InventorySaveData, bool> persist, Action committed)
    {
        var before = slots.ToArray();
        var counts = Array.ConvertAll(before, slot => slot.count);
        bool accepted = false;
        try
        {
            foreach (var cost in costs)
            {
                if (cost.amount <= 0 || !Has(cost.itemId, cost.amount)) return false;
                int remaining = cost.amount;
                for (int i = slots.Count - 1; i >= 0 && remaining > 0; i--)
                {
                    var slot = slots[i];
                    if (slot.item.id != cost.itemId) continue;
                    int take = Mathf.Min(remaining, slot.count);
                    slot.count -= take;
                    remaining -= take;
                    if (slot.count == 0) slots.RemoveAt(i);
                }
            }
            foreach (var reward in rewards)
            {
                if (reward.amount <= 0 ||
                    AddWithoutEvents(ItemDatabase.Get(reward.itemId), reward.amount) != reward.amount)
                {
                    Debug.LogWarning("Không đủ chỗ nhận toàn bộ phần thưởng; giữ nguyên nguyên liệu và nhiệm vụ.");
                    return false;
                }
            }
            accepted = persist(CreateSaveData());
        }
        catch (Exception error)
        {
            Debug.LogException(error);
        }
        finally
        {
            if (!accepted)
            {
                slots.Clear();
                for (int i = 0; i < before.Length; i++)
                {
                    before[i].count = counts[i];
                    slots.Add(before[i]);
                }
            }
        }
        if (!accepted) return false;

        // Mark the quest completed before inventory events can re-enter QuestManager.
        committed();
        foreach (var cost in costs)
            OnItemRemoved?.Invoke(ItemDatabase.Get(cost.itemId), cost.amount);
        foreach (var reward in rewards)
            OnItemAdded?.Invoke(ItemDatabase.Get(reward.itemId), reward.amount);
        OnChanged?.Invoke();
        return true;
    }

    private int AddWithoutEvents(ItemData item, int amount)
    {
        int remaining = amount;
        int maxStack = Mathf.Max(1, item.maxStack);

        // Don vao cac o cung loai con trong truoc
        foreach (var slot in slots)
        {
            if (remaining <= 0)
                break;

            if (slot.item.id != item.id || slot.count >= maxStack)
                continue;

            int put = Mathf.Min(remaining, maxStack - slot.count);
            slot.count += put;
            remaining -= put;
        }

        // Mo o moi
        while (remaining > 0 && slots.Count < capacity)
        {
            int put = Mathf.Min(remaining, maxStack);
            slots.Add(new InventorySlot(item, put));
            remaining -= put;
        }

        return amount - remaining;
    }

    private void NotifyAdded(ItemData item, int amount, int added)
    {
        if (added > 0)
        {
            OnItemAdded?.Invoke(item, added);
            OnChanged?.Invoke();
        }

        if (added < amount)
            OnInventoryFull?.Invoke(item);
    }

    // ------------------------------------------------------------------ kiem tra

    public int Count(string id)
    {
        int total = 0;

        foreach (var slot in slots)
        {
            if (slot.item.id == id)
                total += slot.count;
        }

        return total;
    }

    public bool Has(string id, int amount = 1)
    {
        return Count(id) >= amount;
    }

    public bool CanAdd(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0)
            return false;

        int maxStack = Mathf.Max(1, item.maxStack);
        int space = (capacity - slots.Count) * maxStack;

        foreach (var slot in slots)
        {
            if (slot.item.id == item.id)
                space += Mathf.Max(0, maxStack - slot.count);
        }

        return space >= amount;
    }

    // ------------------------------------------------------------------ bot

    /// <summary>Bot vat pham. Khong du so luong thi khong bot gi va tra ve false.</summary>
    public bool Remove(string id, int amount = 1)
    {
        if (amount <= 0 || !Has(id, amount))
            return false;

        ItemData item = null;
        int remaining = amount;

        // Bot tu o cuoi len de cac o dau giu nguyen vi tri
        for (int i = slots.Count - 1; i >= 0 && remaining > 0; i--)
        {
            var slot = slots[i];
            if (slot.item.id != id)
                continue;

            item = slot.item;
            int take = Mathf.Min(remaining, slot.count);
            slot.count -= take;
            remaining -= take;

            if (slot.count <= 0)
                slots.RemoveAt(i);
        }

        OnItemRemoved?.Invoke(item, amount);
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Dung 1 vat pham tieu hao: hoi mau/the luc qua GameSession roi bot 1.</summary>
    public bool Use(ItemData item)
    {
        if (item == null || !item.CanUse || !Has(item.id))
            return false;

        if (item.healAmount > 0)
            GameSession.Instance.Heal(item.healAmount);
        if (item.staminaAmount > 0)
            GameSession.Instance.RestoreStamina(item.staminaAmount);

        return Remove(item.id, 1);
    }

    /// <summary>Xoa sach tui do (vd: khi New Game).</summary>
    public void Clear()
    {
        if (slots.Count == 0)
            return;

        slots.Clear();
        OnChanged?.Invoke();
    }
}
