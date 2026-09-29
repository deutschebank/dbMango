using Rms.Service.Bootstrap;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
public class VersionsHelperTests
{
    [Test]
    public void PlatformId_UsesCurrentArchitecture()
    {
        Assert.That(VersionsHelper.PlatformId, Does.EndWith(System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()));
    }

    [Test]
    public void RuntimeMetadata_IsAvailable()
    {
        Assert.That(VersionsHelper.NetRuntimeVersion, Is.Not.Empty);
        Assert.That(VersionsHelper.OSVersion, Is.Not.Empty);
    }

    [Test]
    public void IsInContainer_ReflectsKnownContainerEnvironmentVariables()
    {
        var original = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER");
        try
        {
            Environment.SetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER", "true");
            Assert.That(VersionsHelper.IsInContainer(), Is.True);
        }
        finally
        {
            Environment.SetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER", original);
        }
    }
}
