using NUnit.Framework;
using UnityEngine;

public class GameSfxEditModeTests
{
    [Test]
    public void Chimes_AreQueuedOneAfterAnother()
    {
        float next = 0f, last = -10f;
        float quest = GameSfx.Schedule(GameSfx.Sound.QuestComplete, 5f, ref next, ref last);
        float trust = GameSfx.Schedule(GameSfx.Sound.TrustUp, 5f, ref next, ref last);

        Assert.That(quest, Is.EqualTo(0f).Within(1e-4f));
        Assert.That(trust, Is.GreaterThan(0.3f), "tieng Niem Tin phai doi tieng ting quest xong");
    }

    [Test]
    public void Pickup_RightAfterQuestChime_IsSkipped()
    {
        float next = 0f, last = -10f;
        GameSfx.Schedule(GameSfx.Sound.QuestComplete, 5f, ref next, ref last);
        Assert.That(GameSfx.Schedule(GameSfx.Sound.ItemPickup, 5.05f, ref next, ref last), Is.LessThan(0f));
        Assert.That(GameSfx.Schedule(GameSfx.Sound.ItemPickup, 7f, ref next, ref last), Is.EqualTo(0f));
    }

    [Test]
    public void ManyChimesAtOnce_DropTheOverflow()
    {
        float next = 0f, last = -10f;
        int played = 0;
        for (int i = 0; i < 10; i++)
        {
            if (GameSfx.Schedule(GameSfx.Sound.TrustDown, 1f, ref next, ref last) >= 0f)
                played++;
        }

        Assert.That(played, Is.InRange(2, 4), "giao thua nhieu quest that bai cung luc khong duoc keu 10 lan");
    }

    [Test]
    public void GameMusic_SilentInMenuAndEnding_PlaysInMaps()
    {
        Assert.That(GameMusic.PlaysIn("01_Intro"), Is.False);
        Assert.That(GameMusic.PlaysIn("07_Ending"), Is.False);
        foreach (var map in new[] { "02_House", "03_ResidentialArea", "MapCho", "05_Suburban" })
            Assert.That(GameMusic.PlaysIn(map), Is.True, map);
    }

    [Test]
    public void GameMusic_SilentWhileLoadingOrEnding()
    {
        Assert.That(GameMusic.ShouldPlay(true, false, false), Is.True);
        Assert.That(GameMusic.ShouldPlay(true, true, false), Is.False, "dang chuyen man");
        Assert.That(GameMusic.ShouldPlay(true, false, true), Is.False, "ket thuc dang chieu");
        Assert.That(GameMusic.ShouldPlay(false, false, false), Is.False, "menu / 07_Ending");
    }

    [Test]
    public void FireworkSegments_StayInsideClip()
    {
        Assert.That(EndingFireworksAudio.SegmentStart(71f, 0f), Is.EqualTo(0f));
        Assert.That(EndingFireworksAudio.SegmentStart(71f, 1f), Is.LessThanOrEqualTo(71f - 2.2f));
        Assert.That(EndingFireworksAudio.SegmentStart(1f, 0.5f), Is.EqualTo(0f), "file ngan hon 1 doan");
    }

    [Test]
    public void AllSoundFiles_ExistInResources()
    {
        foreach (GameSfx.Sound sound in System.Enum.GetValues(typeof(GameSfx.Sound)))
            if (sound != GameSfx.Sound.QuestOpen) // dung chung tieng mo tui do
                Assert.That(Resources.Load<AudioClip>("Audio/UI/" + sound), Is.Not.Null, "Thieu Resources/Audio/UI/" + sound);

        Assert.That(Resources.Load<AudioClip>("Audio/Menu/MenuMusic"), Is.Not.Null);
        Assert.That(Resources.Load<AudioClip>("Audio/Ending/Fireworks"), Is.Not.Null);
    }
}
