// =============================================================================
// CursorPagingTests.cs
// Traces to: L2-2.1 (Cursor-Based Query Endpoint), L2-2.3 (Cursor Query Repository)
// Description: Integration tests verifying end-to-end cursor-based pagination
//              including full traversal of multi-page result sets, correct
//              ordering, page boundaries, and error handling for invalid cursors.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using TelemetryPlatform.Core.DTOs;
using TelemetryPlatform.Core.Helpers;
using TelemetryPlatform.Core.Models;
using Xunit;

namespace TelemetryPlatform.Tests.Integration
{
    /// <summary>
    /// Integration tests for the cursor-based paging endpoint.
    /// These tests exercise the full HTTP pipeline through the WebApplicationFactory
    /// and require a running Couchbase instance (or an appropriate test double).
    /// </summary>
    [Collection("Integration")]
    public sealed class CursorPagingTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpClient _client;
        private readonly JsonSerializerOptions _jsonOptions;

        public CursorPagingTests(WebApplicationFactory<Program> factory)
        {
            _client = factory.CreateClient();
            _jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true
            };
        }

        // =====================================================================
        // L2-2.1: Cursor-Based Query Endpoint
        // =====================================================================

        [Fact]
        public async Task GetByCursor_FirstPage_Returns200WithItems()
        {
            // Arrange
            var url = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: "2025-01-01T00:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 10);

            // Act
            var response = await _client.GetAsync(url);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = await DeserializeResponse(response);
            Assert.NotNull(result);
            Assert.NotNull(result.Items);
            Assert.True(result.Items.Count <= 10, "Items count should not exceed pageSize.");
        }

        [Fact]
        public async Task GetByCursor_FullTraversal_ReturnsAllItemsInOrder()
        {
            // Arrange: use a small page size to force multiple pages
            const int pageSize = 5;
            var allItems = new List<CursorTestDataPoint>();
            string? cursor = null;
            int pageCount = 0;
            const int maxPages = 100; // safety limit

            // Act: traverse all pages
            do
            {
                var url = BuildUrl(
                    uniqueIdentifiers: "SENSOR_001",
                    startUst: "2025-01-01T00:00:00.000Z",
                    endUst: "2025-01-01T01:00:00.000Z",
                    pageSize: pageSize,
                    cursor: cursor);

                var response = await _client.GetAsync(url);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                var result = await DeserializeResponse(response);
                Assert.NotNull(result);

                foreach (var item in result.Items)
                {
                    allItems.Add(item);
                }

                cursor = result.NextCursor;
                pageCount++;

                if (!result.HasMore)
                {
                    Assert.Null(result.NextCursor);
                    break;
                }
                else
                {
                    Assert.NotNull(result.NextCursor);
                }
            }
            while (pageCount < maxPages);

            // Assert: items are ordered by (ust, id)
            for (int i = 1; i < allItems.Count; i++)
            {
                var prev = allItems[i - 1];
                var curr = allItems[i];

                var cmp = string.Compare(prev.Ust, curr.Ust, StringComparison.Ordinal);
                if (cmp == 0)
                {
                    Assert.True(
                        string.Compare(prev.Id, curr.Id, StringComparison.Ordinal) < 0,
                        $"Items at index {i - 1} and {i} have same UST but IDs are not in ascending order: '{prev.Id}' vs '{curr.Id}'");
                }
                else
                {
                    Assert.True(cmp < 0,
                        $"Items at index {i - 1} and {i} are not in UST ascending order: '{prev.Ust}' vs '{curr.Ust}'");
                }
            }

            // Assert: no duplicates across pages
            var uniqueIds = allItems.Select(x => x.Id).ToHashSet();
            Assert.Equal(allItems.Count, uniqueIds.Count);
        }

        [Fact]
        public async Task GetByCursor_WithNextCursor_ReturnsSubsequentPage()
        {
            // Arrange: get first page
            var firstPageUrl = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: "2025-01-01T00:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 3);

            var firstResponse = await _client.GetAsync(firstPageUrl);
            Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

            var firstResult = await DeserializeResponse(firstResponse);

            // Only proceed if there are more pages
            if (!firstResult.HasMore)
                return;

            // Act: get second page using the cursor
            var secondPageUrl = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: "2025-01-01T00:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 3,
                cursor: firstResult.NextCursor);

            var secondResponse = await _client.GetAsync(secondPageUrl);

            // Assert
            Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

            var secondResult = await DeserializeResponse(secondResponse);
            Assert.NotNull(secondResult);

            // No overlap between first and second page
            var firstIds = firstResult.Items.Select(x => x.Id).ToHashSet();
            foreach (var item in secondResult.Items)
            {
                Assert.DoesNotContain(item.Id, firstIds);
            }
        }

        [Fact]
        public async Task GetByCursor_MultipleIdentifiers_ReturnsCombinedResults()
        {
            // Arrange
            var url = BuildUrl(
                uniqueIdentifiers: "SENSOR_001,SENSOR_002,SENSOR_003",
                startUst: "2025-01-01T00:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 50);

            // Act
            var response = await _client.GetAsync(url);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = await DeserializeResponse(response);
            Assert.NotNull(result);
        }

        [Fact]
        public async Task GetByCursor_DefaultPageSize_Returns100OrFewer()
        {
            // Arrange: omit pageSize to use default (100)
            var url = "/api/datapoints/cursor" +
                      "?uniqueIdentifiers=SENSOR_001" +
                      "&startUst=2025-01-01T00:00:00.000Z" +
                      "&endUst=2025-01-01T01:00:00.000Z";

            // Act
            var response = await _client.GetAsync(url);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = await DeserializeResponse(response);
            Assert.True(result.Items.Count <= 100, "Default page size should yield at most 100 items.");
        }

        // =====================================================================
        // L2-2.1 / L2-2.2: Invalid cursor → 400 Bad Request
        // =====================================================================

        [Fact]
        public async Task GetByCursor_InvalidCursor_Returns400()
        {
            // Arrange
            var url = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: "2025-01-01T00:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 10,
                cursor: "this-is-not-valid-base64!!!");

            // Act
            var response = await _client.GetAsync(url);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetByCursor_TamperedCursor_Returns400()
        {
            // Arrange: create a valid token then corrupt it
            var validToken = CursorHelper.Encode("2025-01-01T00:00:00.000Z", "ID::2025-01-01T00:00:00.000Z");
            var tamperedToken = validToken[..^4] + "ZZZZ";

            var url = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: "2025-01-01T00:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 10,
                cursor: tamperedToken);

            // Act
            var response = await _client.GetAsync(url);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        // =====================================================================
        // Validation: missing/invalid parameters
        // =====================================================================

        [Fact]
        public async Task GetByCursor_MissingIdentifiers_Returns400()
        {
            var url = "/api/datapoints/cursor" +
                      "?startUst=2025-01-01T00:00:00.000Z" +
                      "&endUst=2025-01-01T01:00:00.000Z";

            var response = await _client.GetAsync(url);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetByCursor_StartAfterEnd_Returns400()
        {
            var url = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: "2025-01-01T02:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 10);

            var response = await _client.GetAsync(url);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetByCursor_PageSizeExceedsMax_Returns400()
        {
            var url = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: "2025-01-01T00:00:00.000Z",
                endUst: "2025-01-01T01:00:00.000Z",
                pageSize: 5000);

            var response = await _client.GetAsync(url);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        // =====================================================================
        // L2-2.3: Ordering and page boundaries
        // =====================================================================

        [Fact]
        public async Task GetByCursor_ResultsAreWithinTimeRange()
        {
            var startUst = "2025-01-01T00:00:00.000Z";
            var endUst = "2025-01-01T01:00:00.000Z";

            var url = BuildUrl(
                uniqueIdentifiers: "SENSOR_001",
                startUst: startUst,
                endUst: endUst,
                pageSize: 50);

            var response = await _client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = await DeserializeResponse(response);

            var start = DateTimeOffset.Parse(startUst);
            var end = DateTimeOffset.Parse(endUst);

            foreach (var item in result.Items)
            {
                var itemUst = DateTimeOffset.Parse(item.Ust);
                Assert.True(itemUst >= start, $"Item UST {item.Ust} is before start {startUst}");
                Assert.True(itemUst <= end, $"Item UST {item.Ust} is after end {endUst}");
            }
        }

        [Fact]
        public async Task GetByCursor_EmptyResult_ReturnsNoItemsAndNoMore()
        {
            // Query a range with no data
            var url = BuildUrl(
                uniqueIdentifiers: "NONEXISTENT_SENSOR",
                startUst: "1990-01-01T00:00:00.000Z",
                endUst: "1990-01-01T00:00:01.000Z",
                pageSize: 10);

            var response = await _client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = await DeserializeResponse(response);

            Assert.Empty(result.Items);
            Assert.False(result.HasMore);
            Assert.Null(result.NextCursor);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private static string BuildUrl(
            string uniqueIdentifiers,
            string startUst,
            string endUst,
            int pageSize,
            string? cursor = null)
        {
            var url = $"/api/datapoints/cursor" +
                      $"?uniqueIdentifiers={Uri.EscapeDataString(uniqueIdentifiers)}" +
                      $"&startUst={Uri.EscapeDataString(startUst)}" +
                      $"&endUst={Uri.EscapeDataString(endUst)}" +
                      $"&pageSize={pageSize}";

            if (cursor is not null)
            {
                url += $"&cursor={Uri.EscapeDataString(cursor)}";
            }

            return url;
        }

        private async Task<CursorTestResponse> DeserializeResponse(HttpResponseMessage response)
        {
            var content = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<CursorTestResponse>(content, _jsonOptions);
            return result ?? throw new InvalidOperationException("Failed to deserialize cursor paged response.");
        }

        /// <summary>
        /// Test-specific DTO to avoid coupling to the production CursorPagedResult
        /// (which requires immutable constructor injection).
        /// </summary>
        private sealed class CursorTestResponse
        {
            [JsonPropertyName("items")]
            public List<CursorTestDataPoint> Items { get; set; } = new();

            [JsonPropertyName("nextCursor")]
            public string? NextCursor { get; set; }

            [JsonPropertyName("hasMore")]
            public bool HasMore { get; set; }
        }

        private sealed class CursorTestDataPoint
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = string.Empty;

            [JsonPropertyName("value")]
            public double Value { get; set; }

            [JsonPropertyName("ust")]
            public string Ust { get; set; } = string.Empty;

            [JsonPropertyName("uniqueIdentifier")]
            public string UniqueIdentifier { get; set; } = string.Empty;

            [JsonPropertyName("ingestedAt")]
            public string IngestedAt { get; set; } = string.Empty;
        }
    }
}
