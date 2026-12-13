using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NPC di theo mot NPC khac (vd be di cho di theo chi di cho):
/// - Dung o "cho" canh nguoi lon (followOffset tinh theo huong nguoi lon: x = trai/phai, z = truoc/sau).
///   Cho do roi ra ngoai duong trong thi thu ben kia, roi sau lung.
/// - Nguoi lon dung xem hang thi be dung canh, nhin cung huong (vao gian).
/// - Bi tut lai thi di nhanh hon de duoi kip; xa qua thi di theo duong A* tren MarketWalkMap.
/// - Ne nguoi khac (tru nguoi lon cua minh); nguoi lon cung khong ne be (NPCController.Wander.Steer).
/// </summary>
public partial class NPCController
{
    [Header("Di theo NPC khac (bo trong = khong di theo)")]
    [Tooltip("Nguoi lon de di theo (vd Chi di cho). Co gia tri thi NPC luon di theo, bo qua di tuan / di dao.")]
    [SerializeField] private NPCController followLeader;
    [Tooltip("Cho dung canh nguoi lon, theo huong nguoi lon: x < 0 = ben trai, z < 0 = phia sau")]
    [SerializeField] private Vector3 followOffset = new Vector3(-0.7f, 0f, -0.35f);
    [Tooltip("Toc do toi da khi duoi theo = walkSpeed x he so nay")]
    [SerializeField, Min(1f)] private float followCatchUp = 1.6f;

    private const float FollowStartDistance = 0.45f; // lech khoi cho hon muc nay moi buoc di
    private const float FollowStopDistance = 0.12f;  // toi gan the nay thi dung
    private const float FollowPathDistance = 3f;     // xa hon thi di theo duong A*

    private readonly List<Vector3> followPath = new List<Vector3>();
    private int followPathIndex;
    private float followRepathAt;
    private bool followMoving;
    private float followSpeed;
    private Vector3 leaderLastPos;
    private float leaderSpeed;
    private float followNaturalSpeed = -1f; // toc do di that cua clip Walk o chieu cao cua NPC nay (m/s)

    public NPCController FollowLeader => followLeader;

    /// <summary>Di theo leader (null = thoi). map: ban do loi di de khong buoc ra co / vao quay (co the null).</summary>
    public void SetFollow(NPCController leader, Vector3 offset, MarketWalkMap map)
    {
        followLeader = leader == this ? null : leader;
        followOffset = offset;
        walkMap = map;
    }

    private void UpdateFollow()
    {
        if (followNaturalSpeed < 0f)
            followNaturalSpeed = MeasureNaturalWalkSpeed();

        Vector3 leaderPos = followLeader.transform.position;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 leaderStep = leaderPos - leaderLastPos;
        leaderStep.y = 0f;
        // Toc do nguoi lon (lam muot), bo qua frame dau / luc bi dich chuyen
        float measured = leaderStep.magnitude / dt;
        leaderSpeed = measured > 5f ? leaderSpeed : Mathf.Lerp(leaderSpeed, measured, 1f - Mathf.Exp(-6f * dt));
        leaderLastPos = leaderPos;

        Vector3 slot = FollowSlot();
        Vector3 delta = slot - transform.position;
        delta.y = 0f;
        float distance = delta.magnitude;

        // Nguoi lon dang di: be di deu canh ben, KHONG dung lai khi vua toi cho (truoc day toi cho la dung han,
        // nguoi lon di tiep -> be tut lai roi lao len duoi -> di / dung giat cuc). Chi dung khi nguoi lon dung.
        bool leaderWalking = leaderSpeed > 0.25f;
        if (leaderWalking)
            followMoving = true;
        else if (!followMoving && distance > FollowStartDistance)
            followMoving = true;
        else if (followMoving && distance < FollowStopDistance)
            followMoving = false;

        if (!followMoving)
        {
            followSpeed = 0f;
            followPath.Clear();
            StopFollowAnimation();
            // Nguoi lon dung xem hang: nhin cung huong; dang di: nhin theo huong di
            TurnTowards(followLeader.transform.forward, 0.5f);
            return;
        }

        // Muc tieu truoc mat: gan thi di thang toi cho, xa thi theo duong tren ban do
        Vector3 leaderForward = Flat(followLeader.transform.forward).normalized;
        // Dang di cung: nham mot diem truoc cho dung mot chut (theo huong nguoi lon) de be di song song,
        // khong quay dau ve cho khi lo vuot len mot chut
        Vector3 target = leaderWalking ? slot + leaderForward * 0.8f : slot;
        // Lech truoc / sau so voi cho dung (duong = dang tut lai sau)
        float behind = leaderWalking ? Vector3.Dot(slot - transform.position, leaderForward) : distance;
        if (walkMap != null && distance > FollowPathDistance)
        {
            if (followPathIndex >= followPath.Count || Time.time >= followRepathAt)
            {
                followRepathAt = Time.time + 0.75f;
                var path = walkMap.FindPath(transform.position, slot);
                followPath.Clear();
                if (path != null)
                    followPath.AddRange(path);
                followPathIndex = 0;
            }
            while (followPathIndex < followPath.Count && Flat(followPath[followPathIndex] - transform.position).magnitude < 0.35f)
                followPathIndex++;
            if (followPathIndex < followPath.Count)
                target = followPath[followPathIndex];
        }
        else
        {
            followPath.Clear();
        }

        Vector3 toTarget = Flat(target - transform.position);
        if (toTarget.sqrMagnitude < 0.0001f)
            return;
        Vector3 desired = toTarget.normalized;
        Vector3 dir = FollowSteer(desired);
        if (dir == Vector3.zero)
        {
            followSpeed = 0f;
            StopFollowAnimation();
            TurnTowards(desired, 1f);
            return;
        }

        // Bang toc do nguoi lon, tut lai thi nhanh hon chut, lo vuot thi cham lai (toi da followNaturalSpeed x followCatchUp)
        float maxSpeed = followNaturalSpeed * followCatchUp;
        float wanted = leaderWalking
            ? Mathf.Clamp(leaderSpeed + behind * 0.6f, leaderSpeed * 0.6f, maxSpeed)
            : Mathf.Clamp(0.4f + distance * 0.6f, 0.35f, followNaturalSpeed);
        followSpeed = Mathf.MoveTowards(followSpeed, wanted, 1.5f * dt);

        TurnTowards(dir, 1.2f);
        if (Vector3.Angle(transform.forward, dir) < 70f)
        {
            float step = Mathf.Min(followSpeed * dt, toTarget.magnitude);
            Vector3 next = transform.position + dir * step;
            next.y = SnapToGround(next, transform.position.y);
            transform.position = next;
        }

        SetSpeedParam(0.5f);
        // Buoc chan khop toc do that (di nhanh thi animation nhanh), tranh truot chan
        if (animator != null)
            animator.speed = animationSpeed * Mathf.Clamp(followSpeed / followNaturalSpeed, 0.6f, followCatchUp);
    }

    /// <summary>Cho dung canh nguoi lon; ra ngoai duong trong thi thu ben kia, roi sau lung, cuoi cung la chinh cho nguoi lon.</summary>
    private Vector3 FollowSlot()
    {
        Transform leader = followLeader.transform;
        Vector3 forward = Flat(leader.forward).normalized;
        if (forward == Vector3.zero)
            forward = Vector3.forward;
        Quaternion facing = Quaternion.LookRotation(forward);

        Vector3 preferred = leader.position + facing * followOffset;
        if (walkMap == null || walkMap.IsWalkable(preferred))
            return preferred;

        Vector3 mirrored = leader.position + facing * new Vector3(-followOffset.x, 0f, followOffset.z);
        if (walkMap.IsWalkable(mirrored))
            return mirrored;

        Vector3 behind = leader.position - forward * Mathf.Max(0.7f, Mathf.Abs(followOffset.x));
        if (walkMap.IsWalkable(behind))
            return behind;

        return leader.position - forward * 0.6f;
    }

    /// <summary>Ne nguoi khac (khong ne nguoi lon cua minh). Vector3.zero = dung cho.</summary>
    private Vector3 FollowSteer(Vector3 desired)
    {
        Vector3 right = new Vector3(desired.z, 0f, -desired.x);
        Vector3 steer = Vector3.zero;
        bool blocked = false;

        foreach (var other in All)
        {
            if (other != this && other != followLeader && !other.goneHome)
                Avoid(other.transform.position, ref steer, ref blocked, desired, right);
        }
        if (player != null)
            Avoid(player.position, ref steer, ref blocked, desired, right);

        if (blocked)
            return Vector3.zero;

        Vector3 dir = (desired + steer).normalized;
        if (walkMap == null || !walkMap.IsWalkable(transform.position))
            return dir;
        foreach (var candidate in new[] { dir, desired, (desired + right * 1.2f).normalized, (desired - right * 1.2f).normalized })
        {
            if (walkMap.IsWalkable(transform.position + candidate * 0.5f))
                return candidate;
        }
        return desired; // be nho, sat mep: van di theo huong goc thay vi dung han
    }

    /// <summary>
    /// walkSpeed (tool lay tu clip Walk) tinh theo bo xuong chuan hoa cua Humanoid (hong cao ~1 m).
    /// Root motion that = toc do do x chieu cao hong, nen be (hong thap) buoc cham hon nguoi lon.
    /// Do chieu cao hong luc bat dau (dang dung Idle) de quy ra toc do that.
    /// </summary>
    private float MeasureNaturalWalkSpeed()
    {
        float natural = walkSpeed;
        float hips = -1f;
        if (animator != null && animator.isHuman)
        {
            var hipBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hipBone != null)
            {
                hips = hipBone.position.y - transform.position.y;
                if (hips > 0.3f && hips < 1.3f)
                    natural = walkSpeed * hips;
            }
        }
        natural = Mathf.Max(0.3f, natural);
        Debug.Log("[NPC] " + name + " di theo " + followLeader.name + ": hong cao " + hips.ToString("F2") +
                  " m, toc do di that " + natural.ToString("F2") + " m/s (clip " + walkSpeed.ToString("F2") +
                  "), duoi toi da " + (natural * followCatchUp).ToString("F2") + " m/s", this);
        return natural;
    }

    private void StopFollowAnimation()
    {
        StopWalkAnimation();
        if (animator != null)
            animator.speed = animationSpeed;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}
