# SAMPLE: select a random subset

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> sample["SAMPLE"] --> size["nonnegative integer"] --> finish([End])
```

## Overview

SAMPLE asks MongoDB for a random sample from the current stream. It emits
`$sample`, not a sorted LIMIT. Random selection does not imply deterministic
membership or output order.

Performance depends on the stage's position, requested size, collection, and
server execution strategy. Do not treat repeated samples as stable pages.

## Syntax and MongoDB mapping

`SAMPLE <integer>` maps to `{ "$sample": { "size": <integer> } }`.
The parser accepts a nonnegative int64 and rejects fractions and negative
values. MongoDB remains responsible for its supported size/range semantics.
OPTIONS must not replace the explicit `size` property.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `SAMPLE 25` | `{"$sample":{"size":25}}` |
| `FROM "trades" PIPELINE { WHERE active == true SAMPLE 5 }` | `[{"$match":{"active":{"$eq":true}}},{"$sample":{"size":5}}]` |

[Contents](afh-contents.md) | [LIMIT](afh-limit.md) | [WHERE](afh-where.md)
