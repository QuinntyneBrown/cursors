using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Core.Interfaces;

/// <summary>
/// Service responsible for generating and ingesting synthetic telemetry data.
/// Traces to L2-1.5: Data Seeding Utility.
/// </summary>
public interface IDataSeedingService
{
    /// <summary>
    /// Seeds the database with synthetic data points based on the provided request parameters.
    /// </summary>
    /// <param name="request">Seed configuration parameters.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Summary of the seeding operation.</returns>
    Task<SeedResponse> SeedAsync(SeedRequest request, CancellationToken cancellationToken = default);
}
