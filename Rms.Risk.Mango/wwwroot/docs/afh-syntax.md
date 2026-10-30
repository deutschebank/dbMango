# AFH language syntax

[Contents](afh-contents.md) | [Previous: overview](afh-overview.md) | [Next: FROM](afh-from.md)

## Script structure

```text
FROM <source> PIPELINE {
  <stage>
  <stage>
}
```

Stages run in written order. They are separated by whitespace, not commas or
semicolons. Commas separate fields, assignments, function arguments, and facet
branches. Empty pipelines are legal. Nested pipelines use the same
`PIPELINE { ... }` wrapper. Keywords are uppercase and case-sensitive;
MongoDB function names retain their spelling, for example `ifNull`.

Whitespace and line breaks normally do not affect parsing. Both `/* ... */`
and `// ...` comments are supported; terminate a line comment with a newline.
A script contains one source declaration and one outer pipeline.

## Reading the diagrams

Each stage page has **one Mermaid flowchart, left to right**. Arrows run from
Start to End. Branches are alternatives, bypass arrows make clauses optional,
and loop-back arrows indicate repetition. Use a Mermaid-capable Markdown
renderer; the labels remain the syntax reference if diagrams cannot render.

The dbMango documentation reader renders diagrams in the browser with a pinned
Mermaid 11.12.0 module from jsDelivr. The deployment's network policy must allow
`cdn.jsdelivr.net`. Rendering is local; document text is not submitted to a
diagram-rendering service. A rendering failure leaves the source visible and
shows a warning. Rendered diagrams also expose a **Diagram source** disclosure.
Long diagrams scroll horizontally so their labels remain readable.

```mermaid
flowchart LR
    start([Start]) --> keyword["KEYWORD"] --> required["required value"]
    required --> optional["optional clause"] --> finish([End])
    required --> finish
    keyword --> alternative["alternative"] --> finish
```

`expr` means an aggregation expression; `field` means a field path; `name` means
an output name; `json-object` and `json-array` mean literal JSON payloads. In
textual signatures, `[clause]` means optional and `item, ...` means repetition.
An arrow does not authorize an otherwise invalid MongoDB stage combination.

## Fields, names, strings, and variables

This chapter summarizes expression notation. See the dedicated
[expression reference](afh-expressions.md) for precedence, argument shapes,
computed conditions, arrays, variables, and conversion limitations.

| Notation | Meaning |
|---|---|
| `Desk` | Field reference; emits `"$Desk"` in an expression |
| `$VegaDetails.OpeningVega` | Dotted field reference; emits `"$VegaDetails.OpeningVega"` |
| `'TA New'` | Single-quoted field reference containing spaces |
| `"FX"` | String literal, not a field |
| `amount AS Total` | Assign an expression to output field `Total` |
| `amount AS "TA New"` | Assign to an output name containing spaces |
| `$$ROOT` | MongoDB system variable, not a field named `$ROOT` |
| `$$new.amount` | Dotted variable reference, for example in a merge update |

Use the `$` form for dotted paths; an unquoted `a.b` is not an ordinary AFH
identifier. Use JSON double-quoted strings and standard JSON escaping for
literals. An output field path such as `"summary.Total"` remains dotted; MongoDB
determines its meaning in that stage. Quoting does not turn a path into a
literal MongoDB field name containing a dot.

Many new keywords are contextual identifiers. For portability, quote field
names that resemble keywords, especially older reserved words.

## Literals and arithmetic

Use lowercase `true`, `false`, and `null`. Numeric tokens include integers,
decimals, and exponent forms. Imported numeric spelling is retained to avoid
unnecessary rounding through `double`; MongoDB/BSON conversion still determines
the server-side numeric type.

Arithmetic uses `+`, `-`, `*`, and `/`. Comparisons use `==`, `!=` (also `<>`),
`<`, `<=`, `>`, and `>=`. Multiplication/division bind more tightly than
addition/subtraction; comparisons follow arithmetic. `AND` and `OR` occupy the
same grammar level and should be grouped explicitly when mixed.

| AFH | MongoDB JSON |
|---|---|
| `SET price * quantity AS notional` | `{"$set":{"notional":{"$multiply":["$price","$quantity"]}}}` |
| `COUNT BY amount - (fee + tax)` | `{"$sortByCount":{"$subtract":["$amount",{"$add":["$fee","$tax"]}]}}` |
| `WHERE (Desk == "FX" OR Desk == "Rates") AND active == true` | `{"$match":{"$and":[{"$or":[{"Desk":"FX"},{"Desk":"Rates"}]},{"active":{"$eq":true}}]}}` |

## Functions and assignments

AFH writes `name(arguments)` where MongoDB writes an operator named `$name`.
An argument list with multiple positional arguments becomes an array; a single
positional argument becomes a scalar argument. Named arguments become an object.
Do not assume the function wrapper can express every possible MongoDB argument
shape; use `JSON` when the shape matters.

| AFH | MongoDB JSON |
|---|---|
| `SET ifNull(amount, 0.0) AS safeAmount` | `{"$set":{"safeAmount":{"$ifNull":["$amount",0.0]}}}` |
| `SET dateToString(format: "%Y%m%d", date: COB) AS day` | `{"$set":{"day":{"$dateToString":{"format":"%Y%m%d","date":"$COB"}}}}` |
| `SET JSON {"$literal":[1]} AS values` | `{"$set":{"values":{"$literal":[1]}}}` |

The grammar also accepts object and array assignment constructors, whose members
use `expr AS name`, not JSON colons. Legacy stage support for these constructors
is uneven; prefer the `JSON` expression form when exact nested output matters.
See [REPLACE](afh-replace.md) and [PROJECT](afh-project.md).
Include an alias when an expression is not a plain
field. Bare fields have stage-specific meaning: PROJECT includes them,
GROUP makes them key members, and ADD/SET use the field as its own target.

## Raw JSON and expression escapes

Three mechanisms serve different purposes:

| Mechanism | Scope | Example |
|---|---|---|
| `field IS {...}` | Raw query predicate for one field | `WHERE amount IS {"$gte":0,"$lt":100}` |
| `JSON {...}` or `JSON [...]` | One aggregation expression | `SET JSON {"$literal":{"unit":"USD"}} AS metadata` |
| `DO {...}` | One complete stage object | `DO {"$match":{"$expr":{"$gt":["$amount","$limit"]}}}` |

JSON bodies are not recursively translated into AFH expressions. In raw JSON,
write `"$amount"` for an expression field reference and `"$$ROOT"` for a system
variable. `JSON {"label":"$Desk"}` is an expression document, **not** a guarantee
that `$Desk` is a literal string; use MongoDB `$literal` when necessary.

Extended JSON such as `{"$date":"2026-10-29T00:00:00Z"}` is preserved as a
document. Actual BSON date handling belongs to the consuming serializer/driver;
there is no separate AFH date literal or automatic schema conversion.

## OPTIONS

Where accepted, `OPTIONS {...}` appends properties to the **stage body**, not
the aggregate command. It is not a substitute for command options such as
`allowDiskUse`, `maxTimeMS`, collation, or read concern.

| AFH | MongoDB JSON |
|---|---|
| `GEO NEAR {"type":"Point","coordinates":[0,0]} DISTANCE AS distance OPTIONS {"distanceMultiplier":0.001}` | `{"$geoNear":{"near":{"type":"Point","coordinates":[0,0]},"distanceField":"distance","distanceMultiplier":0.001}}` |

New stage implementations reject a collision between OPTIONS and an explicit
property. Some legacy stages retain their older override behavior; do not rely
on that behavior in new scripts. Scalar bodies cannot be extended with object
options. `UNSET` and `DOCUMENTS` have no OPTIONS suffix. Empty-body diagnostic
stages and `SPLIT LARGE EVENTS` reject nonempty options.

> **Fidelity tip:** use a complete [DO stage](afh-do.md) for a legacy option that
> does not survive formatting, or for an unsupported nested shape. Retaining
> valid JSON is preferable to a partial translation that drops properties.

## Stage order and execution

Field references always see the input to their stage. Two assignments in one
SET do not form a sequential mini-program. Grouping and root replacement change
the shape visible to later stages. Sorting is explicit; a limit alone does not
select a deterministic subset.

Read [execution and compatibility](afh-execution.md) for source scope, first/last
placement, nested pipelines, writes, streams, and server validation.

[Contents](afh-contents.md) | [Next: FROM](afh-from.md)
