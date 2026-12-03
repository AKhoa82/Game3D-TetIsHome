using UnityEngine;

/// <summary>
/// Trang thai UI dung chung: khi co menu dang mo (tui do, pause, hoi thoai...)
/// thi camera/combat khong xu ly click chuot va phim Esc.
/// </summary>
public static class UIState
{
    private static int openMenus;
    private static int lastCloseFrame = -1;

    public static bool IsMenuOpen => openMenus > 0;

    /// <summary>
    /// true khi co menu dang mo, hoac menu vua dong trong frame nay
    /// (tranh phim Esc / click dung de dong menu bi camera xu ly them lan nua).
    /// </summary>
    public static bool BlocksGameplayInput => openMenus > 0 || Time.frameCount == lastCloseFrame;

    public static void OpenMenu()
    {
        openMenus++;
    }

    public static void CloseMenu()
    {
        if (openMenus <= 0)
            return;

        openMenus--;
        lastCloseFrame = Time.frameCount;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        openMenus = 0;
        lastCloseFrame = -1;
    }
}
