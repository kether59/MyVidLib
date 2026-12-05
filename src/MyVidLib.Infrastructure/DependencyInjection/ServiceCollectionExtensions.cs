using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyVidLib.Application.Library;
using MyVidLib.Infrastructure.Persistence;
using MyVidLib.Infrastructure.Scanning;
using MyVidLib.Infrastructure.Technical;

namespace MyVidLib.Infrastructure.DependencyInjection;

/// <summary>
/// Extension methods to register Infrastructure services.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddLogging();
        services.AddDbContextFactory<MyVidLibDbContext>(options =>
        {
            options.UseSqlite(connectionString);
            options.EnableSensitiveDataLogging(false);
        });

        services.AddSingleton<IBlockingFileSystemWorker, BlockingFileSystemWorker>();
        services.AddScoped<IMediaRootRepository, EfMediaRootRepository>();
        services.AddScoped<IMediaIdentificationRepository, EfMediaIdentificationRepository>();
        services.AddScoped<IMediaRootPathService, MediaRootPathService>();
        services.AddScoped<MediaRootService>();
        services.AddScoped<MediaIdentificationService>();
        services.AddScoped<IMediaScannerService, MediaScannerService>();
        services.AddSingleton<FFprobePathResolver>();
        services.AddSingleton<FFprobeJsonParser>();
        services.AddSingleton<IFFprobeProcessRunner, FFprobeProcessRunner>();
        services.AddSingleton<IFFprobeConfigurationService, FFprobeConfigurationService>();
        services.AddScoped<IMediaTechnicalAnalysisService, FFprobeMediaAnalyzer>();
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
