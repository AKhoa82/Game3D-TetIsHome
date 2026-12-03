using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Luu / doc du lieu game duoi dang JSON, moi phan mot file:
///   [persistentDataPath]/Saves/inventory.json, quests.json ...
/// Windows: C:\Users\[ten]\AppData\LocalLow\[Company]\[Product]\Saves
/// Ghi vao file tam roi moi thay file cu, tranh hong file khi tat game giua chung.
/// </summary>
public static class SaveSystem
{
    public const string FolderName = "Saves";

    public static string SaveFolder => Path.Combine(Application.persistentDataPath, FolderName);

    public static string PathFor(string key) => Path.Combine(SaveFolder, key + ".json");

    public static bool Exists(string key) => File.Exists(PathFor(key));

    public static bool Save<T>(string key, T data)
    {
        string path = PathFor(key);
        string temp = path + ".tmp";

        try
        {
            Directory.CreateDirectory(SaveFolder);
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));

            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("Khong luu duoc '" + key + "': " + e.Message);
            return false;
        }
    }

    /// <summary>Doc du lieu. Tra ve false neu chua co file hoac file hong (khi do data = null).</summary>
    public static bool TryLoad<T>(string key, out T data) where T : class
    {
        data = null;
        string path = PathFor(key);

        if (!File.Exists(path))
            return false;

        try
        {
            data = JsonUtility.FromJson<T>(File.ReadAllText(path));
            return data != null;
        }
        catch (Exception e)
        {
            Debug.LogError("File luu '" + key + "' bi hong, bo qua: " + e.Message);
            return false;
        }
    }

    public static void Delete(string key)
    {
        string path = PathFor(key);
        if (File.Exists(path))
            File.Delete(path);
    }

    /// <summary>Xoa toan bo file luu. Muon bat dau van moi thi goi GameProgress.StartNewGame().</summary>
    public static void DeleteAll()
    {
        if (Directory.Exists(SaveFolder))
            Directory.Delete(SaveFolder, true);
    }
}
