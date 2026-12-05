using System.ComponentModel;
using MyVidLib.Application.Library;

namespace MyVidLib.Infrastructure.Technical;

public sealed class FFprobeConfigurationService : IFFprobeConfigurationService
{
    private static readonly TimeSpan DiagnosticTimeout = TimeSpan.FromSeconds(10);
    private readonly FFprobePathResolver _pathResolver;
    private readonly IFFprobeProcessRunner _processRunner;

    public FFprobeConfigurationService(
        FFprobePathResolver pathResolver,
        IFFprobeProcessRunner processRunner)
    {
        _pathResolver = pathResolver;
        _processRunner = processRunner;
    }

    public Task<FFprobeAvailabilityDto> GetAvailabilityAsync(
        CancellationToken cancellationToken) =>
        DiagnoseAsync(cancellationToken);

    public async Task<FFprobeAvailabilityDto> ConfigureAsync(
        string? executablePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _pathResolver.SetConfiguredPath(executablePath);
        return await DiagnoseAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<FFprobeAvailabilityDto> DiagnoseAsync(
        CancellationToken cancellationToken)
    {
        string executablePath;
        try
        {
            executablePath = _pathResolver.Resolve();
        }
        catch (FFprobePathResolutionException exception)
        {
            return new FFprobeAvailabilityDto(
                _pathResolver.GetConfiguredPath(),
                exception.Status,
                GetMessage(exception.Status, exception.Message));
        }

        try
        {
            var result = await _processRunner.RunAsync(
                    executablePath,
                    string.Empty,
                    DiagnosticTimeout,
                    cancellationToken)
                .ConfigureAwait(false);
            if (result.ExitCode != 0 || string.IsNullOrWhiteSpace(result.RealVersion))
            {
                return new FFprobeAvailabilityDto(
                    _pathResolver.GetConfiguredPath(),
                    FFprobeAvailabilityStatus.InvalidVersion,
                    "FFprobe started but did not return a valid version.",
                    result.RealVersion);
            }

            return new FFprobeAvailabilityDto(
                _pathResolver.GetConfiguredPath(),
                FFprobeAvailabilityStatus.Available,
                $"FFprobe is available — detected version: {result.RealVersion}.",
                result.RealVersion);
        }
        catch (TimeoutException)
        {
            return Failure(
                FFprobeAvailabilityStatus.CannotStart,
                "FFprobe did not respond to the version check before the timeout.");
        }
        catch (Exception exception) when (
            exception is BadImageFormatException ||
            exception is Win32Exception { NativeErrorCode: 193 or 216 } ||
            exception is Win32Exception { NativeErrorCode: 8 })
        {
            return Failure(
                FFprobeAvailabilityStatus.ArchitectureIncompatible,
                "The configured FFprobe executable is incompatible with this system's architecture.");
        }
        catch (Exception exception) when (
            exception is Win32Exception or
            UnauthorizedAccessException or
            IOException or
            InvalidOperationException)
        {
            return Failure(
                FFprobeAvailabilityStatus.CannotStart,
                "FFprobe could not be started. Check that the selected file is executable.");
        }

        FFprobeAvailabilityDto Failure(FFprobeAvailabilityStatus status, string message) =>
            new(_pathResolver.GetConfiguredPath(), status, message);
    }

    private static string GetMessage(FFprobeAvailabilityStatus status, string detail) =>
        status switch
        {
            FFprobeAvailabilityStatus.NotConfigured =>
                "FFprobe is not configured. Select an FFprobe executable to enable technical analysis.",
            FFprobeAvailabilityStatus.FileNotFound =>
                "The configured FFprobe file was not found.",
            FFprobeAvailabilityStatus.CannotStart =>
                "FFprobe cannot be executed. " + detail,
            _ => detail
        };
}
