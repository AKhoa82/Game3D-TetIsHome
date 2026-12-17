using UnityEngine;

/// <summary>Combines sight confirmation and uncertain sound location with time decay.</summary>
public sealed class PerceptionFusion
{
    public enum Mode { VisionOnly, HearingOnly, Fused }
    public Mode EvaluationMode = Mode.Fused;
    public float SightConfidence { get; private set; }
    public float SoundConfidence { get; private set; }
    public Vector3 LastSeenPosition { get; private set; }
    public Vector3 LastHeardPosition { get; private set; }
    public float CombinedConfidence => Mathf.Clamp01(1f - (1f - SightConfidence) * (1f - SoundConfidence));
    public bool HasVisualConfirmation => EvaluationMode != Mode.HearingOnly && SightConfidence >= 0.75f;
    public bool ShouldInvestigate => CombinedConfidence >= 0.3f && !HasVisualConfirmation;
    public Vector3 InvestigatePosition => SightConfidence >= SoundConfidence ? LastSeenPosition : LastHeardPosition;

    public void Tick(float deltaTime)
    {
        SightConfidence = Mathf.Max(0f, SightConfidence - deltaTime / 2f);
        SoundConfidence = Mathf.Max(0f, SoundConfidence - deltaTime / 4f);
    }

    public void See(Vector3 position)
    {
        if (EvaluationMode == Mode.HearingOnly) return;
        LastSeenPosition = position;
        SightConfidence = 1f;
    }

    public void Hear(Vector3 position, float strength)
    {
        if (EvaluationMode == Mode.VisionOnly) return;
        LastHeardPosition = position;
        SoundConfidence = Mathf.Max(SoundConfidence, Mathf.Clamp01(strength) * 0.6f);
    }
}
