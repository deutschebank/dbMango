# UNWIND: expand array elements

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> unwind["UNWIND"]
    unwind --> scalar["#quot;$field#quot;"] --> finish([End])
    unwind --> field["field"] --> indexChoice{Continue}
    indexChoice --> index["INDEX name"] --> preserveChoice{Continue}
    indexChoice --> preserveChoice
    preserveChoice --> preserve["PRESERVE EMPTY true or false"] --> finish
    preserveChoice --> finish
```

## Overview

UNWIND creates one output document per element of an array, replacing the array
field with that element. Other fields are repeated. This is often paired with
`objectToArray` to turn dynamic document keys into rows.

By default, empty arrays and missing/null values do not produce retained rows.
`PRESERVE EMPTY true` changes that behavior. MongoDB's handling of non-array
non-null values still applies.

## Syntax and MongoDB mapping

`UNWIND field [INDEX name] [PRESERVE EMPTY boolean]` emits an object with `path`,
optional `includeArrayIndex`, and optional `preserveNullAndEmptyArrays`.
Omitted preservation stays omitted, rather than becoming an explicit false.

`UNWIND "$field"` emits MongoDB's string-body shorthand. This spelling cannot
carry index/preserve clauses. The object and string forms are kept distinct
when importing JSON.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `UNWIND items` | `{"$unwind":{"path":"$items"}}` |
| `UNWIND "$items"` | `{"$unwind":"$items"}` |
| `UNWIND data INDEX Order PRESERVE EMPTY false` | `{"$unwind":{"path":"$data","includeArrayIndex":"Order","preserveNullAndEmptyArrays":false}}` |
| `UNWIND $trade.tags PRESERVE EMPTY true` | `{"$unwind":{"path":"$trade.tags","preserveNullAndEmptyArrays":true}}` |

[Contents](afh-contents.md) | [GROUP](afh-group.md) | [Dynamic-key example](afh-examples.md#dynamic-keys-to-trade-activity-totals)
