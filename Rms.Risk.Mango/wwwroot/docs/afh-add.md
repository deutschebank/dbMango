# ADD: add or overwrite fields

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> add["ADD"] --> assignment["field or expr AS name"] --> finish([End])
    assignment --> comma[","] --> assignment
```

## Overview

ADD preserves the input document and adds or replaces named fields. It emits
`$addFields`. Dotted output names can update nested paths; overwriting `_id`
or another existing field changes that field rather than creating a second copy.

All expressions read the input to this stage. An assignment cannot read a field
that another assignment in the same ADD has just created; use a second stage
when the computation depends on it.

## Syntax and MongoDB mapping

`ADD <expr> AS <name>, ...` creates a body of output names and expressions.
A bare field assigns that field to itself. For literal numeric values, prefer
the newer [SET form](afh-set.md); imported legacy ADD values still have some
projection-related representation limitations.

`ADD` and `SET` are semantic aliases on MongoDB but preserve `$addFields` and
`$set`, respectively. Prefer PROJECT if the goal is to remove other fields.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `ADD price * quantity AS notional` | `{"$addFields":{"notional":{"$multiply":["$price","$quantity"]}}}` |
| `ADD $Market.Opening AS "_id.OpeningCurve"` | `{"$addFields":{"_id.OpeningCurve":"$Market.Opening"}}` |
| `ADD ifNull(amount, 0.0) AS safeAmount` | `{"$addFields":{"safeAmount":{"$ifNull":["$amount",0.0]}}}` |

[Contents](afh-contents.md) | [SET](afh-set.md) | [PROJECT](afh-project.md)
