using System;
using UnityEditor;
using UnityEngine;

/// <summary>Imports the Blender model and saves the finished cake as a reusable prefab.</summary>
public static class BanhChungFinishedPrefabBuilder
{
    private const string Art = "Assets/Project/Art/Props/BanhChungFinished";
    private const string PrefabPath = "Assets/Project/Prefabs/Environment/BanhChung_Finished.prefab";
    private const string MatPath = "Assets/Project/Prefabs/Environment/WovenMat_Open.prefab";

    [MenuItem("Tools/Tet Is Home/Assets/Build Finished Banh Chung Prefab")]
    public static void Build()
    {
        string modelPath = Art + "/BanhChung_Finished.fbx";
        string texturePath = Art + "/BanhChung_LeafWrap.png";
        AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (texture == null || model == null)
            throw new InvalidOperationException("Thiếu FBX hoặc ảnh lá dong của bánh chưng.");

        string materialsPath = Art + "/Materials";
        if (!AssetDatabase.IsValidFolder(materialsPath))
            AssetDatabase.CreateFolder(Art, "Materials");

        Material leaf = SaveMaterial("BanhChung_LeafWrap", Color.white, texture, .3f);
        Material light = SaveMaterial("BanhChung_LeafFoldLight",
            new Color(.91f, 1f, .91f), texture, .32f);
        Material dark = SaveMaterial("BanhChung_LeafFoldDark",
            new Color(.77f, .88f, .77f), texture, .26f);
        Material seam = SaveMaterial("BanhChung_FoldSeam",
            new Color(.04f, .14f, .06f), null, .2f);
        Material bamboo = SaveMaterial("BanhChung_BambooTie",
            new Color(.83f, .77f, .58f), null, .16f);

        var root = new GameObject("BanhChung_Finished");
        try
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.SetParent(root.transform, false);
            instance.name = "WrappedCakeModel";
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = renderer.gameObject.name;
                Material chosen = name.StartsWith("Bamboo_tie", StringComparison.Ordinal) ? bamboo :
                    name.StartsWith("Leaf_fold_seam", StringComparison.Ordinal) ? seam :
                    name.Contains("FoldLight") || name.EndsWith("front", StringComparison.Ordinal) ||
                    name.EndsWith("back", StringComparison.Ordinal) ? light :
                    name.EndsWith("right", StringComparison.Ordinal) ||
                    name.EndsWith("left", StringComparison.Ordinal) ? dark : leaf;
                renderer.sharedMaterial = chosen;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Created " + PrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [MenuItem("Tools/Tet Is Home/Assets/Validate Finished Banh Chung Prefab")]
    public static void Validate()
    {
        GameObject cake = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject mat = AssetDatabase.LoadAssetAtPath<GameObject>(MatPath);
        if (cake == null || mat == null)
            throw new InvalidOperationException("Thiếu prefab bánh chưng hoặc chiếu.");
        BanhChungWorkstation workstation = mat.GetComponentInChildren<BanhChungWorkstation>(true);
        if (workstation == null)
            throw new InvalidOperationException("Chiếu chưa có khu gói bánh.");
        var property = new SerializedObject(workstation).FindProperty("finishedCakePrefab");
        if (property == null || property.objectReferenceValue != cake)
            throw new InvalidOperationException("Khu gói bánh chưa tham chiếu prefab bánh hoàn thành.");
        MeshRenderer[] renderers = cake.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers.Length < 10)
            throw new InvalidOperationException("Prefab bánh chưng thiếu các phần lá hoặc lạt.");
        foreach (MeshRenderer renderer in renderers)
            if (renderer.sharedMaterial == null)
                throw new InvalidOperationException("Thiếu vật liệu: " + renderer.name);
        Debug.Log("Validated finished cake: " + renderers.Length + " mesh renderers, linked to mat.");
    }

    private static Material SaveMaterial(string name, Color color, Texture texture, float smoothness)
    {
        string path = Art + "/Materials/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null)
                throw new InvalidOperationException("Không tìm thấy shader Lit.");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        material.color = color;
        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", texture);
        material.mainTexture = texture;
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }
}
