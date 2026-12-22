# OUT: write an output collection

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> out["OUT TO"]
    out --> collection["#quot;collection#quot;"] --> finish([End])
    out --> qualified["DATABASE #quot;database#quot; COLLECTION #quot;collection#quot;"]
    qualified --> timeSeries["TIMESERIES json-object"] --> finish
    qualified --> finish
```

## Overview

OUT writes aggregation results to a collection, replacing its contents according
to MongoDB's `$out` semantics. It is not a read-only preview or a client-side
export. It differs from MERGE, which can reconcile individual target records.

Writing has authorization, target, topology, and transaction requirements.
Do not emulate OUT with client-side deletes or infer that parsing grants
permission to replace data.

## Syntax and MongoDB mapping

`OUT TO "collection"` emits the string shorthand. The qualified form emits
an object with `db` and `coll`; TIMESERIES adds the raw `timeseries` object and
requires the explicit qualified target.

OUT must be the last stage of a top-level pipeline and cannot be nested.
MongoDB validates target indexes, time-series support, sharding, transactions,
and write permissions. Imported target shapes that cannot be represented use DO.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `OUT TO "dailyTotals"` | `{"$out":"dailyTotals"}` |
| `OUT TO DATABASE "risk" COLLECTION "dailyTotals"` | `{"$out":{"db":"risk","coll":"dailyTotals"}}` |
| `OUT TO DATABASE "risk" COLLECTION "dailySeries" TIMESERIES {"timeField":"COB","metaField":"Desk"}` | `{"$out":{"db":"risk","coll":"dailySeries","timeseries":{"timeField":"COB","metaField":"Desk"}}}` |

> **Write warning:** the current preview and pivot paths reject OUT. There is
> no protected write-execution UI in this syntax feature. Review exported
> commands and use an explicitly authorized execution workflow.

[Contents](afh-contents.md) | [MERGE](afh-merge.md) | [Execution safeguards](afh-execution.md)
