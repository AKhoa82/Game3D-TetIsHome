using System;
using System.Collections.Generic;
using TMPro;
using TetIsHome.FireEvacuation;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Presentation only. Does not start rescue, consume Unity's RNG, or write progress.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)] // Project after the player camera and late character poses have settled.
public sealed class FireResidentSpeech : MonoBehaviour
{
    public FireIncidentController incident;
    public TMP_FontAsset font;
    public FireResidentSpeechProfile[] profiles = FireResidentSpeechCatalog.CreateDefaults();
    [Min(5)] public float maxDistance = 26;
    [Min(1)] public float lineDuration = 4.5f;
    public Vector2 lineInterval = new Vector2(6.5f, 8.5f);
    [Range(1, 3)] public int maxSimultaneous = 2;
    public float headOffset = .28f;
    [Tooltip("Optional view override; otherwise the active MainCamera is cached.")]
    public Camera viewCamera;
    public event Action<string, string, FireSpeechChannel> LineShown;
    public float SpeechClock => clock;
    public int UniqueLinesSpoken => spoken.Count;
    public int VisibleBubbleCount
    {
        get
        {
            if (canvasGroup == null || canvasGroup.alpha <= 0 || slots == null) return 0;
            int count = 0; foreach (var slot in slots) if (slot.view.rect.gameObject.activeSelf) count++;
            return count;
        }
    }
    public bool HasOverflow
    {
        get
        {
            if (slots == null) return false;
            foreach (var slot in slots)
            {
                if (!slot.view.rect.gameObject.activeSelf) continue;
                slot.view.body.ForceMeshUpdate();
                if (slot.view.body.isTextOverflowing) return true;
            }
            return false;
        }
    }
    sealed class View
    {
        public RectTransform rect;
        public CanvasGroup group;
        public TMP_Text body;
    }
    sealed class Slot
    {
        public FireEvacuationController resident;
        public Transform head;
        public View view;
        public FireSpeechDeck[] decks;
        public int channel = -1, thanks;
        public float nextLine, hideAt, nextSight;
        public bool clearSight;
        public Vector2 screen;
    }
    readonly HashSet<string> spoken = new HashSet<string>(StringComparer.Ordinal);
    readonly System.Random random = new System.Random();
    readonly RaycastHit[] hits = new RaycastHit[32];
    Slot[] slots;
    CanvasGroup canvasGroup;
    RectTransform canvasRect;
    Camera cachedCamera;
    Transform player;
    float clock, nextGlobalLine, outroUntil = -1, nextCameraSearch;
    bool wasActive;
    int cursor;

    void Start()
    {
        if (incident == null || !incident.HasResidentGroup || font == null)
        { Debug.LogWarning("[FireSpeech] Missing incident/residents/font. Run Configure Rescue Speech.", this); enabled = false; return; }
        foreach (var resident in incident.Residents)
            if (resident == null || resident.agent == null || resident.agent.Motor == null)
            { Debug.LogWarning("[FireSpeech] Missing resident/agent/motor; speech disabled without changing rescue.", this); enabled = false; return; }
        var mover = FindFirstObjectByType<PlayerMovement>();
        player = mover != null ? mover.transform : null;
        BuildUI();
    }
    void BeginSession()
    {
        spoken.Clear(); cursor = 0; nextGlobalLine = clock + .3f;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i]; slot.channel = -1; slot.thanks = 0; slot.nextLine = clock + .3f + i * .8f;
            slot.view.rect.gameObject.SetActive(false);
            FireResidentSpeechProfile profile = null;
            if (profiles != null) foreach (var entry in profiles)
                if (entry != null && entry.persistentId == slot.resident.persistentId) { profile = entry; break; }
            slot.decks = new FireSpeechDeck[4];
            for (int c = 0; c < 4; c++) slot.decks[c] = new FireSpeechDeck(profile?.Lines((FireSpeechChannel)c), random, spoken);
        }
    }
    void LateUpdate()
    {
        if (canvasGroup == null || incident == null) return;
        if (UIState.IsMenuOpen || Time.timeScale <= 0) { canvasGroup.alpha = 0; return; }
        clock += Time.deltaTime;
        bool active = incident.IsIncidentActive;
        if (active && !wasActive) BeginSession();
        if (!active && wasActive)
        {
            outroUntil = incident.SafeResidents == incident.TotalResidents ? clock + 6 : -1;
            foreach (var slot in slots) { slot.channel = -1; slot.nextLine = clock + .2f; slot.view.rect.gameObject.SetActive(false); }
        }
        wasActive = active;
        if (!active && clock >= outroUntil) { HideAll(); return; }
        Camera camera = viewCamera != null && viewCamera.isActiveAndEnabled ? viewCamera : cachedCamera;
        if (camera == null || !camera.isActiveAndEnabled)
        {
            if (clock >= nextCameraSearch) { cachedCamera = Camera.main; nextCameraSearch = clock + 1; }
            camera = cachedCamera;
        }
        if (camera == null || !camera.isActiveAndEnabled) { HideAll(); return; }
        canvasGroup.alpha = 1;
        int visible = 0;
        foreach (var slot in slots)
        {
            int channel = Channel(slot.resident);
            if (channel != slot.channel)
            {
                bool hadChannel = slot.channel >= 0;
                slot.channel = channel; slot.nextLine = hadChannel ? clock + .2f : Mathf.Max(slot.nextLine, clock + .15f);
                slot.nextSight = 0; slot.view.rect.gameObject.SetActive(false);
            }
            if (channel < 0 || !Position(slot, camera)) { slot.view.rect.gameObject.SetActive(false); continue; }
            if (!slot.view.rect.gameObject.activeSelf) continue;
            if (clock >= slot.hideAt) { slot.view.rect.gameObject.SetActive(false); continue; }
            slot.view.group.alpha = Mathf.Clamp01((slot.hideAt - clock) / .25f);
            visible++;
        }
        if (visible >= Mathf.Clamp(maxSimultaneous, 1, 3) || clock < nextGlobalLine) return;
        for (int offset = 0; offset < slots.Length; offset++)
        {
            int index = (cursor + offset) % slots.Length; var slot = slots[index];
            if (slot.channel < 0 || slot.decks == null || slot.view.rect.gameObject.activeSelf ||
                clock < slot.nextLine || (slot.channel == (int)FireSpeechChannel.Safe && slot.thanks >= 2) ||
                !Position(slot, camera) || OverlapsVisible(slot)) continue;
            if (!slot.decks[slot.channel].TryNext(out string line)) continue;
            slot.view.body.text = line; slot.view.group.alpha = 1; slot.view.rect.gameObject.SetActive(true);
            slot.hideAt = clock + Mathf.Max(1, lineDuration);
            float low = Mathf.Max(lineDuration + .5f, lineInterval.x), high = Mathf.Max(low, lineInterval.y);
            slot.nextLine = clock + low + (float)random.NextDouble() * (high - low);
            if (slot.channel == (int)FireSpeechChannel.Safe) slot.thanks++;
            nextGlobalLine = clock + 1.2f; cursor = (index + 1) % slots.Length;
            LineShown?.Invoke(slot.resident.persistentId, line, (FireSpeechChannel)slot.channel);
            break;
        }
    }
    static int Channel(FireEvacuationController resident)
    {
        if (resident == null || resident.agent == null || !resident.agent.gameObject.activeInHierarchy) return -1;
        switch (resident.State)
        {
            case FireResidentState.WaitingForRescue: return (int)FireSpeechChannel.Waiting;
            case FireResidentState.Evacuating: return (int)(resident.Mode == "Waiting" ? FireSpeechChannel.Blocked : FireSpeechChannel.Evacuating);
            case FireResidentState.Safe: return (int)FireSpeechChannel.Safe;
            default: return -1;
        }
    }
    bool Position(Slot slot, Camera camera)
    {
        var root = slot.resident.agent.transform;
        Vector3 head = slot.head != null ? slot.head.position : root.position + Vector3.up * slot.resident.agent.Motor.height;
        head += Vector3.up * headOffset;
        Vector3 viewport = camera.WorldToViewportPoint(head);
        if (viewport.z <= 0 || viewport.x < .01f || viewport.x > .99f || viewport.y < .02f || viewport.y > .98f ||
            (camera.transform.position - head).sqrMagnitude > maxDistance * maxDistance) return false;
        if (clock >= slot.nextSight)
        {
            slot.nextSight = clock + .25f; slot.clearSight = true;
            Vector3 ray = head - camera.transform.position;
            int count = Physics.RaycastNonAlloc(camera.transform.position, ray.normalized, hits, ray.magnitude, ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) slot.clearSight = false; // Conservative when the fixed buffer fills.
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i].transform;
                if (hit.IsChildOf(root) || (player != null && hit.IsChildOf(player)) || hit.IsChildOf(camera.transform)) continue;
                slot.clearSight = false; break;
            }
        }
        if (!slot.clearSight) return false;
        Vector3 screen = camera.WorldToScreenPoint(head);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out slot.screen);
        Rect bounds = canvasRect.rect;
        slot.screen.x = Mathf.Clamp(slot.screen.x, bounds.xMin + 180, bounds.xMax - 180);
        slot.screen.y = Mathf.Clamp(slot.screen.y + 16, bounds.yMin + 16, bounds.yMax - 240);
        slot.view.rect.anchoredPosition = slot.screen;
        return true;
    }
    bool OverlapsVisible(Slot candidate)
    {
        foreach (var slot in slots)
            if (slot != candidate && slot.view.rect.gameObject.activeSelf &&
                Mathf.Abs(slot.screen.x - candidate.screen.x) < 352 && Mathf.Abs(slot.screen.y - candidate.screen.y) < 124) return true;
        return false;
    }
    void HideAll()
    {
        canvasGroup.alpha = 0;
        foreach (var slot in slots) slot.view.rect.gameObject.SetActive(false);
    }
    void BuildUI()
    {
        var obj = new GameObject("FireResidentSpeechUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        obj.transform.SetParent(transform, false); obj.layer = 5;
        canvasRect = obj.GetComponent<RectTransform>();
        var canvas = obj.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30;
        var scaler = obj.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        canvasGroup = obj.GetComponent<CanvasGroup>(); canvasGroup.blocksRaycasts = canvasGroup.interactable = false; canvasGroup.alpha = 0;
        slots = new Slot[incident.Residents.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            var resident = incident.Residents[i]; var animator = resident.agent.GetComponentInChildren<Animator>(true);
            slots[i] = new Slot { resident = resident, head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null, view = CreateView(resident) };
        }
    }
    View CreateView(FireEvacuationController resident)
    {
        var panel = Rect("Speech_" + resident.persistentId, canvasRect, new Vector2(340, 114)); panel.pivot = new Vector2(.5f, 0);
        var group = panel.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = group.interactable = false;
        Image(panel, new Color32(223, 176, 78, 245));
        var fill = Rect("Background", panel, new Vector2(336, 110)); fill.anchoredPosition = Vector2.zero;
        Image(fill, new Color32(54, 24, 19, 235));
        var tail = Rect("Pointer", panel, new Vector2(13, 13)); tail.anchoredPosition = new Vector2(0, -57); tail.localRotation = Quaternion.Euler(0, 0, 45);
        Image(tail, new Color32(223, 176, 78, 245));
        var name = Text("SpeakerName", panel, new Vector2(310, 24), 16, new Color32(247, 204, 112, 255));
        name.rectTransform.anchoredPosition = new Vector2(0, 37); name.text = resident.displayName;
        var body = Text("SpeechText", panel, new Vector2(308, 66), 23, new Color32(255, 245, 222, 255));
        body.rectTransform.anchoredPosition = new Vector2(0, -8); body.enableAutoSizing = true; body.fontSizeMin = 18; body.fontSizeMax = 23;
        panel.gameObject.SetActive(false);
        return new View { rect = panel, group = group, body = body };
    }
    static RectTransform Rect(string name, Transform parent, Vector2 size)
    {
        var obj = new GameObject(name, typeof(RectTransform)); obj.layer = 5;
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = size; return rect;
    }
    static void Image(RectTransform rect, Color color)
    { var image = rect.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; }
    TMP_Text Text(string name, Transform parent, Vector2 size, float fontSize, Color color)
    {
        var text = Rect(name, parent, size).gameObject.AddComponent<TextMeshProUGUI>(); text.font = font;
        text.fontSize = fontSize; text.color = color; text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false; return text;
    }
    void OnDisable() { if (canvasGroup != null) HideAll(); }
    void OnDestroy() { if (canvasRect != null) Destroy(canvasRect.gameObject); }
}
