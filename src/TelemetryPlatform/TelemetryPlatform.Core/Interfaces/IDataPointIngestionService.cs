using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Core.Interfaces;

/// <summary>
/// Service responsible for ingesting batches of data points into the data store.
/// Traces to L2-1.3: Data Point Ingestion Service.
/// </summary>
public interface IDataPointIngestionService
{
    /// <summary>
    /// Upserts a batch of data points into Couchbase.
    /// Must handle 500 data points per 100ms cycle (5,000 inserts/sec).
    /// </summary>
    /// <param name="dataPoints">The batch of data points to upsert.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of data points successfully upserted.</returns>
    Task<int> BatchUpsertAsync(IEnumerable<DataPoint> dataPoints, CancellationToken cancellationToken = default);
}
