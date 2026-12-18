namespace OULearningHub.Domain.Exceptions;

public class DomainException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }

    public DomainException(string message, string code = "domain_error", int statusCode = 400)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message)
        : base(message, "not_found", 404) { }
}

public sealed class UnauthorizedDomainException : DomainException
{
    public UnauthorizedDomainException(string message)
        : base(message, "unauthorized", 401) { }
}

public sealed class ForbiddenDomainException : DomainException
{
    public ForbiddenDomainException(string message)
        : base(message, "forbidden", 403) { }
}

public sealed class ConflictDomainException : DomainException
{
    public ConflictDomainException(string message)
        : base(message, "conflict", 409) { }
}
