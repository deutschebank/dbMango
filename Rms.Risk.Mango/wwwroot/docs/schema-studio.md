# Schema Studio

Open **User > Schema Studio**, or **Schema Studio** on Browse, to discover and edit
a collection's BSON-aware schema. The existing Browse **Schema** dialog and JSON
document editor are unchanged.
The URL includes the active database, instance and selected collection, and updates
when the collection changes so the same context can be bookmarked or shared.
Selecting a collection automatically loads its published native schema, or starts
with an empty schema if none exists. Replacing unsaved work requires confirmation;
selecting a collection with no unsaved changes does not show a warning.

## Discover, review, extend

Use **Discovery** in the top toolbar to open discovery and validation
settings, the scope filter, scan progress/results, incomplete paths and
**Replace schema with proposal**. The field tree and JSON editor stay on the main
page. Closing the dialog retains settings and results; an active job continues,
and reopening Discovery gives access to **Cancel current job**.

Choose a random sample size, cursor batch size, timeout and document/byte budgets.
Numeric settings use whole numbers. Invalid input is retained for correction and
reported in the message pane when starting an operation; it never silently uses an old value.
Distinct paths can be set from 1 to 50,000 (including the root and structural nodes),
and depth from 1 to 100. Defaults remain 10,000 paths and depth 40.
Use the GUI BSON query builder to restrict the scope. Sampling starts at 1,000
documents; a sample is not necessarily cheap or uniform. A preceding filter,
a view or a sufficiently large requested sample can cause a collection scan.

Full selected scope removes the sampling stage and requires confirmation.
Documents stream through bounded path/depth accumulators. The selected timeout
also applies on the server. Scans are tied to the page: cancel explicitly or
close the page to stop them. There is no automatic cursor resume.

Read access is required and rechecked for database operations. Discovery does not
modify collection documents. Progress counts processed documents, not an
estimated percentage. A scan describes a changing collection over an interval,
not a point-in-time snapshot. Cancelled, failed and budget-limited reads are
partial. Cursor exhaustion with truncated paths is not complete schema coverage.

Every new discovery run replaces the previous observation counts; it does not
add overlapping sample counts. It never replaces authored rules automatically.
Use the review queue to accept shapes, decide requiredness, or explicitly
restrict retained enum values. Replacing the complete schema
with the type/structure proposal requires confirmation and is undoable.
After replacement, the dialog closes so the editor is immediately accessible.
Reopen Discovery to revisit observations and coverage limits. A new discovery
run opens the evidence section again.

### Review many fields at once

The queue initially shows the document's direct fields, not thousands of expanded
paths. Expand objects and arrays in the tree to reveal their children while keeping
the parent hierarchy visible. Compact, single-line rows show regular-weight field
names and lime-green kinds; hover a field or select it to see its full path.
**Find fields** searches full paths across all levels and reveals matching ancestors. **Values only**
quickly isolates scalar fields such as `SystemId`, `Department` and `TradeType`.
**Top level values** shows only scalar fields directly on the collection's documents,
excluding values inside nested objects or arrays. Changing a filter reveals matching
paths; individual expand/collapse and **Expand all** / **Collapse all** still work
while a filter is active.
Use individual checkboxes or **Select visible** for bulk processing.
The disappearing **Required**, **Optional** and **Any** buttons act on the whole
selection when the hovered node is selected. Otherwise, they select only the
hovered node and act on it, replacing the previous selection.
Incomplete path names are available under a collapsed **Incomplete paths** expander
inside Discovery.

An **In schema** badge in the tree and selected-node details marks nodes already
present in the current draft, rather than inferred suggestions. It updates after
GUI edits, applied JSON changes, and Undo/Redo. This is separate from review
completion: an added object can still have descendants awaiting review.
Turning off **Show processed** hides fields already in the schema as well as
explicitly completed shapes. Parent objects and arrays remain visible when an
observed descendant still needs attention, even if the parent has an **In schema** badge.

GUI changes automatically scroll the JSON editor to and highlight the affected
node's key. Bulk actions reveal the first affected node. This does not move
keyboard focus away from the tree or details controls.

The disappearing **eye** button explicitly reveals and focuses the hovered node
in JSON, independently of any multi-selection. If the node is not in the current
schema, a message explains that it must be added first; viewing never adds rules.
Validate pending JSON edits or undo them in the editor before using this navigation.

### Workspace layouts

The three icon buttons in the top toolbar select:

1. Tree on the left with its inspector underneath; JSON on the right.
2. Tree on the left, inspector on the right; JSON underneath both.
3. Tree, inspector and JSON in three columns.

Drag the divider to resize the discovery/inspector group against JSON. It is
vertical in layouts 1 and 3, and horizontal in layout 2. Layout changes keep
selection, schema history and unapplied JSON text. Narrow windows stack the
panels so controls remain usable. JSON can still be opened fullscreen.
Panels fit the available viewport; their contents scroll internally rather than
extending the page. Toolbar buttons occupy the upper action row, with Help below.
Discovery is the primary action. **Find fields**, **Show**, and **Show processed**
sit beside the collection selector. Page and review feedback share the area above
the discovery tree.

### Field actions

- **Required** accepts the observed shape and requires each selected named field.
- **Optional** accepts the shape without requiring those fields.
- **Use observed shape** accepts types/structure, but leaves named-field requiredness for
  review. For array items or shared map values there is no named-field requiredness.
- **Accept subtree (optional fields)** explicitly accepts all observed descendants
  at once, with named fields optional.

Required/Optional and **Any** appear beside a hovered or keyboard-focused row
(and remain visible on touch devices). They also appear in the right-hand panel.
The hover actions apply to the **current selection**, even when a different row
is hovered. With no selection, they act on the hovered field. Their tooltips show
the target scope. They do not query the database; Required/Optional need one click,
and Any confirms replacement of named keys. A batch is one Undo step.
**Show processed is on by default**, keeping finished nodes visible and dimmed.
Turn it off to hide completed values. An object or map stays pending until all
its nested values are reviewed; reviewing the container alone never hides its
unfinished children. **Review again** returns selected fields and their descendants
to the queue. Undo/Redo restores review progress
alongside the schema. Completion means the observed shape was reviewed, not that
sampling proved complete coverage or future requiredness.

### Arbitrary tags with a shared shape

Keep `TD` as **Named fields** when `CP`, `Strike`, etc. are a known set of optional
fields. For `RhoDetails.OpeningRho`, select an observed tag such as `XAU_LIBOR`
(or clear the selection and hover that tag), then choose **Any**. This applies to *all sibling tags*, not
just that spelling. Alternatively, select several object containers and use
**Objects -> any-key maps**.

Confirm once: observed tag names are replaced by one **\*** value shape.
The tree expands that shared shape in place, pooling evidence from the tags.
`Ccy`, `CurveType`, optional `CurveName`, and `Data` remain named fields below it.
Their presence counts are relative to the pooled value objects. Individual tag
spellings disappear immediately, but the shared object stays pending until its
nested fields are reviewed. The same operation works at any deeper level,
including maps inside array items or another map.

The native schema uses `additionalProperties` containing a schema, for example:

```json
{
  "bsonType": "object",
  "additionalProperties": {
    "bsonType": "object",
    "properties": {
      "Ccy": { "bsonType": "string" },
      "CurveType": { "bsonType": "string" },
      "Data": { "bsonType": "object" }
    }
  }
}
```

Changing a level to a map replaces its named-key rules and required-key list;
the standard **Any tag → \*** confirmation dialog makes this explicit and Undo
restores them. Cancel closes the dialog without changing the schema. Advanced dependency,
pattern or composition rules must be resolved first rather than silently lost.
Later scans recognize authored map shapes and pool keys *before* applying path
budgets, so new tags do not each consume another copy of the value hierarchy.
If an initial scan was truncated by many tags, map the appropriate level and
rescan to recover the shared shape with the same bounded resources.

Missing fields are counted relative to eligible parent objects. Array items are
counted as item instances. Missing, null, empty arrays and unknown item types are
different. Observed presence does not establish a future required-field rule.
Value retention is off by default. Optional enum candidates are short, bounded
scalar values and remain suggestions.

## Selected-node details

Click a node name for a single selection; check several nodes for group editing.
One **Node details** panel on the right shows the full selected paths, observation
counts, review actions and a structured schema editor. The panel remains available
after a completed node is hidden from the tree.

For group edits, only identical rules are initially shown. Adding, editing or
removing a rule applies that change to every selected node as one undoable
transaction, without replacing their other differing constraints. Select
independent nodes (not a parent and its descendant) for shared rule editing.
Required/Optional preserve types already edited in details; **Use observed shape**
explicitly reapplies inferred types. Selecting nodes alone never changes the schema.

The details editor supports all
documented MongoDB `$jsonSchema` keywords:

- `bsonType`, `type`, `title`, `description`;
- `properties`, `required`, `patternProperties`, `additionalProperties`,
  `minProperties`, `maxProperties`, `dependencies`;
- `items` (shared schema or positional tuple), `additionalItems`, `minItems`,
  `maxItems`, `uniqueItems`;
- `minLength`, `maxLength`, `pattern`;
- `minimum`, `maximum`, `exclusiveMinimum`, `exclusiveMaximum`, `multipleOf`;
- `enum`, `allOf`, `anyOf`, `oneOf`, `not`.

Choose a **Schema element**, add it, expand the keyword, then edit its structured value.
Property maps have named-field addition; composition arrays have subschema
addition. **Change representation / advanced** explicitly replaces a value,
for example changing `items` from an object to an array for a tuple. Undo restores
removed children. When renaming fields in structured values, update any corresponding
required lists and dependencies explicitly.

The type picker includes all BSON schema aliases, including deprecated types.
Unconstrained `{}` is not implicitly object. Optional and nullable are separate:
`required` belongs to the parent; `null` is an allowed type. `oneOf` means exactly
one matching branch. BSON dates differ from timestamps, string patterns differ
from stored regex values, and `binData` does not enforce a binary subtype.

Enums have a recursive typed BSON value builder. Int64 and Decimal128 inputs are
exact, not converted through double precision. Special literals expose their
Canonical Extended JSON fields as structured controls. Stored JavaScript is
never executed.

## Schema JSON

The standalone visual schema editor and split view have been replaced by a single
syntax-highlighted **Schema JSON** editor using the application's existing code
control. It shares the BSON-preserving model with the tree details panel.
JSON uses Canonical Extended JSON where exact BSON literals require it.
**Validate** checks typed JSON and adopts it as the working schema draft. It does
not save metadata, scan documents or change MongoDB validation. Success and errors
appear in the shared message pane above the discovery tree, including when the JSON
is unchanged. Use the editor's
undo command to revert typed edits. Invalid/duplicate source keeps the last valid
model and pending source; tree/detail mutations are paused until source is validated
or the edits are undone.
Invalid GUI inputs block saving/validation until repaired or explicitly discarded.
Undo/redo is bounded to 40 edits. Fullscreen retains the draft; Escape exits.

Generic JSON Schema entered in the editor retains unknown keywords and local references as
structured values. They are not silently converted to MongoDB rules. In particular
`$ref`, `$defs`, `const`, `format` and `$schema` may be present in generic schemas
but are not native MongoDB `$jsonSchema` elements. Compatibility diagnostics block
native validation/deployment until explicitly resolved. Recursive references are
preserved, not expanded or approximated.

## Test and persist separately

**Validate current schema** uses the target server's `$jsonSchema` semantics.
It counts tested/invalid documents and returns at most 20 invalid identities,
not entire documents or per-keyword explanations. Sample validation draws a new
sample and may differ from discovery. Full validation uses the selected scope
and server timeout; observation document/byte budgets do not bound that query.
An interrupted query is never reported as a successful validation.

Copy schema JSON from the editor to keep unpublished work outside the current page.
The editor supports up to 2 MB of UTF-8 source, including canonical formatting.
No collection is created by reading a schema.

**Publish Meta**, in the top toolbar, requires WriteAccess, the existing task/ticket
gate, confirmation and audited command execution. It saves `_id: "VisualSchema"`
in the collection's `-Meta` collection (or the same collection if already a
`-Meta` collection). A revision check prevents overwriting another user's changes.
Published schemas load automatically when selecting a collection. Metadata collections disabled by
configuration cannot be published.

Native metadata is intentionally separate from legacy `_id: "Schema"` used by
JSON document validation, whose generic JSON normalization cannot validate every BSON rule.
Publishing does not change legacy document validation or enforce server validation.

**Use!**, in the top toolbar, opens a separate server-validator dialog and requires
AdminAccess. Opening it only reads collection options; closing without confirming
makes no server changes. Inspect existing options, the exact `collMod` command, validation level and
validation action, then explicitly confirm and pass the task gate. Compound or
non-schema validators and encrypted collection validators are blocked instead of
overwritten. Collection options are rechecked before execution; this check is
not an atomic lock against other administrators. MongoDB remains authoritative
for target-version keyword and rule semantics.

Deployment does not fix existing documents or retrospectively validate them.
No new schema language or third-party dependency is needed.
