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
#pragma warning disable CS1591
namespace Rms.Risk.Mango.Pivot.UI.Explain;

/// <summary>Severity of a finding, badge or number. Higher is worse.</summary>
public enum PlanSeverity
{
    None,
    Ok,
    Info,
    Warn,
    Bad
}

public record PlanBadge(string Text, PlanSeverity Severity);

public record PlanStat(string Label, string Value);

/// <summary>Index bounds of one key field.</summary>
public record IndexBound(string Field, string Bounds, bool Unbounded);

public record PlanKpi(string Label, string Value, string Note, PlanSeverity Severity);

public record PlanFinding(PlanSeverity Severity, string Title, string Detail, string Impact, string ImpactLabel);

/// <summary>Single stage of a query plan or aggregation pipeline.</summary>
public class PlanNode
{
    public string  Name   { get; set; } = "";
    public string  Detail { get; set; } = "";
    public long?   Rows   { get; set; }
    public double? CumMs  { get; set; }
    public double? SelfMs { get; set; }

    public List<PlanBadge>  Badges   { get; } = [];
    public List<PlanStat>   Stats    { get; } = [];
    public List<IndexBound> Bounds   { get; } = [];
    public List<PlanNode>   Children { get; } = [];

    /// <summary>Worst severity of the badges of this node.</summary>
    public PlanSeverity IntrinsicSeverity
        => Badges.Count == 0 ? PlanSeverity.None : Badges.Max(x => x.Severity);

    public IEnumerable<PlanNode> Flatten()
    {
        yield return this;
        foreach (var c in Children)
            foreach (var n in c.Flatten())
                yield return n;
    }
}

/// <summary>Plan executed on one shard (or on the single server).</summary>
public class ShardPlan
{
    public string    Name     { get; set; } = "";
    public string    Host     { get; set; } = "";
    public double?   Ms       { get; set; }
    public long?     Keys     { get; set; }
    public long?     Docs     { get; set; }
    public long?     Returned { get; set; }
    public PlanNode? Storage  { get; set; }

    public List<PlanNode> Pipeline { get; } = [];

    public IEnumerable<PlanNode> AllNodes
        => (Storage?.Flatten() ?? []).Concat(Pipeline.SelectMany(x => x.Flatten()));
}

public class ExplainPlan
{
    public string  Kind          { get; set; } = "";
    public string  Namespace     { get; set; } = "";
    public string  ServerVersion { get; set; } = "";
    public string  ServerHost    { get; set; } = "";
    public string  MergeType     { get; set; } = "";
    public string  ShapeHash     { get; set; } = "";
    public bool    HasStats      { get; set; }
    public double? MedianMs      { get; set; }
    public double? MaxMs         { get; set; }

    public List<ShardPlan>   Shards   { get; } = [];
    public List<PlanNode>    Merge    { get; } = [];
    public List<PlanKpi>     Kpis     { get; } = [];
    public List<PlanFinding> Findings { get; } = [];
}
