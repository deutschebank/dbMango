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

namespace Rms.Risk.Mango.Services;

/// <summary>Default implementation of <see cref="IUploadArchiveService"/> backed by <see cref="ITempFileStorage"/>.</summary>
public class UploadArchiveService(ITempFileStorage storage) : IUploadArchiveService
{
    /// <inheritdoc />
    public async Task<string> SaveUploadedStreamAsync(Stream sourceStream, string prefix = "Uploaded", CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceStream);

        var fileName = storage.GetTempFileName(prefix);
        await using var fileStream = File.OpenWrite(fileName);
        await sourceStream.CopyToAsync(fileStream, cancellationToken);

        return fileName;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetZipCollectionDirectories(string archivePath)
    {
        if (string.IsNullOrWhiteSpace(archivePath))
            throw new ArgumentException("Archive path must be provided.", nameof(archivePath));

        using var stream     = File.OpenRead(archivePath);
        using var zipArchive = new ZipArchive(stream, ZipArchiveMode.Read);

        var directories = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in zipArchive.Entries)
        {
            var folder = Path.GetDirectoryName(entry.FullName) ?? string.Empty;
            directories.Add(folder);
        }

        return directories
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();
    }
}
