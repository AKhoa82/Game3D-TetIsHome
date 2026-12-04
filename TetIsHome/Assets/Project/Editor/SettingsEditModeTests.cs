using NUnit.Framework;
using UnityEngine;

public class SettingsEditModeTests
{
    [Test]
    public void DefaultsMatchDesign()
    {
        var data = new SettingsData();

        Assert.That(data.masterVolume, Is.EqualTo(0.8f));
        Assert.That(data.musicVolume, Is.EqualTo(0.7f));
        Assert.That(data.sfxVolume, Is.EqualTo(0.85f));
        Assert.That(data.voiceVolume, Is.EqualTo(0.75f));
        Assert.That(data.mouseSensitivity, Is.EqualTo(1f));
        Assert.That(data.shadows && data.antiAliasing && data.postProcessing, Is.True);
        Assert.That(data.invertY, Is.False);
    }

    [Test]
    public void ClampFixesOutOfRangeValues()
    {
        var data = new SettingsData
        {
            masterVolume = 2f,
            musicVolume = -1f,
            mouseSensitivity = 99f,
            resolutionWidth = -5,
            displayMode = FullScreenMode.MaximizedWindow
        };

        data.Clamp();

        Assert.That(data.masterVolume, Is.EqualTo(1f));
        Assert.That(data.musicVolume, Is.EqualTo(0f));
        Assert.That(data.mouseSensitivity, Is.EqualTo(SettingsData.MaxSensitivity));
        Assert.That(data.resolutionWidth, Is.EqualTo(0));
        Assert.That(data.displayMode, Is.EqualTo(FullScreenMode.FullScreenWindow));
    }

    [Test]
    public void CloneIsIndependent()
    {
        var data = new SettingsData();
        var copy = data.Clone();
        copy.musicVolume = 0.1f;
        copy.invertY = true;

        Assert.That(data.musicVolume, Is.EqualTo(0.7f));
        Assert.That(data.invertY, Is.False);
    }

    [Test]
    public void JsonRoundTripKeepsValues()
    {
        var data = new SettingsData
        {
            sfxVolume = 0.33f,
            resolutionWidth = 1600,
            resolutionHeight = 900,
            displayMode = FullScreenMode.Windowed,
            antiAliasing = false,
            mouseSensitivity = 1.5f,
            invertY = true
        };

        var loaded = JsonUtility.FromJson<SettingsData>(JsonUtility.ToJson(data));

        Assert.That(loaded.sfxVolume, Is.EqualTo(0.33f));
        Assert.That(loaded.resolutionWidth, Is.EqualTo(1600));
        Assert.That(loaded.displayMode, Is.EqualTo(FullScreenMode.Windowed));
        Assert.That(loaded.antiAliasing, Is.False);
        Assert.That(loaded.mouseSensitivity, Is.EqualTo(1.5f));
        Assert.That(loaded.invertY, Is.True);
    }

    [Test]
    public void VolumeByChannel()
    {
        var data = new SettingsData { musicVolume = 0.1f, sfxVolume = 0.2f, voiceVolume = 0.3f };

        Assert.That(data.GetVolume(AudioChannel.Music), Is.EqualTo(0.1f));
        Assert.That(data.GetVolume(AudioChannel.Sfx), Is.EqualTo(0.2f));
        Assert.That(data.GetVolume(AudioChannel.Voice), Is.EqualTo(0.3f));
    }

    [Test]
    public void LabelsAreVietnamese()
    {
        Assert.That(GameSettings.ResolutionLabel(new Vector2Int(1920, 1080)), Is.EqualTo("1920 x 1080 (16:9)"));
        Assert.That(GameSettings.ResolutionLabel(new Vector2Int(1920, 1200)), Is.EqualTo("1920 x 1200 (16:10)"));
        Assert.That(GameSettings.DisplayModeLabel(FullScreenMode.FullScreenWindow), Is.EqualTo("Toàn màn hình"));
        Assert.That(GameSettings.DisplayModeLabel(FullScreenMode.Windowed), Is.EqualTo("Cửa sổ"));
    }

    [Test]
    public void IconsAreGenerated()
    {
        Assert.That(TetUIIcons.Gear, Is.Not.Null);
        Assert.That(TetUIIcons.RoundRect.border.x, Is.GreaterThan(0f), "RoundRect phai 9-slice duoc");
        Assert.That(TetUIIcons.Pill.rect.width, Is.EqualTo(128f));
    }
}
