using FosolHat.Domain.Common;

namespace FosolHat.Application.Common;

// Errors thrown by services (use cases). Business-rule errors thrown by entities are in FosolHat.Domain.Common.

/// <summary>HTTP 400: the input is wrong in a way the request attributes ([Required], ...) could not check.</summary>
public sealed class BadRequestException : AppException
{
    public BadRequestException(string code, string message) : base(code, message)
    {
    }
}

/// <summary>HTTP 404: the record does not exist.</summary>
public sealed class NotFoundException : AppException
{
    public NotFoundException(string code, string message) : base(code, message)
    {
    }
}

/// <summary>HTTP 403: the user is known, but may not do this.</summary>
public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string code, string message) : base(code, message)
    {
    }
}

/// <summary>HTTP 401: login failed or the token is not valid (wrong OTP code, expired refresh token).</summary>
public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string code, string message) : base(code, message)
    {
    }
}

/// <summary>HTTP 429: the caller is asking too often (e.g. a new OTP code within a minute).</summary>
public sealed class TooManyRequestsException : AppException
{
    public TooManyRequestsException(string code, string message) : base(code, message)
    {
    }
}

/// <summary>HTTP 503: an outside service we depend on (e.g. the SMS gateway) isn't working right now. Trying again later may work.</summary>
public sealed class ServiceUnavailableException : AppException
{
    public ServiceUnavailableException(string code, string message) : base(code, message)
    {
    }
}
