namespace MyVidLib.Application.Library;

public abstract class MediaRootException : Exception
{
    protected MediaRootException(string message) : base(message) { }
}

public sealed class MediaRootValidationException : MediaRootException
{
    public MediaRootValidationException(string message) : base(message) { }
}

public sealed class MediaRootDuplicateException : MediaRootException
{
    public MediaRootDuplicateException(string message) : base(message) { }
}

public sealed class MediaRootNotFoundException : MediaRootException
{
    public MediaRootNotFoundException(Guid id)
        : base($"MediaRoot '{id}' was not found.") { }
}

