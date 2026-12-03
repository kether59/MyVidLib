using Microsoft.Extensions.DependencyInjection;
using MyVidLib.Infrastructure.DependencyInjection;
using MyVidLib.Infrastructure.Scanning;

namespace MyVidLib.Infrastructure.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddInfrastructure_ReturnsSameServiceCollection()
    {
        // Arrange
        var services = new ServiceCollection();
        var connectionString = "Data Source=:memory:";

        // Act
        var result = services.AddInfrastructure(connectionString);

        // Assert
        Assert.Same(services, result);
    }

    [Fact]
    public void AddInfrastructure_DoesNotThrow()
    {
        // Arrange
        var services = new ServiceCollection();
        var connectionString = "Data Source=:memory:";

        // Act / Assert
        var exception = Record.Exception(() => services.AddInfrastructure(connectionString));

        Assert.Null(exception);
    }

    [Fact]
    public void AddInfrastructure_CanBuildServiceProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var connectionString = "Data Source=:memory:";

        // Act
        services.AddInfrastructure(connectionString);
        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

        // Assert
        Assert.NotNull(provider);
    }

    [Fact]
    public void AddInfrastructure_RegistersOneSharedBlockingFilesystemWorker()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure("Data Source=:memory:");
        using var provider = services.BuildServiceProvider();

        var first = provider.GetRequiredService<IBlockingFileSystemWorker>();
        var second = provider.GetRequiredService<IBlockingFileSystemWorker>();

        Assert.Same(first, second);
    }
}