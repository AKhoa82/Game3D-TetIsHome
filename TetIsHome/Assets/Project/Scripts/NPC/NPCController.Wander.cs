using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Nguoi di cho di dao ngau nhien tren loi di vang (MarketWalkMap):
/// - Moi lan chon dich moi: co luc ghe mot gian ngau nhien (khong phai gian nao cung ghe),
///   co luc chi di toi mot cho bat ky tren duong; toi noi co the dung lai giua duong mot lat.
/// - Ne nguoi khac (NPC, Player): ai o truoc mat thi re sang ben; doi dien nhau thi ca hai ne sang phai;
///   khong ne duoc (duong hep) thi dung cho, cho lau qua thi chon duong khac.
/// - Chi buoc toi cho con tren duong trong (khong buoc ra co / vao quay).
/// </summary>
public partial class NPCController
{
    [Header("Di dao cho ngau nhien (bo trong = theo diem di tuan)")]
    [Tooltip("Ban do loi di cua cho. Co ban do thi NPC Di tuan se di ngau nhien thay vi theo diem co dinh.")]
    [SerializeField] private MarketWalkMap walkMap;
    [Tooltip("Ti le ghe mot gian hang khi chon dich moi (con lai: di toi cho ngau nhien tren duong)")]
    [SerializeField, Range(0f, 1f)] private float stallChance = 0.35f;
    [SerializeField] private Vector2 stallWait = new Vector2(3f, 7f);
    [Tooltip("Ti le dung lai giua duong khi toi cho ngau nhien")]
    [SerializeField, Range(0f, 1f)] private float midStopChance = 0.4f;
    [SerializeField] private Vector2 midStopWait = new Vector2(1.5f, 4f);
    [Tooltip("Khoang cach (m) toi cho ngau nhien tiep theo")]
    [SerializeField] private Vector2 roamDistance = new Vector2(6f, 22f);

    private const float AvoidRadius = 1.8f;   // bat dau ne khi nguoi khac gan hon
    private const float StopRadius = 0.6f;    // gan hon nua ma ngay truoc mat thi dung
    private const float GiveUpAfter = 2.5f;   // ket lau hon thi chon duong khac

    private readonly List<Vector3> wanderPath = new List<Vector3>();
    private int wanderIndex;
    private Transform wanderStop, lastStop;
    private float wanderWaitUntil;
    private Vector3 wanderFace;
    private bool wanderHasFace;
    private float blockedTime;
    private static NavMeshAgent[] nearbyAgents;
    private static float nextAgentRefreshAt;

    public bool Wanders => walkMap != null;

    /// <summary>Discard the old route when a special-event actor is reset or moved.</summary>
    public void ResetWanderPath()
    {
        wanderPath.Clear(); wanderIndex = 0;
        wanderStop = lastStop = null;
        wanderWaitUntil = blockedTime = 0;
        wanderHasFace = false;
    }

    /// <summary>Bat di dao ngau nhien (map = null de quay lai diem di tuan co dinh).</summary>
    public void SetWander(MarketWalkMap map, float chanceToVisitStall = 0.35f, float chanceToStopMidway = 0.4f)
    {
        walkMap = map;
        stallChance = Mathf.Clamp01(chanceToVisitStall);
        midStopChance = Mathf.Clamp01(chanceToStopMidway);
    }

    private void UpdateWander()
    {
        if (Time.time < wanderWaitUntil)
        {
            SetSpeedParam(0f);
            if (wanderHasFace)
                TurnTowards(wanderFace, 0.5f);
            return;
        }

        if (wanderIndex >= wanderPath.Count)
        {
            if (!PlanWander())
                wanderWaitUntil = Time.time + 1f; // chua tim duoc dich: dung mot chut roi thu lai
            return;
        }

        Vector3 target = wanderPath[wanderIndex];
        Vector3 delta = target - transform.position;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance < 0.3f)
        {
            if (++wanderIndex >= wanderPath.Count)
                ArriveWander();
            return;
        }

        Vector3 desired = delta / distance;
        Vector3 dir = Steer(desired);
        if (dir == Vector3.zero)
        {
            // Co nguoi ngay truoc mat, khong ne duoc: dung cho, quay ve huong muon di
            SetSpeedParam(0f);
            TurnTowards(desired, 1f);
            blockedTime += Time.deltaTime;
            if (blockedTime > GiveUpAfter)
            {
                blockedTime = 0f;
                wanderPath.Clear(); // chon dich khac
                wanderStop = null;
                wanderWaitUntil = Time.time + Random.Range(0.3f, 1f);
            }
            return;
        }

        blockedTime = Mathf.Max(0f, blockedTime - Time.deltaTime);
        TurnTowards(dir, 1f);
        // Chi tien khi mat da huong gan dung, tranh di ngang
        if (Vector3.Angle(transform.forward, dir) < 60f)
        {
            float step = Mathf.Min(walkSpeed * Time.deltaTime, distance);
            Vector3 next = transform.position + dir * step;
            next.y = SnapToGround(next, transform.position.y);
            transform.position = next;
        }
        SetSpeedParam(0.5f);
    }

    /// <summary>Chon dich moi: gian hang ngau nhien hoac mot cho bat ky tren duong.</summary>
    private bool PlanWander()
    {
        wanderHasFace = false;
        wanderStop = null;
        Vector3 here = transform.position;
        Vector3 target;

        var stops = walkMap.StallStops;
        if (stops.Count > 0 && Random.value < stallChance)
        {
            var stop = stops[Random.Range(0, stops.Count)];
            if (stop == lastStop && stops.Count > 1)
                stop = stops[(IndexOf(stops, stop) + Random.Range(1, stops.Count)) % stops.Count];
            if (stop == null)
                return false;

            // Lech sang ben mot chut de nhieu nguoi cung ghe mot gian khong dung chong len nhau
            target = stop.position + stop.right * Random.Range(-0.8f, 0.8f);
            if (!walkMap.IsWalkable(target))
                target = stop.position;
            wanderStop = stop;
        }
        else if (!walkMap.RandomPoint(here, roamDistance.x, roamDistance.y, 0.8f, out target))
        {
            return false;
        }

        var path = walkMap.FindPath(here, target);
        if (path == null || path.Count == 0)
        {
            wanderStop = null;
            return false;
        }

        wanderPath.Clear();
        wanderPath.AddRange(path);
        wanderIndex = 0;
        return true;
    }

    private void ArriveWander()
    {
        if (wanderStop != null)
        {
            // Dung xem hang, mat nhin vao gian
            wanderWaitUntil = Time.time + Random.Range(stallWait.x, stallWait.y);
            wanderFace = wanderStop.forward;
            wanderHasFace = true;
            lastStop = wanderStop;
            wanderStop = null;
        }
        else if (Random.value < midStopChance)
        {
            // Dung giua duong nhin quanh mot lat
            wanderWaitUntil = Time.time + Random.Range(midStopWait.x, midStopWait.y);
            wanderHasFace = false;
        }
    }

    /// <summary>
    /// Huong di sau khi ne nguoi xung quanh. Vector3.zero = phai dung cho.
    /// Nguoi ben phai -> re trai, ben trai -> re phai, ngay truoc mat -> re phai (doi dien nhau thi ca hai cung ne phai).
    /// </summary>
    private Vector3 Steer(Vector3 desired)
    {
        Vector3 right = new Vector3(desired.z, 0f, -desired.x);
        Vector3 steer = Vector3.zero;
        bool blocked = false;

        foreach (var other in All)
        {
            if (other != this && other.followLeader != this && !other.goneHome) // khong ne be dang di theo minh / nguoi da ve nha
                Avoid(other.transform.position, ref steer, ref blocked, desired, right);
        }
        if (player != null)
            Avoid(player.position, ref steer, ref blocked, desired, right);
        if (nearbyAgents == null || Time.time >= nextAgentRefreshAt)
        {
            nearbyAgents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None);
            nextAgentRefreshAt = Time.time + 1f;
        }
        foreach (NavMeshAgent agent in nearbyAgents)
            if (agent != null && agent.isActiveAndEnabled && agent.transform != transform)
                Avoid(agent.transform.position, ref steer, ref blocked, desired, right);

        if (blocked)
            return Vector3.zero;

        Vector3 dir = (desired + steer).normalized;
        // Dang dung ngoai duong trong (vd diem xuat phat cu sat quay): cu di theo duong A* de quay lai duong
        if (!walkMap.IsWalkable(transform.position))
            return dir;
        // Khong buoc ra khoi duong: thu huong da ne, roi huong goc, roi ne manh hon sang phai / trai
        foreach (var candidate in new[] { dir, desired, (desired + right * 1.2f).normalized, (desired - right * 1.2f).normalized })
        {
            if (walkMap.IsWalkable(transform.position + candidate * 0.6f))
                return candidate;
        }
        return Vector3.zero;
    }

    private void Avoid(Vector3 otherPos, ref Vector3 steer, ref bool blocked, Vector3 desired, Vector3 right)
    {
        Vector3 rel = otherPos - transform.position;
        rel.y = 0f;
        float d = rel.magnitude;
        if (d < 0.001f || d > AvoidRadius)
            return;

        float ahead = Vector3.Dot(rel / d, desired);
        if (ahead <= 0f)
            return; // o phia sau: khong can ne

        if (d < StopRadius && ahead > 0.7f)
            blocked = true;

        float side = Vector3.Dot(rel, right);
        float sign = Mathf.Abs(side) < 0.2f ? 1f : -Mathf.Sign(side);
        float weight = (AvoidRadius - d) / AvoidRadius * ahead;
        steer += right * (sign * weight * 2f);
    }

    private void TurnTowards(Vector3 dir, float speedFactor)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f)
            return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir),
            turnSpeed * speedFactor * Time.deltaTime);
    }

    private static int IndexOf(IReadOnlyList<Transform> list, Transform t)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] == t)
                return i;
        return 0;
    }
}
