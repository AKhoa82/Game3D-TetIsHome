using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cong cu icon vat pham trong tui do (menu Tools > TetIsHome > Item Icons):
/// - Xuat va gan icon con thieu: chup prefab da biet (bang ExtraSources + prefab Pickup co itemID)
///   roi gan Sprite vao ItemData.icon cua vat pham dang de trong.
/// - Xuat icon tu prefab dang chon: chon prefab trong Project, chup va gan neu biet vat pham.
/// - Liet ke vat pham chua co icon.
/// Chup bang QuestItemIconExporter (cung goc may, anh sang, 512x512) de icon dong deu phong cach.
/// </summary>
public static class ItemIconTools
{
    private const string MenuRoot = "Tools/TetIsHome/Item Icons/";
    private const string ItemsFolder = "Assets/Project/Resources/Items";
    private const string PickupFolder = "Assets/Project/Prefabs/QuestItems";

    /// <summary>
    /// Vat pham khong co prefab Pickup rieng: dung model co san trong project.
    /// Them dong moi khi co model cho vat pham khac (id ItemData -> duong dan prefab).
    /// </summary>
    internal static readonly Dictionary<string, string> ExtraSources = new Dictionary<string, string>
    {
        { "dau_xanh", "Assets/Project/Prefabs/Environment/Basket_MungBeans.prefab" },
        { "thit_ba_chi", "Assets/Project/Prefabs/Environment/PorkBelly_Piece.prefab" },
        { "chieu_cuon", "Assets/Project/Prefabs/Environment/WovenMat_Rolled.prefab" },
    };

    // ------------------------------------------------------------------ menu

    [MenuItem(MenuRoot + "Export && Assign Missing Icons", priority = 0)]
    public static void ExportAndAssignMissing()
    {
        var items = LoadItems();
        var sources = CollectSources();
        int assigned = 0;
        var skipped = new List<string>();

        Directory.CreateDirectory(QuestItemIconExporter.OutputFolder);

        foreach (var item in items.Values)
        {
            if (item.icon != null)
                continue;

            if (!sources.TryGetValue(item.id, out string prefabPath))
            {
                skipped.Add(item.DisplayName + " (" + item.id + ")");
                continue;
            }

            if (ExportAndAssign(item, prefabPath))
                assigned++;
        }

        AssetDatabase.SaveAssets();

        var message = new StringBuilder();
        message.AppendLine("Da gan icon moi cho " + assigned + " vat pham.");
        if (skipped.Count > 0)
        {
            message.AppendLine("Chua co model / anh cho " + skipped.Count + " vat pham:");
            foreach (var name in skipped)
                message.AppendLine("  - " + name);
        }

        Debug.Log(message.ToString());
        EditorUtility.DisplayDialog("Icon vat pham", message.ToString(), "OK");
    }

    [MenuItem(MenuRoot + "Export Icon From Selected Prefab", priority = 1)]
    public static void ExportSelected()
    {
        var items = LoadItems();
        var sources = CollectSources();
        int exported = 0;

        Directory.CreateDirectory(QuestItemIconExporter.OutputFolder);

        foreach (var obj in Selection.GetFiltered<GameObject>(SelectionMode.Assets))
        {
            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab"))
                continue;

            // Prefab da biet thuoc vat pham nao thi gan luon (ke ca khi da co icon: chup lai)
            string itemId = FindItemIdForPrefab(path, sources);
            if (itemId != null && items.TryGetValue(itemId, out ItemData item))
            {
                if (ExportAndAssign(item, path))
                    exported++;
            }
            else if (QuestItemIconExporter.ExportPrefabIcon(obj))
            {
                exported++;
                Debug.Log("Da xuat icon " + obj.name + " (chua biet vat pham nao: keo anh vao o Icon cua ItemData).");
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Da xuat " + exported + " icon tu prefab dang chon.");
    }

    [MenuItem(MenuRoot + "Export Icon From Selected Prefab", true)]
    private static bool ValidateExportSelected()
    {
        foreach (var obj in Selection.GetFiltered<GameObject>(SelectionMode.Assets))
        {
            if (AssetDatabase.GetAssetPath(obj).EndsWith(".prefab"))
                return true;
        }

        return false;
    }

    [MenuItem(MenuRoot + "List Items Without Icon", priority = 2)]
    public static void ListMissing()
    {
        var sources = CollectSources();
        var message = new StringBuilder();
        int missing = 0;

        foreach (var item in LoadItems().Values)
        {
            if (item.icon != null)
                continue;

            missing++;
            message.Append("  - ").Append(item.DisplayName).Append(" (").Append(item.id).Append(")");
            message.AppendLine(sources.ContainsKey(item.id) ? "  -> co model, chay 'Export & Assign Missing Icons'" : "  -> can model / anh");
        }

        string text = missing == 0
            ? "Tat ca vat pham da co icon."
            : missing + " vat pham chua co icon:\n" + message;
        Debug.Log(text);
        EditorUtility.DisplayDialog("Icon vat pham", text, "OK");
    }

    // ------------------------------------------------------------------ xu ly

    /// <summary>Chup prefab thanh Item_&lt;id&gt;.png va gan vao ItemData.icon.</summary>
    private static bool ExportAndAssign(ItemData item, string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("Khong tim thay prefab: " + prefabPath + " (vat pham " + item.id + ")");
            return false;
        }

        string fileName = IconFileName(item.id);
        if (!QuestItemIconExporter.ExportPrefabIcon(prefab, fileName))
            return false;

        string spritePath = QuestItemIconExporter.OutputFolder + "/" + fileName + ".png";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null)
        {
            Debug.LogWarning("Da xuat anh nhung khong nap duoc Sprite: " + spritePath);
            return false;
        }

        Undo.RecordObject(item, "Gan icon vat pham");
        item.icon = sprite;
        EditorUtility.SetDirty(item);
        Debug.Log("Da gan icon " + spritePath + " cho " + item.DisplayName);
        return true;
    }

    internal static string IconFileName(string itemId) => "Item_" + itemId;

    /// <summary>id vat pham -> prefab: ExtraSources + prefab Pickup trong QuestItems (doc itemID).</summary>
    private static Dictionary<string, string> CollectSources()
    {
        var sources = new Dictionary<string, string>(ExtraSources);

        if (!AssetDatabase.IsValidFolder(PickupFolder))
            return sources;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PickupFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string itemId = ReadPickupItemId(path);
            if (!string.IsNullOrEmpty(itemId) && !sources.ContainsKey(itemId))
                sources[itemId] = path;
        }

        return sources;
    }

    private static string FindItemIdForPrefab(string prefabPath, Dictionary<string, string> sources)
    {
        foreach (var pair in sources)
        {
            if (pair.Value == prefabPath)
                return pair.Key;
        }

        return ReadPickupItemId(prefabPath);
    }

    /// <summary>Doc truong itemID (private) cua PickupItem trong prefab.</summary>
    private static string ReadPickupItemId(string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var pickup = prefab != null ? prefab.GetComponentInChildren<PickupItem>(true) : null;
        if (pickup == null)
            return null;

        var property = new SerializedObject(pickup).FindProperty("itemID");
        return property != null ? property.stringValue : null;
    }

    /// <summary>Moi ItemData trong Resources/Items theo id.</summary>
    private static Dictionary<string, ItemData> LoadItems()
    {
        var items = new Dictionary<string, ItemData>();
        foreach (string guid in AssetDatabase.FindAssets("t:ItemData", new[] { ItemsFolder }))
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null && !string.IsNullOrEmpty(item.id) && !items.ContainsKey(item.id))
                items[item.id] = item;
        }

        return items;
    }
}
