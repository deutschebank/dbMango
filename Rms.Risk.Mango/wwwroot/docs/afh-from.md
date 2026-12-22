# FROM: declare the source

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> from["FROM"]
    from --> collection["#quot;collection#quot;"] --> pipeline["PIPELINE { stages }"] --> finish([End])
    from --> database["DATABASE #quot;database#quot;"] --> pipeline
    from --> documents["DOCUMENTS json-array or expression"] --> pipeline
```

## Overview

FROM selects the input context for a complete AFH script. Collection input is
the ordinary query case. Database-level input supports administrative and
collectionless pipelines without inventing a collection name.

`FROM DOCUMENTS` is a convenience form for a database-level pipeline whose
first stage is `$documents`. It emits that stage exactly once. FROM is a script
declaration, not an additional MongoDB stage.

## Syntax and MongoDB mapping

- `FROM "collection" PIPELINE { ... }`: aggregate against that collection.
- `FROM DATABASE "database" PIPELINE { ... }`: database aggregation with
  `aggregate: 1`; the database name is source context, not a pipeline property.
- `FROM DOCUMENTS <json-array-or-expression> PIPELINE { ... }`: prepend
  `$documents` and generate database-level aggregation.
- An empty `PIPELINE {}` is legal. Nested pipelines also use this wrapper,
  but do not introduce a second FROM.

## Usage examples

These are complete scripts; the JSON column contains the pipeline array.

| AFH | MongoDB JSON |
|---|---|
| `FROM "trades" PIPELINE { LIMIT 5 }` | `[{"$limit":5}]` |
| `FROM DATABASE "admin" PIPELINE { INSPECT OPERATIONS {} }` | `[{"$currentOp":{}}]` |
| `FROM DOCUMENTS [{"x":1},{"x":2}] PIPELINE { LIMIT 1 }` | `[{"$documents":[{"x":1},{"x":2}]},{"$limit":1}]` |
| `FROM DATABASE "risk" PIPELINE { DOCUMENTS [] }` | `[{"$documents":[]}]` |

> **Execution:** the existing preview rejects database/document sources.
> [Command generation](afh-api.md) preserves their context; it does not switch
> credentials or implement a database cursor executor.

[Contents](afh-contents.md) | [Syntax](afh-syntax.md) | [DOCUMENTS](afh-documents.md)
