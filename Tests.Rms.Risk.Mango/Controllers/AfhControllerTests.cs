using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Rms.Risk.Mango.Controllers;

namespace Tests.Rms.Risk.Mango.Controllers;

[TestFixture]
public class AfhControllerTests
{
    [Test]
    public async Task FromScriptToJson_ReturnsBadRequestForInvalidScript()
    {
        var controller = Create();
        controller.ControllerContext = new() { HttpContext = new DefaultHttpContext() };
        controller.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("invalid }"));

        var result = await controller.FromScriptToJson();

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task Format_ReturnsBadRequestForInvalidScript()
    {
        var controller = Create();
        controller.ControllerContext = new() { HttpContext = new DefaultHttpContext() };
        controller.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("invalid }"));

        var result = await controller.Format();

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public void FromJsonToScript_ReturnsBadRequestForInvalidInput()
    {
        var result = Create().FromJsonToScript(new System.Text.Json.Nodes.JsonArray(System.Text.Json.Nodes.JsonValue.Create("invalid")));

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    private static AfhController Create() => new(Mock.Of<ILogger<AfhController>>());
}
