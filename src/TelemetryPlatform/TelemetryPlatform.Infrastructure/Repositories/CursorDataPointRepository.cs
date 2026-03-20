// =============================================================================
// CursorDataPointRepository.cs
// Traces to: L2-2.3 (Cursor Query Repository)
// Description: Couchbase repository implementation providing cursor-based
//              (keyset) pagination for data point queries using N1QL.
//              This is a partial class; the other partition contains offset-based
//              query methods and ingestion logic.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Couchbase;
using Couchbase.KeyValue;
using Couchbase.Query;
using Microsoft.Extensions.Logging;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Infrastructure.Repositories
{
    /// <summary>
    /// Couchbase-backed implementation of <see cref="IDataPointRepository"/>
    /// providing cursor-based keyset pagination.
    /// This partial class handles cursor query operations.
    /// </summary>
    public partial class CouchbaseDataPointRepository : IDataPointRepository
    {
        private readonly ICluster _cluster;
        private readonly IBucket _bucket;
        private readonly ILogger<CouchbaseDataPointRepository> _logger;

        // Couchbase collection coordinates
        private const string ScopeName = "_default";
        private const string CollectionName = "datapoints";
        private const string BucketName = "telemetry";

        public CouchbaseDataPointRepository(
            ICluster cluster,
            IBucket bucket,
            ILogger<CouchbaseDataPointRepository> logger)
        {
            _cluster = cluster ?? throw new ArgumentNullException(nameof(cluster));
            _bucket = bucket ?? throw new ArgumentNullException(nameof(bucket));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Executes a cursor-based (keyset) paginated query against the datapoints collection.
        /// The query uses the composite index on (uniqueIdentifier, ust) and orders by
        /// ust ASC, META().id ASC to guarantee a stable, deterministic sort order.
        /// </summary>
        /// <param name="uniqueIdentifiers">The set of unique identifiers to filter by.</param>
        /// <param name="startUst">Inclusive lower bound of the UST range (ISO 8601).</param>
        /// <param name="endUst">Inclusive upper bound of the UST range (ISO 8601).</param>
        /// <param name="limit">
        /// The number of rows to fetch. Callers typically pass pageSize + 1 so that
        /// the extra row serves as a sentinel to detect whether more pages exist.
        /// </param>
        /// <param name="cursorUst">
        /// The UST from the cursor token (last item of the previous page). Null for the first page.
        /// </param>
        /// <param name="cursorId">
        /// The document ID from the cursor token (last item of the previous page). Null for the first page.
        /// </param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of data points ordered by (ust, id), with at most <paramref name="limit"/> rows.</returns>
        public async Task<List<DataPoint>> GetByCursorAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            int limit,
            string? cursorUst,
            string? cursorId,
            CancellationToken cancellationToken = default)
        {
            var query = BuildCursorQuery(cursorUst, cursorId);

            var options = new QueryOptions()
                .Parameter("ids", uniqueIdentifiers)
                .Parameter("start", startUst)
                .Parameter("end", endUst)
                .Parameter("limit", limit)
                .CancellationToken(cancellationToken)
                .Metrics(false)
                .Readonly(true)
                .ScanConsistency(QueryScanConsistency.RequestPlus);

            if (cursorUst is not null)
            {
                options.Parameter("cursorUst", cursorUst);
            }

            if (cursorId is not null)
            {
                options.Parameter("cursorId", cursorId);
            }

            _logger.LogDebug(
                "Executing cursor query: identifiers={Count}, range=[{Start}, {End}], limit={Limit}, hasCursor={HasCursor}",
                uniqueIdentifiers.Count, startUst, endUst, limit, cursorUst is not null);

            var result = await _cluster.QueryAsync<DataPointQueryRow>(query, options);

            var dataPoints = new List<DataPoint>();
            await foreach (var row in result.Rows.WithCancellation(cancellationToken))
            {
                dataPoints.Add(new DataPoint
                {
                    Id = row.Id,
                    Value = row.Value,
                    Ust = row.Ust,
                    UniqueIdentifier = row.UniqueIdentifier,
                    IngestedAt = DateTime.TryParse(row.IngestedAt, out var parsed)
                        ? parsed.ToUniversalTime()
                        : DateTime.UtcNow
                });
            }

            _logger.LogDebug("Cursor query returned {Count} rows.", dataPoints.Count);
            return dataPoints;
        }

        /// <summary>
        /// Builds the N1QL query string for cursor-based pagination.
        /// When cursor parameters are present, the WHERE clause adds keyset
        /// conditions that skip past the last-seen row without OFFSET.
        /// </summary>
        private static string BuildCursorQuery(string? cursorUst, string? cursorId)
        {
            var sb = new StringBuilder(512);

            sb.Append("SELECT META(dp).id AS id, dp.value, dp.ust, dp.uniqueIdentifier, dp.ingestedAt ");
            sb.Append($"FROM `{BucketName}`.`{ScopeName}`.`{CollectionName}` dp ");
            sb.Append("WHERE dp.uniqueIdentifier IN $ids ");
            sb.Append("AND dp.ust >= $start ");
            sb.Append("AND dp.ust <= $end ");

            // Keyset pagination: skip past the last row seen on the previous page.
            // The compound condition (ust > cursorUst OR (ust = cursorUst AND META(dp).id > cursorId))
            // preserves the deterministic sort order (ust ASC, id ASC).
            if (cursorUst is not null && cursorId is not null)
            {
                sb.Append("AND (dp.ust > $cursorUst OR (dp.ust = $cursorUst AND META(dp).id > $cursorId)) ");
            }

            sb.Append("ORDER BY dp.ust ASC, META(dp).id ASC ");
            sb.Append("LIMIT $limit");

            return sb.ToString();
        }

        /// <summary>
        /// Internal DTO for mapping N1QL query result rows.
        /// </summary>
        private sealed class DataPointQueryRow
        {
            public string Id { get; set; } = string.Empty;
            public double Value { get; set; }
            public string Ust { get; set; } = string.Empty;
            public string UniqueIdentifier { get; set; } = string.Empty;
            public string IngestedAt { get; set; } = string.Empty;
        }
    }
}
