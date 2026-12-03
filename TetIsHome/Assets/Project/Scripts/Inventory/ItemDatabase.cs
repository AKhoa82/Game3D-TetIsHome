using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tra cuu ItemData theo id. Tu nap moi ItemData trong Resources/Items.
/// Neu id chua co ItemData thi tao tam mot ItemData (ten = fallbackName) de game khong loi.
/// </summary>
public static class ItemDatabase
{
    public const string ResourcesFolder = "Items";

    private static Dictionary<string, ItemData> items;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        items = null;
    }

    public static IEnumerable<ItemData> All
    {
        get
        {
            EnsureLoaded();
            return items.Values;
        }
    }

    public static ItemData Get(string id, string fallbackName = null)
    {
        if (string.IsNullOrEmpty(id))
            return null;

        EnsureLoaded();

        if (items.TryGetValue(id, out var item) && item != null)
            return item;

        Debug.LogWarning("Chua co ItemData cho id '" + id + "'. Tao tam trong Resources/" + ResourcesFolder + ".");

        item = ScriptableObject.CreateInstance<ItemData>();
        item.name = id;
        item.id = id;
        item.displayName = string.IsNullOrEmpty(fallbackName) ? id : fallbackName;
        item.description = "";
        items[id] = item;
        return item;
    }

    private static void EnsureLoaded()
    {
        if (items != null)
            return;

        items = new Dictionary<string, ItemData>();

        foreach (var item in Resources.LoadAll<ItemData>(ResourcesFolder))
        {
            if (item == null || string.IsNullOrEmpty(item.id))
                continue;

            if (items.ContainsKey(item.id))
            {
                Debug.LogWarning("Trung id vat pham '" + item.id + "': " + item.name);
                continue;
            }

            items.Add(item.id, item);
        }
    }
}
