# FILL: supply missing or null values

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> fill["FILL"] --> partitionChoice{Partition}
    partitionChoice --> expr["PARTITION BY expression"] --> sortChoice{Continue}
    partitionChoice --> fields["PARTITION FIELDS field-list"] --> sortChoice
    partitionChoice --> sortChoice
    sortChoice --> sort["SORT BY field-list"] --> output["OUTPUT {"]
    sortChoice --> output
    output --> assignment{Assignment}
    assignment --> value["VALUE expression AS field"] --> next{Continue}
    assignment --> method["METHOD LINEAR or LOCF AS field"] --> next
    next --> comma[","] --> assignment
    next --> close["}"] --> finish([End])
```

## Overview

FILL supplies values for missing or null fields in existing documents. It maps
to `$fill`. It does not create missing sequence documents; DENSIFY performs
that separate task.

A value expression supplies a replacement directly. LINEAR interpolates from
surrounding values; LOCF carries the last observed value forward. Their behavior
depends on ordering and available non-null values.

## Syntax and MongoDB mapping

`FILL [PARTITION BY expr | PARTITION FIELDS fields] [SORT BY sort-list]
OUTPUT { assignments }` maps to `partitionBy` or `partitionByFields`,
optional `sortBy`, and `output`. The two partition forms are mutually exclusive.

`VALUE expr AS field` emits `{ "value": <expr> }`. `METHOD LINEAR AS field`
emits `{ "method": "linear" }`; LOCF emits `"locf"`. MongoDB validates method
requirements, duplicate sort values, numeric types, and necessary ordering.
Choose an explicit order for directional fills.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `FILL PARTITION FIELDS Desk SORT BY COB ASC OUTPUT { METHOD LINEAR AS price, VALUE 0 AS volume }` | `{"$fill":{"partitionByFields":["Desk"],"sortBy":{"COB":1},"output":{"price":{"method":"linear"},"volume":{"value":0}}}}` |
| `FILL PARTITION BY Desk SORT BY COB ASC OUTPUT { METHOD LOCF AS price }` | `{"$fill":{"partitionBy":"$Desk","sortBy":{"COB":1},"output":{"price":{"method":"locf"}}}}` |
| `FILL OUTPUT { VALUE 0 AS amount }` | `{"$fill":{"output":{"amount":{"value":0}}}}` |

[Contents](afh-contents.md) | [DENSIFY](afh-densify.md) | [WINDOW](afh-window.md)
