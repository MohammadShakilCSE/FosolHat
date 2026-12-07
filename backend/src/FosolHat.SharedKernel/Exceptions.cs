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

// HTTP 400: the input is wrong in a way the request attributes ([Required], ...) could not check.
public sealed class BadRequestException : AppException
{
    public BadRequestException(string code, string message) : base(code, message)
    {
    }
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

// HTTP 403: the user is known, but may not do this.
public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string code, string message) : base(code, message)
    {
    }
}

// HTTP 401: login failed or the token is not valid (wrong OTP code, expired refresh token).
public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string code, string message) : base(code, message)
    {
    }
}

// HTTP 429: the caller is asking too often (e.g. a new OTP code within a minute).
public sealed class TooManyRequestsException : AppException
{
    public TooManyRequestsException(string code, string message) : base(code, message)
    {
    }
}
