# INSPECT: statistics and diagnostic sources

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> inspect["INSPECT"]
    inspect --> collection["COLLECTION"] --> options["json-object"] --> finish([End])
    inspect --> indexes["INDEXES"] --> empty["{}"] --> finish
    inspect --> plan["PLAN CACHE"] --> options
    inspect --> operations["OPERATIONS"] --> options
    inspect --> sessions["SESSIONS"] --> options
    inspect --> local["LOCAL SESSIONS"] --> options
    inspect --> search["SEARCH INDEXES"] --> options
    inspect --> catalog["CLUSTER CATALOG"] --> options
    inspect --> sampled["SAMPLED QUERIES"] --> options
    inspect --> settings["QUERY SETTINGS"] --> options
    inspect --> stats["QUERY STATS"] --> options
    inspect --> distribution["SHARDED DISTRIBUTION"] --> empty
```

## Overview

INSPECT groups diagnostic aggregation sources under one readable keyword.
Each form retains its own MongoDB stage identity and raw JSON options. These
sources return server statistics or administrative records rather than ordinary
application documents.

Scope, privileges, topology, and version eligibility differ by form. Diagnostic
output can include user names, query text, collection metadata, and other
sensitive data. Do not automatically publish or persist it as routine telemetry.

## Syntax and MongoDB mapping

`INSPECT <variant> <json-object>` maps to the discriminator in the examples
below. All variants are first-stage sources under local validation.
INDEXES and SHARDED DISTRIBUTION require `{}`, including any OPTIONS additions.
Other option bodies are preserved, not reinterpreted as AFH expressions.

Collection-oriented forms use an ordinary FROM declaration. Database-level
forms use `FROM DATABASE "..."`; that source context is not encoded by the
stage JSON alone.

## Usage examples

### Collection statistics: `$collStats`

Statistics can be returned per shard or host; AFH does not aggregate those rows
into an invented cluster total.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT COLLECTION {"storageStats":{"scale":1024}}` | `{"$collStats":{"storageStats":{"scale":1024}}}` |

### Index usage: `$indexStats`

Usage counters reflect server/node-local observations and reset behavior, not
a permanent global audit.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT INDEXES {}` | `{"$indexStats":{}}` |

### Cached plans: `$planCacheStats`

Plan-cache details and supported options vary by server version. Treat the
returned schema as diagnostic output, not a business-data contract.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT PLAN CACHE {}` | `{"$planCacheStats":{}}` |

### Operations: `$currentOp`

Use the admin database and appropriate privileges. `allUsers` changes visibility
requirements; it does not bypass authorization.

| AFH | MongoDB JSON |
|---|---|
| `FROM DATABASE "admin" PIPELINE { INSPECT OPERATIONS {"allUsers":false} }` | `[{"$currentOp":{"allUsers":false}}]` |

### Persisted sessions: `$listSessions`

MongoDB's documented source is the `system.sessions` collection in the `config`
database, not an ordinary admin database aggregation. The current local
validator incorrectly classifies this stage as database/admin-scoped. Conversion
is available, but this validation mismatch remains a limitation; do not change
the MongoDB command scope to satisfy it.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT SESSIONS {"allUsers":false}` | `{"$listSessions":{"allUsers":false}}` |

### Local session cache: `$listLocalSessions`

This database-level source observes locally cached logical sessions. Results can
differ from persisted sessions and from active operations.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT LOCAL SESSIONS {"allUsers":false}` | `{"$listLocalSessions":{"allUsers":false}}` |

### Search index definitions: `$listSearchIndexes`

This collection-scoped source requires the deployment's Search index-management
interface. These are not ordinary B-tree index usage records.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT SEARCH INDEXES {"name":"embeddings"}` | `{"$listSearchIndexes":{"name":"embeddings"}}` |

### Deployment catalog: `$listClusterCatalog`

Use the supported administrative database context and topology. Preserve the
server's catalog output rather than promising a fixed schema.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT CLUSTER CATALOG {}` | `{"$listClusterCatalog":{}}` |

### Sampled query records: `$listSampledQueries`

Requires query-analyzer support and privileges in the documented administrative
context. Query samples can contain sensitive literal values.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT SAMPLED QUERIES {"namespace":"risk.trades"}` | `{"$listSampledQueries":{"namespace":"risk.trades"}}` |

### Query-shape settings: `$querySettings`

Reads configured settings in the required administrative context. This form does
not issue `setQuerySettings` or `removeQuerySettings` commands.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT QUERY SETTINGS {"showDebugQueryShape":false}` | `{"$querySettings":{"showDebugQueryShape":false}}` |

### Runtime telemetry: `$queryStats`

Treat this interface and its output as experimental/version-sensitive. MongoDB
warns that its interface is not stable; avoid strong output-schema promises.

| AFH | MongoDB JSON |
|---|---|
| `INSPECT QUERY STATS {}` | `{"$queryStats":{}}` |

### Sharded distribution: `$shardedDataDistribution`

Requires a supported sharded administrative deployment. Distribution information
does not prove workload balance or query performance.

| AFH | MongoDB JSON |
|---|---|
| `FROM DATABASE "admin" PIPELINE { INSPECT SHARDED DISTRIBUTION {} }` | `[{"$shardedDataDistribution":{}}]` |

> **Execution:** database-level forms are not run by the collection-only preview.
> Local validation is incomplete and is not server capability discovery.
> Check the [MongoDB stage catalog](https://www.mongodb.com/docs/manual/reference/operator/aggregation-pipeline/)
> for the target version's scope and privileges.

[Contents](afh-contents.md) | [FROM](afh-from.md) | [Execution](afh-execution.md)
