using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phat loi dan / hoi thoai cot truyen khi Player di vao vung (hoac ngay khi vao scene).
/// Moi trigger chi phat mot lan.
/// </summary>
public class StoryTrigger : GuideZone
{
    [Header("Kich hoat")]
    [Tooltip("Phat ngay khi scene bat dau, khong can Player di vao vung")]
    [SerializeField] private bool playOnStart;
    [SerializeField] private float startDelay = 0.8f;
    [Tooltip("Xoa phu de dang phat truoc khi phat doan nay")]
    [SerializeField] private bool interruptCurrent;

    [Header("Noi dung")]
    [SerializeField] private List<GuideLine> lines = new List<GuideLine>();
    [Tooltip("Muc tieu moi khi trigger chay (de trong = giu nguyen)")]
    [SerializeField] private string objective = "";

    private bool played;

    public bool HasPlayed => played;

    public void Configure(bool startImmediately, string newObjective, params GuideLine[] newLines)
    {
        playOnStart = startImmediately;
        objective = newObjective;
        lines = new List<GuideLine>(newLines);
    }

    protected override void Start()
    {
        base.Start();

        if (playOnStart)
            StartCoroutine(PlayAfterDelay());
    }

    private IEnumerator PlayAfterDelay()
    {
        yield return new WaitForSeconds(startDelay);
        Play();
    }

    private void Update()
    {
        if (!played && !playOnStart && PlayerInside())
            Play();
    }

    public void Play()
    {
        if (played)
            return;

        played = true;
        var hud = GuideHUD.Instance;

        if (interruptCurrent)
            hud.ClearSubtitles();

        hud.PlayLines(lines);

        if (!string.IsNullOrEmpty(objective))
            hud.SetObjective(objective);
    }

    protected override Color GizmoColor => new Color(1f, 0.45f, 0.3f, 0.2f);
}
