# GEO: retrieve by distance

## Syntax diagram

```mermaid
flowchart LR
    start([Start]) --> geo["GEO NEAR point-json or coordinate-array"] --> distanceChoice{Continue}
    distanceChoice --> distance["DISTANCE AS field"] --> keyChoice{Continue}
    distanceChoice --> keyChoice
    keyChoice --> key["KEY field"] --> minChoice{Continue}
    keyChoice --> minChoice
    minChoice --> min["MIN number"] --> maxChoice{Continue}
    minChoice --> maxChoice
    maxChoice --> max["MAX number"] --> sphericalChoice{Continue}
    maxChoice --> sphericalChoice
    sphericalChoice --> spherical["SPHERICAL true or false"] --> queryChoice{Continue}
    sphericalChoice --> queryChoice
    queryChoice --> query["QUERY query-json-object"] --> finish([End])
    queryChoice --> finish
```

## Overview

GEO NEAR returns documents ordered by distance from a point. It maps to
`$geoNear` and requires an appropriate geospatial index. It must be the first
stage of its pipeline where MongoDB permits it.

Coordinates, units, and distance calculations depend on the coordinate model
and server semantics. For GeoJSON points, coordinates are longitude then
latitude. Do not assume the same units for all legacy coordinate forms.

## Syntax and MongoDB mapping

Clauses map directly: the initial JSON becomes `near`; DISTANCE AS becomes
`distanceField`; KEY becomes `key`; MIN/MAX become `minDistance`/`maxDistance`;
SPHERICAL becomes `spherical`; QUERY becomes `query`.

Optional clauses follow the order shown. Distance-field requirements vary by
version and collection type. QUERY is raw query JSON. Additional top-level
options such as `distanceMultiplier` can use OPTIONS.

## Usage examples

| AFH | MongoDB JSON |
|---|---|
| `GEO NEAR {"type":"Point","coordinates":[-0.12,51.5]} DISTANCE AS distance KEY location MAX 5000 SPHERICAL true QUERY {"active":true}` | `{"$geoNear":{"near":{"type":"Point","coordinates":[-0.12,51.5]},"distanceField":"distance","key":"location","maxDistance":5000,"spherical":true,"query":{"active":true}}}` |
| `GEO NEAR {"type":"Point","coordinates":[0,0]} DISTANCE AS kilometers OPTIONS {"distanceMultiplier":0.001}` | `{"$geoNear":{"near":{"type":"Point","coordinates":[0,0]},"distanceField":"kilometers","distanceMultiplier":0.001}}` |

[Contents](afh-contents.md) | [WHERE](afh-where.md) | [Execution](afh-execution.md)
