# COUNT: count documents or value frequencies

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> count["COUNT"]
    count --> as["AS name"] --> finish([End])
    count --> by["BY expression"] --> finish
```

## Overview

COUNT has two deliberately distinct forms. `COUNT AS` counts the current stream
and emits a document with the chosen output field. For empty input, MongoDB's
`$count` emits no count document rather than a document containing zero.

`COUNT BY` groups by an expression and returns frequency documents ordered by
descending count. It emits `$sortByCount`. It is not a SORT variant: it changes
the number and shape of documents, producing `_id` and `count`.

## Syntax and MongoDB mapping

- `COUNT AS name` maps to `{ "$count": "name" }`. The name must be nonempty,
  must not start with `$`, and must not contain a dot.
- `COUNT BY expr` maps to `{ "$sortByCount": <expr> }`. It remains one stage,
  not an AFH expansion into GROUP and SORT.
- Ties in value frequencies do not imply a deterministic secondary order.

## Usage examples

### Total document count

| AFH | MongoDB JSON |
|---|---|
| `COUNT AS total` | `{"$count":"total"}` |
| `COUNT AS "Trade count"` | `{"$count":"Trade count"}` |

### Frequencies by expression

| AFH | MongoDB JSON |
|---|---|
| `COUNT BY Desk` | `{"$sortByCount":"$Desk"}` |
| `COUNT BY concat(Desk, "-", Book)` | `{"$sortByCount":{"$concat":["$Desk","-","$Book"]}}` |

[Contents](afh-contents.md) | [GROUP](afh-group.md) | [SORT](afh-sort.md)
