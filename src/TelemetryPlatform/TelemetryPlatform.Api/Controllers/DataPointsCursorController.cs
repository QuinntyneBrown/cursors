// =============================================================================
// DataPointsCursorController.cs
// Traces to: L2-2.1 (Cursor-Based Query Endpoint)
// Description: API controller exposing the cursor-based paging endpoint for
//              data point queries. Validates request parameters and cursor
//              tokens, delegates to the repository, and assembles the paged
//              response.
// =============================================================================

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using TelemetryPlatform.Core.DTOs;
using TelemetryPlatform.Core.Helpers;
using TelemetryPlatform.Core.Interfaces;

namespace TelemetryPlatform.Api.Controllers
{
    /// <summary>
    /// Provides the cursor-based paging endpoint for querying data points.
    /// </summary>
    [ApiController]
    [Route("api/datapoints")]
    [Produces("application/json")]
    public sealed class DataPointsCursorController : ControllerBase
    {
        private readonly IDataPointRepository _repository;
        private readonly ILogger<DataPointsCursorController> _logger;

        public DataPointsCursorController(
            IDataPointRepository repository,
            ILogger<DataPointsCursorController> logger)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Queries data points using cursor-based (keyset) pagination.
        /// </summary>
        /// <param name="request">Query parameters bound from the query string.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A paged result containing items, a next cursor token, and a hasMore flag.</returns>
        /// <response code="200">Returns the paged data points.</response>
        /// <response code="400">Invalid parameters or tampered cursor token.</response>
        /// <response code="500">Internal server error.</response>
        [HttpGet("cursor")]
        [ProducesResponseType(typeof(CursorPagedResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetByCursor(
            [FromQuery] CursorQueryRequest request,
            CancellationToken cancellationToken = default)
        {
            // Model validation (Required, Range, IValidatableObject)
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var identifiers = request.GetParsedIdentifiers();

            // Decode cursor if provided
            CursorPayload? cursorPayload = null;
            if (!string.IsNullOrWhiteSpace(request.Cursor))
            {
                if (!CursorHelper.TryDecode(request.Cursor, out cursorPayload))
                {
                    _logger.LogWarning(
                        "Received invalid cursor token from client. Token prefix: {TokenPrefix}",
                        request.Cursor.Length > 10 ? request.Cursor[..10] + "..." : request.Cursor);

                    return Problem(
                        title: "Invalid Cursor",
                        detail: "The provided cursor token is invalid or has been tampered with.",
                        statusCode: StatusCodes.Status400BadRequest);
                }
            }

            try
            {
                // Request pageSize + 1 rows to detect whether more pages exist
                var fetchSize = request.PageSize + 1;

                var allItems = await _repository.GetByCursorAsync(
                    identifiers,
                    request.StartUst,
                    request.EndUst,
                    fetchSize,
                    cursorPayload?.LastUst,
                    cursorPayload?.LastId,
                    cancellationToken);

                bool hasMore = allItems.Count > request.PageSize;

                // Trim the extra sentinel row if present
                var pageItems = hasMore
                    ? allItems.GetRange(0, request.PageSize)
                    : allItems;

                // Build next cursor from the last item on this page
                string? nextCursor = null;
                if (hasMore && pageItems.Count > 0)
                {
                    var lastItem = pageItems[^1];
                    nextCursor = CursorHelper.Encode(lastItem.Ust, lastItem.Id);
                }

                var result = new CursorPagedResult(pageItems, nextCursor, hasMore);

                _logger.LogDebug(
                    "Cursor query returned {Count} items, hasMore={HasMore}",
                    pageItems.Count,
                    hasMore);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error executing cursor-based data point query.");
                return Problem(
                    title: "Internal Server Error",
                    detail: "An error occurred while querying data points.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }
    }
}
