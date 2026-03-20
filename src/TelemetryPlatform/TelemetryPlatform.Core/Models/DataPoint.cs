using System.Text.Json.Serialization;

namespace TelemetryPlatform.Core.Models;

/// <summary>
/// Represents a single telemetry data point document stored in Couchbase.
/// Traces to L2-1.2: Data Point Document Schema.
/// </summary>
public sealed class DataPoint
{
    /// <summary>
    /// Composite key: {uniqueIdentifier}::{ustTimestamp}.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Measured telemetry value.
    /// </summary>
    [JsonPropertyName("value")]
    public double Value { get; set; }

    /// <summary>
    /// Universal Spacecraft Time in ISO 8601 format with millisecond precision.
    /// Example: "2026-03-20T12:34:56.789Z"
    /// </summary>
    [JsonPropertyName("ust")]
    public string Ust { get; set; } = string.Empty;

    /// <summary>
    /// Telemetry parameter unique identifier (e.g., "TEMP_SENSOR_001").
    /// </summary>
    [JsonPropertyName("uniqueIdentifier")]
    public string UniqueIdentifier { get; set; } = string.Empty;

    /// <summary>
    /// Server-side timestamp recording when the data point was ingested.
    /// </summary>
    [JsonPropertyName("ingestedAt")]
    public DateTime IngestedAt { get; set; }

    /// <summary>
    /// Generates the composite document key from UniqueIdentifier and Ust.
    /// </summary>
    public static string GenerateId(string uniqueIdentifier, string ustTimestamp)
    {
        if (string.IsNullOrWhiteSpace(uniqueIdentifier))
            throw new ArgumentException("UniqueIdentifier must not be null or empty.", nameof(uniqueIdentifier));
        if (string.IsNullOrWhiteSpace(ustTimestamp))
            throw new ArgumentException("UST timestamp must not be null or empty.", nameof(ustTimestamp));

        return $"{uniqueIdentifier}::{ustTimestamp}";
    }
}
