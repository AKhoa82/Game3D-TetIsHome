using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > TetIsHome > Audio > Kiem tra am thanh hanh dong: tieng nao da co file, tieng nao con im.</summary>
public static class ActionSfxReport
{
    [MenuItem("Tools/TetIsHome/Audio/Kiem tra am thanh hanh dong")]
    private static void Report()
    {
        var files = Resources.LoadAll<AudioClip>(ActionSfx.Folder);
        var counts = Enum.GetValues(typeof(ActionSound)).Cast<ActionSound>().ToDictionary(s => s, s => 0);
        var unknown = new StringBuilder();
        foreach (var clip in files)
        {
            if (ActionSfx.TryParseClipName(clip.name, out var sound))
                counts[sound]++;
            else
                unknown.Append("\n  ").Append(clip.name);
        }

        var have = counts.Where(p => p.Value > 0).Select(p => p.Key + (p.Value > 1 ? " (" + p.Value + ")" : "")).ToList();
        var missing = counts.Where(p => p.Value == 0).Select(p => p.Key.ToString()).ToList();
        string text = "Thu muc: Resources/" + ActionSfx.Folder + "\n" +
                      "Da co file (" + have.Count + "/" + counts.Count + "): " + (have.Count > 0 ? string.Join(", ", have) : "chua co") + "\n" +
                      "Con im (" + missing.Count + "): " + string.Join(", ", missing) +
                      (unknown.Length > 0 ? "\nFile sai ten (bi bo qua):" + unknown : "");
        Debug.Log("[ActionSfx] " + text);
        EditorUtility.DisplayDialog("Am thanh hanh dong",
            "Da co file: " + have.Count + "/" + counts.Count + "\nCon im: " + missing.Count +
            (unknown.Length > 0 ? "\nCo file sai ten" : "") + "\n\nChi tiet trong Console.", "OK");
    }
}
