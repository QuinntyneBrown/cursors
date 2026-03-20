using Microsoft.AspNetCore.Mvc;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Api.Controllers;

/// <summary>
/// API controller for seeding the database with synthetic telemetry data.
/// Traces to L2-1.5: Data Seeding Utility.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class SeedController : ControllerBase
{
    private readonly IDataSeedingService _seedingService;
    private readonly ILogger<SeedController> _logger;

    public SeedController(
        IDataSeedingService seedingService,
        ILogger<SeedController> logger)
    {
        _seedingService = seedingService;
        _logger = logger;
    }

    /// <summary>
    /// Seeds the database with synthetic telemetry data points.
    /// POST /api/seed
    /// </summary>
    /// <param name="request">Seed configuration. If null, defaults are used.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Summary of the seeding operation.</returns>
    [HttpPost]
    public async Task<ActionResult<SeedResponse>> Seed(
        [FromBody] SeedRequest? request,
        CancellationToken cancellationToken)
    {
        request ??= new SeedRequest();

        try
        {
            _logger.LogInformation(
                "Seed request received: {IdentifierCount} identifiers, {FrequencyHz} Hz, {StartTime} to {EndTime}",
                request.IdentifierCount, request.FrequencyHz, request.StartTime, request.EndTime);

            var response = await _seedingService.SeedAsync(request, cancellationToken);

            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499, new { error = "Seed operation was cancelled." });
        }
    }
}
