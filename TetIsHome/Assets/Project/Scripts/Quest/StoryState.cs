using System;
using System.Collections.Generic;

/// <summary>
/// Cac doan cot truyen da xem / lua chon da chon (gap ba, chuyen cay da, nguoi ban cu, ong do...).
/// Luu file rieng "story"; Choi moi xoa toan bo file luu nen tu ve trang thai dau.
/// Doc thang tu file moi lan hoi (vai chuc byte), khong giu ban sao trong bo nho de khoi lech khi nap / choi moi.
/// </summary>
public static class StoryState
{
    public const string SaveKey = "story";

    [Serializable]
    public class StorySaveData
    {
        public int version = 1;
        public List<string> flags = new List<string>();
    }

    /// <summary>Chi cho EditMode test: dung bo nho thay vi file luu that cua nguoi choi.</summary>
    public static HashSet<string> TestFlags;

    public static bool Has(string flag)
    {
        if (string.IsNullOrEmpty(flag)) return false;
        if (TestFlags != null) return TestFlags.Contains(flag);
        return SaveSystem.TryLoad(SaveKey, out StorySaveData data) && data?.flags != null && data.flags.Contains(flag);
    }

    public static void Set(string flag)
    {
        if (string.IsNullOrEmpty(flag) || Has(flag)) return;
        if (TestFlags != null) { TestFlags.Add(flag); return; }
        if (!SaveSystem.TryLoad(SaveKey, out StorySaveData data) || data == null) data = new StorySaveData();
        data.flags ??= new List<string>();
        data.flags.Add(flag);
        SaveSystem.Save(SaveKey, data);
    }
}
