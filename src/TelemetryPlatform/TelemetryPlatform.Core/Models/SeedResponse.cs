using System.Text.Json.Serialization;

namespace TelemetryPlatform.Core.Models;

/// <summary>
/// Response model for the data seeding endpoint.
/// </summary>
public sealed class SeedResponse
{
    [JsonPropertyName("totalDataPointsSeeded")]
    public long TotalDataPointsSeeded { get; set; }

    [JsonPropertyName("identifierCount")]
    public int IdentifierCount { get; set; }

    [JsonPropertyName("startTime")]
    public DateTime StartTime { get; set; }

    [JsonPropertyName("endTime")]
    public DateTime EndTime { get; set; }

    [JsonPropertyName("frequencyHz")]
    public int FrequencyHz { get; set; }

    [JsonPropertyName("elapsedMilliseconds")]
    public long ElapsedMilliseconds { get; set; }
}
