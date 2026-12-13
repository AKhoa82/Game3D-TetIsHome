using UnityEngine;

public class MatRollHandle : Interactable
{
    private MatPlacementSpot spot;
    private GameObject pendingPlayer;
    private bool confirming;
    private CursorLockMode previousLock;
    private bool previousCursorVisible;
    private float previousTimeScale;
    private PlayerMovement pendingMovement;
    private bool movementWasLocked;
    private Collider targetCollider;
    private PlayerSeating playerSeating;
    private GUIStyle messageStyle;

    public void Initialize(MatPlacementSpot owner)
    {
        spot = owner;
        targetCollider = GetComponent<Collider>();
        playerSeating = FindFirstObjectByType<PlayerSeating>();
    }

    private void Update()
    {
        if (targetCollider == null) return;
        if (playerSeating == null)
            playerSeating = FindFirstObjectByType<PlayerSeating>();

        // Khi đang ngồi, trả vùng nhìn về collider G của chỗ ngồi.
        // Khi đứng, vùng E phủ đúng khung chiếu để không phải ngắm lệch mép.
        targetCollider.enabled = playerSeating == null || !playerSeating.IsSitting;
    }

    public override KeyCode InteractionKey => KeyCode.E;
    public override string GetPrompt() => "Cuộn chiếu";

    public override void Interact(GameObject player)
    {
        if (spot == null || player == null || confirming) return;
        if (player.GetComponent<PlayerSeating>()?.IsSitting == true || IngredientSetPickup.IsCarried)
        {
            spot.TryRoll(player);
            return;
        }
        if (!spot.HasIngredientsToLose())
        {
            spot.TryRoll(player);
            return;
        }
        confirming = true;
        pendingPlayer = player;
        previousLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousTimeScale = Time.timeScale;
        pendingMovement = player.GetComponent<PlayerMovement>();
        movementWasLocked = pendingMovement != null && pendingMovement.IsMovementLocked;
        pendingMovement?.SetMovementLocked(true);
        UIState.OpenMenu();
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnGUI()
    {
        if (!confirming) return;
        float width = Mathf.Min(Screen.width - 24f, 470f);
        var rect = new Rect((Screen.width - width) * 0.5f,
            (Screen.height - 160f) * 0.5f, width, 160f);
        GUI.Box(rect, GUIContent.none);
        if (messageStyle == null)
            messageStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontSize = 17
            };
        GUI.Label(new Rect(rect.x + 18f, rect.y + 16f, rect.width - 36f, 80f),
            "Dọn chiếu sẽ làm mất nguyên liệu còn lại, bánh đang gói dở và bánh hỏng.\nBạn có chắc muốn cuộn chiếu không?",
            messageStyle);
        if (GUI.Button(new Rect(rect.x + 25f, rect.y + 105f, 175f, 38f), "Hủy"))
            CloseConfirm();
        if (GUI.Button(new Rect(rect.xMax - 200f, rect.y + 105f, 175f, 38f), "Cuộn chiếu"))
        {
            var player = pendingPlayer;
            CloseConfirm();
            if (spot != null) spot.TryRoll(player);
        }
    }

    private void CloseConfirm()
    {
        if (!confirming) return;
        confirming = false;
        pendingPlayer = null;
        UIState.CloseMenu();
        if (pendingMovement != null) pendingMovement.SetMovementLocked(movementWasLocked);
        pendingMovement = null;
        if (!UIState.IsMenuOpen)
        {
            Time.timeScale = previousTimeScale;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursorVisible;
        }
    }

    private void OnDestroy()
    {
        CloseConfirm();
    }
}
