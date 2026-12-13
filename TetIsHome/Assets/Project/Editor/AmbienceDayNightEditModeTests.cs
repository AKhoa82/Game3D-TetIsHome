using NUnit.Framework;
using UnityEngine;

public class AmbienceDayNightEditModeTests
{
    [Test]
    public void DayVolume_FullAtDay_DropsToNightLevelAtNight()
    {
        Assert.That(AmbienceDayNight.DayVolumeFactor(0f, 0.12f), Is.EqualTo(1f).Within(1e-4f));
        Assert.That(AmbienceDayNight.DayVolumeFactor(1f, 0.12f), Is.EqualTo(0.12f).Within(1e-4f));
        Assert.That(AmbienceDayNight.DayVolumeFactor(0.5f, 0f), Is.EqualTo(0.5f).Within(1e-4f));
    }

    [Test]
    public void DayVolume_ClampsNightFactor()
    {
        Assert.That(AmbienceDayNight.DayVolumeFactor(2f, 0.2f), Is.EqualTo(0.2f).Within(1e-4f));
        Assert.That(AmbienceDayNight.DayVolumeFactor(-1f, 0.2f), Is.EqualTo(1f).Within(1e-4f));
    }

    [Test]
    public void MarketIsQuieterAtMidnightThanNoon()
    {
        float noon = AmbienceDayNight.DayVolumeFactor(DayNightManager.NightFactorAt(12f * 60f), 0.12f);
        float midnight = AmbienceDayNight.DayVolumeFactor(DayNightManager.NightFactorAt(23f * 60f), 0.12f);
        Assert.That(noon, Is.GreaterThan(0.95f));
        Assert.That(midnight, Is.LessThan(0.2f));
    }

    [Test]
    public void ReleaseSource_UntrackedSource_ReturnsCurrentVolume()
    {
        var go = new GameObject("AmbienceTest");
        try
        {
            var source = go.AddComponent<AudioSource>();
            source.volume = 0.37f;
            Assert.That(GameSettings.ReleaseSource(source), Is.EqualTo(0.37f).Within(1e-4f));
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
