# CHANGE: open a change stream

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> change["CHANGE STREAM"] --> options["json-object"] --> finish([End])
```

## Overview

CHANGE STREAM opens a resumable stream of change events. It emits
`$changeStream`. Events are not the same as a finite snapshot of current
collection documents; full-document policies control when additional document
content is returned.

Consumption needs a long-lived cursor, cancellation, backpressure, and resume
handling. An ordinary finite table preview is not a suitable stream executor.
Deployment and privilege requirements depend on the stream's scope.

## Syntax and MongoDB mapping

`CHANGE STREAM <json-object>` preserves the MongoDB option body, including
`fullDocument`, resume tokens, and extended-JSON timestamp values. It must be
first and cannot be nested under local execution validation.

`resumeAfter`, `startAfter`, and `startAtOperationTime` are mutually exclusive.
AFH preserves token documents; it does not invent a scalar token format or
manage token persistence.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `CHANGE STREAM {}` | `{"$changeStream":{}}` |
| `CHANGE STREAM {"fullDocument":"updateLookup"}` | `{"$changeStream":{"fullDocument":"updateLookup"}}` |
| `FROM "trades" PIPELINE { CHANGE STREAM {} WHERE operationType == "insert" }` | `[{"$changeStream":{}},{"$match":{"operationType":"insert"}}]` |

> **Execution:** the current preview rejects change streams. Parsing and
> exporting the pipeline do not establish or consume a streaming cursor.

[Contents](afh-contents.md) | [SPLIT](afh-split.md) | [Execution](afh-execution.md)
