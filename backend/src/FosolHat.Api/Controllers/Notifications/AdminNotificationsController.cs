using FosolHat.Application.Common;
using FosolHat.Application.Notifications.Dtos;
using FosolHat.Application.Notifications.Services;
using FosolHat.Domain.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Notifications;

/// <summary>
/// The SMS outbox: every message to buyers and farmers, whether it was sent, and failed messages to send again.
/// Delivery messages are queued automatically; farmers' weekly messages are sent from here.
/// </summary>
[ApiController]
[Route("admin/notifications")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminNotificationsController : ControllerBase
{
    private readonly IAdminNotificationService _notificationService;

    public AdminNotificationsController(IAdminNotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    /// <summary>The newest messages first, at most 200.</summary>
    /// <param name="status">Only Pending, Sent or Failed messages.</param>
    /// <param name="template">Only one kind of message.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<NotificationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<NotificationDto>>> GetAll(
        [FromQuery] NotificationStatus? status, [FromQuery] NotificationTemplate? template, CancellationToken cancellationToken)
    {
        var notifications = await _notificationService.GetAllAsync(status, template, cancellationToken);
        return Ok(notifications);
    }

    /// <summary>Sends a failed message again (it starts over with 5 attempts).</summary>
    /// <response code="404">`notification.not_found`.</response>
    /// <response code="409">`notification.not_failed`: only failed messages can be sent again.</response>
    [HttpPost("{notificationId:guid}/retry")]
    [ProducesResponseType<NotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<NotificationDto>> Retry(Guid notificationId, CancellationToken cancellationToken)
    {
        var notification = await _notificationService.RetryAsync(notificationId, cancellationToken);
        return Ok(notification);
    }

    /// <summary>
    /// Sends every farmer with allocations in the cycle (optionally one hub) an SMS with what to bring.
    /// Farmers who already got the very same message are skipped, so pressing twice is harmless.
    /// </summary>
    /// <response code="400">`cycleId` missing.</response>
    /// <response code="404">`cycle.not_found`.</response>
    [HttpPost("farmer-allocations")]
    [ProducesResponseType<SendFarmerAllocationsResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SendFarmerAllocationsResult>> SendFarmerAllocations(
        SendFarmerAllocationsRequest request, CancellationToken cancellationToken)
    {
        var result = await _notificationService.SendFarmerAllocationsAsync(request, cancellationToken);
        return Ok(result);
    }
}
