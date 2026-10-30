# LIMIT: keep leading documents

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> limit["LIMIT"] --> number["positive int64"] --> finish([End])
```

## Overview

LIMIT keeps at most the specified number of documents from the current stream.
It maps to `$limit`. It neither sorts nor groups documents.

Use SORT before LIMIT when "first" must mean something deterministic, such as
the largest amounts or the newest records. LIMIT before GROUP changes the data
being summarized; LIMIT after GROUP limits the number of summary rows.

## Syntax and MongoDB mapping

`LIMIT <positive-integer>` emits a numeric scalar body. The value must fit in
a signed 64-bit integer and be greater than zero. Fractions, zero, negatives,
and overflow are rejected. Object OPTIONS cannot extend this scalar body.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `LIMIT 100` | `{"$limit":100}` |
| `FROM "trades" PIPELINE { SORT BY amount DESC, _id ASC LIMIT 10 }` | `[{"$sort":{"amount":-1,"_id":1}},{"$limit":10}]` |

[Contents](afh-contents.md) | [SORT](afh-sort.md) | [SKIP](afh-skip.md)
