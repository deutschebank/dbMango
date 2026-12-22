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
namespace Rms.Risk.Mango.Interfaces;

/// <summary>A prepared download whose resources are released on disposal.</summary>
public interface IPreparedFileDownload : IDisposable
{
    /// <summary>Gets the URL from which the prepared content can be downloaded.</summary>
    string Url { get; }
}

/// <summary>Prepares content for download.</summary>
public interface IFileDownloadService
{
    /// <summary>Prepares content and returns a disposable download handle.</summary>
    /// <param name="content">The file contents.</param>
    /// <param name="fileName">The suggested download file name.</param>
    /// <param name="token">A cancellation token for preparing the file.</param>
    /// <returns>A handle exposing the download URL; dispose it when the download is no longer needed.</returns>
    Task<IPreparedFileDownload> Prepare(ReadOnlyMemory<byte> content, string fileName, CancellationToken token = default);
}
