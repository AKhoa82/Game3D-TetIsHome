using UnityEditor;
using UnityEngine;

/// <summary>Menu thu Day/Night khi dang Play: Tools > TetIsHome > Day Night.</summary>
public static class DayNightDebugMenu
{
    private const string Root = "Tools/TetIsHome/Day Night/";

    private static void Set(float hour)
    {
        var clock = DayNightManager.Instance;
        clock.SetTime(clock.Day, hour * 60f);
        // Dung dong ho de xem anh sang (khong thi toi 21:00 se tu het ngay)
        clock.Frozen = true;
        Debug.Log("[DayNight] " + DayNightManager.DayLabel(clock.Day) + " " + DayNightManager.ClockLabel(clock.Minutes) +
                  " - dong ho dang DUNG. Chay lai: Tools > TetIsHome > Day Night > Dung / chay dong ho");
    }

    [MenuItem(Root + "Dung / chay dong ho")]
    private static void ToggleFreeze()
    {
        var clock = DayNightManager.Instance;
        clock.Frozen = !clock.Frozen;
        Debug.Log("[DayNight] Dong ho " + (clock.Frozen ? "DUNG" : "CHAY") + " luc " + DayNightManager.ClockLabel(clock.Minutes));
    }

    [MenuItem(Root + "Gio: 06:30 Sang")] private static void Morning() => Set(6.5f);
    [MenuItem(Root + "Gio: 12:00 Trua")] private static void Noon() => Set(12f);
    [MenuItem(Root + "Gio: 17:30 Hoang hon")] private static void Dusk() => Set(17.5f);
    [MenuItem(Root + "Gio: 21:00 Dem")] private static void Night() => Set(21f);

    /// <summary>20:28, dong ho CHAY: thu thong bao 20:30 -> het ngay 21:00 -> bang tong ket ngay.</summary>
    [MenuItem(Root + "Gio: 20:28 Sap het ngay (dong ho chay)")]
    private static void BeforeDuskWarning()
    {
        var clock = DayNightManager.Instance;
        clock.SetTime(clock.Day, 20f * 60f + 28f);
        clock.Frozen = false;
        Debug.Log("[DayNight] " + DayNightManager.DayLabel(clock.Day) + " 20:28 - dong ho CHAY (dung 'Tua nhanh x20' de khoi doi 21:00)");
    }

    [MenuItem(Root + "Ket thuc ngay (ngu -> ngay sau)")]
    private static void EndDay()
    {
        if (!DayNightManager.Instance.Sleep())
            Debug.LogWarning("[DayNight] Dang chuyen ngay hoac da la dem giao thua.");
    }

    [MenuItem(Root + "Nhay toi 28 Tet")] private static void Day28() => DayNightManager.Instance.SetTime(28, 6.5f * 60f);
    [MenuItem(Root + "Nhay toi 29 Tet")] private static void Day29() => DayNightManager.Instance.SetTime(29, 6.5f * 60f);
    [MenuItem(Root + "Nhay toi 30 Tet")] private static void Day30() => DayNightManager.Instance.SetTime(30, 6.5f * 60f);
    [MenuItem(Root + "Bat dau dem giao thua")] private static void Eve() => DayNightManager.Instance.StartNewYearsEveNow();

    [MenuItem(Root + "Tua nhanh x20 (bat/tat)")]
    private static void Fast()
    {
        Time.timeScale = Time.timeScale > 1.5f ? 1f : 20f;
        Debug.Log("[DayNight] Time.timeScale = " + Time.timeScale);
    }

    [MenuItem(Root + "Dung / chay dong ho", true)]
    [MenuItem(Root + "Gio: 06:30 Sang", true)]
    [MenuItem(Root + "Gio: 12:00 Trua", true)]
    [MenuItem(Root + "Gio: 17:30 Hoang hon", true)]
    [MenuItem(Root + "Gio: 21:00 Dem", true)]
    [MenuItem(Root + "Gio: 20:28 Sap het ngay (dong ho chay)", true)]
    [MenuItem(Root + "Ket thuc ngay (ngu -> ngay sau)", true)]
    [MenuItem(Root + "Nhay toi 28 Tet", true)]
    [MenuItem(Root + "Nhay toi 29 Tet", true)]
    [MenuItem(Root + "Nhay toi 30 Tet", true)]
    [MenuItem(Root + "Bat dau dem giao thua", true)]
    [MenuItem(Root + "Tua nhanh x20 (bat/tat)", true)]
    private static bool InPlayMode() => Application.isPlaying;
}
