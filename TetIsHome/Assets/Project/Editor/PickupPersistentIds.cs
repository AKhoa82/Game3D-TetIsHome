using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Populate scene-instance IDs in memory before Play and in scene build copies.</summary>
[InitializeOnLoad]
public sealed class PickupPersistentIds : IProcessSceneWithReport
{
    public int callbackOrder => -1000;

    static PickupPersistentIds()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.ExitingEditMode) return;
        try
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) AssignScene(SceneManager.GetSceneAt(i));
        }
        catch (Exception error)
        {
            Debug.LogError(error.Message);
            EditorApplication.isPlaying = false;
        }
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        AssignScene(scene);
    }

    private static int AssignScene(Scene scene)
    {
        var used = new HashSet<string>();
        int count = 0;
        foreach (var pickup in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PickupItem>(true)))
        {
            // Recompute from the unique scene component, automatically repairing
            // missing IDs and IDs copied by duplicating a prefab/object.
            if (!pickup.AssignEditorPersistentId() || !used.Add(pickup.PersistentId))
                throw new BuildFailedException("Khong cap duoc Persistent ID duy nhat cho " +
                    scene.path + "/" + pickup.name + ". Hay luu scene truoc khi Play/build.");
            count++;
        }
        return count;
    }

    [MenuItem("Tools/TetIsHome/Validate Pickup Persistent IDs")]
    public static void ValidateOpenScenes()
    {
        int count = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++) count += AssignScene(SceneManager.GetSceneAt(i));
        Debug.Log("Pickup Persistent IDs hop le: " + count + ". Khong thay doi Transform hoac luu scene.");
    }

    // Batch validation reads every project scene, including those outside Build Settings.
    public static void ValidateProject()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Use ValidateOpenScenes in the Editor; project-wide validation requires batchmode.");
        string output = Path.GetFullPath("../SceneLayoutReview/WorldStateValidation");
        Directory.CreateDirectory(output);
        try
        {
            var lines = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Project/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int count = AssignScene(scene);
                var ids = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PickupItem>(true))
                    .Select(p => p.PersistentId).OrderBy(id => id).ToArray();
                // A second deserialize must produce the same IDs; no scene is saved.
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                AssignScene(scene);
                var reopened = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PickupItem>(true))
                    .Select(p => p.PersistentId).OrderBy(id => id).ToArray();
                if (!ids.SequenceEqual(reopened)) throw new BuildFailedException("Unstable pickup IDs: " + path);
                lines.Add(path + " | pickup IDs: " + count + " | stable across reload: true");
                lines.AddRange(ids);
            }
            File.WriteAllLines(Path.Combine(output, "identity-audit.txt"), lines);
            Debug.Log(string.Join("\n", lines));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(output, "identity-audit.error"), error.ToString());
            Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw;
        }
    }
}
