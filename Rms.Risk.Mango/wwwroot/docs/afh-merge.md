# MERGE: reconcile results with a target

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> merge["MERGE INTO"] --> target["#quot;collection#quot; or DATABASE #quot;db#quot; COLLECTION #quot;coll#quot;"]
    target --> onChoice{Continue}
    onChoice --> on["ON field-list or #quot;field#quot;"] --> letChoice{Continue}
    onChoice --> letChoice
    letChoice --> let["LET expr AS variable, ..."] --> matchedChoice{Continue}
    letChoice --> matchedChoice
    matchedChoice --> matched["WHEN MATCHED"] --> action["REPLACE / KEEP EXISTING / MERGE / FAIL / PIPELINE { stages }"] --> unmatchedChoice{Continue}
    matchedChoice --> unmatchedChoice
    unmatchedChoice --> unmatched["WHEN NOT MATCHED INSERT / DISCARD / FAIL"] --> finish([End])
    unmatchedChoice --> finish
```

## Overview

MERGE writes results into a target collection by matching output documents
against target keys. It maps to `$merge` and supports insert, merge, replacement,
retention, failure, or restricted update-pipeline behavior.

MERGE is a write operation, not a join or preview. Correctness depends on target
unique indexes, shard keys, immutable fields, and the chosen conflict policy.
It is not a general all-or-nothing transaction wrapper.

## Syntax and MongoDB mapping

The target maps to `into`; ON maps to `on`; LET maps to `let`;
WHEN MATCHED and WHEN NOT MATCHED map to `whenMatched`/`whenNotMatched`.
`KEEP EXISTING` maps to `"keepExisting"`. Omitted policies stay omitted.

`ON Desk, COB` emits an array; `ON "_id"` emits a string. LET variables can be
referenced by `$$name`. In a matched update pipeline, ordinary fields refer to
the existing target document; MongoDB's default `$$new` refers to the incoming
result when available. Defining an explicit `let` changes variable availability,
so declare the incoming values you need.

Matched pipelines permit only the MongoDB update-stage subset: ADD, SET,
PROJECT, UNSET, and root replacement. MERGE must be terminal and top-level.
Use DO to preserve imported scalar/target variants outside the dedicated syntax.

## Usage examples

### Merge or insert

| AFH | MongoDB JSON |
|---|---|
| `MERGE INTO "dailyTotals" ON Desk, COB WHEN MATCHED MERGE WHEN NOT MATCHED INSERT` | `{"$merge":{"into":"dailyTotals","on":["Desk","COB"],"whenMatched":"merge","whenNotMatched":"insert"}}` |
| `MERGE INTO DATABASE "risk" COLLECTION "dailyTotals" ON "_id" WHEN MATCHED KEEP EXISTING WHEN NOT MATCHED FAIL` | `{"$merge":{"into":{"db":"risk","coll":"dailyTotals"},"on":"_id","whenMatched":"keepExisting","whenNotMatched":"fail"}}` |

### Matched update pipeline

| AFH | MongoDB JSON |
|---|---|
| `MERGE INTO "dailyTotals" ON "_id" LET amount AS newAmount WHEN MATCHED PIPELINE { SET $$newAmount AS total } WHEN NOT MATCHED DISCARD` | `{"$merge":{"into":"dailyTotals","on":"_id","let":{"newAmount":"$amount"},"whenMatched":[{"$set":{"total":"$$newAmount"}}],"whenNotMatched":"discard"}}` |

> **Write warning:** the current preview rejects MERGE, including one embedded
> in DO. Syntax conversion does not execute or authorize writes.

[Contents](afh-contents.md) | [OUT](afh-out.md) | [SET](afh-set.md) | [Execution](afh-execution.md)
