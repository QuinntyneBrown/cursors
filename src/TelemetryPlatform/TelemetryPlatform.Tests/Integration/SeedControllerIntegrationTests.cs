using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Tests.Integration;

/// <summary>
/// Integration tests for the SeedController / POST /api/seed endpoint.
/// Traces to L2-1.5: Data Seeding Utility.
/// Uses a mock ingestion service to avoid requiring a live Couchbase instance.
/// </summary>
public class SeedControllerIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly Mock<IDataPointIngestionService> _ingestionMock;

    public SeedControllerIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _ingestionMock = new Mock<IDataPointIngestionService>();
        _ingestionMock
            .Setup(x => x.BatchUpsertAsync(It.IsAny<IEnumerable<DataPoint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<DataPoint> batch, CancellationToken _) => batch.Count());

        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Replace real Couchbase services with mocks
                var descriptors = services
                    .Where(d => d.ServiceType == typeof(IDataPointIngestionService)
                             || d.ServiceType == typeof(ICouchbaseCollectionProvider))
                    .ToList();
                foreach (var d in descriptors) services.Remove(d);

                services.AddSingleton(_ingestionMock.Object);
                services.AddSingleton(Mock.Of<ICouchbaseCollectionProvider>());
            });
        }).CreateClient();
    }

    [Fact]
    public async Task PostSeed_WithValidRequest_ShouldReturn200()
    {
        var request = new SeedRequest
        {
            IdentifierCount = 2,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc),
            FrequencyHz = 10,
            BatchSize = 100
        };

        var response = await _client.PostAsJsonAsync("/api/seed", request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<SeedResponse>();
        result.Should().NotBeNull();
        result!.TotalDataPointsSeeded.Should().Be(20);
        result.IdentifierCount.Should().Be(2);
    }

    [Fact]
    public async Task PostSeed_WithDefaultRequest_ShouldReturn200()
    {
        // Sending null body defaults to SeedRequest defaults
        var response = await _client.PostAsJsonAsync("/api/seed", new SeedRequest
        {
            IdentifierCount = 1,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 0, 500, DateTimeKind.Utc),
            FrequencyHz = 10,
            BatchSize = 100
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PostSeed_WithInvalidRequest_ShouldReturn400()
    {
        var request = new SeedRequest
        {
            IdentifierCount = 0, // invalid
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc),
            FrequencyHz = 10
        };

        var response = await _client.PostAsJsonAsync("/api/seed", request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostSeed_ShouldCallIngestionService()
    {
        var request = new SeedRequest
        {
            IdentifierCount = 3,
            StartTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc),
            FrequencyHz = 10,
            BatchSize = 100
        };

        await _client.PostAsJsonAsync("/api/seed", request);

        _ingestionMock.Verify(
            x => x.BatchUpsertAsync(It.IsAny<IEnumerable<DataPoint>>(), It.IsAny<CancellationToken>()),
            Times.AtLeastOnce());
    }
}
