# SKIP: discard leading documents

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> skip["SKIP"] --> number["nonnegative int64"] --> finish([End])
```

## Overview

SKIP discards the first N documents from the current stream and passes through
the remainder. It maps to `$skip`. Together with SORT and LIMIT it provides
offset-based pagination.

An unspecified order makes page boundaries unreliable. Concurrent changes can
also move documents between pages; large offsets can be expensive. Consider
key-based filtering for deep pagination.

## Syntax and MongoDB mapping

`SKIP <nonnegative-integer>` emits a scalar integer. Zero is legal. Negative,
fractional, and overflowing values are rejected. The integer must fit int64;
OPTIONS cannot add object properties to it.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `SKIP 200` | `{"$skip":200}` |
| `FROM "trades" PIPELINE { SORT BY _id ASC SKIP 20 LIMIT 10 }` | `[{"$sort":{"_id":1}},{"$skip":20},{"$limit":10}]` |

[Contents](afh-contents.md) | [SORT](afh-sort.md) | [LIMIT](afh-limit.md)
