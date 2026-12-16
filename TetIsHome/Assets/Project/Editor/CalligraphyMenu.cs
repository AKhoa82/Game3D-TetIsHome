using UnityEditor;
using UnityEngine;

/// <summary>Menu ong do cham chu: Tools > TetIsHome > Calligraphy.</summary>
public static class CalligraphyMenu
{
    private const string Root = "Tools/TetIsHome/Calligraphy/";

    [MenuItem(Root + "Thu du lieu chu viet (Play)", priority = 1)]
    private static void Collect() => CalligraphyDataCollector.Start();

    [MenuItem(Root + "Thu du lieu chu viet (Play)", true)]
    private static bool CanCollect() => Application.isPlaying;

    [MenuItem(Root + "Mo thu muc du lieu", priority = 20)]
    private static void OpenFolder()
    {
        System.IO.Directory.CreateDirectory(CalligraphyDataCollector.DataFolder);
        EditorUtility.RevealInFinder(CalligraphyDataCollector.DataFolder);
    }
}
