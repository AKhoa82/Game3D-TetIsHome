using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace TetIsHome.EditorTools
{
    /// <summary>
    /// Tao scene 01_Intro (phat video intro, roi man hinh tieu de co nut Choi -> 02_House)
    /// va dua scene nay len dau Build Settings.
    /// Menu: Tools/TetIsHome/Build Intro Scene
    /// </summary>
    public static class IntroSceneBuilder
    {
        private const string ScenePath = "Assets/Project/Scenes/01_Opening/01_Intro.unity";
        private const string ClipPath = "Assets/Project/Art/Video/Intro_TetVe.mp4";
        private const string TitleLoopPath = "Assets/Project/Art/Video/Intro_TitleLoop.mp4";
        private const string ButtonFontPath = "Assets/Project/Art/UI/Fonts/Philosopher-Bold.ttf";

        [MenuItem("Tools/TetIsHome/Build Intro Scene")]
        public static void Build()
        {
            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(ClipPath);
            if (clip == null)
            {
                Debug.LogError("IntroSceneBuilder: khong tim thay video tai " + ClipPath);
                return;
            }

            if (!Application.isBatchMode)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;

                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                    !EditorUtility.DisplayDialog(
                        "Build Intro Scene",
                        "Scene " + ScenePath + " da ton tai. Tao lai tu dau?",
                        "Tao lai", "Huy"))
                    return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera nen den, video se ve len near plane cua camera nay
            var cameraGO = new GameObject("Main Camera");
            cameraGO.tag = "MainCamera";
            var cam = cameraGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 0;
            cameraGO.AddComponent<AudioListener>();

            // Doi tuong phat intro
            var introGO = new GameObject("IntroCutscene");
            introGO.AddComponent<VideoPlayer>();
            introGO.AddComponent<AudioSource>();
            var player = introGO.AddComponent<IntroCutscenePlayer>();

            var so = new SerializedObject(player);
            so.FindProperty("introClip").objectReferenceValue = clip;
            so.FindProperty("titleLoopClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<VideoClip>(TitleLoopPath);
            so.FindProperty("buttonFont").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Font>(ButtonFontPath);
            so.FindProperty("targetCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettingsFirst(ScenePath);

            Debug.Log("IntroSceneBuilder: da tao " + ScenePath + " va dat len dau Build Settings.");
        }

        // Batch mode: Unity.exe -batchmode -projectPath ... -executeMethod TetIsHome.EditorTools.IntroSceneBuilder.BuildBatch -quit
        public static void BuildBatch()
        {
            Build();
        }

        private static void AddToBuildSettingsFirst(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);

            // Dat sau cac scene bi tat (vd SampleScene) nhung truoc moi scene dang bat
            int insertAt = scenes.FindIndex(s => s.enabled);
            if (insertAt < 0)
                insertAt = scenes.Count;

            scenes.Insert(insertAt, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
