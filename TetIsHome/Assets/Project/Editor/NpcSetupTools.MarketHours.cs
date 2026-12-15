using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 29. Cho Tet dong som: NPC trong MapCho ve nha luc 16:00 (cac map khac van 20:00).
/// Gan / cap nhat DayNightSceneSettings trong MapCho (object "DayNight Settings"), cac gia tri anh sang giu mac dinh
/// nen anh sang cho khong doi (khong co component nay thi DayNightLighting cung tu them mot cai mac dinh).
/// Chay lai an toan: chi dat lai gio ve.
/// </summary>
public static partial class NpcSetupTools
{
    private const float MarketNpcHomeMinutes = DayNightManager.MarketCloseMinutes;
    private const string MarketDayNightSettingsName = "DayNight Settings";

    [MenuItem(MenuRoot + "29. Market NPCs Go Home At 16:00 (MapCho)", priority = 29)]
    public static void MarketNpcsHomeAt16Menu()
    {
        if (BlockedByPlayMode() || !OpenMarketScene(out Scene scene))
            return;

        DayNightSceneSettings settings = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            settings = root.GetComponentInChildren<DayNightSceneSettings>(true);
            if (settings != null)
                break;
        }

        string text;
        if (settings == null)
        {
            var go = new GameObject(MarketDayNightSettingsName);
            Undo.RegisterCreatedObjectUndo(go, "Gio ve cua cho");
            SceneManager.MoveGameObjectToScene(go, scene);
            settings = Undo.AddComponent<DayNightSceneSettings>(go);
            text = "Them object '" + MarketDayNightSettingsName + "' (DayNightSceneSettings, anh sang de mac dinh)";
        }
        else
        {
            Undo.RecordObject(settings, "Gio ve cua cho");
            text = "Dung DayNightSceneSettings co san tren '" + settings.name + "'";
        }

        settings.npcHomeMinutes = MarketNpcHomeMinutes;
        EditorUtility.SetDirty(settings);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        text += "\nNPC o cho Tet ve nha luc " + DayNightManager.ClockLabel(MarketNpcHomeMinutes) +
                " (cac map khac van theo gio chung 20:00). Sang 06:30 quay lai.";
        Debug.Log("[NPC] " + text);
        EditorUtility.DisplayDialog("NPC", text, "OK");
    }

    [MenuItem(MenuRoot + "29. Market NPCs Go Home At 16:00 (MapCho)", true)]
    private static bool CanSetMarketHours() => CanEditScene();
}
