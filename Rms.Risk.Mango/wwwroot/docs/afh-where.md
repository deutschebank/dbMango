# WHERE: filter documents

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> where["WHERE"] --> expression["predicate expression"] --> finish([End])
    expression --> options["OPTIONS json-object"] --> finish
```

## Overview

WHERE keeps documents that satisfy a predicate and removes the others. It maps
to MongoDB `$match`; it does not change retained documents. A filter early in a
pipeline can reduce work, but moving it across a projection, group, or unwind
can change meaning.

MongoDB query predicates and aggregation expressions are different languages.
Simple AFH comparisons become query predicates. Use `IS` for field-level query
JSON or DO for a complete advanced `$match`, especially `$expr`.

## Syntax and MongoDB mapping

`WHERE <predicate>` supports comparisons, `AND`/`OR`, parentheses, and raw
field predicates. Use `field IS {"$exists":true}` for an existence check;
the legacy EXISTS shorthand does not reliably retain the field wrapper.
`field IS <json-object>` preserves
that query object exactly, including multiple operators or empty objects.

Null equality follows MongoDB's null/missing rules; it is not SQL three-valued
logic. Comparing a field to another field requires MongoDB `$expr`, not an
ordinary query comparison.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `WHERE Desk == "FX"` | `{"$match":{"Desk":"FX"}}` |
| `WHERE amount > 100` | `{"$match":{"amount":{"$gt":100}}}` |
| `WHERE active == true AND Desk == "FX"` | `{"$match":{"$and":[{"active":{"$eq":true}},{"Desk":"FX"}]}}` |
| `WHERE amount IS {"$gte":0,"$lt":100}` | `{"$match":{"amount":{"$gte":0,"$lt":100}}}` |
| `WHERE 'DN OpeningVega' != null` | `{"$match":{"DN OpeningVega":{"$ne":null}}}` |
| `WHERE $VegaDetails.VegaImpact IS {"$gt":{}}` | `{"$match":{"VegaDetails.VegaImpact":{"$gt":{}}}}` |
| `WHERE optional IS {"$exists":false}` | `{"$match":{"optional":{"$exists":false}}}` |

> **Advanced queries:** for regex, membership, schema validation, or correlated
> expression logic, explicit predicate JSON avoids assumptions about shorthand.
> See [DO](afh-do.md) and [raw JSON syntax](afh-syntax.md#raw-json-and-expression-escapes).

[Contents](afh-contents.md) | [PROJECT](afh-project.md) | [Examples](afh-examples.md)
