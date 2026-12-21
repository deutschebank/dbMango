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
using Microsoft.AspNetCore.Authorization;
using MongoDB.Bson;
using MongoDB.Driver;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Services.Security;

namespace Rms.Risk.Mango.Services;

/// <summary>Overall health classification reported by a probe.</summary>
public enum HealthState
{
    /// <summary>The component is healthy.</summary>
    Healthy,
    /// <summary>The component requires attention.</summary>
    Warning,
    /// <summary>The component is in a critical state.</summary>
    Critical,
    /// <summary>Health could not be determined.</summary>
    Unknown
}

/// <summary>Health of an individual replica-set member.</summary>
/// <param name="Name">Member name.</param>
/// <param name="Role">Reported member role.</param>
/// <param name="State">Health classification.</param>
/// <param name="Detail">Explanation of the classification.</param>
public sealed record HealthMember(string Name, string Role, HealthState State, string Detail);
/// <summary>Health of a replica set and its members.</summary>
/// <param name="Name">Replica-set name.</param>
/// <param name="State">Health classification.</param>
/// <param name="Members">Reported member health.</param>
/// <param name="Detail">Explanation of the classification.</param>
public sealed record HealthReplica(string Name, HealthState State, IReadOnlyList<HealthMember> Members, string Detail);
/// <summary>Health of a shard and its replica set, when available.</summary>
/// <param name="Name">Shard name.</param>
/// <param name="State">Health classification.</param>
/// <param name="Replica">Replica-set health, if available.</param>
/// <param name="Detail">Explanation of the classification.</param>
public sealed record HealthShard(string Name, HealthState State, HealthReplica? Replica, string Detail);

/// <summary>Storage and index usage for a database or shard.</summary>
/// <param name="Name">Database or shard label.</param>
/// <param name="StorageBytes">Allocated collection storage in bytes.</param>
/// <param name="FreeStorageBytes">Reusable collection storage in bytes, if reported.</param>
/// <param name="IndexBytes">Allocated index storage in bytes.</param>
/// <param name="FreeIndexBytes">Reusable index storage in bytes, if reported.</param>
public sealed record HealthStorageSlice(string Name, double StorageBytes, double? FreeStorageBytes, double IndexBytes, double? FreeIndexBytes)
{
    /// <summary>Gets allocated collection storage less reported reusable storage.</summary>
    public double UsedStorageBytes => Math.Max(0, StorageBytes - Math.Clamp(FreeStorageBytes ?? 0, 0, StorageBytes));
    /// <summary>Gets allocated index storage less reported reusable storage.</summary>
    public double UsedIndexBytes => Math.Max(0, IndexBytes - Math.Clamp(FreeIndexBytes ?? 0, 0, IndexBytes));
}

/// <summary>Database counts and storage statistics.</summary>
/// <param name="Collections">Number of collections.</param>
/// <param name="Objects">Number of documents.</param>
/// <param name="Indexes">Number of indexes.</param>
/// <param name="DataBytes">Uncompressed document data size in bytes.</param>
/// <param name="StorageBytes">Allocated collection storage in bytes.</param>
/// <param name="IndexBytes">Allocated index storage in bytes.</param>
public sealed record HealthDatabaseMetrics(long Collections, long Objects, long Indexes, double DataBytes, double StorageBytes, double IndexBytes)
{
    /// <summary>Gets the number of views.</summary>
    public long Views { get; init; }
    /// <summary>Gets the average document size in bytes.</summary>
    public double AverageObjectBytes { get; init; }
    /// <summary>Gets reported reusable collection storage in bytes.</summary>
    public double FreeStorageBytes { get; init; }
    /// <summary>Gets reported reusable index storage in bytes.</summary>
    public double FreeIndexBytes { get; init; }
    /// <summary>Gets whether reusable collection storage was reported.</summary>
    public bool FreeStorageReported { get; init; }
    /// <summary>Gets whether reusable index storage was reported.</summary>
    public bool FreeIndexReported { get; init; }
    /// <summary>Gets total storage and index bytes.</summary>
    public double TotalBytes { get; init; }
    /// <summary>Gets the reported file size in bytes, if available.</summary>
    public double? FileBytes { get; init; }
    /// <summary>Gets used filesystem space in bytes, if available.</summary>
    public double? FileSystemUsedBytes { get; init; }
    /// <summary>Gets total filesystem space in bytes, if available.</summary>
    public double? FileSystemTotalBytes { get; init; }
    /// <summary>Gets whether collection counts were aggregated from shard results.</summary>
    public bool CountsFromShards { get; init; }
    /// <summary>Gets the number of shards that reported collection counts, when sharded.</summary>
    public int CollectionShardCount { get; init; }
    /// <summary>Gets the minimum per-shard (single-replica) collection count across shards, if available.</summary>
    public long? MinShardCollections { get; init; }
    /// <summary>Gets the maximum per-shard (single-replica) collection count across shards, if available.</summary>
    public long? MaxShardCollections { get; init; }
    /// <summary>Gets the number of shards that reported index counts, when sharded.</summary>
    public int IndexShardCount { get; init; }
    /// <summary>Gets the minimum per-shard (single-replica) index count across shards, if available.</summary>
    public long? MinShardIndexes { get; init; }
    /// <summary>Gets the maximum per-shard (single-replica) index count across shards, if available.</summary>
    public long? MaxShardIndexes { get; init; }

    /// <summary>Extracts database metrics from a MongoDB database statistics response.</summary>
    public static HealthDatabaseMetrics FromBson(BsonDocument result)
    {
        var shards = result.TryGetValue("raw", out var raw) && raw.IsBsonDocument
            ? raw.AsBsonDocument.Elements.Where(x => x.Value.IsBsonDocument).Select(x => x.Value.AsBsonDocument).ToList()
            : [];

        double Total(string key) => Number(result, key) ?? shards.Sum(x => Number(x, key) ?? 0);
        List<long> ShardValues(string key) => shards.Select(x => Number(x, key)).Where(x => x.HasValue).Select(x => (long)x!.Value).ToList();

        var shardCollections = ShardValues("collections");
        var shardIndexes = ShardValues("indexes");

        var objects = (long)Total("objects");
        var dataBytes = Total("dataSize");
        var storageBytes = Total("storageSize");
        var indexBytes = Total("indexSize");
        return new HealthDatabaseMetrics((long)Total("collections"), objects, (long)Total("indexes"), dataBytes, storageBytes, indexBytes)
        {
            Views = (long)Total("views"),
            AverageObjectBytes = Number(result, "avgObjSize") ?? (objects > 0 ? dataBytes / objects : 0),
            FreeStorageBytes = Total("freeStorageSize"),
            FreeIndexBytes = Total("indexFreeStorageSize"),
            FreeStorageReported = Number(result, "freeStorageSize") is not null || shards.Count > 0 && shards.All(x => Number(x, "freeStorageSize") is not null),
            FreeIndexReported = Number(result, "indexFreeStorageSize") is not null || shards.Count > 0 && shards.All(x => Number(x, "indexFreeStorageSize") is not null),
            TotalBytes = Number(result, "totalSize") ?? (storageBytes + indexBytes),
            FileBytes = Number(result, "fileSize"),
            FileSystemUsedBytes = Number(result, "fsUsedSize"),
            FileSystemTotalBytes = Number(result, "fsTotalSize"),
            CountsFromShards = shards.Count > 0 && Number(result, "collections") is null,
            CollectionShardCount = shardCollections.Count,
            MinShardCollections = shardCollections.Count > 1 ? shardCollections.Min() : null,
            MaxShardCollections = shardCollections.Count > 1 ? shardCollections.Max() : null,
            IndexShardCount = shardIndexes.Count,
            MinShardIndexes = shardIndexes.Count > 1 ? shardIndexes.Min() : null,
            MaxShardIndexes = shardIndexes.Count > 1 ? shardIndexes.Max() : null
        };
    }

    /// <summary>Returns a per-shard storage breakdown when raw stats are available, or one database-wide entry otherwise.</summary>
    public static IReadOnlyList<HealthStorageSlice> StorageFromBson(BsonDocument result)
    {
        if (result.TryGetValue("raw", out var raw) && raw.IsBsonDocument && raw.AsBsonDocument.ElementCount > 0)
        {
            var slices = raw.AsBsonDocument.Elements
                .Where(x => x.Value.IsBsonDocument)
                .Select(x => Slice(x.Name.Split('/')[0], x.Value.AsBsonDocument))
                .ToList();
            if (slices.Count > 0)
                return slices;
        }

        return Number(result, "storageSize") is not null || Number(result, "indexSize") is not null
            ? [Slice("Selected database", result)]
            : [];
    }

    private static HealthStorageSlice Slice(string name, BsonDocument doc) => new(
        name, Number(doc, "storageSize") ?? 0, Number(doc, "freeStorageSize"),
        Number(doc, "indexSize") ?? 0, Number(doc, "indexFreeStorageSize"));

    private static double? Number(BsonDocument doc, string key) => doc.TryGetValue(key, out var value) &&
        value.BsonType is BsonType.Int32 or BsonType.Int64 or BsonType.Double or BsonType.Decimal128
        ? value.ToDouble() : null;
}

/// <summary>Instance-level metrics extracted from server status.</summary>
/// <param name="Version">Server version.</param>
/// <param name="UptimeSeconds">Server uptime in seconds.</param>
/// <param name="Connections">Current connections.</param>
/// <param name="AvailableConnections">Available connections.</param>
public sealed record HealthInstanceMetrics(string Version, long UptimeSeconds, long Connections, long AvailableConnections)
{
    /// <summary>Gets the total number of connections created, if reported.</summary>
    public long? TotalConnections { get; init; }
    /// <summary>Gets the received network bytes, if reported.</summary>
    public long? BytesIn { get; init; }
    /// <summary>Gets the sent network bytes, if reported.</summary>
    public long? BytesOut { get; init; }
    /// <summary>Gets the network request count, if reported.</summary>
    public long? Requests { get; init; }
    /// <summary>Gets resident memory in MiB, if reported.</summary>
    public long? ResidentMemoryMiB { get; init; }
    /// <summary>Gets the insert operation count, if reported.</summary>
    public long? InsertOps { get; init; }
    /// <summary>Gets the query operation count, if reported.</summary>
    public long? QueryOps { get; init; }
    /// <summary>Gets the update operation count, if reported.</summary>
    public long? UpdateOps { get; init; }
    /// <summary>Gets the delete operation count, if reported.</summary>
    public long? DeleteOps { get; init; }
    /// <summary>Gets the command operation count, if reported.</summary>
    public long? CommandOps { get; init; }

    /// <summary>Extracts instance metrics from a MongoDB server status response.</summary>
    public static HealthInstanceMetrics FromBson(BsonDocument result)
    {
        static BsonDocument Section(BsonDocument doc, string key) =>
            doc.TryGetValue(key, out var value) && value.IsBsonDocument ? value.AsBsonDocument : new BsonDocument();

        static long? Number(BsonDocument doc, string key) => doc.TryGetValue(key, out var value) &&
            value.BsonType is BsonType.Int32 or BsonType.Int64 or BsonType.Double
            ? value.ToInt64() : null;

        var connections = Section(result, "connections");
        var network = Section(result, "network");
        var memory = Section(result, "mem");
        var ops = Section(result, "opcounters");
        return new HealthInstanceMetrics(
            result.GetValue("version", "Unknown").ToString() ?? "Unknown",
            Number(result, "uptime") ?? 0,
            Number(connections, "current") ?? 0,
            Number(connections, "available") ?? 0)
        {
            TotalConnections = Number(connections, "totalCreated"),
            BytesIn = Number(network, "bytesIn"),
            BytesOut = Number(network, "bytesOut"),
            Requests = Number(network, "numRequests"),
            ResidentMemoryMiB = Number(memory, "resident"),
            InsertOps = Number(ops, "insert"),
            QueryOps = Number(ops, "query"),
            UpdateOps = Number(ops, "update"),
            DeleteOps = Number(ops, "delete"),
            CommandOps = Number(ops, "command")
        };
    }
}

/// <summary>Captures permissions, statistics and topology health from one probe.</summary>
public sealed class HealthSnapshot
{
    /// <summary>Gets the UTC time at which the snapshot was created.</summary>
    public DateTime CheckedAtUtc { get; init; } = DateTime.UtcNow;
    /// <summary>Gets whether the user can read the database.</summary>
    public bool CanRead { get; init; }
    /// <summary>Gets whether the user can write to the database.</summary>
    public bool CanWrite { get; init; }
    /// <summary>Gets whether the user can view topology information.</summary>
    public bool CanViewTopology { get; init; }
    /// <summary>Gets or sets the reported feature compatibility version.</summary>
    public string? FeatureCompatibilityVersion { get; set; }
    /// <summary>Gets or sets the feature compatibility probe error, if any.</summary>
    public string? FeatureCompatibilityError { get; set; }
    /// <summary>Gets or sets the separately queried server version, if available.</summary>
    public string? ServerVersion { get; set; }
    /// <summary>Gets or sets the server version probe error, if any.</summary>
    public string? ServerVersionError { get; set; }
    /// <summary>Gets or sets the detected deployment type.</summary>
    public string Deployment { get; set; } = "Unknown";
    /// <summary>Gets or sets the topology health classification.</summary>
    public HealthState TopologyState { get; set; } = HealthState.Unknown;
    /// <summary>Gets or sets the explanation of topology health.</summary>
    public string TopologyDetail { get; set; } = "Topology could not be checked.";
    /// <summary>Gets or sets the database statistics probe error, if any.</summary>
    public string? DatabaseError { get; set; }
    /// <summary>Gets or sets the instance statistics probe error, if any.</summary>
    public string? InstanceError { get; set; }
    /// <summary>Gets or sets the raw database statistics response.</summary>
    public BsonDocument? DatabaseStats { get; set; }
    /// <summary>Gets or sets the raw server status response.</summary>
    public BsonDocument? ServerStatus { get; set; }
    /// <summary>Gets or sets the minimum observed server uptime in seconds across probed nodes.</summary>
    public long? MinUptimeSeconds { get; set; }
    /// <summary>Gets or sets the maximum observed server uptime in seconds across probed nodes.</summary>
    public long? MaxUptimeSeconds { get; set; }
    /// <summary>Gets or sets the number of nodes that reported uptime.</summary>
    public int UptimeNodeCount { get; set; }
    /// <summary>Gets or sets whether the topology endpoint responded successfully.</summary>
    public bool RouterResponding { get; set; }
    /// <summary>Gets whether at least one monitored endpoint responded.</summary>
    public bool EndpointResponding => DatabaseStats is not null || ServerStatus is not null || RouterResponding;
    /// <summary>Gets database metrics when statistics are available.</summary>
    public HealthDatabaseMetrics? DatabaseMetrics => DatabaseStats is null ? null : HealthDatabaseMetrics.FromBson(DatabaseStats);
    /// <summary>Gets storage metrics per shard or for the selected database.</summary>
    public IReadOnlyList<HealthStorageSlice> StorageBreakdown => DatabaseStats is null ? [] : HealthDatabaseMetrics.StorageFromBson(DatabaseStats);
    /// <summary>Gets instance metrics when server status is available.</summary>
    public HealthInstanceMetrics? InstanceMetrics => ServerStatus is null ? null : HealthInstanceMetrics.FromBson(ServerStatus);
    /// <summary>Gets the health results for discovered shards.</summary>
    public List<HealthShard> Shards { get; } = [];
    /// <summary>Gets or sets replica-set health for a non-sharded deployment.</summary>
    public HealthReplica? Replica { get; set; }
}

/// <summary>Collects database, instance and topology health subject to user permissions.</summary>
/// <param name="session">The session used to access MongoDB.</param>
/// <param name="authorization">The authorization service used to check access.</param>
public sealed class HealthProbe(IUserSession session, IAuthorizationService authorization)
{
    /// <summary>Checks health for a database and instance, requiring read access.</summary>
    public async Task<HealthSnapshot> CheckAsync(string database, string instance, CancellationToken token)
    {
        if (!await session.CanAccess(authorization, DatabaseAccessPolicyExtensions.ReadAccessPolicy, database))
            throw new UnauthorizedAccessException("Read access to this database is required.");

        var canWrite = await session.CanAccess(authorization, DatabaseAccessPolicyExtensions.WriteAccessPolicy, database);
        var canViewTopology = await session.CanAccess(authorization, DatabaseAccessPolicyExtensions.AdminAccessPolicy, database);
        var snapshot = new HealthSnapshot { CanRead = true, CanWrite = canWrite, CanViewTopology = canViewTopology };
        var db = session.GetCustomAdmin(database, instance);
        var admin = session.GetCustomAdmin(database, "admin");

        try
        {
            snapshot.DatabaseStats = await ExecuteAsync(db, new BsonDocument { { "dbStats", 1 }, { "freeStorage", 1 } }, token);
        }
        catch (Exception e) when (IsProbeFailure(e, token))
        {
            snapshot.DatabaseError = "Database statistics are unavailable.";
        }

        try
        {
            snapshot.ServerStatus = await ExecuteAsync(admin, new BsonDocument("serverStatus", 1), token);
            await CheckServerUptimesAsync(session, snapshot, token);
        }
        catch (Exception e) when (IsProbeFailure(e, token))
        {
            snapshot.InstanceError = "Instance statistics are unavailable or access was denied.";
        }

        if (snapshot.ServerStatus is null)
        {
            try
            {
                var buildInfo = await ExecuteAsync(admin, new BsonDocument("buildInfo", 1), token);
                snapshot.ServerVersion = buildInfo.GetValue("version", BsonNull.Value).IsString
                    ? buildInfo["version"].AsString : null;
            }
            catch (Exception e) when (IsProbeFailure(e, token))
            {
                snapshot.ServerVersionError = "Server version is unavailable or access was denied.";
            }
        }

        try
        {
            var parameter = await ExecuteAsync(admin, new BsonDocument { { "getParameter", 1 }, { "featureCompatibilityVersion", 1 } }, token);
            if (parameter.TryGetValue("featureCompatibilityVersion", out var fcv) && fcv.IsBsonDocument &&
                fcv.AsBsonDocument.TryGetValue("version", out var version) && version.IsString)
                snapshot.FeatureCompatibilityVersion = version.AsString;
        }
        catch (Exception e) when (IsProbeFailure(e, token))
        {
            snapshot.FeatureCompatibilityError = "Feature compatibility is unavailable or access was denied.";
        }

        if (!canViewTopology)
            return snapshot;

        try
        {
            var hello = await ExecuteAsync(admin, new BsonDocument("hello", 1), token);
            if (!hello.TryGetValue("ok", out var ok) || ok.ToDouble() != 1)
                throw new InvalidOperationException("Server did not acknowledge the hello command.");
            snapshot.RouterResponding = true;
            if (hello.GetValue("msg", "").ToString() == "isdbgrid")
            {
                snapshot.Deployment = "Sharded cluster";
                await CheckShardsAsync(session, admin, snapshot, token);
            }
            else if (hello.Contains("setName"))
            {
                snapshot.Deployment = "Replica set";
                snapshot.Replica = await CheckReplicaAsync(admin, hello["setName"].AsString, token);
                snapshot.TopologyState = snapshot.Replica.State;
                snapshot.TopologyDetail = snapshot.Replica.Detail;
            }
            else
            {
                snapshot.Deployment = "Standalone";
                snapshot.TopologyState = HealthState.Healthy;
                snapshot.TopologyDetail = "Standalone server is responding; no shards or replica set apply.";
            }
        }
        catch (Exception e) when (IsProbeFailure(e, token))
        {
            snapshot.TopologyState = HealthState.Unknown;
            snapshot.TopologyDetail = "Topology could not be checked or access was denied.";
        }

        return snapshot;
    }

    private static async Task CheckShardsAsync(IUserSession session, IMongoDbDatabaseAdminService admin, HealthSnapshot snapshot, CancellationToken token)
    {
        var result = await ExecuteAsync(admin, new BsonDocument("listShards", 1), token);
        if (!result.TryGetValue("shards", out var entries) || !entries.IsBsonArray || entries.AsBsonArray.Count == 0)
        {
            snapshot.TopologyDetail = "No shards were returned by the router.";
            return;
        }

        foreach (var item in entries.AsBsonArray)
        {
            token.ThrowIfCancellationRequested();
            if (!item.IsBsonDocument)
                continue;

            var shard = item.AsBsonDocument;
            var name = shard.GetValue("_id", "Unknown").ToString() ?? "Unknown";
            if (shard.TryGetValue("state", out var shardState) && shardState.IsNumeric && shardState.ToInt32() == 0)
            {
                snapshot.Shards.Add(new HealthShard(name, HealthState.Critical, null, "Shard is inactive according to the router."));
                continue;
            }

            if (!session.DatabaseConfig.DirectConnection)
            {
                snapshot.Shards.Add(new HealthShard(name, HealthState.Unknown, null,
                    "Registered with the router; member health cannot be verified because direct connections are disabled."));
                continue;
            }

            var host = shard.GetValue("host", "").ToString() ?? "";
            var isReplicaSet = host.Contains('/');
            var hosts = isReplicaSet ? host[(host.IndexOf('/') + 1)..].Split(',') : host.Split(',');
            HealthReplica? replica = null;
            var state = HealthState.Unknown;
            var detail = "Shard status is unavailable.";
            foreach (var address in hosts)
            {
                var separator = address.LastIndexOf(':');
                if (separator < 1 || !int.TryParse(address[(separator + 1)..], out var port))
                    continue;

                try
                {
                    var connection = session.GetShardConnection(address[..separator], port, "admin");
                    if (isReplicaSet)
                    {
                        replica = await CheckReplicaAsync(connection, name, token);
                        state = replica.State;
                        detail = replica.Detail;
                    }
                    else
                    {
                        var hello = await ExecuteAsync(connection, new BsonDocument("hello", 1), token);
                        if (!hello.TryGetValue("ok", out var ok) || ok.ToDouble() != 1)
                            continue;
                        state = HealthState.Healthy;
                        detail = "Standalone shard is responding.";
                    }
                    break;
                }
                catch (Exception e) when (IsProbeFailure(e, token))
                {
                    // Other advertised members may still be reachable.
                }
            }

            snapshot.Shards.Add(new HealthShard(name, state, replica, detail));
        }

        snapshot.TopologyState = snapshot.Shards.Count == 0 ? HealthState.Unknown
            : snapshot.Shards.Any(x => x.State == HealthState.Critical) ? HealthState.Critical
            : snapshot.Shards.Any(x => x.State == HealthState.Warning) ? HealthState.Warning
            : snapshot.Shards.Any(x => x.State == HealthState.Unknown) ? HealthState.Unknown
            : HealthState.Healthy;
        snapshot.TopologyDetail = $"{snapshot.Shards.Count(x => x.State == HealthState.Healthy)} healthy, " +
            $"{snapshot.Shards.Count(x => x.State == HealthState.Warning)} degraded, " +
            $"{snapshot.Shards.Count(x => x.State == HealthState.Critical)} unhealthy, " +
            $"{snapshot.Shards.Count(x => x.State == HealthState.Unknown)} unverified of {snapshot.Shards.Count} shards.";
    }

    private static async Task<HealthReplica> CheckReplicaAsync(IMongoDbDatabaseAdminService admin, string name, CancellationToken token)
    {
        var result = await ExecuteAsync(admin, new BsonDocument("replSetGetStatus", 1), token);
        if (!result.TryGetValue("members", out var entries) || !entries.IsBsonArray || entries.AsBsonArray.Count == 0)
            return new HealthReplica(name, HealthState.Unknown, [], "Replica members were not returned.");

        var members = entries.AsBsonArray.Where(x => x.IsBsonDocument).Select(x =>
        {
            var doc = x.AsBsonDocument;
            var role = doc.GetValue("stateStr", "UNKNOWN").ToString() ?? "UNKNOWN";
            var state = role is "PRIMARY" or "SECONDARY" or "ARBITER" ? HealthState.Healthy : role == "UNKNOWN" ? HealthState.Unknown : HealthState.Critical;
            var detail = doc.GetValue("health", 0).ToDouble() == 1 ? role : "Unreachable";
            if (detail == "Unreachable") state = HealthState.Critical;
            return new HealthMember(doc.GetValue("name", "Unknown").ToString() ?? "Unknown", role, state, detail);
        }).ToList();

        var primaryCount = members.Count(x => x.Role == "PRIMARY" && x.State == HealthState.Healthy);
        var state = members.Count == 0 ? HealthState.Unknown
            : primaryCount != 1 ? HealthState.Critical
            : members.Any(x => x.State == HealthState.Critical) ? HealthState.Warning
            : members.Any(x => x.State == HealthState.Unknown) ? HealthState.Unknown
            : HealthState.Healthy;
        var detail = primaryCount == 1 ? $"Primary available; {members.Count(x => x.State == HealthState.Healthy)} of {members.Count} members healthy."
            : "A healthy primary is not available.";
        return new HealthReplica(name, state, members, detail);
    }

    private static async Task CheckServerUptimesAsync(IUserSession session, HealthSnapshot snapshot, CancellationToken token)
    {
        var servers = GetConfiguredServers(session.DatabaseConfig?.MongoDbUrl);
        if (servers.Count > 1)
        {
            var results = await Task.WhenAll(servers.Select(server => ProbeUptimeAsync(session, server.Host, server.Port, token)));
            var uptimes = results.Where(x => x.HasValue).Select(x => x!.Value).ToList();
            if (uptimes.Count > 0)
            {
                snapshot.MinUptimeSeconds = uptimes.Min();
                snapshot.MaxUptimeSeconds = uptimes.Max();
                snapshot.UptimeNodeCount = uptimes.Count;
                return;
            }
        }

        if (snapshot.ServerStatus is not null && TryGetUptimeSeconds(snapshot.ServerStatus, out var uptime))
        {
            snapshot.MinUptimeSeconds = uptime;
            snapshot.MaxUptimeSeconds = uptime;
            snapshot.UptimeNodeCount = 1;
        }
    }

    private static async Task<long?> ProbeUptimeAsync(IUserSession session, string host, int port, CancellationToken token)
    {
        try
        {
            var connection = session.GetShardConnection(host, port, "admin");
            var status = await ExecuteAsync(connection, new BsonDocument("serverStatus", 1), token);
            return TryGetUptimeSeconds(status, out var uptime) ? uptime : null;
        }
        catch (Exception e) when (IsProbeFailure(e, token))
        {
            return null;
        }
    }

    private static IReadOnlyList<(string Host, int Port)> GetConfiguredServers(string? mongoDbUrl)
    {
        if (string.IsNullOrWhiteSpace(mongoDbUrl) || mongoDbUrl.StartsWith("<<", StringComparison.Ordinal))
            return [];

        try
        {
            var url = new MongoUrl(mongoDbUrl);
            var servers = url.Scheme == MongoDB.Driver.Core.Configuration.ConnectionStringScheme.MongoDBPlusSrv
                ? MongoClientSettings.FromUrl(url).Servers
                : url.Servers;

            var unique = new HashSet<(string Host, int Port)>(ServerAddressComparer.Instance);
            var result = new List<(string Host, int Port)>();
            foreach (var server in servers)
            {
                var entry = (server.Host, server.Port);
                if (unique.Add(entry))
                    result.Add(entry);
            }
            return result;
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static bool TryGetUptimeSeconds(BsonDocument doc, out long uptimeSeconds)
    {
        if (doc.TryGetValue("uptime", out var value) &&
            value.BsonType is BsonType.Int32 or BsonType.Int64 or BsonType.Double)
        {
            uptimeSeconds = value.ToInt64();
            return true;
        }

        uptimeSeconds = 0;
        return false;
    }

    private sealed class ServerAddressComparer : IEqualityComparer<(string Host, int Port)>
    {
        public static ServerAddressComparer Instance { get; } = new();
        public bool Equals((string Host, int Port) x, (string Host, int Port) y) =>
            x.Port == y.Port && string.Equals(x.Host, y.Host, StringComparison.OrdinalIgnoreCase);
        public int GetHashCode((string Host, int Port) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Host), obj.Port);
    }

    private static async Task<BsonDocument> ExecuteAsync(IMongoDbDatabaseAdminService admin, BsonDocument command, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        return await admin.RunCommand(command, null, timeout.Token);
    }

    private static bool IsProbeFailure(Exception error, CancellationToken token) =>
        !token.IsCancellationRequested && error is MongoException or TimeoutException or OperationCanceledException or UnauthorizedAccessException or InvalidOperationException or ApplicationException;
}
