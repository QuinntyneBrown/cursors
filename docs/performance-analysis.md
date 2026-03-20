# Performance Analysis: Cursor-Based vs. Skip/Offset Pagination

**Requirement Trace:** L2-6.6 &rarr; L1-6 (Architecture Documentation)
**System:** Telemetry Data Platform
**Classification:** Performance Engineering Analysis
**Last Updated:** 2026-03-20

---

## Table of Contents

1. [Executive Summary](#1-executive-summary)
2. [Test Methodology](#2-test-methodology)
3. [Estimated Latency Results](#3-estimated-latency-results)
4. [Analysis: Why Cursor Pagination Maintains Constant Performance](#4-analysis-why-cursor-pagination-maintains-constant-performance)
5. [Analysis: Why Offset Pagination Degrades](#5-analysis-why-offset-pagination-degrades)
6. [Memory and CPU Considerations](#6-memory-and-cpu-considerations)
7. [Throughput Under Concurrent Load](#7-throughput-under-concurrent-load)
8. [Recommendations for the Telemetry Use Case](#8-recommendations-for-the-telemetry-use-case)

---

## 1. Executive Summary

This document presents estimated performance characteristics for both pagination strategies implemented in the Telemetry Data Platform, across dataset sizes ranging from 1,000 to 10,000,000 documents. The analysis is based on Couchbase N1QL query execution behavior, B+ tree index access patterns, and established complexity analysis.

**Key Finding:** Cursor-based pagination delivers consistent 5-15ms response times regardless of page depth or dataset size. Offset-based pagination degrades linearly with page depth, reaching 500ms+ at page 1,000 in a 10M-document dataset. For the telemetry use case (millions of data points, sequential access), cursor-based pagination is strongly preferred.

---

## 2. Test Methodology

### 2.1 Environment Assumptions

| Parameter | Value |
|---|---|
| Couchbase Server Version | 7.x (Enterprise Edition) |
| GSI Index | Composite on `(uniqueIdentifier, ust)` |
| Page Size | 100 documents |
| Document Size | ~200 bytes (telemetry data point) |
| Network | Co-located API and Couchbase (< 1ms RTT) |
| Index Residency | Fully memory-resident (MOI storage) |

### 2.2 Query Profile

All estimates assume the following query pattern:
- Filter: single `uniqueIdentifier`, full time range (all documents for that identifier)
- Sort: `ORDER BY ust ASC, META().id ASC`
- Page size: 100

### 2.3 Dataset Configurations

| Dataset | Total Documents | Documents Per Identifier | Equivalent Duration (at 10 Hz) |
|---|---|---|---|
| 1K | 1,000 | 1,000 | ~1.7 minutes |
| 100K | 100,000 | 100,000 | ~2.8 hours |
| 1M | 1,000,000 | 1,000,000 | ~27.8 hours |
| 10M | 10,000,000 | 10,000,000 | ~11.6 days |

---

## 3. Estimated Latency Results

### 3.1 Cursor-Based Pagination (Keyset)

| Dataset Size | Page 1 | Page 10 | Page 100 | Page 1,000 |
|---|---|---|---|---|
| **1K** | ~5ms | ~5ms | ~5ms | N/A (only 10 pages) |
| **100K** | ~6ms | ~6ms | ~6ms | ~7ms |
| **1M** | ~8ms | ~8ms | ~8ms | ~8ms |
| **10M** | ~10ms | ~10ms | ~10ms | ~10ms |

**Observation:** Latency is effectively constant across all page depths. The slight increase with dataset size reflects the logarithmic cost of the B+ tree index seek (O(log n)), which grows negligibly: log2(10M) ~ 23 vs. log2(1K) ~ 10 index node traversals.

### 3.2 Skip/Offset Pagination

| Dataset Size | Page 1 | Page 10 | Page 100 | Page 1,000 |
|---|---|---|---|---|
| **1K** | ~5ms | ~6ms | ~6ms | N/A (only 10 pages) |
| **100K** | ~8ms | ~12ms | ~40ms | ~120ms |
| **1M** | ~12ms | ~18ms | ~80ms | ~300ms |
| **10M** | ~20ms | ~30ms | ~150ms | ~550ms |

**Observation:** Latency increases linearly with page depth. At page 1,000, the query must scan and discard 99,900 index entries before returning 100 rows. The Page 1 latency is also higher than cursor because the COUNT(*) query must scan the entire matching range.

### 3.3 Comparative Latency at Page 1,000 (100-Document Pages)

| Dataset Size | Cursor (ms) | Offset (ms) | Offset / Cursor Ratio |
|---|---|---|---|
| **100K** | ~7 | ~120 | 17x slower |
| **1M** | ~8 | ~300 | 38x slower |
| **10M** | ~10 | ~550 | 55x slower |

The performance gap widens with both dataset size and page depth, making offset pagination increasingly unsuitable as data volumes grow.

### 3.4 Latency Breakdown: Where Time Is Spent

**Cursor-based query (Page 1,000 in 10M dataset):**

| Phase | Estimated Time |
|---|---|
| N1QL query parsing and planning | ~1ms |
| Index seek (B+ tree traversal) | ~2ms |
| Index scan (100 entries) | ~1ms |
| Document fetch (if not covering index) | ~4ms |
| Serialization and network | ~2ms |
| **Total** | **~10ms** |

**Offset-based query (Page 1,000 in 10M dataset):**

| Phase | Estimated Time |
|---|---|
| N1QL query parsing and planning | ~1ms |
| Index scan (99,900 entries to skip) | ~180ms |
| Index scan (100 entries to return) | ~1ms |
| Document fetch | ~4ms |
| Serialization and network | ~2ms |
| COUNT(*) query (full range scan) | ~360ms |
| **Total** | **~550ms** |

---

## 4. Analysis: Why Cursor Pagination Maintains Constant Performance

### 4.1 Index Seek vs. Index Scan

The cursor-based query includes a WHERE clause predicate of the form:

```sql
WHERE ust > $lastUst OR (ust = $lastUst AND META().id > $lastId)
```

With a composite GSI index on `(uniqueIdentifier, ust)`, this predicate translates to an **index seek** operation. The Couchbase index service traverses the B+ tree to locate the first entry matching the predicate, then scans forward for exactly `pageSize + 1` entries.

The B+ tree seek cost is O(log n), where n is the total number of indexed entries. For practical dataset sizes:

| n | log2(n) | Approximate Seek Depth |
|---|---|---|
| 1,000 | 10 | 3-4 B+ tree levels |
| 100,000 | 17 | 4-5 B+ tree levels |
| 1,000,000 | 20 | 5-6 B+ tree levels |
| 10,000,000 | 23 | 6-7 B+ tree levels |

Each B+ tree level traversal is a single memory access (with MOI in-memory indexes) or a single disk read. The difference between seeking into a 1K dataset and a 10M dataset is approximately 3 additional memory lookups -- negligible in absolute terms.

### 4.2 No Dependency on Logical Position

The cursor query does not encode a position number (like "row 99,900"). It encodes a *key value* (`lastUst`, `lastId`). The index service can seek directly to that key value regardless of how many rows precede it. Whether the cursor points to row 100 or row 9,999,900, the seek cost is identical.

### 4.3 No COUNT Query Required

Cursor-based pagination does not return a total count. The `hasMore` boolean is determined by the `pageSize + 1` trick: if the query returns more than `pageSize` rows, there is at least one more page. This avoids the expensive full-range scan required for COUNT(*).

---

## 5. Analysis: Why Offset Pagination Degrades

### 5.1 The OFFSET Execution Model

When Couchbase executes a query with `OFFSET 99900 LIMIT 100`, the following occurs:

1. The index service begins scanning from the start of the matching range.
2. Rows are evaluated against the WHERE clause and sorted (if necessary).
3. The query engine maintains a counter and **discards** the first 99,900 qualifying rows.
4. The next 100 rows are returned to the client.
5. The query engine stops scanning.

Steps 1-3 represent wasted work that grows linearly with the OFFSET value. Each discarded row still requires:
- Reading the index entry from the B+ tree leaf page
- Evaluating the entry against the WHERE clause (though this is efficient with a covering index)
- Incrementing the skip counter

### 5.2 The COUNT(*) Overhead

The offset-based endpoint returns `totalCount` and `totalPages`, requiring a separate COUNT(*) query. This query must scan the **entire** matching range to count all qualifying documents. For a single identifier with 10M data points, this means scanning 10M index entries.

The COUNT query cost is independent of page depth -- it is always O(n). This means that even Page 1 of an offset query is slower than Page 1 of a cursor query, because the COUNT query adds overhead proportional to the total dataset size.

### 5.3 Compounding Effect

At deep pages in large datasets, the offset query suffers from two additive costs:
- **OFFSET scan:** O(offset) = O((page-1) * pageSize)
- **COUNT scan:** O(n) = O(total matching documents)

These costs compound, explaining the 550ms estimate at Page 1,000 of a 10M dataset.

---

## 6. Memory and CPU Considerations

### 6.1 Query Service Memory

| Strategy | Memory per Request |
|---|---|
| **Cursor** | O(k) -- buffers only the page being returned |
| **Offset** | O(k) -- same buffer, but the index service processes O(offset + k) entries |

While the final result buffer is the same size, the offset query causes the index service to process more entries, consuming more CPU cycles and potentially more transient memory for intermediate processing.

### 6.2 Index Service CPU

| Strategy | Index Entries Processed per Request |
|---|---|
| **Cursor** | k + 1 (page size + 1 for hasMore detection) |
| **Offset** | offset + k (all skipped entries + page) |

At page 1,000 with pageSize=100, the offset approach processes **1,000x more index entries** than cursor. Under concurrent load from multiple dashboard operators, this disparity has significant implications for index service CPU utilization.

### 6.3 Client-Side Memory (Angular Dashboard)

| Strategy | Client Memory Pattern |
|---|---|
| **Cursor (infinite scroll)** | Accumulates all loaded pages in memory. After 100 "Load More" clicks with pageSize=100, the client holds 10,000 DataPoint objects. |
| **Offset (paginator)** | Holds only the current page (100 DataPoint objects). Previous pages are discarded on navigation. |

For very deep exploration of large datasets, the cursor approach's client-side memory accumulation should be considered. The Angular dashboard should implement virtual scrolling or impose a maximum loaded-row limit to prevent browser memory exhaustion.

### 6.4 Network Bandwidth

Both strategies transfer approximately the same payload per page request (~20KB for 100 data points at ~200 bytes each). The offset strategy additionally transfers the COUNT result, which is negligible in size but not in query cost.

---

## 7. Throughput Under Concurrent Load

### 7.1 Concurrent Operator Scenario

Consider 10 dashboard operators simultaneously querying different identifiers in a 10M-document dataset, each navigating through results:

**Cursor-based, Page 100:**
- Per-request index entries processed: 101
- Total index entries/second (10 operators, 1 req/sec each): ~1,010
- Index service CPU impact: Minimal

**Offset-based, Page 100:**
- Per-request index entries processed: 9,900 (OFFSET) + 10,000,000 (COUNT) ~ 10,009,900
- Total index entries/second (10 operators, 1 req/sec each): ~100,099,000
- Index service CPU impact: Significant; may cause query latency spikes across all operators

### 7.2 Implications

Under concurrent load, offset pagination's resource consumption can create a negative feedback loop: slower queries occupy query service workers longer, increasing queue depth, which further increases response times. Cursor pagination's constant and minimal resource footprint avoids this degradation pattern.

---

## 8. Recommendations for the Telemetry Use Case

### 8.1 Strong Recommendation: Cursor-Based Pagination as Default

For the Telemetry Data Platform's primary workload -- operators querying millions of time-series data points for analysis and monitoring -- **cursor-based pagination is strongly recommended** as the default and preferred strategy.

**Justification by operational requirement:**

| Operational Need | Cursor Suitability |
|---|---|
| Querying 10-minute windows at 10 Hz (3M points for 500 IDs) | Consistent ~10ms pages regardless of depth |
| Multiple concurrent operators | Minimal index service load per query |
| Continuous data ingestion during queries | No row shifting; consistent traversal |
| Real-time dashboard responsiveness | Predictable latency enables reliable UX |

### 8.2 Acceptable Use: Skip/Offset for Small Result Sets

Offset pagination is acceptable when:
- The filtered result set contains fewer than **10,000 documents** (100 pages at pageSize=100)
- Operators need to jump to a specific page for audit or reporting purposes
- Total count is required for progress indication during data export

### 8.3 Mitigation Strategies for Offset Pagination

If offset pagination must be used on larger datasets, the following mitigations should be considered:

1. **Cap the maximum page number:** Enforce `page * pageSize <= 10,000` to prevent deep offset scans.
2. **Cache COUNT results:** Cache the total count for a given query with a short TTL (e.g., 30 seconds) to avoid repeated full-range scans.
3. **Estimate total count:** Use `COUNT(*)` with a `LIMIT` clause or sampling to provide an approximate count instead of an exact one.
4. **Background materialization:** For known reporting queries, pre-compute paginated result sets during off-peak hours.

### 8.4 Performance Budget

For the Telemetry Data Platform, the following performance budget is recommended:

| Metric | Target | Cursor Achieves | Offset Achieves |
|---|---|---|---|
| P50 page latency | < 20ms | Yes (all depths) | Page 1-10 only (large datasets) |
| P99 page latency | < 50ms | Yes (all depths) | Page 1-5 only (large datasets) |
| Max concurrent operators (10M dataset) | 20 | Yes | Risk of degradation beyond 5 operators at deep pages |

### 8.5 Monitoring Recommendations

The following metrics should be instrumented and monitored:

1. **Query latency percentiles** (P50, P95, P99) by endpoint and page depth
2. **Couchbase index service CPU utilization** during peak dashboard usage
3. **Query service queue depth** to detect saturation from offset queries
4. **Client-side memory usage** for cursor mode infinite scroll accumulation

---

## Appendix A: Complexity Summary

| Aspect | Cursor-Based | Skip/Offset |
|---|---|---|
| Index operations per page | O(log n + k) | O(offset + k) + O(n) for COUNT |
| Memory per page (server) | O(k) | O(k) result + O(offset) processing |
| Latency sensitivity to depth | None (constant) | Linear |
| Latency sensitivity to dataset size | Logarithmic | Linear |
| Write consistency | Stable (keyset-anchored) | Unstable (position-anchored) |

Where: n = total matching documents, k = page size, offset = (page - 1) * k

---

## References

- Couchbase Server Query Service Architecture: [docs.couchbase.com](https://docs.couchbase.com/server/current/learn/services-and-indexes/services/query-service.html)
- Couchbase MOI Index Storage: [Memory-Optimized Indexes](https://docs.couchbase.com/server/current/learn/services-and-indexes/indexes/storage-modes.html)
- L2-6.1: Paging Architecture Comparison Document
- L2-2.1 / L2-3.1: API Endpoint Specifications
