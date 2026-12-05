using System.Runtime.InteropServices;
using MyVidLib.Application.Library;

namespace MyVidLib.Infrastructure.Technical;

public sealed class FFprobePathResolver
{
    public const string ConfigurationEnvironmentVariable = "MYVIDLIB_FFPROBE_PATH";
    private readonly string _environmentName;
    private readonly string _baseDirectory;
    private readonly string _configurationFilePath;

    public FFprobePathResolver()
        : this(Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ??
               Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ??
               "Production",
            AppContext.BaseDirectory,
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MyVidLib",
                "ffprobe-path.txt"))
    {
    }

    public FFprobePathResolver(string environmentName)
        : this(
            environmentName,
            AppContext.BaseDirectory,
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MyVidLib",
                "ffprobe-path.txt"))
    {
    }

    public FFprobePathResolver(string environmentName, string baseDirectory)
        : this(environmentName, baseDirectory, Path.Combine(baseDirectory, "ffprobe-path.txt"))
    {
    }

    public FFprobePathResolver(
        string environmentName,
        string baseDirectory,
        string configurationFilePath)
    {
        _environmentName = environmentName;
        _baseDirectory = Path.GetFullPath(baseDirectory);
        _configurationFilePath = Path.GetFullPath(configurationFilePath);
    }

    public string Resolve()
    {
        var configuredPath = GetConfiguredPath();
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return ValidateConfigured(configuredPath);
        }

        var bundledPath = GetBundledPath();
        if (bundledPath is not null && File.Exists(bundledPath))
        {
            return bundledPath;
        }

        if (IsDevelopmentEnvironment())
        {
            var developmentPath = Environment.GetEnvironmentVariable(ConfigurationEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(developmentPath))
            {
                return ValidateConfigured(Path.GetFullPath(developmentPath.Trim()));
            }
        }

        throw new FFprobePathResolutionException(
            FFprobeAvailabilityStatus.NotConfigured,
            "FFprobe is not configured. Select an FFprobe executable to enable technical analysis.");
    }

    public string? GetConfiguredPath()
    {
        if (!File.Exists(_configurationFilePath))
        {
            return null;
        }

        var value = File.ReadAllText(_configurationFilePath).Trim();
        return value.Length == 0 ? null : value;
    }

    public void SetConfiguredPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            if (File.Exists(_configurationFilePath))
            {
                File.Delete(_configurationFilePath);
            }

            return;
        }

        var normalizedPath = Path.GetFullPath(path.Trim());
        var directory = Path.GetDirectoryName(_configurationFilePath)
            ?? throw new InvalidOperationException("The FFprobe configuration path has no parent directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = _configurationFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, normalizedPath);
            File.Move(temporaryPath, _configurationFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private string? GetBundledPath()
    {
        if (OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            return Path.Combine(_baseDirectory, "Tools", "ffprobe", "win-x64", "ffprobe.exe");
        }

        if (OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
        {
            return Path.Combine(_baseDirectory, "Tools", "ffprobe", "linux-arm64", "ffprobe");
        }

        return null;
    }

    private bool IsDevelopmentEnvironment() =>
        string.Equals(_environmentName, "Development", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(_environmentName, "Test", StringComparison.OrdinalIgnoreCase);

    private static string ValidateConfigured(string path)
    {
        if (!File.Exists(path))
        {
            throw new FFprobePathResolutionException(
                FFprobeAvailabilityStatus.FileNotFound,
                "The configured FFprobe file was not found.",
                path);
        }

        if (OperatingSystem.IsLinux())
        {
            var mode = File.GetUnixFileMode(path);
            const UnixFileMode executeMask =
                UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            if ((mode & executeMask) == 0)
            {
                throw new FFprobePathResolutionException(
                    FFprobeAvailabilityStatus.CannotStart,
                    "The configured FFprobe file is not executable.",
                    path);
            }
        }

        return path;
    }
}
