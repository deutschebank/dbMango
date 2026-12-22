# AFH worked pipelines

[Contents](afh-contents.md) | [Syntax](afh-syntax.md) | [Execution](afh-execution.md)

These examples follow data through multiple stages. The AFH blocks are formatted
for reading; the tables show the same complete pipelines beside their JSON.
The source collection is not part of the JSON array. Examples demonstrate
conversion, not a live-server verification of every deployment.

## Daily desk totals

Filter the source population, accumulate by desk and book, flatten the key,
and choose the largest totals. After GROUP, the original Desk and Book fields
are no longer top-level fields, so REPLACE reads them from `_id`.

```text
FROM "trades" PIPELINE {
  WHERE active == true
  GROUP BY Desk, Book
    LET sum(ifNull(amount, 0.0)) AS Total,
        sum(1) AS Trades
  REPLACE $_id.Desk AS Desk, $_id.Book AS Book, Total, Trades
  SORT BY Total DESC, Desk ASC, Book ASC
  LIMIT 20
}
```

| AFH | MongoDB JSON |
|---|---|
| `FROM "trades" PIPELINE { WHERE active == true GROUP BY Desk, Book LET sum(ifNull(amount, 0.0)) AS Total, sum(1) AS Trades REPLACE $_id.Desk AS Desk, $_id.Book AS Book, Total, Trades SORT BY Total DESC, Desk ASC, Book ASC LIMIT 20 }` | `[{"$match":{"active":{"$eq":true}}},{"$group":{"_id":{"Desk":"$Desk","Book":"$Book"},"Total":{"$sum":{"$ifNull":["$amount",0.0]}},"Trades":{"$sum":1}}},{"$replaceWith":{"Desk":"$_id.Desk","Book":"$_id.Book","Total":"$Total","Trades":"$Trades"}},{"$sort":{"Total":-1,"Desk":1,"Book":1}},{"$limit":20}]` |

Use [GROUP](afh-group.md) for accumulations, [REPLACE](afh-replace.md) to define
the entire output document, and [SORT](afh-sort.md) before [LIMIT](afh-limit.md).
This replacement deliberately omits `_id`.

## Paged report with an independent total

Apply the shared filter once. One facet branch counts the whole filtered
population; the other orders and paginates it.

```text
FROM "trades" PIPELINE {
  WHERE Desk == "FX"
  FACET
    totals PIPELINE { COUNT AS total },
    items PIPELINE {
      SORT BY COB DESC, _id ASC
      SKIP 20
      LIMIT 10
      PROJECT COB, Desk, amount
    }
}
```

| AFH | MongoDB JSON |
|---|---|
| `FROM "trades" PIPELINE { WHERE Desk == "FX" FACET totals PIPELINE { COUNT AS total }, items PIPELINE { SORT BY COB DESC, _id ASC SKIP 20 LIMIT 10 PROJECT COB, Desk, amount } }` | `[{"$match":{"Desk":"FX"}},{"$facet":{"totals":[{"$count":"total"}],"items":[{"$sort":{"COB":-1,"_id":1}},{"$skip":20},{"$limit":10},{"$project":{"COB":1,"Desk":1,"amount":1}}]}}]` |

The output contains `totals` and `items` arrays. For empty input, `$count`
does not manufacture a zero row; consumers should handle an empty totals array.
See [FACET](afh-facet.md) for resource and nested-stage restrictions.

## Dynamic keys to trade-activity totals

Suppose `TaAttributionByStructureId` is a document keyed by structure ID.
`objectToArray` exposes each dynamic key as `k` and its value as `v`. UNWIND
then creates rows that GROUP can summarize. Names containing spaces use
quoted aliases and single-quoted field references.

```text
FROM "attribution" PIPELINE {
  WHERE COB IS {"$eq":{"$date":"2026-10-29T00:00:00Z"}}
  PROJECT Desk, Book,
    objectToArray(TaAttributionByStructureId) AS data
  UNWIND data
  GROUP BY Desk, Book, $data.k AS TAStructureID
    LET sum(ifNull($data.v.New.Value, 0.0)) AS "TA New",
        sum(ifNull($data.v.Economic.Value, 0.0)) AS "TA Economic"
  SET 'TA New' + 'TA Economic' AS TradeActivityImpact
  REPLACE _id, TradeActivityImpact, 'TA New', 'TA Economic'
}
```

| AFH | MongoDB JSON |
|---|---|
| `FROM "attribution" PIPELINE { WHERE COB IS {"$eq":{"$date":"2026-10-29T00:00:00Z"}} PROJECT Desk, Book, objectToArray(TaAttributionByStructureId) AS data UNWIND data GROUP BY Desk, Book, $data.k AS TAStructureID LET sum(ifNull($data.v.New.Value, 0.0)) AS "TA New", sum(ifNull($data.v.Economic.Value, 0.0)) AS "TA Economic" SET 'TA New' + 'TA Economic' AS TradeActivityImpact REPLACE _id, TradeActivityImpact, 'TA New', 'TA Economic' }` | `[{"$match":{"COB":{"$eq":{"$date":"2026-10-29T00:00:00Z"}}}},{"$project":{"Desk":1,"Book":1,"data":{"$objectToArray":"$TaAttributionByStructureId"}}},{"$unwind":{"path":"$data"}},{"$group":{"_id":{"Desk":"$Desk","Book":"$Book","TAStructureID":"$data.k"},"TA New":{"$sum":{"$ifNull":["$data.v.New.Value",0.0]}},"TA Economic":{"$sum":{"$ifNull":["$data.v.Economic.Value",0.0]}}}},{"$set":{"TradeActivityImpact":{"$add":["$TA New","$TA Economic"]}}},{"$replaceWith":{"_id":"$_id","TradeActivityImpact":"$TradeActivityImpact","TA New":"$TA New","TA Economic":"$TA Economic"}}]` |

The date document is preserved Extended JSON, not an AFH date literal; confirm
the consuming driver's BSON conversion. Add the other activity categories using
the same accumulator pattern. Keeping the final `_id` as an ordinary field
retains the compound group key without rebuilding it.

## Attach market data and replace the root

A common risk-report pattern builds a compound identifier, aggregates values,
joins market data by a curve key, and promotes an enriched key document to root.
UNWIND below deliberately removes rows without a matching Market result.

```text
FROM "risk" PIPELINE {
  GROUP BY CurveKey, CcyPair
    LET sum(Value) AS Value
  JOIN "PnL-Market" AS Market ON $_id.CurveKey == _id
  UNWIND Market
  SET $Market.Opening AS "_id.OpeningCurve",
      Value AS "_id.Value"
  REPLACE ROOT WITH _id
  SORT BY CcyPair ASC, CurveKey ASC
}
```

| AFH | MongoDB JSON |
|---|---|
| `FROM "risk" PIPELINE { GROUP BY CurveKey, CcyPair LET sum(Value) AS Value JOIN "PnL-Market" AS Market ON $_id.CurveKey == _id UNWIND Market SET $Market.Opening AS "_id.OpeningCurve", Value AS "_id.Value" REPLACE ROOT WITH _id SORT BY CcyPair ASC, CurveKey ASC }` | `[{"$group":{"_id":{"CurveKey":"$CurveKey","CcyPair":"$CcyPair"},"Value":{"$sum":"$Value"}}},{"$lookup":{"from":"PnL-Market","as":"Market","localField":"_id.CurveKey","foreignField":"_id"}},{"$unwind":{"path":"$Market"}},{"$set":{"_id.OpeningCurve":"$Market.Opening","_id.Value":"$Value"}},{"$replaceRoot":{"newRoot":"$_id"}},{"$sort":{"CcyPair":1,"CurveKey":1}}]` |

For left-join-style retention, consider `PRESERVE EMPTY true` and explicitly
handle missing market values. See [JOIN](afh-join.md) and [UNWIND](afh-unwind.md).

## Fill a sequence and calculate a running total

Start with sparse numeric ticks. DENSIFY creates missing rows; FILL supplies
zero amount values; WINDOW computes a running sum. The final SORT makes the
display order explicit.

```text
FROM DOCUMENTS [{"tick":1,"amount":5},{"tick":3,"amount":7}] PIPELINE {
  DENSIFY tick STEP 1 BOUNDS [1, 4]
  FILL SORT BY tick ASC OUTPUT { VALUE 0 AS amount }
  WINDOW SORT BY tick ASC OUTPUT {
    sum(amount) AS runningTotal OVER DOCUMENTS [UNBOUNDED, CURRENT]
  }
  SORT BY tick ASC
}
```

| AFH | MongoDB JSON |
|---|---|
| `FROM DOCUMENTS [{"tick":1,"amount":5},{"tick":3,"amount":7}] PIPELINE { DENSIFY tick STEP 1 BOUNDS [1, 4] FILL SORT BY tick ASC OUTPUT { VALUE 0 AS amount } WINDOW SORT BY tick ASC OUTPUT { sum(amount) AS runningTotal OVER DOCUMENTS [UNBOUNDED, CURRENT] } SORT BY tick ASC }` | `[{"$documents":[{"tick":1,"amount":5},{"tick":3,"amount":7}]},{"$densify":{"field":"tick","range":{"step":1,"bounds":[1,4]}}},{"$fill":{"sortBy":{"tick":1},"output":{"amount":{"value":0}}}},{"$setWindowFields":{"sortBy":{"tick":1},"output":{"runningTotal":{"$sum":"$amount","window":{"documents":["unbounded","current"]}}}}},{"$sort":{"tick":1}}]` |

The intended numeric result has ticks 1, 2, 3 with amounts 5, 0, 7 and running
totals 5, 5, 12. This is a collectionless command example, not a pipeline the
current collection-only preview will execute. Verify server support for the
combined stages before running it.

## Search, then project metadata

Search bodies stay raw JSON while ordinary output shaping uses AFH.
The score expression is metadata, not an existing document field.

| AFH | MongoDB JSON |
|---|---|
| `FROM "trades" PIPELINE { SEARCH {"index":"trades","text":{"path":"description","query":"swap"}} PROJECT description, JSON {"$meta":"searchScore"} AS score LIMIT 10 }` | `[{"$search":{"index":"trades","text":{"path":"description","query":"swap"}}},{"$project":{"description":1,"score":{"$meta":"searchScore"}}},{"$limit":10}]` |

This requires a suitable Search deployment and index. See [SEARCH](afh-search.md)
and [execution](afh-execution.md) for capabilities and restrictions.

[Contents](afh-contents.md) | [Execution](afh-execution.md) | [API](afh-api.md)
