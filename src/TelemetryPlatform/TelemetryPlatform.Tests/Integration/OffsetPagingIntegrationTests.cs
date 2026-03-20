// =============================================================================
// OffsetPagingIntegrationTests.cs
// Traces to: L2-3.1 (Skip/Offset Query Endpoint), L2-3.2 (Skip/Offset Query Repository)
// Description: Integration tests verifying end-to-end HTTP behavior of
//              GET /api/datapoints/paged using WebApplicationFactory with a
//              stubbed repository (no live Couchbase required).
// =============================================================================

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TelemetryPlatform.Core.DTOs;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;
using Xunit;

namespace TelemetryPlatform.Tests.Integration;

/// <summary>
/// Integration tests for the GET /api/datapoints/paged endpoint.
/// Uses WebApplicationFactory with a stubbed repository to verify end-to-end HTTP behavior
/// without requiring a live Couchbase instance.
/// </summary>
public class OffsetPagingIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public OffsetPagingIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Remove any existing repository registration
                var descriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(IDataPointRepository));
                if (descriptor != null)
                    services.Remove(descriptor);

                // Register the in-memory stub repository
                services.AddSingleton<IDataPointRepository>(new StubDataPointRepository());
            });
        });
    }

    [Fact]
    public async Task GetPaged_ValidRequest_ReturnsOkWithCorrectStructure()
    {
        // Arrange
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=50";

        // Act
        var response = await client.GetAsync(url);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.True(root.TryGetProperty("items", out _) || root.TryGetProperty("Items", out _),
            "Response must contain 'items' array.");
        Assert.True(root.TryGetProperty("page", out _) || root.TryGetProperty("Page", out _),
            "Response must contain 'page' integer.");
        Assert.True(root.TryGetProperty("pageSize", out _) || root.TryGetProperty("PageSize", out _),
            "Response must contain 'pageSize' integer.");
        Assert.True(root.TryGetProperty("totalCount", out _) || root.TryGetProperty("TotalCount", out _),
            "Response must contain 'totalCount' long.");
        Assert.True(root.TryGetProperty("totalPages", out _) || root.TryGetProperty("TotalPages", out _),
            "Response must contain 'totalPages' integer.");
    }

    [Fact]
    public async Task GetPaged_Page1_ReturnsCorrectPageMetadata()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=50";

        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<OffsetPagedResult<DataPoint>>();

        Assert.NotNull(result);
        Assert.Equal(1, result.Page);
        Assert.Equal(50, result.PageSize);
        Assert.True(result.TotalCount >= 0);
        Assert.True(result.TotalPages >= 0);
    }

    [Fact]
    public async Task GetPaged_Page2_ReturnsDifferentDataSlice()
    {
        var client = _factory.CreateClient();

        // Fetch page 1
        var url1 = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=3";
        var response1 = await client.GetAsync(url1);
        response1.EnsureSuccessStatusCode();
        var page1 = await response1.Content.ReadFromJsonAsync<OffsetPagedResult<DataPoint>>();

        // Fetch page 2
        var url2 = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=2&pageSize=3";
        var response2 = await client.GetAsync(url2);
        response2.EnsureSuccessStatusCode();
        var page2 = await response2.Content.ReadFromJsonAsync<OffsetPagedResult<DataPoint>>();

        Assert.NotNull(page1);
        Assert.NotNull(page2);
        Assert.Equal(1, page1.Page);
        Assert.Equal(2, page2.Page);

        // Pages should contain different items since stub has 20 data points for THRST01
        if (page1.TotalCount > 3 && page2.Items.Count > 0)
        {
            var page1Ids = page1.Items.Select(i => i.Id).ToHashSet();
            var page2Ids = page2.Items.Select(i => i.Id).ToHashSet();
            Assert.False(page1Ids.SetEquals(page2Ids), "Page 1 and Page 2 should contain different data points.");
        }
    }

    [Fact]
    public async Task GetPaged_TotalCountAndTotalPages_AreConsistent()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=3";

        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<OffsetPagedResult<DataPoint>>();

        Assert.NotNull(result);
        var expectedTotalPages = result.PageSize > 0
            ? (int)Math.Ceiling((double)result.TotalCount / result.PageSize)
            : 0;
        Assert.Equal(expectedTotalPages, result.TotalPages);
    }

    [Fact]
    public async Task GetPaged_MissingIdentifiers_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=100";

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetPaged_PageSizeExceedsMax_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=9999";

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetPaged_PageZero_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=0&pageSize=100";

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetPaged_DefaultPageAndPageSize_AreApplied()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z";

        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<OffsetPagedResult<DataPoint>>();

        Assert.NotNull(result);
        Assert.Equal(1, result.Page);
        Assert.Equal(100, result.PageSize);
    }

    [Fact]
    public async Task GetPaged_MultipleIdentifiers_ReturnsData()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01,TEMP02&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=100";

        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<OffsetPagedResult<DataPoint>>();

        Assert.NotNull(result);
        Assert.True(result.TotalCount >= 0);
    }

    [Fact]
    public async Task GetPaged_ItemsOrderedByUstAscending()
    {
        var client = _factory.CreateClient();
        var url = "/api/datapoints/paged?uniqueIdentifiers=THRST01&startUst=2026-03-20T10:00:00.000Z&endUst=2026-03-20T10:10:00.000Z&page=1&pageSize=100";

        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<OffsetPagedResult<DataPoint>>();

        Assert.NotNull(result);
        for (int i = 1; i < result.Items.Count; i++)
        {
            Assert.True(
                string.Compare(result.Items[i - 1].Ust, result.Items[i].Ust, StringComparison.Ordinal) <= 0,
                $"Items must be ordered by UST ascending. Item {i - 1} ({result.Items[i - 1].Ust}) should be <= Item {i} ({result.Items[i].Ust}).");
        }
    }

    /// <summary>
    /// In-memory stub repository for integration testing without Couchbase.
    /// Implements the full IDataPointRepository interface with deterministic synthetic data.
    /// </summary>
    private sealed class StubDataPointRepository : IDataPointRepository
    {
        private static readonly List<DataPoint> SeedData;

        static StubDataPointRepository()
        {
            SeedData = new List<DataPoint>();
            var baseTime = DateTimeOffset.Parse("2026-03-20T10:00:00.000Z");

            // Generate 20 data points for THRST01 at 100ms intervals
            for (int i = 0; i < 20; i++)
            {
                var ust = baseTime.AddMilliseconds(i * 100).ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                SeedData.Add(new DataPoint
                {
                    Id = $"THRST01::{ust}",
                    Value = 98.6 + (i * 0.1),
                    Ust = ust,
                    UniqueIdentifier = "THRST01",
                    IngestedAt = baseTime.AddMilliseconds(i * 100 + 50).UtcDateTime
                });
            }

            // Generate 10 data points for TEMP02
            for (int i = 0; i < 10; i++)
            {
                var ust = baseTime.AddMilliseconds(i * 200).ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                SeedData.Add(new DataPoint
                {
                    Id = $"TEMP02::{ust}",
                    Value = 22.0 + (i * 0.5),
                    Ust = ust,
                    UniqueIdentifier = "TEMP02",
                    IngestedAt = baseTime.AddMilliseconds(i * 200 + 50).UtcDateTime
                });
            }
        }

        public Task<OffsetPagedResult<DataPoint>> GetByPageAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var filtered = SeedData
                .Where(dp => uniqueIdentifiers.Contains(dp.UniqueIdentifier))
                .Where(dp => string.Compare(dp.Ust, startUst, StringComparison.Ordinal) >= 0)
                .Where(dp => string.Compare(dp.Ust, endUst, StringComparison.Ordinal) <= 0)
                .OrderBy(dp => dp.Ust, StringComparer.Ordinal)
                .ToList();

            var totalCount = filtered.Count;
            var offset = (page - 1) * pageSize;
            var items = filtered.Skip(offset).Take(pageSize).ToList().AsReadOnly();

            return Task.FromResult(new OffsetPagedResult<DataPoint>(items, page, pageSize, totalCount));
        }

        public Task<List<DataPoint>> GetByCursorAsync(
            IReadOnlyList<string> uniqueIdentifiers,
            string startUst,
            string endUst,
            int limit,
            string? cursorUst,
            string? cursorId,
            CancellationToken cancellationToken = default)
        {
            // Stub implementation for cursor-based query (not exercised by offset tests)
            var filtered = SeedData
                .Where(dp => uniqueIdentifiers.Contains(dp.UniqueIdentifier))
                .Where(dp => string.Compare(dp.Ust, startUst, StringComparison.Ordinal) >= 0)
                .Where(dp => string.Compare(dp.Ust, endUst, StringComparison.Ordinal) <= 0)
                .OrderBy(dp => dp.Ust, StringComparer.Ordinal)
                .ThenBy(dp => dp.Id, StringComparer.Ordinal)
                .ToList();

            if (cursorUst != null && cursorId != null)
            {
                filtered = filtered
                    .Where(dp =>
                        string.Compare(dp.Ust, cursorUst, StringComparison.Ordinal) > 0 ||
                        (dp.Ust == cursorUst && string.Compare(dp.Id, cursorId, StringComparison.Ordinal) > 0))
                    .ToList();
            }

            return Task.FromResult(filtered.Take(limit).ToList());
        }
    }
}
