using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class LoadingScreen : MonoBehaviour
{
    public static LoadingScreen Instance { get; private set; }

    public static bool IsLoading { get; private set; }

    [Header("Loading UI")]
    [SerializeField] private CanvasGroup loadingPanel;
    [SerializeField] private RectTransform progressFill;
    [SerializeField] private Text progressText;
    [SerializeField] private Text sceneNameText;
    [SerializeField] private Text tipText;
    [SerializeField] private Image maiFlower;

    [Header("Settings")]
    [SerializeField, Min(0.5f)] private float minimumLoadingTime = 2.4f;
    [SerializeField, Min(0f)] private float fadeDuration = 0.45f;
    [SerializeField] private float rotationSpeed = 90f;

    private const string PrefabPath = "UI/LoadingScreen";

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsLoading = false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (maiFlower != null)
        {
            maiFlower.sprite = TetUISprites.MaiFlower;
            maiFlower.preserveAspect = true;
            maiFlower.raycastTarget = false;
        }

        if (loadingPanel != null)
            loadingPanel.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsLoading = false;
        }
    }

    public static bool Load(string sceneName)
    {
        if (IsLoading)
            return false;

        if (string.IsNullOrEmpty(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                "[LoadingScreen] Invalid scene: " + sceneName);

            return false;
        }

        if (Instance == null)
        {
            GameObject prefab =
                Resources.Load<GameObject>(PrefabPath);

            if (prefab != null)
                Instantiate(prefab);
        }

        if (Instance == null ||
            Instance.loadingPanel == null ||
            Instance.progressFill == null ||
            Instance.progressText == null ||
            Instance.sceneNameText == null)
        {
            Debug.LogWarning(
                "[LoadingScreen] Missing prefab or UI references.");

            // Keep scene transitions working if UI is missing.
            SceneManager.LoadScene(
                sceneName, LoadSceneMode.Single);

            return true;
        }

        IsLoading = true;

        Instance.StartCoroutine(
            Instance.LoadSceneRoutine(sceneName));

        return true;
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        float previousTimeScale = Time.timeScale > 0f
            ? Time.timeScale : 1f;
        CursorLockMode previousCursorLock = Cursor.lockState;
        bool previousCursorVisible = Cursor.visible;
        bool activated = false;

        UIState.OpenMenu();

        try
        {
            // Pause the old map while loading.
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;

            loadingPanel.gameObject.SetActive(true);
            loadingPanel.alpha = 1f;
            loadingPanel.blocksRaycasts = true;

            sceneNameText.text = "Đang chuẩn bị " + GetDisplayName(sceneName);

            if (tipText != null)
                tipText.text = GetRandomTip();

            UpdateProgress(0f);

            float startTime = Time.realtimeSinceStartup;

            // Let the loading canvas render first.
            yield return null;
            yield return null;

            AsyncOperation operation =
                SceneManager.LoadSceneAsync(
                    sceneName, LoadSceneMode.Single);

            if (operation == null)
                yield break;

            operation.allowSceneActivation = false;

            float displayedProgress = 0f;
            float presentationTime = Mathf.Max(0.5f, minimumLoadingTime);

            while (operation.progress < 0.9f ||
                   Time.realtimeSinceStartup - startTime
                   < presentationTime || displayedProgress < 0.95f)
            {
                // Unity often reaches 0.9 in one frame. Display a bounded,
                // monotonic approach instead of copying that jump to the UI.
                float target = Mathf.Clamp01(operation.progress / 0.9f) * 0.95f;
                displayedProgress = AdvanceProgress(displayedProgress, target,
                    Time.unscaledDeltaTime, presentationTime);
                UpdateProgress(displayedProgress);

                yield return null;
            }

            sceneNameText.text =
                "Đang vào " + GetDisplayName(sceneName) + "...";

            // Restore normal time before activating the new map.
            Time.timeScale = previousTimeScale;
            operation.allowSceneActivation = true;

            while (!operation.isDone)
                yield return null;
            activated = true;

            // The last 5% is shown only after activation really completes.
            while (displayedProgress < 1f)
            {
                displayedProgress = AdvanceProgress(displayedProgress, 1f,
                    Time.unscaledDeltaTime, 0.4f);
                UpdateProgress(displayedProgress);
                yield return null;
            }

            sceneNameText.text = "Đã sẵn sàng · " + GetDisplayName(sceneName);
            yield return new WaitForSecondsRealtime(0.2f);

            // Fade out using unscaled time.
            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;

                loadingPanel.alpha = Mathf.Lerp(
                    1f, 0f,
                    Mathf.Clamp01(elapsed / fadeDuration));

                yield return null;
            }
        }
        finally
        {
            Time.timeScale = previousTimeScale;

            loadingPanel.alpha = 0f;
            loadingPanel.blocksRaycasts = false;
            loadingPanel.gameObject.SetActive(false);

            UIState.CloseMenu();
            IsLoading = false;
            if (!UIState.IsMenuOpen)
            {
                bool map = activated && GameProgress.SceneHasPlayer(SceneManager.GetActiveScene());
                Cursor.lockState = activated ? (map ? CursorLockMode.Locked : CursorLockMode.None) : previousCursorLock;
                Cursor.visible = activated ? !map : previousCursorVisible;
            }
        }
    }

    private static float AdvanceProgress(float current, float target, float deltaTime, float duration)
    {
        // A long import/activation frame must not make the counter catch up
        // instantaneously. Keep visible increments small even after a stall.
        float step = Mathf.Clamp(deltaTime, 0f, 0.05f) / Mathf.Max(0.1f, duration);
        return Mathf.MoveTowards(current, Mathf.Max(current, Mathf.Clamp01(target)), step);
    }

    private void Update()
    {
        if (!IsLoading)
            return;

        // Keep raw mouse input from reaching combat behind the loading overlay.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
        if (maiFlower == null) return;

        maiFlower.rectTransform.Rotate(
            0f, 0f,
            -rotationSpeed * Time.unscaledDeltaTime);
    }

    private void UpdateProgress(float value)
    {
        value = Mathf.Clamp01(value);

        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(value, 1f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;

        progressText.text =
            Mathf.FloorToInt(value * 100f) + "%";
    }

    private string GetDisplayName(string sceneName)
    {
        switch (sceneName)
        {
            case "01_Intro":
                return "Màn hình chính";

            case "02_House":
                return "Nhà bà";

            case "03_ResidentialArea":
                return "Khu dân cư";

            case "MapCho":
                return "Chợ Tết";

            case "05_Suburban":
                return "Ngoại ô";

            case "06_FinalDefense":
                return "Sân đình";

            case "07_Ending":
                return "Đêm giao thừa";

            default:
                return sceneName;
        }
    }

    private string GetRandomTip()
    {
        string[] tips =
        {
            "Nhấn E khi đứng gần cổng để chuyển khu vực.",
            "Nhấn F để nhặt vật phẩm.",
            "Nhấn I để mở túi đồ.",
            "Hãy giúp đỡ người dân và chuẩn bị một cái Tết thật trọn vẹn.",
            "Thu thập nguyên liệu để chuẩn bị bánh chưng cùng bà.",
            "Đi xa đến đâu, Tết vẫn là dịp để trở về nhà.",
            "Mỗi việc tốt đều góp phần mang niềm vui trở lại ngôi làng."
        };

        return tips[Random.Range(0, tips.Length)];
    }
}
