using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Bang viet chu bang chuot tren to giay do (but long: nhanh thi net manh, cham thi net dam).
/// Dung cho ong do cham chu va man thu du lieu. Tu tao UI, dung game (Time.timeScale = 0) khi mo.
/// Phim: Enter = nop, Backspace = hoan tac net cuoi, Delete = viet lai, Esc = dong.
/// </summary>
public class CalligraphyPad : MonoBehaviour
{
    // Giay kho ngang (nhu to giay do ong do viet): ti le 1200x560 tren man hinh.
    // ~1.17 pixel man hinh / pixel giay, gan bang ban vuong cu (620/512) nen net but tren man hinh giu nhu cu.
    private const int TexW = 1024;
    private const int TexH = 478;
    private static readonly Vector2 PaperSize = new Vector2(1200f, 560f);
    private const float BrushMax = 15f;   // ban kinh net (pixel giay) khi viet cham
    private const float BrushMin = 7f;    // khi viet nhanh
    private const float FastSpeed = 2400f; // pixel giay / giay: tu toc do nay net manh nhat

    private static readonly Color PaperColor = new Color(0.72f, 0.1f, 0.11f, 1f);
    private static readonly Color InkColor = new Color(0.07f, 0.05f, 0.05f, 1f);
    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color Cream = new Color(1f, 0.96f, 0.88f, 1f);

    private static CalligraphyPad instance;

    /// <summary>Tra ve true = dong bang, false = giu bang mo (vd thu du lieu lien tuc).</summary>
    private Func<float[], bool> onSubmit;
    private Action onClose;
    private Action afterClose;

    private Texture2D paper;
    private Color32[] pixels;
    private Color32[] blank;
    private float[] ink;
    private RawImage paperImage;
    private Text titleText, subtitleText, statusText, submitLabel;
    private GameObject root;
    private bool dirty;

    private readonly List<List<Vector3>> strokes = new List<List<Vector3>>(); // x, y, ban kinh
    private List<Vector3> current;
    private Vector2 lastPoint;
    private float lastTime;

    private float previousTimeScale = 1f;
    private CursorLockMode previousLock;
    private bool previousCursorVisible;
    private bool isOpen;

    public static bool IsOpen => instance != null && instance.isOpen;

    /// <summary>Mo bang viet. onSubmit nhan dau vao model (CalligraphyPreprocess.ToInput).</summary>
    public static void Open(string title, string subtitle, string submitText,
        Func<float[], bool> onSubmit, Action onClose = null)
    {
        if (instance == null)
        {
            var go = new GameObject("CalligraphyPad");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CalligraphyPad>();
            instance.Build();
        }
        instance.Show(title, subtitle, submitText, onSubmit, onClose);
    }

    /// <summary>
    /// Mo sau vai khung hinh: dung khi goi tu cuoi mot hoi thoai. DialogueUI tra quyen dieu khien o khung sau
    /// (khoa chuot, cho game chay lai), mo ngay thi bi khoa chuot va camera xoay theo chuot.
    /// </summary>
    public static void OpenAfterDialogue(string title, string subtitle, string submitText,
        Func<float[], bool> onSubmit, Action onClose = null)
    {
        if (instance == null)
        {
            var go = new GameObject("CalligraphyPad");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CalligraphyPad>();
            instance.Build();
        }
        instance.StartCoroutine(instance.OpenLater(title, subtitle, submitText, onSubmit, onClose));
    }

    private IEnumerator OpenLater(string title, string subtitle, string submitText,
        Func<float[], bool> submit, Action close)
    {
        yield return null;
        yield return null;
        while (DialogueUI.IsOpen)
            yield return null;
        Show(title, subtitle, submitText, submit, close);
    }

    /// <summary>Doi dong chu tren bang (vd so mau da luu).</summary>
    public static void SetText(string title, string subtitle, string status = null)
    {
        if (instance == null) return;
        instance.titleText.text = title;
        instance.subtitleText.text = subtitle;
        if (status != null) instance.statusText.text = status;
    }

    public static void Close() => instance?.Hide(true);

    /// <summary>
    /// Chay sau khi bang dong han (da tra chuot / thoi gian): vd mo hoi thoai ket qua.
    /// Mo hoi thoai TRUOC khi bang dong thi bang dong se khoa chuot va cho game chay giua hoi thoai.
    /// </summary>
    public static void AfterClose(Action action)
    {
        if (instance != null && instance.isOpen)
            instance.afterClose += action;
        else
            action?.Invoke();
    }

    // ------------------------------------------------------------------ mo / dong

    private void Show(string title, string subtitle, string submitText, Func<float[], bool> submit, Action close)
    {
        onSubmit = submit;
        onClose = close;
        titleText.text = title;
        subtitleText.text = subtitle;
        submitLabel.text = submitText;
        statusText.text = "";
        ClearAll();

        if (!isOpen)
        {
            isOpen = true;
            root.SetActive(true);
            UIState.OpenMenu();
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            previousLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            EnsureEventSystem();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Hide(bool notify)
    {
        if (!isOpen)
            return;
        isOpen = false;
        root.SetActive(false);
        Time.timeScale = previousTimeScale;
        // O map choi: khoa chuot lai cho camera (nhu DialogueUI); ngoai map choi tra nhu cu
        if (GameProgress.SceneHasPlayer(SceneManager.GetActiveScene()))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursorVisible;
        }
        UIState.CloseMenu();
        var close = onClose;
        var after = afterClose;
        onClose = null;
        onSubmit = null;
        afterClose = null;
        if (notify)
            close?.Invoke();
        after?.Invoke();
    }

    private void Submit()
    {
        var input = CalligraphyPreprocess.ToInput(ink, TexW, TexH);
        if (input == null)
        {
            statusText.text = "Chưa có nét nào. Giữ chuột trái để viết.";
            return;
        }
        var submit = onSubmit;
        bool close = submit == null || submit(input);
        if (close)
        {
            onClose = null; // da nop: khong goi "dong" nua
            Hide(false);
        }
        else
        {
            ClearAll();
        }
    }

    // ------------------------------------------------------------------ ve

    private void Update()
    {
        if (!isOpen)
            return;

        // Giu chuot tu do va game dung suot luc viet (phong code khac khoa chuot / cho game chay lai)
        if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (Time.timeScale > 0f)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) { Submit(); return; }
            if (keyboard.backspaceKey.wasPressedThisFrame) Undo();
            if (keyboard.deleteKey.wasPressedThisFrame) ClearAll();
            if (keyboard.escapeKey.wasPressedThisFrame) { Hide(true); return; }
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 screen = mouse.position.ReadValue();
            bool inside = ScreenToPaper(screen, out Vector2 p);
            if (mouse.leftButton.wasPressedThisFrame && inside)
            {
                current = new List<Vector3>();
                strokes.Add(current);
                lastPoint = p;
                lastTime = Time.unscaledTime;
                AddPoint(p, BrushMax * 0.8f);
            }
            else if (mouse.leftButton.isPressed && current != null)
            {
                float dt = Mathf.Max(0.001f, Time.unscaledTime - lastTime);
                float speed = Vector2.Distance(p, lastPoint) / dt;
                float target = Mathf.Lerp(BrushMax, BrushMin, Mathf.Clamp01(speed / FastSpeed));
                float previous = current.Count > 0 ? current[current.Count - 1].z : target;
                float radius = Mathf.Lerp(previous, target, 0.35f); // doi do day tu tu cho net mem
                if (Vector2.Distance(p, lastPoint) >= 1.5f)
                {
                    AddSegment(lastPoint, previous, p, radius);
                    current.Add(new Vector3(p.x, p.y, radius));
                    lastPoint = p;
                    lastTime = Time.unscaledTime;
                }
            }
            if (mouse.leftButton.wasReleasedThisFrame)
                current = null;
        }

        if (dirty)
        {
            paper.SetPixels32(pixels);
            paper.Apply(false);
            dirty = false;
        }
    }

    private bool ScreenToPaper(Vector2 screen, out Vector2 p)
    {
        var rect = paperImage.rectTransform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, null, out Vector2 local);
        Vector2 size = rect.rect.size;
        p = new Vector2((local.x / size.x + 0.5f) * TexW, (local.y / size.y + 0.5f) * TexH);
        return p.x >= 0f && p.y >= 0f && p.x < TexW && p.y < TexH;
    }

    private void AddPoint(Vector2 p, float radius)
    {
        current.Add(new Vector3(p.x, p.y, radius));
        Stamp(p, radius);
    }

    private void AddSegment(Vector2 a, float ra, Vector2 b, float rb)
    {
        float dist = Vector2.Distance(a, b);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 2f));
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            Stamp(Vector2.Lerp(a, b, t), Mathf.Lerp(ra, rb, t));
        }
    }

    private void Stamp(Vector2 c, float r)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - r - 1)), x1 = Mathf.Min(TexW - 1, Mathf.CeilToInt(c.x + r + 1));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - r - 1)), y1 = Mathf.Min(TexH - 1, Mathf.CeilToInt(c.y + r + 1));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
            float a = Mathf.Clamp01(r - d + 0.5f); // mep muc min
            if (a <= 0f) continue;
            int i = y * TexW + x;
            if (a <= ink[i]) continue;
            ink[i] = a;
            pixels[i] = Color32.Lerp(blank[i], InkColor, a);
        }
        dirty = true;
    }

    private void Undo()
    {
        if (strokes.Count == 0) return;
        strokes.RemoveAt(strokes.Count - 1);
        current = null;
        Redraw();
    }

    private void ClearAll()
    {
        strokes.Clear();
        current = null;
        Redraw();
        if (statusText != null && isOpen) statusText.text = "";
    }

    private void Redraw()
    {
        Array.Copy(blank, pixels, blank.Length);
        Array.Clear(ink, 0, ink.Length);
        foreach (var stroke in strokes)
        {
            for (int i = 0; i < stroke.Count; i++)
            {
                if (i == 0) Stamp(stroke[0], stroke[0].z);
                else AddSegment(stroke[i - 1], stroke[i - 1].z, stroke[i], stroke[i].z);
            }
        }
        dirty = true;
    }

    // ------------------------------------------------------------------ dung UI

    private void Build()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        paper = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        pixels = new Color32[TexW * TexH];
        blank = new Color32[TexW * TexH];
        ink = new float[TexW * TexH];
        // Giay do co van nhe
        var rng = new System.Random(1717);
        for (int i = 0; i < blank.Length; i++)
        {
            float n = (float)rng.NextDouble() * 0.05f - 0.025f;
            blank[i] = new Color(PaperColor.r + n, PaperColor.g + n * 0.4f, PaperColor.b + n * 0.4f, 1f);
        }

        var canvasGo = new GameObject("CalligraphyCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root = canvasGo;

        var dim = NewImage("Dim", canvasGo.transform, new Color(0f, 0f, 0f, 0.72f));
        Stretch(dim.rectTransform);

        titleText = NewText("Title", canvasGo.transform, font, 46, Gold, FontStyle.Bold);
        Place(titleText.rectTransform, new Vector2(0f, 430f), new Vector2(1400f, 70f));
        subtitleText = NewText("Subtitle", canvasGo.transform, font, 24, Cream, FontStyle.Italic);
        Place(subtitleText.rectTransform, new Vector2(0f, 375f), new Vector2(1400f, 40f));

        var frame = NewImage("Frame", canvasGo.transform, Gold);
        Place(frame.rectTransform, new Vector2(0f, -10f), PaperSize + new Vector2(16f, 16f));
        paperImage = new GameObject("Paper", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
        paperImage.transform.SetParent(canvasGo.transform, false);
        paperImage.texture = paper;
        Place(paperImage.rectTransform, new Vector2(0f, -10f), PaperSize);

        statusText = NewText("Status", canvasGo.transform, font, 22, new Color(1f, 0.75f, 0.6f, 1f), FontStyle.Normal);
        Place(statusText.rectTransform, new Vector2(0f, -325f), new Vector2(1400f, 36f));

        float y = -410f;
        NewButton(canvasGo.transform, font, "Hoàn tác (Backspace)", new Vector2(-480f, y), Undo);
        NewButton(canvasGo.transform, font, "Viết lại (Delete)", new Vector2(-160f, y), ClearAll);
        submitLabel = NewButton(canvasGo.transform, font, "Nộp (Enter)", new Vector2(160f, y), Submit, true);
        NewButton(canvasGo.transform, font, "Đóng (Esc)", new Vector2(480f, y), () => Hide(true));

        Array.Copy(blank, pixels, blank.Length);
        paper.SetPixels32(pixels);
        paper.Apply(false);
        root.SetActive(false);
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.color = color;
        return img;
    }

    private static Text NewText(string name, Transform parent, Font font, int size, Color color, FontStyle style)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = font; t.fontSize = size; t.color = color; t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.supportRichText = true;
        t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }

    private static Text NewButton(Transform parent, Font font, string label, Vector2 pos, Action onClick, bool primary = false)
    {
        var img = NewImage("Button " + label, parent, primary ? Gold : new Color(0.18f, 0.1f, 0.08f, 0.95f));
        img.sprite = TetUIIcons.RoundRect;
        img.type = Image.Type.Sliced;
        Place(img.rectTransform, pos, new Vector2(290f, 58f));
        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.onClick.AddListener(() => onClick());
        var text = NewText("Label", img.transform, font, 22, primary ? new Color(0.25f, 0.08f, 0.05f, 1f) : Cream, FontStyle.Bold);
        Stretch(text.rectTransform);
        text.text = label;
        return text;
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        DontDestroyOnLoad(es);
    }
}
