# AFH book: contents

[Documentation home](index.md) | [Start reading](afh-overview.md)

## Reading path

1. [Overview and first pipeline](afh-overview.md)
2. [Language syntax and diagram legend](afh-syntax.md), then
   [expression syntax](afh-expressions.md)
3. [Sources and script structure: FROM](afh-from.md)
4. [Stage reference](#stage-reference)
5. [Worked pipelines](afh-examples.md)
6. [Execution, safety, and compatibility](afh-execution.md)
7. [Conversion API and testing](afh-api.md)

## Stage reference

Pages are organized by the **first AFH keyword**. Related forms share a page
and a single syntax diagram: `COUNT AS` and `COUNT BY` are both in COUNT;
`INSPECT SEARCH INDEXES` and `INSPECT CLUSTER CATALOG` are both in INSPECT.
MongoDB variants have their own mapping/example subsections within those pages.

### Select and shape documents

| AFH | MongoDB stage | Purpose |
|---|---|---|
| [WHERE](afh-where.md) | `$match` | Filter input documents |
| [PROJECT](afh-project.md) | `$project` | Select, exclude, or compute fields |
| [ADD](afh-add.md) | `$addFields` | Add or overwrite fields |
| [SET](afh-set.md) | `$set` | Add fields with the alternative stage name |
| [UNSET](afh-unset.md) | `$unset` | Remove named fields |
| [REPLACE](afh-replace.md) | `$replaceWith`, `$replaceRoot` | Replace the document |
| [UNWIND](afh-unwind.md) | `$unwind` | Expand an array into documents |
| [REDACT](afh-redact.md) | `$redact` | Recursively retain or prune subtrees |

### Aggregate and order

| AFH | MongoDB stage | Purpose |
|---|---|---|
| [GROUP](afh-group.md) | `$group` | Group and accumulate |
| [COUNT](afh-count.md) | `$count`, `$sortByCount` | Count documents or values |
| [SORT](afh-sort.md) | `$sort` | Order the current stream |
| [LIMIT](afh-limit.md) | `$limit` | Keep leading documents |
| [SKIP](afh-skip.md) | `$skip` | Discard leading documents |
| [SAMPLE](afh-sample.md) | `$sample` | Select a random sample |
| [BUCKET](afh-bucket.md) | `$bucket`, `$bucketAuto` | Build histograms |

### Combine and analyze

| AFH | MongoDB stage | Purpose |
|---|---|---|
| [JOIN](afh-join.md) | `$lookup` | Attach matching foreign documents |
| [UNION](afh-union.md) | `$unionWith` | Append another stream |
| [FACET](afh-facet.md) | `$facet` | Run parallel subpipelines |
| [GRAPH](afh-graph.md) | `$graphLookup` | Traverse relationships |
| [GEO](afh-geo.md) | `$geoNear` | Retrieve by geographic distance |
| [WINDOW](afh-window.md) | `$setWindowFields` | Compute partitioned analytics |
| [DENSIFY](afh-densify.md) | `$densify` | Generate missing sequence values |
| [FILL](afh-fill.md) | `$fill` | Fill missing or null values |
| [DOCUMENTS](afh-documents.md) | `$documents` | Introduce collectionless input |

### Search and scoring

| AFH | MongoDB stage | Purpose |
|---|---|---|
| [SEARCH](afh-search.md) | `$search`, `$searchMeta` | Search results or metadata |
| [VECTOR](afh-vector.md) | `$vectorSearch` | Vector nearest-neighbor retrieval |
| [RANK](afh-rank.md) | `$rankFusion` | Combine ranked retrieval pipelines |
| [SCORE](afh-score.md) | `$score`, `$scoreFusion` | Assign or combine score metadata |

### Writes, streams, diagnostics, and escape hatches

| AFH | MongoDB stage | Purpose |
|---|---|---|
| [OUT](afh-out.md) | `$out` | Replace an output collection |
| [MERGE](afh-merge.md) | `$merge` | Insert or update target documents |
| [CHANGE](afh-change.md) | `$changeStream` | Open a change stream |
| [SPLIT](afh-split.md) | `$changeStreamSplitLargeEvent` | Split oversized change events |
| [INSPECT](afh-inspect.md) | Twelve diagnostic stages | Inspect statistics and server state |
| [DO](afh-do.md) | Any complete stage object | Preserve raw MongoDB syntax |

The [FROM page](afh-from.md) describes source declarations, not a pipeline
operator. `OPTIONS` and `JSON` are shared syntax, not separate stages; see
[language syntax](afh-syntax.md).

## Conventions

- Stage pages start with a left-to-right Mermaid syntax diagram, then explain
  behavior, clause mappings, examples, and restrictions.
- Example tables compare a **stage fragment** with a **single stage object**,
  unless a complete `FROM ... PIPELINE { ... }` script is shown. Complete
  scripts compare with pipeline arrays.
- Raw JSON payloads keep MongoDB's dollar prefixes. Ordinary AFH field
  expressions do not require them.
- Read callouts carefully: conversion support and application execution support
  are different.
