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
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Services;

namespace Rms.Risk.Mango.Shared;

/// <summary>Shared base class for dbMango pages bound to a database and optional database instance route.</summary>
public abstract class MangoPageBase : ComponentBase
{
    /// <summary>Navigation manager for building page URLs.</summary>
    [Inject] protected NavigationManager NavigationManager { get; set; } = null!;

    /// <summary>Scoped user session holding active database, instance, and collection selections.</summary>
    [Inject] protected IUserSession UserSession { get; set; } = null!;

    /// <summary>JavaScript runtime for component-specific DOM interop.</summary>
    [Inject] protected IJSRuntime JsRuntime { get; set; } = null!;

    /// <summary>Shared disconnect-safe browser interop service.</summary>
    [Inject] protected IBrowserInteropService BrowserInterop { get; set; } = null!;

    /// <summary>Shared service for elevated execution ticket validation.</summary>
    [Inject] protected IElevatedExecutionService ElevatedExecution { get; set; } = null!;

    /// <summary>Blazored modal service cascaded from the root layout.</summary>
    [CascadingParameter] public IModalService Modal { get; set; } = null!;

    /// <summary>Optional route parameter specifying the database name.</summary>
    [Parameter] public string? DatabaseStr { get; set; }

    /// <summary>Optional route parameter specifying the database instance name.</summary>
    [Parameter] public string? DatabaseInstanceStr { get; set; }

    /// <summary>Relative route prefix used when synchronizing the browser URL (for example, <c>admin/roles</c>).</summary>
    protected virtual string PageRoutePrefix => "";

    /// <summary>Currently selected database synchronized with <see cref="IUserSession.Database"/>.</summary>
    protected string Database
    {
        get => UserSession.Database;
        set
        {
            if (UserSession.Database == value)
                return;

            UserSession.Database = value;
            OnDatabaseChanged();
            SyncUrl();
        }
    }

    /// <summary>Currently selected database instance synchronized with <see cref="IUserSession.DatabaseInstance"/>.</summary>
    protected string DatabaseInstance
    {
        get => UserSession.DatabaseInstance;
        set
        {
            if (UserSession.DatabaseInstance == value)
                return;

            UserSession.DatabaseInstance = value;
            OnDatabaseInstanceChanged();
            SyncUrl();
        }
    }

    /// <summary>Hook invoked when <see cref="Database"/> changes.</summary>
    protected virtual void OnDatabaseChanged()
    {
    }

    /// <summary>Hook invoked when <see cref="DatabaseInstance"/> changes.</summary>
    protected virtual void OnDatabaseInstanceChanged()
    {
    }

    /// <summary>Synchronizes route parameters (<see cref="DatabaseStr"/> and <see cref="DatabaseInstanceStr"/>) with <see cref="UserSession"/>.</summary>
    protected void ApplyRouteParametersToSession()
    {
        if (string.IsNullOrWhiteSpace(DatabaseStr))
            DatabaseStr = UserSession.Database;
        else if (UserSession.Database != DatabaseStr)
            UserSession.Database = DatabaseStr;

        if (string.IsNullOrWhiteSpace(DatabaseInstanceStr))
            DatabaseInstanceStr = UserSession.DatabaseInstance;
        else if (UserSession.DatabaseInstance != DatabaseInstanceStr)
            UserSession.DatabaseInstance = DatabaseInstanceStr;
    }

    /// <summary>Builds the canonical URL for the current page state.</summary>
    protected virtual string BuildSyncUrl()
        => MangoUrlBuilder.BuildRoute(
            NavigationManager.BaseUri,
            PageRoutePrefix,
            Database,
            DatabaseInstance);

    /// <summary>Updates the browser address bar without triggering a full navigation.</summary>
    protected void SyncUrl(string? overrideUrl = null)
    {
        var url = overrideUrl ?? BuildSyncUrl();
        if (string.IsNullOrWhiteSpace(url))
            return;

        _ = BrowserInterop.ChangeUrlAsync(url);
    }

    /// <summary>Prompts for and validates an elevated execution ticket when required.</summary>
    protected Task<string?> RequestElevatedTicketAsync(bool checkExtraInfo = true)
        => ElevatedExecution.RequestTicketAsync(UserSession, InvokeAsync, Modal, checkExtraInfo);
}
