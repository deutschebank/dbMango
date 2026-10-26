using Moq;
using NUnit.Framework;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Services;
using Rms.Service.Bootstrap.Security;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class FileDownloadServiceTests
{
    [Test]
    public async Task PreparedDownloadUsesExistingEndpointAndCleansUpAbandonedFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            var storage = new Mock<ITempFileStorage>();
            storage.Setup(x => x.GetTempFileName(nameof(FileDownloadService))).Returns(path);
            var passwords = new Mock<IPasswordManager>();
            passwords.Setup(x => x.EncryptPassword(path)).Returns("encrypted");
            var tokens = new Mock<ISingleUseTokenService>();
            tokens.Setup(x => x.GetSingleUseToken()).Returns("single-use");
            IFileDownloadService service = new FileDownloadService(storage.Object, passwords.Object, tokens.Object);
            using (var download = await service.Prepare(new byte[] { 1, 2, 3 }, "Pivots.zip"))
            {
                Assert.That(download.Url, Is.EqualTo("api/download/data/single-use/encrypted?fileName=Pivots.zip"));
                Assert.That(await File.ReadAllBytesAsync(path), Is.EqualTo(new byte[] { 1, 2, 3 }));
            }
            Assert.That(File.Exists(path), Is.False);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FailedPreparationDeletesPartialFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            var storage = new Mock<ITempFileStorage>();
            storage.Setup(x => x.GetTempFileName(nameof(FileDownloadService))).Returns(path);
            var service = new FileDownloadService(storage.Object, Mock.Of<IPasswordManager>(), Mock.Of<ISingleUseTokenService>());
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.CatchAsync<OperationCanceledException>(() => service.Prepare(new byte[] { 1 }, "Pivots.zip", cancellation.Token));
            Assert.That(File.Exists(path), Is.False);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
