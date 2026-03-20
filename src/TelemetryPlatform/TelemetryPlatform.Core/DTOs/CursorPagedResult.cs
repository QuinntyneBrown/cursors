// =============================================================================
// CursorPagedResult.cs
// Traces to: L2-2.1 (Cursor-Based Query Endpoint)
// Description: Response DTO for cursor-based paged query results.
// =============================================================================

using System.Collections.Generic;
using System.Text.Json.Serialization;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Core.DTOs
{
    /// <summary>
    /// Represents a cursor-paged response containing a page of data points,
    /// an opaque cursor token for retrieving the next page, and a flag
    /// indicating whether additional pages exist.
    /// </summary>
    public sealed class CursorPagedResult
    {
        /// <summary>
        /// The data points in the current page.
        /// </summary>
        [JsonPropertyName("items")]
        public IReadOnlyList<DataPoint> Items { get; }

        /// <summary>
        /// Opaque Base64-encoded cursor token for fetching the next page.
        /// Null when there are no more results.
        /// </summary>
        [JsonPropertyName("nextCursor")]
        public string? NextCursor { get; }

        /// <summary>
        /// True when additional pages of results are available beyond the current page.
        /// </summary>
        [JsonPropertyName("hasMore")]
        public bool HasMore { get; }

        public CursorPagedResult(IReadOnlyList<DataPoint> items, string? nextCursor, bool hasMore)
        {
            Items = items;
            NextCursor = nextCursor;
            HasMore = hasMore;
        }
    }
}
