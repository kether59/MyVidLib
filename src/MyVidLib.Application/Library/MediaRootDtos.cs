using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed record MediaRootDto(
    Guid Id,
    string Name,
    string AbsolutePath,
    MediaRootAvailabilityStatus AvailabilityStatus,
    PathCaseMode PathCaseMode,
    DateTime CreatedAt,
    DateTime? ModifiedAt);

