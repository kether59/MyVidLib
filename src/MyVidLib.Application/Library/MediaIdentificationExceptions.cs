namespace MyVidLib.Application.Library;

public abstract class MediaIdentificationException : Exception
{
    protected MediaIdentificationException(string message)
        : base(message)
    {
    }
}

public sealed class MediaIdentificationNotFoundException : MediaIdentificationException
{
    public MediaIdentificationNotFoundException(Guid proposalId)
        : base($"Identification proposal '{proposalId}' was not found.")
    {
    }
}

public sealed class MediaIdentificationConflictException : MediaIdentificationException
{
    public MediaIdentificationConflictException(string message)
        : base(message)
    {
    }
}

public sealed class MediaIdentificationValidationException : MediaIdentificationException
{
    public MediaIdentificationValidationException(string message)
        : base(message)
    {
    }
}
