# Visual aggregation editor

**Aggregation** (`/user/aggregate`) always uses the visual editor. The former
`/user/afh` page and editor-switch button have been removed. Run, Explain and
result tabs remain available. The visual presentation starts in AFH; the **JSON**
button changes presentation, not the page's stored JSON query format.
**Copy** exports the selected mode, including valid pending stage edits.
**Paste** accepts either a JSON pipeline or an AFH script and converts it into
the current mode; it explicitly replaces the pipeline, including disabled stages.
Invalid input leaves the current draft unchanged and displays an error.
**Format** formats the selected mode while retaining disabled stages and nested
metadata. Paste and Format preserve symbolic parameters in predicates and field
lists without requiring their values. The editor fills the results panel's height,
including its tab bar; result content retains the former AFH viewport height (`100vh - 178px`).
The selected AFH/JSON toolbar button is highlighted in orange.
Date comparisons use native AFH function calls, for example
`WHERE COB == date("2026-12-01T00:00:00Z")`, rather than raw Extended JSON.
The same selection controls stage cards, the selected stage's highlighted editor,
and generated pipeline source. Pending source edits are converted rather than
discarded when switching; invalid drafts block the switch with an explicit error.

In Pivot's Custom query settings, **Visual Editor** opens a separate draft dialog.
**Use changes** applies the query in the selected AFH/JSON syntax, even if no
stages were edited, and updates the Pivot type to match. The text editor inside
the dialog uses that same selection. **Cancel** leaves the Pivot unchanged.
A draft cannot overwrite a query or selection changed while the dialog was open.
Non-MongoDB providers retain their text editor.

Saved JSON pivots open directly as visual stages; AFH conversion is not required.
Line/block comments, trailing commas supported by the BSON reader and unresolved
Pivot placeholders are retained in the saved source. Comments are removed only
from the parsing/execution copy, without modifying quoted strings or BSON types.
If source cannot be imported, the dialog reports the error in visual mode; select
Text Editor explicitly to repair it. Conflicting disabled-stage metadata requires
an explicit choice of the retained draft or current query.

## Authoring

- Add stages from the searchable palette. Drag their handles to an insertion
  target to reorder them or move them into lookup, facet or union containers.
  Up/Down arrow buttons and the selected card's move-to-container control are keyboard alternatives.
  Move, duplicate and delete actions use icon-only buttons with tooltips and accessible names.
  Cycles and invalid stage moves are rejected without changing the draft.
- Toggle stages off to bypass them without deleting them. Duplicate, delete,
  Undo and Redo operate on the visual draft, including nested stages.
- Select a stage to edit its complete source with the existing AFH/JSON
  syntax-highlighted editor. Its editing area is twice the height of readonly
  stage sources, with an orange contrast border derived from the Night palette.
  Long readonly stage sources scroll inside their cards instead of overlapping adjacent stages.
  Edits apply automatically after a 600 ms typing pause; no Apply button is needed.
  Invalid drafts keep the last valid stage, retain the selection and show an error. Pending stage edits
  are also applied before accepting the dialog, switching to text or running.
  Nested pipelines remain in their own stage containers.
- The stage library groups all grammar-supported stages into **Filter & order**,
  **Shape & calculate**, **Join & branch**, **Search & ranking**, **Sources & streams**,
  **Diagnostics**, **Output**, and **Advanced**. Stage entries and pipeline cards show
  AFH names alongside muted MongoDB operator names, sharing one line when space
  permits and wrapping in narrower columns. The JSON name stays aligned right
  on either line.
  Search matches either name or a group.
  Write and streaming stages can be authored, but remain blocked from stage previews.
  Insertion respects stage placement and source requirements: for example, DOCUMENTS
  needs collectionless input or an eligible nested pipeline, and database diagnostics
  cannot run against a collection source.
- The stage library, pipeline and right reference column scroll independently.
  The right column shows short syntax help followed by **Fields entering selection**.
- Field suggestions combine bounded discovery, declared Pivot metadata, stage
  shape inference and output examples. They are hints, not schema validation:
  fields absent from examples can still be entered manually.
- Unexpanded `[NAME]` parameters are not errors: discovery can still use metadata,
  inferred shapes and sampled fields. Only actual syntax or execution failures
  are reported, including parameters the host cannot resolve when running a preview.
- Source/template import explicitly replaces the pipeline, including disabled
  stages; Undo restores it. When separately edited text conflicts with retained
  disabled stages, restore that text or use the explicit new-pipeline import
  action rather than silently losing metadata.
- Use Fullscreen for more space, and Escape to leave fullscreen.

Disabled stages are saved separately from executable enabled-stage text:
`CustomQueryEditorState` in Pivot definitions and optional local-storage editor
state on the Aggregation page. Existing text-only definitions remain supported.
Unchanged mode switches retain the live visual undo history.

## Placeholders and source fidelity

`[NAME]` parameters are grammar-recognized template nodes in both AFH and JSON,
not comments or text appended to another expression. Names begin with an
uppercase letter or underscore and contain uppercase letters, digits and
underscores. Quoted lookalikes and ordinary comments are not expanded.

Pivot previews reuse the existing provider preprocessing for `[KEYS]`,
`[KEYS_PRESERVE]`, `[KEYS_FROM_ID_TO_ROOT]` and `[EXTRA_FILTER]`. Arbitrary tokens
remain editable/exportable, but affected previews require a host that resolves
them. The standalone Aggregation page does not invent placeholder values. Disabled fragments
are not executed. Resolved values are never written back into saved templates.

Conversion preserves parameter occurrence order and logical scope. JSON `$and`
and `$or` predicates become native AFH `AND` and `OR`, with parentheses retaining
grouping; singleton logical wrappers collapse to their predicate. Parameters in
field lists, values, arrays, expressions and nested pipelines retain their
positions; they are not extracted into trailing filter comments.
For example, `{"$match":{"$and":[[EXTRA_FILTER]]}}` becomes:

```text
WHERE [EXTRA_FILTER]
```

Here `[EXTRA_FILTER]` supplies the entire predicate. Execution resolves it to the
combined Pivot, drilldown and additional filter, or `{}` when none is present,
without saving expanded values.

Representable JSON key templates convert to executable native AFH `PROJECT` and
`GROUP BY` stages with `[KEYS]`, `[KEYS_PRESERVE]` or
`[KEYS_FROM_ID_TO_ROOT]` at their field-list positions. These slots expand
as JSON object members, preserving exact key mappings, dotted names and empty
key lists. For example:

```text
PROJECT
  $RhoDetails.k AS Type,
  objectToArray($RhoDetails.v) AS Data,
  [KEYS]
```

Stage headings follow the selected syntax (`WHERE`/`PROJECT` in AFH,
`$match`/`$project` in JSON).

The selected stage editor and generated source use this same executable AFH, not a separate
display-only approximation. Same-field reference projections use explicit
parenthesized aliases to retain their JSON meaning, including dotted paths.
Conversion back to JSON preserves the parameters without resolving their values.
Unsupported native shapes retain `DO { ... }` with bare JSON tokens.
Parameters in literal-only positions (such as limit counts, sort directions and
unwind paths) also retain complete `DO` source until resolved; conversion does
not coerce them into invalid literal values. Unary function parameters such as
`sum([VALUE])` retain their value role rather than becoming named arguments.
JSON and AFH share parameter tokenization and Pivot expansion semantics. Unknown
names can be edited and converted without adding name-specific conversion rules;
execution reports unsupported parameters explicitly.
AFH-to-JSON execution is implemented in the shared Pivot core, so service hosts
do not need the web application's converter registration. Repeated JSON/AFH
conversions retain the pipeline's semantics. Generation and field-mapping errors
are propagated rather than replaced with empty JSON and a misleading BSON error.

Existing legacy AFH `/*[NAME]*/` parameters retain their execution behavior, but
conversion never creates them or silently reinterprets them. To convert a legacy
comment template, explicitly replace its comments with bare parameters in their
intended positions. Earlier `JSON [KEYS]` field slots and inline filter comments
remain executable for compatibility.

If AFH formatting cannot retain the full BSON semantics, the editor uses a
complete `DO` stage or displays the original source with a conversion explanation.
Unresolved fragments that cannot be converted losslessly stay in their original
syntax. Export errors must be resolved before switching host editors or applying
a Pivot draft.

## Stage examples

Select **Show output** below a stage to run the enabled pipeline through that
point. Only expanded outputs run automatically. Edits cancel invalidated work
immediately and debounce replacement execution by **600 ms**; authoring remains
available. Pause/Resume, Refresh expanded and Cancel previews give manual control.
Switching to the host text editor or closing the dialog cancels background work.

The default is **3 documents**, adjustable from **1 to 10**. A preview-only limit
is appended after the selected prefix, with one extra result used only to detect
whether more exist. It is not inserted before user stages. Examples are separate
executions against live data, not a consistent shared trace or a full result count.

Outputs use independently scrollable, 280px-high panels. Server-built display
trees cap payload at 128 KiB per stage and approximately 1,000 nodes, distribute
the budget across documents, cap depth and children, and page displayed children
in groups of 50. Long strings have bounded expandable chunks. Truncation notices
are explicit and never modify the query. At most 16 stage results are cached.

Previews use a server timeout of at most 5 seconds (or a stricter page timeout),
small cursor batches, cancellation and a per-document read cap. Writes and change
streams are rejected, including nested/raw forms. Field discovery separately
samples up to 50 documents and bounds field traversal and suggestions.

Facet and lookup branch examples preserve the enclosing pipeline and lookup
bindings, then extract nested output from example parent documents. Unsupported
contextual forms, including union branch previews, show an error instead of
running the branch against a different source; inspect the enclosing output.

These are display/result bounds, not scan limits. Blocking stages can still be
expensive, and the MongoDB driver can materialize an entire large BSON document
before the bounded display tree is constructed.
