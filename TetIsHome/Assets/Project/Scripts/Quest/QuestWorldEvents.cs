using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Noi nhiem vu voi nhung gi dang xay ra trong game, khong can dat component vao map:
/// - Vao mot map co Player: tu nhan cac quest autoStart, bao muc tieu Reach (targetId = ten Scene).
/// - Duoi duoc chuot trong nha ba: bao muc tieu Defeat "chuot".
/// </summary>
public static class QuestWorldEvents
{
    public const string RatTargetId = "chuot";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        HouseRatAI.AnyDrivenAway -= OnRatDrivenAway;
        HouseRatAI.AnyDrivenAway += OnRatDrivenAway;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!GameProgress.SceneHasPlayer(scene))
            return;

        var quests = QuestManager.Instance;
        quests.StartAvailableQuests();
        quests.Report(ObjectiveType.Reach, scene.name);
    }

    private static void OnRatDrivenAway(HouseRatAI rat)
    {
        QuestManager.Instance.Report(ObjectiveType.Defeat, RatTargetId);
    }
}
