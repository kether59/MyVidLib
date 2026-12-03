using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed record MediaRootDto(
    Guid Id,
    string Name,
    string AbsolutePath,
    MediaRootAvailabilityStatus AvailabilityStatus,
    PathCaseMode PathCaseMode,
    MediaRootAvailabilityDiagnostic AvailabilityDiagnostic,
    DateTime CreatedAt,
    DateTime? ModifiedAt);

public sealed record MediaRootAvailabilityProbe(
    MediaRootAvailabilityStatus Status,
    MediaRootAvailabilityDiagnostic Diagnostic);

