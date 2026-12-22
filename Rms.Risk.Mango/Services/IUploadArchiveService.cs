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
namespace Rms.Risk.Mango.Services;

/// <summary>Stages uploaded archive streams into temporary storage and inspects collection directories inside ZIP archives.</summary>
public interface IUploadArchiveService
{
    /// <summary>Copies an uploaded stream to a new temporary file and returns its path.</summary>
    Task<string> SaveUploadedStreamAsync(Stream sourceStream, string prefix = "Uploaded", CancellationToken cancellationToken = default);

    /// <summary>Reads distinct top-level directory names from a ZIP archive.</summary>
    IReadOnlyList<string> GetZipCollectionDirectories(string archivePath);
}
