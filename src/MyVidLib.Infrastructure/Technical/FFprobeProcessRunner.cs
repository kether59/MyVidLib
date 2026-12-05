using System.Diagnostics;
using System.ComponentModel;
using MyVidLib.Application.Library;

namespace MyVidLib.Infrastructure.Technical;

public sealed class FFprobeProcessRunner : IFFprobeProcessRunner
{
    public async Task<FFprobeProcessResult> RunAsync(
        string executablePath,
        string mediaPath,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException("The configured FFprobe executable was not found.", executablePath);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        if (string.IsNullOrWhiteSpace(mediaPath))
        {
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-version");
        }
        else
        {
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-show_format");
            startInfo.ArgumentList.Add("-show_streams");
            startInfo.ArgumentList.Add("-of");
            startInfo.ArgumentList.Add("json");
            startInfo.ArgumentList.Add(mediaPath);
        }

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("FFprobe could not start.");
            }
        }
        catch (UnauthorizedAccessException)
        {
            throw;
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        using var timeoutSource = new CancellationTokenSource(timeout);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutSource.Token);
        try
        {
            await process.WaitForExitAsync(linkedSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested)
        {
            await TerminateAndWaitAsync(process).ConfigureAwait(false);
            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            throw new TimeoutException("FFprobe exceeded the configured timeout.");
        }
        catch (OperationCanceledException)
        {
            await TerminateAndWaitAsync(process).ConfigureAwait(false);
            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            throw;
        }
        catch
        {
            await TerminateAndWaitAsync(process).ConfigureAwait(false);
            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            throw;
        }

        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        var version = ParseVersion(stdout);
        return new FFprobeProcessResult(process.ExitCode, stdout, stderr, version);
    }

    private static async Task TerminateAndWaitAsync(Process process)
    {
        Exception? killException = null;
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException exception) when (process.HasExited)
        {
            _ = exception;
        }
        catch (Win32Exception exception) when (process.HasExited)
        {
            _ = exception;
        }
        catch (Exception exception)
        {
            killException = exception;
        }

        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        if (killException is not null)
        {
            throw new InvalidOperationException(
                "FFprobe could not be terminated cleanly; its exit was awaited.",
                killException);
        }
    }

    private static string? ParseVersion(string stdout)
    {
        foreach (var line in stdout.Split(
                     ['\r', '\n'],
                     StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("ffprobe version ", StringComparison.OrdinalIgnoreCase))
            {
                return line["ffprobe version ".Length..].Trim().Split(' ')[0];
            }
        }

        return null;
    }
}
