using Rms.Risk.Mango.Controllers;
using Rms.Risk.Mango.Services;
using Rms.Service.Bootstrap.Security;

namespace Tests.Rms.Risk.Mango.Controllers;

[TestFixture]
public class DownloadControllerTests
{
    [Test]
    public void GetDownloadLink_EncryptsPathAndEscapesRequestedFileName()
    {
        var tokens = new Mock<ISingleUseTokenService>();
        tokens.Setup(x => x.GetSingleUseToken()).Returns("token");
        var passwords = new Mock<IPasswordManager>();
        passwords.Setup(x => x.EncryptPassword("c:/temp/input.csv")).Returns("secret value");

        var link = DownloadController.GetDownloadLink(passwords.Object, tokens.Object, "c:/temp/input.csv", "report data.csv");

        Assert.That(link, Is.EqualTo("api/download/data/token/secret%20value?fileName=report%20data.csv"));
    }

    [Test]
    public void GetCsv_RejectsInvalidSingleUseToken()
    {
        var tokens = new Mock<ISingleUseTokenService>();
        tokens.Setup(x => x.CheckSingleUseToken("expired")).Returns(false);
        var controller = new DownloadController(tokens.Object, Mock.Of<IPasswordManager>());

        Assert.That(async () => await controller.GetCsv("expired", "secret", null), Throws.TypeOf<ApplicationException>());
    }

    [Test]
    public async Task GetCsv_ReturnsTypedFileResultForValidTokenAndFile()
    {
        var file = Path.GetTempFileName();
        try
        {
            var tokens = new Mock<ISingleUseTokenService>();
            tokens.Setup(x => x.CheckSingleUseToken("token")).Returns(true);
            var passwords = new Mock<IPasswordManager>();
            passwords.Setup(x => x.DecryptPassword("secret")).Returns(file);
            var controller = new DownloadController(tokens.Object, passwords.Object);

            var result = await controller.GetCsv("token", "secret", "report.csv");

            Assert.That(result.ContentType, Is.EqualTo("text/csv"));
            Assert.That(result.FileDownloadName, Is.EqualTo("report.csv"));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
