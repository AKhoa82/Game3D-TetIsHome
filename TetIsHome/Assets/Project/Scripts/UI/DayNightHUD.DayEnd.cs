using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Cho chuyen ngay bot cut:
/// - 20:30 (DayNightManager.OnDuskWarning, 30 phut truoc gio het ngay 21:00): "con 30 phut nua la het ngay"
///   kem so viec chinh con lai. 30 Tet: giao thua luon la 23:59 -> bao luc 23:29 "con 30 phut nua la giao thua".
/// - 30 Tet, 21:00 da xong het viec (OnEveFastForward): chu lon "DA XONG HET VIEC - Cung cho giao thua" roi tua toi 23:59.
/// - Het ngay SOM vi da xong viec (OnDayEnding truoc gio het ngay): chu lon "VIEC HOM NAY DA XONG" luc tua toi dem.
///   Het ngay dung gio 21:00 thi khong hien chu nay (man den + bang tong ket den ngay).
/// - Man den (OnNightFallen): bang tong ket ngay (viec da xong / con dang do / Niem Tin hom nay),
///   giu man den (HoldAtNight) toi khi nguoi choi bam phim, roi moi sang ngay moi.
/// </summary>
public partial class DayNightHUD
{
    private const float NoticeSeconds = 5f;
    private const float SummaryMinSeconds = 1.2f; // tranh bam nham phim dang giu (vd dang chay) bo qua bang
    private const int MaxListed = 6;

    private static readonly Color GoodColor = new Color(0.55f, 0.9f, 0.5f, 1f);
    private static readonly Color BadColor = new Color(1f, 0.5f, 0.42f, 1f);

    private CanvasGroup noticeGroup;
    private Text noticeText;
    private Coroutine noticeRoutine;

    private CanvasGroup summaryGroup;
    private Text summaryTitle;
    private Text summaryBody;
    private Text summaryHint;
    private bool summaryOpen;
    private float summaryOpenedAt;

    // Sang ngay moi luon thuc day o nha ba: bam phim o bang tong ket ma dang o map khac
    // thi giu man den, nap 02_House, nap xong moi sang ngay.
    private const string HomeSceneName = "02_House";
    private const float GoHomeTimeout = 30f;
    private bool goingHome;
    private float goingHomeSince;

    // Viec xong / Niem Tin doi trong ngay: nghe su kien, xoa luc sang ngay moi
    // (khong luu file: nap game giua ngay thi chi tinh tu luc nap)
    private readonly List<string> doneToday = new List<string>();
    private readonly List<(int delta, string reason)> trustToday = new List<(int, string)>();
    private QuestManager hookedQuests;
    private VillageTrustManager hookedTrust;

    private void HookDayEnd()
    {
        clock.OnDuskWarning += HandleDuskWarning;
        clock.OnDayEnding += HandleDayEnding;
        clock.OnNightFallen += HandleNightFallen;
        clock.OnEveFastForward += HandleEveFastForward;
        hookedQuests = QuestManager.Instance;
        hookedQuests.OnQuestCompleted += HandleQuestCompleted;
        hookedTrust = VillageTrustManager.Instance;
        hookedTrust.OnChanged += HandleTrustChanged;
    }

    private void UnhookDayEnd()
    {
        if (clock != null)
        {
            clock.OnDuskWarning -= HandleDuskWarning;
            clock.OnDayEnding -= HandleDayEnding;
            clock.OnNightFallen -= HandleNightFallen;
            clock.OnEveFastForward -= HandleEveFastForward;
        }
        if (hookedQuests != null)
            hookedQuests.OnQuestCompleted -= HandleQuestCompleted;
        if (hookedTrust != null)
            hookedTrust.OnChanged -= HandleTrustChanged;
        if (summaryOpen)
            CloseSummary();
    }

    private void TakeDaySnapshot()
    {
        doneToday.Clear();
        trustToday.Clear();
    }

    private void HandleQuestCompleted(QuestProgress q)
    {
        if (q?.Quest != null && !doneToday.Contains(q.Quest.Title))
            doneToday.Add(q.Quest.Title);
    }

    private void HandleTrustChanged(int value, int delta, string reason)
    {
        if (delta != 0)
            trustToday.Add((delta, reason));
    }

    // ------------------------------------------------------------------ 30 phut truoc khi het ngay

    private void HandleDuskWarning(int day)
    {
        int left = MainQuestsLeft().Count;
        bool eve = day >= DayNightManager.LastDay;
        string head = eve
            ? "Còn khoảng 30 phút nữa là giao thừa"
            : "Đã khuya, còn khoảng 30 phút nữa là hết ngày";
        string tail = left > 0
            ? "<color=#FFB08A>Còn " + left + " việc chưa xong" + (eve ? ", tới giao thừa chưa xong sẽ bị trừ Niềm Tin" : "") + "</color>"
            : "<color=#9BE58A>" + (eve ? "Đã xong hết việc" : "Việc hôm nay đã xong") + "</color>";
        ActionSfx.Play(ActionSound.DuskWarning);
        ShowNotice("<b>" + head + "</b>\n<size=18>" + tail + "</size>");
    }

    /// <summary>Viec chinh (khong tuy chon) dang lam do.</summary>
    private static List<QuestProgress> MainQuestsLeft() =>
        QuestManager.Instance.GetQuests(QuestState.Active)
            .Where(q => q?.Quest != null && !q.Quest.optional).ToList();

    private void ShowNotice(string text)
    {
        noticeText.text = text;
        if (noticeRoutine != null)
            StopCoroutine(noticeRoutine);
        if (isActiveAndEnabled)
            noticeRoutine = StartCoroutine(PlayNotice());
    }

    private IEnumerator PlayNotice()
    {
        while (!inGameplayScene || UIState.IsMenuOpen)
            yield return null;

        float t = 0f;
        while (t < NoticeSeconds)
        {
            t += Time.unscaledDeltaTime;
            float k = t / NoticeSeconds;
            noticeGroup.alpha = k < 0.08f ? k / 0.08f : 1f - Mathf.Clamp01((k - 0.8f) / 0.2f);
            yield return null;
        }
        noticeGroup.alpha = 0f;
        noticeRoutine = null;
    }

    // ------------------------------------------------------------------ 30 Tet xong het viec

    private void HandleEveFastForward()
    {
        ShowBanner("ĐÃ XONG HẾT VIỆC", "Cả nhà quây quần chờ giao thừa");
    }

    // ------------------------------------------------------------------ het ngay

    private void HandleDayEnding(int day)
    {
        if (noticeRoutine != null)
        {
            StopCoroutine(noticeRoutine);
            noticeRoutine = null;
            noticeGroup.alpha = 0f;
        }

        // Het dung gio: man den + tong ket (hoac banner giao thua) ngay sau do, khong chen them chu
        if (clock.Minutes >= clock.DayEndMinutes(day) - 1f)
            return;

        string subtitle = day >= DayNightManager.LastDay
            ? "Cả làng chuẩn bị đón giao thừa"
            : "Trời tối dần, hết ngày " + DayNightManager.DayLabel(day);
        ShowBanner("VIỆC HÔM NAY ĐÃ XONG", subtitle);
    }

    // ------------------------------------------------------------------ man den: tong ket ngay

    private void HandleNightFallen(int day)
    {
        if (!inGameplayScene || summaryOpen)
            return;

        summaryTitle.text = ("Hết ngày " + DayNightManager.DayLabel(day)).ToUpperInvariant();
        summaryBody.text = BuildSummary(day);
        summaryHint.text = NeedGoHome()
            ? "Nhấn phím bất kỳ để về nhà bà nghỉ"
            : "Nhấn phím bất kỳ để sang ngày mới";
        summaryGroup.alpha = 0f;
        summaryGroup.gameObject.SetActive(true);
        summaryOpen = true;
        summaryOpenedAt = Time.unscaledTime;
        clock.HoldAtNight = true;
        UIState.OpenMenu();
        ActionSfx.Play(ActionSound.DaySummary);
    }

    private string BuildSummary(int day)
    {
        var quests = QuestManager.Instance;
        var sb = new StringBuilder();

        var done = doneToday.ToList();
        sb.Append("<color=#FFD96B><b>Đã làm xong hôm nay</b></color>\n");
        AppendList(sb, done, "<color=#9BE58A>•</color> ", "<i>Hôm nay chưa xong việc nào</i>");

        var left = quests.GetQuests(QuestState.Active)
            .Where(q => q?.Quest != null)
            .OrderBy(q => q.Quest.optional)
            .Select(q => q.Quest.Title + (q.Quest.optional ? " <size=16><color=#FFFFFF88>(tùy chọn)</color></size>" : ""))
            .ToList();
        sb.Append("\n<color=#FFD96B><b>Còn dang dở</b></color>\n");
        AppendList(sb, left, "• ", "<i>Không còn việc nào</i>");
        if (left.Count > 0)
            sb.Append("<size=17><color=#FFFFFFAA>Có thể làm tiếp vào ngày mai. Tới giao thừa vẫn chưa xong sẽ bị trừ Niềm Tin.</color></size>\n");

        var trust = VillageTrustManager.Instance;
        int delta = trustToday.Sum(c => c.delta);
        int trustAtDayStart = trust.Value - delta;
        string color = delta > 0 ? "#9BE58A" : delta < 0 ? "#FF8A6B" : "#FFFFFFCC";
        sb.Append("\n<color=#FFD96B><b>Niềm Tin của làng</b></color>  <color=" + color + "><b>" +
                  (delta > 0 ? "+" : "") + delta + "</b></color>  <color=#FFFFFF99>(" + trustAtDayStart + " → " + trust.Value + ")</color>\n");
        var reasons = trustToday
            .Where(c => !string.IsNullOrEmpty(c.reason))
            .Select(c => "<color=" + (c.delta > 0 ? "#9BE58A" : "#FF8A6B") + ">" + (c.delta > 0 ? "+" : "") + c.delta + "</color> " + c.reason)
            .ToList();
        if (reasons.Count > 0)
            AppendList(sb, reasons, "", null, 17);

        return sb.ToString().TrimEnd('\n');
    }

    private static void AppendList(StringBuilder sb, List<string> items, string bullet, string empty, int size = 20)
    {
        if (items.Count == 0)
        {
            if (empty != null)
                sb.Append(empty).Append('\n');
            return;
        }
        string open = size != 20 ? "<size=" + size + ">" : "";
        string close = size != 20 ? "</size>" : "";
        foreach (var item in items.Take(MaxListed))
            sb.Append(open).Append(bullet).Append(item).Append(close).Append('\n');
        if (items.Count > MaxListed)
            sb.Append(open).Append("<color=#FFFFFF99>… và ").Append(items.Count - MaxListed).Append(" việc khác</color>").Append(close).Append('\n');
    }

    private void UpdateDayEnd()
    {
        if (!summaryOpen)
            return;

        // Bi doi trang thai tu ngoai (New Game, nap file...) thi dong bang, khong giu man den nua
        if (clock.CurrentPhase != DayNightManager.Phase.Sleep)
        {
            CloseSummary();
            return;
        }

        if (goingHome)
        {
            // Nap xong nha ba (hoac nap loi / qua lau) -> tha man den cho sang ngay moi
            bool arrived = !LoadingScreen.IsLoading && SceneManager.GetActiveScene().name == HomeSceneName;
            if (arrived || Time.unscaledTime - goingHomeSince > GoHomeTimeout)
                CloseSummary();
            return;
        }

        float shown = Time.unscaledTime - summaryOpenedAt;
        summaryGroup.alpha = Mathf.Clamp01(shown / 0.4f);
        summaryHint.color = new Color(1f, 1f, 1f, shown < SummaryMinSeconds ? 0f : 0.55f + 0.35f * Mathf.Sin(shown * 3f));
        if (shown >= SummaryMinSeconds && ContinuePressed())
        {
            if (NeedGoHome())
                StartGoingHome();
            else
                CloseSummary();
        }
    }

    private static bool NeedGoHome() =>
        SceneManager.GetActiveScene().name != HomeSceneName &&
        Application.CanStreamedLevelBeLoaded(HomeSceneName);

    private void StartGoingHome()
    {
        summaryTitle.text = "VỀ NHÀ BÀ…";
        summaryBody.text = "";
        summaryHint.text = "";
        goingHome = true;
        goingHomeSince = Time.unscaledTime;
        if (!LoadingScreen.Load(HomeSceneName))
            CloseSummary(); // khong nap duoc: sang ngay moi tai cho, khong ket man den
    }

    private static bool ContinuePressed()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        var gamepad = Gamepad.current;
        return (keyboard != null && keyboard.anyKey.wasPressedThisFrame) ||
               (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) ||
               (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame));
    }

    private void CloseSummary()
    {
        goingHome = false;
        summaryOpen = false;
        summaryGroup.alpha = 0f;
        summaryGroup.gameObject.SetActive(false);
        if (clock != null)
            clock.HoldAtNight = false;
        UIState.CloseMenu();
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildDayEndUI(Transform hudCanvas, Transform fadeCanvas)
    {
        // Thong bao nho giua tren man hinh
        var notice = new GameObject("DuskNotice", typeof(RectTransform));
        notice.transform.SetParent(hudCanvas, false);
        var noticeRect = (RectTransform)notice.transform;
        noticeRect.anchorMin = noticeRect.anchorMax = new Vector2(0.5f, 1f);
        noticeRect.pivot = new Vector2(0.5f, 1f);
        noticeRect.anchoredPosition = new Vector2(0f, -110f);
        noticeRect.sizeDelta = new Vector2(620f, 74f);
        noticeGroup = notice.AddComponent<CanvasGroup>();
        noticeGroup.alpha = 0f;
        noticeGroup.blocksRaycasts = false;
        var noticeBack = CreateImage("Panel", notice.transform, TetUIIcons.RoundRect, new Color(0.05f, 0.03f, 0.02f, 0.72f));
        noticeBack.type = Image.Type.Sliced;
        Stretch(noticeBack.rectTransform);
        var noticeOutline = CreateImage("Outline", notice.transform, TetUIIcons.RoundRectOutline, PanelOutline);
        noticeOutline.type = Image.Type.Sliced;
        Stretch(noticeOutline.rectTransform);
        noticeText = CreateText("Text", notice.transform, 22, Color.white, TextAnchor.MiddleCenter);
        Stretch(noticeText.rectTransform);
        noticeText.lineSpacing = 1.1f;

        // Bang tong ket tren man den (cung canvas voi man den, ve sau no)
        var summary = new GameObject("DaySummary", typeof(RectTransform));
        summary.transform.SetParent(fadeCanvas, false);
        var rect = (RectTransform)summary.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(860f, 640f);
        summaryGroup = summary.AddComponent<CanvasGroup>();
        summaryGroup.alpha = 0f;
        summaryGroup.blocksRaycasts = false;

        summaryTitle = CreateText("Title", summary.transform, 52, Gold, TextAnchor.UpperCenter);
        summaryTitle.fontStyle = FontStyle.Bold;
        var titleRect = summaryTitle.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = Vector2.one;
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.sizeDelta = new Vector2(0f, 70f);
        titleRect.anchoredPosition = Vector2.zero;
        summaryTitle.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);

        var line = CreateImage("Line", summary.transform, null, new Color(1f, 0.85f, 0.42f, 0.4f));
        var lineRect = line.rectTransform;
        lineRect.anchorMin = lineRect.anchorMax = new Vector2(0.5f, 1f);
        lineRect.sizeDelta = new Vector2(420f, 2f);
        lineRect.anchoredPosition = new Vector2(0f, -84f);

        summaryBody = CreateText("Body", summary.transform, 20, new Color(1f, 1f, 1f, 0.92f), TextAnchor.UpperLeft);
        summaryBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        summaryBody.lineSpacing = 1.15f;
        var bodyRect = summaryBody.rectTransform;
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(150f, 70f);
        bodyRect.offsetMax = new Vector2(-110f, -110f);

        summaryHint = CreateText("Hint", summary.transform, 20, Color.white, TextAnchor.LowerCenter);
        summaryHint.fontStyle = FontStyle.Italic;
        var hintRect = summaryHint.rectTransform;
        hintRect.anchorMin = Vector2.zero;
        hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.sizeDelta = new Vector2(0f, 40f);
        hintRect.anchoredPosition = new Vector2(0f, 10f);

        summary.SetActive(false);
    }
}
