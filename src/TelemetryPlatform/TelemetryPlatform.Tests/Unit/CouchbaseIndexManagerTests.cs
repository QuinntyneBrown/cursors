using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TelemetryPlatform.Core.Configuration;
using TelemetryPlatform.Infrastructure.Services;

namespace TelemetryPlatform.Tests.Unit;

/// <summary>
/// Unit tests for CouchbaseIndexManager.
/// Traces to L2-1.4: Couchbase N1QL Indexes.
/// </summary>
public class CouchbaseIndexManagerTests
{
    private readonly CouchbaseIndexManager _manager;

    public CouchbaseIndexManagerTests()
    {
        var settings = Options.Create(new CouchbaseSettings
        {
            BucketName = "telemetry",
            ScopeName = "_default",
            CollectionName = "datapoints"
        });
        var logger = new Mock<ILogger<CouchbaseIndexManager>>();
        _manager = new CouchbaseIndexManager(settings, logger.Object);
    }

    [Fact]
    public void GetIndexStatements_ShouldReturnPrimaryIndex()
    {
        var statements = _manager.GetIndexStatements();

        statements.Should().Contain(s =>
            s.Contains("CREATE PRIMARY INDEX") &&
            s.Contains("idx_datapoints_primary") &&
            s.Contains("`telemetry`.`_default`.`datapoints`"));
    }

    [Fact]
    public void GetIndexStatements_ShouldReturnCompositeIndex()
    {
        var statements = _manager.GetIndexStatements();

        statements.Should().Contain(s =>
            s.Contains("CREATE INDEX") &&
            s.Contains("idx_datapoints_uid_ust") &&
            s.Contains("`uniqueIdentifier`") &&
            s.Contains("`ust`"));
    }

    [Fact]
    public void GetIndexStatements_ShouldUseIfNotExists()
    {
        var statements = _manager.GetIndexStatements();

        foreach (var stmt in statements)
        {
            stmt.Should().Contain("IF NOT EXISTS");
        }
    }

    [Fact]
    public void GetIndexStatements_ShouldReturnExactlyTwoStatements()
    {
        var statements = _manager.GetIndexStatements();
        statements.Should().HaveCount(2);
    }

    [Fact]
    public void GetIndexStatements_ShouldUseConfiguredKeyspace()
    {
        var settings = Options.Create(new CouchbaseSettings
        {
            BucketName = "custom_bucket",
            ScopeName = "custom_scope",
            CollectionName = "custom_collection"
        });
        var logger = new Mock<ILogger<CouchbaseIndexManager>>();
        var manager = new CouchbaseIndexManager(settings, logger.Object);

        var statements = manager.GetIndexStatements();

        foreach (var stmt in statements)
        {
            stmt.Should().Contain("`custom_bucket`.`custom_scope`.`custom_collection`");
        }
    }
}
