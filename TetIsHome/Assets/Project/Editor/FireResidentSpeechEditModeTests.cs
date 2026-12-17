using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public sealed class FireResidentSpeechEditModeTests
{
    [Test] public void DefaultProfilesHaveDistinctIdsAndUniqueNonEmptySentences()
    {
        var profiles = FireResidentSpeechCatalog.CreateDefaults();
        Assert.That(profiles.Length, Is.EqualTo(3));
        Assert.That(profiles.Select(p => p.persistentId).Distinct().Count(), Is.EqualTo(3));
        var all = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in profiles) for (int channel = 0; channel < 4; channel++)
        {
            var bank = profile.Lines((FireSpeechChannel)channel);
            Assert.That(bank.Length, Is.GreaterThanOrEqualTo(2));
            foreach (var line in bank) { Assert.That(string.IsNullOrWhiteSpace(line), Is.False); Assert.That(all.Add(line.Trim()), Is.True, line); }
        }
    }
    [Test] public void DeckDoesNotRepeatAfterExhaustion()
    {
        var used = new HashSet<string>(); var deck = new FireSpeechDeck(new[] { "Một", "Hai", "Ba" }, new Random(15), used);
        var result = new List<string>();
        while (deck.TryNext(out string line)) result.Add(line);
        Assert.That(result, Is.EquivalentTo(new[] { "Một", "Hai", "Ba" }));
        for (int i = 0; i < 20; i++) Assert.That(deck.TryNext(out _), Is.False);
    }
    [Test] public void SharedHistoryPreventsRepeatsAcrossPeopleAndChannels()
    {
        var used = new HashSet<string>(); var rng = new Random(3);
        var first = new FireSpeechDeck(new[] { "Giúp với!" }, rng, used);
        var other = new FireSpeechDeck(new[] { "Giúp với!", "Bên này!", "  " }, rng, used);
        Assert.That(first.TryNext(out _)); Assert.That(other.TryNext(out string line)); Assert.That(line, Is.EqualTo("Bên này!"));
        Assert.That(other.TryNext(out _), Is.False);
    }
    [Test] public void NewSessionGetsFreshHistoryAndEmptyBanksAreSafe()
    {
        var used = new HashSet<string>(); var rng = new Random(7);
        var first = new FireSpeechDeck(new[] { "Cảm ơn!" }, rng, used); Assert.That(first.TryNext(out _));
        var continued = new FireSpeechDeck(new[] { "Cảm ơn!" }, rng, used); Assert.That(continued.TryNext(out _), Is.False);
        used.Clear(); var nextSession = new FireSpeechDeck(new[] { "Cảm ơn!" }, rng, used); Assert.That(nextSession.TryNext(out _));
        Assert.That(new FireSpeechDeck(null, rng, used).TryNext(out _), Is.False);
    }
    [Test] public void SpeechShuffleDoesNotConsumeGameplayUnityRandom()
    {
        var previous = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(919); var expectedState = UnityEngine.Random.state;
            float expected = UnityEngine.Random.value; UnityEngine.Random.state = expectedState;
            var deck = new FireSpeechDeck(new[] { "A", "B", "C" }, new Random(8), new HashSet<string>()); deck.TryNext(out _);
            Assert.That(UnityEngine.Random.value, Is.EqualTo(expected));
        }
        finally { UnityEngine.Random.state = previous; }
    }
}
