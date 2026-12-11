using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Menu thu Niem Tin cua lang khi dang Play: Tools > TetIsHome > Village Trust.</summary>
public static class VillageTrustDebugMenu
{
    private const string Root = "Tools/TetIsHome/Village Trust/";

    [MenuItem(Root + "In diem + lich su ra Console", priority = 1)]
    private static void Print()
    {
        var trust = VillageTrustManager.Instance;
        var sb = new StringBuilder();
        sb.Append("[Trust] ").Append(trust.Value).Append("/100 - ").Append(VillageTrustManager.TierLabel(trust.Tier))
            .Append(" (ket thuc ").Append(EndingLetter(trust.Tier)).Append(")");
        sb.Append("\n  Moc: C < ").Append(trust.MediumThreshold).Append(" <= B < ").Append(trust.HighThreshold)
            .Append(" <= A");
        sb.Append("\n  Lich su (moi nhat cuoi):");
        foreach (var change in trust.History)
            sb.Append("\n    ").Append(change.delta > 0 ? "+" : "").Append(change.delta).Append("  ").Append(change.reason);
        sb.Append("\n  Nguon chi tinh 1 lan da nhan:");
        foreach (var key in trust.CreateSaveData().awarded)
            sb.Append("\n    ").Append(key);
        Debug.Log(sb.ToString());
    }

    [MenuItem(Root + "+10", priority = 20)] private static void Plus10() => Change(10);
    [MenuItem(Root + "-10", priority = 21)] private static void Minus10() => Change(-10);

    [MenuItem(Root + "Dat 49 (ket thuc C)", priority = 40)] private static void Set49() => SetTo(49);
    [MenuItem(Root + "Dat 50 (ket thuc B)", priority = 41)] private static void Set50() => SetTo(50);
    [MenuItem(Root + "Dat 79 (ket thuc B)", priority = 42)] private static void Set79() => SetTo(79);
    [MenuItem(Root + "Dat 80 (ket thuc A)", priority = 43)] private static void Set80() => SetTo(80);

    [MenuItem(Root + "+10", true)]
    [MenuItem(Root + "-10", true)]
    [MenuItem(Root + "Dat 49 (ket thuc C)", true)]
    [MenuItem(Root + "Dat 50 (ket thuc B)", true)]
    [MenuItem(Root + "Dat 79 (ket thuc B)", true)]
    [MenuItem(Root + "Dat 80 (ket thuc A)", true)]
    private static bool PlayingOnly() => Application.isPlaying;

    private static void Change(int amount)
    {
        VillageTrustManager.Instance.Add(amount, "Debug " + (amount > 0 ? "+" : "") + amount);
        Print();
    }

    private static void SetTo(int target)
    {
        var trust = VillageTrustManager.Instance;
        trust.Add(target - trust.Value, "Debug dat " + target);
        Print();
    }

    private static string EndingLetter(VillageTrustTier tier)
    {
        switch (tier)
        {
            case VillageTrustTier.High: return "A - Tet tron ven";
            case VillageTrustTier.Medium: return "B - Tet binh yen";
            default: return "C - Tet vang";
        }
    }
}
