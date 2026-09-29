namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class TempFolderHelperTests
{
    [Test]
    public void GetTempFolder_ReturnsExistingDirectory()
    {
        var folder = TempFolderHelper.GetTempFolder();

        Assert.That(Directory.Exists(folder), Is.True);
    }

    [Test]
    public void GetTempFileName_ReturnsPathInsideTempFolder()
    {
        var file = TempFolderHelper.GetTempFileName("dbMango-test");

        Assert.That(Path.GetDirectoryName(file), Is.EqualTo(TempFolderHelper.GetTempFolder()));
        Assert.That(Path.GetExtension(file), Is.EqualTo(".tmp"));
    }

    [Test]
    public void GetTempFileName_ReturnsUniquePaths()
    {
        var first = TempFolderHelper.GetTempFileName();
        var second = TempFolderHelper.GetTempFileName();

        Assert.That(first, Is.Not.EqualTo(second));
    }
}
