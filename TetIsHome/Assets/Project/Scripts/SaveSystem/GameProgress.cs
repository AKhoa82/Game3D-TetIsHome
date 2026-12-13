using System;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class ProgressSaveData
{
    public int version = 2;
    public string lastScene;

    [Tooltip("Da ghi duoc vi tri cua Player trong lastScene chua")]
    public bool hasPosition;
    public Vector3 position;
    public float rotationY;
}

/// <summary>
/// Tien trinh chung cua van choi, dung cho nut "Choi tiep":
/// map dang choi + vi tri va huong quay cua Player luc dung lai.
/// - Vao mot map co Player: ghi ten map.
/// - Trong luc choi: cu vai giay ghi lai vi tri (chi khi dung tren mat dat), va ghi khi thoat game.
/// - "Choi tiep": PrepareContinue() roi nap map, Player duoc dat lai dung cho cu.
/// </summary>
public static class GameProgress
{
    public const string SaveKey = "progress";

    private static ProgressSaveData current;
    private static ProgressSaveData pendingRestore;

    /// <summary>Co du lieu de "Choi tiep" khong.</summary>
    public static bool HasSave => SaveSystem.Exists(SaveKey) || SaveSystem.Exists(InventoryManager.SaveKey) ||
                                  SaveSystem.Exists(QuestManager.SaveKey) || SaveSystem.Exists(GameSession.SaveKey);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        current = null;
        pendingRestore = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateTracker()
    {
        if (UnityEngine.Object.FindFirstObjectByType<GameProgressTracker>() != null)
            return;

        var go = new GameObject("GameProgressTracker");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<GameProgressTracker>();
    }

    /// <summary>
    /// Goi truoc khi nap map cua nut "Choi tiep": khi map do nap xong, Player duoc dat lai vi tri da luu.
    /// Tra ve ten map can nap (null neu chua co du lieu).
    /// </summary>
    public static string PrepareContinue()
    {
        WorldState.PrepareContinue();
        GameSession.RestoreForContinue();
        pendingRestore = SaveSystem.TryLoad(SaveKey, out ProgressSaveData data) ? data : null;
        return pendingRestore?.lastScene;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        var restore = pendingRestore;
        pendingRestore = null;

        if (!SceneHasPlayer(scene))
            return;

        if (restore != null && restore.lastScene == scene.name && restore.hasPosition && TryPlacePlayer(scene, restore))
        {
            current = restore;
        }
        else
        {
            // Vao map moi (hoac khong dat lai duoc): vi tri se duoc ghi sau vai giay choi
            current = new ProgressSaveData { lastScene = scene.name };
        }

        SaveSystem.Save(SaveKey, current);
    }

    /// <summary>Dat Player ve vi tri da luu (tat CharacterController trong luc dich chuyen).</summary>
    private static bool TryPlacePlayer(Scene scene, ProgressSaveData data)
    {
        var player = FindPlayer(scene);
        if (player == null)
            return false;

        var controller = player.GetComponent<CharacterController>();
        if (controller != null)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(data.position, Quaternion.Euler(0f, data.rotationY, 0f));

        if (controller != null)
            controller.enabled = true;

        player.ResetVerticalVelocity();
        return true;
    }

    /// <summary>Ghi vi tri hien tai cua Player (GameProgressTracker goi dinh ky va khi thoat game).</summary>
    internal static void RecordPlayer(PlayerMovement player, bool force)
    {
        if (current == null || player == null || player.gameObject.scene.name != current.lastScene)
            return;

        Vector3 position = player.transform.position;
        float rotationY = player.transform.eulerAngles.y;

        bool moved = !current.hasPosition ||
                     (position - current.position).sqrMagnitude > 0.04f ||
                     Mathf.Abs(Mathf.DeltaAngle(rotationY, current.rotationY)) > 5f;
        if (!moved && !force)
            return;

        current.hasPosition = true;
        current.position = position;
        current.rotationY = rotationY;
        SaveSystem.Save(SaveKey, current);
    }

    internal static PlayerMovement FindPlayer(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var player = root.GetComponentInChildren<PlayerMovement>(true);
            if (player != null)
                return player;
        }

        return null;
    }

    /// <summary>Map co Player (map choi that, khong phai menu / intro).</summary>
    public static bool SceneHasPlayer(Scene scene)
    {
        return FindPlayer(scene) != null;
    }

    /// <summary>
    /// Bat dau van moi: xoa moi file luu, lam trong tui do, xoa tien do nhiem vu, Niem Tin ve diem dau,
    /// va reset GameSession ve HP = 100, Stamina = 100, Coins = 100.
    /// </summary>
    public static void StartNewGame()
    {
        current = null;
        pendingRestore = null;

        GameSession.ResetForNewGame();
        SaveSystem.DeleteAll();
        foreach (var bush in UnityEngine.Object.FindObjectsByType<RegrowingDongLeafBush>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            bush.ResetForNewGame();
        MarketProtectionEvent.ResetForNewGame();
        IngredientPreparationState.ResetForNewGame();
        WorldState.ResetForNewGame();
        InventoryManager.Instance.DeleteSave();
        QuestManager.Instance.DeleteSave();
        VillageTrustManager.Instance.ResetToStart();
        DayNightManager.Instance.ResetToStart();
        EndingManager.ResetForNewGame();

        // Cap 100 xu khoi dau cho nguoi choi
        GameSession.Instance.AddCoins(100);

        // Luu so xu khoi dau
        GameSession.Instance.SaveToDisk();
    }
}
