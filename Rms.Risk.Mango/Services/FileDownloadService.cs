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
using Rms.Risk.Mango.Controllers;
using Rms.Risk.Mango.Interfaces;
using Rms.Service.Bootstrap.Security;

namespace Rms.Risk.Mango.Services;

/// <summary>Prepares temporary files and protected download links.</summary>
/// <param name="storage">Temporary file storage.</param>
/// <param name="passwords">Download link protection.</param>
/// <param name="tokens">Single-use download token service.</param>
public sealed class FileDownloadService(
    ITempFileStorage storage,
    IPasswordManager passwords,
    ISingleUseTokenService tokens) : IFileDownloadService
{
    /// <inheritdoc />
    public async Task<IPreparedFileDownload> Prepare(ReadOnlyMemory<byte> content, string fileName, CancellationToken token = default)
    {
        var path = storage.GetTempFileName(nameof(FileDownloadService));
        try
        {
            await File.WriteAllBytesAsync(path, content, token);
            return new PreparedDownload(DownloadController.GetDownloadLink(passwords, tokens, path, fileName), path);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private sealed class PreparedDownload(string url, string path) : IPreparedFileDownload
    {
        public string Url => url;
        public void Dispose() => File.Delete(path);
    }
}
