using System;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Man thu du lieu chu viet tay cho model ong do cham chu.
/// Viet lan luot Phuc -> Loc -> An -> Binh -> Hieu -> Phuc..., moi lan Enter luu 1 anh 64x64 (da qua CalligraphyPreprocess).
/// Editor: luu vao <repo>/tools/calligraphy/data/real/{nhan}/ (de train.py doc). Ban build: persistentDataPath.
/// Mo bang menu Tools > TetIsHome > Calligraphy > Thu du lieu chu viet (luc Play).
/// </summary>
public static class CalligraphyDataCollector
{
    private static int labelIndex;
    private static int savedThisSession;

    public static string DataFolder
    {
        get
        {
#if UNITY_EDITOR
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "tools", "calligraphy", "data", "real"));
#else
            return Path.Combine(Application.persistentDataPath, "calligraphy_data", "real");
#endif
        }
    }

    public static void Start()
    {
        labelIndex = 0;
        savedThisSession = 0;
        CalligraphyPad.Open(Title(), Subtitle(), "Lưu mẫu (Enter)", Save,
            () => Debug.Log("[Calligraphy] Thu du lieu xong: " + savedThisSession + " mau moi -> " + DataFolder));
    }

    private static bool Save(float[] input)
    {
        string key = CalligraphyLabels.Keys[labelIndex];
        string folder = Path.Combine(DataFolder, key);
        Directory.CreateDirectory(folder);
        var tex = CalligraphyPreprocess.ToTexture(input);
        string file = Path.Combine(folder, key + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
        File.WriteAllBytes(file, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
        savedThisSession++;

        labelIndex = (labelIndex + 1) % CalligraphyLabels.Count;
        CalligraphyPad.SetText(Title(), Subtitle(), "Đã lưu " + savedThisSession + " mẫu trong lần này.");
        return false; // giu bang mo de viet tiep
    }

    private static string Title() => "Viết chữ: " + CalligraphyLabels.Words[labelIndex];

    private static string Subtitle()
    {
        var counts = CalligraphyLabels.Keys.Select((k, i) => CalligraphyLabels.Words[i] + " " + Count(k));
        return "Đã có: " + string.Join("  ·  ", counts) + "   (viết tự nhiên, mỗi lần một kiểu)";
    }

    private static int Count(string key)
    {
        string folder = Path.Combine(DataFolder, key);
        return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.png").Length : 0;
    }
}
