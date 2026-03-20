namespace TelemetryPlatform.Core.Configuration;

/// <summary>
/// Configuration settings for the Couchbase connection.
/// Traces to L2-1.1: Couchbase Bucket and Collection Setup.
/// </summary>
public sealed class CouchbaseSettings
{
    public const string SectionName = "Couchbase";

    /// <summary>
    /// Couchbase connection string (e.g., "couchbase://localhost").
    /// </summary>
    public string ConnectionString { get; set; } = "couchbase://localhost";

    /// <summary>
    /// Couchbase cluster username.
    /// </summary>
    public string Username { get; set; } = "Administrator";

    /// <summary>
    /// Couchbase cluster password.
    /// </summary>
    public string Password { get; set; } = "password";

    /// <summary>
    /// Target bucket name.
    /// </summary>
    public string BucketName { get; set; } = "telemetry";

    /// <summary>
    /// Target scope name.
    /// </summary>
    public string ScopeName { get; set; } = "_default";

    /// <summary>
    /// Target collection name.
    /// </summary>
    public string CollectionName { get; set; } = "datapoints";
}
