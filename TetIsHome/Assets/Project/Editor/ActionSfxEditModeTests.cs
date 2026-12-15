using NUnit.Framework;

public class ActionSfxEditModeTests
{
    [Test]
    public void ClipNameMatchesSoundAndVariants()
    {
        Assert.That(ActionSfx.TryParseClipName("Sweep", out var a), Is.True);
        Assert.That(a, Is.EqualTo(ActionSound.Sweep));

        Assert.That(ActionSfx.TryParseClipName("LightAttack_3", out var b), Is.True);
        Assert.That(b, Is.EqualTo(ActionSound.LightAttack));
    }

    [Test]
    public void UnknownOrWrongCaseNamesAreIgnored()
    {
        Assert.That(ActionSfx.TryParseClipName("sweep", out _), Is.False, "Ten file phai dung hoa / thuong nhu enum");
        Assert.That(ActionSfx.TryParseClipName("Quet_nha", out _), Is.False);
        Assert.That(ActionSfx.TryParseClipName("3", out _), Is.False, "So khong duoc coi la ten tieng");
    }

    [Test]
    public void InteractionPromptsMapToSounds()
    {
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Quét nhà"), Is.EqualTo(ActionSound.Sweep));
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Lau bàn"), Is.EqualTo(ActionSound.Wipe));
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Mở cửa"), Is.EqualTo(ActionSound.DoorOpen));
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Bốc gạo nếp (3 phần)"), Is.EqualTo(ActionSound.TakeIngredient));
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Cho chó ăn (Còn 2)"), Is.EqualTo(ActionSound.FeedDog));
        // Goi y "chua lam duoc" thi im
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Cần nhặt chổi để quét nhà"), Is.Null);
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Chưa thể cho chó ăn"), Is.Null);
        Assert.That(ActionSfxAutoHooks.SoundForPrompt("Thúng gạo nếp đã hết"), Is.Null);
    }
}
