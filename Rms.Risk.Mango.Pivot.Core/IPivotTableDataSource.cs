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
using Newtonsoft.Json;
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.Core.Models;
using System.Drawing;
using System.Text.RegularExpressions;
using static Rms.Risk.Mango.Pivot.Core.IPivotTableDataSource;

namespace Rms.Risk.Mango.Pivot.Core;

/// <summary>Presentation settings matched against pivot column names.</summary>
public class PivotColumnDescriptor
{
    /// <summary>Gets the compiled case-insensitive column name pattern.</summary>
    [JsonIgnore] public Regex  NameRegex           { get; private set; } = null!;
    /// <summary>Gets or sets the column background color.</summary>
    public              Color  Background          { get; set; }
    /// <summary>Gets or sets the alternate column background color.</summary>
    public              Color  AlternateBackground { get; set; }
    /// <summary>Gets or sets the value format string.</summary>
    public              string Format              { get; set; } = "";
    /// <summary>Gets or sets whether totals are shown.</summary>
    public              bool   ShowTotals          { get; set; } = true;

    /// <summary>Gets or sets the column pattern and recompiles <see cref="NameRegex"/>.</summary>
    public string NameRegexString
    {
        get;
        set
        {
            field = value;
            NameRegex = new(
                value,
                RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase |
                RegexOptions.Singleline
            );
        }
    } = "";
}

/// <summary>Describes how a field is used by a pivot.</summary>
public enum PivotFieldPurpose
{
    /// <summary>A data value.</summary>
    Data        = 0,
    /// <summary>A first-level primary key.</summary>
    PrimaryKey1 = 1,
    /// <summary>A second-level primary key.</summary>
    PrimaryKey2 = 2,
    /// <summary>A key field.</summary>
    Key         = 3,
    /// <summary>An informational field.</summary>
    Info        = 4,
    /// <summary>A field hidden from normal display.</summary>
    Hidden      = 5
}

/// <summary>Describes a pivot field's name, purpose and value type.</summary>
public class PivotFieldDescriptor
{
    /// <summary>Gets or sets the field name.</summary>
    public string            Name    { get; set; } = "";
    /// <summary>Gets or sets the field's role in the pivot.</summary>
    public PivotFieldPurpose Purpose { get; set; }

    /// <summary>Gets or sets the runtime value type.</summary>
    [JsonIgnore] public Type Type { get; set; } = typeof(object);

    /// <summary>Gets or sets the simple name of a type in the System namespace.</summary>
    public string TypeString 
    {
        get => Type.Name;
        set => Type = Type.GetType( "System."+value ) ?? throw new ("Type not found: System."+value);
    }
}

/// <summary>Controls which collections are included in metadata queries.</summary>
public enum CollectionType
{
    /// <summary>Include all collections.</summary>
    All,
    /// <summary>Exclude metadata collections.</summary>
    NoMeta,
    /// <summary>Include only metadata collections.</summary>
    HaveMeta
}

/// <summary>A pivot definition with display and grouping information.</summary>
public class GroupedPivot : ICloneable
{
    /// <summary>Gets the display text.</summary>
    public required string          Text    { get; init; }
    /// <summary>Gets whether this entry represents a group.</summary>
    public          bool            IsGroup { get; init; }
    /// <summary>Gets the associated pivot definition.</summary>
    public required PivotDefinition Pivot   { get; init; }

    /// <inheritdoc />
    public override string ToString() => Text;

    object ICloneable.Clone() => Clone();

    /// <summary>Creates a copy with a cloned pivot definition.</summary>
    public GroupedPivot Clone() =>
        new()
        {
            Text    = Text,
            IsGroup = IsGroup,
            Pivot   = Pivot.Clone()
        };
}

/// <summary>Collection metadata and its available grouped pivots.</summary>
public class GroupedCollection
{
    /// <summary>Gets the source prefix.</summary>
    public required string                                      DataSourcePrefix            { get; init; }
    /// <summary>Gets the collection name prefixed with its source.</summary>
    public          string                                      CollectionNameWithPrefix    => $"{DataSourcePrefix}: {CollectionNameWithoutPrefix}";
    /// <summary>Gets the collection name without its source prefix.</summary>
    public required string                                      CollectionNameWithoutPrefix { get; init; }
    /// <summary>Gets whether this entry represents a group.</summary>
    public          bool                                        IsGroup                     { get; init; }
    /// <summary>Gets or sets presentation descriptors for pivot columns.</summary>
    public          PivotColumnDescriptor[]                     ColumnDescriptors           { get; set; } = [];
    /// <summary>Gets or sets the collection's data field names.</summary>
    public          HashSet<string>                             DataFields                  { get; set; } = [];
    /// <summary>Gets or sets the collection's key field names.</summary>
    public          HashSet<string>                             KeyFields                   { get; set; } = [];
    /// <summary>Gets or sets the available pivots.</summary>
    public          List<GroupedPivot>                          Pivots                      { get; set; } = [];
    /// <summary>Gets or sets field descriptors keyed by name.</summary>
    public          Dictionary<string, PivotFieldDescriptor>    FieldTypes                  { get; set; } = [];

    /// <inheritdoc />
    public override string ToString() => CollectionNameWithPrefix;

    /// <summary>Copies metadata references from another collection entry.</summary>
    public void CopyFrom(GroupedCollection other)
    {
        if ( other == null            ) throw new ArgumentNullException(nameof(other));

        ColumnDescriptors = other.ColumnDescriptors;
        DataFields        = other.DataFields;
        KeyFields         = other.KeyFields;
        Pivots            = other.Pivots;
        FieldTypes        = other.FieldTypes;
    }

    /// <summary>Gets sorted field names with the specified drilldown purpose.</summary>
    public List<string> GetDrilldownKeyFields(PivotFieldPurpose purpose) =>
        FieldTypes
           .Where( x => x.Value.Purpose == purpose )
           .Select(x => x.Key)
           .OrderBy(x => x)
           .ToList();
}

/// <summary>Provides pivot metadata, queries, data and pivot definition updates.</summary>
public interface IPivotTableDataSource
{
    /// <summary>Gets the source identifier.</summary>
    string SourceId { get; }
    /// <summary>Gets the source display prefix.</summary>
    string Prefix   { get; }

    /// <summary>Gets or sets the current user name.</summary>
    string User { get; set; }

    /// <summary>Gets grouped collection metadata, optionally refreshing cached data.</summary>
    Task<List<GroupedCollection>> GetAllMeta(bool force = false, CancellationToken token = default);

    /// <summary>
    /// Get drilldown formula for the given column
    /// </summary>
    /// <param name="collectionName"></param>
    /// <param name="name"></param>
    /// <param name="value">Value to be compared with. Only records not matching this value will be shown.</param>
    /// <param name="equals">If true "name = value", if false "name != value"</param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<string> GetDrilldownAsync(string collectionName, string name, string value = "\"\"", bool equals = false, CancellationToken token = default );

    /// <summary>
    /// Aggregate data
    /// </summary>
    /// <param name="collectionName"></param>
    /// <param name="def">Pivot definition</param>
    /// <param name="extraFilter">Extra $match stage</param>
    /// <param name="skipCache">Skip cached results</param>
    /// <param name="userName"></param>
    /// <param name="maxFetchSize"></param>
    /// <param name="token"></param>
    /// <returns>Pivoted data</returns>
    Task<IPivotedData> PivotAsync(
        string                                collectionName,
        PivotDefinition                       def,
        FilterExpressionTree.ExpressionGroup? extraFilter,
        bool                                  skipCache,
        string?                               userName     = null,
        int                                   maxFetchSize = -1,
        CancellationToken                     token        = default
        );

    /// <summary>Controls which pivot definitions are returned by metadata queries.</summary>
    public enum PivotType
    {
        /// <summary>Predefined pivots.</summary>
        Predefined,
        /// <summary>User-owned pivots.</summary>
        User,
        /// <summary>User-owned and predefined pivots.</summary>
        UserAndPredefined,
        /// <summary>All available pivots.</summary>
        All
    }

    /// <summary>Updates pivot definitions for a collection.</summary>
    Task UpdatePredefinedPivotsAsync(string                       collectionName,
                                     IEnumerable<PivotDefinition> pivots,
                                     bool                         predefined = false,
                                     string? userName   = null,
                                     CancellationToken            token      = default);

    /// <summary>Updates one pivot definition for a collection.</summary>
    Task UpdatePivotAsync(string            collectionName,
                          PivotDefinition   pivot,
                          string? userName = null,
                          CancellationToken token    = default)
        => UpdatePredefinedPivotsAsync(collectionName, [pivot], pivot.IsPredefined, userName, token);
        
    /// <summary>
    /// Preprocess def to get proper query text.
    /// Should perform all sort of postprocessing appied to the query def.
    /// </summary>
    /// <param name="collectionName">mongo collection Name</param>
    /// <param name="def">Pivot definition</param>
    /// <param name="extraFilter">Extra $match stage</param>
    /// <param name="token"></param>
    /// <returns>Processed query</returns>
    Task<string> GetQueryTextAsync(string collectionName, PivotDefinition def, FilterExpressionTree.ExpressionGroup? extraFilter, CancellationToken token = default );

    /// <summary>Explains the generated aggregation pipeline with execution statistics.</summary>
    Task<BsonDocument> ExplainAsync(string collectionName, string pipelineJson, CancellationToken token = default)
        => throw new NotSupportedException("Explain is not supported by this pivot data source.");

    /// <summary>
    /// Get a single document
    /// </summary>
    /// <param name="collectionName">mongo collection Name</param>
    /// <param name="keys">Primary key fields in no particular order</param>
    /// <param name="extraFilter">Extra $match stage</param>
    /// <param name="token"></param>
    /// <returns>Json string</returns>
    Task<string> GetDocumentAsync(string collectionName, KeyValuePair<string, object> [] keys, FilterExpressionTree.ExpressionGroup? extraFilter, CancellationToken token = default);

    /// <summary>
    /// Get a single document
    /// </summary>
    /// <param name="collectionName">mongo collection Name</param>
    /// <param name="filterText">Filter selecting a single document</param>
    /// <param name="token"></param>
    /// <returns>Json string</returns>
    Task<string> GetDocumentAsync(string collectionName, FilterExpressionTree.ExpressionGroup filterText, CancellationToken token = default);

    /// <summary>
    /// Delete pivot from the collection. Works for user pivots only.
    /// </summary>
    /// <param name="collectionName">mongo collection Name</param>
    /// <param name="pivotName">Pivot to delete</param>
    /// <param name="groupName">Group pivot belongs to. Currently only "User Pivots"</param>
    /// <param name="userName">User who owns the pivot</param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task DeletePivotAsync(string collectionName, string pivotName, string groupName, string userName, CancellationToken token = default);
}

/// <summary>
/// Low level metadata access interface. Should not be used directly in the application. Intended to be used internal caches only. <see cref="PivotMetaCache"/>
/// Applications should use <see cref="IPivotTableDataSource.GetAllMeta(bool, CancellationToken)"/> instead.
/// </summary>
public interface IPivotTableDataSourceMetaProvider
{
    /// <summary>Gets the source identifier.</summary>
    string SourceId { get; }
    /// <summary>Gets the source display prefix.</summary>
    string Prefix   { get; }

    /// <summary>Lists collections matching the metadata inclusion mode.</summary>
    Task<string[]>                GetCollectionsAsync(CollectionType includeMeta = CollectionType.All, CancellationToken token = default);
    /// <summary>Lists departments for a collection.</summary>
    Task<string[]>                GetDepartmentsAsync(string            collectionName, CancellationToken token                             = default);
    /// <summary>Lists desks and their departments for a collection.</summary>
    Task<(string, string)[]>      GetDesksWithDepartmentAsync(string    collectionName, CancellationToken token                             = default);
    /// <summary>Lists key fields for a collection.</summary>
    Task<string[]>                GetKeyFieldsAsync(string              collectionName, CancellationToken token                             = default);
    /// <summary>Lists drilldown key fields at the requested level.</summary>
    Task<string[]>                GetDrilldownKeyFieldsAsync(string     collectionName, PivotFieldPurpose keyLevel, CancellationToken token = default);
    /// <summary>Lists data fields for a collection.</summary>
    Task<string[]>                GetDataFieldsAsync(string             collectionName, CancellationToken token = default);
    /// <summary>Gets column presentation descriptors for a collection.</summary>
    Task<PivotColumnDescriptor[]> GetColumnDescriptorsAsync(string      collectionName, CancellationToken token = default);
    /// <summary>Lists available close-of-business dates, optionally refreshing cached data.</summary>
    Task<string[]>                GetCobDatesAsync(string               collectionName, bool force = false,CancellationToken token = default);

    /// <summary>
    /// Get all field types including keys, data and calculated fields
    /// </summary>
    /// <returns>Field types</returns>
    Dictionary<string, PivotFieldDescriptor> GetFieldTypes(string collectionName);

    /// <summary>Gets pivot definitions for a collection and requested pivot type.</summary>
    Task<List<PivotDefinition>> GetPivotsAsync(string collectionName, PivotType pivotType, string? userName = null, CancellationToken token = default);

}
