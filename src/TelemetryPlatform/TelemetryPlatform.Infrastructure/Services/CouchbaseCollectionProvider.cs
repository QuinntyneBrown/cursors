using Couchbase;
using Couchbase.KeyValue;
using Microsoft.Extensions.Options;
using TelemetryPlatform.Core.Configuration;
using TelemetryPlatform.Core.Interfaces;

namespace TelemetryPlatform.Infrastructure.Services;

/// <summary>
/// Provides access to the configured Couchbase collection for telemetry data points.
/// Traces to L2-1.1: Couchbase Bucket and Collection Setup.
/// </summary>
public sealed class CouchbaseCollectionProvider : ICouchbaseCollectionProvider, IAsyncDisposable
{
    private readonly CouchbaseSettings _settings;
    private ICluster? _cluster;
    private IBucket? _bucket;
    private ICouchbaseCollection? _collection;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public CouchbaseCollectionProvider(IOptions<CouchbaseSettings> settings)
    {
        _settings = settings.Value ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<ICouchbaseCollection> GetCollectionAsync()
    {
        if (_initialized && _collection is not null)
            return _collection;

        await _initLock.WaitAsync();
        try
        {
            if (_initialized && _collection is not null)
                return _collection;

            _cluster = await Cluster.ConnectAsync(
                _settings.ConnectionString,
                new ClusterOptions
                {
                    UserName = _settings.Username,
                    Password = _settings.Password,
                    KvTimeout = TimeSpan.FromSeconds(10),
                    QueryTimeout = TimeSpan.FromSeconds(30)
                });

            _bucket = await _cluster.BucketAsync(_settings.BucketName);
            var scope = _bucket.Scope(_settings.ScopeName);
            _collection = scope.Collection(_settings.CollectionName);
            _initialized = true;

            return _collection;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_cluster is not null)
        {
            await _cluster.DisposeAsync();
            _cluster = null;
        }

        _initLock.Dispose();
    }
}
