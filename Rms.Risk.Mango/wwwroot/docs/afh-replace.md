# REPLACE: replace the whole document

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> replace["REPLACE"]
    replace --> root["ROOT"] --> with["WITH"] --> expr["expression"] --> finish([End])
    replace --> with
    replace --> id["ID { assignments }"] --> fields["assignment-list"] --> finish
    replace --> fields
```

## Overview

REPLACE discards the current document and uses a new document as the root.
Unlike PROJECT, it does not implicitly retain `_id`: include `_id` explicitly
if it is required in a constructed replacement.

The expression forms expose `$replaceWith` and `$replaceRoot`. They differ in
JSON envelope, not in the need for the evaluated result to be a document.
Missing or non-document results retain MongoDB's error behavior.

## Syntax and MongoDB mapping

- `REPLACE WITH expr`: `{ "$replaceWith": <expr> }`.
- `REPLACE ROOT WITH expr`: `{ "$replaceRoot": { "newRoot": <expr> } }`.
- `REPLACE [ID { assignments }] assignments`: construct a `$replaceWith`
  document. `ID` builds an object-valued `_id`; `_id` as an ordinary field
  retains the existing scalar or object value.
- Object and array assignments use `expr AS name`, not JSON `name: expr`.

## Usage examples

### Expression roots

| AFH | MongoDB JSON |
|---|---|
| `REPLACE ROOT WITH payload` | `{"$replaceRoot":{"newRoot":"$payload"}}` |
| `REPLACE WITH payload` | `{"$replaceWith":"$payload"}` |
| `REPLACE WITH $$ROOT` | `{"$replaceWith":"$$ROOT"}` |

### Constructed documents

| AFH | MongoDB JSON |
|---|---|
| `REPLACE _id, amount` | `{"$replaceWith":{"_id":"$_id","amount":"$amount"}}` |
| `REPLACE ID { Desk, Book } amount AS Total` | `{"$replaceWith":{"_id":{"Desk":"$Desk","Book":"$Book"},"Total":"$amount"}}` |
| `REPLACE WITH JSON {"identity":{"Desk":"$Desk","Book":"$Book"},"amount":"$amount"}` | `{"$replaceWith":{"identity":{"Desk":"$Desk","Book":"$Book"},"amount":"$amount"}}` |

[Contents](afh-contents.md) | [PROJECT](afh-project.md) | [Examples](afh-examples.md)
