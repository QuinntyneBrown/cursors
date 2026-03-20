using System.Diagnostics;
using Microsoft.Extensions.Logging;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Core.Models;

namespace TelemetryPlatform.Infrastructure.Services;

/// <summary>
/// Generates and ingests synthetic telemetry data points for testing.
/// Traces to L2-1.5: Data Seeding Utility.
/// </summary>
public sealed class DataSeedingService : IDataSeedingService
{
    private readonly IDataPointIngestionService _ingestionService;
    private readonly ILogger<DataSeedingService> _logger;

    public DataSeedingService(
        IDataPointIngestionService ingestionService,
        ILogger<DataSeedingService> logger)
    {
        _ingestionService = ingestionService ?? throw new ArgumentNullException(nameof(ingestionService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<SeedResponse> SeedAsync(SeedRequest request, CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var sw = Stopwatch.StartNew();
        var totalDuration = request.EndTime - request.StartTime;
        var intervalMs = 1000.0 / request.FrequencyHz;
        var samplesPerIdentifier = (int)Math.Ceiling(totalDuration.TotalMilliseconds / intervalMs);

        _logger.LogInformation(
            "Starting seed: {IdentifierCount} identifiers, {SamplesPerIdentifier} samples each, {TotalPoints} total",
            request.IdentifierCount, samplesPerIdentifier,
            (long)request.IdentifierCount * samplesPerIdentifier);

        var identifiers = GenerateIdentifiers(request.IdentifierCount);
        var random = new Random(42); // deterministic seed for reproducibility
        long totalSeeded = 0;
        var batchBuffer = new List<DataPoint>(request.BatchSize);
        var ingestedAt = DateTime.UtcNow;

        for (int sampleIndex = 0; sampleIndex < samplesPerIdentifier; sampleIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var timestamp = request.StartTime.AddMilliseconds(sampleIndex * intervalMs);
            var ustString = timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

            foreach (var identifier in identifiers)
            {
                var dp = new DataPoint
                {
                    Id = DataPoint.GenerateId(identifier, ustString),
                    Value = GenerateSyntheticValue(random, identifier, sampleIndex),
                    Ust = ustString,
                    UniqueIdentifier = identifier,
                    IngestedAt = ingestedAt
                };

                batchBuffer.Add(dp);

                if (batchBuffer.Count >= request.BatchSize)
                {
                    var upserted = await _ingestionService.BatchUpsertAsync(batchBuffer, cancellationToken);
                    totalSeeded += upserted;
                    batchBuffer.Clear();

                    if (totalSeeded % 50000 == 0)
                    {
                        _logger.LogInformation("Seed progress: {TotalSeeded} data points ingested", totalSeeded);
                    }
                }
            }
        }

        // Flush remaining
        if (batchBuffer.Count > 0)
        {
            var upserted = await _ingestionService.BatchUpsertAsync(batchBuffer, cancellationToken);
            totalSeeded += upserted;
        }

        sw.Stop();

        _logger.LogInformation(
            "Seed completed: {TotalSeeded} data points in {ElapsedMs}ms",
            totalSeeded, sw.ElapsedMilliseconds);

        return new SeedResponse
        {
            TotalDataPointsSeeded = totalSeeded,
            IdentifierCount = request.IdentifierCount,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            FrequencyHz = request.FrequencyHz,
            ElapsedMilliseconds = sw.ElapsedMilliseconds
        };
    }

    private static void ValidateRequest(SeedRequest request)
    {
        if (request.IdentifierCount <= 0)
            throw new ArgumentException("IdentifierCount must be positive.", nameof(request));
        if (request.FrequencyHz <= 0)
            throw new ArgumentException("FrequencyHz must be positive.", nameof(request));
        if (request.EndTime <= request.StartTime)
            throw new ArgumentException("EndTime must be after StartTime.", nameof(request));
        if (request.BatchSize <= 0)
            throw new ArgumentException("BatchSize must be positive.", nameof(request));
    }

    private static string[] GenerateIdentifiers(int count)
    {
        var identifiers = new string[count];
        for (int i = 0; i < count; i++)
        {
            identifiers[i] = $"TLM_{i:D4}";
        }
        return identifiers;
    }

    /// <summary>
    /// Generates a synthetic sinusoidal value with noise, simulating realistic telemetry.
    /// </summary>
    private static double GenerateSyntheticValue(Random random, string identifier, int sampleIndex)
    {
        var hashSeed = identifier.GetHashCode();
        var amplitude = 50.0 + (hashSeed % 50);
        var frequency = 0.01 + (Math.Abs(hashSeed) % 10) * 0.005;
        var offset = hashSeed % 100;
        var noise = (random.NextDouble() - 0.5) * 2.0;

        return offset + amplitude * Math.Sin(2 * Math.PI * frequency * sampleIndex) + noise;
    }
}
