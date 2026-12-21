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
using System.Globalization;
using System.Reflection;
using MongoDB.Bson;
using Rms.Risk.Mango.Components.Commands;
using Rms.Risk.Mango.Interfaces;

namespace Rms.Risk.Mango.Services;

internal sealed record CommandDescriptor(
    string Name,
    string Group,
    CmdType CommandType,
    Type ControlType,
    string? MongoCommandName,
    GuidedCommand? Guided,
    bool RequiresCollection,
    CmdBase.CommandParams.DatabaseConnectionType RequiredConnectionType,
    bool NeedConfirmation);

internal enum CommandFieldKind { Text, Integer, Boolean, Document, Array }
internal enum CommandScope { Database, Collection, Admin, Member, Router }

internal sealed record CommandField(string Key, string Label, CommandFieldKind Kind = CommandFieldKind.Text,
    bool Required = false, string Help = "", string Default = "");

internal sealed record DetectedCommand(
    CommandDescriptor Descriptor,
    string Collection,
    string? InitialCommandJson,
    Dictionary<string, string>? InitialValues);

internal sealed record GuidedCommand(string Command, string Title, string Group, string Description,
    CommandScope Scope, bool ChangesState = false, bool Destructive = false, CommandField[]? Fields = null,
    string? Argument = null, string? MinimumVersion = null)
{
    internal IReadOnlyList<CommandField> Inputs => Fields ?? [];

    internal BsonDocument Build(string database, string collection, IReadOnlyDictionary<string, string> values)
    {
        BsonValue argument = Scope == CommandScope.Collection
            ? !string.IsNullOrWhiteSpace(collection) ? new BsonString(collection) : throw new FormatException("Select a collection.")
            : new BsonInt32(1);
        if (Argument != null)
        {
            if (!values.TryGetValue(Argument, out var text) || string.IsNullOrWhiteSpace(text))
                throw new FormatException($"Enter {Inputs.Single(x => x.Key == Argument).Label}.");
            argument = Parse(Inputs.Single(x => x.Key == Argument), text);
        }

        var result = new BsonDocument(Command, argument);
        foreach (var field in Inputs.Where(x => x.Key != Argument))
        {
            var value = values.GetValueOrDefault(field.Key, field.Default);
            if (string.IsNullOrWhiteSpace(value))
            {
                if (field.Required) throw new FormatException($"Enter {field.Label}.");
                continue;
            }
            if (field.Key == "to" && Command == "renameCollection" && !value.Contains('.'))
                value = database + "." + value;
            result.Add(field.Key, Parse(field, value));
        }
        if (Command == "renameCollection")
            result[Command] = database + "." + collection;
        if (Command == "renameCollection" && string.IsNullOrWhiteSpace(collection))
            throw new FormatException("Select a source collection.");
        if (CommandCatalog.NamespaceCommands.Contains(Command))
        {
            if (string.IsNullOrWhiteSpace(collection)) throw new FormatException("Select a collection.");
            result[Command] = database + "." + collection;
        }
        if (Command == "getParameter")
        {
            var name = result["parameter"].AsString;
            if (name.StartsWith('$') || name.Contains('.') || name == Command || name is "comment" or "$db")
                throw new FormatException("Enter a server parameter name, not a command option.");
            result.Remove("parameter");
            result.Add(name, 1);
        }
        if (Command == "create" && result.Contains("timeField"))
        {
            var timeseries = new BsonDocument("timeField", result["timeField"]);
            result.Remove("timeField");
            if (result.TryGetValue("metaField", out var meta))
            {
                timeseries.Add("metaField", meta);
                result.Remove("metaField");
            }
            result.Add("timeseries", timeseries);
        }
        foreach (var name in new[] { "size", "max", "seconds" })
            if (result.TryGetValue(name, out var number) && number.IsNumeric && number.ToInt64() < 0)
                throw new FormatException($"{name} cannot be negative.");
        if (Command is "create" or "convertToCapped" or "replSetResizeOplog"
            && result.TryGetValue("size", out var size) && size.ToInt64() <= 0)
            throw new FormatException("Size must be greater than zero.");
        if (Command == "create" && result.GetValue("capped", false).ToBoolean() && !result.Contains("size"))
            throw new FormatException("A capped collection requires a size in bytes.");
        return result;
    }

    internal bool TryExtract(BsonDocument doc, out string collection, out Dictionary<string, string> values)
    {
        collection = "";
        values = new Dictionary<string, string>(StringComparer.Ordinal);

        if (doc.ElementCount == 0 || !string.Equals(doc.GetElement(0).Name, Command, StringComparison.Ordinal))
            return false;

        var firstValue = doc.GetElement(0).Value;
        var isNamespaceCommand = Command == "renameCollection" || CommandCatalog.NamespaceCommands.Contains(Command);

        if (isNamespaceCommand)
        {
            if (!TrySplitNamespace(firstValue, out collection))
                return false;
        }
        else if (Scope == CommandScope.Collection)
        {
            if (!firstValue.IsString || string.IsNullOrWhiteSpace(firstValue.AsString))
                return false;
            collection = firstValue.AsString;
        }
        else if (Argument != null)
        {
            var argField = Inputs.SingleOrDefault(x => x.Key == Argument);
            if (argField == null || !TryFormatField(argField, firstValue, out var formattedArg))
                return false;
            values[argField.Key] = formattedArg;
        }
        else if (!IsCommandFlag(firstValue))
        {
            return false;
        }

        if (Command == "create")
        {
            var hasTimeseries = doc.Contains("timeseries");
            if (Title == "Create timeseries" && !hasTimeseries)
                return false;
            if (Title != "Create timeseries" && hasTimeseries)
                return false;
        }

        if (Command == "getParameter")
        {
            if (doc.ElementCount != 2)
                return false;
            var paramElem = doc.GetElement(1);
            if (!IsCommandFlag(paramElem.Value))
                return false;
            values["parameter"] = paramElem.Name;
            return true;
        }

        var fieldsByKey = Inputs
            .Where(x => x.Key != Argument)
            .ToDictionary(x => x.Key, StringComparer.Ordinal);

        for (var i = 1; i < doc.ElementCount; i++)
        {
            var elem = doc.GetElement(i);

            if (Command == "create" && Title == "Create timeseries" && elem.Name == "timeseries")
            {
                if (!elem.Value.IsBsonDocument)
                    return false;
                var tsDoc = elem.Value.AsBsonDocument;
                foreach (var tsElem in tsDoc.Elements)
                {
                    if (tsElem.Name is not ("timeField" or "metaField") || !tsElem.Value.IsString)
                        return false;
                    values[tsElem.Name] = tsElem.Value.AsString;
                }
                continue;
            }

            if (!fieldsByKey.TryGetValue(elem.Name, out var field))
                return false;

            if (!TryFormatField(field, elem.Value, out var formatted))
                return false;

            values[field.Key] = formatted;
        }

        foreach (var required in Inputs.Where(x => x.Required))
        {
            if (!values.TryGetValue(required.Key, out var val) || string.IsNullOrWhiteSpace(val))
                return false;
        }

        return true;
    }

    private static bool IsCommandFlag(BsonValue value) =>
        value.IsNumeric && value.ToInt64() == 1 || value.IsBoolean && value.AsBoolean;

    private static bool TrySplitNamespace(BsonValue value, out string collection)
    {
        collection = "";
        if (!value.IsString)
            return false;
        var ns = value.AsString;
        var dot = ns.IndexOf('.');
        if (dot <= 0 || dot >= ns.Length - 1)
            return false;
        collection = ns[(dot + 1)..];
        return true;
    }

    private static bool TryFormatField(CommandField field, BsonValue value, out string formatted)
    {
        formatted = "";
        switch (field.Kind)
        {
            case CommandFieldKind.Text:
                if (!value.IsString)
                    return false;
                formatted = value.AsString;
                return true;
            case CommandFieldKind.Integer:
                if (!value.IsNumeric)
                    return false;
                var number = value.ToInt64();
                if (number < 0)
                    return false;
                formatted = number.ToString(CultureInfo.InvariantCulture);
                return true;
            case CommandFieldKind.Boolean:
                if (!value.IsBoolean)
                    return false;
                formatted = value.AsBoolean ? "true" : "false";
                return true;
            case CommandFieldKind.Document:
                if (!value.IsBsonDocument)
                    return false;
                formatted = value.AsBsonDocument.ToJson(new() { Indent = true });
                return true;
            case CommandFieldKind.Array:
                if (!value.IsBsonArray)
                    return false;
                formatted = value.AsBsonArray.ToJson(new() { Indent = true });
                return true;
            default:
                return false;
        }
    }

    private static BsonValue Parse(CommandField field, string text)
    {
        try
        {
            return field.Kind switch
            {
                CommandFieldKind.Integer => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0
                    ? new BsonInt64(n) : throw new FormatException("Expected a whole number."),
                CommandFieldKind.Boolean => bool.TryParse(text, out var b)
                    ? new BsonBoolean(b) : throw new FormatException("Choose true, false, or omit."),
                CommandFieldKind.Document => BsonDocument.Parse(text),
                CommandFieldKind.Array => MongoDB.Bson.Serialization.BsonSerializer.Deserialize<BsonArray>(text),
                _ => new BsonString(text)
            };
        }
        catch (Exception ex) when (ex is FormatException or BsonSerializationException)
        {
            throw new FormatException($"{field.Label}: {ex.Message}", ex);
        }
    }
}

internal static class CommandCatalog
{
    internal static readonly IReadOnlySet<string> NamespaceCommands = new HashSet<string>(StringComparer.Ordinal)
    {
        "balancerCollectionStatus", "updateZoneKeyRange", "refineCollectionShardKey", "abortReshardCollection",
        "abortMoveCollection", "abortUnshardCollection", "reshardCollection", "moveCollection", "commitReshardCollection",
        "cleanupReshardCollection", "setAllowMigrations", "mergeChunks", "split", "moveChunk", "moveRange",
        "mergeAllChunksOnShard", "clearJumboFlag"
    };
    internal static readonly IReadOnlyList<GuidedCommand> Guided = Array.AsReadOnly(new[]
    {
        new GuidedCommand("ping", "Ping", "Informational", "Check whether the selected MongoDB endpoint responds.", CommandScope.Database),
        new GuidedCommand("isMaster", "Legacy handshake", "Informational", "Read topology information from older servers that predate hello.", CommandScope.Database),
        new GuidedCommand("connectionStatus", "Connection status", "Informational", "Inspect the current MongoDB connection's authenticated users and roles.", CommandScope.Database),
        new GuidedCommand("hostInfo", "Host information", "Informational", "Inspect operating system, CPU and memory information reported by MongoDB.", CommandScope.Admin),
        new GuidedCommand("getCmdLineOpts", "Server startup options", "Informational", "Inspect effective startup settings. Results can contain sensitive infrastructure details.", CommandScope.Admin),
        new GuidedCommand("dbStats", "Database statistics", "Informational", "Inspect collection counts, storage utilization and data distribution across shards.", CommandScope.Database,
            Fields: [new("freeStorage", "Include reusable storage", CommandFieldKind.Boolean,
                Help: "Enable only on supporting servers (MongoDB 5.0+). Omit on older versions; allocation diagrams are still available.")]),
        new GuidedCommand("listCollections", "List collections", "Collections", "Inspect collection and view definitions. An open cursor means only the first batch is shown.", CommandScope.Database,
            Fields: [new("filter", "Filter", CommandFieldKind.Document, Help: "Optional MongoDB filter over collection metadata.")]),
        new GuidedCommand("create", "Create collection", "Collections", "Create an ordinary or capped collection. Use Aggregate to author view pipelines.", CommandScope.Database, true,
            Fields: [new("name", "Collection name", Required: true), new("capped", "Capped", CommandFieldKind.Boolean),
                new("size", "Capped size (bytes)", CommandFieldKind.Integer), new("max", "Maximum documents (capped)", CommandFieldKind.Integer)],
            Argument: "name"),
        new GuidedCommand("create", "Create timeseries", "Collections", "Create a time-series collection using options supported from MongoDB 5.0. Optional metadata is omitted when blank.", CommandScope.Database, true,
            Fields: [new("name", "Collection name", Required: true), new("timeField", "Time field", Required: true), new("metaField", "Metadata field")],
            Argument: "name", MinimumVersion: "5.0"),
        new GuidedCommand("validate", "Validate collection", "Collections", "Check collection integrity. Full validation can increase load and affect application performance.", CommandScope.Collection,
            Fields: [new("full", "Full validation", CommandFieldKind.Boolean, Help: "Omit for server defaults; full checks can be expensive.")]),
        new GuidedCommand("renameCollection", "Rename collection", "Collections", "Rename the selected collection. Active cursors may be invalidated. Review the exact namespace before executing.", CommandScope.Admin, true, true,
            Fields: [new("to", "Destination collection or namespace", Required: true)]),
        new GuidedCommand("drop", "Drop collection", "Collections", "Permanently remove the selected collection and its indexes. This cannot be undone.", CommandScope.Collection, true, true),
        new GuidedCommand("dropDatabase", "Drop database", "Collections", "Permanently remove the selected database and its collections. This cannot be undone.", CommandScope.Database, true, true),
        new GuidedCommand("convertToCapped", "Convert to capped", "Collections", "Convert the selected collection to fixed-size capped storage. Data can be discarded to fit.", CommandScope.Collection, true, true,
            Fields: [new("size", "Size (bytes)", CommandFieldKind.Integer, true)]),
        new GuidedCommand("collMod", "Collection validation settings", "Collections", "Modify the collection's document validation rules. Omitted settings are unchanged. Existing documents are not automatically repaired.", CommandScope.Collection, true,
            Fields: [new("validator", "Validator", CommandFieldKind.Document, true, "MongoDB validator document; use Schema Studio to design a JSON Schema."),
                new("validationLevel", "Validation level", Help: "off, strict, or moderate"),
                new("validationAction", "Validation action", Help: "error or warn")], MinimumVersion: "3.2"),
        new GuidedCommand("createSearchIndexes", "Create search indexes", "Indexes", "Create deployment-supported search indexes from named definitions. This is separate from classic MongoDB indexes.", CommandScope.Collection, true,
            Fields: [new("indexes", "Named search index definitions", CommandFieldKind.Array, true, "Array of objects containing name and definition.")]),
        new GuidedCommand("updateSearchIndex", "Update search index", "Indexes", "Replace a search index definition on a supporting deployment.", CommandScope.Collection, true,
            Fields: [new("name", "Index name", Required: true), new("definition", "Index definition", CommandFieldKind.Document, true)]),
        new GuidedCommand("dropSearchIndex", "Drop search index", "Indexes", "Remove one named search index. This cannot be undone.", CommandScope.Collection, true, true,
            Fields: [new("name", "Index name", Required: true)]),
        new GuidedCommand("distinct", "Distinct values", "Documents", "Inspect unique values of a field. Use a filter to keep the result manageable.", CommandScope.Collection,
            Fields: [new("key", "Field path", Required: true), new("query", "Filter", CommandFieldKind.Document)]),
        new GuidedCommand("currentOp", "Active operations", "Operations", "Inspect running operations on this target. Results may include sensitive query values.", CommandScope.Admin,
            Fields: [new("$all", "Include idle operations", CommandFieldKind.Boolean)]),
        new GuidedCommand("killOp", "Terminate operation", "Operations", "Request termination of an operation on the selected member. Verify the operation and target immediately before executing.", CommandScope.Member, true, true,
            Fields: [new("op", "Operation ID", CommandFieldKind.Integer, true)]),
        new GuidedCommand("getLog", "Server log", "Operations", "Read the MongoDB in-memory diagnostic log. This is separate from application logs.", CommandScope.Admin,
            Fields: [new("log", "Log name", Required: true, Default: "global")], Argument: "log"),
        new GuidedCommand("getParameter", "Read server parameter", "Operations", "Read one explicitly named runtime parameter.", CommandScope.Admin,
            Fields: [new("parameter", "Parameter name", Required: true)]),
        new GuidedCommand("getDefaultRWConcern", "Default read / write concern", "Operations", "Inspect the deployment's default read and write concern.", CommandScope.Admin),
        new GuidedCommand("setDefaultRWConcern", "Set default read / write concern", "Operations", "Change deployment defaults used by operations without explicit concerns. Review consistency and durability implications.", CommandScope.Admin, true, true,
            Fields: [new("defaultReadConcern", "Default read concern", CommandFieldKind.Document),
                new("defaultWriteConcern", "Default write concern", CommandFieldKind.Document)]),
        new GuidedCommand("getClusterParameter", "Read cluster parameter", "Operations", "Read a named cluster-wide server parameter.", CommandScope.Admin,
            Fields: [new("name", "Parameter name", Required: true)], Argument: "name"),
        new GuidedCommand("setClusterParameter", "Set cluster parameter", "Operations", "Change a cluster-wide server parameter. Review the parameter's exact-version documentation before applying.", CommandScope.Admin, true, true,
            Fields: [new("value", "Parameter document", CommandFieldKind.Document, true, "One parameter name mapped to its settings.")], Argument: "value"),
        new GuidedCommand("top", "Collection activity", "Operations", "Inspect server-reported per-collection time and operation counters.", CommandScope.Admin),
        new GuidedCommand("getDiagnosticData", "Diagnostic snapshot", "Operations", "Read the current diagnostic snapshot. The response can contain sensitive infrastructure information.", CommandScope.Admin),
        new GuidedCommand("dbHash", "Database hashes", "Operations", "Compute collection hashes. This can be expensive and is not a substitute for consistent-snapshot reconciliation.", CommandScope.Database,
            Fields: [new("collections", "Collection names", CommandFieldKind.Array, Help: "Optional array of collection names; omit for all.")]),
        new GuidedCommand("setQuerySettings", "Set query settings", "Indexes", "Configure query-shape settings on a supporting server. This can change plan selection for application queries.", CommandScope.Admin, true,
            Fields: [new("query", "Representative query", CommandFieldKind.Document, true), new("settings", "Query settings", CommandFieldKind.Document, true)], Argument: "query"),
        new GuidedCommand("removeQuerySettings", "Remove query settings", "Indexes", "Remove query-shape settings using a representative query.", CommandScope.Admin, true,
            Fields: [new("query", "Representative query", CommandFieldKind.Document, true)], Argument: "query"),
        new GuidedCommand("planCacheClear", "Clear query plan cache", "Indexes", "Clear cached plans for this collection. New queries must replan.", CommandScope.Collection, true,
            Fields: [new("query", "Query shape", CommandFieldKind.Document), new("sort", "Sort", CommandFieldKind.Document), new("projection", "Projection", CommandFieldKind.Document)]),
        new GuidedCommand("planCacheListFilters", "List index filters", "Indexes", "Inspect legacy query-shape index filters supported by this server.", CommandScope.Collection),
        new GuidedCommand("planCacheClearFilters", "Clear index filters", "Indexes", "Clear index filters for a query shape, or all collection filters when omitted.", CommandScope.Collection, true,
            Fields: [new("query", "Query shape", CommandFieldKind.Document)]),
        new GuidedCommand("planCacheSetFilter", "Set index filter", "Indexes", "Restrict the indexes considered for a query shape on servers supporting index filters.", CommandScope.Collection, true,
            Fields: [new("query", "Query shape", CommandFieldKind.Document, true), new("indexes", "Index names or key patterns", CommandFieldKind.Array, true)]),
        new GuidedCommand("replSetGetStatus", "Replica set status", "Replication", "Inspect member health, replication state and optimes.", CommandScope.Admin),
        new GuidedCommand("replSetGetConfig", "Replica set configuration", "Replication", "Read the current replica set configuration without changing it.", CommandScope.Admin),
        new GuidedCommand("replSetGetRBID", "Rollback identifier", "Replication", "Read the selected member's rollback identifier.", CommandScope.Member),
        new GuidedCommand("replSetFreeze", "Freeze member elections", "Replication", "Prevent the selected member from seeking election for the specified time. Zero unfreezes.", CommandScope.Member, true,
            Fields: [new("seconds", "Duration (seconds)", CommandFieldKind.Integer, true)], Argument: "seconds"),
        new GuidedCommand("replSetStepDown", "Step down primary", "Replication", "Ask the selected primary to step down. Connections may drop; a disconnect does not prove success.", CommandScope.Member, true, true,
            Fields: [new("seconds", "Step-down duration (seconds)", CommandFieldKind.Integer, true)], Argument: "seconds"),
        new GuidedCommand("replSetSyncFrom", "Change sync source", "Replication", "Ask the selected member to replicate from another replica-set member.", CommandScope.Member, true,
            Fields: [new("host", "Source host:port", Required: true)], Argument: "host"),
        new GuidedCommand("replSetMaintenance", "Member maintenance mode", "Replication", "Change maintenance mode on the selected member. This can make a secondary unavailable for reads.", CommandScope.Member, true, true,
            Fields: [new("enabled", "Enable maintenance", CommandFieldKind.Boolean, true)], Argument: "enabled"),
        new GuidedCommand("replSetResizeOplog", "Resize oplog", "Replication", "Change oplog size on the selected member. Storage engine and server restrictions apply.", CommandScope.Member, true,
            Fields: [new("size", "Size (MB)", CommandFieldKind.Integer, true)]),
        new GuidedCommand("replSetReconfig", "Reconfigure replica set", "Replication", "Apply an explicit replica set configuration. Review replSetGetConfig first; incorrect configuration can make the deployment unavailable. Force is deliberately not exposed.", CommandScope.Member, true, true,
            Fields: [new("config", "Replica set configuration", CommandFieldKind.Document, true)], Argument: "config"),
        new GuidedCommand("replSetInitiate", "Initialize replica set", "Replication", "Initialize an uninitialized replica set with an explicit configuration. Do not use on an existing configured set.", CommandScope.Member, true, true,
            Fields: [new("config", "Initial replica set configuration", CommandFieldKind.Document, true)], Argument: "config"),
        new GuidedCommand("replSetAbortPrimaryCatchUp", "Abort primary catch-up", "Replication", "Ask a newly elected primary to stop catching up and finish its transition. This can affect data availability.", CommandScope.Member, true, true),
        new GuidedCommand("balancerStart", "Start balancer", "Sharding", "Enable automatic chunk balancing on the connected router.", CommandScope.Router, true),
        new GuidedCommand("balancerStop", "Stop balancer", "Sharding", "Stop automatic balancing on the connected router.", CommandScope.Router, true),
        new GuidedCommand("balancerCollectionStatus", "Collection balancing status", "Sharding", "Inspect balancing status for the selected collection.", CommandScope.Router),
        new GuidedCommand("enableSharding", "Enable database sharding", "Sharding", "Enable sharding for a database on a supporting router.", CommandScope.Router, true,
            Fields: [new("database", "Database name", Required: true)], Argument: "database"),
        new GuidedCommand("flushRouterConfig", "Refresh routing cache", "Sharding", "Invalidate this target's cached routing metadata.", CommandScope.Admin, true),
        new GuidedCommand("shardingState", "Sharding state", "Sharding", "Inspect the selected server's sharding state.", CommandScope.Admin),
        new GuidedCommand("isdbgrid", "Check router", "Sharding", "Check whether the selected endpoint is a mongos router.", CommandScope.Admin),
        new GuidedCommand("addShardToZone", "Add shard to zone", "Sharding", "Associate an existing shard with a zone.", CommandScope.Router, true,
            Fields: [new("shard", "Shard name", Required: true), new("zone", "Zone name", Required: true)], Argument: "shard"),
        new GuidedCommand("removeShardFromZone", "Remove shard from zone", "Sharding", "Remove a shard's association with a zone.", CommandScope.Router, true,
            Fields: [new("shard", "Shard name", Required: true), new("zone", "Zone name", Required: true)], Argument: "shard"),
        new GuidedCommand("updateZoneKeyRange", "Set zone key range", "Sharding", "Associate an ordered BSON shard-key range with a zone. Review bound types carefully.", CommandScope.Router, true,
            Fields: [new("min", "Inclusive lower bound", CommandFieldKind.Document, true), new("max", "Exclusive upper bound", CommandFieldKind.Document, true), new("zone", "Zone name", Required: true)]),
        new GuidedCommand("refineCollectionShardKey", "Refine shard key", "Sharding", "Add suffix fields to a collection's shard key. Required indexes must already exist.", CommandScope.Router, true,
            Fields: [new("key", "New shard key", CommandFieldKind.Document, true)]),
        new GuidedCommand("reshardCollection", "Reshard collection", "Sharding", "Redistribute this collection using a new shard key. This is a long-running, high-impact operation.", CommandScope.Router, true, true,
            Fields: [new("key", "New shard key", CommandFieldKind.Document, true)]),
        new GuidedCommand("moveCollection", "Move collection", "Sharding", "Move the selected unsharded collection to another shard. Monitor server state after submission.", CommandScope.Router, true, true,
            Fields: [new("toShard", "Destination shard", Required: true)]),
        new GuidedCommand("commitReshardCollection", "Commit resharding", "Sharding", "Request early completion of an existing resharding operation. This can block writes.", CommandScope.Router, true, true),
        new GuidedCommand("cleanupReshardCollection", "Clean up failed resharding", "Sharding", "Clean up server state after a failed resharding operation. Verify the operation is no longer active.", CommandScope.Router, true, true),
        new GuidedCommand("abortReshardCollection", "Abort resharding", "Sharding", "Request cancellation of an existing resharding operation for this collection.", CommandScope.Router, true, true),
        new GuidedCommand("abortMoveCollection", "Abort collection move", "Sharding", "Request cancellation of an existing collection move.", CommandScope.Router, true, true),
        new GuidedCommand("abortUnshardCollection", "Abort unsharding", "Sharding", "Request cancellation of an existing unsharding operation.", CommandScope.Router, true, true),
        new GuidedCommand("setAllowMigrations", "Collection migrations", "Sharding", "Allow or prevent new automatic migrations for the selected collection.", CommandScope.Router, true,
            Fields: [new("allowMigrations", "Allow migrations", CommandFieldKind.Boolean, true)]),
        new GuidedCommand("addShard", "Add shard", "Sharding", "Add an existing replica set as a shard. This does not provision infrastructure.", CommandScope.Router, true, true,
            Fields: [new("connection", "Replica set connection string", Required: true, Help: "setName/host:port,...; do not include passwords.")], Argument: "connection"),
        new GuidedCommand("removeShard", "Remove shard", "Sharding", "Start or check shard removal. Read the returned draining state before any further action.", CommandScope.Router, true, true,
            Fields: [new("shard", "Shard name", Required: true)], Argument: "shard"),
        new GuidedCommand("movePrimary", "Move database primary shard", "Sharding", "Move a database's primary shard. Review the server-version restrictions and stop conflicting application operations first.", CommandScope.Router, true, true,
            Fields: [new("database", "Database name", Required: true), new("to", "Destination shard", Required: true)], Argument: "database"),
        new GuidedCommand("mergeChunks", "Merge chunk range", "Sharding", "Merge compatible adjacent chunks using exact BSON shard-key bounds.", CommandScope.Router, true,
            Fields: [new("bounds", "Lower / upper bounds", CommandFieldKind.Array, true, "Two documents: [lowerBound, upperBound].")]),
        new GuidedCommand("split", "Split chunk", "Sharding", "Split a chunk at an explicit shard-key boundary.", CommandScope.Router, true,
            Fields: [new("middle", "Split point", CommandFieldKind.Document, true)]),
        new GuidedCommand("moveChunk", "Move chunk", "Sharding", "Move the chunk containing an exact shard-key value to a destination shard.", CommandScope.Router, true, true,
            Fields: [new("find", "Shard-key value", CommandFieldKind.Document, true), new("to", "Destination shard", Required: true)]),
        new GuidedCommand("moveRange", "Move shard-key range", "Sharding", "Move a BSON shard-key range to a destination shard.", CommandScope.Router, true, true,
            Fields: [new("min", "Inclusive lower bound", CommandFieldKind.Document, true), new("max", "Exclusive upper bound", CommandFieldKind.Document, true), new("toShard", "Destination shard", Required: true)]),
        new GuidedCommand("mergeAllChunksOnShard", "Merge shard chunks", "Sharding", "Merge eligible chunks for this collection on a named shard.", CommandScope.Router, true,
            Fields: [new("shard", "Shard name", Required: true)]),
        new GuidedCommand("clearJumboFlag", "Clear jumbo flag", "Sharding", "Clear a chunk's jumbo flag using an exact shard-key value. Investigate the oversized chunk before applying.", CommandScope.Router, true,
            Fields: [new("find", "Shard-key value", CommandFieldKind.Document, true)]),
        new GuidedCommand("logRotate", "Rotate server logs", "Maintenance", "Request log rotation on the selected server.", CommandScope.Member, true),
        new GuidedCommand("rotateCertificates", "Rotate certificates", "Maintenance", "Reload server certificates after an approved certificate deployment. This does not create certificates.", CommandScope.Member, true, true),
        new GuidedCommand("shutdown", "Shut down server", "Maintenance", "Shut down the selected server. Connection loss is expected; verify the outcome externally before retrying.", CommandScope.Member, true, true),
        new GuidedCommand("fsync", "Flush storage", "Maintenance", "Flush pending writes. This action does not lock the database or create a backup.", CommandScope.Member, true),
        new GuidedCommand("fsyncUnlock", "Release fsync lock", "Maintenance", "Release one existing fsync lock on the selected member. Confirm ownership of the lock first.", CommandScope.Member, true, true),
        new GuidedCommand("invalidateUserCache", "Refresh user cache", "Maintenance", "Invalidate this server's cached native MongoDB user information.", CommandScope.Admin, true)
    });

    internal static readonly IReadOnlyDictionary<string, string> ComponentCommands = new Dictionary<string, string>
    {
        ["Statistics"] = "collStats", ["Stats"] = "collStats", ["Build info"] = "buildInfo", ["Hello"] = "hello",
        ["Balancer status"] = "balancerStatus", ["Check metadata"] = "checkMetadataConsistency",
        ["Clone as capped"] = "cloneCollectionAsCapped", ["Compact"] = "compact", ["Create index"] = "createIndexes",
        ["Create timeseries"] = "create", ["Drop index"] = "dropIndexes", ["List databases"] = "listDatabases",
        ["List indexes"] = "listIndexes", ["List shards"] = "listShards", ["Map shards"] = "getShardMap",
        ["Reindex"] = "reIndex", ["Server status"] = "serverStatus", ["Shard"] = "shardCollection", ["Unshard"] = "unshardCollection",
        ["Insert document"] = "insert", ["Update documents"] = "update", ["Delete document"] = "delete"
    };

    internal static readonly IReadOnlyDictionary<string, string> ExistingPages = new Dictionary<string, string>
    {
        ["find"] = "user/find", ["count"] = "user/find", ["explain"] = "user/find", ["aggregate"] = "user/aggregate",
        ["insert"] = "user/insert", ["update"] = "user/update", ["delete"] = "user/delete",
        ["usersInfo"] = "admin/users", ["createUser"] = "admin/users", ["updateUser"] = "admin/users",
        ["dropUser"] = "admin/users", ["grantRolesToUser"] = "admin/users", ["revokeRolesFromUser"] = "admin/users",
        ["rolesInfo"] = "admin/roles", ["createRole"] = "admin/roles", ["updateRole"] = "admin/roles",
        ["dropRole"] = "admin/roles", ["grantRolesToRole"] = "admin/roles", ["revokeRolesFromRole"] = "admin/roles",
        ["grantPrivilegesToRole"] = "admin/roles", ["revokePrivilegesFromRole"] = "admin/roles"
    };

    internal static bool NeedsCollection(string title) => !new[]
    {
        "Build info", "Hello", "List databases", "List shards", "Map shards", "Balancer status", "Server status"
    }.Contains(title, StringComparer.Ordinal);

    internal static string? CommandName(string title) =>
        Guided.FirstOrDefault(x => x.Title == title)?.Command ?? ComponentCommands.GetValueOrDefault(title);

    internal const string RawJsonCommandKey = "__raw__";

    private static readonly string[] DefaultGroupOrder =
    [
        "Documents",
        "Collections",
        "Indexes",
        "Informational",
        "Admin",
        "Operations",
        "Replication",
        "Sharding",
        "Maintenance"
    ];

    private static readonly HashSet<string> CrudCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "find", "insert", "update", "delete", "aggregate"
    };

    internal static IReadOnlyList<(string Group, IReadOnlyList<CommandDescriptor> Commands)> GetAvailableCommands(bool includeDocuments = false)
    {
        var groups = typeof(CommandCatalog).Assembly.GetTypes()
            .Select(type => (Type: type, Attr: type.GetCustomAttribute<MongoCommandAttribute>()))
            .Where(x => x.Attr != null
                && x.Attr.Name != "Create timeseries"
                && (includeDocuments || x.Attr.Group != "Documents"))
            .GroupBy(x => x.Attr!.Group)
            .Select(g => (Group: g.Key, Commands: g
                .OrderBy(y => y.Attr!.Name, StringComparer.OrdinalIgnoreCase)
                .Select(y => new CommandDescriptor(
                    y.Attr!.Name,
                    g.Key,
                    y.Attr.Type,
                    y.Type,
                    CommandName(y.Attr.Name),
                    null,
                    NeedsCollection(y.Attr.Name),
                    CmdBase.CommandParams.DatabaseConnectionType.Cluster,
                    true))
                .ToList()))
            .ToList();

        foreach (var group in Guided.GroupBy(x => x.Group))
        {
            var descriptors = group.Select(x => new CommandDescriptor(
                x.Title,
                x.Group,
                x.Scope == CommandScope.Database && !x.ChangesState || x.Command == "distinct" ? CmdType.Read : CmdType.Admin,
                typeof(CmdGuided),
                x.Command,
                x,
                x.Scope == CommandScope.Collection || x.Command == "renameCollection" || NamespaceCommands.Contains(x.Command),
                x.Scope switch
                {
                    CommandScope.Admin or CommandScope.Router => CmdBase.CommandParams.DatabaseConnectionType.Admin,
                    CommandScope.Member => CmdBase.CommandParams.DatabaseConnectionType.Shard,
                    _ => CmdBase.CommandParams.DatabaseConnectionType.Cluster
                },
                x.ChangesState)).ToList();

            var existing = groups.FindIndex(x => x.Group == group.Key);
            if (existing < 0)
                groups.Add((group.Key, descriptors));
            else
                groups[existing].Commands.AddRange(descriptors);
        }

        return groups
            .OrderBy(x => Array.IndexOf(DefaultGroupOrder, x.Group) is var order && order >= 0 ? order : int.MaxValue)
            .ThenBy(x => x.Group, StringComparer.OrdinalIgnoreCase)
            .Select(x => (x.Group, (IReadOnlyList<CommandDescriptor>)x.Commands))
            .ToList();
    }

    internal static CmdBase.CommandParams CreateCommandParams(
        CommandDescriptor descriptor,
        Action<CmdBase.CommandParams> onChanged,
        string? initialCommandJson = null,
        Dictionary<string, string>? initialValues = null) =>
        new(descriptor.Name, descriptor.CommandType, onChanged)
        {
            Guided = descriptor.Guided,
            RequiresCollection = descriptor.RequiresCollection,
            RequiredConnectionType = descriptor.RequiredConnectionType,
            NeedConfirmation = descriptor.NeedConfirmation,
            InitialCommandJson = initialCommandJson,
            InitialValues = initialValues
        };

    internal static DetectedCommand? TryDetectCommand(string? json, IEnumerable<CommandDescriptor> availableCommands)
    {
        if (IsEmptyStageText(json) || !BsonDocument.TryParse(json, out var doc) || doc.ElementCount == 0)
            return null;

        var commandName = doc.GetElement(0).Name;
        var candidates = availableCommands
            .Where(x => string.Equals(x.MongoCommandName, commandName, StringComparison.Ordinal))
            .ToList();

        foreach (var candidate in candidates)
        {
            if (candidate.Guided != null)
            {
                if (candidate.Guided.TryExtract(doc, out var collection, out var values))
                    return new DetectedCommand(candidate, collection, null, values);
                continue;
            }

            if (TryExtractComponentCommand(candidate, doc, out var compCollection, out var templateJson))
                return new DetectedCommand(candidate, compCollection, templateJson, null);
        }

        return null;
    }

    private static bool TryExtractComponentCommand(
        CommandDescriptor descriptor,
        BsonDocument doc,
        out string collection,
        out string initialCommandJson)
    {
        collection = "";
        initialCommandJson = "";

        var commandName = doc.GetElement(0).Name;
        var firstValue = doc.GetElement(0).Value;
        var isNamespace = commandName is "shardCollection" or "unshardCollection";

        if (isNamespace)
        {
            if (!firstValue.IsString)
                return false;
            var ns = firstValue.AsString;
            var dot = ns.IndexOf('.');
            if (dot <= 0 || dot >= ns.Length - 1)
                return false;
            collection = ns[(dot + 1)..];
        }
        else if (descriptor.RequiresCollection)
        {
            if (!firstValue.IsString || string.IsNullOrWhiteSpace(firstValue.AsString))
                return false;
            collection = firstValue.AsString;
        }
        else if (!(firstValue.IsNumeric && firstValue.ToInt64() == 1 || firstValue.IsBoolean && firstValue.AsBoolean))
        {
            return false;
        }

        var normalized = (BsonDocument)doc.DeepClone();

        switch (commandName)
        {
            case "insert":
                if (!HasSingleDocumentArray(normalized, "documents") || HasExtraKeys(normalized, "insert", "documents", "ordered"))
                    return false;
                if (!normalized.Contains("ordered"))
                    normalized["ordered"] = false;
                break;

            case "update":
                if (!HasSingleDocumentArray(normalized, "updates") || HasExtraKeys(normalized, "update", "updates", "ordered", "bypassDocumentValidation"))
                    return false;
                var updateEntry = normalized["updates"][0].AsBsonDocument;
                if (HasExtraKeys(updateEntry, "q", "u", "upsert", "multi"))
                    return false;
                if (!updateEntry.Contains("q")) updateEntry["q"] = new BsonDocument();
                if (!updateEntry.Contains("u")) updateEntry["u"] = new BsonDocument();
                if (!updateEntry.Contains("upsert")) updateEntry["upsert"] = false;
                if (!updateEntry.Contains("multi")) updateEntry["multi"] = false;
                if (!normalized.Contains("ordered")) normalized["ordered"] = false;
                if (!normalized.Contains("bypassDocumentValidation")) normalized["bypassDocumentValidation"] = false;
                break;

            case "delete":
                if (!HasSingleDocumentArray(normalized, "deletes") || HasExtraKeys(normalized, "delete", "deletes"))
                    return false;
                var deleteEntry = normalized["deletes"][0].AsBsonDocument;
                if (HasExtraKeys(deleteEntry, "q", "limit"))
                    return false;
                if (!deleteEntry.Contains("q")) deleteEntry["q"] = new BsonDocument();
                if (!deleteEntry.Contains("limit")) deleteEntry["limit"] = 1;
                break;

            case "createIndexes":
                if (!HasSingleDocumentArray(normalized, "indexes") || HasExtraKeys(normalized, "createIndexes", "indexes"))
                    return false;
                var indexEntry = normalized["indexes"][0].AsBsonDocument;
                if (!indexEntry.Contains("key") || !indexEntry["key"].IsBsonDocument
                    || HasExtraKeys(indexEntry, "key", "name", "unique", "sparse", "expireAfterSeconds"))
                    return false;
                break;

            case "dropIndexes":
                if (!normalized.TryGetValue("index", out var idxVal) || !idxVal.IsString || HasExtraKeys(normalized, "dropIndexes", "index"))
                    return false;
                break;

            case "cloneCollectionAsCapped":
                if (HasExtraKeys(normalized, "cloneCollectionAsCapped", "toCollection", "size"))
                    return false;
                if (!normalized.Contains("toCollection")) normalized["toCollection"] = "";
                if (!normalized.Contains("size")) normalized["size"] = 0;
                break;

            case "compact":
                if (HasExtraKeys(normalized, "compact", "force"))
                    return false;
                if (!normalized.Contains("force")) normalized["force"] = false;
                break;

            case "shardCollection":
                if (!normalized.TryGetValue("key", out var shardKey) || !shardKey.IsBsonDocument
                    || HasExtraKeys(normalized, "shardCollection", "key", "unique", "presplitHashedZones", "numInitialChunks"))
                    return false;
                if (!normalized.Contains("unique")) normalized["unique"] = false;
                if (!normalized.Contains("presplitHashedZones")) normalized["presplitHashedZones"] = false;
                if (!normalized.Contains("numInitialChunks")) normalized["numInitialChunks"] = 8182;
                break;

            case "unshardCollection":
                if (HasExtraKeys(normalized, "unshardCollection", "toShard"))
                    return false;
                if (!normalized.Contains("toShard")) normalized["toShard"] = "";
                break;

            case "collStats":
                if (HasExtraKeys(normalized, "collStats", "scale"))
                    return false;
                break;

            default:
                if (normalized.ElementCount > 1)
                    return false;
                break;
        }

        if (isNamespace)
            normalized[commandName] = "[DATABASE].[COLLECTION]";
        else if (descriptor.RequiresCollection)
            normalized[commandName] = "[COLLECTION]";

        initialCommandJson = normalized.ToJson(new() { Indent = true });
        return true;
    }

    private static bool HasSingleDocumentArray(BsonDocument doc, string field) =>
        doc.TryGetValue(field, out var val) && val.IsBsonArray && val.AsBsonArray.Count == 1 && val.AsBsonArray[0].IsBsonDocument;

    private static bool HasExtraKeys(BsonDocument doc, params string[] allowedKeys)
    {
        foreach (var elem in doc.Elements)
        {
            if (!allowedKeys.Contains(elem.Name, StringComparer.Ordinal))
                return true;
        }
        return false;
    }

    internal static bool IsCrudCommandName(string? commandName) =>
        !string.IsNullOrWhiteSpace(commandName)
        && (CrudCommands.Contains(commandName) || MongoDbCommandHelper.IsReadOnlyCommand(commandName));

    internal static bool IsEmptyStageText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return true;
        return BsonDocument.TryParse(text, out var doc) && doc.ElementCount == 0;
    }

    internal static string Link(string page, string database, string instance, string collection = "", string? command = null)
    {
        var url = page;
        if (page == "admin/commands" || page.StartsWith("user/", StringComparison.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(database) && !string.IsNullOrWhiteSpace(instance) && !string.IsNullOrWhiteSpace(collection))
                url += $"/{Uri.EscapeDataString(database)}/{Uri.EscapeDataString(instance)}/{Uri.EscapeDataString(collection)}";
        }
        else if (!string.IsNullOrWhiteSpace(database) && !string.IsNullOrWhiteSpace(instance))
            url += $"/{Uri.EscapeDataString(database)}/{Uri.EscapeDataString(instance)}";
        return command == null ? url : url + "?command=" + Uri.EscapeDataString(command);
    }
}
