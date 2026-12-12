using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Menu thu Ending System: Tools > TetIsHome > Ending.</summary>
public static class EndingDebugMenu
{
    private const string Root = "Tools/TetIsHome/Ending/";
    private const string ScenePath = "Assets/Project/Scenes/07_Ending/" + EndingManager.EndingSceneName + ".unity";

    // ------------------------------------------------------------------ khi dang Play

    [MenuItem(Root + "Ket thuc ngay (theo Niem Tin hien tai)", priority = 1)]
    private static void TriggerNow()
    {
        var data = EndingManager.Evaluate();
        Debug.Log("[Ending] Niem Tin " + data.trust + " -> ket thuc " + data.ending);
        EndingManager.Instance.TriggerEnding();
    }

    [MenuItem(Root + "Nhay toi 23:58 dem giao thua", priority = 2)]
    private static void JumpToMidnight()
    {
        var clock = DayNightManager.Instance;
        clock.SetTime(DayNightManager.LastDay, DayNightManager.MinutesPerDay - 2f);
        clock.StartNewYearsEveNow(); // SetTime dua ve ban ngay -> bat dem giao thua, giu 23:58
        clock.Frozen = false;
        Debug.Log("[Ending] Da toi 23:58 dem 30 Tet, khoang 1-2 giay nua se ket thuc");
    }

    [MenuItem(Root + "Xem thu ket thuc A - Tet tron ven", priority = 20)] private static void PreviewA() => Preview(EndingType.A);
    [MenuItem(Root + "Xem thu ket thuc B - Tet binh yen", priority = 21)] private static void PreviewB() => Preview(EndingType.B);
    [MenuItem(Root + "Xem thu ket thuc C - Tet vang", priority = 22)] private static void PreviewC() => Preview(EndingType.C);

    [MenuItem(Root + "Ket thuc ngay (theo Niem Tin hien tai)", true)]
    [MenuItem(Root + "Nhay toi 23:58 dem giao thua", true)]
    [MenuItem(Root + "Xem thu ket thuc A - Tet tron ven", true)]
    [MenuItem(Root + "Xem thu ket thuc B - Tet binh yen", true)]
    [MenuItem(Root + "Xem thu ket thuc C - Tet vang", true)]
    private static bool PlayingOnly() => Application.isPlaying && !EndingSequence.IsPlaying;

    private static void Preview(EndingType type)
    {
        EndingManager.Instance.Preview(type);
    }

    // ------------------------------------------------------------------ tao scene

    [MenuItem(Root + "Tao scene 07_Ending + them vao Build Settings", priority = 40)]
    public static void CreateEndingScene()
    {
        if (File.Exists(ScenePath))
        {
            AddToBuildSettings();
            EditorUtility.DisplayDialog("Ending", "Scene da co san:\n" + ScenePath + "\n\nDa kiem tra Build Settings.", "OK");
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));

        // Tao scene phu ben canh scene dang mo, luu xong dong lai (khong dong vao scene dang lam).
        // Scene dang mo chua tung luu (Untitled) thi Unity khong cho them scene phu -> tao thay the.
        bool additive = true;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                additive = false;
        }

        if (!additive && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);

        var cameraGO = new GameObject("Ending Camera");
        var camera = cameraGO.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraGO.AddComponent<AudioListener>();
        cameraGO.transform.position = new Vector3(0f, 1.6f, -6f);
        SceneManager.MoveGameObjectToScene(cameraGO, scene);

        // Cho dung canh 3D rieng tung ket thuc (de trong = chi chieu chu + hoa mai)
        foreach (EndingType type in System.Enum.GetValues(typeof(EndingType)))
        {
            var stage = new GameObject("Ending_" + type);
            SceneManager.MoveGameObjectToScene(stage, scene);
        }

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            Debug.LogError("[Ending] Khong luu duoc " + ScenePath);
            if (additive)
                EditorSceneManager.CloseScene(scene, true);
            return;
        }
        Debug.Log("[Ending] Da tao " + ScenePath);
        if (additive)
            EditorSceneManager.CloseScene(scene, true);
        AddToBuildSettings();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Ending",
            "Da tao " + ScenePath + " va them vao Build Settings.\n\n" +
            "Muon dung canh 3D cho tung ket thuc: dat object lam con cua 'Ending_A' / 'Ending_B' / 'Ending_C'. " +
            "Khi chieu, he thong chi bat canh cua ket thuc dang chieu. De trong thi chi chieu chu + hoa mai.", "OK");
    }

    private static void AddToBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in scenes)
        {
            if (s.path == ScenePath)
            {
                if (!s.enabled)
                {
                    s.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                }
                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[Ending] Da them " + ScenePath + " vao Build Settings");
    }
}
