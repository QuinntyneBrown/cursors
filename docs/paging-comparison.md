# Paging Architecture Comparison: Cursor-Based vs. Skip/Offset Pagination

**Requirement Trace:** L2-6.1 &rarr; L1-6 (Architecture Documentation)
**System:** Telemetry Data Platform
**Classification:** Architecture Decision Record
**Last Updated:** 2026-03-20

---

## Table of Contents

1. [Overview](#1-overview)
2. [Cursor-Based (Keyset) Pagination](#2-cursor-based-keyset-pagination)
3. [Skip/Offset Pagination](#3-skipoffset-pagination)
4. [Performance Comparison](#4-performance-comparison)
5. [Trade-offs](#5-trade-offs)
6. [Recommendations](#6-recommendations)

---

## 1. Overview

The Telemetry Data Platform ingests data points at 10 Hz across up to 500 unique telemetry identifiers, producing up to 5,000 documents per second (approximately 432 million documents per day at full capacity). Operators query this data through an Angular dashboard backed by a .NET Web API and Couchbase Server.

Two pagination strategies are implemented to provide flexibility for different query patterns:

| Strategy | Endpoint | Navigation Model |
|---|---|---|
| **Cursor-based (keyset)** | `GET /api/datapoints/cursor` | Forward-only traversal via opaque token |
| **Skip/offset** | `GET /api/datapoints/paged` | Random page access via page number |

This document provides a rigorous comparison of both approaches, with particular attention to Couchbase N1QL query execution internals and the performance implications at the data volumes characteristic of Space and Defense telemetry systems.

---

## 2. Cursor-Based (Keyset) Pagination

### 2.1 Concept

Cursor-based pagination (also known as keyset pagination or seek pagination) navigates through an ordered result set by remembering the sort key values of the last row on the current page, then using those values as a filter predicate for the next page.

Instead of saying "skip 500 rows and give me the next 100," cursor-based pagination says "give me the next 100 rows where the sort key is greater than the last value I saw."

### 2.2 Implementation in the Telemetry Data Platform

The cursor token is a Base64-encoded JSON payload containing two fields:

```json
{
  "lastUst": "2026-03-15T14:30:05.123Z",
  "lastId": "SENSOR_042::2026-03-15T14:30:05.123Z"
}
```

The corresponding N1QL query uses a compound WHERE clause to achieve deterministic ordering even when multiple documents share the same UST timestamp:

```sql
SELECT META(dp).id, dp.*
FROM `telemetry`.`_default`.`datapoints` dp
WHERE dp.uniqueIdentifier IN $identifiers
  AND dp.ust >= $startUst
  AND dp.ust <= $endUst
  AND (
    dp.ust > $lastUst
    OR (dp.ust = $lastUst AND META(dp).id > $lastId)
  )
ORDER BY dp.ust ASC, META(dp).id ASC
LIMIT $pageSizePlusOne
```

The query requests `pageSize + 1` rows. If `pageSize + 1` rows are returned, `hasMore` is true and the extra row is stripped from the result. The `nextCursor` is encoded from the last row actually returned to the client.

### 2.3 Couchbase N1QL Execution Behavior

When a composite GSI index exists on `(uniqueIdentifier, ust)`, the cursor-based query executes as an **index range scan**. The query service:

1. Performs an index seek to the position defined by `($lastUst, $lastId)`.
2. Scans forward through the index, returning only the requested number of rows.
3. Stops scanning as soon as `LIMIT` is satisfied.

This is a direct B+ tree traversal. The index service does not need to read or skip any rows preceding the cursor position. The cost is determined solely by the number of rows returned (the page size), not by the logical position within the result set.

### 2.4 Algorithmic Complexity

| Operation | Complexity |
|---|---|
| Index seek to cursor position | **O(log n)** where n = total indexed documents |
| Scan and return k rows | **O(k)** where k = page size |
| **Total per-page cost** | **O(log n + k)** |

The critical observation is that **depth within the result set has no effect on query cost**. Page 1 and page 10,000 execute with identical resource consumption, assuming constant page size.

---

## 3. Skip/Offset Pagination

### 3.1 Concept

Skip/offset pagination uses `OFFSET` and `LIMIT` clauses to select a window of rows from an ordered result set. The client requests a specific page number, and the server computes the offset as `(page - 1) * pageSize`.

This is the more traditional approach, widely used due to its simplicity and support for random page access.

### 3.2 Implementation in the Telemetry Data Platform

Two N1QL queries are executed per request:

**Count query** (for total pages):
```sql
SELECT COUNT(*) AS total
FROM `telemetry`.`_default`.`datapoints` dp
WHERE dp.uniqueIdentifier IN $identifiers
  AND dp.ust >= $startUst
  AND dp.ust <= $endUst
```

**Data query:**
```sql
SELECT META(dp).id, dp.*
FROM `telemetry`.`_default`.`datapoints` dp
WHERE dp.uniqueIdentifier IN $identifiers
  AND dp.ust >= $startUst
  AND dp.ust <= $endUst
ORDER BY dp.ust ASC, META(dp).id ASC
LIMIT $pageSize
OFFSET $offset
```

### 3.3 Couchbase N1QL Execution Behavior

The `OFFSET` clause in Couchbase N1QL (and in most database systems) does not "jump" to the offset position. The query execution engine must:

1. Perform an index scan from the beginning of the matching range.
2. Apply the ORDER BY sort (if not fully covered by the index, this involves a temporary sort buffer).
3. **Scan and discard** the first `OFFSET` rows.
4. Return the next `LIMIT` rows.

The Couchbase query engine processes the OFFSET by iterating through the result set and counting rows to skip. There is no mechanism to seek directly to row N in a general N1QL result set, even when an index is present. The index accelerates the WHERE clause and may provide pre-sorted order, but the OFFSET rows must still be fetched from the index and discarded.

Additionally, the COUNT query must scan the entire matching range to produce a total, adding further overhead proportional to the total result set size.

### 3.4 Algorithmic Complexity

| Operation | Complexity |
|---|---|
| Index scan to satisfy OFFSET | **O(offset)** = O((page - 1) * pageSize) |
| Return k rows | **O(k)** where k = page size |
| COUNT(*) query | **O(n)** where n = total matching documents |
| **Total per-page cost** | **O(n)** at deep pages (dominated by OFFSET scan + COUNT) |

At deep pages (e.g., page 1,000 with pageSize=100), the query must scan and discard 99,900 index entries before returning 100 rows. This cost grows linearly with page depth.

---

## 4. Performance Comparison

### 4.1 Asymptotic Analysis Summary

| Factor | Cursor-Based | Skip/Offset |
|---|---|---|
| **Per-page time complexity** | O(log n + k) | O(offset + k) + O(n) for COUNT |
| **Page 1 cost** | O(log n + k) | O(k) + O(n) |
| **Page P cost** | O(log n + k) | O(P * k) + O(n) |
| **Sensitivity to depth** | None | Linear degradation |
| **Sensitivity to dataset size** | Logarithmic (index seek) | Linear (COUNT must scan all matching) |

### 4.2 Couchbase-Specific Performance Factors

**Index Range Scan (Cursor):**
- The GSI index on `(uniqueIdentifier, ust)` is stored as a B+ tree.
- Keyset predicates translate directly to an index range scan start position.
- Couchbase's index service returns results in index order, eliminating the need for a query-side sort.
- Memory consumption is proportional to page size only.

**OFFSET Scan (Skip/Offset):**
- Even with a covering index, Couchbase must iterate through OFFSET entries in the index.
- Each skipped entry requires reading the index key and evaluating it against the WHERE clause.
- The COUNT(*) query triggers a full index scan of the matching range (no early termination is possible).
- At high OFFSET values, this creates measurable pressure on the index service.

**Network and Memory Overhead:**
- Cursor: The query service fetches exactly `pageSize + 1` entries from the index service.
- Offset: The query service requests `OFFSET + LIMIT` entries from the index service, discarding the first OFFSET entries locally.

### 4.3 Estimated Latency Comparison

See [docs/performance-analysis.md](performance-analysis.md) for detailed benchmark estimates at various dataset sizes and page depths.

---

## 5. Trade-offs

| Criterion | Cursor-Based (Keyset) | Skip/Offset |
|---|---|---|
| **Performance at page 1** | Excellent (~5-15ms) | Excellent (~5ms + COUNT overhead) |
| **Performance at page 1000** | Excellent (~5-15ms) | Poor (100ms-500ms+ depending on dataset size) |
| **Performance at depth P** | Constant O(log n + k) | Linear degradation O(P*k + n) |
| **Random page access** | Not supported (forward-only) | Fully supported (jump to any page) |
| **Total count availability** | Not provided (by design) | Provided via COUNT(*) query |
| **Consistency under writes** | Strong: no missed/duplicated rows on concurrent inserts | Fragile: inserts/deletes between pages cause row shifting |
| **Client state requirement** | Must store opaque cursor token | Stateless (page number only) |
| **Implementation complexity** | Moderate (cursor encode/decode, compound WHERE) | Low (simple OFFSET/LIMIT) |
| **URL shareability** | Not shareable (cursor tokens are ephemeral) | Shareable (page numbers are stable) |
| **Suitability for infinite scroll** | Natural fit ("Load More" button) | Possible but suboptimal |
| **Suitability for paginator UI** | Poor (no random page navigation) | Natural fit (mat-paginator) |
| **Memory usage (server)** | O(k) per request | O(offset + k) per request at the index service level |
| **Memory usage (client)** | Grows with appended pages (infinite scroll) | Constant (single page) |

### 5.1 Consistency Considerations

In a telemetry system ingesting data at 10 Hz, the dataset is under continuous writes. This has important implications:

**Cursor-based:** Because the cursor encodes the last-seen sort key values, new rows inserted *after* the cursor position will be naturally included in subsequent pages. Rows inserted *before* the cursor position are correctly excluded. No rows are duplicated or missed. This provides a **consistent forward traversal** even under concurrent writes.

**Skip/offset:** If a row is inserted before the current page's offset position between two paginated requests, all subsequent rows shift forward by one. This causes the first row of the next page to be a duplicate of the last row of the current page. Conversely, if a row is deleted, one row will be skipped entirely. In a high-ingestion telemetry scenario, this **row shifting** can produce confusing results for operators.

---

## 6. Recommendations

### 6.1 Primary Recommendation: Cursor-Based Pagination for Telemetry Queries

For the Telemetry Data Platform's primary use case -- operators querying time-series data across potentially millions of data points -- **cursor-based pagination is strongly recommended** as the default strategy.

**Rationale:**
1. **Dataset scale:** At 10 Hz across 500 identifiers, a 10-minute query window contains 3,000,000 data points. OFFSET-based pagination degrades unacceptably at this scale.
2. **Sequential access pattern:** Telemetry operators typically scan data chronologically. Random page access is rarely needed.
3. **Write consistency:** Continuous ingestion makes offset-based pagination unreliable without additional safeguards (snapshot isolation or result caching).
4. **Constant-time pages:** Cursor-based pagination delivers predictable, low-latency responses regardless of how deep into the result set the operator has scrolled.

### 6.2 Secondary Use Case: Skip/Offset Pagination

Skip/offset pagination remains appropriate for:

- **Small result sets** (< 10,000 rows) where the OFFSET cost is negligible.
- **Administrative views** where operators need to jump to a specific page (e.g., reviewing the 50th page of a sorted list).
- **Export previews** where total count and page count are required for progress indication.
- **Compliance or audit reports** where page numbers must appear in printed output.

### 6.3 Architectural Guidance

The Telemetry Data Platform implements both strategies, exposing cursor-based pagination via `GET /api/datapoints/cursor` and offset pagination via `GET /api/datapoints/paged`. The Angular dashboard allows the operator to switch between modes:

- **Cursor mode** is the default, using a "Load More" button for progressive data loading.
- **Offset mode** is available for operators who need random page access, with a Material paginator showing page numbers and total count.

This dual-strategy approach provides operational flexibility while ensuring that the high-volume primary use case defaults to the optimal algorithm.

---

## References

- Couchbase N1QL Documentation: [OFFSET and LIMIT clauses](https://docs.couchbase.com/server/current/n1ql/n1ql-language-reference/offset.html)
- Couchbase GSI Index Architecture: [Global Secondary Indexes](https://docs.couchbase.com/server/current/learn/services-and-indexes/indexes/global-secondary-indexes.html)
- Markus Winand, "Use The Index, Luke" -- Keyset Pagination: [no-offset.org](https://use-the-index-luke.com/no-offset)
- L2-2.1: Cursor-Based Query Endpoint specification
- L2-3.1: Skip/Offset Query Endpoint specification
