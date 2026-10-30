# FACET: run parallel subpipelines

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> facet["FACET"] --> branch["name PIPELINE { stages }"] --> finish([End])
    branch --> comma[","] --> branch
```

## Overview

FACET runs several named subpipelines over the same input documents and places
their results into arrays in a single output document. It maps to `$facet`.
This is useful for a page of results plus a total count, or several summaries
of one filtered population.

Branches do not feed one another. Each sees the same stream arriving at FACET,
not the output of the previous branch. A filter before FACET is shared; a filter
inside one branch affects only that branch.

## Syntax and MongoDB mapping

`FACET name PIPELINE { ... }, name PIPELINE { ... }` emits an object whose
property values are stage arrays. Branch names must be distinct.
The branch wrapper is PIPELINE, not a bare brace block.

MongoDB prohibits stages such as nested FACET, GEO NEAR, writes, and several
source/search stages in facets. It also imposes facet memory and output-document
limits; command-level disk-use settings do not remove all those limits.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `FACET totals PIPELINE { COUNT AS total }, items PIPELINE { SORT BY _id ASC LIMIT 10 }` | `{"$facet":{"totals":[{"$count":"total"}],"items":[{"$sort":{"_id":1}},{"$limit":10}]}}` |
| `FACET byDesk PIPELINE { COUNT BY Desk }, byBook PIPELINE { COUNT BY Book }` | `{"$facet":{"byDesk":[{"$sortByCount":"$Desk"}],"byBook":[{"$sortByCount":"$Book"}]}}` |

[Contents](afh-contents.md) | [COUNT](afh-count.md) | [Worked faceted report](afh-examples.md#paged-report-with-an-independent-total)
