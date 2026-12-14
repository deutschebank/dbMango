# DO: preserve a complete MongoDB stage

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> do["DO"] --> object["{ #quot;$stage#quot;: body }"] --> finish([End])
```

## Overview

DO embeds one complete stage object without translating its contents into AFH.
It is the fallback for unfamiliar operators, unsupported body shapes, or
advanced options that would otherwise be lost during conversion.

DO is not a command executor or a way to bypass safety checks. The embedded
object still participates in the surrounding pipeline and has MongoDB's normal
placement, scope, and permission requirements.

## Syntax and MongoDB mapping

`DO { "$stage": <body> }` emits the same object. Include exactly one stage
operator; body values may be objects, arrays, scalars, or null when the
corresponding operator permits them. Do not embed an entire aggregate command
or pipeline array as a single DO stage.

Raw field references and variables keep their dollar prefixes inside JSON.
Import may choose a dedicated AFH form instead of reproducing DO verbatim.
For raw JSON inside one expression rather than an entire stage, use `JSON`.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `DO {"$match":{"$expr":{"$gt":["$amount","$threshold"]}}}` | `{"$match":{"$expr":{"$gt":["$amount","$threshold"]}}}` |
| `DO {"$project":{"_id":0,"amount":1}}` | `{"$project":{"_id":0,"amount":1}}` |
| `DO {"$sort":{"score":{"$meta":"textScore"}}}` | `{"$sort":{"score":{"$meta":"textScore"}}}` |
| `DO {"$merge":"dailyTotals"}` | `{"$merge":"dailyTotals"}` |

> **Safety:** an embedded `$out`, `$merge`, or `$changeStream` is still rejected
> by the corresponding preview execution guard. Unknown future stages still
> require MongoDB support; JSON preservation alone does not make them valid.

[Contents](afh-contents.md) | [Expression escapes](afh-syntax.md#raw-json-and-expression-escapes) | [API](afh-api.md)
