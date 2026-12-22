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
﻿using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>A no-op pivot data source that returns empty data and metadata.</summary>
public class DummyDataSource : IPivotTableDataSource, IPivotTableDataSourceMetaProvider
{
    /// <summary>Completes without initializing a collection.</summary>
    public Task   InitAsync(string collectionName, bool skipCache, CancellationToken token = default)                                                                                            => Task.CompletedTask;
    /// <summary>Identifies the no-op source.</summary>
    public string SourceId => "Dummy";
    /// <summary>Returns an empty source prefix.</summary>
    public string Prefix   => "";

    /// <summary>User name associated with the source.</summary>
    public string User     { get; set; } = string.Empty;

    /// <summary>Returns an empty collection metadata list.</summary>
    public Task<List<GroupedCollection>> GetAllMeta(bool force = false, CancellationToken token = default) => Task.FromResult(new List<GroupedCollection>());
    /// <summary>Returns no collections.</summary>
    public Task<string[]> GetCollectionsAsync(CollectionType includeMeta = CollectionType.All, CancellationToken token = default) => Task.FromResult<string[]>([]);
    /// <summary>Returns no close-of-business dates.</summary>
    public Task<string[]> GetCobDatesAsync(string               collectionName, bool              force = false, CancellationToken token = default) => Task.FromResult(Array.Empty<string>());
    /// <summary>Returns no departments.</summary>
    public Task<string[]> GetDepartmentsAsync(string            collectionName, CancellationToken token = default) => Task.FromResult(Array.Empty<string>());
    /// <summary>Returns no desk and department pairs.</summary>
    public Task<(string, string)[]> GetDesksWithDepartmentAsync(string    collectionName, CancellationToken token = default) => Task.FromResult(Array.Empty<(string, string)>());

    /// <summary>Returns no key fields.</summary>
    public Task<string[]>                           GetKeyFieldsAsync(string          collectionName, CancellationToken token                             = default) => Task.FromResult(Array.Empty<string>());
    /// <summary>Returns no drilldown key fields.</summary>
    public Task<string[]>                           GetDrilldownKeyFieldsAsync(string collectionName, PivotFieldPurpose keyLevel, CancellationToken token = default) => Task.FromResult(Array.Empty<string>());
    /// <summary>Returns no data fields.</summary>
    public Task<string[]>                           GetDataFieldsAsync(string         collectionName, CancellationToken token = default) => Task.FromResult(Array.Empty<string>());
    /// <summary>Returns no column descriptors.</summary>
    public Task<PivotColumnDescriptor[]>            GetColumnDescriptorsAsync(string  collectionName, CancellationToken token = default) => Task.FromResult(Array.Empty<PivotColumnDescriptor>());
    /// <summary>Returns an empty field-type map.</summary>
    public Dictionary<string, PivotFieldDescriptor> GetFieldTypes(string              collectionName)                                                                                                          => [];
    /// <summary>Returns an empty drilldown expression.</summary>
    public Task<string>                             GetDrilldownAsync(string          collectionName, string          name, string  value = "\"\"", bool equals = false, CancellationToken token    = default) => Task.FromResult("");
    /// <summary>Returns an empty pivot result.</summary>
    public Task<IPivotedData>                                   PivotAsync(
        string                 collectionName, PivotDefinition def,  FilterExpressionTree.ExpressionGroup? extraFilter,    bool skipCache,
        string?           userName = null, int maxFetchSize = -1, CancellationToken token = default)            => Task.FromResult((IPivotedData)new ArrayBasedPivotData( Array.Empty<string>() ));
    /// <summary>Returns no pivot definitions.</summary>
    public Task<List<PivotDefinition>> GetPivotsAsync(string collectionName, IPivotTableDataSource.PivotType pivotType,
                                                      string? userName = null, CancellationToken token = default)                                              => Task.FromResult( new List<PivotDefinition>() );
    /// <summary>Completes without updating pivot definitions.</summary>
    public Task UpdatePredefinedPivotsAsync(string collectionName, IEnumerable<PivotDefinition> pivots, bool predefined    = false, string? userName = null, CancellationToken token = default) => Task.CompletedTask;
    /// <summary>Returns an empty query.</summary>
    public Task<string> GetQueryTextAsync(string collectionName, PivotDefinition def, FilterExpressionTree.ExpressionGroup? extraFilter, CancellationToken token = default)                                                   => Task.FromResult("");
    /// <summary>Returns an empty document for key-based lookup.</summary>
    public Task<string> GetDocumentAsync(string collectionName, KeyValuePair<string, object>[] keys, FilterExpressionTree.ExpressionGroup? extraFilter, CancellationToken token = default)                                    => Task.FromResult("");
    /// <summary>Returns an empty document for filter-based lookup.</summary>
    public Task<string> GetDocumentAsync(string collectionName, FilterExpressionTree.ExpressionGroup extraFilter, CancellationToken token = default)                                                                          => Task.FromResult("");
    /// <summary>Completes without deleting a pivot.</summary>
    public Task DeletePivotAsync(string collectionName, string pivotName, string groupName, string? userName, CancellationToken token = default)                                                => Task.CompletedTask;
}