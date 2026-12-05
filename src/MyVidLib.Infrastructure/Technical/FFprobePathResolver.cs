using System.Runtime.InteropServices;

namespace MyVidLib.Infrastructure.Technical;

public sealed class FFprobePathResolver
{
    public const string ConfigurationEnvironmentVariable = "MYVIDLIB_FFPROBE_PATH";
    private readonly string _environmentName;
    private readonly string _baseDirectory;

    public FFprobePathResolver()
        : this(Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ??
               Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ??
               "Production")
    {
    }

    public FFprobePathResolver(string environmentName)
        : this(environmentName, AppContext.BaseDirectory)
    {
    }

    public FFprobePathResolver(string environmentName, string baseDirectory)
    {
        _environmentName = environmentName;
        _baseDirectory = Path.GetFullPath(baseDirectory);
    }

    public string Resolve()
    {
        var explicitPath = Environment.GetEnvironmentVariable(ConfigurationEnvironmentVariable);
        if ((string.Equals(_environmentName, "Development", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(_environmentName, "Test", StringComparison.OrdinalIgnoreCase)) &&
            !string.IsNullOrWhiteSpace(explicitPath))
        {
            return Validate(Path.GetFullPath(explicitPath.Trim()));
        }

        string bundled;
        if (OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            bundled = Path.Combine(_baseDirectory, "Tools", "ffprobe", "win-x64", "ffprobe.exe");
        }
        else if (OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
        {
            bundled = Path.Combine(_baseDirectory, "Tools", "ffprobe", "linux-arm64", "ffprobe");
        }
        else
        {
            throw new PlatformNotSupportedException(
                "FFprobe is packaged only for Windows x64 and Linux ARM64.");
        }

        return Validate(bundled);
    }

    private static string Validate(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The configured FFprobe executable was not found.", path);
        }

        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
        }

        if (OperatingSystem.IsLinux())
        {
            var mode = File.GetUnixFileMode(path);
            const UnixFileMode executeMask =
                UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            if ((mode & executeMask) == 0)
            {
                throw new UnauthorizedAccessException("The configured FFprobe file is not executable.");
            }
        }

        return path;
    }
}
