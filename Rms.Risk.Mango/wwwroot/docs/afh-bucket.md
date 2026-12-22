# BUCKET: build histograms

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> bucket["BUCKET"]
    bucket --> expr["expression BOUNDARIES number, ..."] --> defaultChoice{Continue}
    defaultChoice --> default["DEFAULT number or string"] --> outputChoice{Continue}
    defaultChoice --> outputChoice
    bucket --> auto["AUTO expression BUCKETS integer"] --> granularityChoice{Continue}
    granularityChoice --> granularity["GRANULARITY #quot;series#quot;"] --> outputChoice
    granularityChoice --> outputChoice
    outputChoice --> let["LET accumulator AS name, ..."] --> finish([End])
    outputChoice --> finish
```

## Overview

BUCKET groups values into intervals and produces histogram-like summary rows.
Explicit boundaries map to `$bucket`; automatic boundary selection maps to
`$bucketAuto`. Each variant has different JSON and interval-selection behavior.

Manual buckets use ascending boundaries and generally include the lower bound
but exclude the upper bound. DEFAULT handles values that fall outside those
buckets. Automatic buckets aim for a requested number of roughly balanced
groups, not necessarily exactly that many groups.

## Syntax and MongoDB mapping

- `BUCKET expr BOUNDARIES number, ... [DEFAULT value] [LET ...]` maps to
  `groupBy`, `boundaries`, `default`, and `output`.
- `BUCKET AUTO expr BUCKETS integer [GRANULARITY "series"] [LET ...]`
  maps to `groupBy`, `buckets`, `granularity`, and `output`.
- LET contains accumulators. Without output, MongoDB supplies its default count.

The AFH boundary grammar accepts numeric tokens, not arbitrary date/string
boundary expressions. Use DO for other BSON-compatible boundaries. MongoDB
validates ordering, compatible types, granularity names, and bucket counts.

## Usage examples

### Explicit intervals

| AFH | MongoDB JSON |
|---|---|
| `BUCKET amount BOUNDARIES 0, 100, 1000 DEFAULT "Other" LET sum(1) AS Trades` | `{"$bucket":{"groupBy":"$amount","boundaries":[0,100,1000],"default":"Other","output":{"Trades":{"$sum":1}}}}` |

### Automatic intervals

| AFH | MongoDB JSON |
|---|---|
| `BUCKET AUTO amount BUCKETS 5 GRANULARITY "R5" LET sum(1) AS Trades` | `{"$bucketAuto":{"groupBy":"$amount","buckets":5,"granularity":"R5","output":{"Trades":{"$sum":1}}}}` |

[Contents](afh-contents.md) | [GROUP](afh-group.md) | [FACET](afh-facet.md)
