using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rms.Service.Bootstrap.Health;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
public class HealthCheckResponseWriterTests
{
    [Test]
    public async Task WriteResponse_WritesJsonStatusAndEntryDetails()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var report = new HealthReport(new Dictionary<string, HealthReportEntry>
        {
            ["mongo"] = new(HealthStatus.Healthy, "Connected", TimeSpan.Zero, null, new Dictionary<string, object> { ["host"] = "local" })
        }, HealthStatus.Healthy, TimeSpan.Zero);

        await HealthCheckResponseWriter.WriteResponse(context, report);
        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();

        Assert.That(context.Response.ContentType, Is.EqualTo("application/json; charset=utf-8"));
        Assert.That(text, Does.Contain("\"status\": \"Healthy\""));
        Assert.That(text, Does.Contain("\"mongo\""));
        Assert.That(text, Does.Contain("\"Connected\""));
    }
}
