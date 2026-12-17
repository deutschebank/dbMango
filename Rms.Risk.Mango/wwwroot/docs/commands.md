# MongoDB command workspace

Open **Commands** from the User or Admin menu. Search by task name or MongoDB
command name. Selecting a task never executes it.

The workspace provides guided collection, index, diagnostic, replication,
sharding and maintenance tasks. CRUD, Find/count/Explain, Aggregate and native
user/role management remain on their existing pages: the workspace and full
catalogue link to those pages rather than duplicating their forms.

**Browse** and **Find** also expose **Collection actions**, which open the same
workspace with the collection and command selected.

## Availability and older servers

Availability is discovered independently on each connection. Refresh it after
server upgrades or permission changes. A discovery failure is shown explicitly
and execution stays disabled until discovery succeeds.

Command presence does not guarantee MongoDB privileges, FCV, storage-engine or
topology compatibility. The server remains authoritative and reports failures.
Router tasks require a confirmed mongos connection; member tasks require a
confirmed non-router endpoint or an explicitly configured shard connection.
The installed MongoDB driver must itself support the server's wire protocol.

Optional guided fields are omitted when blank, rather than sent as false, zero
or null. Time-series creation uses the MongoDB 5.0 baseline options and requires
a confirmed version. Collection-validation settings require MongoDB 3.2.
Compaction does not submit newer dry-run/free-space options to older servers.

The full server catalogue distinguishes:

- Guided tasks.
- Operations covered by an existing dbMango page.
- Driver-managed protocol/session operations.
- Internal/restricted commands.
- Commands not yet implemented as a guided GUI (expert Shell only).

The catalogue is an inventory of the current server, not a promise that every
command is appropriate or safe to expose as a general-purpose form.

## Execution and safety

Review the command preview and target before executing. Command controls retain
their drafts when switching tasks, but connection changes clear them.
Read/write/admin policies are rechecked after review. Operations requiring an
implementation ticket continue through the existing task-window and audited
execution services. Destructive new tasks require the exact target name.

New state-changing member/router tasks are disabled by default. A deployment
administrator can opt in using:

```json
{
  "DbMangoSettings": {
    "EnableExpertCommandTasks": true
  }
}
```

This setting does not grant admin access, enable forbidden direct connections,
or bypass task/audit checks. The existing command components retain their
existing policy requirements.

The request timeout is local. Cancellation, timeout or disconnect is not proof
that a server operation stopped, failed or rolled back. Verify server state
before retrying; the workspace does not automatically retry mutations.

Raw cursor responses are labelled **first batch** when the cursor remains open.
Do not treat such a response as a complete listing. Use the existing data
browsing/export workflows for large result sets.

## Layout

Desktop uses searchable task navigation and a focused task panel. Below 768 px,
navigation and task content stack; collapse the task list for more space.
JSON and response panes scroll independently rather than widening the page.
Guided fields use the shared icon-labelled form controls, with syntax-highlighted
JSON editors for documents and arrays. Invalid JSON clears the executable preview;
the editors are read again immediately before execution.

Every command uses the same layout: inputs and an expandable syntax-highlighted
command preview, the execute button, then **Results** and **JSON** tabs.
**Results** is selected by default and shows useful metrics, validation issues,
warnings and concise tables rather than protocol metadata. Scalar metrics use
the same card styling as MongoDB health. Tables use the shared TableControl with
sorting, filtering and pagination. Sizes use readable
units and missing fields are not treated as zero or success. Tables show at most
50 returned items (the most recent 50 lines for server logs); the **JSON** tab
retains the complete response. An open server cursor is still a partial listing,
even when all items in its returned batch are visible.

**Database statistics** adds overall footprint, storage-utilization and per-shard
stacked-storage diagrams. Shard bars match MongoDB health: **Index used**,
**Index free**, **Storage used** and **Storage free**, with the same colours and
stacking order. Logical (uncompressed) data is not added to physical
allocation or mistaken for used disk space. Reusable MongoDB allocation is kept
separate from filesystem free space. Missing reusable-space values are marked as
allocation-only, not zero free space; supporting servers (MongoDB 5.0+) can return
them when **Include reusable storage** is enabled. Leave this option omitted on
older servers. Shard failures and incomplete coverage remain visible; distribution
percentages describe allocated storage across displayed shards only. Shards
missing collection or index allocations are omitted with a warning; those
missing a reusable-space measurement show allocation in place of used size for
that component, with an explicit notice. Known free-space measurements remain
visible. The JSON tab retains the full reply.

Links contain only task/context identifiers. Do not put credentials in command
fields, namespaces, parameter names or connection-string fields.
