namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class FileUtilsTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp() => _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    [Test]
    public void SafeCopy_CopiesContentAndCreatesDestinationDirectory()
    {
        Directory.CreateDirectory(_root);
        var source = Path.Combine(_root, "source.txt");
        var destination = Path.Combine(_root, "nested", "destination.txt");
        File.WriteAllText(source, "content");

        FileUtils.SafeCopy(destination, source);

        Assert.That(File.ReadAllText(destination), Is.EqualTo("content"));
    }

    [Test]
    public void ForceDelete_DeletesExistingFile()
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, "delete.txt");
        File.WriteAllText(file, "content");

        FileUtils.ForceDelete(file);

        Assert.That(File.Exists(file), Is.False);
    }

    [Test]
    public void Shield_RemovesInvalidFileNameCharacters()
    {
        var value = FileUtils.Shield("report/name", "-");

        Assert.That(value, Does.Not.Contain('/'));
    }
}
