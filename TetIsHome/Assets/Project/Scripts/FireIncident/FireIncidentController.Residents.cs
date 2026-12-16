using System;
using System.Collections.Generic;
using UnityEngine;
using TetIsHome.FireEvacuation;

public partial class FireIncidentController
{
    [Header("Independent rescue residents (empty = legacy single-NPC configuration)")]
    [SerializeField] FireEvacuationController[] residents = new FireEvacuationController[0];
    public IReadOnlyList<FireEvacuationController> Residents => residents;
    public bool HasResidentGroup => residents != null && residents.Length > 0;
    public int TotalResidents => HasResidentGroup ? residents.Length : 1;
    public int SafeResidents => HasResidentGroup ? CountResidents(FireResidentState.Safe) : npcRescued ? 1 : 0;
    public int WaitingResidents => HasResidentGroup ? CountResidents(FireResidentState.WaitingForRescue) : !npcRescued && !rescueMoving ? 1 : 0;
    public int EvacuatingResidents => HasResidentGroup ? CountResidents(FireResidentState.Evacuating) : rescueMoving ? 1 : 0;
    public int UnrescuedResidents => TotalResidents - SafeResidents;
    public float RemainingSeconds => remainingTime;
    public float ConfiguredDuration => duration;
    readonly List<FireResidentSaveData> unmappedResidents = new List<FireResidentSaveData>();

    int CountResidents(FireResidentState state)
    {
        int count = 0;
        foreach (var resident in residents) if (resident != null && resident.State == state) count++;
        return count;
    }
    public bool OwnsResident(FireEvacuationController resident) => HasResidentGroup && resident != null && Array.IndexOf(residents, resident) >= 0;
    public FireEvacuationController FindResident(string id)
    {
        if (HasResidentGroup) foreach (var resident in residents) if (resident != null && resident.persistentId == id) return resident;
        return null;
    }
    public bool CanRescueResident(string id)
    {
        var resident = FindResident(id);
        return incidentActive && remainingTime > 0 && !IsPouring && resident != null &&
            resident.State == FireResidentState.WaitingForRescue && resident.isActiveAndEnabled &&
            resident.agent != null && resident.agent.gameObject.activeInHierarchy && resident.safeZone != null;
    }
    public bool TryBeginResidentRescue(string id)
    {
        if (!CanRescueResident(id) || UIState.BlocksGameplayInput || Time.timeScale <= 0) return false;
        FindResident(id).SetState(FireResidentState.Evacuating);
        SynchronizeResidentFlags();
        RefreshHUD(); PublishProgress();
        return true;
    }
    public bool IsResidentEvacuating(FireEvacuationController resident) => incidentActive &&
        OwnsResident(resident) && resident.State == FireResidentState.Evacuating;

    bool ValidateResidentConfiguration()
    {
        if (!HasResidentGroup) return true;
        var ids = new HashSet<string>();
        var actors = new HashSet<GameObject>();
        var slots = new HashSet<FireSafeZone>();
        var slotIds = new HashSet<string>();
        foreach (var resident in residents)
            if (resident == null || string.IsNullOrWhiteSpace(resident.persistentId) || !ids.Add(resident.persistentId) ||
                resident.incident != this || resident.agent == null || !actors.Add(resident.agent.gameObject) ||
                resident.safeZone == null || !slots.Add(resident.safeZone) || resident.spawnAnchor == null || string.IsNullOrWhiteSpace(resident.safeSlotId) || !slotIds.Add(resident.safeSlotId))
            { Debug.LogError("[FireIncident] Missing/duplicate resident ID, actor, safe slot or owner. Refusing unsafe save.", this); return false; }
        return true;
    }
    void ResetResidentGroup()
    {
        if (!HasResidentGroup) return;
        unmappedResidents.Clear();
        foreach (var resident in residents) if (resident != null) resident.ResetResident();
        SynchronizeResidentFlags();
    }
    void ShowResidentGroup()
    {
        if (!HasResidentGroup) return;
        foreach (var resident in residents) if (resident != null && resident.agent != null)
            resident.agent.gameObject.SetActive(true);
        if (npcSafe != null) npcSafe.SetActive(false);
        if (npcAffected != null) npcAffected.SetActive(false);
    }
    void SynchronizeResidentFlags()
    {
        if (!HasResidentGroup) return;
        npcRescued = SafeResidents == TotalResidents;
        rescueMoving = EvacuatingResidents > 0;
    }
    bool CompleteResident(FireEvacuationController resident)
    {
        if (!IsResidentEvacuating(resident) || remainingTime <= 0 || resident.agent == null || resident.safeZone == null ||
            !resident.safeZone.Contains(resident.agent.transform.position)) return false;
        foreach (var hazard in resident.agent.hazards)
            if (hazard != null && hazard.Contains(resident.agent.transform.position, resident.agent.Motor.radius)) return false;
        resident.SetState(FireResidentState.Safe);
        resident.Stop();
        SynchronizeResidentFlags(); RefreshHUD(); PublishProgress();
        Debug.Log("[FireIncident] Đã đưa " + resident.displayName + " đến nơi an toàn (" + SafeResidents + "/" + TotalResidents + ").", this);
        return true;
    }
    FireResidentSaveData[] CaptureResidents(bool outcomeFailure = false)
    {
        var result = new List<FireResidentSaveData>();
        foreach (var resident in residents) if (resident != null)
        {
            var data = resident.CaptureResident();
            if (outcomeFailure && data.state != FireResidentState.Safe)
                data.state = FireResidentState.Affected;
            result.Add(data);
        }
        result.AddRange(unmappedResidents);
        return result.ToArray();
    }
    internal static bool ValidResidents(FireResidentSaveData[] records)
    {
        if (records == null || records.Length == 0) return false;
        var ids = new HashSet<string>();
        foreach (var r in records)
            if (r == null || string.IsNullOrWhiteSpace(r.persistentId) || !ids.Add(r.persistentId) ||
                !Enum.IsDefined(typeof(FireResidentState), r.state) || !ValidPose(r.position, r.rotation) ||
                !IsFinite(r.elapsedSeconds) || r.elapsedSeconds < 0 || r.reachedSafety != (r.state == FireResidentState.Safe) ||
                ((r.state == FireResidentState.Evacuating || r.state == FireResidentState.Safe) && !r.startedEvacuation)) return false;
        return true;
    }
    internal static bool ValidPose(Vector3 p, Quaternion q) => IsFinite(p.x) && IsFinite(p.y) && IsFinite(p.z) &&
        IsFinite(q.x) && IsFinite(q.y) && IsFinite(q.z) && IsFinite(q.w) && Quaternion.Dot(q, q) > .0001f;

    void RestoreResidents(FireIncidentSaveData data)
    {
        if (!HasResidentGroup) return;
        unmappedResidents.Clear();
        if (data.version >= 2 && data.residents != null)
            foreach (var record in data.residents) if (FindResident(record.persistentId) == null) unmappedResidents.Add(record);
        for (int i = 0; i < residents.Length; i++)
        {
            var resident = residents[i];
            var record = data.version >= 2 && data.residents != null
                ? Array.Find(data.residents, r => r.persistentId == resident.persistentId) : null;
            if (record == null)
            {
                FireResidentState state = FireResidentState.WaitingForRescue;
                if (data.status == FireIncidentStatus.Completed) state = FireResidentState.Safe;
                else if (i == 0 && data.version == 1 && data.npcRescued) state = FireResidentState.Safe;
                else if (data.status == FireIncidentStatus.Failed) state = FireResidentState.Affected;
                else if (i == 0 && data.version == 1 && data.rescueMoving) state = FireResidentState.Evacuating;
                record = new FireResidentSaveData { persistentId = resident.persistentId, state = state,
                    position = state == FireResidentState.Safe ? resident.safeZone.transform.position : resident.spawnAnchor.position,
                    rotation = resident.spawnAnchor.rotation, reachedSafety = state == FireResidentState.Safe,
                    startedEvacuation = state == FireResidentState.Safe || state == FireResidentState.Evacuating,
                    safeSlotId = resident.safeSlotId };
                if (i == 0 && data.version == 1 && data.status == FireIncidentStatus.Active && !data.npcRescued)
                {
                    record.position = data.rescuePosition; record.rotation = data.rescueRotation;
                    record.usedFallback = data.evacuationUsedFallback; record.fallbackReason = data.evacuationFallbackReason;
                    record.mode = data.evacuationMode;
                }
                if (i > 0 && data.status == FireIncidentStatus.Active)
                    record.position = SeparateNewResidentSpawn(i, record.position);
            }
            resident.RestoreResident(record);
            resident.agent.gameObject.SetActive(data.status != FireIncidentStatus.NotStarted);
        }
        if (npcSafe != null) npcSafe.SetActive(false);
        if (npcAffected != null) npcAffected.SetActive(false);
        SynchronizeResidentFlags();
    }
    Vector3 SeparateNewResidentSpawn(int index, Vector3 preferred)
    {
        var actor = residents[index];
        bool Separated(Vector3 candidate)
        {
            for (int previous = 0; previous < index; previous++)
            {
                Vector3 gap = candidate - residents[previous].agent.transform.position; gap.y = 0;
                float clearance = actor.agent.Motor.radius + residents[previous].agent.Motor.radius + .15f;
                if (gap.sqrMagnitude < clearance * clearance) return false;
            }
            return true;
        }
        if (Separated(preferred)) return preferred;
        // Only newly introduced actors may shift during migration. Never move a saved resident.
        for (int ring = 1; ring <= 12; ring++) for (int direction = 0; direction < 16; direction++)
        {
            Vector3 candidate = preferred + Quaternion.Euler(0, direction * 22.5f, 0) * Vector3.forward * ring * .5f;
            if (!Separated(candidate) || !actor.agent.Motor.GroundAt(candidate, out float ground)) continue;
            candidate.y = ground;
            if (actor.agent.Motor.CanStep(candidate, candidate + Vector3.right * .01f, actor.agent.hazards, true)) return candidate;
        }
        Debug.LogWarning("[FireIncident] No free migration spawn near " + actor.persistentId + "; preserving anchor and allowing separating motion only.", this);
        return preferred;
    }
    void ApplyResidentOutcome(FireIncidentSaveData data)
    {
        if (!HasResidentGroup) return;
        foreach (var resident in residents)
        {
            if (data.status == FireIncidentStatus.Failed && resident.State != FireResidentState.Safe)
                resident.SetState(FireResidentState.Affected);
            resident.Stop();
            resident.agent.gameObject.SetActive(true);
        }
        if (npcSafe != null) npcSafe.SetActive(false);
        if (npcAffected != null) npcAffected.SetActive(false);
        SynchronizeResidentFlags();
    }
    public static int FailureTrustPenalty(int safe, int total)
    {
        if (total <= 0 || safe <= 0) return -15;
        if (safe >= total) return -5;
        return 3L * safe >= 2L * total ? -8 : -12;
    }
}
