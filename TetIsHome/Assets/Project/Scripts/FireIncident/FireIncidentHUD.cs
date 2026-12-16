using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class FireIncidentHUD : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject statusPanel;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private Slider timerProgressBar;
    [SerializeField] private TMP_Text fireCountText;
    [SerializeField] private TMP_Text waterStatusText;
    [SerializeField] private TMP_Text npcStatusText;

    [Header("Timer Settings")]
    [SerializeField] private float warningTime = 30f;

    [SerializeField]
    private Color warningColor =
        new Color32(255, 85, 85, 255);

    private Color normalTimerColor = Color.white;

    private void Awake()
    {
        if (timerText != null)
            normalTimerColor = timerText.color;

        SetVisible(false);
    }

    public void SetEvacuationStatus(bool waiting)
    {
        if (npcStatusText != null) npcStatusText.text = waiting
            ? "Người dân: Chờ đường"
            : "Người dân: Đang sơ tán";
    }
    public void SetResidentProgress(int safe, int total, int evacuating)
    {
        if (npcStatusText == null) return;
        npcStatusText.enableAutoSizing = true;
        npcStatusText.fontSizeMin = 14;
        npcStatusText.fontSizeMax = 20;
        npcStatusText.text = "Người dân: " + safe + "/" + total +
            (evacuating > 0 ? "\nĐang sơ tán: " + evacuating : "");
    }

    public void SetVisible(bool visible)
    {
        if (statusPanel != null)
            statusPanel.SetActive(visible);
    }

    public void UpdateStatus(
        float remainingTime,
        float totalTime,
        int burningCount,
        bool hasWater,
        bool npcRescued)
    {
        remainingTime = Mathf.Max(0f, remainingTime);

        int seconds = Mathf.CeilToInt(remainingTime);
        int minutes = seconds / 60;
        int secondsLeft = seconds % 60;

        if (timerText != null)
        {
            timerText.text =
                $"{minutes:00}:{secondsLeft:00}";

            timerText.color = remainingTime <= warningTime
                ? warningColor
                : normalTimerColor;
        }

        if (timerProgressBar != null)
        {
            timerProgressBar.minValue = 0f;
            timerProgressBar.maxValue =
                Mathf.Max(1f, totalTime);

            timerProgressBar.SetValueWithoutNotify(
                remainingTime
            );
        }

        if (fireCountText != null)
        {
            fireCountText.text =
                $"Điểm đang cháy: {burningCount}";
        }

        if (waterStatusText != null)
        {
            waterStatusText.text =
                $"Nước: {(hasWater ? "1/1" : "0/1")}";
        }

        if (npcStatusText != null)
        {
            npcStatusText.text = npcRescued
                ? "Người dân: Đã an toàn"
                : "Người dân: Cần cứu";
        }
    }
}
