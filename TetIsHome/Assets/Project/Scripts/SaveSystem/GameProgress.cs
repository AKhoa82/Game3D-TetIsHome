using System;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class ProgressSaveData
{
    public int version = 1;
    public string lastScene;
}

/// <summary>
/// Tien trinh chung cua van choi: map choi gan nhat (cho nut "Choi tiep") va bat dau van moi.
/// Tu ghi lai ten map moi khi vao mot map co Player.
/// </summary>
public static class GameProgress
{
    public const string SaveKey = "progress";

    /// <summary>Co du lieu de "Choi tiep" khong.</summary>
    public static bool HasSave => SaveSystem.Exists(SaveKey) || SaveSystem.Exists(InventoryManager.SaveKey);

    /// <summary>Map choi gan nhat, null neu chua co.</summary>
    public static string LastScene =>
        SaveSystem.TryLoad(SaveKey, out ProgressSaveData data) ? data.lastScene : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !SceneHasPlayer(scene))
            return;

        SaveSystem.Save(SaveKey, new ProgressSaveData { lastScene = scene.name });
    }

    private static bool SceneHasPlayer(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<PlayerMovement>(true) != null)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Bat dau van moi: xoa moi file luu, lam trong tui do, xoa tien do nhiem vu,
    /// va bo GameSession cu (mau/the luc/xu se ve mac dinh khi GameSession duoc tao lai).
    /// </summary>
    public static void StartNewGame()
    {
        SaveSystem.DeleteAll();
        InventoryManager.Instance.DeleteSave();
        QuestManager.Instance.ResetAll();

        var session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
        if (session != null)
            UnityEngine.Object.Destroy(session.gameObject);
    }
}
