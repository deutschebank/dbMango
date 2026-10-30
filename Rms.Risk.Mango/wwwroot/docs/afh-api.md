# AFH conversion API

[Contents](afh-contents.md) | [Syntax](afh-syntax.md) | [Execution](afh-execution.md)

## AFH to AST and pipeline JSON

```csharp
using Rms.Risk.Mango.Language;
using Rms.Risk.Mango.Language.Ast;

var ast = LanguageParser.ParseScriptToAST(
    """FROM "trades" PIPELINE { WHERE active == true LIMIT 10 }""");

var pipeline = ast.AsJson(); // JsonNode containing a pipeline array
var canonicalAfh = ast.AsText();
```

Parsing does not run MongoDB. Inspect AST stages through
`ast.Pipeline!.Stages`; the source is available through `SourceKind` and
`SourceName`. `Collection` is guarded and throws for non-collection sources.

## JSON to AST and AFH

```csharp
using System.Text.Json.Nodes;
using Rms.Risk.Mango.Language;

const string json = """[{"$match":{"active":true}},{"$limit":10}]""";
var fromString = LanguageParser.ParseAggregationJsonToAST("trades", json);
var fromArray = LanguageParser.ParseAggregationJsonToAST(
    "trades", JsonNode.Parse(json)!.AsArray());

var afh = fromString.AsText();
```

Both overloads accept pipeline arrays, not an aggregate command envelope.
Each JSON stage must contain exactly one operator. Specialized stage nodes
retain their discriminator and cloned JSON bodies; unsupported shapes may
produce `AstStageDo`. Repeated serialization must not reparent the caller's
JsonNode input.

## Source context and commands

A pipeline array alone cannot say whether it runs against a collection or a
database. Pass `AggregationSourceKind` explicitly for database/document imports;
both string and JsonArray overloads support it.

```csharp
var administrative = LanguageParser.ParseAggregationJsonToAST(
    "admin",
    """[{"$currentOp":{}}]""",
    AggregationSourceKind.Database);

var command = administrative.AsAggregateCommand();
// {"aggregate":1,"pipeline":[{"$currentOp":{}}],"cursor":{}}
```

Collection-source commands use a string aggregate target. Database/document
commands use numeric `1`, not an invented collection name. The caller must
select the appropriate database and supply any command-level options.
For document-source imports, the array must begin with `$documents` so AFH can
format `FROM DOCUMENTS` correctly.

## Execution validation

```csharp
var query = LanguageParser.ParseScriptToAST(
    """FROM "trades" PIPELINE { LIMIT 10 }""");
query.ValidateForExecution(); // Writes and streams disallowed by default
```

Validation throws on known context violations. Explicit `allowWrites` and
`allowChangeStreams` flags are for appropriately designed executors; they are
not authorization bypasses or execution methods. See
[current execution boundaries](afh-execution.md#current-application-support).

## Errors and conversion fidelity

Syntax errors include parser/lexer context. New stages also reject malformed
counts, names, basic frame shapes, and option collisions. Keep these errors
visible to callers. MongoDB still validates many semantic constraints.

AFH is a canonical readable representation, not a source-preserving text editor.
Compare semantic JSON structures, not whitespace. When a dedicated form cannot
preserve a shape, retain the whole stage with DO.

## Independent testing directions

The conversion contract needs six separate assertions:

| Direction | Assert against |
|---|---|
| AFH -> AST | Expected node type and properties |
| JSON -> AST | Expected node type and properties |
| AFH -> JSON | Independently specified JSON |
| JSON -> AFH | Independently specified canonical AFH |
| JSON -> AFH -> JSON | Original/expected JSON structure |
| AFH -> JSON -> AFH | Expected canonical AFH |

Round trips alone can hide matching bugs in two converters. Direct AST tests
must inspect structure rather than merely serialize the result. Add separate
tests for JsonArray ownership, repeated serialization, malformed input, nested
pipelines, placement, editor recovery, and keyword-like field names.

Live integration tests are a separate layer. They should verify BSON types,
commands, cursor scope, permissions, server versions, and actual write/stream
behavior; language conversion tests do not establish those properties.
