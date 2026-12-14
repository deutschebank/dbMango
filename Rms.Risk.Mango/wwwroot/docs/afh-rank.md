# RANK: combine ranked retrieval pipelines

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> rank["RANK FUSION"] --> options["json-object"] --> finish([End])
```

## Overview

RANK FUSION combines rankings produced by multiple retrieval pipelines. It maps
to `$rankFusion`. Rank fusion is neither UNION concatenation nor an arbitrary
GROUP-based deduplication: the relative position of a result contributes to
its combined ranking.

Availability and eligible input stages are version-dependent. Use MongoDB's
versioned stage reference for exact ranking rules, weights, and score details.

## Syntax and MongoDB mapping

`RANK FUSION {...}` preserves MongoDB's object. `input.pipelines` contains named
pipeline arrays written in MongoDB JSON, not AFH PIPELINE blocks. Combination
weights and detail options stay in that payload.

Local validation visits the named pipelines for general safeguards, but does
not implement all rank-fusion eligibility rules. These are not facet branches
and should not be validated merely by applying FACET's restrictions.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `RANK FUSION {"input":{"pipelines":{"quality":[{"$sort":{"quality":-1}},{"$limit":20}],"recent":[{"$sort":{"updatedAt":-1}},{"$limit":20}]}},"combination":{"weights":{"quality":0.7,"recent":0.3}}}` | `{"$rankFusion":{"input":{"pipelines":{"quality":[{"$sort":{"quality":-1}},{"$limit":20}],"recent":[{"$sort":{"updatedAt":-1}},{"$limit":20}]}},"combination":{"weights":{"quality":0.7,"recent":0.3}}}}` |

This example demonstrates payload mapping. Confirm that these input pipelines
and options are eligible on the intended MongoDB version before execution.

[Contents](afh-contents.md) | [SEARCH](afh-search.md) | [VECTOR](afh-vector.md) | [SCORE](afh-score.md)
