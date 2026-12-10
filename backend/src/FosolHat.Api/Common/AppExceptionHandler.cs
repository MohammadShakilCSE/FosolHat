using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Api.Common;

/// <summary>
/// Turns our own exceptions (NotFound, BusinessRule, Forbidden, ...) and EF Core concurrency conflicts into JSON error responses.
/// Any other exception is a bug: it is left to ASP.NET Core, which logs it as an Error and returns a 500.
/// </summary>
public sealed class AppExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<AppExceptionHandler> _logger;

    public AppExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<AppExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is DbUpdateConcurrencyException)
        {
            // Two requests changed the same row at the same time (tables with a Version column, e.g. otp_codes).
            // The first one won; this one must not overwrite it. The caller can simply try again.
            exception = new BusinessRuleException("request.conflict", "Someone else changed this at the same time. Please try again.");
        }

        if (exception is not AppException appException)
        {
            return false; // Unexpected error: let the default handler log it and return a 500.
        }

        httpContext.Response.StatusCode = appException switch
        {
            BadRequestException => StatusCodes.Status400BadRequest,
            NotFoundException => StatusCodes.Status404NotFound,
            BusinessRuleException => StatusCodes.Status409Conflict,
            ForbiddenException => StatusCodes.Status403Forbidden,
            UnauthorizedException => StatusCodes.Status401Unauthorized,
            TooManyRequestsException => StatusCodes.Status429TooManyRequests,
            ServiceUnavailableException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status400BadRequest,
        };

        // Expected outcome (e.g. cut-off passed), not a bug: Information level, so it never lands in the error log.
        _logger.LogInformation(
            "Request rejected with {StatusCode} {ErrorCode}: {ErrorMessage}",
            httpContext.Response.StatusCode,
            appException.Code,
            appException.Message);

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = httpContext.Response.StatusCode,
                Title = appException.Code,
                Detail = appException.Message,
            },
        });
    }
}
