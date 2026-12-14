# PROJECT: select and compute fields

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> project["PROJECT"]
    project --> id["ID { assignments }"] --> fields["field or expr AS name"]
    project --> fields
    fields --> comma[","] --> fields
    fields --> finish([End])
    project --> exclude["EXCLUDE field-list"] --> finish
```

## Overview

PROJECT shapes the output document by including fields, computing fields, or
excluding fields. It maps to `$project`. In inclusion mode, unspecified fields
are removed, except for MongoDB's default retention of `_id`.

Unlike ADD or SET, projection is not a general "keep everything and add" stage.
Choose inclusion/computation or exclusion deliberately. MongoDB restricts mixing
the two, apart from its special `_id` rules.

## Syntax and MongoDB mapping

- `PROJECT field, ...`: emit inclusion flags of `1`.
- `PROJECT expr AS name, ...`: emit computed expressions.
- `PROJECT ID { assignments } field-list`: project inside object-valued `_id`;
  bare fields here become nested inclusion flags, not root-field expressions.
  To compute a new object-valued `_id` from root fields, use a JSON expression.
- `PROJECT EXCLUDE field, ...`: emit exclusion flags of `0`.
- A bare dotted field is a path, not a rename; use an explicit alias to flatten it.

MongoDB interprets numeric/boolean projection values specially. To project a
constant number rather than an inclusion flag, use a `$literal` expression.
Use DO for a complex mixed projection shape that is not represented faithfully.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `PROJECT Desk, Book` | `{"$project":{"Desk":1,"Book":1}}` |
| `PROJECT Desk, $data.v AS Value` | `{"$project":{"Desk":1,"Value":"$data.v"}}` |
| `PROJECT price * quantity AS notional` | `{"$project":{"notional":{"$multiply":["$price","$quantity"]}}}` |
| `PROJECT EXCLUDE internal, $debug.trace` | `{"$project":{"internal":0,"debug.trace":0}}` |
| `PROJECT ID { Desk, Book } amount` | `{"$project":{"_id":{"Desk":1,"Book":1},"amount":1}}` |
| `PROJECT JSON {"Desk":"$Desk","Book":"$Book"} AS _id, amount` | `{"$project":{"_id":{"Desk":"$Desk","Book":"$Book"},"amount":1}}` |
| `PROJECT JSON {"$literal":1} AS constant` | `{"$project":{"constant":{"$literal":1}}}` |

[Contents](afh-contents.md) | [ADD](afh-add.md) | [SET](afh-set.md) | [REPLACE](afh-replace.md)
