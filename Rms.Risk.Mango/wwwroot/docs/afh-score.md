# SCORE: assign or combine score metadata

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> score["SCORE"] --> options["json-object"] --> finish([End])
    score --> fusion["FUSION"] --> options
```

## Overview

SCORE emits `$score`, attaching scoring metadata from an expression.
SCORE FUSION emits `$scoreFusion`, combining scores from named retrieval
pipelines. These forms share a keyword but preserve distinct MongoDB stages.

Score metadata is not an ordinary document field called `score`. Score fusion
also differs from rank fusion: numeric scores and their normalization matter,
not just each result's position.

## Syntax and MongoDB mapping

Both forms accept a raw JSON object. AFH preserves keys such as `score`,
`normalization`, `weight`, `scoreDetails`, `input.pipelines`, and `combination`
when supplied. Nested pipelines remain MongoDB arrays.

These are newer, version-sensitive interfaces: `$score` is documented for
MongoDB 8.2, and `$scoreFusion` for 8.3 and later. Check the target deployment's
reference for availability, normalization, expression, and input restrictions.
Successful AFH conversion is not a feature-capability check.

## Usage examples

### Assign a score

| AFH | MongoDB JSON |
|---|---|
| `SCORE {"score":"$quality","normalization":"sigmoid"}` | `{"$score":{"score":"$quality","normalization":"sigmoid"}}` |

### Fuse scores

| AFH | MongoDB JSON |
|---|---|
| `SCORE FUSION {"input":{"pipelines":{"quality":[{"$score":{"score":"$quality"}}],"freshness":[{"$score":{"score":"$freshness"}}]},"normalization":"sigmoid"},"combination":{"method":"avg"}}` | `{"$scoreFusion":{"input":{"pipelines":{"quality":[{"$score":{"score":"$quality"}}],"freshness":[{"$score":{"score":"$freshness"}}]},"normalization":"sigmoid"},"combination":{"method":"avg"}}}` |

The fusion example illustrates JSON preservation; server eligibility and score
configuration must be checked against the installed version.

[Contents](afh-contents.md) | [RANK](afh-rank.md) | [SEARCH](afh-search.md) | [Execution](afh-execution.md)
