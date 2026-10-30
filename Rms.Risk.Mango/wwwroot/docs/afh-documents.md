# DOCUMENTS: introduce literal input

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> documents["DOCUMENTS"]
    documents --> array["json-array"] --> finish([End])
    documents --> expr["document-array expression"] --> finish
```

## Overview

DOCUMENTS supplies input documents without reading a source collection. It maps
to `$documents`. It is useful for examples, small lookup tables, or supported
collectionless nested pipelines.

The source array is data, not a set of AFH assignments. Preserve JSON value
types and use MongoDB expression semantics deliberately if supplying an
expression instead of a literal array.

## Syntax and MongoDB mapping

`DOCUMENTS <json-array-or-expression>` emits the value as the `$documents` body.
There is no OPTIONS suffix. The result must be a document array acceptable to
MongoDB.

At top level, use a database/document source and place DOCUMENTS first.
`FROM DOCUMENTS [...]` already emits the initial stage; do not repeat it.
Collectionless JOIN/UNION forms can begin nested pipelines with DOCUMENTS where
the server supports them.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `DOCUMENTS [{"Desk":"FX","amount":10}]` | `{"$documents":[{"Desk":"FX","amount":10}]}` |
| `FROM DOCUMENTS [{"x":1}] PIPELINE { SET x + 1 AS next }` | `[{"$documents":[{"x":1}]},{"$set":{"next":{"$add":["$x",1]}}}]` |
| `FROM DATABASE "risk" PIPELINE { DOCUMENTS [] }` | `[{"$documents":[]}]` |

> **Execution:** document-source syntax and command generation are implemented;
> the existing collection-only preview does not execute this source.

[Contents](afh-contents.md) | [FROM](afh-from.md) | [JOIN](afh-join.md) | [UNION](afh-union.md)
