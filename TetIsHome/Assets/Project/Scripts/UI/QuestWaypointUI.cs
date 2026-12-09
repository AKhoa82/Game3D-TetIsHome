using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Diem danh dau chi duong cho muc tieu "di den" (Reach) cua nhiem vu dang lam.
/// - targetId la ten map: tu tim ScenePortal trong map hien tai dan toi map do.
/// - targetId la zoneId: tu tim QuestZone co zoneId do.
/// Diem den trong tam nhin: ghim vang noi tren diem den kem ten + khoang cach.
/// Ngoai man hinh / sau lung: ghim nam o mep man hinh kem mui ten chi huong.
/// Tu tao khi game chay, khong can dat vao Scene.
/// </summary>
public class QuestWaypointUI : MonoBehaviour
{
    [Header("Font (de trong = font mac dinh)")]
    [SerializeField] private Font font;

    [Header("Hien thi")]
    [Tooltip("Do cao ghim noi phia tren diem den (met)")]
    [SerializeField] private float heightOffset = 2.6f;
    [Tooltip("Diem den la vung (QuestZone): lai gan hon khoang nay thi an ghim")]
    [SerializeField] private float hideDistance = 3f;
    [Tooltip("Khoang cach toi mep man hinh khi ghim nam o mep")]
    [SerializeField] private float edgeMargin = 90f;
    [SerializeField] private float fadeSeconds = 0.25f;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color LabelBack = new Color(0.05f, 0.03f, 0.02f, 0.55f);

    // Ten hien thi cua cac map
    private static readonly Dictionary<string, string> SceneNames = new Dictionary<string, string>
    {
        { "02_House", "Nhà bà" },
        { "03_ResidentialArea", "Khu dân cư" },
        { "04_Market", "Chợ Tết" },
        { "05_Suburban", "Ngoại ô" }
    };

    private RectTransform canvasRect;
    private CanvasGroup group;
    private RectTransform marker;
    private RectTransform arrow;
    private Text label;

    private Transform target;
    private ScenePortal targetPortal;
    private string targetName;
    private bool targetDirty = true;
    private bool inGameplayScene;
    private PlayerMovement player;
    private QuestManager quests;
    private bool showingMarketEvent;

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<QuestWaypointUI>() != null)
            return;

        new GameObject("QuestWaypointUI").AddComponent<QuestWaypointUI>();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);

        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        BuildUI();
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void Start()
    {
        quests = QuestManager.Instance;
        quests.OnChanged += MarkTargetDirty;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (quests != null)
            quests.OnChanged -= MarkTargetDirty;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        player = GameProgress.FindPlayer(scene);
        inGameplayScene = player != null;
        target = null;
        targetDirty = true;
        group.alpha = 0f;
    }

    private void MarkTargetDirty()
    {
        targetDirty = true;
    }

    // ------------------------------------------------------------------ tim diem den

    /// <summary>Muc tieu Reach dang mo dau tien (quest dang theo doi truoc, roi theo thu tu choi).</summary>
    private void FindTarget()
    {
        targetDirty = false;
        target = null;
        targetPortal = null;
        targetName = null;

        if (quests == null || !inGameplayScene)
            return;

        var ordered = new List<QuestProgress>();
        if (quests.Tracked != null && quests.Tracked.State == QuestState.Active)
            ordered.Add(quests.Tracked);

        foreach (var quest in QuestDatabase.AllInOrder())
        {
            var p = quests.Get(quest.id);
            if (p != null && p.State == QuestState.Active && !ordered.Contains(p))
                ordered.Add(p);
        }

        foreach (var p in ordered)
        {
            for (int i = 0; i < p.ObjectiveCount; i++)
            {
                var objective = p.Quest.objectives[i];
                if (objective.type != ObjectiveType.Reach || !p.IsObjectiveOpen(i))
                    continue;

                var found = FindDestination(objective.targetId);
                if (found == null)
                    continue;

                target = found;
                targetPortal = found.GetComponent<ScenePortal>();
                targetName = SceneNames.TryGetValue(objective.targetId, out var name)
                    ? name
                    : string.IsNullOrEmpty(objective.description) ? objective.targetId : objective.description;
                return;
            }
        }
    }

    private static Transform FindDestination(string targetId)
    {
        foreach (var portal in FindObjectsByType<ScenePortal>(FindObjectsSortMode.None))
        {
            if (portal.isActiveAndEnabled && portal.TargetSceneName == targetId)
                return portal.transform;
        }

        foreach (var zone in FindObjectsByType<QuestZone>(FindObjectsSortMode.None))
        {
            if (zone.isActiveAndEnabled && zone.ZoneId == targetId)
                return zone.transform;
        }

        return null;
    }

    // ------------------------------------------------------------------ cap nhat moi frame

    private void LateUpdate()
    {
        Transform marketTarget = MarketProtectionEvent.WaypointTarget;
        if (marketTarget != null)
        {
            target = marketTarget;
            targetPortal = null;
            targetName = MarketProtectionEvent.WaypointName;
            showingMarketEvent = true;
        }
        else if (showingMarketEvent)
        {
            showingMarketEvent = false;
            targetDirty = true;
        }

        if (targetDirty && !showingMarketEvent)
            FindTarget();

        Camera cam = Camera.main;
        bool show = inGameplayScene && target != null && player != null && cam != null && !UIState.IsMenuOpen;

        float distance = 0f;
        if (show)
        {
            Vector3 delta = target.position - player.transform.position;
            delta.y = 0f;
            distance = delta.magnitude;

            // Cong chuyen map: chi an ghim khi da hien goi y "Nhan E" (dung cach tinh cua ScenePortal)
            show = targetPortal != null
                ? Vector3.Distance(player.transform.position, target.position) > targetPortal.InteractDistance
                : distance > hideDistance;
        }

        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, step);

        if (!show)
            return;

        label.text = targetName + "  <color=#FFFFFFCC>·  " + Mathf.RoundToInt(distance) + " m</color>";
        PlaceMarker(cam, target.position + Vector3.up * heightOffset);
    }

    private void PlaceMarker(Camera cam, Vector3 worldPoint)
    {
        Vector3 screen = cam.WorldToScreenPoint(worldPoint);
        bool behind = screen.z < 0f;
        if (behind)
            screen = -screen; // sau lung camera: lat lai de chi dung huong

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);

        Rect bounds = canvasRect.rect;
        float halfW = bounds.width * 0.5f - edgeMargin;
        float halfH = bounds.height * 0.5f - edgeMargin;
        bool onScreen = !behind && Mathf.Abs(local.x) <= halfW && Mathf.Abs(local.y) <= halfH;

        // Nhun nhe len xuong cho de thay
        float bob = Mathf.Sin(Time.unscaledTime * 3f) * 6f;

        if (onScreen)
        {
            marker.anchoredPosition = local + new Vector2(0f, bob);
            arrow.gameObject.SetActive(false);
            return;
        }

        // Ghim nam o mep man hinh theo huong toi diem den
        Vector2 dir = local.sqrMagnitude > 0.01f ? local.normalized : Vector2.down;
        if (behind && Mathf.Abs(dir.y) > 0.6f)
            dir = new Vector2(Mathf.Sign(dir.x == 0f ? 1f : dir.x), -0.2f).normalized; // sau lung: chi sang hai ben

        float scale = Mathf.Min(halfW / Mathf.Max(Mathf.Abs(dir.x), 0.0001f), halfH / Mathf.Max(Mathf.Abs(dir.y), 0.0001f));
        marker.anchoredPosition = dir * scale;

        arrow.gameObject.SetActive(true);
        arrow.anchoredPosition = dir * 58f;
        arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("QuestWaypoint_Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 49; // duoi GuideHUD (50) va icon nhiem vu

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasRect = (RectTransform)canvasGO.transform;

        var markerGO = new GameObject("Marker", typeof(RectTransform));
        markerGO.transform.SetParent(canvasGO.transform, false);
        marker = (RectTransform)markerGO.transform;
        marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = new Vector2(60f, 60f);

        group = markerGO.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // Ghim vang vien toi cho noi tren moi nen
        var shadow = CreateImage("PinShadow", marker, TetUIIcons.MapPin, new Color(0.25f, 0.03f, 0.02f, 0.85f));
        Place(shadow.rectTransform, new Vector2(0f, -2f), new Vector2(58f, 58f));
        var pin = CreateImage("Pin", marker, TetUIIcons.MapPin, Gold);
        Place(pin.rectTransform, Vector2.zero, new Vector2(50f, 50f));

        // Ten noi den + khoang cach ben duoi ghim
        var labelBack = CreateImage("LabelBack", marker, TetUIIcons.RoundRect, LabelBack);
        labelBack.type = Image.Type.Sliced;
        Place(labelBack.rectTransform, new Vector2(0f, -50f), new Vector2(230f, 36f));

        var textGO = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
        textGO.transform.SetParent(labelBack.transform, false);
        label = textGO.GetComponent<Text>();
        label.font = font;
        label.fontSize = 22;
        label.fontStyle = FontStyle.Bold;
        label.color = Gold;
        label.alignment = TextAnchor.MiddleCenter;
        label.supportRichText = true;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.raycastTarget = false;
        var labelRect = (RectTransform)textGO.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        textGO.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);

        // Mui ten chi huong khi ghim nam o mep man hinh
        var arrowImage = CreateImage("Arrow", marker, TetUIIcons.ArrowUp, Gold);
        arrow = arrowImage.rectTransform;
        Place(arrow, Vector2.zero, new Vector2(30f, 30f));
        arrow.gameObject.SetActive(false);
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
