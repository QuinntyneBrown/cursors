// L2-3.1: Skip/Offset Query Endpoint — Response DTO
// Traces to L1-3: .NET API Layer — Skip/Offset-Based Paging

namespace TelemetryPlatform.Core.DTOs;

/// <summary>
/// Represents a paged result set using skip/offset pagination.
/// Returned by GET /api/datapoints/paged.
/// </summary>
/// <typeparam name="T">The type of items in the result set.</typeparam>
public sealed class OffsetPagedResult<T>
{
    /// <summary>
    /// The data points for the current page.
    /// </summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>
    /// The current page number (1-based).
    /// </summary>
    public int Page { get; }

    /// <summary>
    /// The number of items per page.
    /// </summary>
    public int PageSize { get; }

    /// <summary>
    /// The total number of items matching the query across all pages.
    /// </summary>
    public long TotalCount { get; }

    /// <summary>
    /// The total number of pages, computed as ceil(TotalCount / PageSize).
    /// </summary>
    public int TotalPages { get; }

    public OffsetPagedResult(IReadOnlyList<T> items, int page, int pageSize, long totalCount)
    {
        Items = items ?? throw new ArgumentNullException(nameof(items));
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
        TotalPages = pageSize > 0
            ? (int)Math.Ceiling((double)totalCount / pageSize)
            : 0;
    }
}
