# DENSIFY: generate missing sequence values

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> densify["DENSIFY field"] --> partitionChoice{Continue}
    partitionChoice --> partition["PARTITION BY field-list"] --> step["STEP positive number"]
    partitionChoice --> step
    step --> unit["UNIT #quot;unit#quot;"] --> bounds["BOUNDS"]
    step --> bounds
    bounds --> full["FULL"] --> finish([End])
    bounds --> perPartition["PARTITION"] --> finish
    bounds --> explicit["[lower, upper]"] --> finish
```

## Overview

DENSIFY adds documents for missing values in a numeric or date sequence. It maps
to `$densify`. Partition fields keep independent sequences separate, such as a
sequence for each desk or instrument.

Generated documents do not automatically contain interpolated business values.
Follow with FILL to supply those values, and SORT when downstream calculations
need explicit order.

## Syntax and MongoDB mapping

`DENSIFY field [PARTITION BY fields] STEP number [UNIT "unit"] BOUNDS bounds`
maps to `field`, `partitionByFields`, and a `range` object containing `step`,
optional `unit`, and `bounds`.

FULL and PARTITION emit `"full"` and `"partition"`. Explicit bounds are a
two-element array; the upper bound is exclusive under MongoDB's range semantics.
The step must be positive. Date steps use a valid unit and server-compatible
integer step. MongoDB validates field types, partitions, bounds, and version
differences; AFH does not infer a field's BSON type from its name.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `DENSIFY COB PARTITION BY Desk STEP 1 UNIT "day" BOUNDS FULL` | `{"$densify":{"field":"COB","partitionByFields":["Desk"],"range":{"step":1,"unit":"day","bounds":"full"}}}` |
| `DENSIFY value STEP 0.5 BOUNDS [0, 10]` | `{"$densify":{"field":"value","range":{"step":0.5,"bounds":[0,10]}}}` |
| `DENSIFY tick PARTITION BY symbol STEP 1 BOUNDS PARTITION` | `{"$densify":{"field":"tick","partitionByFields":["symbol"],"range":{"step":1,"bounds":"partition"}}}` |

[Contents](afh-contents.md) | [FILL](afh-fill.md) | [WINDOW](afh-window.md)
