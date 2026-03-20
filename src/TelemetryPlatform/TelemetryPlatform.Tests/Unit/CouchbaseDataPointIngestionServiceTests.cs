using Couchbase.KeyValue;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;
using TelemetryPlatform.Infrastructure.Services;

namespace TelemetryPlatform.Tests.Unit;

/// <summary>
/// Unit tests for CouchbaseDataPointIngestionService.
/// Traces to L2-1.3: Data Point Ingestion Service.
/// </summary>
public class CouchbaseDataPointIngestionServiceTests
{
    private readonly Mock<ICouchbaseCollectionProvider> _providerMock;
    private readonly Mock<ICouchbaseCollection> _collectionMock;
    private readonly CouchbaseDataPointIngestionService _service;

    public CouchbaseDataPointIngestionServiceTests()
    {
        _providerMock = new Mock<ICouchbaseCollectionProvider>();
        _collectionMock = new Mock<ICouchbaseCollection>();
        _providerMock.Setup(x => x.GetCollectionAsync()).ReturnsAsync(_collectionMock.Object);

        var loggerMock = new Mock<ILogger<CouchbaseDataPointIngestionService>>();
        _service = new CouchbaseDataPointIngestionService(_providerMock.Object, loggerMock.Object);
    }

    [Fact]
    public async Task BatchUpsertAsync_ShouldReturnZero_WhenEmptyBatch()
    {
        var result = await _service.BatchUpsertAsync(Enumerable.Empty<DataPoint>());
        result.Should().Be(0);
    }

    [Fact]
    public async Task BatchUpsertAsync_ShouldUpsertAllDocuments()
    {
        // Arrange
        var dataPoints = Enumerable.Range(0, 10).Select(i => new DataPoint
        {
            Id = $"TLM_{i:D4}::2026-01-01T00:00:00.{i:D3}Z",
            Value = i * 1.5,
            Ust = $"2026-01-01T00:00:00.{i:D3}Z",
            UniqueIdentifier = $"TLM_{i:D4}",
            IngestedAt = DateTime.UtcNow
        }).ToList();

        _collectionMock
            .Setup(x => x.UpsertAsync(It.IsAny<string>(), It.IsAny<DataPoint>(), It.IsAny<UpsertOptions>()))
            .ReturnsAsync(Mock.Of<IMutationResult>());

        // Act
        var result = await _service.BatchUpsertAsync(dataPoints);

        // Assert
        result.Should().Be(10);
        _collectionMock.Verify(
            x => x.UpsertAsync(It.IsAny<string>(), It.IsAny<DataPoint>(), It.IsAny<UpsertOptions>()),
            Times.Exactly(10));
    }

    [Fact]
    public async Task BatchUpsertAsync_ShouldHandlePartialFailures()
    {
        var callCount = 0;
        _collectionMock
            .Setup(x => x.UpsertAsync(It.IsAny<string>(), It.IsAny<DataPoint>(), It.IsAny<UpsertOptions>()))
            .ReturnsAsync(() =>
            {
                var count = Interlocked.Increment(ref callCount);
                if (count % 3 == 0) throw new Exception("Simulated failure");
                return Mock.Of<IMutationResult>();
            });

        var dataPoints = Enumerable.Range(0, 9).Select(i => new DataPoint
        {
            Id = $"TLM_{i:D4}::2026-01-01T00:00:00.000Z",
            Value = i,
            Ust = "2026-01-01T00:00:00.000Z",
            UniqueIdentifier = $"TLM_{i:D4}",
            IngestedAt = DateTime.UtcNow
        }).ToList();

        var result = await _service.BatchUpsertAsync(dataPoints);

        // 9 total, every 3rd fails = 3 failures, 6 successes
        result.Should().Be(6);
    }

    [Fact]
    public async Task BatchUpsertAsync_ShouldHandleLargeBatches()
    {
        _collectionMock
            .Setup(x => x.UpsertAsync(It.IsAny<string>(), It.IsAny<DataPoint>(), It.IsAny<UpsertOptions>()))
            .ReturnsAsync(Mock.Of<IMutationResult>());

        var dataPoints = Enumerable.Range(0, 500).Select(i => new DataPoint
        {
            Id = $"TLM_{i:D4}::2026-01-01T00:00:00.{i:D3}Z",
            Value = i,
            Ust = $"2026-01-01T00:00:00.{i:D3}Z",
            UniqueIdentifier = $"TLM_{i:D4}",
            IngestedAt = DateTime.UtcNow
        }).ToList();

        var result = await _service.BatchUpsertAsync(dataPoints);

        result.Should().Be(500);
    }
}
