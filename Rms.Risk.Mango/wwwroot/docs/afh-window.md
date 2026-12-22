# WINDOW: partitioned analytical calculations

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> window["WINDOW"] --> partitionChoice{Continue}
    partitionChoice --> partition["PARTITION BY expression"] --> sortChoice{Continue}
    partitionChoice --> sortChoice
    sortChoice --> sort["SORT BY field-list"] --> output["OUTPUT {"]
    sortChoice --> output
    output --> assignment["window-expression AS name"] --> frameChoice{Continue}
    frameChoice --> over["OVER"] --> frame{Frame}
    frame --> documents["DOCUMENTS [bound, bound]"] --> next{Continue}
    frame --> range["RANGE [bound, bound]"] --> unit["UNIT #quot;unit#quot;"] --> next
    range --> next
    frameChoice --> next
    next --> comma[","] --> assignment
    next --> close["}"] --> finish([End])
```

## Overview

WINDOW computes values over partitions and ordered frames while retaining
individual documents. It maps to `$setWindowFields`. Unlike GROUP, it can add a
running total or moving average without collapsing rows into one summary.

The window's internal order defines calculations, not a guaranteed final result
order. Use a separate SORT after WINDOW if a consumer requires ordered output.
Server support and operator-specific requirements still apply.

## Syntax and MongoDB mapping

`WINDOW [PARTITION BY expr] [SORT BY sort-list] OUTPUT { assignments }`
maps to `partitionBy`, `sortBy`, and `output`. Each assignment is an operator
expression, `AS name`, and optionally `OVER frame`.

- `DOCUMENTS [lower, upper]` uses document offsets and maps to `window.documents`.
- `RANGE [lower, upper] [UNIT "unit"]` maps to `window.range` and optional
  `window.unit`. Units apply to date-range frames, not DOCUMENTS frames.
- Bounds are numeric offsets, CURRENT (`"current"`), or UNBOUNDED
  (`"unbounded"`). DOCUMENTS numeric bounds must be integers.
- Omitted frames stay omitted. Operators such as ranking and shifting have
  their own constraints and may prohibit explicit frames.

The local validator checks basic frame shape. MongoDB checks bound order,
sort requirements, date/numeric compatibility, and eligible window operators.

## Usage examples

### Running total and moving average

| AFH | MongoDB JSON |
|---|---|
| `WINDOW PARTITION BY Desk SORT BY COB ASC OUTPUT { sum(amount) AS runningTotal OVER DOCUMENTS [UNBOUNDED, CURRENT], avg(amount) AS recentAverage OVER RANGE [-7, CURRENT] UNIT "day" }` | `{"$setWindowFields":{"partitionBy":"$Desk","sortBy":{"COB":1},"output":{"runningTotal":{"$sum":"$amount","window":{"documents":["unbounded","current"]}},"recentAverage":{"$avg":"$amount","window":{"range":[-7,"current"],"unit":"day"}}}}}` |

### Operator without an explicit frame

| AFH | MongoDB JSON |
|---|---|
| `WINDOW SORT BY amount DESC OUTPUT { JSON {"$rank":{}} AS position }` | `{"$setWindowFields":{"sortBy":{"amount":-1},"output":{"position":{"$rank":{}}}}}` |

[Contents](afh-contents.md) | [DENSIFY](afh-densify.md) | [FILL](afh-fill.md) | [Worked example](afh-examples.md#fill-a-sequence-and-calculate-a-running-total)
