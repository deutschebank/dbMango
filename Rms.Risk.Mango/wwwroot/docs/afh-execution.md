# AFH execution, safety, and compatibility

[Contents](afh-contents.md) | [Worked pipelines](afh-examples.md) | [API](afh-api.md)

## Four different kinds of validity

1. **Language syntax:** can the parser build an AST?
2. **Representation:** does conversion preserve the intended MongoDB JSON?
3. **Pipeline context:** are sources, nesting, and stage positions appropriate?
4. **Server execution:** does the deployment support the operator, types,
   indexes, privileges, options, topology, and resource requirements?

Passing one level does not establish the next. Examples in this book document
conversion behavior; they are not live MongoDB integration-test results.

## Current application support

| Surface | Available behavior | Boundary |
|---|---|---|
| AFH parser and JSON importer | Stage syntax, ASTs, JSON output, AFH formatting | No implicit execution or capability discovery |
| `AsAggregateCommand()` | Collection name or numeric `aggregate: 1`, pipeline, empty cursor object | Caller still selects the correct database and executes/consumes cursors |
| Script preview | Existing collection aggregation | Rejects database/document sources, writes, and streams |
| Pivot AFH queries | Existing collection pipeline conversion/execution path | Same explicit source/write/stream restrictions |
| Dedicated database executor | Not part of this feature | Database cursor routing remains pending |
| Protected write workflow | Not part of this feature | Authorization/confirmation and write-result UX remain pending |
| Streaming executor | Not part of this feature | Cancellation, backpressure, resume state, and fragments remain pending |

Do not treat database names in FROM as connection strings or credential
switches. Resolve context through the authenticated connection and preserve
existing authorization.

## Placement and nested pipelines

Local `ValidateForExecution()` checks basic rules:

- First-position checks for GEO, DOCUMENTS, SEARCH/SEARCH META, VECTOR SEARCH,
  CHANGE STREAM, and INSPECT families.
- Terminal, top-level OUT and MERGE; writes disabled by default.
- Top-level CHANGE STREAM with mutually exclusive resume/start options;
  streaming disabled by default.
- SPLIT last in a change-stream pipeline.
- Top-level DOCUMENTS requires a collectionless source.
- Facet restrictions on nested facets and several source/search/diagnostic stages.
- Restricted MERGE update-pipeline stages.
- General traversal of JOIN, UNION, FACET, MERGE update pipelines, and raw
  rank/score-fusion input pipelines.

These are conservative local checks, not a complete version-aware eligibility
model. Search/fusion, transactions, sharding, nested sources, frame/operator
compatibility, and command options still require server-aware validation.

## Known representation and validation limits

- Legacy stages do not all enforce OPTIONS collisions or format every option.
  New stages reject conflicting explicit properties. Use a whole-stage DO
  rather than relying on an option that disappears on formatting.
- Numeric/boolean projection values have MongoDB inclusion/exclusion semantics.
  Use `$literal` for constants and inspect generated JSON.
- Bare/dotted expression fields, literal documents, and query selectors are
  different contexts. Use `IS`, `JSON`, or DO deliberately.
- Dedicated SORT is for `1`/`-1` directions. Keep `$meta` sorts in DO.
- Dedicated BUCKET uses numeric boundary syntax. Keep other boundary types in DO.
- Multi-key correlated lookups should use an explicit `$expr` pipeline, not
  multiple simple ON pairs.
- A single bare GROUP key becomes scalar `_id`; multiple keys form an object.
  The legacy listener rejects bare `GROUP BY null`; use DO for `_id: null`.
- Use `field IS {"$exists":true}` rather than the legacy EXISTS shorthand,
  which does not reliably retain its field wrapper. Legacy nested assignment
  constructors are not uniformly serialized; use explicit JSON expressions.
- `$listSessions` conversion is supported, but local execution validation
  currently misclassifies its source. MongoDB documents the sessions-collection
  context in `config.system.sessions`; see [INSPECT](afh-inspect.md).
- Extended JSON is preserved; BSON conversion and numeric/date type semantics
  belong to the serializer/driver and server.

Unsupported *representable extensions* can fall back to a complete DO stage.
Malformed values should be diagnosed, not replaced with invented defaults.
Always inspect generated JSON when importing an unfamiliar pipeline.

## Writes and streams

OUT replaces collection contents; MERGE may insert or modify target records.
Use explicit authorization, reviewed targets, and a protected workflow.
`allowWrites: true` in local validation merely enables checking a write pipeline;
it does not execute, authorize, or confirm the operation.

Likewise, `allowChangeStreams: true` does not open a cursor. Streaming needs
explicit initiation, cancellation on navigation/disconnect, bounded buffering,
resume-token handling, and fragment-aware consumers.

## Capability and operational checks

- Match documentation to the deployed MongoDB version, not just the current
  stage catalog. New scoring and inspection interfaces can change.
- Verify Search/vector indexes and capabilities, geospatial indexes, and target
  unique indexes for MERGE.
- Apply command options such as time limits, read concern, and collation through
  the executor. Stage OPTIONS is not a command-options mechanism.
- Observe output-size, memory, cursor, facet, and window constraints.
- Avoid logging raw queries, vectors, resume tokens, or administrative results
  by default.
- Surface server failures explicitly; do not convert them into empty successful
  results.

## Authoritative references

- [MongoDB aggregation stage catalog](https://www.mongodb.com/docs/manual/reference/operator/aggregation-pipeline/)
- [MongoDB aggregation expressions](https://www.mongodb.com/docs/manual/reference/operator/aggregation/)
- [MongoDB aggregate command](https://www.mongodb.com/docs/manual/reference/command/aggregate/)
- [MongoDB Extended JSON](https://www.mongodb.com/docs/manual/reference/mongodb-extended-json/)

AFH syntax is defined by this implementation; MongoDB references define server
semantics. The [stage pages](afh-contents.md#stage-reference) explain the mapping
between them.
