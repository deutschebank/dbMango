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
namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class TempFolderHelperTests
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

        Assert.That(
            Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(file)!),
            Is.EqualTo(Path.TrimEndingDirectorySeparator(TempFolderHelper.GetTempFolder())));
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
