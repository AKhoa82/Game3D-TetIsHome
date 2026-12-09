using UnityEngine;
using UnityEngine.UI;

/// <summary>World-space health bar shown only during the market fight.</summary>
[RequireComponent(typeof(EnemyHealth))]
public sealed class MarketGangsterHealthBar : MonoBehaviour
{
    private EnemyHealth health;
    private Canvas canvas;
    private Image fill;
    private Text value;
    private Camera viewCamera;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        Build();
        SetVisible(false);
    }

    private void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    public void Show()
    {
        Refresh();
        SetVisible(true);
    }

    public void Hide() => SetVisible(false);

    private void LateUpdate()
    {
        if (!canvas.enabled) return;
        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera != null)
            canvas.transform.rotation = viewCamera.transform.rotation;
    }

    private void OnDamaged(int _) => Refresh();

    private void OnDied()
    {
        Refresh();
        // The fight controller hides the bar when the retreat begins.
    }

    private void Refresh()
    {
        fill.fillAmount = (float)health.CurrentHealth / health.MaxHealth;
        value.text = health.CurrentHealth + " / " + health.MaxHealth;
    }

    private void SetVisible(bool visible)
    {
        if (canvas != null) canvas.enabled = visible;
    }

    private void Build()
    {
        var root = new GameObject("GangsterHealthBar", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.up * 2.1f;
        root.transform.localScale = Vector3.one * 0.01f;
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(180f, 44f);

        var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(root.transform, false);
        var backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.anchorMin = new Vector2(0.05f, 0.45f);
        backgroundRect.anchorMax = new Vector2(0.95f, 0.85f);
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = new Color(0.12f, 0.08f, 0.08f, 0.9f);

        var bar = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(background.transform, false);
        var barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = Vector2.zero;
        barRect.anchorMax = Vector2.one;
        barRect.offsetMin = new Vector2(3f, 3f);
        barRect.offsetMax = new Vector2(-3f, -3f);
        fill = bar.GetComponent<Image>();
        fill.color = new Color(0.82f, 0.13f, 0.1f);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;

        var label = new GameObject("HealthValue", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(root.transform, false);
        var labelRect = label.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(1f, 0.43f);
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        value = label.GetComponent<Text>();
        value.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        value.fontSize = 15;
        value.alignment = TextAnchor.MiddleCenter;
        value.color = Color.white;
        Refresh();
    }
}
