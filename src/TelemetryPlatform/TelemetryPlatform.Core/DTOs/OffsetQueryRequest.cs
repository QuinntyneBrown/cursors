// L2-3.1: Skip/Offset Query Endpoint — Request DTO
// Traces to L1-3: .NET API Layer — Skip/Offset-Based Paging

using System.ComponentModel.DataAnnotations;

namespace TelemetryPlatform.Core.DTOs;

/// <summary>
/// Represents the query parameters for offset-based paging of data points.
/// Bound from GET /api/datapoints/paged query string parameters.
/// </summary>
public sealed class OffsetQueryRequest : IValidatableObject
{
    /// <summary>
    /// Comma-separated list of unique identifiers to query.
    /// </summary>
    [Required(ErrorMessage = "At least one unique identifier is required.")]
    public string UniqueIdentifiers { get; set; } = string.Empty;

    /// <summary>
    /// Start of the UST time range (inclusive), in ISO 8601 format.
    /// </summary>
    [Required(ErrorMessage = "Start UST is required.")]
    public string StartUst { get; set; } = string.Empty;

    /// <summary>
    /// End of the UST time range (inclusive), in ISO 8601 format.
    /// </summary>
    [Required(ErrorMessage = "End UST is required.")]
    public string EndUst { get; set; } = string.Empty;

    /// <summary>
    /// The page number to retrieve (1-based). Defaults to 1.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = "Page must be at least 1.")]
    public int Page { get; set; } = 1;

    /// <summary>
    /// The number of items per page. Defaults to 100, maximum 1000.
    /// </summary>
    [Range(1, 1000, ErrorMessage = "PageSize must be between 1 and 1000.")]
    public int PageSize { get; set; } = 100;

    /// <summary>
    /// Parses the comma-separated UniqueIdentifiers into a list of trimmed, non-empty strings.
    /// </summary>
    public IReadOnlyList<string> GetParsedIdentifiers()
    {
        if (string.IsNullOrWhiteSpace(UniqueIdentifiers))
            return Array.Empty<string>();

        return UniqueIdentifiers
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList()
            .AsReadOnly();
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!DateTimeOffset.TryParse(StartUst, out var start))
        {
            yield return new ValidationResult(
                "StartUst must be a valid ISO 8601 date-time.",
                new[] { nameof(StartUst) });
        }

        if (!DateTimeOffset.TryParse(EndUst, out var end))
        {
            yield return new ValidationResult(
                "EndUst must be a valid ISO 8601 date-time.",
                new[] { nameof(EndUst) });
        }

        if (DateTimeOffset.TryParse(StartUst, out start) && DateTimeOffset.TryParse(EndUst, out end))
        {
            if (start >= end)
            {
                yield return new ValidationResult(
                    "StartUst must be before EndUst.",
                    new[] { nameof(StartUst), nameof(EndUst) });
            }
        }

        var ids = GetParsedIdentifiers();
        if (ids.Count == 0)
        {
            yield return new ValidationResult(
                "At least one valid unique identifier is required.",
                new[] { nameof(UniqueIdentifiers) });
        }
    }
}
