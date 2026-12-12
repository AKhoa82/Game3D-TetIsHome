using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Nhan vat dung yen cho canh ket thuc (07_Ending): chi co model + Animator (Idle), khong co NPCController,
// khong ghi lai file Animator / material nao (dung file san co).
public static partial class NpcSetupTools
{
    /// <summary>
    /// Tao nhan vat dung yen. prefix = ten thu muc model (vd "BeDiCho"), variant = mau ao ("Do", "Hong"...; null = ao goc).
    /// Tra ve null neu chua co model.
    /// </summary>
    internal static GameObject CreateStillCharacter(string prefix, string variant, Scene scene)
    {
        var character = AllCharacters.FirstOrDefault(c => c.Prefix == prefix);
        if (character == null || !character.Exists)
        {
            Debug.LogWarning("[Ending] Chua co nhan vat " + prefix);
            return null;
        }

        var root = new GameObject(character.DisplayName + " (" + prefix + ")");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.localScale = Vector3.one * NpcSizeScale;

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(character.ModelPath);
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        visual.name = "Model";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;

        Material material = null;
        if (!string.IsNullOrEmpty(variant))
            material = AssetDatabase.LoadAssetAtPath<Material>(character.VariantMaterialPath(variant));
        if (material == null)
            material = AssetDatabase.LoadAssetAtPath<Material>(character.MaterialPath);
        if (material != null)
        {
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
        }

        FitVisual(visual.transform, root.transform, character.Height * NpcSizeScale);

        var animator = visual.GetComponent<Animator>();
        if (animator == null)
            animator = visual.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(character.ControllerPath);
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(character.ModelPath).OfType<Avatar>().FirstOrDefault();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return root;
    }
}
