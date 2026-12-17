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
using MongoDB.Bson;

namespace Rms.Risk.Mango.Services;

internal sealed record DatabaseStatisticsResult(BsonDocument Totals, IReadOnlyList<CommandResultChart> Charts, IReadOnlyList<string> Notices)
{
    private static readonly string[] ByteFields =
    [
        "dataSize", "storageSize", "indexSize", "totalSize", "freeStorageSize", "indexFreeStorageSize", "fileSize", "fsUsedSize", "fsTotalSize"
    ];

    internal static DatabaseStatisticsResult Parse(BsonDocument reply)
    {
        var notices = new List<string>();
        var charts = new List<CommandResultChart>();
        var parentScale = Scale(reply, 1);
        var totals = Normalize(reply, parentScale, "Database", notices);
        var shards = new List<(string Name, BsonDocument Stats)>();
        var partial = false;
        if (reply.TryGetValue("raw", out var raw) && raw is BsonDocument responses)
        {
            foreach (var entry in responses)
            {
                if (entry.Value is not BsonDocument doc || CommandResultPresenter.Failed(doc))
                {
                    partial = true;
                    var message = entry.Value is BsonDocument error ? error.GetValue("errmsg", "Statistics unavailable").ToString() : "Unrecognized response";
                    notices.Add($"{entry.Name}: {message}. This shard is excluded from diagrams.");
                    continue;
                }
                shards.Add((entry.Name.Split('/')[0], Normalize(doc, parentScale, entry.Name, notices)));
            }
        }
        if (partial) notices.Add("Partial shard coverage: distribution charts and shard-derived totals include only responding shards.");
        if (shards.Count > 0)
        {
            foreach (var key in ByteFields.Where(x => x is not ("fsUsedSize" or "fsTotalSize")))
                if (Number(totals, key) == null && shards.All(x => Number(x.Stats, key) != null))
                {
                    var allocationKey = key == "freeStorageSize" ? "storageSize" : key == "indexFreeStorageSize" ? "indexSize" : null;
                    if (allocationKey != null && Number(reply, allocationKey) != null
                        && (partial || shards.Any(x => Number(x.Stats, allocationKey) == null)))
                        continue;
                    totals[key] = shards.Sum(x => Number(x.Stats, key)!.Value);
                }
            foreach (var key in new[] { "objects", "collections", "views", "indexes" })
                if (!totals.Contains(key) && shards.All(x => Number(x.Stats, key) != null))
                {
                    var count = shards.Sum(x => x.Stats[key].ToDecimal());
                    totals[key] = count <= long.MaxValue ? new BsonInt64((long)count) : new BsonDecimal128(count);
                }
            if (!totals.Contains("avgObjSize") && Number(totals, "objects") is > 0 and var objects && Number(totals, "dataSize") is { } data)
                totals["avgObjSize"] = data / objects;
            if (!reply.Contains("collections"))
                notices.Add("Collection, view and index counts are summed across responding shards; the same namespace may be counted on more than one shard.");
        }
        if (!totals.Contains("totalSize") && Number(totals, "storageSize") is { } storage && Number(totals, "indexSize") is { } index)
            totals["totalSize"] = storage + index;

        var footprint = new[] { ("Logical document data", "dataSize"), ("Collection allocation", "storageSize"), ("Index allocation", "indexSize") }
            .Where(x => Number(totals, x.Item2) != null).ToList();
        if (footprint.Count > 0)
            charts.Add(Chart("Overall data footprint",
                "Logical data is uncompressed. Collection and index allocation are physical sizes; do not add logical size to them or interpret the difference as free space.",
                ["Database"], footprint.Select((x, i) => new CommandResultSeries(x.Item1, new[] { "#1d5dc7", "#147285", "#9163ff" }[i],
                    [Number(totals, x.Item2)])).ToList()));

        var allocation = new List<(string Label, double Allocated, double? Free)>();
        if (Number(totals, "storageSize") is { } collectionSize)
            allocation.Add(("Collections", collectionSize, Number(totals, "freeStorageSize")));
        if (Number(totals, "indexSize") is { } indexSize)
            allocation.Add(("Indexes", indexSize, Number(totals, "indexFreeStorageSize")));
        if (allocation.Count > 0)
        {
            var slice = new HealthStorageSlice("Database", Number(totals, "storageSize") ?? 0, Number(totals, "freeStorageSize"),
                Number(totals, "indexSize") ?? 0, Number(totals, "indexFreeStorageSize"));
            charts.Add(Chart("Storage utilization",
                "Reusable storage is inside MongoDB's allocated files, not free filesystem space. Grey bars show allocation only when reusable space was not returned.",
                allocation.Select(x => x.Label).ToList(),
                [
                    new("In use", "#1d5dc7", allocation.Select(x => x.Free == null ? (double?)null
                        : x.Label == "Collections" ? slice.UsedStorageBytes : slice.UsedIndexBytes).ToList()),
                    new("Reusable", "#147285", allocation.Select(x => x.Free == null ? (double?)null : Math.Clamp(x.Free.Value, 0, x.Allocated)).ToList()),
                    new("Allocated; free not reported", "#8493a7", allocation.Select(x => x.Free == null ? (double?)x.Allocated : null).ToList())
                ], stacked: true));
            if (allocation.Any(x => x.Free == null))
                notices.Add("Reusable storage was not returned for some allocations. On servers that support it, enable Include reusable storage and rerun; missing free space is not treated as zero.");
        }

        if (shards.Count > 0)
        {
            var known = new List<HealthStorageSlice>();
            foreach (var shard in shards)
                if (Number(shard.Stats, "storageSize") is { } dataAllocation && Number(shard.Stats, "indexSize") is { } indexAllocation)
                    known.Add(new(shard.Name, dataAllocation, Number(shard.Stats, "freeStorageSize"),
                        indexAllocation, Number(shard.Stats, "indexFreeStorageSize")));
            if (known.Count > 0)
            {
                var total = known.Sum(x => x.StorageBytes + x.IndexBytes);
                var complete = known.Count == shards.Count && !partial;
                var labels = known.Select(x => x.Name + (total > 0
                    ? $" ({(100 * ((x.StorageBytes + x.IndexBytes) / total)).ToString("0.#", CultureInfo.InvariantCulture)}%)" : "")).ToList();
                charts.Add(Chart("Storage by shard",
                    $"Physical storage across {(complete ? "reported shards" : "shards with available allocations only")}: index used, index free, storage used and storage free, matching MongoDB health. Free space is reusable inside MongoDB files, not filesystem free space."
                    + " Percentages show each displayed shard's share of allocation."
                    + (total == 0 ? " All reported allocations are zero." : ""),
                    labels,
                    [
                        new("Index used", "#6610f2", known.Select(x => (double?)x.UsedIndexBytes).ToList()),
                        new("Index free", "#994d15", known.Select(x => x.FreeIndexBytes is { } free ? (double?)Math.Clamp(free, 0, x.IndexBytes) : null).ToList()),
                        new("Storage used", "#1d5dc7", known.Select(x => (double?)x.UsedStorageBytes).ToList()),
                        new("Storage free", "#147285", known.Select(x => x.FreeStorageBytes is { } free ? (double?)Math.Clamp(free, 0, x.StorageBytes) : null).ToList())
                    ], stacked: true, wide: true));
                if (known.Any(x => x.FreeStorageBytes is null || x.FreeIndexBytes is null))
                    notices.Add("Free space was not reported for some shard bars; allocated size is shown in place of measured used size. On supporting servers, enable Include reusable storage and rerun.");
            }
            if (known.Count < shards.Count)
                notices.Add("Some responding shards did not return collection and index allocations and are omitted from the distribution chart.");
        }
        else if (!partial)
            notices.Add("No per-shard statistics were returned. A shard-distribution chart requires dbStats results from a sharding router.");

        if (Number(totals, "fsUsedSize") is { } used && Number(totals, "fsTotalSize") is { } capacity)
        {
            if (used <= capacity)
                charts.Add(Chart("Filesystem utilization", "Filesystem figures are those reported by this endpoint; they can include other databases and files.",
                    ["Reported filesystem"], [new("Used", "#1d5dc7", [used]), new("Free", "#147285", [capacity - used])], stacked: true));
            else notices.Add("Reported filesystem usage exceeds capacity; filesystem utilization cannot be calculated.");
        }
        if (charts.Count == 0) notices.Add("No usable size measurements were returned for database diagrams. See JSON for the complete response.");
        return new(totals, charts, notices);
    }

    private static CommandResultChart Chart(string title, string description, IReadOnlyList<string> labels,
        IReadOnlyList<CommandResultSeries> series, bool stacked = false, bool wide = false)
    {
        var max = stacked
            ? Enumerable.Range(0, labels.Count).Select(i => series.Sum(x => x.Values[i] ?? 0)).DefaultIfEmpty().Max()
            : series.SelectMany(x => x.Values).Where(x => x.HasValue).Select(x => x!.Value).DefaultIfEmpty().Max();
        var (divider, unit) = max >= 1073741824 ? (1073741824d, "GiB") : max >= 1048576 ? (1048576d, "MiB")
            : max >= 1024 ? (1024d, "KiB") : (1d, "B");
        return new(title, description, labels, series.Select(x => x with { Values = x.Values.Select(v => v / divider).ToList() }).ToList(), unit, stacked, wide);
    }

    private static BsonDocument Normalize(BsonDocument source, double? inheritedScale, string name, List<string> notices)
    {
        var result = new BsonDocument(source);
        var scale = Scale(source, inheritedScale);
        foreach (var key in ByteFields)
        {
            result.Remove(key);
            var number = Number(source, key);
            if (number.HasValue && scale.HasValue && double.IsFinite(number.Value * scale.Value))
                result[key] = number.Value * scale.Value;
            else if (source.Contains(key))
                notices.Add($"{name}: {key} could not be interpreted as a non-negative size with a valid scale factor.");
        }
        foreach (var pair in new[] { ("storageSize", "freeStorageSize"), ("indexSize", "indexFreeStorageSize") })
            if (Number(result, pair.Item1) is { } allocated && Number(result, pair.Item2) is { } free && free > allocated)
                notices.Add($"{name}: reported reusable space exceeds allocation; its diagram is capped at the allocated size.");
        return result;
    }

    private static double? Scale(BsonDocument source, double? fallback) => source.Contains("scaleFactor")
        ? Number(source, "scaleFactor") is > 0 and var scale ? scale : null : fallback;

    private static double? Number(BsonDocument source, string key) =>
        source.TryGetValue(key, out var value) && value.IsNumeric && double.IsFinite(value.ToDouble()) && value.ToDouble() >= 0
            ? value.ToDouble() : null;
}
