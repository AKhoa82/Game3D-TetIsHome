using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

// Repairs external texture links supplied with imported Game FBX sources.
// Uses the FBX's imported embedded materials; creates no .mat assets.
public sealed class ResidentialSourceMaterialImporter : AssetPostprocessor
{
    const string Root="Assets/Project/Art/Environment/ResidentialArea/Models/";
    public override uint GetVersion()=>4;
    public override int GetPostprocessOrder()=>0;
    void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips) => LinkProvidedTextures(material);
    void OnPostprocessMaterial(Material material) => LinkProvidedTextures(material);
    // FBX material-description import can replace the provisional material after
    // its callbacks. Repair the final embedded materials as well, before caching.
    void OnPostprocessModel(GameObject model)
    {
        if (!assetPath.StartsWith(Root)) return;
        var repaired = new System.Collections.Generic.HashSet<Material>();
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
                if (material != null && repaired.Add(material))
                    LinkProvidedTextures(material);
    }

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root+"ResidentialExpansion/") || !assetPath.EndsWith(".fbx")) return;
        string stem = assetPath.Substring(0, assetPath.Length - 4);
        foreach (string path in new[] { stem + ".png", stem + "_normal.png" })
            if (System.IO.File.Exists(path)) context.DependsOnSourceAsset(path);
        context.DependsOnSourceAsset("Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader");
    }

    static void UseUrpShader(Material material)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = AssetDatabase.LoadAssetAtPath<Shader>(
                "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader");
        if (shader == null)
            throw new System.InvalidOperationException("Cannot resolve URP/Lit for " + material.name);
        material.shader = shader;
    }
    void LinkProvidedTextures(Material material)
    {
        if(assetPath.StartsWith(Root+"ResidentialExpansion/") && assetPath.EndsWith(".fbx"))
        {
            string stem=assetPath.Substring(0,assetPath.Length-4);
            var color=AssetDatabase.LoadAssetAtPath<Texture2D>(stem+".png");
            if(!color)return;
            UseUrpShader(material);
            material.SetTexture("_BaseMap",color);
            material.SetColor("_BaseColor",Color.white);
            material.SetFloat("_Smoothness",.12f);
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(stem+"_normal.png");
            if(normal){material.SetTexture("_BumpMap",normal);material.EnableKeyword("_NORMALMAP");}
        }
        else if(assetPath==Root+"TropicalCottage/Meshy_AI_Tropical_Village_Cott_1005010039_texture.fbx")
        {
            string stem=Root+"TropicalCottage/Meshy_AI_Tropical_Village_Cott_1005010039_texture";
            UseUrpShader(material);
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(stem+".png"));
            material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(stem+"_normal.png"));
            material.SetColor("_BaseColor",Color.white);
            material.SetFloat("_Smoothness",.12f);
            material.EnableKeyword("_NORMALMAP");
        }
        else if(assetPath==Root+"CoconutPalm/coconut.fbx" && material.name=="date palm leaf")
        {
            UseUrpShader(material);
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"CoconutPalm/date_palm_leaf.png"));
            material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"CoconutPalm/date_palm_leaf_n.png"));
            material.SetColor("_BaseColor",Color.white);
            material.SetFloat("_AlphaClip",1);material.SetFloat("_Cutoff",.25f);material.SetFloat("_Cull",0);
            material.SetOverrideTag("RenderType","TransparentCutout");material.renderQueue=2450;
            material.EnableKeyword("_ALPHATEST_ON");material.EnableKeyword("_NORMALMAP");
        }
    }
}
