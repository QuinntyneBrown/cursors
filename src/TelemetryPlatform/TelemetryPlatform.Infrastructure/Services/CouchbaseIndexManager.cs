using Couchbase;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TelemetryPlatform.Core.Configuration;

namespace TelemetryPlatform.Infrastructure.Services;

/// <summary>
/// Manages N1QL index creation for the datapoints collection.
/// Traces to L2-1.4: Couchbase N1QL Indexes.
/// </summary>
public sealed class CouchbaseIndexManager
{
    private readonly CouchbaseSettings _settings;
    private readonly ILogger<CouchbaseIndexManager> _logger;

    public CouchbaseIndexManager(
        IOptions<CouchbaseSettings> settings,
        ILogger<CouchbaseIndexManager> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    /// <summary>
    /// Creates the required N1QL indexes on the datapoints collection.
    /// Idempotent: uses CREATE INDEX ... IF NOT EXISTS.
    /// </summary>
    public async Task CreateIndexesAsync(ICluster cluster)
    {
        var keyspace = $"`{_settings.BucketName}`.`{_settings.ScopeName}`.`{_settings.CollectionName}`";

        var indexStatements = new[]
        {
            $"CREATE PRIMARY INDEX IF NOT EXISTS `idx_datapoints_primary` ON {keyspace}",
            $"CREATE INDEX IF NOT EXISTS `idx_datapoints_uid_ust` ON {keyspace}(`uniqueIdentifier`, `ust`)"
        };

        foreach (var statement in indexStatements)
        {
            try
            {
                _logger.LogInformation("Executing index creation: {Statement}", statement);
                await cluster.QueryAsync<dynamic>(statement);
                _logger.LogInformation("Index created or already exists.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Index creation failed for statement: {Statement}", statement);
            }
        }
    }

    /// <summary>
    /// Returns the N1QL statements that would be executed, for scripting purposes.
    /// </summary>
    public string[] GetIndexStatements()
    {
        var keyspace = $"`{_settings.BucketName}`.`{_settings.ScopeName}`.`{_settings.CollectionName}`";

        return new[]
        {
            $"CREATE PRIMARY INDEX IF NOT EXISTS `idx_datapoints_primary` ON {keyspace};",
            $"CREATE INDEX IF NOT EXISTS `idx_datapoints_uid_ust` ON {keyspace}(`uniqueIdentifier`, `ust`);"
        };
    }
}
