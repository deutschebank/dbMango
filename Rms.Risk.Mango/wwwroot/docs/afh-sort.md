# SORT: order documents

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> sort["SORT BY"] --> field["field"] --> direction{Direction}
    direction --> asc["ASC"] --> next{Continue}
    direction --> desc["DESC"] --> next
    direction --> next
    next --> comma[","] --> field
    next --> finish([End])
```

## Overview

SORT orders the current stream without changing its documents. It maps to
`$sort`. Field order in the sort specification matters: the first field is the
primary key and later fields break ties.

For stable pagination or reproducible top-N results, include a unique tie-breaker
such as `_id`. A prior GROUP, WINDOW, or UNION should not be assumed to provide
the final order.

## Syntax and MongoDB mapping

`SORT BY field [ASC|DESC], ...` emits `1` for ascending and `-1` for descending.
Omitted direction is ascending. Use a `$`-prefixed path for nested fields.

The dedicated syntax describes numeric directions. Use DO for `$meta` sort
specifications or other shapes that the shorthand cannot faithfully represent.
`COUNT BY expr` groups/counts values and therefore belongs to COUNT, not SORT.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `SORT BY amount DESC, _id ASC` | `{"$sort":{"amount":-1,"_id":1}}` |
| `SORT BY $_id.Desk, Order` | `{"$sort":{"_id.Desk":1,"Order":1}}` |
| `DO {"$sort":{"score":{"$meta":"textScore"}}}` | `{"$sort":{"score":{"$meta":"textScore"}}}` |

[Contents](afh-contents.md) | [LIMIT](afh-limit.md) | [SKIP](afh-skip.md) | [COUNT](afh-count.md)
