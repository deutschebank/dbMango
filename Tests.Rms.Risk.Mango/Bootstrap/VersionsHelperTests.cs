/* 
 *                                dbMango
 *
 * Copyright 2025 Deutsche Bank AG
 * SPDX-License-Identifier: Apache-2.0
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using Rms.Service.Bootstrap;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class VersionsHelperTests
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
