using System.ComponentModel;
using MyVidLib.Application.Library;
using MyVidLib.Infrastructure.Technical;

namespace MyVidLib.Infrastructure.Tests;

public sealed class FFprobeConfigurationServiceTests
{
    [Fact]
    public async Task GetAvailabilityAsync_WhenNoExecutableIsConfigured_ExplainsHowToConfigure()
    {
        var directory = CreateTempDirectory();
        try
        {
            var resolver = CreateResolver(directory);
            var service = new FFprobeConfigurationService(resolver, new StubProcessRunner());

            var result = await service.GetAvailabilityAsync(CancellationToken.None);

            Assert.Equal(FFprobeAvailabilityStatus.NotConfigured, result.Status);
            Assert.Contains("not configured", result.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ConfigureAsync_PersistsPathAndReportsDetectedVersion()
    {
        var directory = CreateTempDirectory();
        try
        {
            var executable = Path.Combine(directory, "ffprobe.exe");
            File.WriteAllText(executable, "test executable");
            SetExecutableIfLinux(executable);
            var runner = new StubProcessRunner
            {
                Result = new FFprobeProcessResult(0, string.Empty, string.Empty, "7.1-test")
            };
            var resolver = CreateResolver(directory);
            var service = new FFprobeConfigurationService(resolver, runner);

            var result = await service.ConfigureAsync(executable, CancellationToken.None);

            Assert.Equal(FFprobeAvailabilityStatus.Available, result.Status);
            Assert.Equal("7.1-test", result.Version);
            Assert.Equal(Path.GetFullPath(executable), resolver.GetConfiguredPath());
            Assert.Equal(1, runner.Calls);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(193, FFprobeAvailabilityStatus.ArchitectureIncompatible)]
    [InlineData(216, FFprobeAvailabilityStatus.ArchitectureIncompatible)]
    [InlineData(8, FFprobeAvailabilityStatus.CannotStart)]
    public async Task GetAvailabilityAsync_ClassifiesNativeStartErrors(
        int nativeErrorCode,
        FFprobeAvailabilityStatus expectedStatus)
    {
        var directory = CreateTempDirectory();
        try
        {
            var executable = Path.Combine(directory, "ffprobe.exe");
            File.WriteAllText(executable, "test executable");
            SetExecutableIfLinux(executable);
            var resolver = CreateResolver(directory);
            resolver.SetConfiguredPath(executable);
            var runner = new StubProcessRunner
            {
                Exception = new Win32Exception(nativeErrorCode)
            };
            var service = new FFprobeConfigurationService(resolver, runner);

            var result = await service.GetAvailabilityAsync(CancellationToken.None);

            Assert.Equal(expectedStatus, result.Status);
            Assert.Contains(
                expectedStatus == FFprobeAvailabilityStatus.ArchitectureIncompatible
                    ? "architecture"
                    : "could not be started",
                result.Message,
                StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetAvailabilityAsync_WhenProcessReturnsNoVersion_ReportsInvalidVersion()
    {
        var directory = CreateTempDirectory();
        try
        {
            var executable = Path.Combine(directory, "ffprobe.exe");
            File.WriteAllText(executable, "test executable");
            SetExecutableIfLinux(executable);
            var resolver = CreateResolver(directory);
            resolver.SetConfiguredPath(executable);
            var runner = new StubProcessRunner
            {
                Result = new FFprobeProcessResult(0, string.Empty, string.Empty, null)
            };
            var service = new FFprobeConfigurationService(resolver, runner);

            var result = await service.GetAvailabilityAsync(CancellationToken.None);

            Assert.Equal(FFprobeAvailabilityStatus.InvalidVersion, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetAvailabilityAsync_WhenExecutableCannotStart_ReportsLaunchFailure()
    {
        var directory = CreateTempDirectory();
        try
        {
            var executable = Path.Combine(directory, "ffprobe.exe");
            File.WriteAllText(executable, "test executable");
            SetExecutableIfLinux(executable);
            var resolver = CreateResolver(directory);
            resolver.SetConfiguredPath(executable);
            var runner = new StubProcessRunner
            {
                Exception = new InvalidOperationException("Process did not start.")
            };
            var service = new FFprobeConfigurationService(resolver, runner);

            var result = await service.GetAvailabilityAsync(CancellationToken.None);

            Assert.Equal(FFprobeAvailabilityStatus.CannotStart, result.Status);
            Assert.Contains("could not be started", result.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static FFprobePathResolver CreateResolver(string directory) =>
        new(
            "Production",
            directory,
            Path.Combine(directory, "settings", "ffprobe-path.txt"));

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"MyVidLib ffprobe config {Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void SetExecutableIfLinux(string path)
    {
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private sealed class StubProcessRunner : IFFprobeProcessRunner
    {
        public FFprobeProcessResult Result { get; set; } =
            new(0, string.Empty, string.Empty, null);

        public Exception? Exception { get; set; }

        public int Calls { get; private set; }

        public Task<FFprobeProcessResult> RunAsync(
            string executablePath,
            string mediaPath,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (Exception is not null)
            {
                throw Exception;
            }

            return Task.FromResult(Result);
        }
    }
}
