# UNSET: remove fields

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> unset["UNSET"]
    unset --> field["field"] --> finish([End])
    field --> comma[","] --> field
    unset --> scalar["#quot;field#quot;"] --> finish
```

## Overview

UNSET removes one or more fields and leaves the rest of the document intact.
It maps to `$unset`, not to an equivalent `$project` exclusion. Dotted paths
identify nested fields.

MongoDB accepts either a string body or an array of names. AFH distinguishes
these spellings so a JSON import can retain the original shape.

## Syntax and MongoDB mapping

`UNSET field, ...` emits an array, even for one field. `UNSET "field"` emits
the scalar string form. The double-quoted form is a target field name, not an
expression string and not an AFH field reference.

There is no OPTIONS suffix. Use PROJECT when removal is part of a broader
projection; use SET with `$$REMOVE` for expression-driven removal.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `UNSET temporary, $debug.trace` | `{"$unset":["temporary","debug.trace"]}` |
| `UNSET temporary` | `{"$unset":["temporary"]}` |
| `UNSET "temporary"` | `{"$unset":"temporary"}` |
| `UNSET 'TA Internal'` | `{"$unset":["TA Internal"]}` |

[Contents](afh-contents.md) | [PROJECT](afh-project.md) | [SET](afh-set.md)
