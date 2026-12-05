namespace MyVidLib.Application.Library;

public sealed record FFprobeProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    string? RealVersion);

public interface IFFprobeProcessRunner
{
    Task<FFprobeProcessResult> RunAsync(
        string executablePath,
        string mediaPath,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}
