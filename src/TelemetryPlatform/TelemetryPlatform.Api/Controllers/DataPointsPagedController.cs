// =============================================================================
// DataPointsPagedController.cs
// Traces to: L2-3.1 (Skip/Offset Query Endpoint)
// Description: API controller providing skip/offset-based pagination for
//              telemetry data point queries via GET /api/datapoints/paged.
// =============================================================================

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using TelemetryPlatform.Core.DTOs;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Api.Controllers;

/// <summary>
/// Provides skip/offset-based paging for telemetry data point queries.
/// GET /api/datapoints/paged
/// </summary>
[ApiController]
[Route("api/datapoints")]
public sealed class DataPointsPagedController : ControllerBase
{
    private readonly IDataPointRepository _repository;
    private readonly ILogger<DataPointsPagedController> _logger;

    public DataPointsPagedController(
        IDataPointRepository repository,
        ILogger<DataPointsPagedController> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Queries data points with skip/offset pagination.
    /// </summary>
    /// <param name="request">
    /// Query parameters bound from the query string:
    /// - uniqueIdentifiers: comma-separated list of identifiers
    /// - startUst: start of UST range (ISO 8601, inclusive)
    /// - endUst: end of UST range (ISO 8601, inclusive)
    /// - page: 1-based page number (default 1)
    /// - pageSize: items per page (default 100, max 1000)
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// 200 OK with body { items: DataPoint[], page: int, pageSize: int, totalCount: long, totalPages: int }.
    /// 400 Bad Request if validation fails.
    /// </returns>
    [HttpGet("paged")]
    [ProducesResponseType(typeof(OffsetPagedResult<DataPoint>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetPaged(
        [FromQuery] OffsetQueryRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            _logger.LogWarning("Invalid offset paging request: {@Errors}", ModelState);
            return ValidationProblem(ModelState);
        }

        var identifiers = request.GetParsedIdentifiers();

        _logger.LogInformation(
            "Offset paged query: identifiers={Identifiers}, startUst={StartUst}, endUst={EndUst}, page={Page}, pageSize={PageSize}",
            string.Join(", ", identifiers),
            request.StartUst,
            request.EndUst,
            request.Page,
            request.PageSize);

        var result = await _repository.GetByPageAsync(
            identifiers,
            request.StartUst,
            request.EndUst,
            request.Page,
            request.PageSize,
            cancellationToken);

        return Ok(result);
    }
}
