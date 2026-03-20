using Couchbase;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TelemetryPlatform.Core.Configuration;
using TelemetryPlatform.Core.Interfaces;
using TelemetryPlatform.Infrastructure.Repositories;
using TelemetryPlatform.Infrastructure.Services;

namespace TelemetryPlatform.Infrastructure;

/// <summary>
/// Extension methods for registering Infrastructure services in the DI container.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddTelemetryInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<CouchbaseSettings>(
            configuration.GetSection(CouchbaseSettings.SectionName));

        // L2-1.1: Couchbase collection provider
        services.AddSingleton<ICouchbaseCollectionProvider, CouchbaseCollectionProvider>();

        // L2-1.3: Data point ingestion service
        services.AddSingleton<IDataPointIngestionService, CouchbaseDataPointIngestionService>();

        // L2-1.5: Data seeding service
        services.AddTransient<IDataSeedingService, DataSeedingService>();

        // L2-1.4: Index manager
        services.AddSingleton<CouchbaseIndexManager>();

        // Register Couchbase ICluster and IBucket for repository usage (L2-2.x, L2-3.x)
        services.AddSingleton<ICluster>(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<CouchbaseSettings>>().Value;
            return Cluster.ConnectAsync(
                settings.ConnectionString,
                new ClusterOptions
                {
                    UserName = settings.Username,
                    Password = settings.Password
                }).GetAwaiter().GetResult();
        });

        services.AddSingleton<IBucket>(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<CouchbaseSettings>>().Value;
            var cluster = sp.GetRequiredService<ICluster>();
            return cluster.BucketAsync(settings.BucketName).GetAwaiter().GetResult();
        });

        // L2-2.3, L2-3.2: Data point repository
        services.AddScoped<IDataPointRepository, CouchbaseDataPointRepository>();

        return services;
    }
}
