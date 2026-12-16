using System;
using UnityEngine;

public enum FireIncidentStatus
{
    NotStarted = 0,
    Active = 1,
    Completed = 2,
    Failed = 3
}

public enum FireResidentState { WaitingForRescue, Evacuating, Safe, Affected }

[Serializable]
public sealed class FireResidentSaveData
{
    public string persistentId;
    public FireResidentState state;
    public Vector3 position;
    public Quaternion rotation = Quaternion.identity;
    public bool startedEvacuation;
    public bool reachedSafety;
    public string mode;
    public bool usedFallback;
    public string fallbackReason;
    public string safeSlotId;
    public float elapsedSeconds;
}

[Serializable]
public class FireIncidentSaveData
{
    public int version = 1;

    public FireIncidentStatus status =
        FireIncidentStatus.NotStarted;

    public float randomDelay;
    public float remainingTime;

    public bool hasWater;
    public bool npcRescued;
    public bool rescueMoving;
    public int rescueStage;

    public Vector3 rescuePosition;
    public Quaternion rescueRotation = Quaternion.identity;

    public string[] burningPoints = new string[0];
    public string[] extinguishedPoints = new string[0];

    public bool rewardClaimed;
    // Optional v1 extension; old saves retain pose/stage and default to the current policy.
    public string evacuationMode;
    public string evacuationFallbackReason;
    public bool evacuationUsedFallback;
    // Schema v2: legacy fields above remain readable for migration and older tools.
    public FireResidentSaveData[] residents;
    public float configuredDuration;
}
