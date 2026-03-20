// =============================================================================
// CursorQueryRequest.cs
// Traces to: L2-2.1 (Cursor-Based Query Endpoint)
// Description: Request DTO capturing all query parameters for cursor-based
//              data point retrieval.
// =============================================================================

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace TelemetryPlatform.Core.DTOs
{
    /// <summary>
    /// Encapsulates the query parameters accepted by the cursor-based paging endpoint.
    /// Bound from query string parameters on GET /api/datapoints/cursor.
    /// </summary>
    public sealed class CursorQueryRequest : IValidatableObject
    {
        /// <summary>
        /// Comma-separated list of unique identifiers to filter data points.
        /// </summary>
        [Required(ErrorMessage = "At least one unique identifier is required.")]
        public string UniqueIdentifiers { get; set; } = string.Empty;

        /// <summary>
        /// Start of the UST time range (ISO 8601 with millisecond precision).
        /// </summary>
        [Required(ErrorMessage = "startUst is required.")]
        public string StartUst { get; set; } = string.Empty;

        /// <summary>
        /// End of the UST time range (ISO 8601 with millisecond precision).
        /// </summary>
        [Required(ErrorMessage = "endUst is required.")]
        public string EndUst { get; set; } = string.Empty;

        /// <summary>
        /// Number of items per page. Defaults to 100; maximum is 1000.
        /// </summary>
        [Range(1, 1000, ErrorMessage = "pageSize must be between 1 and 1000.")]
        public int PageSize { get; set; } = 100;

        /// <summary>
        /// Opaque cursor token returned by a previous response's nextCursor field.
        /// Omit or pass null for the first page.
        /// </summary>
        public string? Cursor { get; set; }

        /// <summary>
        /// Returns parsed unique identifiers as a trimmed, deduplicated list.
        /// </summary>
        public IReadOnlyList<string> GetParsedIdentifiers()
        {
            if (string.IsNullOrWhiteSpace(UniqueIdentifiers))
                return Array.Empty<string>();

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();

            foreach (var segment in UniqueIdentifiers.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = segment.Trim();
                if (trimmed.Length > 0 && seen.Add(trimmed))
                {
                    result.Add(trimmed);
                }
            }

            return result;
        }

        /// <inheritdoc />
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!DateTimeOffset.TryParse(StartUst, out var start))
            {
                yield return new ValidationResult(
                    "startUst must be a valid ISO 8601 datetime.",
                    new[] { nameof(StartUst) });
            }

            if (!DateTimeOffset.TryParse(EndUst, out var end))
            {
                yield return new ValidationResult(
                    "endUst must be a valid ISO 8601 datetime.",
                    new[] { nameof(EndUst) });
            }

            if (DateTimeOffset.TryParse(StartUst, out start) && DateTimeOffset.TryParse(EndUst, out end))
            {
                if (start >= end)
                {
                    yield return new ValidationResult(
                        "startUst must be earlier than endUst.",
                        new[] { nameof(StartUst), nameof(EndUst) });
                }
            }

            var ids = GetParsedIdentifiers();
            if (ids.Count == 0)
            {
                yield return new ValidationResult(
                    "At least one non-empty unique identifier is required.",
                    new[] { nameof(UniqueIdentifiers) });
            }
        }
    }
}
