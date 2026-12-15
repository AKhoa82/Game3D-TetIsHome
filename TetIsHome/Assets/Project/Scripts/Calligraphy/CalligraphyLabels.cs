/// <summary>
/// 5 chu ong do viet. THU TU nay la thu tu dau ra cua model (tools/calligraphy/train.py dung cung thu tu).
/// </summary>
public static class CalligraphyLabels
{
    /// <summary>Ten thu muc du lieu / nhan cua model.</summary>
    public static readonly string[] Keys = { "phuc", "loc", "an", "binh", "hieu" };

    /// <summary>Chu hien cho nguoi choi viet.</summary>
    public static readonly string[] Words = { "Phúc", "Lộc", "An", "Bình", "Hiếu" };

    /// <summary>Vat pham trao khi xin chu (Item_chu_*).</summary>
    public static readonly string[] ItemIds = { "chu_phuc", "chu_loc", "chu_an", "chu_binh", "chu_hieu" };

    public static int Count => Keys.Length;

    public static int IndexOfKey(string key) => System.Array.IndexOf(Keys, key);
}
