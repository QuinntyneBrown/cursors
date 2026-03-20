using System.Text.Json.Serialization;

namespace TelemetryPlatform.Core.Models;

/// <summary>
/// Request model for the data seeding endpoint.
/// Traces to L2-1.5: Data Seeding Utility.
/// </summary>
public sealed class SeedRequest
{
    /// <summary>
    /// Number of unique telemetry identifiers to generate.
    /// </summary>
    [JsonPropertyName("identifierCount")]
    public int IdentifierCount { get; set; } = 500;

    /// <summary>
    /// Start of the time window for generated data (ISO 8601).
    /// </summary>
    [JsonPropertyName("startTime")]
    public DateTime StartTime { get; set; } = DateTime.UtcNow.AddMinutes(-10);

    /// <summary>
    /// End of the time window for generated data (ISO 8601).
    /// </summary>
    [JsonPropertyName("endTime")]
    public DateTime EndTime { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Sampling frequency in Hz (samples per second per identifier).
    /// </summary>
    [JsonPropertyName("frequencyHz")]
    public int FrequencyHz { get; set; } = 10;

    /// <summary>
    /// Batch size for bulk upsert operations.
    /// </summary>
    [JsonPropertyName("batchSize")]
    public int BatchSize { get; set; } = 5000;
}
