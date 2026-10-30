# Aggregation for Humans

[Contents](afh-contents.md) | [Next: language syntax](afh-syntax.md)

## What is AFH?

Aggregation for Humans (AFH) is dbMango's readable notation for MongoDB
aggregation pipelines. A script names its source and describes an ordered series
of transformations. AFH is not SQL: it follows MongoDB's document model, stage
boundaries, expression operators, and execution semantics.

The language translates between AFH, an abstract syntax tree (AST), and pipeline
JSON. Familiar constructs such as `WHERE`, `GROUP BY`, and `SORT BY` reduce JSON
nesting. Specialized constructs retain MongoDB JSON bodies, and `DO` embeds a
complete stage when a dedicated form is unsuitable.

> **Read this book:** start with [syntax](afh-syntax.md), follow the
> [stage reference](afh-contents.md#stage-reference), and then work through
> [complete pipelines](afh-examples.md). Every stage page uses one left-to-right
> Mermaid syntax diagram and side-by-side AFH/JSON examples.

Open the [dedicated AFH reader](/doc/afh) for the book-only sidebar.
It opens the contents by default and keeps chapter links within the book.
Use the [expression reference](afh-expressions.md) when writing computed values
or choosing between query predicates and aggregation expressions.

## First pipeline

Find active trades, summarize their amounts by desk, and show the largest totals.
Grouping changes the document shape: a single unaliased Desk key becomes the
scalar `_id`. Multiple key fields produce an object-valued `_id`.

| AFH | MongoDB JSON |
|---|---|
| `FROM "trades" PIPELINE { WHERE active == true GROUP BY Desk LET sum(amount) AS Total SORT BY Total DESC LIMIT 10 }` | `[{"$match":{"active":{"$eq":true}}},{"$group":{"_id":"$Desk","Total":{"$sum":"$amount"}}},{"$sort":{"Total":-1}},{"$limit":10}]` |

`FROM "trades"` selects the source collection; it is not an element of the
pipeline JSON array. The array preserves stage order. Each ordinary AFH stage
produces one MongoDB stage; `COUNT BY`, for example, emits `$sortByCount` rather
than expanding to two stages.

## Why use it?

- **Readability:** field transformations and stage boundaries remain visible.
- **Composition:** joins, facets, unions, and analytical windows have named forms.
- **Interoperability:** import existing aggregation JSON or export AFH to JSON.
- **Escape hatches:** preserve unfamiliar stages with `DO` and expression shapes
  with `JSON`, without inventing equivalent business logic.
- **Editor support:** stage completion, syntax previews, and tolerant analysis
  help while a script is incomplete.

AFH formatting is canonical, not a byte-for-byte reconstruction of the original
text. Whitespace, indentation, and some equivalent spellings may change. Stage
aliases such as `ADD`/`SET` retain their MongoDB discriminators. Imported
unsupported shapes may use a whole-stage `DO` block to avoid losing fields.

## Conversion is not execution

Parsing establishes language structure, not server support or permission.
Search, administrative, geospatial, analytical, and streaming stages have
version, index, topology, or privilege requirements.

> **Current application boundary:** script previews and pivot queries execute
> collection pipelines only. Writes, change streams, and database/document
> sources are explicitly rejected there. Database commands can be generated,
> but dedicated database cursor routing, protected write execution, and streaming
> lifecycle management remain separate work.

Read [execution and compatibility](afh-execution.md) before running exported
commands. This book documents implemented syntax, not a promise that every
example is executable on every MongoDB installation.

## Questions readers commonly ask

**Is this a SQL translator?** No. AFH makes aggregation stages easier to read
without introducing relational joins, SQL grouping rules, or an optimizer.

**Can I use a MongoDB feature without an AFH keyword?** Use [DO](afh-do.md)
for an entire stage. Inside a supported expression position, use the
[`JSON` expression escape](afh-syntax.md#raw-json-and-expression-escapes).

**Can I inspect the result without running MongoDB?** Yes.
`LanguageParser.ParseScriptToAST(script).AsJson()` generates pipeline JSON;
`LanguageParser.ParseAggregationJsonToAST(collection, json).AsText()` formats
AFH. See the [API guide](afh-api.md).

**Does a valid script guarantee a valid MongoDB query?** No. MongoDB still
validates types, operators, indexes, permissions, stage eligibility, and server
capabilities. Local execution validation adds safeguards but is not a complete
MongoDB semantic validator.

[Contents](afh-contents.md) | [Next: language syntax](afh-syntax.md)
