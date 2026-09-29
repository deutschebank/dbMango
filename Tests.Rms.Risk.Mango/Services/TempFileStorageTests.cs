namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class TempFileStorageTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    [Test]
    public void Constructor_CreatesDedicatedFolderUnderRequestedRoot()
    {
        using var storage = new TempFileStorage(_root);

        Assert.That(Directory.Exists(storage.TempFolder), Is.True);
        Assert.That(storage.TempFolder, Does.StartWith(_root));
    }

    [Test]
    public void GetTempFileName_ReturnsDistinctShieldedNames()
    {
        using var storage = new TempFileStorage(_root);

        var first = storage.GetTempFileName("report/name");
        var second = storage.GetTempFileName("report/name");

        Assert.That(first, Is.Not.EqualTo(second));
        Assert.That(Path.GetDirectoryName(first), Is.EqualTo(storage.TempFolder));
        Assert.That(Path.GetFileName(first), Does.Not.Contain('/'));
    }

    [Test]
    public void Dispose_DeletesDedicatedFolder()
    {
        var storage = new TempFileStorage(_root);
        var folder = storage.TempFolder;
        File.WriteAllText(storage.GetTempFileName("content"), "test");

        storage.Dispose();

        Assert.That(Directory.Exists(folder), Is.False);
    }
}
