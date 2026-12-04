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
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization.Attributes;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Rms.Risk.Mango.Pivot.Core;

/// <summary>Specifies how a pivot query is defined.</summary>
public enum PivotTypeEnum
{
    /// <summary>No recognized query type.</summary>
    Unknown           = 0,
    /// <summary>Generate a pipeline from key and data fields.</summary>
    SimpleAggregation = 1,
//  MapReduce         = 2, // Obsolete
    /// <summary>Use a custom aggregation query.</summary>
    CustomQuery       = 3,
    /// <summary>Use an Aggregation for Humans query.</summary>
    AggregationForHumans = 4
}


/// <summary>Query, display and drilldown settings for a pivot.</summary>
[BsonIgnoreExtraElements]
public class PivotDefinition : ICloneable, IComparable<PivotDefinition>, IComparable
{
    /// <summary>Group used for user-owned pivots.</summary>
    public const string UserPivotsGroup       = "User pivots";
    /// <summary>Group used for predefined pivots.</summary>
    public const string PredefinedPivotsGroup = "Predefined";
    /// <summary>Group used for the current pivot.</summary>
    public const string CurrentPivotGroup     = "";
    /// <summary>Display name of the current pivot.</summary>
    public const string CurrentPivotName      = "<Current>";

    /// <summary>Compares names case-insensitively with an ordinal tie-breaker.</summary>
    public static IComparer<string> NameComparer { get; } = Comparer<string>.Create((left, right) =>
    {
        var comparison = StringComparer.OrdinalIgnoreCase.Compare(left, right);
        return comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left, right);
    });

    /// <summary>Gets or sets the converter used to produce aggregation JSON for a pivot.</summary>
    public static Func<PivotDefinition, FilterExpressionTree.ExpressionGroup? /*extra filter*/, Dictionary<string, Type> /*fieldTypes = null*/, Func<string,string> /*getAggregationOperator*/, string> ConvertToJson { get; set; } 
        = (pivot, extraFilter, fieldTypes, getAggOperator) => pivot.DefaultConvertToJson(extraFilter, fieldTypes, getAggOperator);

    /// <inheritdoc />
    public override string ToString() => $"{Name}: {ToJson(null, [], _ => "$sum")}";

    /// <summary>Gets whether this pivot belongs to a group other than user pivots.</summary>
    [BsonIgnore, JsonIgnore] public bool IsPredefined => !string.Equals(Group, UserPivotsGroup);

    object ICloneable.Clone() => Clone();

    /// <summary>Copies the pivot and its key fields, data fields and drilldown records.</summary>
    public PivotDefinition Clone()
    {
        var o = (PivotDefinition)MemberwiseClone();

        o.KeyFields  = (string[])KeyFields.Clone();
        o.DataFields = (string[])DataFields.Clone();
        o.GroupingFields = [..GroupingFields];
        o.CustomQueryEditorState = CustomQueryEditorState?.Clone();
        o.Drilldown = Drilldown
                        .Select( 
                             x => new DrilldownDef
                             {
                                 ColumnName             = x.ColumnName,
                                 DrilldownCondition     = x.DrilldownCondition,
                                 AppendToBeforeGrouping = x.AppendToBeforeGrouping,
                                 DrilldownPivot         = x.DrilldownPivot
                             } )
                        .ToList();
        if (LineChartDataSetKeys != null)
            o.LineChartDataSetKeys = [..LineChartDataSetKeys];

        return o;
    }

    /// <summary>Combines the pivot, drilldown and optional additional filters.</summary>
    public string GetFilterExpression(FilterExpressionTree.ExpressionGroup? extraFilter, Dictionary<string, Type> fieldTypes)
    {
        var filters = new []
            {
                Filter.Trim(),
                DrilldownFilter.Trim(),
                extraFilter?.ToJson(fieldTypes)
            }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .OfType<string>()
            .ToList();

        return filters.Count switch
        {
            0 => "",
            1 => filters[0],
            _ => $"{{ \"$and\" : [ {string.Join(", ", filters)} ] }}"
        };
    }

    /// <summary>Converts the pivot to aggregation JSON using the configured converter.</summary>
    public string ToJson(
        FilterExpressionTree.ExpressionGroup? extraFilter, 
        Dictionary<string, Type> fieldTypes,
        Func<string,string> getAggregationOperator
        )
        => ConvertToJson(this, extraFilter, fieldTypes, getAggregationOperator);

    private string DefaultConvertToJson(FilterExpressionTree.ExpressionGroup? extraFilter, Dictionary<string, Type> fieldTypes, Func<string,string>? getAggregationOperator = null )
    {
        switch ( PivotType )
        {
            default:
                return "";
            case PivotTypeEnum.SimpleAggregation:
                return SimpleAggregationToJson( extraFilter, fieldTypes, getAggregationOperator );
            case PivotTypeEnum.CustomQuery:
                return CustomQueryToJson( extraFilter, fieldTypes );
            case PivotTypeEnum.AggregationForHumans:
                return AggregationForHumansToJson( extraFilter, fieldTypes );
        }
    }

    private string AggregationForHumansToJson(FilterExpressionTree.ExpressionGroup? extraFilter, Dictionary<string, Type>? fieldTypes = null)
    {
        // It is actually implemented!
        // See AfhHelpers.ConvertToJson for details
        throw new NotSupportedException();
    }

    private string CustomQueryToJson( FilterExpressionTree.ExpressionGroup? extraFilter, Dictionary<string, Type> fieldTypes )
        => ResolveJsonQueryTemplate(CustomQuery, extraFilter, fieldTypes);

    /// <summary>Expands Pivot parameters in a JSON query or stage fragment without changing the saved query.</summary>
    public string ResolveJsonQueryTemplate(string query, FilterExpressionTree.ExpressionGroup? extraFilter, Dictionary<string, Type> fieldTypes)
    {
        return Rms.Risk.Mango.Language.AggregationTemplate.ResolveJsonSource(query, (token, member) =>
        {
            var value = token switch
            {
                "[KEYS]" => new BsonDocument(KeyFields.Select(x => new BsonElement(x.Replace(".", " "), "$" + x))),
                "[KEYS_PRESERVE]" => new BsonDocument(KeyFields.Select(x => new BsonElement(x.Replace(".", " "), 1))),
                "[KEYS_FROM_ID_TO_ROOT]" => new BsonDocument(KeyFields.Select(x => new BsonElement(x.Replace(".", " "), "$_id." + x))),
                "[EXTRA_FILTER]" => Filter(),
                _ => throw new InvalidOperationException($"Unsupported Pivot parameter: {token}")
            };
            var json = value.ToJson();
            return member ? json[1..^1].Trim() : json;
        });

        BsonDocument Filter()
        {
            var filter = GetFilterExpression(extraFilter, fieldTypes);
            return string.IsNullOrWhiteSpace(filter) ? new() : BsonDocument.Parse(filter);
        }
    }

    private string SimpleAggregationToJson(FilterExpressionTree.ExpressionGroup? extraFilter, Dictionary<string, Type> fieldTypes, Func<string, string>? getAggregationOperator )
    {
        getAggregationOperator ??= _ => "$sum";

        var keys = string.Join( ",", KeyFields.Select( x => $"\"{x.Replace( ".", " " )}\" : \"${x}\"" ) );
        var data = string.Join(
            ",",
            DataFields.Select( x => $"\"{x.Replace( ".", " " )}\" : {{ \"{getAggregationOperator( x )}\" : \"${x}\" }}" ) );

        var group =
            $"{{ $group : {{ _id : {{ {keys} }}," +
            data +
            (string.IsNullOrWhiteSpace( WithinGrouping ) ? "\n" : $",\n{WithinGrouping}\n") +
            "}},\n";

        var filter = GetFilterExpression(extraFilter, fieldTypes);
        var match  = "";
        if (!string.IsNullOrWhiteSpace(filter))
            match = $"{{ $match : {filter} }},\n";

        var bg = "";
        if ( !string.IsNullOrWhiteSpace( BeforeGrouping ) )
            bg = BeforeGrouping + ",\n";

        var ag = "";
        if ( !string.IsNullOrWhiteSpace( AfterGrouping ) )
            ag = AfterGrouping + ",\n";


        var json = "[\n" +
            match +
            bg +
            group +
            ag +
            "{ $sort : { _id : 1 } }\n" +
            "]";

        return FormatArray( json );
    }

    private static string FormatArray(string s)
    {
        try
        {
            var doc = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<BsonArray>(s);
            return doc.ToJson( new() {Indent = true, OutputMode = JsonOutputMode.RelaxedExtendedJson} );
        }
        catch
        {
            return s;
        }
    }

    /// <summary>Gets or sets the obsolete map-reduce flag.</summary>
    [Obsolete]
    public bool IsMapReduce { get; set; }
        
    /// <summary>Gets or sets the query type.</summary>
    [JsonConverter( typeof(StringEnumConverter))]
    [BsonRepresentation( BsonType.String)]
    public PivotTypeEnum PivotType { get; set; }

    /// <summary>Gets or sets the pivot name.</summary>
    public string Name  { get; set; } = "New pivot";
    /// <summary>Gets or sets the pivot group.</summary>
    public string Group { get; set; } = UserPivotsGroup;
    /// <summary>Gets or sets whether the pivot is visible to users.</summary>
    public bool   UserVisible { get; set; } = true;

    /// <summary>Gets or sets the last modification time in UTC.</summary>
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? LastModified { get; set; }

    /// <summary>Gets or sets the owner or last modifying user.</summary>
    public string Owner { get; set; } = string.Empty;

    // aggregation

    /// <summary>Gets or sets the grouping key fields.</summary>
    public string[] KeyFields       { get; set; } = [];
    /// <summary>Gets or sets the aggregated data fields.</summary>
    public string[] DataFields      { get; set; } = [];
    /// <summary>Gets or sets the base query filter.</summary>
    public string   Filter          { get; set; } = "";
    /// <summary>Gets or sets the transient drilldown filter; it should not be saved in metadata.</summary>
    public string   DrilldownFilter { get; set; } = ""; // This should never be saved in metadata!
    /// <summary>Gets or sets pipeline stages inserted before grouping.</summary>
    public string   BeforeGrouping  { get; set; } = "";
    /// <summary>Gets or sets additional fields within the grouping stage.</summary>
    public string   WithinGrouping  { get; set; } = "";
    /// <summary>Gets or sets pipeline stages inserted after grouping.</summary>
    public string   AfterGrouping   { get; set; } = "";

    // map/reduce
    /// <summary>Gets or sets the legacy map function.</summary>
    public string MapFunction         { get; set; } = "";
    /// <summary>Gets or sets the legacy reduce function.</summary>
    public string ReduceFunction      { get; set; } = "";
    /// <summary>Gets or sets the legacy post-processing function.</summary>
    public string PostProcessFunction { get; set; } = "";

    // custom query
    /// <summary>Gets or sets the custom query text.</summary>
    public string CustomQuery { get; set; } = "";

    /// <summary>Optional unresolved visual editor metadata, including disabled stages.</summary>
    [BsonIgnoreIfNull]
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public AggregationEditorState? CustomQueryEditorState { get; set; }

    /// <summary>Defines a drilldown condition and optional target pivot.</summary>
    [BsonIgnoreExtraElements]
    public class DrilldownDef
    {
        /// <summary>
        ///  Column to drill down to or "" for default condition.
        /// </summary>
        public string ColumnName { get; set; } = "";
        /// <summary>
        /// Drilldown formulas. Each formula must end with comma!
        /// </summary>
        /// <remarks>
        /// Key is column name or empty string for default condition.
        /// The value is comma-separated list of conditions.
        /// Example:
        ///     { "RhoDetails.OpeningRho.AUD_CROSSCURRENCY.Data.3M" : { "$ne": 0.0 } },
        /// You can use "variables":
        ///     "&lt;column_name&gt;" - replace this with column value
        ///     "&lt;COLNAME&gt;" - replace this with column name
        /// Example:
        ///     { "RhoDetails.&lt;COLNAME&gt;.&lt;CCY&gt;_&lt;Curve&gt;.Data.&lt;Tenor&gt;" : { "$ne": 0.0 } },
        /// </remarks>
        public string DrilldownCondition { get; set; } = "";
        /// <summary>
        /// Append this to "Before Grouping" part of the query. You can use all "addFields" contents here.
        /// </summary>
        public string AppendToBeforeGrouping { get; set; } = "";
        /// <summary>
        /// Use this pivot def as drilldown report (conditions will be applied)
        /// </summary>
        public string DrilldownPivot { get; set; } = "";
    }

    /// <summary>Gets or sets drilldown definitions.</summary>
    public List<DrilldownDef> Drilldown { get; set; } = [];

    // options

    /// <summary>Gets or sets whether to group displayed table rows without changing the query.</summary>
    public bool EnableGrouping { get; set; }
    /// <summary>Gets or sets ordered original key field names for table grouping; empty selects string-typed keys.</summary>
    public List<string> GroupingFields { get; set; } = [];

    /// <summary>Gets or sets highlighting settings.</summary>
    public Highlighting Highlighting   { get; set; } = new();
    /// <summary>Gets or sets whether MongoDB may use disk for aggregation.</summary>
    public bool         AllowDiskUsage { get; set; }

    /// <summary>Gets or sets the preferred column ordering.</summary>
    public List<string> ColumnsOrder { get; set; } = [];

    /// <summary>Gets or sets the column ordering as newline-separated text.</summary>
    [BsonIgnore]
    public string ColumnsOrderText
    {
        get => string.Join("\n", ColumnsOrder);
        set
        {
            ColumnsOrder.Clear();
            ColumnsOrder.AddRange(value?.Replace("\r", "").Split('\n').Where(x => !string.IsNullOrWhiteSpace( x )) ?? Array.Empty<string>());
        }
    }

    /// <summary>
    /// Column renaming map. Key is a real column name / value is display name.
    /// </summary>
    public Dictionary<string,string> RenameColumn { get; set; } = [];

    /// <summary>Gets or sets whether to construct a two-dimensional pivot.</summary>
    public bool         Make2DPivot           { get; set; }
    /// <summary>Gets or sets row key fields for the two-dimensional pivot.</summary>
    public List<string> Pivot2DRows           { get; set; } = [];
    /// <summary>Gets or sets the field used for two-dimensional pivot columns.</summary>
    public string       Pivot2DColumn         { get; set; } = "";
    /// <summary>Gets or sets the field used for two-dimensional pivot values.</summary>
    public string       Pivot2DData           { get; set; } = "";
    /// <summary>Gets or sets the value type field for the two-dimensional pivot.</summary>
    public string       Pivot2DDataTypeColumn { get; set; } = "";

    /// <summary>Gets or sets whether to render a line chart.</summary>
    public bool          MakeLineChart        { get; set; }
    /// <summary>Gets or sets the line chart X-axis field.</summary>
    public string?       LineChartXAxis       { get; set; }
    /// <summary>Gets or sets the fields identifying line chart data sets.</summary>
    public List<string>? LineChartDataSetKeys { get; set; }
    /// <summary>Gets or sets the line chart Y-axis fields.</summary>
    public List<string>? LineChartYAxis       { get; set; }
    /// <summary>Gets or sets whether the line chart legend is shown.</summary>
    public bool          LineChartShowLegend  { get; set; }
    /// <summary>Gets or sets whether chart lines are stepped.</summary>
    public bool          LineChartSteppedLine { get; set; }
    /// <summary>Gets or sets whether chart lines are filled.</summary>
    public bool          LineChartFill        { get; set; }

    /// <summary>Gets or sets whether totals are displayed.</summary>
    public bool   ShowTotals          { get; set; } = true;
    /// <summary>Gets or sets the top percentage used for highlighting.</summary>
    public double HighlightTopPercent { get; set; } = 10.0;

    int IComparable.CompareTo(object? obj) => CompareTo(obj as PivotDefinition);

    /// <inheritdoc />
    public int CompareTo(PivotDefinition? other)
    {
        if (ReferenceEquals(this, other)) 
            return 0;
        if (ReferenceEquals(null, other))
            return 1;
        var groupComparison = string.Compare(Group, other.Group, StringComparison.Ordinal);
        if (groupComparison != 0) 
            return groupComparison;

        return string.Compare(Name, other.Name, StringComparison.Ordinal);
    }
}

/// <summary>Stored collection of pivot definitions.</summary>
[BsonIgnoreExtraElements]
public class PivotDefinitions
{
    /// <summary>Gets or sets the metadata document identifier.</summary>
    [BsonId] public string                Id           { get; set; } = "";
    /// <summary>Gets or sets the stored pivot definitions.</summary>
    public          List<PivotDefinition> Pivots       { get; set; } = [];

    /// <summary>Inserts or replaces pivots, recording their owner and UTC modification time.</summary>
    public void UpdatePivots(IEnumerable<PivotDefinition> pivots, string userName, DateTime utcNow, bool predefined)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Modification time must be UTC.", nameof(utcNow));

        foreach (var pivot in pivots)
        {
            var index = Pivots.FindIndex(x => x.Name == pivot.Name && x.Group == pivot.Group);
            pivot.Owner = userName;
            pivot.LastModified = utcNow;
            if (index < 0)
                Pivots.Add(pivot);
            else
                Pivots[index] = pivot;
        }

        if (predefined)
            Pivots = Pivots.OrderBy(x => x.Name, PivotDefinition.NameComparer).ToList();
    }
}