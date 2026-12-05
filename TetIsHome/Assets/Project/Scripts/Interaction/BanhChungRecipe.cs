/// <summary>The exact order of ingredients for one wrapped cake.</summary>
public static class BanhChungRecipe
{
    public const int CakesForQuest = 5;
    public const int LeavesPerCake = 2;
    public const int RicePerCake = 2;
    public const int BeansPerCake = 2;
    public const int PorkPerCake = 2;
    public const string WrappedEvent = "banh_da_goi";
    public const string LeafPlacedEvent = "la_dong_da_dat";

    public static bool IsIngredient(string itemId) => itemId == "dong_leaf" ||
        itemId == "gao_nep" || itemId == "dau_xanh" || itemId == "thit_ba_chi";

    public static readonly string[] StepItems =
    {
        "dong_leaf", "dong_leaf",
        "gao_nep", "dau_xanh",
        "thit_ba_chi", "thit_ba_chi",
        "dau_xanh", "gao_nep"
    };

    public static readonly string[] StepNames =
    {
        "lá dong thứ nhất", "lá dong thứ hai",
        "phần gạo thứ nhất", "phần đậu thứ nhất",
        "miếng thịt thứ nhất", "miếng thịt thứ hai",
        "phần đậu thứ hai", "phần gạo thứ hai"
    };
}
