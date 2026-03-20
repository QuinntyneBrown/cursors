// =============================================================================
// IDataPointRepository.cs
// Traces to: L2-2.3 (Cursor Query Repository)
// Description: Repository interface defining data access methods for data points.
//              Includes the cursor-based query method required by L2-2.3.
// =============================================================================

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TelemetryPlatform.Core.DTOs;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Core.Interfaces
{
    /// <summary>
    /// Defines data access operations for telemetry data points stored in Couchbase.
    /// </summary>
    public interface IDataPointRepository
    {
        /// <summary>
        /// Retrieves data points using cursor-based (keyset) pagination.
        /// Results are ordered by (ust ASC, META().id ASC).
        /// </summary>
        /// <param name="uniqueIdentifiers">Unique identifiers to filter by.</param>
        /// <param name="startUst">Inclusive lower bound of the UST range (ISO 8601).</param>
        /// <param name="endUst">Inclusive upper bound of the UST range (ISO 8601).</param>
        /// <param name="limit">Maximum number of rows to return (typically pageSize + 1).</param>
        /// <param name="cursorUst">Last-seen UST from the cursor, or null for the first page.</param>
        /// <param name="cursorId">Last-seen document ID from the cursor, or null for the first page.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of data points, with at most <paramref name="limit"/> items.</returns>
        Task<List<DataPoint>> GetByCursorAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            int limit,
            string? cursorUst,
            string? cursorId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves data points using skip/offset pagination.
        /// Executes two N1QL queries: COUNT(*) for total, then SELECT with OFFSET/LIMIT.
        /// Traces to: L2-3.2 (Skip/Offset Query Repository).
        /// </summary>
        /// <param name="uniqueIdentifiers">Unique identifiers to filter by.</param>
        /// <param name="startUst">Inclusive lower bound of the UST range (ISO 8601).</param>
        /// <param name="endUst">Inclusive upper bound of the UST range (ISO 8601).</param>
        /// <param name="page">The 1-based page number.</param>
        /// <param name="pageSize">The number of items per page (1-1000).</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>An <see cref="OffsetPagedResult{DataPoint}"/> containing the page and metadata.</returns>
        Task<OffsetPagedResult<DataPoint>> GetByPageAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);
    }
}
