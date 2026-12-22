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
using System.Text;

namespace Rms.Risk.Mango.Services;

/// <summary>Builds consistent dbMango route URLs with optional database, instance, collection, and query parameters.</summary>
public static class MangoUrlBuilder
{
    /// <summary>Builds a normalized route URL with escaped database, instance, collection, and query segments.</summary>
    public static string BuildRoute(
        string                         baseUri,
        string                         pagePrefix,
        string?                        database         = null,
        string?                        databaseInstance = null,
        string?                        collection       = null,
        IDictionary<string, string?>?  queryParams      = null)
    {
        var sb = new StringBuilder();
        sb.Append(baseUri.TrimEnd('/'));
        sb.Append('/');
        sb.Append(pagePrefix.Trim('/'));

        if (!string.IsNullOrWhiteSpace(database))
        {
            sb.Append('/');
            sb.Append(Uri.EscapeDataString(database));

            if (!string.IsNullOrWhiteSpace(databaseInstance))
            {
                sb.Append('/');
                sb.Append(Uri.EscapeDataString(databaseInstance));
            }

            if (!string.IsNullOrWhiteSpace(collection))
            {
                sb.Append('/');
                sb.Append(Uri.EscapeDataString(collection));
            }
        }

        if (queryParams != null)
        {
            var first = true;
            foreach (var (key, value) in queryParams)
            {
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
                    continue;

                sb.Append(first ? '?' : '&');
                first = false;
                sb.Append(Uri.EscapeDataString(key));
                sb.Append('=');
                sb.Append(Uri.EscapeDataString(value));
            }
        }

        return sb.ToString();
    }
}
