using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class LoadingScreenProgressTests
{
    static float Advance(float current, float target, float delta, float duration = 2.4f) =>
        (float)typeof(LoadingScreen).GetMethod("AdvanceProgress", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { current, target, delta, duration });
    [Test] public void FastUnityLoadDoesNotJumpToNinetyNine()
    {
        Assert.That(Advance(0, .95f, 1f / 60), Is.InRange(0.001f, .01f));
        Assert.That(Advance(0, .95f, 15), Is.LessThan(.03f), "A stalled frame must not skip the animation.");
    }
    [Test] public void ProgressIsMonotonicEvenIfReportedValueFalls()
    {
        Assert.AreEqual(.6f, Advance(.6f, .1f, .016f));
        Assert.That(Advance(.6f, .9f, .016f), Is.GreaterThan(.6f));
    }
    [Test] public void ReadyPhaseMovesThroughIntermediatePercentagesAndStopsAtNinetyFive()
    {
        float value = 0; int frames = 0;
        while (value < .95f && frames++ < 400)
        {
            float next = Advance(value, .95f, 1f / 60);
            Assert.That(next - value, Is.LessThan(.01f)); value = next;
        }
        Assert.That(frames, Is.GreaterThan(100)); Assert.AreEqual(.95f, value);
    }
    [Test] public void ActivationCompletionCanReachExactlyOneHundred()
    {
        float value = .95f;
        for (int i = 0; i < 20; i++) value = Advance(value, 1, 1f / 60, .4f);
        Assert.AreEqual(1f, value);
    }
    [Test] public void PrefabReferencesAreCompleteAndUseExistingArtwork()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Resources/UI/LoadingScreen.prefab");
        var so = new SerializedObject(prefab.GetComponent<LoadingScreen>());
        foreach (var field in new[] { "loadingPanel", "progressFill", "progressText", "sceneNameText", "tipText", "maiFlower" })
            Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, field);
        Assert.That(so.FindProperty("minimumLoadingTime").floatValue, Is.GreaterThanOrEqualTo(2.4f));
    }
}
