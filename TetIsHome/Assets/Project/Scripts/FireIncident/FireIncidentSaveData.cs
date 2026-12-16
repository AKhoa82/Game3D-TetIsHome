using System;
using UnityEngine;

public enum FireIncidentStatus
{
    NotStarted = 0,
    Active = 1,
    Completed = 2,
    Failed = 3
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
}
