namespace MyVidLib.Application.Library;

public interface IFFprobeConfigurationService
{
    Task<FFprobeAvailabilityDto> GetAvailabilityAsync(
        CancellationToken cancellationToken);

    Task<FFprobeAvailabilityDto> ConfigureAsync(
        string? executablePath,
        CancellationToken cancellationToken);
}
