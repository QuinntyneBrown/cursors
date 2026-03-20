using System.Text.Json;
using FluentAssertions;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Tests.Unit;

/// <summary>
/// Unit tests for the DataPoint model.
/// Traces to L2-1.2: Data Point Document Schema.
/// </summary>
public class DataPointTests
{
    [Fact]
    public void GenerateId_ShouldCreateCompositeKey()
    {
        // Arrange
        var uniqueIdentifier = "TEMP_SENSOR_001";
        var ustTimestamp = "2026-03-20T12:34:56.789Z";

        // Act
        var id = DataPoint.GenerateId(uniqueIdentifier, ustTimestamp);

        // Assert
        id.Should().Be("TEMP_SENSOR_001::2026-03-20T12:34:56.789Z");
    }

    [Fact]
    public void GenerateId_ShouldThrow_WhenUniqueIdentifierIsNull()
    {
        var act = () => DataPoint.GenerateId(null!, "2026-03-20T12:34:56.789Z");
        act.Should().Throw<ArgumentException>().WithParameterName("uniqueIdentifier");
    }

    [Fact]
    public void GenerateId_ShouldThrow_WhenUstTimestampIsEmpty()
    {
        var act = () => DataPoint.GenerateId("SENSOR_001", "");
        act.Should().Throw<ArgumentException>().WithParameterName("ustTimestamp");
    }

    [Fact]
    public void Serialization_RoundTrip_ShouldPreserveAllProperties()
    {
        // Arrange — L2-1.2 acceptance criteria: serialization round-trip
        var original = new DataPoint
        {
            Id = "TLM_0001::2026-03-20T12:34:56.789Z",
            Value = 42.195,
            Ust = "2026-03-20T12:34:56.789Z",
            UniqueIdentifier = "TLM_0001",
            IngestedAt = new DateTime(2026, 3, 20, 12, 35, 0, DateTimeKind.Utc)
        };

        // Act
        var json = JsonSerializer.Serialize(original);
        var deserialized = JsonSerializer.Deserialize<DataPoint>(json);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized!.Id.Should().Be(original.Id);
        deserialized.Value.Should().Be(original.Value);
        deserialized.Ust.Should().Be(original.Ust);
        deserialized.UniqueIdentifier.Should().Be(original.UniqueIdentifier);
        deserialized.IngestedAt.Should().Be(original.IngestedAt);
    }

    [Fact]
    public void Serialization_ShouldProduceCorrectJsonPropertyNames()
    {
        // Arrange
        var dp = new DataPoint
        {
            Id = "TLM_0001::2026-03-20T12:34:56.789Z",
            Value = 99.5,
            Ust = "2026-03-20T12:34:56.789Z",
            UniqueIdentifier = "TLM_0001",
            IngestedAt = DateTime.UtcNow
        };

        // Act
        var json = JsonSerializer.Serialize(dp);
        var doc = JsonDocument.Parse(json);

        // Assert — verify JSON property names match the schema
        doc.RootElement.TryGetProperty("id", out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("value", out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("ust", out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("uniqueIdentifier", out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("ingestedAt", out _).Should().BeTrue();
    }

    [Fact]
    public void DataPoint_ShouldHaveDefaultValues()
    {
        var dp = new DataPoint();

        dp.Id.Should().BeEmpty();
        dp.Value.Should().Be(0.0);
        dp.Ust.Should().BeEmpty();
        dp.UniqueIdentifier.Should().BeEmpty();
        dp.IngestedAt.Should().Be(default);
    }
}
