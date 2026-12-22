# SPLIT: fragment large change events

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> split["SPLIT LARGE EVENTS"] --> finish([End])
```

## Overview

SPLIT LARGE EVENTS asks MongoDB to split oversized change-stream events into
fragments. It emits `$changeStreamSplitLargeEvent` with an empty object body.
It is not a general document splitter for ordinary aggregation output.

Consumers must understand fragment metadata and resume semantics. AFH does not
reassemble fragments, hide their boundaries, or manage delivery state.

## Syntax and MongoDB mapping

`SPLIT LARGE EVENTS` has no payload clause and maps exactly to
`{ "$changeStreamSplitLargeEvent": {} }`. Nonempty OPTIONS are rejected.

Local validation requires the stage to be last in a top-level change-stream
pipeline whose first stage is `$changeStream`. Use it once and verify server
availability and stream restrictions before running it.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `SPLIT LARGE EVENTS` | `{"$changeStreamSplitLargeEvent":{}}` |
| `FROM "trades" PIPELINE { CHANGE STREAM {"fullDocument":"updateLookup"} SPLIT LARGE EVENTS }` | `[{"$changeStream":{"fullDocument":"updateLookup"}},{"$changeStreamSplitLargeEvent":{}}]` |

> **Execution:** streaming lifecycle support remains outside the existing
> preview. Do not treat successful conversion as successful event consumption.

[Contents](afh-contents.md) | [CHANGE](afh-change.md) | [Execution](afh-execution.md)
