using FluentAssertions;
using Microsoft.Extensions.Options;
using TelemetryPlatform.Core.Configuration;
using TelemetryPlatform.Infrastructure.Services;

namespace TelemetryPlatform.Tests.Integration;

/// <summary>
/// Tests for CouchbaseCollectionProvider configuration validation.
/// Traces to L2-1.1: Couchbase Bucket and Collection Setup.
/// Note: Full integration tests require a running Couchbase instance.
/// </summary>
public class CouchbaseCollectionProviderTests
{
    [Fact]
    public void Constructor_ShouldAcceptValidSettings()
    {
        var settings = Options.Create(new CouchbaseSettings
        {
            ConnectionString = "couchbase://localhost",
            Username = "Administrator",
            Password = "password",
            BucketName = "telemetry",
            ScopeName = "_default",
            CollectionName = "datapoints"
        });

        var provider = new CouchbaseCollectionProvider(settings);

        provider.Should().NotBeNull();
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenSettingsAreNull()
    {
        var act = () => new CouchbaseCollectionProvider(Options.Create<CouchbaseSettings>(null!));

        act.Should().Throw<ArgumentNullException>();
    }
}
