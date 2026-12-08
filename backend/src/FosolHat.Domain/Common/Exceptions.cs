namespace FosolHat.Domain.Common;

/// <summary>
/// Base class for every expected error (not a bug). <see cref="Code"/> is a stable key, e.g. "order.cutoff_passed",
/// that the frontend translates to Bangla or English. The API turns each subclass into an HTTP status.
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

/// <summary>HTTP 409: the request is valid, but a business rule does not allow it right now. Thrown by entities.</summary>
public sealed class BusinessRuleException : AppException
{
    public BusinessRuleException(string code, string message) : base(code, message)
    {
    }
}
