# UNION: append another stream

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> union["UNION WITH"]
    union --> collection["#quot;collection#quot;"] --> pipeline["PIPELINE { stages }"] --> finish([End])
    collection --> finish
    union --> collectionless["PIPELINE { DOCUMENTS ... stages }"] --> finish
```

## Overview

UNION appends another aggregation result stream to the current stream. It maps
to `$unionWith`. It does not join corresponding records and does not remove
duplicates.

The foreign pipeline transforms its own input independently. Output order is
not guaranteed; sort after the union if a final order is required. Add a GROUP
stage if explicit deduplication is part of the task.

## Syntax and MongoDB mapping

`UNION WITH "collection"` emits the string shorthand.
Adding `PIPELINE { ... }` emits an object with `coll` and `pipeline`; an empty
pipeline is retained as `[]`. A collectionless pipeline emits only `pipeline`.
At least a collection or pipeline is required.

Nested writes are not allowed. Transaction, sharding, collectionless-source,
and search restrictions depend on the target server version.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `UNION WITH "archive"` | `{"$unionWith":"archive"}` |
| `UNION WITH "archive" PIPELINE { WHERE active == true }` | `{"$unionWith":{"coll":"archive","pipeline":[{"$match":{"active":{"$eq":true}}}]}}` |
| `UNION WITH "archive" PIPELINE {}` | `{"$unionWith":{"coll":"archive","pipeline":[]}}` |
| `UNION WITH PIPELINE { DOCUMENTS [{"Desk":"Manual"}] }` | `{"$unionWith":{"pipeline":[{"$documents":[{"Desk":"Manual"}]}]}}` |

[Contents](afh-contents.md) | [JOIN](afh-join.md) | [GROUP](afh-group.md) | [DOCUMENTS](afh-documents.md)
