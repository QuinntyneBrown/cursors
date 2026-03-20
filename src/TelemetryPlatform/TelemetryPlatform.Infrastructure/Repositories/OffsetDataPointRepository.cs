// =============================================================================
// OffsetDataPointRepository.cs
// Traces to: L2-3.2 (Skip/Offset Query Repository)
// Description: Partial class extending CouchbaseDataPointRepository with
//              skip/offset pagination. Executes two N1QL queries per request:
//              COUNT(*) for total count and SELECT with OFFSET/LIMIT for page data.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Couchbase.Query;
using Microsoft.Extensions.Logging;
using TelemetryPlatform.Core.DTOs;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Infrastructure.Repositories
{
    /// <summary>
    /// Partial class implementing offset-based paging for <see cref="Core.Interfaces.IDataPointRepository"/>.
    /// </summary>
    public partial class CouchbaseDataPointRepository
    {
        /// <summary>
        /// N1QL query to count total matching documents.
        /// Uses the composite index on (uniqueIdentifier, ust).
        /// </summary>
        private const string OffsetCountQuery =
            "SELECT COUNT(*) AS totalCount " +
            "FROM `" + BucketName + "`.`" + ScopeName + "`.`" + CollectionName + "` dp " +
            "WHERE dp.uniqueIdentifier IN $ids " +
            "AND dp.ust >= $start " +
            "AND dp.ust <= $end";

        /// <summary>
        /// N1QL query to retrieve a page of data points with OFFSET/LIMIT.
        /// ORDER BY ust ASC ensures deterministic, chronological ordering.
        /// </summary>
        private const string OffsetPageQuery =
            "SELECT META(dp).id AS id, dp.value, dp.ust, dp.uniqueIdentifier, dp.ingestedAt " +
            "FROM `" + BucketName + "`.`" + ScopeName + "`.`" + CollectionName + "` dp " +
            "WHERE dp.uniqueIdentifier IN $ids " +
            "AND dp.ust >= $start " +
            "AND dp.ust <= $end " +
            "ORDER BY dp.ust ASC " +
            "OFFSET $offset " +
            "LIMIT $pageSize";

        /// <summary>
        /// Retrieves data points using skip/offset pagination.
        /// Executes two N1QL queries: COUNT(*) for total, then SELECT with OFFSET/LIMIT.
        /// </summary>
        /// <param name="uniqueIdentifiers">Unique identifiers to filter by.</param>
        /// <param name="startUst">Inclusive lower bound of the UST range (ISO 8601).</param>
        /// <param name="endUst">Inclusive upper bound of the UST range (ISO 8601).</param>
        /// <param name="page">The 1-based page number.</param>
        /// <param name="pageSize">The number of items per page (1-1000).</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>An <see cref="OffsetPagedResult{DataPoint}"/> containing the page and metadata.</returns>
        public async Task<OffsetPagedResult<DataPoint>> GetByPageAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (uniqueIdentifiers == null || uniqueIdentifiers.Count == 0)
                throw new ArgumentException("At least one unique identifier is required.", nameof(uniqueIdentifiers));
            if (page < 1)
                throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");
            if (pageSize < 1 || pageSize > 1000)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "PageSize must be between 1 and 1000.");

            var offset = (page - 1) * pageSize;

            // Execute COUNT(*) query for total matching documents
            var totalCount = await ExecuteOffsetCountQueryAsync(
                uniqueIdentifiers, startUst, endUst, cancellationToken);

            _logger.LogDebug(
                "Offset paging count: totalCount={TotalCount} for identifiers={Identifiers}, range=[{Start}, {End}]",
                totalCount,
                string.Join(", ", uniqueIdentifiers),
                startUst,
                endUst);

            // If the requested page is beyond available data, return empty result with correct metadata
            if (offset >= totalCount && totalCount > 0)
            {
                _logger.LogWarning(
                    "Requested page {Page} exceeds available data (totalCount={TotalCount}, pageSize={PageSize}).",
                    page, totalCount, pageSize);

                return new OffsetPagedResult<DataPoint>(
                    Array.Empty<DataPoint>(),
                    page,
                    pageSize,
                    totalCount);
            }

            // Execute SELECT query with OFFSET/LIMIT for page data
            var items = await ExecuteOffsetPageQueryAsync(
                uniqueIdentifiers, startUst, endUst, offset, pageSize, cancellationToken);

            _logger.LogInformation(
                "Offset paging result: page={Page}, pageSize={PageSize}, itemsReturned={ItemCount}, totalCount={TotalCount}",
                page, pageSize, items.Count, totalCount);

            return new OffsetPagedResult<DataPoint>(items, page, pageSize, totalCount);
        }

        /// <summary>
        /// Executes the COUNT(*) N1QL query to determine the total number of matching documents.
        /// </summary>
        private async Task<long> ExecuteOffsetCountQueryAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            CancellationToken cancellationToken)
        {
            var options = new QueryOptions()
                .Parameter("ids", uniqueIdentifiers)
                .Parameter("start", startUst)
                .Parameter("end", endUst)
                .Readonly(true)
                .CancellationToken(cancellationToken);

            var result = await _cluster.QueryAsync<dynamic>(OffsetCountQuery, options);
            await foreach (var row in result.Rows.WithCancellation(cancellationToken))
            {
                return (long)row.totalCount;
            }

            return 0;
        }

        /// <summary>
        /// Executes the SELECT N1QL query with OFFSET/LIMIT to retrieve a specific page of data.
        /// </summary>
        private async Task<IReadOnlyList<DataPoint>> ExecuteOffsetPageQueryAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            int offset,
            int pageSize,
            CancellationToken cancellationToken)
        {
            var options = new QueryOptions()
                .Parameter("ids", uniqueIdentifiers)
                .Parameter("start", startUst)
                .Parameter("end", endUst)
                .Parameter("offset", offset)
                .Parameter("pageSize", pageSize)
                .Readonly(true)
                .CancellationToken(cancellationToken);

            var result = await _cluster.QueryAsync<DataPointQueryRow>(OffsetPageQuery, options);
            var items = new List<DataPoint>();

            await foreach (var row in result.Rows.WithCancellation(cancellationToken))
            {
                items.Add(new DataPoint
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

            return items.AsReadOnly();
        }
    }
}
