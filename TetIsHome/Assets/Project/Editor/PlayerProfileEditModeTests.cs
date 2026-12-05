using NUnit.Framework;

public class PlayerProfileEditModeTests
{
    [Test]
    public void SanitizeTrimsAndCollapsesSpaces()
    {
        Assert.That(PlayerProfile.Sanitize("   Nguyễn    Minh  "), Is.EqualTo("Nguyễn Minh"));
        Assert.That(PlayerProfile.Sanitize("\tAn\n"), Is.EqualTo("An"));
    }

    [Test]
    public void SanitizeRemovesRichTextAndTokenCharacters()
    {
        Assert.That(PlayerProfile.Sanitize("<b>Linh</b>"), Is.EqualTo("bLinh/b"));
        Assert.That(PlayerProfile.Sanitize("{ten}"), Is.EqualTo("ten"));
    }

    [Test]
    public void SanitizeLimitsLengthAndRejectsBlank()
    {
        string longName = PlayerProfile.Sanitize("Một cái tên rất rất dài quá mức");
        Assert.That(longName.Length, Is.LessThanOrEqualTo(PlayerProfile.MaxNameLength));
        Assert.That(PlayerProfile.Sanitize("     "), Is.Empty);
        Assert.That(PlayerProfile.Sanitize(null), Is.Empty);
    }

    [Test]
    public void FormatReplacesNameToken()
    {
        Assert.That(PlayerProfile.Format("Chào {ten}, về rồi à?"),
            Is.EqualTo("Chào " + PlayerProfile.Name + ", về rồi à?"));
        Assert.That(PlayerProfile.Format("Không có tên"), Is.EqualTo("Không có tên"));
        Assert.That(PlayerProfile.Format(null), Is.Null);
    }
}
