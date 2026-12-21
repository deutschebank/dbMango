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
using System.IO.Compression;
using System.Text;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class UploadArchiveServiceTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "UploadArchiveTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    [Test]
    public async Task SaveUploadedStreamAsync_WritesStreamToTempStoragePath()
    {
        var targetFile = Path.Combine(_root, "staged.zip");
        var storage    = new Mock<ITempFileStorage>();
        storage.Setup(x => x.GetTempFileName("Uploaded")).Returns(targetFile);

        var service = new UploadArchiveService(storage.Object);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("archive-bytes"));

        var savedPath = await service.SaveUploadedStreamAsync(input, "Uploaded");

        Assert.AreEqual(targetFile, savedPath);
        Assert.AreEqual("archive-bytes", await File.ReadAllTextAsync(savedPath));
    }

    [Test]
    public void GetZipCollectionDirectories_ReturnsSortedDistinctDirectories()
    {
        var zipPath = Path.Combine(_root, "collections.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("trades/001.json");
            archive.CreateEntry("trades/002.json");
            archive.CreateEntry("positions/001.json");
            archive.CreateEntry("root.json");
        }

        var storage = new Mock<ITempFileStorage>();
        var service = new UploadArchiveService(storage.Object);

        var dirs = service.GetZipCollectionDirectories(zipPath);

        Assert.AreEqual(3, dirs.Count);
        Assert.AreEqual("", dirs[0]);
        Assert.AreEqual("positions", dirs[1]);
        Assert.AreEqual("trades", dirs[2]);
    }
}
