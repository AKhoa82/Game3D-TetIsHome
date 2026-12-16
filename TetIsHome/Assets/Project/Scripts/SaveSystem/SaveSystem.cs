using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class SaveFileWrite
{
    public string key;
    public string json;

    public static SaveFileWrite Create<T>(string key, T data)
    {
        return new SaveFileWrite { key = key, json = JsonUtility.ToJson(data, true) };
    }
}

[Serializable]
internal class SaveWriteJournal
{
    public int version = 1;
    public List<SaveFileWrite> files = new List<SaveFileWrite>();
}

/// <summary>
/// Luu / doc du lieu game duoi dang JSON, moi phan mot file:
///   [persistentDataPath]/Saves/inventory.json, quests.json, session.json ...
/// Windows: C:\Users\[ten]\AppData\LocalLow\[Company]\[Product]\Saves
/// Ghi vao file tam roi moi thay file cu, tranh hong file khi tat game giua chung.
/// </summary>
public static class SaveSystem
{
    public const string FolderName = "Saves";
    private const string JournalKey = "_pending_writes";
    private static bool recovering;
    private static float nextRecoveryWarning;

    public static string SaveFolder => TetIsHome.FireEvacuation.FireEvacuationRuntime.IsTrainingSession
        ? TetIsHome.FireEvacuation.FireEvacuationRuntime.TrainingSaveFolder
        : Path.Combine(Application.persistentDataPath, FolderName);

    public static string PathFor(string key) => Path.Combine(SaveFolder, key + ".json");

    public static bool Exists(string key)
    {
        RecoverPendingWrites();
        try { return File.Exists(PathFor(key)) || TryReadJournalValue(key, out _); }
        catch { return File.Exists(PathFor(key)); }
    }

    public static bool Save<T>(string key, T data)
    {
        try
        {
            string json = JsonUtility.ToJson(data, true);
            if (!RecoverPendingWrites()) return UpdatePendingWrite(key, json);
            return WriteJson(key, json);
        }
        catch (Exception error)
        {
            Debug.LogError("Khong ma hoa duoc '" + key + "': " + error.Message);
            return false;
        }
    }

    private static bool UpdatePendingWrite(string key, string json)
    {
        // Keep later inventory/quest/trust/session snapshots durable too if one
        // target file is temporarily locked but the journal is still writable.
        if (!ValidKey(key) || key == JournalKey) return false;
        try
        {
            var journal = ReadJournal();
            var entry = journal.files.Find(file => file.key == key);
            if (entry == null) journal.files.Add(new SaveFileWrite { key = key, json = json });
            else entry.json = json;
            if (!WriteJson(JournalKey, JsonUtility.ToJson(journal, true))) return false;
            RecoverPendingWrites();
            return true;
        }
        catch (Exception error)
        {
            Debug.LogError("Khong cap nhat duoc giao dich save; giu nguyen du lieu cu: " + error.Message);
            return false;
        }
    }

    private static bool WriteJson(string key, string json)
    {
        string path = PathFor(key);
        string temp = path + ".tmp";

        try
        {
            Directory.CreateDirectory(SaveFolder);
            File.WriteAllText(temp, json);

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

    /// <summary>
    /// A durable journal is the commit point for related JSON files. Once it is
    /// written, readers recover/overlay the entire batch even if replacing a file
    /// is interrupted. False means no batch was accepted; callers may roll back.
    /// </summary>
    public static bool SaveBatch(params SaveFileWrite[] files)
    {
        if (files == null || files.Length == 0 || !RecoverPendingWrites()) return false;
        var keys = new HashSet<string>();
        var journal = new SaveWriteJournal();
        foreach (var file in files)
        {
            if (file == null || !ValidKey(file.key) || file.key == JournalKey ||
                string.IsNullOrEmpty(file.json) || !keys.Add(file.key)) return false;
            journal.files.Add(new SaveFileWrite { key = file.key, json = file.json });
        }
        if (!WriteJson(JournalKey, JsonUtility.ToJson(journal, true))) return false;
        // Failure after this point must not roll back the in-memory inventory:
        // the accepted batch remains durable in the journal until recovery.
        RecoverPendingWrites();
        return true;
    }

    private static bool ValidKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        foreach (char character in key)
            if (!char.IsLetterOrDigit(character) && character != '_' && character != '-') return false;
        return true;
    }

    private static SaveWriteJournal ReadJournal()
    {
        var journal = JsonUtility.FromJson<SaveWriteJournal>(File.ReadAllText(PathFor(JournalKey)));
        if (journal == null || journal.version != 1 || journal.files == null || journal.files.Count == 0)
            throw new InvalidDataException("Invalid save transaction journal.");
        var keys = new HashSet<string>();
        foreach (var file in journal.files)
            if (file == null || !ValidKey(file.key) || file.key == JournalKey ||
                string.IsNullOrEmpty(file.json) || !keys.Add(file.key))
                throw new InvalidDataException("Invalid or repeated transaction target.");
        return journal;
    }

    public static bool RecoverPendingWrites()
    {
        if (recovering) return false;
        if (!File.Exists(PathFor(JournalKey))) return true;
        recovering = true;
        try
        {
            var journal = ReadJournal();
            foreach (var file in journal.files)
            {
                string path = PathFor(file.key);
                if (File.Exists(path) && File.ReadAllText(path) == file.json) continue;
                if (!WriteJson(file.key, file.json)) return false;
            }
            File.Delete(PathFor(JournalKey));
            return true;
        }
        catch (Exception error)
        {
            if (Time.realtimeSinceStartup >= nextRecoveryWarning)
            {
                nextRecoveryWarning = Time.realtimeSinceStartup + 5f;
                Debug.LogError("Khong khoi phuc duoc giao dich save; giu nguyen journal: " + error.Message);
            }
            return false;
        }
        finally { recovering = false; }
    }

    private static bool TryReadJournalValue(string key, out string json)
    {
        json = null;
        if (!File.Exists(PathFor(JournalKey))) return false;
        foreach (var file in ReadJournal().files)
        {
            if (file.key != key) continue;
            json = file.json;
            return true;
        }
        return false;
    }

    /// <summary>Doc du lieu. Tra ve false neu chua co file hoac file hong (khi do data = null).</summary>
    public static bool TryLoad<T>(string key, out T data) where T : class
    {
        return TryLoad(key, out data, null);
    }

    /// <summary>Optional initialized defaults preserve sentinel values for missing save fields.</summary>
    public static bool TryLoad<T>(string key, out T data, Func<T> createDefaults) where T : class
    {
        data = null;
        string path = PathFor(key);

        try
        {
            RecoverPendingWrites();
            string json;
            if (!TryReadJournalValue(key, out json))
            {
                if (!File.Exists(path)) return false;
                json = File.ReadAllText(path);
            }
            if (createDefaults == null)
                data = JsonUtility.FromJson<T>(json);
            else
            {
                T loaded = createDefaults();
                JsonUtility.FromJsonOverwrite(json, loaded);
                data = loaded;
            }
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
