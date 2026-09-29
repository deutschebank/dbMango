using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Rms.Risk.Mango.Controllers;

namespace Tests.Rms.Risk.Mango.Controllers;

[TestFixture]
public class AfhEditorControllerTests
{
    [Test]
    public void Analyze_RejectsEmptyScript()
    {
        var result = Create().Analyze(new AnalysisRequest { Script = " " });

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public void GetStage_ReturnsNotFoundForUnknownKeyword()
    {
        var result = Create().GetStage("NOT_A_STAGE");

        Assert.That(result.Result, Is.TypeOf<NotFoundObjectResult>());
    }

    [Test]
    public void GetStageKeywords_ReturnsSortedKeywords()
    {
        var result = Create().GetStageKeywords();
        var ok = (OkObjectResult)result.Result!;
        var values = ((IEnumerable<string>)ok.Value!).ToArray();

        Assert.That(values, Is.Ordered);
        Assert.That(values, Is.Not.Empty);
    }

    private static AfhEditorController Create() => new(Mock.Of<ILogger<AfhEditorController>>());
}
