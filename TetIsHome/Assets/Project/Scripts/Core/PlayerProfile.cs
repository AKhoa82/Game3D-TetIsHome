using System;
using UnityEngine;

[Serializable]
public class ProfileSaveData
{
    public int version = -1;
    public string playerName;
}

/// <summary>
/// Ten nhan vat chinh do nguoi choi nhap khi bam "Choi moi".
/// Luu file rieng ("profile") de cac he thong khac ghi lai GameSession khong lam mat ten.
/// Cau thoai co the dung {ten} de chen ten nguoi choi (DialogueUI tu thay).
/// </summary>
public static class PlayerProfile
{
    public const string SaveKey = "profile";
    public const int MaxNameLength = 16;
    public const string NameToken = "{ten}";
    public const string DefaultName = "Bạn";

    private static string playerName;
    private static bool loaded;

    /// <summary>Phat ra khi ten thay doi (HUD cap nhat lai).</summary>
    public static event Action<string> NameChanged;

    /// <summary>Ten hien tai; chua co du lieu thi tra ve DefaultName.</summary>
    public static string Name
    {
        get
        {
            EnsureLoaded();
            return string.IsNullOrEmpty(playerName) ? DefaultName : playerName;
        }
    }

    public static bool HasName
    {
        get
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(playerName);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        playerName = null;
        loaded = false;
        NameChanged = null;
    }

    /// <summary>Bo khoang trang thua, ky tu dieu khien va cat con toi da MaxNameLength ky tu.</summary>
    public static string Sanitize(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "";

        var builder = new System.Text.StringBuilder(raw.Length);
        bool lastSpace = true;
        foreach (char c in raw)
        {
            if (char.IsControl(c) || c == '<' || c == '>' || c == '{' || c == '}')
                continue;

            bool space = char.IsWhiteSpace(c);
            if (space && lastSpace)
                continue;

            builder.Append(space ? ' ' : c);
            lastSpace = space;
        }

        string name = builder.ToString().Trim();
        return name.Length > MaxNameLength ? name.Substring(0, MaxNameLength).TrimEnd() : name;
    }

    /// <summary>Dat va luu ten. Tra ve false neu ten rong sau khi lam sach.</summary>
    public static bool SetName(string raw)
    {
        string name = Sanitize(raw);
        if (name.Length == 0)
            return false;

        loaded = true;
        playerName = name;
        SaveSystem.Save(SaveKey, new ProfileSaveData { version = 1, playerName = name });
        NameChanged?.Invoke(name);
        return true;
    }

    /// <summary>Thay {ten} trong cau thoai bang ten nguoi choi.</summary>
    public static string Format(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf(NameToken, StringComparison.Ordinal) < 0)
            return text;

        return text.Replace(NameToken, Name);
    }

    /// <summary>Doc lai tu file (vd sau khi xoa du lieu luu de choi moi).</summary>
    public static void Reload()
    {
        loaded = false;
        EnsureLoaded();
        NameChanged?.Invoke(Name);
    }

    private static void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;
        playerName = null;

        if (SaveSystem.TryLoad(SaveKey, out ProfileSaveData data, () => new ProfileSaveData()) &&
            data.version == 1)
        {
            playerName = Sanitize(data.playerName);
        }
    }
}
