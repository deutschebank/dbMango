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
internal class FileUtilsTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp() => _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    [Test]
    public void SafeCopy_CopiesContentAndCreatesDestinationDirectory()
    {
        Directory.CreateDirectory(_root);
        var source = Path.Combine(_root, "source.txt");
        var destination = Path.Combine(_root, "nested", "destination.txt");
        File.WriteAllText(source, "content");

        FileUtils.SafeCopy(destination, source);

        Assert.That(File.ReadAllText(destination), Is.EqualTo("content"));
    }

    [Test]
    public void ForceDelete_DeletesExistingFile()
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, "delete.txt");
        File.WriteAllText(file, "content");

        FileUtils.ForceDelete(file);

        Assert.That(File.Exists(file), Is.False);
    }

    [Test]
    public void Shield_RemovesInvalidFileNameCharacters()
    {
        var value = FileUtils.Shield("report/name", "-");

        Assert.That(value, Does.Not.Contain('/'));
    }

    [Test]
    public void CombineSafePath_ResolvesInsideBaseDirectoryAndSanitizesTraversal()
    {
        Directory.CreateDirectory(_root);
        var fullRoot = Path.GetFullPath(_root) + Path.DirectorySeparatorChar;

        var valid = FileUtils.CombineSafePath(_root, "abc-123", ".json");
        Assert.IsTrue(valid.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(valid.EndsWith("abc-123.json", StringComparison.OrdinalIgnoreCase));

        var sanitized = FileUtils.CombineSafePath(_root, @"..\..\etc\passwd", ".json");
        Assert.IsTrue(sanitized.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(sanitized.Contains(".."));

        Assert.Throws<ArgumentException>(() => FileUtils.CombineSafePath("", "abc"));
        Assert.Throws<ArgumentException>(() => FileUtils.CombineSafePath(_root, "   "));
        Assert.Throws<ArgumentException>(() => FileUtils.CombineSafePath(_root, ".."));
    }
}
