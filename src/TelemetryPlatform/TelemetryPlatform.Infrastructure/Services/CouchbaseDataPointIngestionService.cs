using System.Diagnostics;
using Couchbase.KeyValue;
using Microsoft.Extensions.Logging;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Infrastructure.Services;

/// <summary>
/// Couchbase implementation of the data point ingestion service.
/// Traces to L2-1.3: Data Point Ingestion Service.
/// Uses parallel async upserts to meet the 5,000 inserts/sec throughput requirement.
/// </summary>
public sealed class CouchbaseDataPointIngestionService : IDataPointIngestionService
{
    private readonly ICouchbaseCollectionProvider _collectionProvider;
    private readonly ILogger<CouchbaseDataPointIngestionService> _logger;

    /// <summary>
    /// Maximum number of concurrent upsert operations per batch.
    /// Tuned to saturate Couchbase KV throughput without overwhelming connections.
    /// </summary>
    private const int MaxConcurrency = 256;

    public CouchbaseDataPointIngestionService(
        ICouchbaseCollectionProvider collectionProvider,
        ILogger<CouchbaseDataPointIngestionService> logger)
    {
        _collectionProvider = collectionProvider ?? throw new ArgumentNullException(nameof(collectionProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<int> BatchUpsertAsync(
        IEnumerable<DataPoint> dataPoints,
        CancellationToken cancellationToken = default)
    {
        var collection = await _collectionProvider.GetCollectionAsync();
        var dataPointList = dataPoints as IList<DataPoint> ?? dataPoints.ToList();

        if (dataPointList.Count == 0)
            return 0;

        var sw = Stopwatch.StartNew();
        var counters = new UpsertCounters();

        using var semaphore = new SemaphoreSlim(MaxConcurrency);
        var tasks = new List<Task>(dataPointList.Count);

        foreach (var dp in dataPointList)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await semaphore.WaitAsync(cancellationToken);

            tasks.Add(UpsertWithSemaphoreAsync(collection, dp, semaphore, counters));
        }

        await Task.WhenAll(tasks);
        sw.Stop();

        _logger.LogInformation(
            "Batch upsert completed: {SuccessCount}/{TotalCount} succeeded in {ElapsedMs}ms ({ErrorCount} errors)",
            counters.SuccessCount, dataPointList.Count, sw.ElapsedMilliseconds, counters.ErrorCount);

        return counters.SuccessCount;
    }

    private static async Task UpsertWithSemaphoreAsync(
        ICouchbaseCollection collection,
        DataPoint dp,
        SemaphoreSlim semaphore,
        UpsertCounters counters)
    {
        try
        {
            await collection.UpsertAsync(dp.Id, dp);
            Interlocked.Increment(ref counters.SuccessCount);
        }
        catch
        {
            Interlocked.Increment(ref counters.ErrorCount);
        }
        finally
        {
            semaphore.Release();
        }
    }

    private sealed class UpsertCounters
    {
        public int SuccessCount;
        public int ErrorCount;
    }
}
