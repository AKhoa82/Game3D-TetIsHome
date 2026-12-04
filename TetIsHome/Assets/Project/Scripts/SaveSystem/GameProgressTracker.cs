using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Chay ngam suot game: cu vai giay ghi vi tri Player khi dang dung tren mat dat
/// (tranh luu luc dang nhay / roi), va ghi lan cuoi khi thoat game.
/// </summary>
public class GameProgressTracker : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float saveInterval = 3f;

    private PlayerMovement player;
    private CharacterController controller;
    private float nextSaveAt;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        player = null;
        controller = null;
        nextSaveAt = Time.unscaledTime + saveInterval;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextSaveAt)
            return;

        nextSaveAt = Time.unscaledTime + saveInterval;

        if (CanRecord())
            GameProgress.RecordPlayer(player, false);
    }

    private void OnApplicationQuit()
    {
        if (CanRecord())
            GameProgress.RecordPlayer(player, true);
    }

    private bool CanRecord()
    {
        if (player == null)
        {
            player = GameProgress.FindPlayer(SceneManager.GetActiveScene());
            controller = player != null ? player.GetComponent<CharacterController>() : null;
        }

        if (player == null || !player.isActiveAndEnabled)
            return false;

        // Khong luu khi da guc hoac dang lo lung giua khong trung
        if (GameSession.Instance.Health <= 0)
            return false;

        return controller == null || controller.isGrounded;
    }
}
