using System;
using UnityEngine;

/// <summary>Gameplay sound/disturbance notification. This does not analyze microphone audio.</summary>
public static class WorldStimulus
{
    public enum Kind { Footstep, Disturbance }
    public static event Action<Vector3, float, Kind, GameObject> Emitted;

    public static void Emit(Vector3 position, float radius, Kind kind, GameObject source)
    {
        if (radius > 0f) Emitted?.Invoke(position, radius, kind, source);
    }
}
