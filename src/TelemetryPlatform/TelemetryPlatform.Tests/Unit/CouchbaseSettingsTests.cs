using FluentAssertions;
using TelemetryPlatform.Core.Configuration;

namespace TelemetryPlatform.Tests.Unit;

/// <summary>
/// Unit tests for CouchbaseSettings configuration.
/// Traces to L2-1.1: Couchbase Bucket and Collection Setup.
/// </summary>
public class CouchbaseSettingsTests
{
    [Fact]
    public void DefaultSettings_ShouldTargetTelemetryBucket()
    {
        var settings = new CouchbaseSettings();

        settings.BucketName.Should().Be("telemetry");
        settings.ScopeName.Should().Be("_default");
        settings.CollectionName.Should().Be("datapoints");
    }

    [Fact]
    public void DefaultSettings_ShouldHaveConnectionString()
    {
        var settings = new CouchbaseSettings();

        settings.ConnectionString.Should().Be("couchbase://localhost");
        settings.Username.Should().Be("Administrator");
        settings.Password.Should().Be("password");
    }

    [Fact]
    public void SectionName_ShouldBeCouchbase()
    {
        CouchbaseSettings.SectionName.Should().Be("Couchbase");
    }

    [Fact]
    public void Settings_ShouldBeConfigurable()
    {
        var settings = new CouchbaseSettings
        {
            ConnectionString = "couchbase://cluster.example.com",
            Username = "admin",
            Password = "secret",
            BucketName = "custom-bucket",
            ScopeName = "custom-scope",
            CollectionName = "custom-collection"
        };

        settings.ConnectionString.Should().Be("couchbase://cluster.example.com");
        settings.Username.Should().Be("admin");
        settings.Password.Should().Be("secret");
        settings.BucketName.Should().Be("custom-bucket");
        settings.ScopeName.Should().Be("custom-scope");
        settings.CollectionName.Should().Be("custom-collection");
    }
}
