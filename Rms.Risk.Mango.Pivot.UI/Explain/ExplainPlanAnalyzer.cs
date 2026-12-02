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

namespace Rms.Risk.Mango.Pivot.UI.Explain;

/// <summary>Calculates headline numbers and detects performance penalties in a parsed plan.</summary>
public static class ExplainPlanAnalyzer
{
    private const long BigScan = 100_000;

    /// <summary>Fills <see cref="ExplainPlan.Kpis"/> and <see cref="ExplainPlan.Findings"/>.</summary>
    public static void Analyze(ExplainPlan plan)
    {
        var withMs = plan.Shards.Where(x => x.Ms.HasValue).OrderBy(x => x.Ms).ToList();
        if (withMs.Count > 0)
        {
            plan.MaxMs    = withMs[^1].Ms;
            plan.MedianMs = withMs.Count % 2 == 1
                ? withMs[withMs.Count / 2].Ms
                : (withMs[withMs.Count / 2 - 1].Ms + withMs[withMs.Count / 2].Ms) / 2;
        }

        var rep = withMs.Count > 0 ? withMs[^1] : plan.Shards[0];

        AddFindings(plan, rep);
        AddKpis(plan, rep);

        plan.Findings.Sort((a, b) => b.Severity.CompareTo(a.Severity));
    }

    private static void AddKpis(ExplainPlan plan, ShardPlan rep)
    {
        var k = plan.Kpis;
        var shards = plan.Shards;
        var docs     = shards.Sum(x => x.Docs ?? 0);
        var keys     = shards.Sum(x => x.Keys ?? 0);
        var returned = shards.Sum(x => x.Returned ?? 0);

        if (!plan.HasStats)
        {
            k.Add(new("Shards", shards.Count.ToString(), shards.Count == 1 ? "single server" : "plan is executed on each", PlanSeverity.Ok));
            k.Add(new("Pipeline stages", rep.Pipeline.Count.ToString(), "after the collection access", PlanSeverity.Ok));
            var idx = shards.SelectMany(x => x.AllNodes).Where(x => x.Name is "IXSCAN" or "DISTINCT_SCAN")
                .Select(x => x.Detail.Split(',')[0]).Distinct().ToList();
            k.Add(new("Indexes used", idx.Count == 0 ? "none" : idx.Count.ToString(), idx.Count == 0 ? "no index access" : string.Join(", ", idx),
                idx.Count == 0 ? PlanSeverity.Warn : PlanSeverity.Ok));
            var scans = shards.SelectMany(x => x.AllNodes).Count(x => x.Name == "COLLSCAN");
            k.Add(new("Collection scans", scans.ToString(), scans == 0 ? "good" : "every document is read", scans == 0 ? PlanSeverity.Ok : PlanSeverity.Bad));
            return;
        }

        var maxMs = plan.MaxMs ?? 0;
        k.Add(new("Total time", FormatMs(maxMs), shards.Count > 1 ? $"slowest shard ({rep.Name}) defines the query" : "execution time",
            maxMs >= 10_000 ? PlanSeverity.Bad : maxMs >= 2_000 ? PlanSeverity.Warn : PlanSeverity.Ok));

        if (shards.Count > 1 && plan.MedianMs is > 0)
        {
            var skew = maxMs / plan.MedianMs.Value;
            k.Add(new("Shard skew", $"{skew:0.0}\u00d7", $"slowest vs median ({FormatMs(plan.MedianMs.Value)})",
                maxMs < 1000 ? PlanSeverity.Ok : skew >= 3 ? PlanSeverity.Bad : skew >= 1.5 ? PlanSeverity.Warn : PlanSeverity.Ok));
        }
        else
        {
            k.Add(new("Shards", shards.Count.ToString(), "single server", PlanSeverity.Ok));
        }

        var examined = Math.Max(docs, keys);
        var ratio    = returned > 0 ? (double)examined / returned : 0;
        k.Add(new("Docs examined", FormatCount(docs), shards.Count > 1 ? $"across {shards.Count} shards" : "documents read from storage",
            docs >= BigScan * 10 ? PlanSeverity.Warn : PlanSeverity.Ok));
        k.Add(new("Keys examined", FormatCount(keys), "index entries read", PlanSeverity.Ok));
        k.Add(new("Scan efficiency", returned > 0 ? $"{ratio:0.#} : 1" : "n/a", "examined per returned document",
            returned == 0 || examined < 1000 ? PlanSeverity.Ok : ratio >= 100 ? PlanSeverity.Bad : ratio >= 10 ? PlanSeverity.Warn : PlanSeverity.Ok));

        var spills = shards.SelectMany(x => x.AllNodes).Count(x => x.Badges.Any(b => b.Text == "spilled to disk"));
        k.Add(new("Spilled to disk", spills.ToString(), spills == 0 ? "no stage spilled" : "stages exceeded memory limit",
            spills == 0 ? PlanSeverity.Ok : PlanSeverity.Bad));
    }

    private static void AddFindings(ExplainPlan plan, ShardPlan rep)
    {
        var f      = plan.Findings;
        var shards = plan.Shards;
        var docs   = shards.Sum(x => x.Docs ?? 0);
        var keys   = shards.Sum(x => x.Keys ?? 0);
        var ret    = shards.Sum(x => x.Returned ?? 0);

        if (!plan.HasStats)
        {
            f.Add(new(PlanSeverity.Info, "Plan only, no timings",
                "This is a query planner output. Run \"Explain stats\" to execute the query and see rows, time and examined documents per stage.", "", ""));
        }

        var nodes = rep.AllNodes.ToList();

        foreach (var scan in nodes.Where(x => x.Name == "COLLSCAN").Take(1))
        {
            f.Add(new(PlanSeverity.Bad, "Collection scan",
                $"No index is used to find documents; every document in the collection is read. Add an index matching the filter{(string.IsNullOrEmpty(scan.Detail) ? "" : " (" + scan.Detail + ")")}.",
                plan.HasStats ? FormatCount(docs) : "all", plan.HasStats ? "docs scanned" : "documents"));
        }

        foreach (var ix in nodes.Where(x => x.Name is "IXSCAN" && x.Bounds.Count > 0).Take(1))
        {
            var open = ix.Bounds.Count(x => x.Unbounded);
            if (open == 0 || open * 2 < ix.Bounds.Count)
                continue;

            var sev = plan.HasStats && keys < BigScan ? PlanSeverity.Warn : open == ix.Bounds.Count ? PlanSeverity.Bad : PlanSeverity.Warn;
            var title = open == ix.Bounds.Count ? "Full index scan" : "Index only partially used";
            f.Add(new(sev, title,
                $"Index {ix.Detail.Split(',')[0]} is used, but only {ix.Bounds.Count - open} of {ix.Bounds.Count} key fields are bounded. {open} fields scan the full range, so a large part of the index is walked. Put selective filter fields first or add them to the query.",
                plan.HasStats ? FormatCount(keys) : $"{open}/{ix.Bounds.Count}", plan.HasStats ? "keys scanned" : "fields unbounded"));
        }

        var fetch = nodes.FirstOrDefault(x => x.Name == "FETCH");
        if (fetch != null && plan.HasStats && (rep.Docs ?? 0) >= BigScan && fetch.Rows is > 0)
        {
            f.Add(new(PlanSeverity.Warn, "Every document is fetched",
                "The query is not covered by the index: FETCH loads the full document for each key. A covering index (project only indexed fields) avoids it.",
                FormatCount(docs), "docs fetched"));
        }

        var sort = nodes.FirstOrDefault(x => x.Name == "SORT");
        if (sort != null)
        {
            var spilled = sort.Badges.Any(x => x.Text == "spilled to disk");
            f.Add(new(spilled ? PlanSeverity.Bad : PlanSeverity.Warn, spilled ? "Sort spilled to disk" : "Blocking in-memory sort",
                "The sort is not satisfied by an index, so all documents are read and sorted in memory. Use an index that ends with the sort keys.",
                sort.Rows.HasValue ? FormatCount(sort.Rows.Value) : "", sort.Rows.HasValue ? "docs sorted" : ""));
        }

        if (plan.HasStats && ret > 0 && Math.Max(docs, keys) >= 1000)
        {
            var ratio = (double)Math.Max(docs, keys) / ret;
            if (ratio >= 10)
            {
                f.Add(new(ratio >= 100 ? PlanSeverity.Bad : PlanSeverity.Warn, "Low selectivity",
                    $"{FormatCount(Math.Max(docs, keys))} entries were examined to return {FormatCount(ret)} documents. The index does not narrow the search enough.",
                    $"{ratio:0}:1", "examined per returned"));
            }
        }

        AddShardFindings(plan, rep);
        AddPipelineFindings(plan, rep);

        foreach (var node in nodes.Where(x => x.Badges.Any(b => b.Text == "spilled to disk") && x.Name != "SORT").Take(1))
        {
            f.Add(new(PlanSeverity.Bad, $"{node.Name} spilled to disk",
                "The stage exceeded its memory limit and wrote to disk. Reduce the data reaching it or enable allowDiskUse with more memory.", "", ""));
        }

        if (plan.HasStats && !f.Any(x => x.Severity >= PlanSeverity.Warn))
        {
            f.Add(new(PlanSeverity.Ok, "No obvious problems", "The plan uses an index efficiently and no stage stands out.", "", ""));
        }
    }

    private static void AddShardFindings(ExplainPlan plan, ShardPlan rep)
    {
        var shards = plan.Shards;
        if (!plan.HasStats || shards.Count < 2 || plan.MedianMs is not > 0 || plan.MaxMs < 1000)
            return;

        var skew = plan.MaxMs!.Value / plan.MedianMs.Value;
        if (skew >= 1.5)
        {
            var fastest = shards.Where(x => x.Ms.HasValue).MinBy(x => x.Ms)!;
            var perDocSlow = PerDoc(rep);
            var perDocFast = PerDoc(fastest);
            var perDoc = perDocSlow.HasValue && perDocFast.HasValue
                ? $" Cost per document is {perDocSlow:0.#} \u00b5s on {rep.Name} vs {perDocFast:0.#} \u00b5s on {fastest.Name}, which points to the shard host (cache, disk, load) rather than the query."
                : "";
            plan.Findings.Add(new(skew >= 3 ? PlanSeverity.Bad : PlanSeverity.Warn, "Slow shards",
                $"{rep.Name} needs {FormatMs(rep.Ms!.Value)}, the fastest shard {FormatMs(fastest.Ms!.Value)}; the median is {FormatMs(plan.MedianMs.Value)}.{perDoc}",
                $"{skew:0.0}\u00d7", "slowest vs median"));
        }

        var withDocs = shards.Where(x => x.Docs.HasValue).ToList();
        if (withDocs.Count > 1)
        {
            var avg = withDocs.Average(x => (double)x.Docs!.Value);
            var top = withDocs.MaxBy(x => x.Docs)!;
            if (avg > 0 && top.Docs!.Value / avg >= 1.25 && top.Docs.Value >= BigScan)
            {
                plan.Findings.Add(new(PlanSeverity.Warn, $"Data skew on {top.Name}",
                    $"{top.Name} holds {FormatCount(top.Docs.Value)} matching documents, {top.Docs.Value / avg:0.00}\u00d7 the shard average. Chunk distribution is uneven for this filter.",
                    $"+{(top.Docs.Value / avg - 1) * 100:0}%", "docs vs average"));
            }
        }
    }

    private static void AddPipelineFindings(ExplainPlan plan, ShardPlan rep)
    {
        if (!plan.HasStats)
            return;

        var rows = rep.Pipeline.Where(x => x.Rows.HasValue).ToList();
        for (var i = 1; i < rows.Count; i += 1)
        {
            var node = rows[i];
            var prev = rows[i - 1].Rows!.Value;
            if (node.Name is not ("$unwind" or "$lookup") || prev < BigScan || node.Rows!.Value < prev * 1.5)
                continue;

            var factor = (double)node.Rows.Value / prev;
            var totalIn  = plan.Shards.Sum(x => x.Pipeline.Where(p => p.Rows.HasValue).ElementAtOrDefault(i - 1)?.Rows ?? 0);
            var totalOut = plan.Shards.Sum(x => x.Pipeline.Where(p => p.Rows.HasValue).ElementAtOrDefault(i)?.Rows ?? 0);
            plan.Findings.Add(new(PlanSeverity.Warn, $"{node.Name} multiplies rows by {factor:0.00}",
                $"{FormatCount(totalIn)} rows become {FormatCount(totalOut)} before the next stage. Check whether the data can be reduced first or stored in an unwound form.",
                $"+{FormatCount(totalOut - totalIn)}", "extra rows"));
            break;
        }

        var heavy = rep.Pipeline.Where(x => x.SelfMs.HasValue && rep.Ms is > 0)
            .OrderByDescending(x => x.SelfMs).FirstOrDefault();
        if (heavy != null && heavy.SelfMs!.Value / rep.Ms!.Value >= 0.4 && heavy.SelfMs.Value >= 1000)
        {
            plan.Findings.Add(new(PlanSeverity.Info, $"{heavy.Name} dominates the pipeline",
                $"It takes {heavy.SelfMs.Value / rep.Ms.Value:P0} of the time on {rep.Name}.", FormatMs(heavy.SelfMs.Value), "self time"));
        }
    }

    private static double? PerDoc(ShardPlan s)
        => s.Ms.HasValue && s.Docs is > 0 ? s.Ms.Value * 1000.0 / s.Docs.Value : null;

    /// <summary>Formats milliseconds as ms, s or min.</summary>
    public static string FormatMs(double ms)
        => ms >= 60_000 ? $"{ms / 60_000:0.0} min"
         : ms >= 1000   ? $"{ms / 1000:0.0} s"
         : $"{ms:0} ms";

    /// <summary>Formats a count using K/M suffixes.</summary>
    public static string FormatCount(long n)
        => n >= 1_000_000 ? (n / 1_000_000.0).ToString("0.00", CultureInfo.InvariantCulture) + "M"
         : n >= 1_000     ? (n / 1_000.0).ToString("0.0", CultureInfo.InvariantCulture) + "K"
         : n.ToString(CultureInfo.InvariantCulture);
}
