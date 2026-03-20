using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;
using TelemetryPlatform.Infrastructure.Services;

namespace TelemetryPlatform.Tests.Unit;

/// <summary>
/// Unit tests for DataSeedingService.
/// Traces to L2-1.5: Data Seeding Utility.
/// </summary>
public class DataSeedingServiceTests
{
    private readonly Mock<IDataPointIngestionService> _ingestionMock;
    private readonly DataSeedingService _service;

    public DataSeedingServiceTests()
    {
        _ingestionMock = new Mock<IDataPointIngestionService>();
        _ingestionMock
            .Setup(x => x.BatchUpsertAsync(It.IsAny<IEnumerable<DataPoint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<DataPoint> batch, CancellationToken _) => batch.Count());

        var loggerMock = new Mock<ILogger<DataSeedingService>>();
        _service = new DataSeedingService(_ingestionMock.Object, loggerMock.Object);
    }

    [Fact]
    public async Task SeedAsync_ShouldGenerateCorrectNumberOfDataPoints()
    {
        // Arrange: 2 identifiers, 1 second at 10 Hz = 20 data points
        var request = new SeedRequest
        {
            IdentifierCount = 2,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc),
            FrequencyHz = 10,
            BatchSize = 100
        };

        // Act
        var response = await _service.SeedAsync(request);

        // Assert
        response.TotalDataPointsSeeded.Should().Be(20);
        response.IdentifierCount.Should().Be(2);
        response.FrequencyHz.Should().Be(10);
    }

    [Fact]
    public async Task SeedAsync_ShouldCallIngestionServiceWithBatches()
    {
        var request = new SeedRequest
        {
            IdentifierCount = 5,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc),
            FrequencyHz = 10,
            BatchSize = 20
        };

        await _service.SeedAsync(request);

        // 5 identifiers * 10 samples = 50 data points, in batches of 20 = 3 calls (20+20+10)
        _ingestionMock.Verify(
            x => x.BatchUpsertAsync(It.IsAny<IEnumerable<DataPoint>>(), It.IsAny<CancellationToken>()),
            Times.AtLeast(2));
    }

    [Fact]
    public async Task SeedAsync_ShouldThrow_WhenEndTimeBeforeStartTime()
    {
        var request = new SeedRequest
        {
            IdentifierCount = 1,
            StartTime = new DateTime(2026, 1, 1, 1, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            FrequencyHz = 10
        };

        var act = () => _service.SeedAsync(request);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SeedAsync_ShouldThrow_WhenIdentifierCountIsZero()
    {
        var request = new SeedRequest
        {
            IdentifierCount = 0,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc),
            FrequencyHz = 10
        };

        var act = () => _service.SeedAsync(request);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SeedAsync_DataPoints_ShouldHaveCorrectFormat()
    {
        var capturedBatches = new List<List<DataPoint>>();
        _ingestionMock
            .Setup(x => x.BatchUpsertAsync(It.IsAny<IEnumerable<DataPoint>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<DataPoint>, CancellationToken>((batch, _) =>
                capturedBatches.Add(batch.ToList()))
            .ReturnsAsync((IEnumerable<DataPoint> batch, CancellationToken _) => batch.Count());

        var request = new SeedRequest
        {
            IdentifierCount = 1,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 0, 500, DateTimeKind.Utc),
            FrequencyHz = 10,
            BatchSize = 100
        };

        await _service.SeedAsync(request);

        var allPoints = capturedBatches.SelectMany(b => b).ToList();
        allPoints.Should().NotBeEmpty();

        var first = allPoints.First();
        first.UniqueIdentifier.Should().StartWith("TLM_");
        first.Id.Should().Contain("::");
        first.Ust.Should().MatchRegex(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z");
        first.IngestedAt.Should().NotBe(default);
    }

    [Fact]
    public async Task SeedAsync_ShouldBeCancellable()
    {
        var cts = new CancellationTokenSource();
        var callCount = 0;

        _ingestionMock
            .Setup(x => x.BatchUpsertAsync(It.IsAny<IEnumerable<DataPoint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<DataPoint> batch, CancellationToken _) =>
            {
                callCount++;
                if (callCount >= 2) cts.Cancel();
                return batch.Count();
            });

        var request = new SeedRequest
        {
            IdentifierCount = 100,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 10, 0, DateTimeKind.Utc),
            FrequencyHz = 10,
            BatchSize = 100
        };

        var act = () => _service.SeedAsync(request, cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
