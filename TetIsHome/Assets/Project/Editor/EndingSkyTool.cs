using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu Tools/TetIsHome/Ending/Bau troi dem cho 07_Ending: tao material bau troi dem (shader TetIsHome/NightSky)
/// va gan lam skybox cua scene 07_Ending. Luc chieu, EndingSky.cs doi mau / may / sao theo ket thuc A, B, C.
/// Chay lai an toan: dung lai material cu (giu thong so da chinh tay).
/// </summary>
public static class EndingSkyTool
{
    private const string ScenePath = "Assets/Project/Scenes/07_Ending/" + EndingManager.EndingSceneName + ".unity";
    private const string MaterialPath = "Assets/Project/Art/Ending/Sky/EndingNightSky.mat";

    [MenuItem("Tools/TetIsHome/Ending/Bau troi dem cho 07_Ending", priority = 45)]
    public static void ApplyNightSky()
    {
        var shader = Shader.Find(EndingSky.ShaderName);
        if (shader == null)
        {
            EditorUtility.DisplayDialog("Ending", "Chua thay shader " + EndingSky.ShaderName + " (doi Unity compile xong roi chay lai).", "OK");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        bool created = false;
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
            material = new Material(shader) { name = "EndingNightSky" };
            AssetDatabase.CreateAsset(material, MaterialPath);
            created = true;
        }
        else if (material.shader != shader)
        {
            material.shader = shader;
            EditorUtility.SetDirty(material);
        }
        AssetDatabase.SaveAssets();

        RenderSettings.skybox = material;
        int cameras = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var cam in root.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                EditorUtility.SetDirty(cam);
                cameras++;
            }
        }
        DynamicGI.UpdateEnvironment();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string text = "Bau troi dem da gan cho " + EndingManager.EndingSceneName + ":\n" +
                      "- Material " + MaterialPath + (created ? " (moi tao)" : " (dung lai)") + "\n" +
                      "- " + cameras + " camera ve bau troi (Clear Flags = Skybox)\n" +
                      "- Khi chieu: A trong + chan troi am, B diu, C u am nhieu may (EndingSky.cs)";
        Debug.Log("[Ending] " + text);
        EditorUtility.DisplayDialog("Ending", text, "OK");
    }

    [MenuItem("Tools/TetIsHome/Ending/Bau troi dem cho 07_Ending", true)]
    private static bool CanApplyNightSky() => !EditorApplication.isPlayingOrWillChangePlaymode;
}
