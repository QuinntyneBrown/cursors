using Couchbase.KeyValue;

namespace TelemetryPlatform.Core.Interfaces;

/// <summary>
/// Provides access to the configured Couchbase collection.
/// Traces to L2-1.1: Couchbase Bucket and Collection Setup.
/// </summary>
public interface ICouchbaseCollectionProvider
{
    /// <summary>
    /// Gets the configured Couchbase collection for data points.
    /// </summary>
    /// <returns>The ICouchbaseCollection instance.</returns>
    Task<ICouchbaseCollection> GetCollectionAsync();
}
