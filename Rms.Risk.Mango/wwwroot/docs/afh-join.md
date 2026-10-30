# JOIN: attach foreign documents

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> join["JOIN"] --> sourceChoice{Source}
    sourceChoice --> collection["#quot;collection#quot;"] --> as["AS name"]
    sourceChoice --> as
    as --> on["ON local-field == foreign-field"] --> letChoice{Continue}
    as --> letChoice
    letChoice --> let["LET expr AS variable, ..."] --> pipelineChoice{Continue}
    letChoice --> pipelineChoice
    pipelineChoice --> pipeline["PIPELINE { stages }"] --> finish([End])
    pipelineChoice --> finish
```

## Overview

JOIN maps to `$lookup`, attaching an array of matching foreign documents to
each input document. It does not flatten that array or remove unmatched input
documents by itself. Use UNWIND afterward when one joined document per row is
desired.

The simple form compares a local field with a foreign field. Pipeline forms
support filtering and correlated lookups. The diagram shows optional grammar
clauses; MongoDB still requires a valid combination of source, keys, and pipeline.

## Syntax and MongoDB mapping

- `JOIN "collection" AS name ON local == foreign` maps to `from`, `as`,
  `localField`, and `foreignField`. Both sides of ON are field **names**;
  the right side is relative to the foreign document.
- `LET expr AS variable` maps to `let`; the nested pipeline refers to
  `"$$variable"` in raw JSON or `$$variable` in AFH expressions.
- `PIPELINE { ... }` maps to `pipeline`, including an explicitly empty array.
- A pipeline-only join has no invented ON condition. Omit the collection only
  for supported collectionless lookups, typically beginning with DOCUMENTS.

The grammar can express multiple ON equivalences, but the MongoDB simple lookup
shape has a single local/foreign pair. Use an explicit `$expr` pipeline for
multi-key relationships rather than assuming a relational AND join.

## Usage examples

### Equality and pipeline-only joins

| AFH | MongoDB JSON |
|---|---|
| `JOIN "PnL-Market" AS Market ON $_id.CurveKey == _id` | `{"$lookup":{"from":"PnL-Market","as":"Market","localField":"_id.CurveKey","foreignField":"_id"}}` |
| `JOIN "prices" AS prices PIPELINE { LIMIT 1 }` | `{"$lookup":{"from":"prices","as":"prices","pipeline":[{"$limit":1}]}}` |
| `JOIN AS constants PIPELINE { DOCUMENTS [{"currency":"USD"}] }` | `{"$lookup":{"as":"constants","pipeline":[{"$documents":[{"currency":"USD"}]}]}}` |

### Correlated lookup

| AFH | MongoDB JSON |
|---|---|
| `JOIN "prices" AS prices LET instrument AS wanted PIPELINE { DO {"$match":{"$expr":{"$eq":["$instrument","$$wanted"]}}} }` | `{"$lookup":{"from":"prices","as":"prices","let":{"wanted":"$instrument"},"pipeline":[{"$match":{"$expr":{"$eq":["$instrument","$$wanted"]}}}]}}` |

> **Scope:** nested pipelines cannot contain OUT or MERGE. Supported foreign
> collections, sharding, transactions, and nested search depend on MongoDB.

[Contents](afh-contents.md) | [UNWIND](afh-unwind.md) | [UNION](afh-union.md) | [Execution](afh-execution.md)
