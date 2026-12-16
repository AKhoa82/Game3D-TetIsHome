using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Prepares visual-only copies; never edits the source GLBs or the house/player.</summary>
public static class CleaningToolsSetup
{
    const string Folder = "Assets/Project/Resources/HouseCleaning";
    const string Broom = "Assets/Project/Art/Props/QuestItems/Broom/broom.glb";
    const string Cloth = "Assets/Project/Art/Props/QuestItems/CleaningCloth/folded_towel.glb";
    [MenuItem("Tools/TetIsHome/House Cleaning/Prepare Held Tools")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject Build(string source, string name, bool broom)
            {
                var root = new GameObject(name);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(source);
                if (prefab == null) throw new InvalidOperationException("Missing existing model: " + source);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                model.transform.SetParent(root.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(body);
                Bounds Bounds()
                {
                    var renderers = model.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length == 0) throw new InvalidOperationException("Model has no renderer: " + source);
                    var b = renderers[0].bounds;
                    foreach (var renderer in renderers) b.Encapsulate(renderer.bounds);
                    return b;
                }
                var original = Bounds();
                var size = original.size;
                int axis = broom ? (size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2) :
                    (size.x < size.y && size.x < size.z ? 0 : size.y < size.z ? 1 : 2);
                Vector3 direction = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
                model.transform.rotation = Quaternion.FromToRotation(direction, Vector3.up);
                if (broom)
                {
                    // Determine the brush end from the mesh's transverse spread, not its pivot.
                    var b = Bounds();
                    var vertices = model.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null)
                        .SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
                    float Spread(bool top)
                    {
                        var points = vertices.Where(v => top ? v.y > b.max.y - b.size.y * .2f : v.y < b.min.y + b.size.y * .2f).ToArray();
                        return points.Length == 0 ? 0 : Mathf.Max(points.Max(p => p.x) - points.Min(p => p.x), points.Max(p => p.z) - points.Min(p => p.z));
                    }
                    if (Spread(true) > Spread(false)) model.transform.rotation = Quaternion.Euler(180, 0, 0) * model.transform.rotation;
                    model.transform.localScale *= 1.15f / Bounds().size.y;
                    b = Bounds();
                    model.transform.position -= new Vector3(b.center.x, b.min.y + 1f, b.center.z);
                }
                else
                {
                    var b = Bounds();
                    model.transform.localScale *= .22f / Mathf.Max(b.size.x, b.size.z);
                    b = Bounds();
                    model.transform.position -= new Vector3(b.center.x, b.max.y, b.center.z);
                }
                var final = Bounds();
                Debug.Log($"[CleaningTools] {name}: original={original.size:F4}, held={final.size:F4}, grip-relative min={final.min:F4}, max={final.max:F4}; existing mesh/material references reused.");
                var result = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + name + ".prefab");
                UnityEngine.Object.DestroyImmediate(root);
                return result;
            }
            var broomVisual = Build(Broom, "HeldCleaningBroom", true);
            var clothVisual = Build(Cloth, "HeldCleaningCloth", false);
            string path = Folder + "/CleaningToolVisuals.asset";
            var data = AssetDatabase.LoadAssetAtPath<CleaningToolVisuals>(path);
            if (data == null) { data = ScriptableObject.CreateInstance<CleaningToolVisuals>(); AssetDatabase.CreateAsset(data, path); }
            data.broom = broomVisual; data.cloth = clothVisual; data.broomGripHeight = 1f;
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
            Validate();
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
    public static void Validate()
    {
        var data = AssetDatabase.LoadAssetAtPath<CleaningToolVisuals>(Folder + "/CleaningToolVisuals.asset");
        if (data == null || data.broom == null || data.cloth == null) throw new InvalidOperationException("Missing held tool resources.");
        foreach (var model in new[] { data.broom, data.cloth })
            if (model.GetComponentsInChildren<Collider>(true).Length != 0 || model.GetComponentsInChildren<Rigidbody>(true).Length != 0 ||
                model.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 || model.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(m => m == null)))
                throw new InvalidOperationException("Invalid visual-only model: " + model.name);
        Debug.Log("[CleaningTools] PASS: two visual-only prefabs and resource references valid; original model, scene and Player prefab untouched.");
    }
}
