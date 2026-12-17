using NUnit.Framework;
using UnityEngine;

public class PerceptionFusionTests
{
    // Also callable from Unity batchmode when the Test Runner writes no XML result.
    public static void RunBatchChecks()
    {
        var checks = new PerceptionFusionTests();
        checks.SoundAloneInvestigatesButDoesNotConfirmTarget();
        checks.SightConfirmsAndBothSignalsDecay();
        checks.EvaluationModesExcludeDisabledChannel();
        Debug.Log("PerceptionFusionTests: 3 checks passed");
    }
    [Test]
    public void SoundAloneInvestigatesButDoesNotConfirmTarget()
    {
        var fusion = new PerceptionFusion();
        fusion.Hear(new Vector3(2, 0, 3), 0.8f);
        Assert.IsTrue(fusion.ShouldInvestigate);
        Assert.IsFalse(fusion.HasVisualConfirmation);
        Assert.AreEqual(new Vector3(2, 0, 3), fusion.InvestigatePosition);
    }

    [Test]
    public void SightConfirmsAndBothSignalsDecay()
    {
        var fusion = new PerceptionFusion();
        fusion.Hear(Vector3.right, 0.8f);
        fusion.See(Vector3.forward);
        Assert.IsTrue(fusion.HasVisualConfirmation);
        Assert.Greater(fusion.CombinedConfidence, fusion.SoundConfidence);
        fusion.Tick(5f);
        Assert.IsFalse(fusion.ShouldInvestigate);
    }

    [Test]
    public void EvaluationModesExcludeDisabledChannel()
    {
        var fusion = new PerceptionFusion { EvaluationMode = PerceptionFusion.Mode.VisionOnly };
        fusion.Hear(Vector3.one, 1f);
        Assert.AreEqual(0f, fusion.CombinedConfidence);
        fusion.EvaluationMode = PerceptionFusion.Mode.HearingOnly;
        fusion.See(Vector3.one);
        Assert.AreEqual(0f, fusion.CombinedConfidence);
    }
}
