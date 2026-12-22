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
using System.Text.Json;
using Microsoft.JSInterop;

namespace Rms.Risk.Mango.Services;

/// <summary>Scoped browser interop wrapper that safely handles circuit disconnects and JS exceptions.</summary>
public class BrowserInteropService(IJSRuntime jsRuntime) : IBrowserInteropService
{
    /// <inheritdoc />
    public async Task ChangeUrlAsync(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        try
        {
            await jsRuntime.InvokeVoidAsync("DashboardUtils.ChangeUrl", url);
        }
        catch (Exception ex) when (IsIgnorableJsException(ex))
        {
            // URL synchronization is best effort.
        }
    }

    /// <inheritdoc />
    public async Task<bool> CopyToClipboardAsync(string text)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync("navigator.clipboard.writeText", text ?? "");
            return true;
        }
        catch (Exception ex) when (IsIgnorableJsException(ex))
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<string?> ReadFromClipboardAsync()
    {
        try
        {
            return await jsRuntime.InvokeAsync<string?>("navigator.clipboard.readText");
        }
        catch (Exception ex) when (IsIgnorableJsException(ex))
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<string?> GetLocalStorageAsync(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        try
        {
            return await jsRuntime.InvokeAsync<string?>("localStorage.getItem", key);
        }
        catch (Exception ex) when (IsIgnorableJsException(ex))
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task SetLocalStorageAsync(string key, string value)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        try
        {
            await jsRuntime.InvokeVoidAsync("localStorage.setItem", key, value);
        }
        catch (Exception ex) when (IsIgnorableJsException(ex))
        {
            // Local storage persistence is best effort.
        }
    }

    /// <inheritdoc />
    public async Task<T?> GetLocalStorageJsonAsync<T>(string key)
    {
        var raw = await GetLocalStorageAsync(key);
        if (string.IsNullOrWhiteSpace(raw))
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(raw);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    /// <inheritdoc />
    public Task SetLocalStorageJsonAsync<T>(string key, T value)
    {
        var json = JsonSerializer.Serialize(value);
        return SetLocalStorageAsync(key, json);
    }

    private static bool IsIgnorableJsException(Exception ex)
        => ex is JSException
            or JSDisconnectedException
            or InvalidOperationException
            or TaskCanceledException
            or OperationCanceledException
            or ObjectDisposedException;
}
