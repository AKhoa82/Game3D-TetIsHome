using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gan am thanh nen (tieng cho) cho MapCho: 1 AudioSource 2D lap lai, am luong theo thanh Hieu ung am thanh.
/// Tha 1 file am thanh vao Assets/Project/Audio/Market/ roi chay menu.
/// </summary>
public static class MarketAudioSetup
{
    private const string AudioFolder = "Assets/Project/Audio/Market";
    private const string ObjectName = "09_Market_Ambience";

    [MenuItem("Tools/TetIsHome/Market/Gan am thanh nen cho MapCho", priority = 30)]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "MapCho")
        {
            EditorUtility.DisplayDialog("Am thanh nen", "Thoat Play mode va mo scene MapCho truoc.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(AudioFolder))
            AssetDatabase.CreateFolder("Assets/Project/Audio", "Market");

        AudioClip clip = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
            .FirstOrDefault(c => c != null);
        if (clip == null)
        {
            EditorUtility.RevealInFinder(AudioFolder);
            EditorUtility.DisplayDialog("Am thanh nen", "Tha 1 file am thanh vao " + AudioFolder + " roi chay lai.", "OK");
            return;
        }

        GameObject go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ObjectName);
        if (go == null)
        {
            go = new GameObject(ObjectName);
            SceneManager.MoveGameObjectToScene(go, scene);
            Undo.RegisterCreatedObjectUndo(go, "Tao am thanh nen");
        }

        // Khong dung ?? voi component Unity: trong Editor GetComponent tra ve "null gia"
        var audio = go.GetComponent<AudioSource>();
        if (audio == null)
            audio = Undo.AddComponent<AudioSource>(go);
        Undo.RecordObject(audio, "Am thanh nen");
        audio.clip = clip;
        audio.loop = true;
        audio.playOnAwake = true;
        audio.spatialBlend = 0f;
        audio.volume = 0.5f;

        // Kenh Hieu ung am thanh trong Cai dat
        var tag = go.GetComponent<AudioChannelTag>();
        if (tag == null)
            tag = Undo.AddComponent<AudioChannelTag>(go);
        Undo.RecordObject(tag, "Am thanh nen");
        tag.Configure(AudioChannel.Sfx, false);

        EditorUtility.SetDirty(audio);
        EditorUtility.SetDirty(tag);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Debug.Log("[MarketAudio] Da gan '" + clip.name + "' lam am thanh nen. Nho Ctrl+S luu scene.");
    }
}
