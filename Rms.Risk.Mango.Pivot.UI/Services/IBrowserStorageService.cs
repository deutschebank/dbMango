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
using Microsoft.JSInterop;

namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>Injectable abstraction over browser local storage.</summary>
public interface IBrowserStorageService
{
    /// <summary>Reads a raw string item from local storage, or returns null when missing or unavailable.</summary>
    Task<string?> GetStringAsync(string key, CancellationToken token = default);

    /// <summary>Reads and deserializes a JSON item from local storage.</summary>
    Task<T?> GetAsync<T>(string key, CancellationToken token = default) where T : class;

    /// <summary>Writes a raw string item to local storage.</summary>
    Task SetStringAsync(string key, string value, CancellationToken token = default);

    /// <summary>Serializes and writes an object to local storage.</summary>
    Task SetAsync<T>(string key, T value, CancellationToken token = default) where T : class;
}

/// <summary>Default JS-interop implementation of <see cref="IBrowserStorageService"/>.</summary>
public sealed class BrowserStorageService(IJSRuntime js) : IBrowserStorageService
{
    /// <inheritdoc />
    public Task<string?> GetStringAsync(string key, CancellationToken token = default) =>
        js.LoadFromLocalStorage(key, token);

    /// <inheritdoc />
    public Task<T?> GetAsync<T>(string key, CancellationToken token = default) where T : class =>
        js.LoadFromLocalStorage<T>(key, token);

    /// <inheritdoc />
    public Task SetStringAsync(string key, string value, CancellationToken token = default) =>
        js.SaveToLocalStorage(key, value, token);

    /// <inheritdoc />
    public Task SetAsync<T>(string key, T value, CancellationToken token = default) where T : class =>
        js.SaveToLocalStorage(key, value, token);
}
