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

/// <summary>Provides disconnect-safe browser JavaScript interop for URL updates, clipboard operations, and local storage.</summary>
public interface IBrowserInteropService
{
    /// <summary>Updates the browser URL without triggering a full navigation.</summary>
    Task ChangeUrlAsync(string url);

    /// <summary>Writes text to the browser clipboard and returns whether the operation succeeded.</summary>
    Task<bool> CopyToClipboardAsync(string text);

    /// <summary>Reads text from the browser clipboard, returning null on failure.</summary>
    Task<string?> ReadFromClipboardAsync();

    /// <summary>Reads a raw string value from browser localStorage.</summary>
    Task<string?> GetLocalStorageAsync(string key);

    /// <summary>Writes a raw string value to browser localStorage.</summary>
    Task SetLocalStorageAsync(string key, string value);

    /// <summary>Reads and deserializes a JSON value from browser localStorage.</summary>
    Task<T?> GetLocalStorageJsonAsync<T>(string key);

    /// <summary>Serializes and writes a JSON value to browser localStorage.</summary>
    Task SetLocalStorageJsonAsync<T>(string key, T value);
}
