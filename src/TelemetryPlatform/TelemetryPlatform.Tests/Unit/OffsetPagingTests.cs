// =============================================================================
// OffsetPagingTests.cs
// Traces to: L2-3.1 (Skip/Offset Query Endpoint), L2-3.2 (Skip/Offset Query Repository)
// Description: Unit tests for offset-based paging DTOs, controller, and model.
// =============================================================================

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using TelemetryPlatform.Api.Controllers;
using TelemetryPlatform.Core.DTOs;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;
using Xunit;

namespace TelemetryPlatform.Tests.Unit;

/// <summary>
/// Unit tests for offset-based paging DTOs and controller logic.
/// </summary>
public class OffsetPagingTests
{
    #region OffsetPagedResult Tests

    [Fact]
    public void OffsetPagedResult_CalculatesTotalPages_Evenly()
    {
        var result = new OffsetPagedResult<DataPoint>(
            Array.Empty<DataPoint>(), page: 1, pageSize: 100, totalCount: 500);

        Assert.Equal(5, result.TotalPages);
    }

    [Fact]
    public void OffsetPagedResult_CalculatesTotalPages_WithRemainder()
    {
        var result = new OffsetPagedResult<DataPoint>(
            Array.Empty<DataPoint>(), page: 1, pageSize: 100, totalCount: 501);

        Assert.Equal(6, result.TotalPages);
    }

    [Fact]
    public void OffsetPagedResult_ZeroTotalCount_ReturnsZeroPages()
    {
        var result = new OffsetPagedResult<DataPoint>(
            Array.Empty<DataPoint>(), page: 1, pageSize: 100, totalCount: 0);

        Assert.Equal(0, result.TotalPages);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void OffsetPagedResult_SingleItem_ReturnsOnePage()
    {
        var items = new List<DataPoint>
        {
            new DataPoint
            {
                Id = "SENS01::2026-01-01T00:00:00.000Z",
                Value = 42.0,
                Ust = "2026-01-01T00:00:00.000Z",
                UniqueIdentifier = "SENS01",
                IngestedAt = DateTime.UtcNow
            }
        };

        var result = new OffsetPagedResult<DataPoint>(items, page: 1, pageSize: 100, totalCount: 1);

        Assert.Equal(1, result.TotalPages);
        Assert.Single(result.Items);
        Assert.Equal(1, result.Page);
        Assert.Equal(100, result.PageSize);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public void OffsetPagedResult_NullItems_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new OffsetPagedResult<DataPoint>(null!, page: 1, pageSize: 100, totalCount: 0));
    }

    [Fact]
    public void OffsetPagedResult_LargeTotalCount_CalculatesCorrectly()
    {
        // 3 million data points (500 identifiers x 10 Hz x 10 minutes)
        var result = new OffsetPagedResult<DataPoint>(
            Array.Empty<DataPoint>(), page: 1, pageSize: 1000, totalCount: 3_000_000);

        Assert.Equal(3000, result.TotalPages);
    }

    [Fact]
    public void OffsetPagedResult_SerializesToExpectedJson()
    {
        var items = new List<DataPoint>
        {
            new DataPoint
            {
                Id = "THRST01::2026-03-20T10:00:00.000Z",
                Value = 98.6,
                Ust = "2026-03-20T10:00:00.000Z",
                UniqueIdentifier = "THRST01",
                IngestedAt = new DateTime(2026, 3, 20, 10, 0, 1, DateTimeKind.Utc)
            }
        };

        var result = new OffsetPagedResult<DataPoint>(items, page: 2, pageSize: 50, totalCount: 150);
        var json = JsonSerializer.Serialize(result);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(2, root.GetProperty("Page").GetInt32());
        Assert.Equal(50, root.GetProperty("PageSize").GetInt32());
        Assert.Equal(150, root.GetProperty("TotalCount").GetInt64());
        Assert.Equal(3, root.GetProperty("TotalPages").GetInt32());
        Assert.Equal(1, root.GetProperty("Items").GetArrayLength());
    }

    #endregion

    #region OffsetQueryRequest Tests

    [Fact]
    public void OffsetQueryRequest_DefaultValues_AreCorrect()
    {
        var request = new OffsetQueryRequest();

        Assert.Equal(1, request.Page);
        Assert.Equal(100, request.PageSize);
    }

    [Fact]
    public void OffsetQueryRequest_ParsesCommaSeparatedIdentifiers()
    {
        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "THRST01, THRST02, TEMP03"
        };

        var ids = request.GetParsedIdentifiers();

        Assert.Equal(3, ids.Count);
        Assert.Contains("THRST01", ids);
        Assert.Contains("THRST02", ids);
        Assert.Contains("TEMP03", ids);
    }

    [Fact]
    public void OffsetQueryRequest_DeduplicatesIdentifiers()
    {
        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "THRST01,THRST01,THRST02"
        };

        var ids = request.GetParsedIdentifiers();

        Assert.Equal(2, ids.Count);
    }

    [Fact]
    public void OffsetQueryRequest_TrimsWhitespace()
    {
        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "  THRST01  ,  THRST02  "
        };

        var ids = request.GetParsedIdentifiers();

        Assert.Equal(2, ids.Count);
        Assert.Equal("THRST01", ids[0]);
        Assert.Equal("THRST02", ids[1]);
    }

    [Fact]
    public void OffsetQueryRequest_EmptyString_ReturnsEmptyList()
    {
        var request = new OffsetQueryRequest { UniqueIdentifiers = "" };
        Assert.Empty(request.GetParsedIdentifiers());
    }

    [Fact]
    public void OffsetQueryRequest_Validation_InvalidDateRange_Fails()
    {
        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "THRST01",
            StartUst = "2026-03-20T12:00:00.000Z",
            EndUst = "2026-03-20T11:00:00.000Z", // end before start
            Page = 1,
            PageSize = 100
        };

        var context = new System.ComponentModel.DataAnnotations.ValidationContext(request);
        var errors = request.Validate(context).ToList();

        Assert.Contains(errors, e => e.ErrorMessage!.Contains("StartUst must be before EndUst"));
    }

    [Fact]
    public void OffsetQueryRequest_Validation_InvalidDates_Fails()
    {
        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "THRST01",
            StartUst = "not-a-date",
            EndUst = "also-not-a-date",
            Page = 1,
            PageSize = 100
        };

        var context = new System.ComponentModel.DataAnnotations.ValidationContext(request);
        var errors = request.Validate(context).ToList();

        Assert.True(errors.Count >= 2, "Should have validation errors for both invalid dates.");
    }

    [Fact]
    public void OffsetQueryRequest_Validation_ValidRequest_NoErrors()
    {
        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "THRST01,TEMP02",
            StartUst = "2026-03-20T10:00:00.000Z",
            EndUst = "2026-03-20T10:10:00.000Z",
            Page = 1,
            PageSize = 100
        };

        var context = new System.ComponentModel.DataAnnotations.ValidationContext(request);
        var errors = request.Validate(context).ToList();

        Assert.Empty(errors);
    }

    #endregion

    #region DataPointsPagedController Tests

    [Fact]
    public async Task Controller_GetPaged_ReturnsOkWithPagedResult()
    {
        // Arrange
        var mockRepo = new Mock<IDataPointRepository>();
        var mockLogger = new Mock<ILogger<DataPointsPagedController>>();

        var expectedItems = new List<DataPoint>
        {
            new DataPoint
            {
                Id = "THRST01::2026-03-20T10:00:00.000Z",
                Value = 98.6,
                Ust = "2026-03-20T10:00:00.000Z",
                UniqueIdentifier = "THRST01",
                IngestedAt = new DateTime(2026, 3, 20, 10, 0, 1, DateTimeKind.Utc)
            }
        };

        var expectedResult = new OffsetPagedResult<DataPoint>(
            expectedItems, page: 1, pageSize: 100, totalCount: 1);

        mockRepo.Setup(r => r.GetByPageAsync(
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        var controller = new DataPointsPagedController(mockRepo.Object, mockLogger.Object);

        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "THRST01",
            StartUst = "2026-03-20T10:00:00.000Z",
            EndUst = "2026-03-20T10:10:00.000Z",
            Page = 1,
            PageSize = 100
        };

        // Act
        var actionResult = await controller.GetPaged(request, CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var pagedResult = Assert.IsType<OffsetPagedResult<DataPoint>>(okResult.Value);
        Assert.Equal(1, pagedResult.Page);
        Assert.Equal(100, pagedResult.PageSize);
        Assert.Equal(1, pagedResult.TotalCount);
        Assert.Equal(1, pagedResult.TotalPages);
        Assert.Single(pagedResult.Items);
    }

    [Fact]
    public async Task Controller_GetPaged_CallsRepositoryWithCorrectParameters()
    {
        // Arrange
        var mockRepo = new Mock<IDataPointRepository>();
        var mockLogger = new Mock<ILogger<DataPointsPagedController>>();

        mockRepo.Setup(r => r.GetByPageAsync(
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OffsetPagedResult<DataPoint>(
                Array.Empty<DataPoint>(), 3, 50, 200));

        var controller = new DataPointsPagedController(mockRepo.Object, mockLogger.Object);

        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "THRST01,TEMP02",
            StartUst = "2026-03-20T10:00:00.000Z",
            EndUst = "2026-03-20T10:10:00.000Z",
            Page = 3,
            PageSize = 50
        };

        // Act
        await controller.GetPaged(request, CancellationToken.None);

        // Assert
        mockRepo.Verify(r => r.GetByPageAsync(
            It.Is<IReadOnlyList<string>>(ids => ids.Count == 2 && ids.Contains("THRST01") && ids.Contains("TEMP02")),
            "2026-03-20T10:00:00.000Z",
            "2026-03-20T10:10:00.000Z",
            3,
            50,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Controller_GetPaged_ReturnsEmptyPage_WhenNoData()
    {
        // Arrange
        var mockRepo = new Mock<IDataPointRepository>();
        var mockLogger = new Mock<ILogger<DataPointsPagedController>>();

        mockRepo.Setup(r => r.GetByPageAsync(
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OffsetPagedResult<DataPoint>(
                Array.Empty<DataPoint>(), 1, 100, 0));

        var controller = new DataPointsPagedController(mockRepo.Object, mockLogger.Object);

        var request = new OffsetQueryRequest
        {
            UniqueIdentifiers = "NONEXISTENT",
            StartUst = "2026-03-20T10:00:00.000Z",
            EndUst = "2026-03-20T10:10:00.000Z",
            Page = 1,
            PageSize = 100
        };

        // Act
        var actionResult = await controller.GetPaged(request, CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var pagedResult = Assert.IsType<OffsetPagedResult<DataPoint>>(okResult.Value);
        Assert.Equal(0, pagedResult.TotalCount);
        Assert.Equal(0, pagedResult.TotalPages);
        Assert.Empty(pagedResult.Items);
    }

    [Fact]
    public void Controller_NullRepository_ThrowsArgumentNullException()
    {
        var mockLogger = new Mock<ILogger<DataPointsPagedController>>();

        Assert.Throws<ArgumentNullException>(() =>
            new DataPointsPagedController(null!, mockLogger.Object));
    }

    [Fact]
    public void Controller_NullLogger_ThrowsArgumentNullException()
    {
        var mockRepo = new Mock<IDataPointRepository>();

        Assert.Throws<ArgumentNullException>(() =>
            new DataPointsPagedController(mockRepo.Object, null!));
    }

    #endregion

    #region DataPoint Model Tests

    [Fact]
    public void DataPoint_SerializationRoundTrip_PreservesAllProperties()
    {
        var original = new DataPoint
        {
            Id = "THRST01::2026-03-20T10:00:00.123Z",
            Value = 3.14159,
            Ust = "2026-03-20T10:00:00.123Z",
            UniqueIdentifier = "THRST01",
            IngestedAt = new DateTime(2026, 3, 20, 10, 0, 1, 456, DateTimeKind.Utc)
        };

        var json = JsonSerializer.Serialize(original);
        var deserialized = JsonSerializer.Deserialize<DataPoint>(json);

        Assert.NotNull(deserialized);
        Assert.Equal(original.Id, deserialized.Id);
        Assert.Equal(original.Value, deserialized.Value);
        Assert.Equal(original.Ust, deserialized.Ust);
        Assert.Equal(original.UniqueIdentifier, deserialized.UniqueIdentifier);
        Assert.Equal(original.IngestedAt, deserialized.IngestedAt);
    }

    [Fact]
    public void DataPoint_JsonPropertyNames_MatchCouchbaseSchema()
    {
        var dataPoint = new DataPoint
        {
            Id = "SENS01::2026-01-01T00:00:00.000Z",
            Value = 42.0,
            Ust = "2026-01-01T00:00:00.000Z",
            UniqueIdentifier = "SENS01",
            IngestedAt = new DateTime(2026, 1, 1, 0, 0, 0, 500, DateTimeKind.Utc)
        };

        var json = JsonSerializer.Serialize(dataPoint);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.True(root.TryGetProperty("id", out _), "JSON must contain 'id' property.");
        Assert.True(root.TryGetProperty("value", out _), "JSON must contain 'value' property.");
        Assert.True(root.TryGetProperty("ust", out _), "JSON must contain 'ust' property.");
        Assert.True(root.TryGetProperty("uniqueIdentifier", out _), "JSON must contain 'uniqueIdentifier' property.");
        Assert.True(root.TryGetProperty("ingestedAt", out _), "JSON must contain 'ingestedAt' property.");
    }

    #endregion
}
