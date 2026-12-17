using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Ban dem NPC ve nha: tu 20:00 (DayNightManager.NpcsAtHome; troi toi tu 18:00 nhung lang con nguoi toi 20:00)
/// NPC an di (hinh, va cham, tuong tac),
/// sang ra (ngay moi) thi quay lai dung cho cu va lam viec nhu binh thuong.
/// - Khong bien mat truoc mat nguoi choi: doi luc NPC ra khoi khung hinh camera (hoac o xa),
///   cham nhat sau maxLeaveDelay giay. Vao map luc dang dem thi an ngay.
/// - Dang noi chuyen thi noi xong moi ve.
/// - Scene dung canh luon nua dem (DayNightSceneSettings.alwaysMidnight, vd 07_Ending) khong ap dung.
/// - stayAtNight = true: NPC nay o lai ca dem (giu nguyen hanh vi cu).
/// </summary>
public partial class NPCController
{
    [Header("Ban dem")]
    [Tooltip("Bat = o lai ca dem. Tat (mac dinh) = troi toi thi ve nha (an di), sang ra quay lai.")]
    [SerializeField] private bool stayAtNight;
    [Tooltip("Troi toi bao lau (giay) thi chac chan ve, du nguoi choi dang nhin")]
    [SerializeField, Min(0f)] private float maxLeaveDelay = 8f;
    [Tooltip("Xa hon khoang nay (m) thi coi nhu nguoi choi khong thay, ve luon")]
    [SerializeField, Min(5f)] private float leaveUnseenDistance = 35f;

    private bool goneHome;
    private float nightSince = -1f;
    private bool nightChecked;
    private bool nightIgnoredInScene;
    private float sceneHomeMinutes = -1f;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<Collider> hiddenColliders = new List<Collider>();
    private readonly List<Behaviour> hiddenBehaviours = new List<Behaviour>();
    private static readonly Plane[] FrustumPlanes = new Plane[6];

    /// <summary>NPC dang o nha (ban dem): khong hien, khong noi chuyen duoc.</summary>
    public bool GoneHome => goneHome;

    public bool StayAtNight { get => stayAtNight; set => stayAtNight = value; }

    /// <summary>Restore hidden presentation before a special-event actor is reset or reused.</summary>
    public void ResetNightPresence()
    {
        if (goneHome) ComeBack();
        nightSince = -1f;
    }

    /// <summary>Goi dau Update. True = NPC dang o nha, bo qua moi viec khac.</summary>
    private bool UpdateNightSchedule()
    {
        if (!nightChecked)
        {
            nightChecked = true;
            var settings = FindFirstObjectByType<DayNightSceneSettings>();
            nightIgnoredInScene = settings != null && settings.alwaysMidnight;
            sceneHomeMinutes = DayNightSceneSettings.NpcHomeMinutesFor(settings); // vd cho Tet: 16:00
        }

        bool night = !stayAtNight && !nightIgnoredInScene && DayNightManager.Instance.NpcsAtHomeWith(sceneHomeMinutes);

        if (goneHome)
        {
            if (!night)
                ComeBack();
            return goneHome;
        }

        if (!night)
        {
            nightSince = -1f;
            return false;
        }

        if (state == NpcState.Talking)
            return false; // noi chuyen xong moi ve

        bool justEntered = nightSince < 0f && Time.timeSinceLevelLoad < 1f;
        if (nightSince < 0f)
            nightSince = Time.time;

        // Be di theo nguoi lon: nguoi lon ve thi be ve cung
        bool leaderGone = followLeader != null && followLeader.goneHome;

        if (justEntered || leaderGone ||Time.time - nightSince >= maxLeaveDelay || !SeenByPlayer())
        {
            GoHome();
            return true;
        }

        return false;
    }

    /// <summary>NPC con nam trong khung hinh camera chinh va du gan de nguoi choi thay bien mat.</summary>
    private bool SeenByPlayer()
    {
        var cam = Camera.main;
        if (cam == null)
            return false;

        if ((cam.transform.position - transform.position).sqrMagnitude > leaveUnseenDistance * leaveUnseenDistance)
            return false;

        GeometryUtility.CalculateFrustumPlanes(cam, FrustumPlanes);
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r.enabled && GeometryUtility.TestPlanesAABB(FrustumPlanes, r.bounds))
                return true;
        }
        return false;
    }

    private void GoHome()
    {
        goneHome = true;
        nightSince = -1f;
        ClearPrompt();

        // Dang ra gian lam viec: sang mai dung lai cho cu
        if (workPhase != WorkPhase.None)
        {
            workPhase = WorkPhase.None;
            transform.SetPositionAndRotation(homePosition, homeRotation);
        }

        hiddenRenderers.Clear();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r.enabled)
            {
                r.enabled = false;
                hiddenRenderers.Add(r);
            }
        }

        hiddenColliders.Clear();
        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (c.enabled)
            {
                c.enabled = false;
                hiddenColliders.Add(c);
            }
        }

        // Animator, NavMeshObstacle (su kien cho), cho tuong tac khac (vd cua hang) va do kem (tui, gay) cung nghi
        hiddenBehaviours.Clear();
        foreach (var b in GetComponentsInChildren<Behaviour>())
        {
            if (b == this || !b.enabled)
                continue;
            if (b is Animator || b is NavMeshObstacle || b is Interactable || b is CarriedBag || b is WalkingStick ||
                b is GroundFootIK)
            {
                b.enabled = false;
                hiddenBehaviours.Add(b);
            }
        }
    }

    private void ComeBack()
    {
        goneHome = false;
        nightSince = -1f;

        foreach (var r in hiddenRenderers)
            if (r != null) r.enabled = true;
        foreach (var c in hiddenColliders)
            if (c != null) c.enabled = true;
        foreach (var b in hiddenBehaviours)
            if (b != null) b.enabled = true;
        hiddenRenderers.Clear();
        hiddenColliders.Clear();
        hiddenBehaviours.Clear();

        // Bat dau ngay moi nhu luc vao map
        SetState(defaultState);
        ScheduleGesture();
    }
}
