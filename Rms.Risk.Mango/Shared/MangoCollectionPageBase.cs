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
using Microsoft.AspNetCore.Components;
using Rms.Risk.Mango.Services;

namespace Rms.Risk.Mango.Shared;

/// <summary>Shared base class for dbMango pages bound to a database, optional instance, and collection route.</summary>
public abstract class MangoCollectionPageBase : MangoPageBase
{
    /// <summary>Optional route parameter specifying the collection name.</summary>
    [Parameter] public string? CollectionStr { get; set; }

    /// <summary>Currently selected collection synchronized with <see cref="Interfaces.IUserSession.Collection"/>.</summary>
    protected string SelectedCollection
    {
        get => UserSession.Collection;
        set
        {
            if (UserSession.Collection == value)
                return;

            UserSession.Collection = value;
            OnCollectionChanged();
            SyncUrl();
        }
    }

    /// <summary>Hook invoked when <see cref="SelectedCollection"/> changes.</summary>
    protected virtual void OnCollectionChanged()
    {
    }

    /// <summary>Synchronizes database, instance, and collection route parameters with <see cref="MangoPageBase.UserSession"/>.</summary>
    protected void ApplyCollectionRouteParametersToSession()
    {
        ApplyRouteParametersToSession();

        if (string.IsNullOrWhiteSpace(CollectionStr))
            CollectionStr = UserSession.Collection;
        else if (UserSession.Collection != CollectionStr)
            UserSession.Collection = CollectionStr;
    }

    /// <inheritdoc />
    protected override string BuildSyncUrl()
        => MangoUrlBuilder.BuildRoute(
            NavigationManager.BaseUri,
            PageRoutePrefix,
            Database,
            DatabaseInstance,
            SelectedCollection);
}
