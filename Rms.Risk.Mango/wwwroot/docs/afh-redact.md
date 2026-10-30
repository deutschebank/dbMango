# REDACT: recursively prune documents

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> redact["REDACT USING"] --> expr["expression"] --> finish([End])
```

## Overview

REDACT evaluates an expression as MongoDB walks the document structure. The
expression decides whether to keep, prune, or descend into a subtree. It maps
to `$redact`, not to a simple row-level `$match`.

Its results depend on both the expression and the nested document shape.
Fields available at one level may be missing at another, so recursive conditions
need explicit missing/null handling where relevant.

## Syntax and MongoDB mapping

`REDACT USING expr` emits the expression as the `$redact` body. The result must
be one of MongoDB's control variables: `$$KEEP` retains the current subtree
without further descent, `$$PRUNE` removes it, and `$$DESCEND` continues into
nested content.

These are system variables, not literal words or ordinary fields. Use `JSON`
if the redaction expression needs an exact operator-object shape.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `REDACT USING $$DESCEND` | `{"$redact":"$$DESCEND"}` |
| `REDACT USING cond(allowed, $$DESCEND, $$PRUNE)` | `{"$redact":{"$cond":["$allowed","$$DESCEND","$$PRUNE"]}}` |

> **Safety:** parsing a redaction rule does not prove it implements an
> authorization policy. Test actual nested input shapes before relying on it
> to remove protected data.

[Contents](afh-contents.md) | [WHERE](afh-where.md) | [Expression syntax](afh-syntax.md)
