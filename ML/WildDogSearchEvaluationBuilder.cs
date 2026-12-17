using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;

public static class WildDogSearchEvaluationBuilder
{
    const string ModelPath = "Assets/Project/AI/WildDogSearch/WildDogSearch.onnx";
    const string ScenePath = "Assets/Project/AI/WildDogSearch/WildDogSearchTraining.unity";

    public static void BuildPlayer()
    {
        WildDogSearchSceneBuilder.Build();
        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
        var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
        if (model == null) throw new System.Exception("Cannot import model: " + ModelPath);
        var behavior = Object.FindFirstObjectByType<BehaviorParameters>();
        if (behavior == null) throw new System.Exception("Training scene has no BehaviorParameters");
        behavior.Model = model;
        behavior.BehaviorType = BehaviorType.InferenceOnly;
        EditorUtility.SetDirty(behavior);
        EditorSceneManager.MarkSceneDirty(behavior.gameObject.scene);
        EditorSceneManager.SaveScene(behavior.gameObject.scene, ScenePath);
        EditorSceneManager.OpenScene(ScenePath);
        behavior = Object.FindFirstObjectByType<BehaviorParameters>();
        if (behavior == null || behavior.Model == null || behavior.BehaviorType != BehaviorType.InferenceOnly)
            throw new System.Exception("Model was not saved into evaluation scene");
        var result = BuildPipeline.BuildPlayer(new[] { ScenePath }, "../../builds/WildDogSearchEval.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception("Wild dog evaluation build failed: " + result.summary.result);
        Debug.Log("Built wild dog evaluation player");
    }
}
