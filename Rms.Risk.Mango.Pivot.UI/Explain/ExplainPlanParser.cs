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

namespace Rms.Risk.Mango.Pivot.UI.Explain;

/// <summary>
/// Converts the output of the MongoDB explain command (find or aggregate, sharded or not)
/// into <see cref="ExplainPlan"/>.
/// </summary>
public static class ExplainPlanParser
{
    private static readonly string[] _childKeys = ["inputStage", "inputStages", "outerStage", "innerStage", "thenStage", "elseStage"];

    /// <summary>Parses explain output. Returns null when the document is not a recognised plan.</summary>
    public static ExplainPlan? TryParse(BsonDocument? root)
    {
        if (root == null)
            return null;

        try
        {
            var plan = Parse(root);
            if (plan == null || plan.Shards.Count == 0)
                return null;

            ExplainPlanAnalyzer.Analyze(plan);
            return plan;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static ExplainPlan? Parse(BsonDocument root)
    {
        var plan = new ExplainPlan();

        if (root.TryGetValue("serverInfo", out var si) && si is BsonDocument sdoc)
        {
            plan.ServerHost    = Str(sdoc, "host");
            plan.ServerVersion = Str(sdoc, "version");
        }
        plan.MergeType = Str(root, "mergeType");
        plan.ShapeHash = Str(root, "queryShapeHash");

        if (root.TryGetValue("shards", out var shards) && shards is BsonDocument shardsDoc)
        {
            plan.Kind = "Aggregate";
            foreach (var shard in shardsDoc.Elements)
            {
                if (shard.Value is not BsonDocument sd)
                    continue;
                var sp = ParseSource(sd, shard.Name);
                sp.Host = Str(sd, "host");
                plan.Shards.Add(sp);
            }

            if (root.TryGetValue("splitPipeline", out var split) && split is BsonDocument splitDoc
                && splitDoc.TryGetValue("mergerPart", out var merger) && merger is BsonArray mergerArr)
            {
                foreach (var st in mergerArr.OfType<BsonDocument>())
                    plan.Merge.Add(ParseStage(st));
            }
        }
        else if (root.TryGetValue("stages", out var stages) && stages is BsonArray)
        {
            plan.Kind = "Aggregate";
            plan.Shards.Add(ParseSource(root, "mongod"));
        }
        else if (root.TryGetValue("queryPlanner", out var qpv) && qpv is BsonDocument qp)
        {
            plan.Kind = "Find";
            if (qp.TryGetValue("winningPlan", out var wp) && wp is BsonDocument wpd
                && wpd.TryGetValue("shards", out var wps) && wps is BsonArray wpsArr)
            {
                ParseShardedFind(plan, root, wpsArr);
            }
            else
            {
                plan.Shards.Add(ParseSource(root, "mongod"));
            }
        }
        else
        {
            return null;
        }

        plan.Namespace = FindNamespace(root) ?? "";
        plan.HasStats  = plan.Shards.Any(x => x.Ms.HasValue);
        return plan;
    }

    private static void ParseShardedFind(ExplainPlan plan, BsonDocument root, BsonArray planShards)
    {
        BsonArray? execShards = null;
        if (root.TryGetValue("executionStats", out var es) && es is BsonDocument esd
            && esd.TryGetValue("executionStages", out var stages) && stages is BsonDocument stagesDoc
            && stagesDoc.TryGetValue("shards", out var sh) && sh is BsonArray shArr)
        {
            execShards = shArr;
        }

        foreach (var s in planShards.OfType<BsonDocument>())
        {
            var name = Str(s, "shardName");
            var exec = execShards?.OfType<BsonDocument>().FirstOrDefault(x => Str(x, "shardName") == name);

            var sp = new ShardPlan { Name = name, Host = Str(s, "connectionString") };
            sp.Storage = BuildTree(s.GetValue("winningPlan", new BsonDocument()) as BsonDocument, exec?.GetValue("executionStages", null!) as BsonDocument);

            if (exec != null)
            {
                sp.Ms       = Num(exec, "executionTimeMillis");
                sp.Keys     = (long?)Num(exec, "totalKeysExamined");
                sp.Docs     = (long?)Num(exec, "totalDocsExamined");
                sp.Returned = (long?)Num(exec, "nReturned");
            }
            plan.Shards.Add(sp);
        }
    }

    private static ShardPlan ParseSource(BsonDocument src, string name)
    {
        var shard = new ShardPlan { Name = name };

        if (src.TryGetValue("stages", out var stagesVal) && stagesVal is BsonArray stages)
        {
            PlanNode? cursorNode = null;
            double?   cursorMs   = null;

            foreach (var st in stages.OfType<BsonDocument>())
            {
                var first = st.Elements.FirstOrDefault();
                if (first.Name is "$cursor" or "$geoNearCursor" && first.Value is BsonDocument cursor)
                {
                    ApplyQueryPlanner(shard, cursor);
                    cursorMs = Num(st, "executionTimeMillisEstimate");
                    cursorNode = new PlanNode { Name = first.Name, Rows = (long?)Num(st, "nReturned"), CumMs = cursorMs };
                    if (cursorNode.Rows.HasValue)
                    {
                        shard.Returned = cursorNode.Rows;
                        if (shard.Storage?.CumMs is { } storageMs && cursorMs.HasValue)
                            cursorNode.SelfMs = Math.Max(0, cursorMs.Value - storageMs);
                        shard.Pipeline.Add(cursorNode);
                    }
                    continue;
                }

                shard.Pipeline.Add(ParseStage(st));
            }

            double? prev = cursorMs;
            foreach (var node in shard.Pipeline.Where(x => x != cursorNode))
            {
                if (node.CumMs.HasValue && prev.HasValue)
                    node.SelfMs = Math.Max(0, node.CumMs.Value - prev.Value);
                if (node.CumMs.HasValue)
                    prev = node.CumMs;
            }

            var last = shard.Pipeline.LastOrDefault(x => x.CumMs.HasValue)?.CumMs;
            if (last.HasValue)
                shard.Ms = Math.Max(shard.Ms ?? 0, last.Value);
        }
        else
        {
            ApplyQueryPlanner(shard, src);
        }

        return shard;
    }

    private static void ApplyQueryPlanner(ShardPlan shard, BsonDocument holder)
    {
        BsonDocument? winning = null;
        if (holder.TryGetValue("queryPlanner", out var qp) && qp is BsonDocument qpd
            && qpd.TryGetValue("winningPlan", out var wp) && wp is BsonDocument wpd)
        {
            winning = wpd;
        }

        BsonDocument? execStages = null;
        if (holder.TryGetValue("executionStats", out var es) && es is BsonDocument esd)
        {
            shard.Ms       = Num(esd, "executionTimeMillis");
            shard.Keys     = (long?)Num(esd, "totalKeysExamined");
            shard.Docs     = (long?)Num(esd, "totalDocsExamined");
            shard.Returned = (long?)Num(esd, "nReturned");
            execStages     = esd.GetValue("executionStages", null!) as BsonDocument;
        }

        shard.Storage = BuildTree(winning, execStages);
    }

    private static PlanNode? BuildTree(BsonDocument? plan, BsonDocument? exec)
    {
        if (plan == null)
            return null;

        // slot based engine wraps the classic plan
        if (!plan.Contains("stage") && plan.TryGetValue("queryPlan", out var qpl) && qpl is BsonDocument qplDoc)
            plan = qplDoc;
        if (exec != null && !exec.Contains("stage") && exec.TryGetValue("queryPlan", out var qex) && qex is BsonDocument qexDoc)
            exec = qexDoc;

        var node = new PlanNode { Name = Str(plan, "stage") is { Length: > 0 } n ? n : "?" };
        var src  = exec ?? plan;

        node.Rows  = (long?)Num(src, "nReturned");
        node.CumMs = Num(src, "executionTimeMillisEstimate") ?? (Num(src, "executionTimeNanos") is { } ns ? ns / 1e6 : null);

        FillDetails(node, plan, src);

        foreach (var key in _childKeys)
        {
            if (!plan.TryGetValue(key, out var child))
                continue;

            if (child is BsonDocument cd)
            {
                var ce = exec != null && exec.TryGetValue(key, out var cev) ? cev as BsonDocument : null;
                if (BuildTree(cd, ce) is { } c)
                    node.Children.Add(c);
            }
            else if (child is BsonArray ca)
            {
                var ceArr = exec != null && exec.TryGetValue(key, out var cev) ? cev as BsonArray : null;
                for (var i = 0; i < ca.Count; i += 1)
                {
                    if (ca[i] is not BsonDocument cdi)
                        continue;
                    var ce = ceArr != null && i < ceArr.Count ? ceArr[i] as BsonDocument : null;
                    if (BuildTree(cdi, ce) is { } c)
                        node.Children.Add(c);
                }
            }
        }

        if (node.CumMs.HasValue && node.Children.All(x => x.CumMs.HasValue))
            node.SelfMs = Math.Max(0, node.CumMs.Value - node.Children.Sum(x => x.CumMs!.Value));

        return node;
    }

    private static void FillDetails(PlanNode node, BsonDocument plan, BsonDocument exec)
    {
        switch (node.Name)
        {
            case "IXSCAN":
            case "DISTINCT_SCAN":
                node.Detail = $"{Str(plan, "indexName")}, {Str(plan, "direction")}";
                FillBounds(node, plan);
                AddStat(node, "keys examined", exec, "keysExamined");
                AddStat(node, "seeks", exec, "seeks");
                if (Bool(plan, "isMultiKey"))  node.Badges.Add(new("multikey", PlanSeverity.Info));
                if (Bool(plan, "isPartial"))   node.Badges.Add(new("partial", PlanSeverity.Info));
                if (Bool(plan, "isSparse"))    node.Badges.Add(new("sparse", PlanSeverity.Info));
                break;
            case "COLLSCAN":
                node.Detail = $"{Str(plan, "direction")} {Compact(plan, "filter")}".Trim();
                AddStat(node, "docs examined", exec, "docsExamined");
                node.Badges.Add(new("collection scan", PlanSeverity.Bad));
                break;
            case "FETCH":
                node.Detail = Compact(plan, "filter");
                AddStat(node, "docs examined", exec, "docsExamined");
                break;
            case "SORT":
            case "SORT_MERGE":
                node.Detail = Compact(plan, "sortPattern");
                if (node.Name == "SORT")
                    node.Badges.Add(new("blocking sort", PlanSeverity.Warn));
                if (Bool(exec, "usedDisk"))
                    node.Badges.Add(new("spilled to disk", PlanSeverity.Bad));
                break;
            case "SHARDING_FILTER":
                node.Detail = "orphan filter";
                if (Num(exec, "chunkSkips") is > 0 and var skips)
                    node.Badges.Add(new($"{skips:N0} orphans skipped", PlanSeverity.Warn));
                break;
            case "LIMIT":
            case "SKIP":
                node.Detail = $"{node.Name.ToLowerInvariant()}: {Str(plan, node.Name == "LIMIT" ? "limitAmount" : "skipAmount")}";
                break;
            default:
                node.Detail = plan.Contains("transformBy") ? Compact(plan, "transformBy") : Compact(plan, "filter");
                break;
        }
    }

    private static void FillBounds(PlanNode node, BsonDocument plan)
    {
        if (!plan.TryGetValue("keyPattern", out var kp) || kp is not BsonDocument keyPattern
            || !plan.TryGetValue("indexBounds", out var ib) || ib is not BsonDocument bounds)
            return;

        foreach (var field in keyPattern.Names)
        {
            if (!bounds.TryGetValue(field, out var b) || b is not BsonArray arr)
                continue;

            var text = string.Join(", ", arr.Select(x => x.ToString()));
            var unbounded = arr.Count == 1 && arr[0].ToString() is "[MinKey, MaxKey]" or "[MaxKey, MinKey]";
            node.Bounds.Add(new(field, text, unbounded));
        }

        var open = node.Bounds.Count(x => x.Unbounded);
        if (node.Bounds.Count > 0 && open > 0 && open * 2 >= node.Bounds.Count)
        {
            var sev = open == node.Bounds.Count ? PlanSeverity.Bad : PlanSeverity.Warn;
            node.Badges.Add(new($"{open} of {node.Bounds.Count} fields unbounded", sev));
        }
    }

    private static PlanNode ParseStage(BsonDocument st)
    {
        var first = st.Elements.FirstOrDefault();
        var node  = new PlanNode
        {
            Name   = first.Name ?? "?",
            Detail = first.Value is BsonDocument or BsonArray ? Truncate(first.Value.ToJson(new() { Indent = false })) : first.Value?.ToString() ?? "",
            Rows   = (long?)Num(st, "nReturned"),
            CumMs  = Num(st, "executionTimeMillisEstimate")
        };

        AddStat(node, "peak memory", st, "peakTrackedMemBytes", FormatBytes);
        AddStat(node, "output", st, "totalOutputDataSizeBytes", FormatBytes);
        AddStat(node, "sorted", st, "totalDataSizeSortedBytesEstimate", FormatBytes);

        if (Bool(st, "usedDisk") || Num(st, "spills") is > 0)
            node.Badges.Add(new("spilled to disk", PlanSeverity.Bad));
        else if (st.Contains("usedDisk"))
            node.Badges.Add(new("no spill", PlanSeverity.Ok));

        if (node.Name == "$unwind")
            node.Badges.Add(new("multiplies rows", PlanSeverity.Info));

        return node;
    }

    private static void AddStat(PlanNode node, string label, BsonDocument src, string key, Func<double, string>? fmt = null)
    {
        if (Num(src, key) is not { } v)
            return;
        if (fmt != null && v == 0)
            return;
        node.Stats.Add(new(label, fmt != null ? fmt(v) : ((long)v).ToString("N0")));
    }

    internal static string FormatBytes(double bytes)
        => bytes >= 1 << 30 ? $"{bytes / (1 << 30):0.0} GB"
         : bytes >= 1 << 20 ? $"{bytes / (1 << 20):0.0} MB"
         : bytes >= 1 << 10 ? $"{bytes / (1 << 10):0.0} KB"
         : $"{bytes:0} B";

    private static string? FindNamespace(BsonDocument root)
    {
        if (root.TryGetValue("queryPlanner", out var q) && q is BsonDocument qd)
            return Str(qd, "namespace") is { Length: > 0 } ns ? ns : null;

        if (root.TryGetValue("shards", out var s) && s is BsonDocument sd)
            return sd.Values.OfType<BsonDocument>().Select(FindNamespace).FirstOrDefault(x => x != null);

        if (root.TryGetValue("stages", out var st) && st is BsonArray arr
            && arr.FirstOrDefault() is BsonDocument first
            && first.Elements.FirstOrDefault().Value is BsonDocument cursor)
            return FindNamespace(cursor);

        return null;
    }

    private static string Compact(BsonDocument doc, string key)
        => doc.TryGetValue(key, out var v) && v is BsonDocument or BsonArray
            ? Truncate(v.ToJson(new() { Indent = false }))
            : "";

    private static string Truncate(string s) => s.Length <= 160 ? s : s[..157] + "...";

    private static string Str(BsonDocument doc, string key)
        => doc.TryGetValue(key, out var v) && !v.IsBsonNull ? v.ToString() ?? "" : "";

    private static bool Bool(BsonDocument doc, string key)
        => doc.TryGetValue(key, out var v) && v.IsBoolean && v.AsBoolean;

    internal static double? Num(BsonDocument doc, string key)
    {
        if (!doc.TryGetValue(key, out var v) || !v.IsNumeric)
            return null;
        return v.ToDouble();
    }
}
