using UnityEngine;

/// <summary>Models used for both the wrapping mat and the player's hand.</summary>
public class BanhIngredientVisualLibrary : ScriptableObject
{
    [SerializeField] private GameObject leaf;
    [SerializeField] private GameObject rice;
    [SerializeField] private GameObject bean;
    [SerializeField] private GameObject pork;

    private static BanhIngredientVisualLibrary instance;

    public static GameObject Get(string itemId)
    {
        if (instance == null)
            instance = Resources.Load<BanhIngredientVisualLibrary>("BanhIngredientVisualLibrary");
        if (instance == null)
            return null;
        return itemId switch
        {
            "dong_leaf" => instance.leaf,
            "gao_nep" => instance.rice,
            "dau_xanh" => instance.bean,
            "thit_ba_chi" => instance.pork,
            _ => null
        };
    }
}
