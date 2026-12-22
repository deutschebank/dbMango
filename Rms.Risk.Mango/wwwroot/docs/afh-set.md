# SET: add fields with the $set alias

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> set["SET"] --> assignment["field or expr AS name"] --> finish([End])
    assignment --> comma[","] --> assignment
```

## Overview

SET adds or overwrites fields while retaining other fields, just like ADD.
Its distinct purpose in AFH is to retain MongoDB's `$set` stage name during
conversion rather than silently changing the alias to `$addFields`.

SET is an aggregation stage, not the update command's `$set` operator. It can
also appear inside the restricted update pipeline of a MERGE stage.

## Syntax and MongoDB mapping

`SET <expr> AS <name>, ...` emits `{ "$set": { "<name>": <expr>, ... } }`.
Field expressions emit dollar-prefixed JSON strings. Constants remain constants;
`$$REMOVE` can remove a field where MongoDB supports it.

Expressions in one stage see the same input document. Split dependent
calculations into successive SET stages. Use `JSON` for an expression document
whose exact operator or literal shape matters.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `SET amount AS total` | `{"$set":{"total":"$amount"}}` |
| `SET 1 AS revision, "USD" AS currency` | `{"$set":{"revision":1,"currency":"USD"}}` |
| `SET $$REMOVE AS temporary` | `{"$set":{"temporary":"$$REMOVE"}}` |
| `SET JSON {"$literal":{"source":"manual"}} AS metadata` | `{"$set":{"metadata":{"$literal":{"source":"manual"}}}}` |

[Contents](afh-contents.md) | [ADD](afh-add.md) | [UNSET](afh-unset.md) | [MERGE](afh-merge.md)
