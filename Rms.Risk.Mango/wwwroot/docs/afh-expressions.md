# AFH expression syntax

[Contents](afh-contents.md) | [Language syntax](afh-syntax.md) | [Worked pipelines](afh-examples.md)

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> operand["literal, field, or variable"]
    start --> functionCall["name followed by positional or named arguments in parentheses"]
    start --> raw["JSON object or array"]
    start --> grouped["parenthesized expression"]
    start --> unary["unary +, -, or NOT"] --> nested["expression"]
    start --> predicate["field IS query object"]
    operand --> operator["binary operator"] --> right["expression"]
    operand --> finish([End])
    functionCall --> finish
    raw --> finish
    grouped --> finish
    nested --> finish
    predicate --> finish
    right --> finish
```

The diagram summarizes expression forms, not operator precedence. Function
arguments and parenthesized forms contain expressions recursively. The
[precedence table](#operators-and-precedence) defines how operators bind.

## Overview

Expressions compute values from the document entering a stage. They appear in
assignments, grouping keys, accumulator arguments, conditions, and specialized
clauses such as `COUNT BY`. AFH uses readable field names and function calls
instead of MongoDB's nested operator objects.

MongoDB has two distinct contexts: query predicates in `$match`, and aggregation
expressions in computed fields. AFH comparison shorthand can produce a query
predicate rather than an aggregation expression. Choose explicit operator
functions or JSON when computing a Boolean value; do not assume every WHERE
condition can be pasted unchanged into a SET assignment.

## Syntax and MongoDB mapping

### Literals, fields, and variables

| AFH notation | Meaning in an aggregation expression |
|---|---|
| `Desk` or `$Desk` | Field reference `"$Desk"` |
| `$trade.amount` | Dotted field reference `"$trade.amount"` |
| `'TA New'` | Field reference `"$TA New"`, not a string |
| `"FX"` | String literal `"FX"` |
| `12`, `0.5`, `1e3`, `-2` | Numeric literals; server-side types depend on BSON conversion |
| `true`, `false`, `null` | Boolean and null literals; lowercase is required |
| `$$ROOT`, `$$CURRENT` | MongoDB document variables |
| `$$item.amount` | Dotted MongoDB variable reference |
| `JSON {...}` or `JSON [...]` | Preserved MongoDB expression document or array |

Use the `$` form for dotted field paths: bare `trade.amount` is not an ordinary
identifier. Double quotes use JSON string escaping, such as `\"` and `\\`.
Single quotes identify fields containing spaces or reserved words. AFH keywords
are case-sensitive; use the spelling shown in the stage reference.

A variable token does not declare a variable. MongoDB must supply it in that
context, for example `$$item` in `$map` or `$$new` in a merge pipeline. Variable
scope, missing fields, null propagation, and numeric coercion follow MongoDB
rules rather than SQL or C# rules.

### Operators and precedence

Highest precedence is listed first.

| Level | AFH syntax | MongoDB relationship |
|---|---|---|
| Primary | Literals, fields, variables, calls, `JSON`, `(expr)` | Value, operator call, or explicit grouping |
| Unary | `+expr`, `-expr`, `NOT expr`, `!expr` | Identity, negation, or `$not` |
| Multiplicative | `a * b`, `a / b` | `$multiply`, `$divide` |
| Additive | `a + b`, `a - b` | `$add`, `$subtract` |
| Comparison | `==`, `!=`, `<>`, `<`, `<=`, `>`, `>=` | Query comparison or aggregation comparison, depending on context |
| Logical | `AND`, `&&`, `OR`, `||` | `$and`, `$or` |

`AND` and `OR` share a grammar level: do not rely on SQL-style AND precedence.
Group mixed logical operators explicitly. Also parenthesize repeated subtraction
or division to make evaluation order explicit, for example `(amount - fee) - tax`.
Avoid chained comparisons such as `0 < amount < 100`; write two comparisons
joined by AND.

The grammar accepts unary negation and NOT, but legacy conversion is not
reliable for every unary expression. Prefer `0 - amount` for numeric negation
and explicit JSON for aggregation `$not`. Unary minus directly attached to a
number, such as `-2`, is a numeric literal.

### Functions and argument shapes

```text
name(expr)
name(expr, expr, ...)
name(argumentName: expr, argumentName: expr, ...)
```

AFH adds the MongoDB `$` prefix to the function name. One positional argument
becomes a scalar operator body; multiple positional arguments become an array.
Named arguments become an object. Positional and named styles cannot be mixed
in one call, and a call must contain an argument.

Arrays are accepted as function arguments, including empty and nested arrays.
They are not general bare expression atoms; use `JSON [...]` when assigning an
array directly. Object-shaped function arguments can likewise use `JSON {...}`.
For operators whose body must be an array even with one operand, pass an array
explicitly or preserve the exact operator with JSON.

Function names are not a server capability check. Parsing `name(...)` does not
establish that `$name` exists, is available on the target server, or is legal in
the current stage. Accumulators such as `sum` and `addToSet` also depend on their
[GROUP](afh-group.md) or [WINDOW](afh-window.md) context.

### Query predicates versus computed values

`WHERE amount > 100` emits the query predicate `{"amount":{"$gt":100}}`.
For a computed Boolean use `gt(amount, 100)`, which emits the aggregation
expression `{"$gt":["$amount",100]}`. Function notation also makes field-to-field
comparisons unambiguous in computed expressions.

Use `field IS {...}` for query operators such as `$in`, `$nin`, `$exists`,
regular expressions, or multiple bounds. Although the grammar recognizes
`field IN (...)`, `field NOT IN (...)`, and `field [NOT] EXISTS`, legacy
conversion does not reliably preserve their intended query shape or negation.
Prefer explicit query JSON rather than those shorthand forms.

A field-to-field condition in WHERE needs `$expr`; use a complete
[DO stage](afh-do.md) to preserve it. `field IS {...}` is a query escape, not a
computed object constructor.

### Assignments, objects, and JSON escapes

`expr AS name` assigns the result to an output field in stages that accept
assignments. The alias is not part of the expression and is not visible to
other assignments in the same stage. Use double quotes for an output name
containing spaces, such as `AS "TA New"`.

The assignment grammar also accepts `{ expr AS member, ... } AS name` and
`[expr, ...] AS name`. These are assignment constructors, not arbitrary
expression atoms, and legacy stage handling is uneven. Prefer JSON for exact
nested objects and arrays; see [PROJECT](afh-project.md) and
[REPLACE](afh-replace.md).

Inside JSON, write MongoDB references explicitly: `"$amount"` and `"$$ROOT"`.
JSON is not automatically literal data. Use `$literal` to prevent a string
beginning with `$`, or an operator-shaped object, from being evaluated.
`JSON` accepts an object or array, not a standalone scalar. Extended JSON dates
are preserved documents, not a separate AFH date literal; BSON interpretation
belongs to the consuming serializer.

## Usage examples

These are complete stage fragments so both the expression and its context are
visible. Wrap a fragment in `FROM "trades" PIPELINE { ... }` to run a script.

### Values, arithmetic, and computed conditions

| AFH | MongoDB JSON |
|---|---|
| `SET 'TA New' AS copied, $trade.amount AS amount, $$ROOT AS original` | `{"$set":{"copied":"$TA New","amount":"$trade.amount","original":"$$ROOT"}}` |
| `SET "FX" AS desk, true AS active, null AS optional, -2 AS offset` | `{"$set":{"desk":"FX","active":true,"optional":null,"offset":-2}}` |
| `SET price * quantity + fee AS total` | `{"$set":{"total":{"$add":[{"$multiply":["$price","$quantity"]},"$fee"]}}}` |
| `SET (amount - fee) - tax AS net` | `{"$set":{"net":{"$subtract":[{"$subtract":["$amount","$fee"]},"$tax"]}}}` |
| `SET 0 - amount AS negative` | `{"$set":{"negative":{"$subtract":[0,"$amount"]}}}` |
| `SET gt(amount, limit) AS exceedsLimit` | `{"$set":{"exceedsLimit":{"$gt":["$amount","$limit"]}}}` |
| `SET cond(gt(amount, 0), "positive", "other") AS label` | `{"$set":{"label":{"$cond":[{"$gt":["$amount",0]},"positive","other"]}}}` |

### Positional, named, and array arguments

| AFH | MongoDB JSON |
|---|---|
| `SET toString(amount) AS text` | `{"$set":{"text":{"$toString":"$amount"}}}` |
| `SET ifNull(amount, 0) AS safeAmount` | `{"$set":{"safeAmount":{"$ifNull":["$amount",0]}}}` |
| `SET dateToString(format: "%Y%m%d", date: COB) AS day` | `{"$set":{"day":{"$dateToString":{"format":"%Y%m%d","date":"$COB"}}}}` |
| `SET in(Desk, ["FX", "Rates"]) AS selected` | `{"$set":{"selected":{"$in":["$Desk",["FX","Rates"]]}}}` |
| `SET map(input: items, as: "item", in: $$item.amount) AS amounts` | `{"$set":{"amounts":{"$map":{"input":"$items","as":"item","in":"$$item.amount"}}}}` |

### Explicit query and expression JSON

| AFH | MongoDB JSON |
|---|---|
| `WHERE Desk IS {"$in":["FX","Rates"]}` | `{"$match":{"Desk":{"$in":["FX","Rates"]}}}` |
| `WHERE optional IS {"$exists":true}` | `{"$match":{"optional":{"$exists":true}}}` |
| `DO {"$match":{"$expr":{"$gt":["$amount","$limit"]}}}` | `{"$match":{"$expr":{"$gt":["$amount","$limit"]}}}` |
| `SET JSON [1,2,3] AS values` | `{"$set":{"values":[1,2,3]}}` |
| `SET JSON {"desk":"$Desk","amount":"$amount"} AS summary` | `{"$set":{"summary":{"desk":"$Desk","amount":"$amount"}}}` |
| `SET JSON {"$literal":"$amount"} AS text` | `{"$set":{"text":{"$literal":"$amount"}}}` |
| `SET JSON {"$not":["$active"]} AS inactive` | `{"$set":{"inactive":{"$not":["$active"]}}}` |

[Contents](afh-contents.md) | [Language syntax](afh-syntax.md) | [WHERE](afh-where.md) | [SET](afh-set.md)
