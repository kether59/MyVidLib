using System.Runtime.InteropServices;
using MyVidLib.Infrastructure.Technical;

namespace MyVidLib.Infrastructure.Tests;

[CollectionDefinition("FFprobe environment", DisableParallelization = true)]
public sealed class FFprobeEnvironmentCollection
{
    public const string Name = "FFprobe environment";
}

[Collection(FFprobeEnvironmentCollection.Name)]
public class FFprobePathResolverTests
{
    [Fact]
    public void Resolve_DevelopmentOverride_AcceptsUnicodePathWithSpaces()
    {
        var directory = CreateTempDirectory();
        var previousPath = Environment.GetEnvironmentVariable(
            FFprobePathResolver.ConfigurationEnvironmentVariable);
        try
        {
            var executable = Path.Combine(directory, "ffprobe 日本語 test.exe");
            File.WriteAllText(executable, "test executable");
            SetExecutableIfLinux(executable);
            Environment.SetEnvironmentVariable(
                FFprobePathResolver.ConfigurationEnvironmentVariable,
                executable);

            var resolved = new FFprobePathResolver("Development", directory).Resolve();

            Assert.Equal(Path.GetFullPath(executable), resolved);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                FFprobePathResolver.ConfigurationEnvironmentVariable,
                previousPath);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Resolve_ProductionIgnoresOverrideAndUsesBundledPlatformLayout()
    {
        if (!IsSupportedPackagingPlatform())
        {
            return;
        }

        var directory = CreateTempDirectory();
        var previousPath = Environment.GetEnvironmentVariable(
            FFprobePathResolver.ConfigurationEnvironmentVariable);
        try
        {
            var layout = OperatingSystem.IsWindows()
                ? Path.Combine("Tools", "ffprobe", "win-x64", "ffprobe.exe")
                : Path.Combine("Tools", "ffprobe", "linux-arm64", "ffprobe");
            var bundled = Path.Combine(directory, layout);
            Directory.CreateDirectory(Path.GetDirectoryName(bundled)!);
            File.WriteAllText(bundled, "bundled test executable");
            SetExecutableIfLinux(bundled);

            var overridePath = Path.Combine(directory, "override.exe");
            File.WriteAllText(overridePath, "override");
            SetExecutableIfLinux(overridePath);
            Environment.SetEnvironmentVariable(
                FFprobePathResolver.ConfigurationEnvironmentVariable,
                overridePath);

            var resolved = new FFprobePathResolver("Production", directory).Resolve();

            Assert.Equal(Path.GetFullPath(bundled), resolved);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                FFprobePathResolver.ConfigurationEnvironmentVariable,
                previousPath);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Resolve_ConfiguredPathTakesPrecedenceOverBundledAndDevelopmentPaths()
    {
        if (!IsSupportedPackagingPlatform())
        {
            return;
        }

        var directory = CreateTempDirectory();
        try
        {
            var bundled = Path.Combine(directory, "Tools", "ffprobe", "win-x64", "ffprobe.exe");
            if (OperatingSystem.IsLinux())
            {
                bundled = Path.Combine(directory, "Tools", "ffprobe", "linux-arm64", "ffprobe");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(bundled)!);
            File.WriteAllText(bundled, "bundled");

            var configured = Path.Combine(directory, "custom", "ffprobe.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(configured)!);
            File.WriteAllText(configured, "configured");
            SetExecutableIfLinux(configured);

            var resolver = new FFprobePathResolver(
                "Development",
                directory,
                Path.Combine(directory, "settings", "ffprobe-path.txt"));
            resolver.SetConfiguredPath(configured);

            Assert.Equal(Path.GetFullPath(configured), resolver.Resolve());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Resolve_ConfiguredMissingPathReportsFileNotFoundWithoutFallback()
    {
        var directory = CreateTempDirectory();
        try
        {
            var resolver = new FFprobePathResolver(
                "Development",
                directory,
                Path.Combine(directory, "settings", "ffprobe-path.txt"));
            resolver.SetConfiguredPath(Path.Combine(directory, "missing", "ffprobe.exe"));

            var exception = Assert.Throws<FFprobePathResolutionException>(() => resolver.Resolve());

            Assert.Equal(
                MyVidLib.Application.Library.FFprobeAvailabilityStatus.FileNotFound,
                exception.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Resolve_MissingBundledExecutable_DoesNotFallbackToPath()
    {
        if (!IsSupportedPackagingPlatform())
        {
            return;
        }

        var directory = CreateTempDirectory();
        var previousPath = Environment.GetEnvironmentVariable(
            FFprobePathResolver.ConfigurationEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(
                FFprobePathResolver.ConfigurationEnvironmentVariable,
                null);

            var exception = Assert.Throws<FFprobePathResolutionException>(() =>
                new FFprobePathResolver("Production", directory).Resolve());
            Assert.Equal(
                MyVidLib.Application.Library.FFprobeAvailabilityStatus.NotConfigured,
                exception.Status);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                FFprobePathResolver.ConfigurationEnvironmentVariable,
                previousPath);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"MyVidLib ffprobe-日本語 {Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static bool IsSupportedPackagingPlatform() =>
        OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64 ||
        OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;

    private static void SetExecutableIfLinux(string path)
    {
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
