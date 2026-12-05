using System.Diagnostics;
using System.Globalization;
using System.Text;
using MyVidLib.Infrastructure.Technical;

namespace MyVidLib.Infrastructure.Tests;

public class FFprobeProcessRunnerTests
{
    private readonly FFprobeProcessRunner _runner = new();

    [Fact]
    public async Task RunAsync_MissingExecutable_ThrowsFileNotFound()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _runner.RunAsync(
                Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")),
                "sample.mkv",
                TimeSpan.FromSeconds(1),
                CancellationToken.None));
    }

    [Fact]
    public async Task RunAsync_InvalidExecutable_ReportsStartFailure()
    {
        var directory = CreateTempDirectory();
        try
        {
            var executable = Path.Combine(directory, "not-an-executable");
            await File.WriteAllTextAsync(executable, "not an executable");

            var exception = await Record.ExceptionAsync(() =>
                _runner.RunAsync(executable, "sample.mkv", TimeSpan.FromSeconds(1), CancellationToken.None));

            Assert.NotNull(exception);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_DrainsLargeStandardOutputAndErrorConcurrently()
    {
        var result = await _runner.RunAsync(
            HelperPath,
            "__large__",
            TimeSpan.FromSeconds(10),
            CancellationToken.None);

        Assert.Equal(1024 * 1024, result.StandardOutput.Length);
        Assert.Equal(1024 * 1024, result.StandardError.Length);
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public async Task RunAsync_PreservesUnicodeAndSpacesInMediaPathArgument()
    {
        const string mediaPath = @"D:\Bibliothèque vidéo\日本語\Episode 01.mkv";

        var result = await _runner.RunAsync(
            HelperPath,
            mediaPath,
            TimeSpan.FromSeconds(10),
            CancellationToken.None);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            mediaPath,
            Encoding.UTF8.GetString(Convert.FromBase64String(result.StandardError)));
    }

    [Fact]
    public async Task RunAsync_TimeoutKillsProcessTreeAndWaitsForChildExit()
    {
        var directory = CreateTempDirectory();
        var pidPath = Path.Combine(directory, "child.pid");
        try
        {
            await Assert.ThrowsAsync<TimeoutException>(() =>
                _runner.RunAsync(
                    HelperPath,
                    $"__spawn__|{pidPath}",
                    TimeSpan.FromSeconds(2),
                    CancellationToken.None));

            Assert.True(File.Exists(pidPath));
            var childId = int.Parse(await File.ReadAllTextAsync(pidPath), CultureInfo.InvariantCulture);
            Assert.True(await WaitUntilExitedAsync(childId));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_CancellationTerminatesProcessTree()
    {
        var directory = CreateTempDirectory();
        var pidPath = Path.Combine(directory, "child.pid");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                _runner.RunAsync(
                    HelperPath,
                    $"__spawn__|{pidPath}",
                    TimeSpan.FromMinutes(1),
                    cancellation.Token));

            Assert.True(File.Exists(pidPath));
            var childId = int.Parse(await File.ReadAllTextAsync(pidPath), CultureInfo.InvariantCulture);
            Assert.True(await WaitUntilExitedAsync(childId));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_ReturnsNonzeroExitCodeAndStandardError()
    {
        var result = await _runner.RunAsync(
            HelperPath,
            "__fail__",
            TimeSpan.FromSeconds(10),
            CancellationToken.None);

        Assert.Equal(7, result.ExitCode);
        Assert.Equal("intentional test failure", result.StandardError.Trim());
    }

    private static string HelperPath
    {
        get
        {
            var executableName = OperatingSystem.IsWindows()
                ? "FFprobeTestTool.exe"
                : "FFprobeTestTool";
            var path = Path.Combine(AppContext.BaseDirectory, executableName);
            Assert.True(File.Exists(path), $"Test process helper was not copied to {path}.");
            return path;
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"MyVidLib ffprobe-日本語 {Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static async Task<bool> WaitUntilExitedAsync(int processId)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                if (process.HasExited)
                {
                    return true;
                }
            }
            catch (ArgumentException)
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        return false;
    }
}
