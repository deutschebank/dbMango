# GROUP: group and accumulate

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> group["GROUP BY"] --> key["key expression or expr AS name"]
    key --> comma[","] --> key
    key --> finish([End])
    key --> let["LET"] --> accumulator["accumulator AS name"] --> finish
    accumulator --> next[","] --> accumulator
```

## Overview

GROUP emits one document per group, with the key in `_id` and accumulated values
alongside it. It maps to `$group`. Input fields that are neither part of the key
nor explicitly accumulated are not retained.

Grouping does not guarantee output order. A later SORT sees the new grouped
shape; a compound desk/book key uses `_id.Desk`, not a top-level `Desk`.
A single unaliased field key is stored directly in `_id`.

## Syntax and MongoDB mapping

`GROUP BY <key-list> [LET <accumulator-list>]` emits `_id` plus accumulator
fields. Multiple bare key fields build an object key; a single unaliased field
becomes a scalar key. An aliased expression creates a named member (a redundant
self-alias may be removed). The current assignment listener rejects bare
`null`; use DO for MongoDB's all-input `_id: null` pattern.

Use MongoDB accumulator functions such as `sum`, `avg`, `max`, `min`, `first`,
`last`, `push`, and `addToSet`, subject to server support. `sum(1)` counts rows.
Functions such as `first`/`last` depend on input ordering; sort before grouping
when that distinction matters.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `GROUP BY Desk LET sum(amount) AS Total` | `{"$group":{"_id":"$Desk","Total":{"$sum":"$amount"}}}` |
| `GROUP BY Desk, Book LET sum(1) AS Trades, max(amount) AS Largest` | `{"$group":{"_id":{"Desk":"$Desk","Book":"$Book"},"Trades":{"$sum":1},"Largest":{"$max":"$amount"}}}` |
| `DO {"$group":{"_id":null,"Total":{"$sum":"$amount"}}}` | `{"$group":{"_id":null,"Total":{"$sum":"$amount"}}}` |
| `GROUP BY $data.k AS TAStructureID LET sum(ifNull($data.v.New.Value, 0.0)) AS "TA New"` | `{"$group":{"_id":{"TAStructureID":"$data.k"},"TA New":{"$sum":{"$ifNull":["$data.v.New.Value",0.0]}}}}` |

> **Alternative:** [COUNT BY](afh-count.md) emits `$sortByCount` directly when
> only value frequencies are needed. It is not a sorting synonym.

[Contents](afh-contents.md) | [SORT](afh-sort.md) | [BUCKET](afh-bucket.md)
