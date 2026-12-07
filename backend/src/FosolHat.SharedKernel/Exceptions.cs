namespace FosolHat.SharedKernel;

// Code is a stable key (e.g. "order.cutoff_passed") the frontend can translate to Bangla/English.
public abstract class AppException : Exception
{
    protected AppException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

// HTTP 404
public sealed class NotFoundException : AppException
{
    public NotFoundException(string code, string message) : base(code, message)
    {
    }
}

// HTTP 409: the request is valid, but a business rule does not allow it right now.
public sealed class BusinessRuleException : AppException
{
    public BusinessRuleException(string code, string message) : base(code, message)
    {
    }
}

// HTTP 403
public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string code, string message) : base(code, message)
    {
    }
}
