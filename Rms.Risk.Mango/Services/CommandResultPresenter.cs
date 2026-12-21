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
using System.Text.RegularExpressions;
using MongoDB.Bson;

namespace Rms.Risk.Mango.Services;

internal sealed record CommandResultFact(string Label, string Value);
internal sealed record CommandResultTable(string Title, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows,
    int TotalRows, bool Tail = false);
internal sealed record CommandResultSeries(string Label, string Color, IReadOnlyList<double?> Values);
internal sealed record CommandResultChart(string Title, string Description, IReadOnlyList<string> Labels,
    IReadOnlyList<CommandResultSeries> Series, string Unit, bool Stacked = false, bool Wide = false);
internal sealed record CommandResultSummary(string Outcome, bool IsError, IReadOnlyList<CommandResultFact> Facts,
    IReadOnlyList<string> Notices, IReadOnlyList<CommandResultTable> Tables, IReadOnlyList<CommandResultChart>? Charts = null);

internal static class CommandResultPresenter
{
    private const int RowLimit = 50;
    private enum ValueFormat { Default, Bytes, Megabytes, Seconds, Milliseconds, Health, Fields }
    private sealed record Column(string Path, string Label, ValueFormat Format = ValueFormat.Default);
    private static readonly HashSet<string> Metadata = new(StringComparer.Ordinal)
    {
        "ok", "$clusterTime", "operationTime", "topologyVersion", "electionId", "$configServerState",
        "clusterParameterTime", "lastCommittedOpTime", "signature"
    };

    internal static CommandResultSummary Present(string command, BsonDocument reply)
    {
        var facts = new List<CommandResultFact>();
        var notices = new List<string>();
        var tables = new List<CommandResultTable>();
        var database = command == "dbStats" ? DatabaseStatisticsResult.Parse(reply) : null;
        if (database != null) notices.AddRange(database.Notices);
        var failed = Failed(reply);
        var scale = database != null ? 1 : Read(reply, "scaleFactor") is { IsNumeric: true } factor ? factor.ToDouble() : 1;
        var outcome = failed ? "The command reported a failure." : "Server response received.";
        if (!failed && Read(reply, "ok") is { IsNumeric: true } ok && ok.ToDouble() == 1)
            outcome = "Command acknowledged.";

        void Fact(string path, string label, ValueFormat format = ValueFormat.Default)
        {
            if (Read(database?.Totals ?? reply, path) is { } value)
                facts.Add(new(label, Format(value, format, format == ValueFormat.Bytes ? scale : 1)));
        }
        void Table(string title, BsonValue? source, params Column[] columns)
        {
            if (source is not BsonArray array) return;
            var documents = array.OfType<BsonDocument>().ToList();
            var visible = columns.Where(c => documents.Any(d => Read(d, c.Path) != null)).ToList();
            tables.Add(new(title, visible.Select(c => c.Label).ToList(),
                documents.Take(RowLimit).Select(d => (IReadOnlyList<string>)visible.Select(c => Format(Read(d, c.Path), c.Format)).ToList()).ToList(),
                array.Count));
        }
        void Map(string title, BsonValue? source)
        {
            if (source is not BsonDocument document) return;
            var values = document.Where(x => !Metadata.Contains(x.Name)).ToList();
            tables.Add(new(title, ["Name", "Value"],
                values.Take(RowLimit).Select(x => (IReadOnlyList<string>)new[] { x.Name, Format(x.Value) }).ToList(), values.Count));
        }
        void Values(string title, BsonValue? source, bool tail = false)
        {
            if (source is not BsonArray array) return;
            var shown = tail ? array.Skip(Math.Max(0, array.Count - RowLimit)) : array.Take(RowLimit);
            tables.Add(new(title, ["Value"], shown.Select(x => (IReadOnlyList<string>)new[] { Format(x) }).ToList(), array.Count, tail));
        }

        Fact("note", "Note");
        Fact("state", "State");
        if (command is not ("hello" or "isMaster")) Fact("msg", "Message");
        switch (command)
        {
            case "ping":
                if (!failed && Read(reply, "ok") is { IsNumeric: true } ping && ping.ToDouble() == 1)
                    outcome = "Server is reachable.";
                break;
            case "collStats":
            case "dbStats":
                Fact("ns", "Collection"); Fact("db", "Database"); Fact("sharded", "Sharded");
                Fact("count", "Documents"); Fact("objects", "Documents"); Fact("collections", "Collections"); Fact("views", "Views");
                Fact("size", "Data size", ValueFormat.Bytes); Fact("dataSize", "Data size", ValueFormat.Bytes);
                Fact("storageSize", "Storage size", ValueFormat.Bytes); Fact("avgObjSize", "Average document size", ValueFormat.Bytes);
                Fact("totalIndexSize", "Index size", ValueFormat.Bytes); Fact("indexSize", "Index size", ValueFormat.Bytes);
                Fact("totalSize", "Total size", ValueFormat.Bytes); Fact("nindexes", "Indexes"); Fact("indexes", "Indexes");
                if (database != null)
                {
                    Fact("freeStorageSize", "Reusable collection storage", ValueFormat.Bytes);
                    Fact("indexFreeStorageSize", "Reusable index storage", ValueFormat.Bytes);
                }
                Fact("capped", "Capped"); Fact("maxSize", "Maximum size", ValueFormat.Bytes); Fact("nchunks", "Chunks");
                break;
            case "buildInfo":
                Fact("version", "MongoDB version"); Fact("modules", "Modules"); Fact("bits", "Architecture (bits)");
                Fact("storageEngines", "Storage engines"); Fact("maxBsonObjectSize", "Maximum document size", ValueFormat.Bytes);
                break;
            case "hello":
            case "isMaster":
                Fact("setName", "Replica set"); Fact("me", "This member"); Fact("primary", "Primary");
                Fact("isWritablePrimary", "Writable primary"); Fact("ismaster", "Writable primary"); Fact("secondary", "Secondary");
                Fact("arbiterOnly", "Arbiter only"); Fact("readOnly", "Read only");
                if (Read(reply, "msg") is BsonString { Value: "isdbgrid" }) facts.Add(new("Endpoint type", "Sharding router"));
                Values("Members", Read(reply, "hosts")); Values("Passive members", Read(reply, "passives")); Values("Arbiters", Read(reply, "arbiters"));
                break;
            case "serverStatus":
            case "getDiagnosticData":
                var server = command == "getDiagnosticData" ? Read(reply, "data.serverStatus") as BsonDocument : reply;
                if (server != null)
                {
                    foreach (var (path, label, format) in new (string, string, ValueFormat)[]
                    {
                        ("host", "Host", ValueFormat.Default), ("version", "MongoDB version", ValueFormat.Default),
                        ("process", "Process", ValueFormat.Default), ("uptime", "Uptime", ValueFormat.Seconds),
                        ("storageEngine.name", "Storage engine", ValueFormat.Default),
                        ("connections.current", "Current connections", ValueFormat.Default),
                        ("connections.available", "Available connections", ValueFormat.Default),
                        ("mem.resident", "Resident memory", ValueFormat.Megabytes),
                        ("network.bytesIn", "Network received", ValueFormat.Bytes), ("network.bytesOut", "Network sent", ValueFormat.Bytes),
                        ("opcounters.query", "Queries", ValueFormat.Default), ("opcounters.insert", "Inserts", ValueFormat.Default),
                        ("opcounters.update", "Updates", ValueFormat.Default), ("opcounters.delete", "Deletes", ValueFormat.Default)
                    })
                        if (Read(server, path) is { } value) facts.Add(new(label, Format(value, format)));
                }
                break;
            case "hostInfo":
                Fact("system.hostname", "Host"); Fact("os.name", "Operating system"); Fact("os.version", "OS version");
                Fact("system.numCores", "CPU cores"); Fact("system.memSizeMB", "System memory", ValueFormat.Megabytes);
                break;
            case "getCmdLineOpts":
                Fact("parsed.net.port", "Port"); Fact("parsed.storage.dbPath", "Data directory");
                Fact("parsed.replication.replSetName", "Replica set"); Fact("parsed.security.authorization", "Authorization");
                Fact("parsed.sharding.clusterRole", "Cluster role");
                break;
            case "connectionStatus":
                Table("Authenticated users", Read(reply, "authInfo.authenticatedUsers"), new("user", "User"), new("db", "Database"));
                Table("Authenticated roles", Read(reply, "authInfo.authenticatedUserRoles"), new("role", "Role"), new("db", "Database"));
                break;
            case "validate":
                if (Read(reply, "valid") is BsonBoolean valid)
                {
                    failed |= !valid.Value;
                    outcome = valid.Value && !failed ? "Collection is valid." : "Collection validation failed.";
                }
                Fact("ns", "Collection"); Fact("nrecords", "Documents checked"); Fact("nInvalidDocuments", "Invalid documents");
                Fact("nNonCompliantDocuments", "Documents failing schema validation");
                Fact("nIndexes", "Indexes checked"); Map("Keys per index", Read(reply, "keysPerIndex"));
                if (Read(reply, "indexDetails") is BsonDocument indexes)
                    foreach (var index in indexes.Where(x => x.Value is BsonDocument))
                    {
                        var detail = index.Value.AsBsonDocument;
                        if (Read(detail, "valid") is BsonBoolean { Value: false })
                        {
                            failed = true;
                            outcome = "Collection validation failed.";
                            notices.Add("Invalid index: " + index.Name);
                        }
                        Messages(Read(detail, "errors"), index.Name + ": ", notices);
                    }
                break;
            case "listDatabases":
                Fact("totalSize", "Total size on disk", ValueFormat.Bytes);
                Table("Databases", Read(reply, "databases"), new("name", "Database"), new("sizeOnDisk", "Size on disk", ValueFormat.Bytes), new("empty", "Empty"));
                break;
            case "listShards":
                Table("Shards", Read(reply, "shards"), new("_id", "Shard"), new("host", "Connection"), new("state", "State"),
                    new("tags", "Zones"), new("draining", "Draining"));
                break;
            case "getShardMap":
                Map("Shard connections", Read(reply, "map"));
                break;
            case "distinct":
                Values("Distinct values", Read(reply, "values"));
                break;
            case "currentOp":
                Table("Operations", Read(reply, "inprog"), new("opid", "Operation ID"), new("op", "Operation"), new("ns", "Namespace"),
                    new("secs_running", "Running", ValueFormat.Seconds), new("active", "Active"), new("waitingForLock", "Waiting for lock"), new("client", "Client"));
                break;
            case "getLog":
                Fact("totalLinesWritten", "Total lines written"); Values("Recent log lines", Read(reply, "log"), true);
                break;
            case "getParameter":
            case "getClusterParameter":
                foreach (var item in reply.Where(x => !Metadata.Contains(x.Name)))
                {
                    if (item.Value is BsonDocument settings) Map(Humanize(item.Name), settings);
                    else if (item.Value is BsonArray parameters && item.Name == "clusterParameters")
                    {
                        foreach (var parameter in parameters.OfType<BsonDocument>())
                            Map(Format(Read(parameter, "_id")), new BsonDocument(parameter.Where(x => x.Name != "_id")));
                    }
                    else facts.Add(new(Humanize(item.Name), Format(item.Value)));
                }
                break;
            case "getDefaultRWConcern":
            case "setDefaultRWConcern":
                Fact("defaultReadConcern.level", "Read concern"); Fact("defaultWriteConcern.w", "Write acknowledgement");
                Fact("defaultWriteConcern.wtimeout", "Write timeout", ValueFormat.Milliseconds); Fact("defaultWriteConcern.j", "Journal acknowledgement");
                break;
            case "replSetGetStatus":
                Fact("set", "Replica set"); Fact("date", "Reported at"); Fact("myState", "This member state");
                Table("Replica set members", Read(reply, "members"), new("name", "Member"), new("stateStr", "State"), new("health", "Health", ValueFormat.Health),
                    new("uptime", "Uptime", ValueFormat.Seconds), new("optimeDate", "Last applied operation"), new("syncSourceHost", "Sync source"),
                    new("lastHeartbeatMessage", "Heartbeat message"));
                break;
            case "replSetGetConfig":
                Fact("config._id", "Replica set"); Fact("config.version", "Configuration version");
                Table("Member configuration", Read(reply, "config.members"), new("host", "Member"), new("priority", "Priority"), new("votes", "Votes"),
                    new("arbiterOnly", "Arbiter only"), new("hidden", "Hidden"), new("buildIndexes", "Build indexes"));
                break;
            case "replSetGetRBID":
                Fact("rbid", "Rollback identifier");
                break;
            case "balancerStatus":
                Fact("mode", "Balancer mode"); Fact("inBalancerRound", "Balancing in progress"); Fact("numBalancerRounds", "Balancer rounds");
                break;
            case "balancerCollectionStatus":
                Fact("balanced", "Balanced"); Fact("firstComplianceViolation", "First balancing issue");
                break;
            case "removeShard":
                Fact("remaining.chunks", "Chunks remaining"); Fact("remaining.dbs", "Databases remaining");
                Fact("remaining.jumboChunks", "Jumbo chunks remaining"); Values("Databases to move", Read(reply, "dbsToMove"));
                break;
            case "dbHash":
                Fact("host", "Host"); Fact("md5", "Database hash"); Fact("timeMillis", "Elapsed", ValueFormat.Milliseconds);
                Map("Collection hashes", Read(reply, "collections"));
                break;
            case "top":
                if (Read(reply, "totals") is BsonDocument totals)
                    Table("Collection activity", new BsonArray(totals.Where(x => x.Value is BsonDocument).Select(x =>
                        new BsonDocument(x.Value.AsBsonDocument).Add("namespace", x.Name))),
                        new("namespace", "Namespace"), new("readLock.count", "Reads"), new("writeLock.count", "Writes"),
                        new("total.count", "Total operations"));
                break;
            case "planCacheListFilters":
                Table("Index filters", Read(reply, "filters"), new("query", "Query fields", ValueFormat.Fields),
                    new("sort", "Sort fields", ValueFormat.Fields), new("indexes", "Allowed indexes"));
                break;
            default:
                Fact("ns", "Collection");
                Fact("bytesFreed", "Space reclaimed", ValueFormat.Bytes); Fact("numIndexesBefore", "Indexes before");
                Fact("numIndexesAfter", "Indexes after"); Fact("nIndexesWas", "Indexes before"); Fact("nIndexes", "Indexes after");
                Fact("createdCollectionAutomatically", "Collection created"); Fact("lockCount", "Remaining fsync locks");
                Fact("numFiles", "Files flushed"); Fact("queryShapeHash", "Query shape hash");
                Fact("settings", "Applied settings"); Fact("millis", "Elapsed", ValueFormat.Milliseconds);
                break;
        }

        if (Read(reply, "cursor") is BsonDocument cursor)
        {
            var batch = Read(cursor, "firstBatch") ?? Read(cursor, "nextBatch");
            switch (command)
            {
                case "listCollections":
                    Table("Collections", batch, new("name", "Name"), new("type", "Type"), new("options.capped", "Capped"),
                        new("options.timeseries.timeField", "Time-series field"));
                    break;
                case "listIndexes":
                    Table("Indexes", batch, new("name", "Name"), new("key", "Keys"), new("unique", "Unique"),
                        new("sparse", "Sparse"), new("expireAfterSeconds", "TTL", ValueFormat.Seconds), new("hidden", "Hidden"));
                    break;
                case "checkMetadataConsistency":
                    Table("Metadata inconsistencies", batch, new("type", "Issue"), new("description", "Description"), new("details", "Details"));
                    break;
                default:
                    Table("Returned items", batch, new("name", "Name"), new("_id", "Identifier"), new("state", "State"), new("status", "Status"));
                    break;
            }
            if (Read(cursor, "id") is { IsNumeric: true } id && id.ToInt64() != 0)
                notices.Add("Partial listing: only the returned batch is shown. More results remain on the server.");
        }
        if (Read(reply, "raw") is BsonDocument shards)
        {
            if (database == null) Table("Shard outcomes", new BsonArray(shards.Where(x => x.Value is BsonDocument).Select(x =>
                new BsonDocument { ["name"] = x.Name, ["status"] = Failed(x.Value.AsBsonDocument) ? "Failed" : "Response received",
                    ["message"] = Read(x.Value.AsBsonDocument, "errmsg") ?? Read(x.Value.AsBsonDocument, "writeConcernError.errmsg")
                        ?? (Read(x.Value.AsBsonDocument, "writeErrors") is BsonArray { Count: > 0 } errors ? Format(errors[0]) : "") })),
                new("name", "Shard"), new("status", "Status"), new("message", "Message"));
            if (shards.Values.OfType<BsonDocument>().Any(Failed))
            {
                failed = true;
                outcome = "One or more shards reported a failure.";
            }
        }
        Messages(Read(reply, "errmsg"), "Error: ", notices);
        Messages(Read(reply, "warnings"), "Warning: ", notices);
        Messages(Read(reply, "errors"), "Error: ", notices);
        Messages(Read(reply, "writeErrors"), "Write error: ", notices);
        if (Read(reply, "writeConcernError") is { } concern)
            notices.Add("Write acknowledgement could not be confirmed: " + Format(Read(concern as BsonDocument, "errmsg") ?? concern));
        Fact("codeName", "Error code"); Fact("code", "Error number");
        if (facts.Count == 0 && tables.Count == 0 && database == null)
            foreach (var item in reply.Where(x => !Metadata.Contains(x.Name) && x.Name is not ("warnings" or "errors" or "errmsg" or "writeErrors" or "writeConcernError")
                         && !(database != null && x.Name == "raw")).Take(12))
                facts.Add(new(Humanize(item.Name), Format(item.Value)));
        if (failed && outcome is "Command acknowledged." or "Server response received.") outcome = "The command reported a failure.";
        return new(outcome, failed, facts, notices, tables, database?.Charts);
    }

    internal static bool Failed(BsonDocument reply) =>
        Read(reply, "ok") is { IsNumeric: true } ok && ok.ToDouble() == 0
        || Read(reply, "ok") is BsonBoolean { Value: false }
        || Read(reply, "valid") is BsonBoolean { Value: false }
        || Read(reply, "errors") is BsonArray { Count: > 0 }
        || Read(reply, "writeErrors") is BsonArray { Count: > 0 }
        || Read(reply, "writeConcernError") is BsonDocument;

    private static BsonValue? Read(BsonDocument? source, string path)
    {
        BsonValue? value = source;
        foreach (var part in path.Split('.'))
            value = value is BsonDocument document && document.TryGetValue(part, out var next) ? next : null;
        return value;
    }

    private static void Messages(BsonValue? source, string prefix, List<string> notices)
    {
        if (source is BsonArray array)
        {
            foreach (var item in array.Take(20))
                notices.Add(prefix + Format(item is BsonDocument d ? Read(d, "errmsg") ?? item : item));
            if (array.Count > 20) notices.Add("Additional messages are available in the JSON tab.");
        }
        else if (source != null && !source.IsBsonNull && source.ToString() != "")
            notices.Add(prefix + Format(source));
    }

    private static string Format(BsonValue? value, ValueFormat format = ValueFormat.Default, double scale = 1, int depth = 0)
    {
        if (value == null) return "Not returned";
        if (value.IsBsonNull) return "Null";
        if (format == ValueFormat.Fields && value is BsonDocument fields) return string.Join(", ", fields.Names);
        if (value.IsNumeric)
        {
            var number = value.ToDouble();
            if (format is ValueFormat.Bytes or ValueFormat.Megabytes && double.IsFinite(number))
            {
                number *= format == ValueFormat.Megabytes ? 1024 * 1024 : scale;
                var units = new[] { "B", "KiB", "MiB", "GiB", "TiB", "PiB" };
                var unit = 0;
                while (Math.Abs(number) >= 1024 && unit < units.Length - 1) { number /= 1024; unit++; }
                return number.ToString("N2", CultureInfo.InvariantCulture).TrimEnd('0').TrimEnd('.') + " " + units[unit];
            }
            if (format == ValueFormat.Health) return number == 1 ? "Healthy" : number == 0 ? "Unreachable" : number.ToString(CultureInfo.InvariantCulture);
            var text = value switch
            {
                BsonInt32 n => n.Value.ToString("N0", CultureInfo.InvariantCulture),
                BsonInt64 n => n.Value.ToString("N0", CultureInfo.InvariantCulture),
                _ => value.ToString() ?? ""
            };
            return text + (format == ValueFormat.Seconds ? " s" : format == ValueFormat.Milliseconds ? " ms" : "");
        }
        return value switch
        {
            BsonString s => s.Value,
            BsonBoolean b => b.Value ? "Yes" : "No",
            BsonDateTime date when date.MillisecondsSinceEpoch is >= -62135596800000 and <= 253402300799999
                => date.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
            BsonDateTime date => date.MillisecondsSinceEpoch.ToString(CultureInfo.InvariantCulture) + " ms since Unix epoch",
            BsonDocument { ElementCount: 0 } => "No fields",
            BsonArray { Count: 0 } => "None",
            BsonDocument d when depth < 2 => string.Join("; ", d.Take(4).Select(x => x.Name + ": " + Format(x.Value, depth: depth + 1)))
                + (d.ElementCount > 4 ? $"; +{d.ElementCount - 4} more fields" : ""),
            BsonDocument d => $"{d.ElementCount} fields (see JSON)",
            BsonArray a when depth < 2 => string.Join(", ", a.Take(4).Select(x => Format(x, depth: depth + 1)))
                + (a.Count > 4 ? $"; +{a.Count - 4} more values" : ""),
            BsonArray a => $"{a.Count} values (see JSON)",
            BsonBinaryData data => $"Binary data ({data.Bytes.Length:N0} bytes)",
            _ => value.ToString() ?? ""
        };
    }

    private static string Humanize(string name)
    {
        var text = Regex.Replace(name.Replace('_', ' '), "([a-z0-9])([A-Z])", "$1 $2");
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }
}
