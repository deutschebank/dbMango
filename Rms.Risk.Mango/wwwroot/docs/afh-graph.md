# GRAPH: traverse relationships

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> traversal["GRAPH JOIN #quot;collection#quot; AS name"]
    traversal --> seed["START WITH expression"] --> edges["CONNECT from-field TO to-field"]
    edges --> maxChoice{Continue}
    maxChoice --> max["MAX DEPTH integer"] --> depthChoice{Continue}
    maxChoice --> depthChoice
    depthChoice --> depth["DEPTH AS name"] --> restrictionChoice{Continue}
    depthChoice --> restrictionChoice
    restrictionChoice --> restrict["RESTRICT query-json-object"] --> finish([End])
    restrictionChoice --> finish
```

## Overview

GRAPH performs a recursive lookup and collects matching foreign documents into
an array. It maps to `$graphLookup`. Starting values identify the first matches;
each match's connect-from values then drive the next traversal step.

This is graph traversal over documents, not a recursive AFH script. Depth is
zero-based and returned matches are not guaranteed to be sorted.

## Syntax and MongoDB mapping

| AFH clause | MongoDB property |
|---|---|
| `GRAPH JOIN "collection" AS name` | `from`, `as` |
| `START WITH expr` | `startWith` aggregation expression |
| `CONNECT from-field TO to-field` | `connectFromField`, `connectToField` strings |
| `MAX DEPTH integer` | `maxDepth` |
| `DEPTH AS name` | `depthField` |
| `RESTRICT {...}` | `restrictSearchWithMatch` query document |

MAX DEPTH should be nonnegative. RESTRICT is MongoDB query JSON, not an
aggregation-expression context: it cannot refer to input fields as though it
were `$expr`. MongoDB validates indexes, resource limits, sharding, and
transaction eligibility.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `GRAPH JOIN "employees" AS ancestors START WITH managerId CONNECT managerId TO employeeId MAX DEPTH 5 DEPTH AS depth RESTRICT {"active":true}` | `{"$graphLookup":{"from":"employees","as":"ancestors","startWith":"$managerId","connectFromField":"managerId","connectToField":"employeeId","maxDepth":5,"depthField":"depth","restrictSearchWithMatch":{"active":true}}}` |
| `GRAPH JOIN "employees" AS reports START WITH employeeId CONNECT employeeId TO managerId` | `{"$graphLookup":{"from":"employees","as":"reports","startWith":"$employeeId","connectFromField":"employeeId","connectToField":"managerId"}}` |

[Contents](afh-contents.md) | [JOIN](afh-join.md) | [UNWIND](afh-unwind.md)
