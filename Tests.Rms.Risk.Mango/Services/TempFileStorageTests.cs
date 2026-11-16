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
internal class TempFileStorageTests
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
