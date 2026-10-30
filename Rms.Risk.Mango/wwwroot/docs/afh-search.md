# SEARCH: retrieve search results or metadata

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> search["SEARCH"] --> options["json-object"] --> finish([End])
    search --> meta["META"] --> options
```

## Overview

SEARCH invokes MongoDB Search using its own index definitions, operators, and
scoring semantics. It maps to `$search`. SEARCH META emits `$searchMeta` and
returns search metadata rather than ordinary matching collection documents.

The payload is intentionally MongoDB JSON, not a new AFH query language. This
preserves compound search trees, highlighting, counts, pagination tokens, and
version-specific options without rewriting scores.

## Syntax and MongoDB mapping

`SEARCH {...}` and `SEARCH META {...}` emit the same JSON object beneath their
respective MongoDB discriminator. JSON field paths such as `"description"`
are search-operator parameters; AFH does not prefix them with `$`.

Both stages must be first in eligible pipelines. Nested eligibility, index
availability, and deployment support are server-specific. AFH neither creates
the search index nor checks its mapping. Metadata expressions such as
`$meta`/`$$SEARCH_META` retain MongoDB semantics.

## Usage examples

### Matching documents

| AFH | MongoDB JSON |
|---|---|
| `SEARCH {"index":"trades","text":{"path":"description","query":"swap"}}` | `{"$search":{"index":"trades","text":{"path":"description","query":"swap"}}}` |

### Counts and metadata

| AFH | MongoDB JSON |
|---|---|
| `SEARCH META {"count":{"type":"total"},"text":{"path":"description","query":"swap"}}` | `{"$searchMeta":{"count":{"type":"total"},"text":{"path":"description","query":"swap"}}}` |

[Contents](afh-contents.md) | [VECTOR](afh-vector.md) | [RANK](afh-rank.md) | [SCORE](afh-score.md)
