# VECTOR: nearest-neighbor retrieval

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> vector["VECTOR SEARCH"] --> options["json-object"] --> finish([End])
```

## Overview

VECTOR SEARCH retrieves documents by similarity to a query vector. It maps to
`$vectorSearch` and relies on an appropriate vector-search index. It does not
compute embeddings or choose an embedding model.

Approximate and exact retrieval, candidate selection, filtering, and score
interpretation depend on the index and server. An ordinary scalar-field index
is not a substitute for the required vector index.

## Syntax and MongoDB mapping

`VECTOR SEARCH <json-object>` preserves the body unchanged. Common keys include
`index`, `path`, `queryVector`, `numCandidates`, `limit`, and supported filters
or exact-search options.

The stage is first-position under local validation. Eligible nested contexts
and other restrictions vary by version. Vector dimensions must match the index;
the example's three components are illustrative, not a universal model shape.
Use an appropriate `$meta` expression to project the similarity score.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `VECTOR SEARCH {"index":"embeddings","path":"embedding","queryVector":[0.1,0.2,0.3],"numCandidates":100,"limit":10}` | `{"$vectorSearch":{"index":"embeddings","path":"embedding","queryVector":[0.1,0.2,0.3],"numCandidates":100,"limit":10}}` |
| `PROJECT title, JSON {"$meta":"vectorSearchScore"} AS score` | `{"$project":{"title":1,"score":{"$meta":"vectorSearchScore"}}}` |

> **Payload care:** vectors and search text can encode sensitive information.
> Do not treat raw search bodies as harmless diagnostic logs.

[Contents](afh-contents.md) | [SEARCH](afh-search.md) | [RANK](afh-rank.md) | [Execution](afh-execution.md)
