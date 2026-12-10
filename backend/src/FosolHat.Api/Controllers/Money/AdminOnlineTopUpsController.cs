using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Money;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>Ops: the online top-ups (bKash, Nagad) buyers made, to answer "I paid but my wallet didn't change".</summary>
[ApiController]
[Route("admin/online-top-ups")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminOnlineTopUpsController : ControllerBase
{
    private readonly IAdminOnlineTopUpService _topUpService;

    public AdminOnlineTopUpsController(IAdminOnlineTopUpService topUpService)
    {
        _topUpService = topUpService;
    }

    /// <summary>The latest 200 online top-ups, newest first, with the organization and why a failed one failed.</summary>
    /// <param name="status">Only this status: Pending, Completed, Cancelled or Failed.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<AdminOnlineTopUpDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AdminOnlineTopUpDto>>> List([FromQuery] OnlineTopUpStatus? status, CancellationToken cancellationToken)
    {
        var topUps = await _topUpService.ListAsync(status, cancellationToken);
        return Ok(topUps);
    }
}
